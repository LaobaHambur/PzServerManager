using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using PzServerManager.Core.Configs;
using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;
using PzServerManager.Infrastructure.Services.Runtime;
using PzServerManager.App.Views.Dialogs;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    private static readonly Regex QuickCommandParameterRegex = new(
        @"\{(?<name>[A-Za-z][A-Za-z0-9_]*)\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ServerVersionRegex = new(
        @"version=(?<version>[0-9]+(?:\.[0-9]+)+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex AcfKeyValueRegex = new(
        "^\"(?<key>[^\"]+)\"\\s+\"(?<value>[^\"]*)\"$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private const int MaxConsoleLogEntryCount = 1200;
    private const int ConsoleLogTrimBatchSize = 200;
    private const int DedicatedServerAppId = 380870;

    private readonly IAppSettingsService _appSettingsService;
    private readonly IServerLaunchSettingsBuilder _serverLaunchSettingsBuilder;
    private readonly IServerProcessService _serverProcessService;
    private readonly IServerIniService _serverIniService;
    private readonly IServerOptionMetadataService _serverOptionMetadataService;
    private readonly IWorkshopModService _workshopModService;
    private readonly IBackupService _backupService;
    private readonly ISystemResourceMonitorService _systemResourceMonitorService;
    private readonly IModSortService _modSortService;
    private readonly IModCategoryService _modCategoryService;
    private readonly IModPresetService _modPresetService;
    private readonly DispatcherTimer _scheduledBackupTimer = new();
    private readonly DispatcherTimer _runtimeStatusTimer = new();
    private readonly AppSettings _settings;
    private readonly StringBuilder _consoleBuffer = new();
    private TaskCompletionSource<string>? _scheduledBackupSaveCompletionSource;
    private string[] _activeScheduledBackupSaveCompletionKeywords = [];
    private readonly RelayCommand _startServerCommand;
    private readonly RelayCommand _stopServerCommand;
    private readonly RelayCommand _restartServerCommand;
    private readonly RelayCommand _saveWorldCommand;
    private readonly RelayCommand _sendConsoleCommandCommand;
    private readonly RelayCommand _openServerLogFileCommand;
    private readonly RelayCommand _openServerLogFolderCommand;
    private readonly RelayCommand _clearConsoleDisplayCommand;
    private readonly RelayCommand _openConsoleWorkspaceCommand;
    private readonly RelayCommand _saveSettingsCommand;
    private readonly RelayCommand _resetSettingsCommand;
    private readonly RelayCommand _browseInstallDirectoryCommand;
    private readonly RelayCommand _browseCacheDirectoryCommand;
    private readonly RelayCommand _reloadServerIniCommand;
    private readonly RelayCommand _saveServerIniCommand;
    private readonly RelayCommand _saveAndReloadServerIniCommand;
    private readonly RelayCommand _selectLaunchSettingsPanelCommand;
    private readonly RelayCommand _selectServerIniEditorPanelCommand;
    private readonly RelayCommand _createManualBackupCommand;
    private readonly RelayCommand _restoreBackupCommand;
    private readonly RelayCommand _openBackupRootFolderCommand;
    private readonly RelayCommand _openSelectedBackupFolderCommand;
    private readonly RelayCommand _deleteSelectedBackupCommand;
    private readonly RelayCommand _refreshBackupValidationCommand;
    private readonly RelayCommand _deleteMarkedBackupsCommand;
    private readonly RelayCommand _refreshPlayersCommand;
    private readonly RelayCommand _applyPlayerAccessLevelCommand;
    private readonly RelayCommand _giveItemToPlayerCommand;
    private readonly RelayCommand _giveXpToPlayerCommand;
    private readonly RelayCommand _applyPlayerXpPresetCommand;
    private readonly RelayCommand _kickPlayerCommand;
    private readonly RelayCommand _banPlayerCommand;
    private readonly RelayCommand _fillPlayerNameIntoConsoleCommand;
    private readonly RelayCommand _setPlayerAdminCommand;
    private readonly RelayCommand _setPlayerModeratorCommand;
    private readonly RelayCommand _clearPlayerAccessLevelCommand;
    private readonly RelayCommand _teleportToPlayerCommand;
    private readonly RelayCommand _teleportPlayerToPlayerCommand;
    private readonly RelayCommand _voiceBanPlayerCommand;
    private readonly RelayCommand _voiceUnbanPlayerCommand;
    private readonly RelayCommand _saveQuickCommandCommand;
    private readonly RelayCommand _editQuickCommandCommand;
    private readonly RelayCommand _deleteQuickCommandCommand;
    private readonly RelayCommand _clearQuickCommandEditorCommand;
    private readonly RelayCommand _restoreDefaultQuickCommandsCommand;
    private readonly List<string> _playerRefreshCaptureLines = [];
    private readonly List<string> _consoleCommandHistory = [];

    private ServerRuntimeSnapshot _runtimeSnapshot;
    private string _consoleOutput = string.Empty;
    private string _consoleCommandText = string.Empty;
    private string _consoleCommandDraft = string.Empty;
    private string _quickCommandNameInput = string.Empty;
    private string _quickCommandTextInput = string.Empty;
    private string _quickCommandStatusMessage = "可以新增或编辑控制台快捷命令。";
    private string _launchPreview = "尚未生成启动命令。";
    private string _settingsStatusMessage = string.Empty;
    private string _validationSummary = string.Empty;
    private string _serverNameInput = string.Empty;
    private string _installDirectoryInput = string.Empty;
    private string _cacheDirectoryInput = string.Empty;
    private string _minMemoryGbInput = string.Empty;
    private string _maxMemoryGbInput = string.Empty;
    private string _defaultPortInput = string.Empty;
    private string _udpPortInput = string.Empty;
    private string _maxPlayersInput = string.Empty;
    private string _serverIniSearchText = string.Empty;
    private string _serverIniStatusMessage = string.Empty;
    private string _serverIniFilePath = string.Empty;
    private string _backupStatusMessage = "尚未执行备份操作。";
    private string _backupProgressMessage = "等待执行备份或回档。";
    private string _manualBackupNoteInput = string.Empty;
    private string _backupRetentionCountInput = "20";
    private string _scheduledBackupIntervalMinutesInput = "30";
    private string _scheduledBackupSaveMaxWaitSecondsInput = "120";
    private string _scheduledBackupSaveCompletionKeywordsInput = ProjectConstants.DefaultScheduledBackupSaveCompletionKeywords;
    private string _scheduledBackupStatusText = "计划自动备份未启用。";
    private string _playerStatusMessage = "尚未刷新在线玩家。";
    private string _playerSearchText = string.Empty;
    private string _playerItemScript = "Base.Axe";
    private string _playerItemCountInput = "1";
    private string _playerXpAmountInput = "1";
    private string _playerKickReasonInput = string.Empty;
    private string _playerBanReasonInput = string.Empty;
    private string _serverBranchText = "未识别";
    private string _serverGameVersionText = "尚未从日志识别到版本";
    private string _serverBuildIdText = "未识别";
    private string _serverLastUpdatedText = "未识别";
    private bool _showOnlyModifiedServerOptions;
    private bool _showOnlyOnlinePlayers;
    private bool _isBackupBusy;
    private long _cachedBackupSizeBytes;
    private string _backupSearchText = string.Empty;
    private bool _isRestoreConfirmed;
    private bool _isScheduledBackupRunning;
    private bool _isPlayerRefreshPending;
    private int _playerRefreshRequestVersion;
    private int _playerRefreshDebounceToken;
    private int _consoleCommandHistoryIndex = -1;
    private bool _isApplyingConsoleCommandHistory;
    private int _peakOnlinePlayerCount;
    private ServerIniDocument? _serverIniDocument;
    private PlayerItemViewModel? _selectedPlayer;
    private BackupItemViewModel? _selectedBackup;
    private ConsoleQuickCommand? _editingQuickCommand;
    private PlayerAccessLevelOption? _selectedPlayerAccessLevel;
    private PlayerSkillOption? _selectedPlayerSkill;
    private int _visiblePlayerCount;
    private SystemResourceSnapshot _systemResourceSnapshot = SystemResourceSnapshot.Empty;

    public MainWindowViewModel(MainWindowViewModelDependencies dependencies)
        : this(
            dependencies.AppSettingsService,
            dependencies.ServerLaunchSettingsBuilder,
            dependencies.ServerProcessService,
            dependencies.ServerIniService,
            dependencies.ServerOptionMetadataService,
            dependencies.PlayerDirectoryService,
            dependencies.WorkshopModService,
            dependencies.BackupService,
            dependencies.SystemResourceMonitorService,
            dependencies.ModSortService,
            dependencies.ModCategoryService,
            dependencies.ModPresetService)
    {
    }

    public MainWindowViewModel(
        IAppSettingsService appSettingsService,
        IServerLaunchSettingsBuilder serverLaunchSettingsBuilder,
        IServerProcessService serverProcessService,
        IServerIniService serverIniService,
        IServerOptionMetadataService serverOptionMetadataService,
        IPlayerDirectoryService playerDirectoryService,
        IWorkshopModService workshopModService,
        IBackupService backupService,
        ISystemResourceMonitorService systemResourceMonitorService,
        IModSortService modSortService,
        IModCategoryService modCategoryService,
        IModPresetService modPresetService)
    {
        _appSettingsService = appSettingsService;
        _serverLaunchSettingsBuilder = serverLaunchSettingsBuilder;
        _serverProcessService = serverProcessService;
        _serverIniService = serverIniService;
        _serverOptionMetadataService = serverOptionMetadataService;
        _workshopModService = workshopModService;
        _backupService = backupService;
        _systemResourceMonitorService = systemResourceMonitorService;
        _modSortService = modSortService;
        _modCategoryService = modCategoryService;
        _modPresetService = modPresetService;

        _settings = appSettingsService.Load();
        _appSettingsService.Save(_settings);
        InitializeShellFeature();
        _consoleCommandHistory.AddRange(_settings.ConsoleCommandHistory);
        _backupRetentionCountInput = _settings.BackupRetentionCount.ToString();
        _scheduledBackupIntervalMinutesInput = _settings.ScheduledBackupIntervalMinutes.ToString();
        _scheduledBackupSaveMaxWaitSecondsInput = _settings.ScheduledBackupSaveMaxWaitSeconds.ToString();
        _scheduledBackupSaveCompletionKeywordsInput = _settings.ScheduledBackupSaveCompletionKeywords;

        AppTitle = ProjectConstants.AppTitle;
        Profile = _settings.ServerProfile;
        _runtimeSnapshot = serverProcessService.GetSnapshot();

        Players = new ObservableCollection<PlayerItemViewModel>(
            playerDirectoryService.GetPlayers(Profile).Select(record => new PlayerItemViewModel(record)));
        PlayerCollectionView = CollectionViewSource.GetDefaultView(Players);
        PlayerCollectionView.Filter = FilterPlayer;
        RecentBackups = new ObservableCollection<BackupItemViewModel>();
        BackupCollectionView = CollectionViewSource.GetDefaultView(RecentBackups);
        BackupCollectionView.Filter = FilterBackup;
        BackupOperationLogs = new ObservableCollection<BackupOperationLogEntry>();
        PlayerActionLogs = new ObservableCollection<PlayerActionLogEntry>();
        ConsoleLogEntries = new ObservableCollection<ConsoleLogEntry>();
        PlayerAccessLevelOptions = new ObservableCollection<PlayerAccessLevelOption>(
        [
            new PlayerAccessLevelOption { Level = PlayerAccessLevel.None, DisplayName = "普通玩家", CommandValue = "none" },
            new PlayerAccessLevelOption { Level = PlayerAccessLevel.Observer, DisplayName = "观察者", CommandValue = "observer" },
            new PlayerAccessLevelOption { Level = PlayerAccessLevel.GM, DisplayName = "GM", CommandValue = "gm" },
            new PlayerAccessLevelOption { Level = PlayerAccessLevel.Overseer, DisplayName = "监督员", CommandValue = "overseer" },
            new PlayerAccessLevelOption { Level = PlayerAccessLevel.Moderator, DisplayName = "版主", CommandValue = "moderator" },
            new PlayerAccessLevelOption { Level = PlayerAccessLevel.Admin, DisplayName = "管理员", CommandValue = "admin" }
        ]);
        PlayerSkillOptions = new ObservableCollection<PlayerSkillOption>(
        [
            new PlayerSkillOption { DisplayName = "体能", CommandName = "Fitness", Description = "角色体能等级" },
            new PlayerSkillOption { DisplayName = "力量", CommandName = "Strength", Description = "角色力量等级" },
            new PlayerSkillOption { DisplayName = "冲刺", CommandName = "Sprinting", Description = "奔跑相关技能" },
            new PlayerSkillOption { DisplayName = "轻手轻脚", CommandName = "Lightfoot", Description = "移动噪音控制" },
            new PlayerSkillOption { DisplayName = "灵巧", CommandName = "Nimble", Description = "战斗和移动灵活性" },
            new PlayerSkillOption { DisplayName = "潜行", CommandName = "Sneak", Description = "隐蔽接近能力" },
            new PlayerSkillOption { DisplayName = "木工", CommandName = "Woodwork", Description = "木工与建造" },
            new PlayerSkillOption { DisplayName = "烹饪", CommandName = "Cooking", Description = "食物制作" },
            new PlayerSkillOption { DisplayName = "电工", CommandName = "Electricity", Description = "发电机与电子设备" },
            new PlayerSkillOption { DisplayName = "医疗", CommandName = "Doctor", Description = "治疗与包扎" },
            new PlayerSkillOption { DisplayName = "农业", CommandName = "Farming", Description = "耕种与作物管理" },
            new PlayerSkillOption { DisplayName = "钓鱼", CommandName = "Fishing", Description = "钓鱼经验" },
            new PlayerSkillOption { DisplayName = "陷阱", CommandName = "Trapping", Description = "布置与使用陷阱" },
            new PlayerSkillOption { DisplayName = "采集", CommandName = "PlantScavenging", Description = "野外采集" },
            new PlayerSkillOption { DisplayName = "瞄准", CommandName = "Aiming", Description = "枪械命中能力" },
            new PlayerSkillOption { DisplayName = "装填", CommandName = "Reloading", Description = "枪械装填速度" },
            new PlayerSkillOption { DisplayName = "斧", CommandName = "Axe", Description = "斧类武器熟练度" },
            new PlayerSkillOption { DisplayName = "钝器", CommandName = "Blunt", Description = "长柄钝器熟练度" },
            new PlayerSkillOption { DisplayName = "短钝器", CommandName = "SmallBlunt", Description = "短钝器熟练度" },
            new PlayerSkillOption { DisplayName = "短刃", CommandName = "SmallBlade", Description = "短刃熟练度" },
            new PlayerSkillOption { DisplayName = "长刃", CommandName = "LongBlade", Description = "长刃熟练度" },
            new PlayerSkillOption { DisplayName = "长矛", CommandName = "Spear", Description = "长矛熟练度" },
            new PlayerSkillOption { DisplayName = "维护", CommandName = "Maintenance", Description = "武器耐久消耗控制" },
            new PlayerSkillOption { DisplayName = "技工", CommandName = "Mechanics", Description = "车辆维修与拆装" },
            new PlayerSkillOption { DisplayName = "金工焊接", CommandName = "MetalWelding", Description = "金工建造与维修" },
            new PlayerSkillOption { DisplayName = "锻造", CommandName = "Blacksmith", Description = "锻造与铁匠相关技能" },
            new PlayerSkillOption { DisplayName = "熔炼", CommandName = "Melting", Description = "金属熔炼相关技能" },
            new PlayerSkillOption { DisplayName = "裁缝", CommandName = "Tailoring", Description = "衣物修补与改造" }
        ]);
        ConsoleQuickCommands = new ObservableCollection<ConsoleQuickCommand>(_settings.ConsoleQuickCommands);
        AllServerOptions = new ObservableCollection<ServerOptionItemViewModel>();
        VisibleServerOptions = new ObservableCollection<ServerOptionItemViewModel>();
        InitializeWorkspaceDisplayFeatures();
        ConsoleLogEntries.CollectionChanged += OnConsoleLogEntriesCollectionChanged;
        InitializeWorkshopFeature();

        PrimaryPhaseText = "当前阶段：本地配置、进程接管、实时日志、全量 ini 编辑器";
        BackupStrategyText = _settings.BackupBeforeRestore
            ? "回档前自动备份已纳入默认策略"
            : "回档前自动备份尚未启用";

        SettingsFilePath = _appSettingsService.SettingsFilePath;

        _startServerCommand = new RelayCommand(_ => StartServer(), _ => CanStartServer);
        _stopServerCommand = new RelayCommand(_ => StopServer(), _ => CanStopServer);
        _restartServerCommand = new RelayCommand(_ => RestartServer(), _ => CanRestartServer);
        _saveWorldCommand = new RelayCommand(_ => SaveWorld(), _ => CanStopServer);
        _sendConsoleCommandCommand = new RelayCommand(SendConsoleCommand, _ => CanSendConsoleCommand);
        _openServerLogFileCommand = new RelayCommand(_ => OpenServerLogFile(), _ => CanOpenServerLogFile);
        _openServerLogFolderCommand = new RelayCommand(_ => OpenServerLogFolder(), _ => CanOpenServerLogFolder);
        _clearConsoleDisplayCommand = new RelayCommand(_ => ClearConsoleDisplay(), _ => CanClearConsoleDisplay);
        _openConsoleWorkspaceCommand = new RelayCommand(_ => OpenConsoleWorkspace());
        _saveSettingsCommand = new RelayCommand(_ => SaveSettings(), _ => CanSaveSettings);
        _resetSettingsCommand = new RelayCommand(_ => ResetSettings());
        _browseInstallDirectoryCommand = new RelayCommand(_ => BrowseInstallDirectory());
        _browseCacheDirectoryCommand = new RelayCommand(_ => BrowseCacheDirectory());
        _reloadServerIniCommand = new RelayCommand(_ => ReloadServerIni());
        _saveServerIniCommand = new RelayCommand(_ => SaveServerIni(), _ => CanSaveServerIni);
        _saveAndReloadServerIniCommand = new RelayCommand(_ => SaveAndReloadServerIni(), _ => CanSaveServerIni && CanReloadServerOptions);
        _selectLaunchSettingsPanelCommand = new RelayCommand(_ => SelectLaunchSettingsPanel());
        _selectServerIniEditorPanelCommand = new RelayCommand(_ => SelectServerIniEditorPanel());
        _createManualBackupCommand = new RelayCommand(_ => CreateManualBackup(), _ => CanCreateManualBackup);
        _restoreBackupCommand = new RelayCommand(_ => RestoreSelectedBackup(), _ => CanRestoreSelectedBackup);
        _openBackupRootFolderCommand = new RelayCommand(_ => OpenBackupRootFolder(), _ => CanOpenBackupRootFolder);
        _openSelectedBackupFolderCommand = new RelayCommand(_ => OpenSelectedBackupFolder(), _ => CanOpenSelectedBackupFolder);
        _deleteSelectedBackupCommand = new RelayCommand(_ => DeleteSelectedBackup(), _ => CanDeleteSelectedBackup);
        _refreshBackupValidationCommand = new RelayCommand(_ => RefreshBackupsWithStatusMessage(), _ => !_isBackupBusy);
        _deleteMarkedBackupsCommand = new RelayCommand(_ => DeleteMarkedBackups(), _ => CanDeleteMarkedBackups);
        _refreshPlayersCommand = new RelayCommand(_ => RefreshPlayers(), _ => CanManagePlayers);
        _applyPlayerAccessLevelCommand = new RelayCommand(_ => ApplySelectedPlayerAccessLevel(), _ => CanApplyPlayerAccessLevel);
        _giveItemToPlayerCommand = new RelayCommand(_ => GiveItemToSelectedPlayer(), _ => CanGiveItemToPlayer);
        _giveXpToPlayerCommand = new RelayCommand(_ => GiveXpToSelectedPlayer(), _ => CanGiveXpToPlayer);
        _applyPlayerXpPresetCommand = new RelayCommand(ApplyPlayerXpPreset);
        _kickPlayerCommand = new RelayCommand(KickPlayerCommandExecute, HasTargetPlayer);
        _banPlayerCommand = new RelayCommand(BanPlayerCommandExecute, HasTargetPlayer);
        _fillPlayerNameIntoConsoleCommand = new RelayCommand(FillPlayerNameIntoConsole, HasTargetPlayer);
        _setPlayerAdminCommand = new RelayCommand(parameter => SetPlayerAccessLevel(parameter, PlayerAccessLevel.Admin), HasTargetPlayer);
        _setPlayerModeratorCommand = new RelayCommand(parameter => SetPlayerAccessLevel(parameter, PlayerAccessLevel.Moderator), HasTargetPlayer);
        _clearPlayerAccessLevelCommand = new RelayCommand(parameter => SetPlayerAccessLevel(parameter, PlayerAccessLevel.None), HasTargetPlayer);
        _teleportToPlayerCommand = new RelayCommand(TeleportToPlayer, HasTargetPlayer);
        _teleportPlayerToPlayerCommand = new RelayCommand(_ => TeleportSelectedPlayerToTarget(), _ => CanTeleportPlayerToPlayer);
        _voiceBanPlayerCommand = new RelayCommand(parameter => VoiceBanPlayer(parameter, true), HasTargetPlayer);
        _voiceUnbanPlayerCommand = new RelayCommand(parameter => VoiceBanPlayer(parameter, false), HasTargetPlayer);
        _saveQuickCommandCommand = new RelayCommand(_ => SaveQuickCommand(), _ => CanSaveQuickCommand);
        _editQuickCommandCommand = new RelayCommand(EditQuickCommand);
        _deleteQuickCommandCommand = new RelayCommand(DeleteQuickCommand);
        _clearQuickCommandEditorCommand = new RelayCommand(_ => ClearQuickCommandEditor());
        _restoreDefaultQuickCommandsCommand = new RelayCommand(_ => RestoreDefaultQuickCommands());
        InitializeWorkshopCommands();

        StartServerCommand = _startServerCommand;
        StopServerCommand = _stopServerCommand;
        RestartServerCommand = _restartServerCommand;
        SaveWorldCommand = _saveWorldCommand;
        SendConsoleCommandCommand = _sendConsoleCommandCommand;
        OpenServerLogFileCommand = _openServerLogFileCommand;
        OpenServerLogFolderCommand = _openServerLogFolderCommand;
        ClearConsoleDisplayCommand = _clearConsoleDisplayCommand;
        OpenConsoleWorkspaceCommand = _openConsoleWorkspaceCommand;
        SaveSettingsCommand = _saveSettingsCommand;
        ResetSettingsCommand = _resetSettingsCommand;
        BrowseInstallDirectoryCommand = _browseInstallDirectoryCommand;
        BrowseCacheDirectoryCommand = _browseCacheDirectoryCommand;
        ReloadServerIniCommand = _reloadServerIniCommand;
        SaveServerIniCommand = _saveServerIniCommand;
        SaveAndReloadServerIniCommand = _saveAndReloadServerIniCommand;
        SelectLaunchSettingsPanelCommand = _selectLaunchSettingsPanelCommand;
        SelectServerIniEditorPanelCommand = _selectServerIniEditorPanelCommand;
        CreateManualBackupCommand = _createManualBackupCommand;
        RestoreBackupCommand = _restoreBackupCommand;
        OpenBackupRootFolderCommand = _openBackupRootFolderCommand;
        OpenSelectedBackupFolderCommand = _openSelectedBackupFolderCommand;
        DeleteSelectedBackupCommand = _deleteSelectedBackupCommand;
        RefreshBackupValidationCommand = _refreshBackupValidationCommand;
        DeleteMarkedBackupsCommand = _deleteMarkedBackupsCommand;
        RefreshPlayersCommand = _refreshPlayersCommand;
        ApplyPlayerAccessLevelCommand = _applyPlayerAccessLevelCommand;
        GiveItemToPlayerCommand = _giveItemToPlayerCommand;
        GiveXpToPlayerCommand = _giveXpToPlayerCommand;
        ApplyPlayerXpPresetCommand = _applyPlayerXpPresetCommand;
        KickPlayerCommand = _kickPlayerCommand;
        BanPlayerCommand = _banPlayerCommand;
        FillPlayerNameIntoConsoleCommand = _fillPlayerNameIntoConsoleCommand;
        SetPlayerAdminCommand = _setPlayerAdminCommand;
        SetPlayerModeratorCommand = _setPlayerModeratorCommand;
        ClearPlayerAccessLevelCommand = _clearPlayerAccessLevelCommand;
        TeleportToPlayerCommand = _teleportToPlayerCommand;
        TeleportPlayerToPlayerCommand = _teleportPlayerToPlayerCommand;
        VoiceBanPlayerCommand = _voiceBanPlayerCommand;
        VoiceUnbanPlayerCommand = _voiceUnbanPlayerCommand;
        SaveQuickCommandCommand = _saveQuickCommandCommand;
        EditQuickCommandCommand = _editQuickCommandCommand;
        DeleteQuickCommandCommand = _deleteQuickCommandCommand;
        ClearQuickCommandEditorCommand = _clearQuickCommandEditorCommand;
        RestoreDefaultQuickCommandsCommand = _restoreDefaultQuickCommandsCommand;
        SendQuickCommandCommand = new RelayCommand(
            SendQuickCommand,
            parameter => parameter is string text && !string.IsNullOrWhiteSpace(text) && CanStopServer);

        SelectedPlayerAccessLevel = PlayerAccessLevelOptions.FirstOrDefault(option => option.Level == PlayerAccessLevel.Moderator);
        SelectedPlayerSkill = PlayerSkillOptions.FirstOrDefault(option => option.CommandName == "Electricity");

        foreach (var player in Players)
        {
            player.PropertyChanged += OnPlayerItemPropertyChanged;
        }

        Players.CollectionChanged += OnPlayersCollectionChanged;

        LoadSettingsIntoInputs();
        EvaluateSettingsState();
        RefreshServerVersionMetadata();
        ReloadServerIni();
        RefreshPlayerCollectionView();
        RefreshBackupList();

        AppendConsoleLine("INFO: 管理工具已初始化，等待启动服务器。");
        AppendConsoleLine($"INFO: 本地配置文件：{SettingsFilePath}");

        _serverProcessService.SnapshotChanged += OnSnapshotChanged;
        _serverProcessService.ConsoleOutputReceived += OnConsoleOutputReceived;
        _scheduledBackupTimer.Tick += OnScheduledBackupTimerTick;
        ConfigureScheduledBackupTimer();
        _runtimeStatusTimer.Interval = TimeSpan.FromSeconds(1);
        _runtimeStatusTimer.Tick += OnRuntimeStatusTimerTick;
        _runtimeStatusTimer.Start();
        RaiseWorkshopCommandCanExecuteChanged();
        RefreshSystemResourceSnapshot();
    }

    public string AppTitle { get; }

    public string PrimaryPhaseText { get; }

    public string BackupStrategyText { get; }

    public string SettingsFilePath { get; }

    public ServerProfile Profile { get; }

    public ObservableCollection<PlayerItemViewModel> Players { get; }

    public ICollectionView PlayerCollectionView { get; }

    public ObservableCollection<BackupOperationLogEntry> BackupOperationLogs { get; }

    public ObservableCollection<PlayerActionLogEntry> PlayerActionLogs { get; }

    public ObservableCollection<ConsoleLogEntry> ConsoleLogEntries { get; }

    public ObservableCollection<PlayerAccessLevelOption> PlayerAccessLevelOptions { get; }

    public ObservableCollection<PlayerSkillOption> PlayerSkillOptions { get; }

    public ObservableCollection<BackupItemViewModel> RecentBackups { get; }

    public ICollectionView BackupCollectionView { get; }

    public ObservableCollection<ConsoleQuickCommand> ConsoleQuickCommands { get; }

    public ObservableCollection<ServerOptionItemViewModel> AllServerOptions { get; }

    public ObservableCollection<ServerOptionItemViewModel> VisibleServerOptions { get; }

    public ICommand StartServerCommand { get; }

    public ICommand StopServerCommand { get; }

    public ICommand RestartServerCommand { get; }

    public ICommand SaveWorldCommand { get; }

    public ICommand SendConsoleCommandCommand { get; }

    public ICommand OpenServerLogFileCommand { get; }

    public ICommand OpenServerLogFolderCommand { get; }

    public ICommand ClearConsoleDisplayCommand { get; }

    public ICommand OpenConsoleWorkspaceCommand { get; }

    public ICommand SendQuickCommandCommand { get; }

    public ICommand SaveQuickCommandCommand { get; }

    public ICommand EditQuickCommandCommand { get; }

    public ICommand DeleteQuickCommandCommand { get; }

    public ICommand ClearQuickCommandEditorCommand { get; }

    public ICommand RestoreDefaultQuickCommandsCommand { get; }

    public ICommand SaveSettingsCommand { get; }

    public ICommand ResetSettingsCommand { get; }

    public ICommand BrowseInstallDirectoryCommand { get; }

    public ICommand BrowseCacheDirectoryCommand { get; }

    public ICommand ReloadServerIniCommand { get; }

    public ICommand SaveServerIniCommand { get; }

    public ICommand SaveAndReloadServerIniCommand { get; }

    public ICommand SelectLaunchSettingsPanelCommand { get; }

    public ICommand SelectServerIniEditorPanelCommand { get; }

    public ICommand CreateManualBackupCommand { get; }

    public ICommand RestoreBackupCommand { get; }

    public ICommand OpenBackupRootFolderCommand { get; }

    public ICommand OpenSelectedBackupFolderCommand { get; }

    public ICommand DeleteSelectedBackupCommand { get; }

    public ICommand RefreshBackupValidationCommand { get; }

    public ICommand DeleteMarkedBackupsCommand { get; }

    public ICommand RefreshPlayersCommand { get; }

    public ICommand ApplyPlayerAccessLevelCommand { get; }

    public ICommand GiveItemToPlayerCommand { get; }

    public ICommand GiveXpToPlayerCommand { get; }

    public ICommand ApplyPlayerXpPresetCommand { get; }

    public ICommand KickPlayerCommand { get; }

    public ICommand BanPlayerCommand { get; }

    public ICommand FillPlayerNameIntoConsoleCommand { get; }

    public ICommand SetPlayerAdminCommand { get; }

    public ICommand SetPlayerModeratorCommand { get; }

    public ICommand ClearPlayerAccessLevelCommand { get; }

    public ICommand TeleportToPlayerCommand { get; }

    public ICommand TeleportPlayerToPlayerCommand { get; }

    public ICommand VoiceBanPlayerCommand { get; }

    public ICommand VoiceUnbanPlayerCommand { get; }

    public ServerRuntimeSnapshot RuntimeSnapshot
    {
        get => _runtimeSnapshot;
        private set
        {
            if (SetProperty(ref _runtimeSnapshot, value))
            {
                RaiseRuntimeSnapshotProperties();
                RaiseCommandCanExecuteChanged();
                RaiseServerIniStateChanged();
                RaisePlayerCommandCanExecuteChanged();
            }
        }
    }

    public SystemResourceSnapshot SystemResourceSnapshot
    {
        get => _systemResourceSnapshot;
        private set
        {
            if (SetProperty(ref _systemResourceSnapshot, value))
            {
                RaiseSystemResourceProperties();
            }
        }
    }

    public string ConsoleOutput
    {
        get => _consoleOutput;
        private set => SetProperty(ref _consoleOutput, value);
    }

    public string ConsoleCommandText
    {
        get => _consoleCommandText;
        set
        {
            if (SetProperty(ref _consoleCommandText, value))
            {
                if (!_isApplyingConsoleCommandHistory)
                {
                    ResetConsoleCommandHistoryNavigation();
                }

                OnPropertyChanged(nameof(CanSendConsoleCommand));
                _sendConsoleCommandCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string QuickCommandNameInput
    {
        get => _quickCommandNameInput;
        set => SetProperty(ref _quickCommandNameInput, value);
    }

    public string QuickCommandTextInput
    {
        get => _quickCommandTextInput;
        set
        {
            if (SetProperty(ref _quickCommandTextInput, value))
            {
                OnPropertyChanged(nameof(CanSaveQuickCommand));
                _saveQuickCommandCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string QuickCommandStatusMessage
    {
        get => _quickCommandStatusMessage;
        private set => SetProperty(ref _quickCommandStatusMessage, value);
    }

    public string QuickCommandSaveButtonText => _editingQuickCommand is null
        ? "新增快捷命令"
        : "保存快捷命令";

    public string LaunchPreview
    {
        get => _launchPreview;
        private set => SetProperty(ref _launchPreview, value);
    }

    public string SettingsStatusMessage
    {
        get => _settingsStatusMessage;
        private set => SetProperty(ref _settingsStatusMessage, value);
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    public string ServerIniSearchText
    {
        get => _serverIniSearchText;
        set
        {
            if (SetProperty(ref _serverIniSearchText, value))
            {
                ApplyServerIniFilter();
            }
        }
    }

    public string ServerIniStatusMessage
    {
        get => _serverIniStatusMessage;
        private set => SetProperty(ref _serverIniStatusMessage, value);
    }

    public string ServerIniFilePath
    {
        get => _serverIniFilePath;
        private set => SetProperty(ref _serverIniFilePath, value);
    }

    public string BackupStatusMessage
    {
        get => _backupStatusMessage;
        private set => SetProperty(ref _backupStatusMessage, value);
    }

    public string BackupProgressMessage
    {
        get => _backupProgressMessage;
        private set => SetProperty(ref _backupProgressMessage, value);
    }

    public string ManualBackupNoteInput
    {
        get => _manualBackupNoteInput;
        set => SetProperty(ref _manualBackupNoteInput, value);
    }

    public string BackupRetentionCountInput
    {
        get => _backupRetentionCountInput;
        set
        {
            if (!SetProperty(ref _backupRetentionCountInput, value))
            {
                return;
            }

            if (TryGetBackupRetentionCount(out var retentionCount))
            {
                _settings.BackupRetentionCount = retentionCount;
                _appSettingsService.Save(_settings);
                BackupProgressMessage = $"当前最多保留 {retentionCount} 个备份。";
            }
            else
            {
                BackupProgressMessage = "备份保留数量必须是大于 0 的整数。";
            }

            RaiseBackupCommandCanExecuteChanged();
        }
    }

    public bool EnableScheduledBackup
    {
        get => _settings.EnableScheduledBackup;
        set
        {
            if (_settings.EnableScheduledBackup == value)
            {
                return;
            }

            _settings.EnableScheduledBackup = value;
            _appSettingsService.Save(_settings);
            OnPropertyChanged();
            ConfigureScheduledBackupTimer();
        }
    }

    public string ScheduledBackupIntervalMinutesInput
    {
        get => _scheduledBackupIntervalMinutesInput;
        set
        {
            if (!SetProperty(ref _scheduledBackupIntervalMinutesInput, value))
            {
                return;
            }

            if (TryGetScheduledBackupIntervalMinutes(out var intervalMinutes))
            {
                _settings.ScheduledBackupIntervalMinutes = intervalMinutes;
                _appSettingsService.Save(_settings);
                ConfigureScheduledBackupTimer();
            }
            else
            {
                _scheduledBackupTimer.Stop();
                ScheduledBackupStatusText = "计划备份间隔必须是大于等于 1 的整数分钟。";
            }
        }
    }

    public bool SaveWorldBeforeScheduledBackup
    {
        get => _settings.SaveWorldBeforeScheduledBackup;
        set
        {
            if (_settings.SaveWorldBeforeScheduledBackup == value)
            {
                return;
            }

            _settings.SaveWorldBeforeScheduledBackup = value;
            _appSettingsService.Save(_settings);
            OnPropertyChanged();
        }
    }

    public string ScheduledBackupSaveMaxWaitSecondsInput
    {
        get => _scheduledBackupSaveMaxWaitSecondsInput;
        set
        {
            if (!SetProperty(ref _scheduledBackupSaveMaxWaitSecondsInput, value))
            {
                return;
            }

            if (TryGetScheduledBackupSaveMaxWaitSeconds(out var maxWaitSeconds))
            {
                _settings.ScheduledBackupSaveMaxWaitSeconds = maxWaitSeconds;
                _appSettingsService.Save(_settings);
            }
            else
            {
                ScheduledBackupStatusText = "保存完成日志最大等待时间必须是大于等于 10 的整数秒。";
            }
        }
    }

    public string ScheduledBackupSaveCompletionKeywordsInput
    {
        get => _scheduledBackupSaveCompletionKeywordsInput;
        set
        {
            if (!SetProperty(ref _scheduledBackupSaveCompletionKeywordsInput, value))
            {
                return;
            }

            if (TryGetScheduledBackupSaveCompletionKeywords(out _))
            {
                _settings.ScheduledBackupSaveCompletionKeywords = _scheduledBackupSaveCompletionKeywordsInput.Trim();
                _appSettingsService.Save(_settings);
            }
            else
            {
                ScheduledBackupStatusText = "保存完成日志关键字不能为空。";
            }
        }
    }

    public string ScheduledBackupStatusText
    {
        get => _scheduledBackupStatusText;
        private set => SetProperty(ref _scheduledBackupStatusText, value);
    }

    public bool StartServerAfterRestore
    {
        get => _settings.StartServerAfterRestore;
        set
        {
            if (_settings.StartServerAfterRestore == value)
            {
                return;
            }

            _settings.StartServerAfterRestore = value;
            _appSettingsService.Save(_settings);
            OnPropertyChanged();
        }
    }

    public BackupItemViewModel? SelectedBackup
    {
        get => _selectedBackup;
        set
        {
            if (SetProperty(ref _selectedBackup, value))
            {
                OnPropertyChanged(nameof(SelectedBackupSummary));
                OnPropertyChanged(nameof(SelectedBackupDetails));
                OnPropertyChanged(nameof(SelectedBackupName));
                OnPropertyChanged(nameof(CanExecuteRestore));
                RaiseBackupCommandCanExecuteChanged();
            }
        }
    }

    public string PlayerStatusMessage
    {
        get => _playerStatusMessage;
        private set => SetProperty(ref _playerStatusMessage, value);
    }

    public string PlayerSearchText
    {
        get => _playerSearchText;
        set
        {
            if (SetProperty(ref _playerSearchText, value))
            {
                RefreshPlayerCollectionView();
            }
        }
    }

    public PlayerItemViewModel? SelectedPlayer
    {
        get => _selectedPlayer;
        set
        {
            if (SetProperty(ref _selectedPlayer, value))
            {
                if (value is not null)
                {
                    var matchedOption = PlayerAccessLevelOptions.FirstOrDefault(option => option.Level == value.AccessLevel);
                    if (matchedOption is not null)
                    {
                        _selectedPlayerAccessLevel = matchedOption;
                        OnPropertyChanged(nameof(SelectedPlayerAccessLevel));
                    }
                }

                OnPropertyChanged(nameof(HasSelectedPlayer));
                RaiseSelectedPlayerDisplayStateChanged();
                RaisePlayerCommandCanExecuteChanged();
            }
        }
    }

    public PlayerAccessLevelOption? SelectedPlayerAccessLevel
    {
        get => _selectedPlayerAccessLevel;
        set
        {
            if (SetProperty(ref _selectedPlayerAccessLevel, value))
            {
                RaisePlayerCommandCanExecuteChanged();
            }
        }
    }

    public string PlayerItemScript
    {
        get => _playerItemScript;
        set
        {
            if (SetProperty(ref _playerItemScript, value))
            {
                RaisePlayerCommandCanExecuteChanged();
            }
        }
    }

    public string PlayerItemCountInput
    {
        get => _playerItemCountInput;
        set
        {
            if (SetProperty(ref _playerItemCountInput, value))
            {
                RaisePlayerCommandCanExecuteChanged();
            }
        }
    }

    public PlayerSkillOption? SelectedPlayerSkill
    {
        get => _selectedPlayerSkill;
        set
        {
            if (SetProperty(ref _selectedPlayerSkill, value))
            {
                RaisePlayerCommandCanExecuteChanged();
            }
        }
    }

    public string PlayerXpAmountInput
    {
        get => _playerXpAmountInput;
        set
        {
            if (SetProperty(ref _playerXpAmountInput, value))
            {
                RaisePlayerCommandCanExecuteChanged();
            }
        }
    }

    public string PlayerKickReasonInput
    {
        get => _playerKickReasonInput;
        set => SetProperty(ref _playerKickReasonInput, value);
    }

    public string PlayerBanReasonInput
    {
        get => _playerBanReasonInput;
        set => SetProperty(ref _playerBanReasonInput, value);
    }

    public bool ShowOnlyOnlinePlayers
    {
        get => _showOnlyOnlinePlayers;
        set
        {
            if (SetProperty(ref _showOnlyOnlinePlayers, value))
            {
                RefreshPlayerCollectionView();
            }
        }
    }

    public bool ShowOnlyModifiedServerOptions
    {
        get => _showOnlyModifiedServerOptions;
        set
        {
            if (SetProperty(ref _showOnlyModifiedServerOptions, value))
            {
                ApplyServerIniFilter();
            }
        }
    }

    public string ServerNameInput
    {
        get => _serverNameInput;
        set => UpdateSettingsField(ref _serverNameInput, value);
    }

    public string InstallDirectoryInput
    {
        get => _installDirectoryInput;
        set => UpdateSettingsField(ref _installDirectoryInput, value);
    }

    public string CacheDirectoryInput
    {
        get => _cacheDirectoryInput;
        set => UpdateSettingsField(ref _cacheDirectoryInput, value);
    }

    public string MinMemoryGbInput
    {
        get => _minMemoryGbInput;
        set => UpdateSettingsField(ref _minMemoryGbInput, value);
    }

    public string MaxMemoryGbInput
    {
        get => _maxMemoryGbInput;
        set => UpdateSettingsField(ref _maxMemoryGbInput, value);
    }

    public string DefaultPortInput
    {
        get => _defaultPortInput;
        set => UpdateSettingsField(ref _defaultPortInput, value);
    }

    public string UdpPortInput
    {
        get => _udpPortInput;
        set => UpdateSettingsField(ref _udpPortInput, value);
    }

    public string MaxPlayersInput
    {
        get => _maxPlayersInput;
        set => UpdateSettingsField(ref _maxPlayersInput, value);
    }

    public bool CanStartServer => RuntimeSnapshot.Status is ServerStatus.Stopped or ServerStatus.Error;

    public bool CanStopServer => RuntimeSnapshot.Status is ServerStatus.Starting or ServerStatus.Running;

    public bool CanRestartServer => RuntimeSnapshot.Status is ServerStatus.Running;

    public bool CanSendConsoleCommand => CanStopServer && !string.IsNullOrWhiteSpace(ConsoleCommandText);

    public bool CanOpenServerLogFile => File.Exists(ResolvePrimaryServerLogFilePath());

    public bool CanOpenServerLogFolder => Directory.Exists(ResolvePrimaryServerLogFolderPath());

    public bool CanClearConsoleDisplay => ConsoleLogEntries.Count > 0;

    public bool CanSaveSettings => string.IsNullOrWhiteSpace(ValidationSummary);

    public bool CanSaveServerIni => AllServerOptions.Any(item => item.IsModified);

    public bool CanReloadServerOptions => RuntimeSnapshot.Status is ServerStatus.Starting or ServerStatus.Running;

    public bool CanCreateManualBackup => !_isBackupBusy && TryGetBackupRetentionCount(out _);

    public bool CanRestoreSelectedBackup => !_isBackupBusy &&
                                            TryGetBackupRetentionCount(out _) &&
                                            SelectedBackup is not null &&
                                            SelectedBackup.CanRestore &&
                                            RuntimeSnapshot.Status is ServerStatus.Stopped or ServerStatus.Error;

    public bool CanOpenBackupRootFolder => Directory.Exists(GetBackupRootDirectory());

    public bool CanOpenSelectedBackupFolder => SelectedBackup is not null && Directory.Exists(SelectedBackup.DirectoryPath);

    public bool CanDeleteSelectedBackup => !_isBackupBusy && SelectedBackup is not null && Directory.Exists(SelectedBackup.DirectoryPath);

    public bool CanDeleteMarkedBackups => !_isBackupBusy && RecentBackups.Any(item => item.IsMarkedForDeletion);

    public bool CanManagePlayers => RuntimeSnapshot.Status is ServerStatus.Starting or ServerStatus.Running;

    public bool CanSaveQuickCommand => !string.IsNullOrWhiteSpace(QuickCommandTextInput);

    public bool TryNavigateConsoleCommandHistory(int direction)
    {
        if (_consoleCommandHistory.Count == 0 || direction == 0)
        {
            return false;
        }

        if (direction < 0)
        {
            if (_consoleCommandHistoryIndex < 0)
            {
                _consoleCommandDraft = ConsoleCommandText;
                _consoleCommandHistoryIndex = _consoleCommandHistory.Count - 1;
            }
            else if (_consoleCommandHistoryIndex > 0)
            {
                _consoleCommandHistoryIndex--;
            }
        }
        else
        {
            if (_consoleCommandHistoryIndex < 0)
            {
                return false;
            }

            if (_consoleCommandHistoryIndex < _consoleCommandHistory.Count - 1)
            {
                _consoleCommandHistoryIndex++;
            }
            else
            {
                _consoleCommandHistoryIndex = -1;
                ApplyConsoleCommandHistoryText(_consoleCommandDraft);
                return true;
            }
        }

        ApplyConsoleCommandHistoryText(_consoleCommandHistory[_consoleCommandHistoryIndex]);
        return true;
    }

    public bool HasSelectedPlayer => SelectedPlayer is not null;

    public bool CanApplyPlayerAccessLevel => CanManagePlayers && SelectedPlayer is not null && SelectedPlayerAccessLevel is not null;

    public bool CanGiveItemToPlayer => CanManagePlayers &&
                                       SelectedPlayer is not null &&
                                       !string.IsNullOrWhiteSpace(PlayerItemScript) &&
                                       int.TryParse(PlayerItemCountInput.Trim(), out var count) &&
                                       count > 0;

    public bool CanKickSelectedPlayer => CanManagePlayers && SelectedPlayer is not null;

    public bool CanBanSelectedPlayer => CanManagePlayers && SelectedPlayer is not null;

    public bool CanTeleportPlayerToPlayer => CanManagePlayers &&
                                             SelectedPlayer is not null &&
                                             Players.Any(player =>
                                                 player.IsOnline &&
                                                 !player.UserName.Equals(SelectedPlayer.UserName, StringComparison.OrdinalIgnoreCase));

    public bool CanGiveXpToPlayer => CanManagePlayers &&
                                     SelectedPlayer is not null &&
                                     SelectedPlayerSkill is not null &&
                                     int.TryParse(PlayerXpAmountInput.Trim(), out var xpAmount) &&
                                     xpAmount > 0;

    public string StatusText => RuntimeSnapshot.Status switch
    {
        ServerStatus.Starting => "启动中",
        ServerStatus.Running => "运行中",
        ServerStatus.Stopping => "停止中",
        ServerStatus.Error => "异常",
        _ => "未启动"
    };

    public string RuntimeDurationText => RuntimeSnapshot.Status is ServerStatus.Starting or ServerStatus.Running &&
                                         RuntimeSnapshot.StartedAt is not null
        ? $"运行时长：{FormatDuration(DateTime.Now - RuntimeSnapshot.StartedAt.Value)}"
        : "运行时长：未运行";

    public string RuntimeDurationValueText => RuntimeSnapshot.Status is ServerStatus.Starting or ServerStatus.Running &&
                                              RuntimeSnapshot.StartedAt is not null
        ? FormatDuration(DateTime.Now - RuntimeSnapshot.StartedAt.Value)
        : "未运行";

    public string LastStartedAtText => RuntimeSnapshot.StartedAt is null
        ? "最后启动：暂无记录"
        : $"最后启动：{RuntimeSnapshot.StartedAt.Value:yyyy-MM-dd HH:mm:ss}";

    public string LastStoppedAtText => RuntimeSnapshot.StoppedAt is null
        ? "最后停止：暂无记录"
        : $"最后停止：{RuntimeSnapshot.StoppedAt.Value:yyyy-MM-dd HH:mm:ss}";

    public string LastExitSummaryText => RuntimeSnapshot.LastExitCode is null
        ? "最后退出：暂无记录"
        : RuntimeSnapshot.LastExitCode == 0
            ? "最后退出：正常退出"
            : RuntimeSnapshot.LastExitedAt is null
                ? $"最后退出：异常退出，退出码 {RuntimeSnapshot.LastExitCode}"
                : $"最后退出：异常退出，退出码 {RuntimeSnapshot.LastExitCode}，时间 {RuntimeSnapshot.LastExitedAt.Value:yyyy-MM-dd HH:mm:ss}";

    public string MemorySummary => $"{Profile.MinMemoryMb / 1024.0:0.#} GB / {Profile.MaxMemoryMb / 1024.0:0.#} GB";

    public string WorldDirectoryPath => Path.Combine(Profile.CacheDirectory, "Saves", "Multiplayer", Profile.ServerName);

    public string NetworkSummary => $"默认端口：{Profile.DefaultPort} / UDP：{Profile.UdpPort} / 最大人数：{Profile.MaxPlayers}";

    public string DefaultPortText => Profile.DefaultPort.ToString();

    public string UdpPortRangeText => $"{Profile.UdpPort}-{Profile.UdpPort + 10}";

    public string ServerBranchText => _serverBranchText;

    public string ServerGameVersionText => _serverGameVersionText;

    public string ServerBuildIdText => _serverBuildIdText;

    public string ServerLastUpdatedText => _serverLastUpdatedText;

    public string BackupSummary => RuntimeSnapshot.LastBackupAt is null
        ? "暂无备份记录"
        : $"最近备份：{RuntimeSnapshot.LastBackupAt:yyyy-MM-dd HH:mm:ss}";

    public string ServerIniSummary => $"共 {AllServerOptions.Count} 项，当前显示 {VisibleServerOptions.Count} 项，已修改 {AllServerOptions.Count(item => item.IsModified)} 项";

    public string ModifiedServerOptionsSummaryText => $"已修改 {AllServerOptions.Count(item => item.IsModified)} 项";

    public string TotalServerOptionsSummaryText => $"共 {AllServerOptions.Count} 项";

    public string PlayerSummary => $"在线 {Players.Count(player => player.IsOnline)} 人 / 已记录 {Players.Count} 人 / 当前显示 {_visiblePlayerCount} 人";

    public string PlayerWorkspaceSummaryText => $"{Players.Count(player => player.IsOnline)} 在线 / {Players.Count} 档案";

    public string PlayerWorkspaceDetailText => _visiblePlayerCount >= Players.Count
        ? "当前显示全部玩家档案。"
        : $"筛选后显示 {_visiblePlayerCount} 名玩家。";

    public string OnlinePlayersMetricText => $"{RuntimeSnapshot.OnlinePlayerCount} / {Profile.MaxPlayers}";

    public string OnlinePlayersDetailText => _peakOnlinePlayerCount > 0
        ? $"历史峰值 {_peakOnlinePlayerCount} 人"
        : "历史峰值暂无记录";

    public string StorageUsageMetricText => FormatBytes(_cachedBackupSizeBytes);

    public string StorageUsageDetailText => $"{RecentBackups.Count} 个历史备份";

    public string BackupSearchText
    {
        get => _backupSearchText;
        set
        {
            if (SetProperty(ref _backupSearchText, value))
            {
                BackupCollectionView.Refresh();
            }
        }
    }

    public string SelectedBackupName => SelectedBackup?.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss") ?? "未选择";

    public bool IsRestoreConfirmed
    {
        get => _isRestoreConfirmed;
        set
        {
            if (SetProperty(ref _isRestoreConfirmed, value))
            {
                OnPropertyChanged(nameof(CanExecuteRestore));
            }
        }
    }

    public bool CanExecuteRestore => IsRestoreConfirmed && !_isBackupBusy && CanRestoreSelectedBackup;

    public string CpuUsagePercentText => !SystemResourceSnapshot.IsAvailable
        ? "不可用"
        : SystemResourceSnapshot.HasCpuSample
            ? $"{SystemResourceSnapshot.CpuUsagePercent:0.#}%"
            : "等待采样";

    public double CpuUsageBarValue => SystemResourceSnapshot.IsAvailable && SystemResourceSnapshot.HasCpuSample
        ? SystemResourceSnapshot.CpuUsagePercent
        : 0d;

    public string MemoryUsagePercentText => !SystemResourceSnapshot.IsAvailable || SystemResourceSnapshot.MemoryTotalBytes <= 0
        ? "不可用"
        : $"{SystemResourceSnapshot.MemoryUsagePercent:0.#}%";

    public double MemoryUsageBarValue => SystemResourceSnapshot.IsAvailable
        ? SystemResourceSnapshot.MemoryUsagePercent
        : 0d;

    public string MemoryUsageDetailText => !SystemResourceSnapshot.IsAvailable || SystemResourceSnapshot.MemoryTotalBytes <= 0
        ? HardwarePreviewStatusText
        : $"{FormatBytes(SystemResourceSnapshot.MemoryUsedBytes)} / {FormatBytes(SystemResourceSnapshot.MemoryTotalBytes)}";

    public string IoUsagePercentText => !SystemResourceSnapshot.IsAvailable
        ? "不可用"
        : SystemResourceSnapshot.HasIoSample
            ? $"{SystemResourceSnapshot.IoUsagePercent:0.#}%"
            : "等待采样";

    public double IoUsageBarValue => SystemResourceSnapshot.IsAvailable && SystemResourceSnapshot.HasIoSample
        ? SystemResourceSnapshot.IoUsagePercent
        : 0d;

    public string IoUsageDetailText => !SystemResourceSnapshot.IsAvailable
        ? HardwarePreviewStatusText
        : !SystemResourceSnapshot.HasIoSample
            ? "正在建立采样基线..."
            : SystemResourceSnapshot.IoBytesPerSecond <= 0
                ? "0 B/s"
                : $"{FormatBytes((long)SystemResourceSnapshot.IoBytesPerSecond)}/s";

    public string HardwarePreviewStatusText => !SystemResourceSnapshot.IsAvailable
        ? (string.IsNullOrWhiteSpace(SystemResourceSnapshot.FailureReason)
            ? "服务器未运行，暂无硬件采样。"
            : SystemResourceSnapshot.FailureReason)
        : !SystemResourceSnapshot.HasCpuSample || !SystemResourceSnapshot.HasIoSample
            ? "正在建立硬件采样基线..."
            : "已连接当前服务器进程，正在实时采样。";

    public string SelectedPlayerSummary => SelectedPlayer is null
        ? "尚未选择玩家。"
        : $"{SelectedPlayer.UserName} · {SelectedPlayer.TaglineText}";

    public string SelectedPlayerProfileHintText => SelectedPlayer is null
        ? "请选择左侧玩家后查看详情、权限和日志。"
        : $"{SelectedPlayer.StatusDetailText} · {SelectedPlayer.AccountStateText}";

    public string SelectedPlayerAccessMetricText => SelectedPlayer?.AccessLevelText ?? "--";

    public string SelectedPlayerAccessMetricDetailText => SelectedPlayer is null
        ? "选择玩家后查看权限级别。"
        : SelectedPlayer.IsBanned
            ? "该账号当前处于封禁状态。"
            : "可以直接在下方调整访问级别。";

    public string SelectedPlayerLastSeenMetricText => SelectedPlayer?.RelativeLastSeenText ?? "--";

    public string SelectedPlayerLastSeenMetricDetailText => SelectedPlayer is null
        ? "选择玩家后查看最近活动。"
        : SelectedPlayer.LastSeenText;

    public string SelectedPlayerSourceText => SelectedPlayer?.DataSourceText ?? "未选择玩家";

    public string SelectedPlayerAccountStateText => SelectedPlayer?.AccountStateText ?? "未选择玩家";

    public string SelectedPlayerDetailNoteText => SelectedPlayer?.DetailNoteText ?? "请选择玩家后查看备注与档案说明。";

    public string PlayerActionSummary => PlayerActionLogs.Count == 0
        ? "暂无玩家操作回显。"
        : $"最近记录 {PlayerActionLogs.Count} 条玩家操作回显";

    public string BackupActionSummary => BackupOperationLogs.Count == 0
        ? "暂无备份操作记录。"
        : $"最近记录 {BackupOperationLogs.Count} 条备份操作";

    public string SelectedBackupSummary => SelectedBackup is null
        ? "尚未选择备份。"
        : $"{SelectedBackup.Name} | {SelectedBackup.Type} | {SelectedBackup.StatusText} | {SelectedBackup.CreatedAt:yyyy-MM-dd HH:mm:ss}";

    public string SelectedBackupDetails => SelectedBackup is null
        ? "尚未选择备份。"
        : $"名称：{SelectedBackup.Name}\n类型：{SelectedBackup.Type}\n状态：{SelectedBackup.StatusText}\n校验详情：{SelectedBackup.ValidationDetail}\n创建时间：{SelectedBackup.CreatedAt:yyyy-MM-dd HH:mm:ss}\n大小：{SelectedBackup.SizeText}\n备注：{SelectedBackup.Note}\n备份目录：{SelectedBackup.DirectoryPath}\nServer 目录：{FormatExists(SelectedBackup.ServerDirectoryExists)}\nWorld 目录：{FormatExists(SelectedBackup.WorldDirectoryExists)}\ndb 目录：{FormatExists(SelectedBackup.DbDirectoryExists)}\n来源服务器：{SelectedBackup.ServerName}\n来源缓存目录：{SelectedBackup.SourceCacheDirectory}";

    private void StartServer()
    {
        _ = StartServerAsync();
    }

    private async Task StartServerAsync()
    {
        try
        {
            var launchSettings = _serverLaunchSettingsBuilder.Build(Profile);
            LaunchPreview = launchSettings.DisplayCommandLine;
            await _serverProcessService.StartAsync(launchSettings);
            RefreshServerVersionMetadata();
        }
        catch (Exception ex)
        {
            RuntimeSnapshot = CloneRuntimeSnapshot(snapshot =>
            {
                snapshot.Status = ServerStatus.Error;
                snapshot.LastErrorSummary = ex.Message;
            });

            AppendConsoleLine($"ERROR: 启动失败：{ex.Message}");
        }
    }

    private void StopServer()
    {
        _ = _serverProcessService.StopAsync();
        RefreshServerVersionMetadata();
    }

    private void RestartServer()
    {
        _ = RestartServerAsync();
    }

    private async Task RestartServerAsync()
    {
        try
        {
            var launchSettings = _serverLaunchSettingsBuilder.Build(Profile);
            LaunchPreview = launchSettings.DisplayCommandLine;
            await _serverProcessService.RestartAsync(launchSettings);
            RefreshServerVersionMetadata();
        }
        catch (Exception ex)
        {
            AppendConsoleLine($"ERROR: 重启失败：{ex.Message}");
        }
    }

    private void SaveWorld()
    {
        _ = _serverProcessService.SendCommandAsync("save");
    }


    private void OnSnapshotChanged(object? sender, ServerRuntimeSnapshot snapshot)
    {
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            RuntimeSnapshot = snapshot;
            UpdatePeakOnlinePlayerCount(snapshot.OnlinePlayerCount);
            RefreshSystemResourceSnapshot();
            RefreshServerVersionMetadata();
        });
    }

    private void OnRuntimeStatusTimerTick(object? sender, EventArgs e)
    {
        if (RuntimeSnapshot.Status is not (ServerStatus.Starting or ServerStatus.Running))
        {
            RefreshSystemResourceSnapshot();
            return;
        }

        OnPropertyChanged(nameof(RuntimeDurationText));
        OnPropertyChanged(nameof(RuntimeDurationValueText));
        RefreshSystemResourceSnapshot();
    }

    private void OnConsoleOutputReceived(object? sender, string line)
    {
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            AppendConsoleLine(line);
            CapturePlayerRefreshLine(line);
            CaptureScheduledBackupSaveCompletion(line);
            if (line.Contains("version=", StringComparison.OrdinalIgnoreCase))
            {
                RefreshServerVersionMetadata();
            }
        });
    }

    private void CaptureScheduledBackupSaveCompletion(string line)
    {
        var completionSource = _scheduledBackupSaveCompletionSource;
        if (completionSource is null || _activeScheduledBackupSaveCompletionKeywords.Length == 0)
        {
            return;
        }

        if (_activeScheduledBackupSaveCompletionKeywords.Any(keyword =>
                line.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        {
            completionSource.TrySetResult(line.Trim());
        }
    }

    private void OnServerOptionItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ServerOptionItemViewModel.Value) ||
            e.PropertyName == nameof(ServerOptionItemViewModel.IsModified))
        {
            if (sender is ServerOptionItemViewModel item &&
                (item.Key.Equals("WorkshopItems", StringComparison.OrdinalIgnoreCase) ||
                 item.Key.Equals("Mods", StringComparison.OrdinalIgnoreCase) ||
                 item.Key.Equals("Map", StringComparison.OrdinalIgnoreCase)))
            {
                SyncWorkshopTextsFromCurrentIni();
            }

            RaiseServerIniStateChanged();
        }
    }

    private void OnPlayerItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerItemViewModel.IsOnline) ||
            e.PropertyName == nameof(PlayerItemViewModel.AccessLevel) ||
            e.PropertyName == nameof(PlayerItemViewModel.LastSeenAt) ||
            e.PropertyName == nameof(PlayerItemViewModel.Note))
        {
            RefreshPlayerCollectionView();
        }

        if (sender is PlayerItemViewModel player &&
            SelectedPlayer is not null &&
            ReferenceEquals(player, SelectedPlayer))
        {
            RaiseSelectedPlayerDisplayStateChanged();
        }
    }

    private void OnBackupItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BackupItemViewModel.IsMarkedForDeletion))
        {
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private void OpenServerLogFile()
    {
        var logFilePath = ResolvePrimaryServerLogFilePath();
        if (!File.Exists(logFilePath))
        {
            MessageBox.Show(
                $"未找到服务器原生日志文件。\n当前尝试路径：{logFilePath}",
                "打开日志文件",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = logFilePath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"打开日志文件失败：{ex.Message}",
                "打开日志文件",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void RefreshServerVersionMetadata()
    {
        var branchText = "未识别";
        var buildIdText = "未识别";
        var lastUpdatedText = "未识别";
        var versionText = "尚未从日志识别到版本";

        try
        {
            var appManifestPath = ResolveDedicatedServerManifestPath();
            if (!string.IsNullOrWhiteSpace(appManifestPath) && File.Exists(appManifestPath))
            {
                var manifestValues = ParseAcfKeyValues(appManifestPath);
                branchText = ResolveServerBranchText(manifestValues);

                if (manifestValues.TryGetValue("buildid", out var buildId) && !string.IsNullOrWhiteSpace(buildId))
                {
                    buildIdText = buildId;
                }

                if (manifestValues.TryGetValue("lastupdated", out var lastUpdatedRaw) &&
                    long.TryParse(lastUpdatedRaw, out var unixTimestamp) &&
                    unixTimestamp > 0)
                {
                    lastUpdatedText = DateTimeOffset
                        .FromUnixTimeSeconds(unixTimestamp)
                        .ToLocalTime()
                        .ToString("yyyy-MM-dd HH:mm:ss");
                }
            }

            var logFilePath = ResolvePrimaryServerLogFilePath();
            if (File.Exists(logFilePath))
            {
                var detectedVersion = DetectServerVersionFromLog(logFilePath);
                if (!string.IsNullOrWhiteSpace(detectedVersion))
                {
                    versionText = detectedVersion;
                }
            }
        }
        catch
        {
            // 版本信息读取失败时保留当前已识别结果，不阻断界面。
        }

        SetServerVersionMetadata(branchText, versionText, buildIdText, lastUpdatedText);
    }

    private void SetServerVersionMetadata(string branchText, string versionText, string buildIdText, string lastUpdatedText)
    {
        var changed = false;

        if (!string.Equals(_serverBranchText, branchText, StringComparison.Ordinal))
        {
            _serverBranchText = branchText;
            changed = true;
        }

        if (!string.Equals(_serverGameVersionText, versionText, StringComparison.Ordinal))
        {
            _serverGameVersionText = versionText;
            changed = true;
        }

        if (!string.Equals(_serverBuildIdText, buildIdText, StringComparison.Ordinal))
        {
            _serverBuildIdText = buildIdText;
            changed = true;
        }

        if (!string.Equals(_serverLastUpdatedText, lastUpdatedText, StringComparison.Ordinal))
        {
            _serverLastUpdatedText = lastUpdatedText;
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        OnPropertyChanged(nameof(ServerBranchText));
        OnPropertyChanged(nameof(ServerGameVersionText));
        OnPropertyChanged(nameof(ServerBuildIdText));
        OnPropertyChanged(nameof(ServerLastUpdatedText));
    }

    private string ResolveDedicatedServerManifestPath()
    {
        if (string.IsNullOrWhiteSpace(Profile.InstallDirectory))
        {
            return string.Empty;
        }

        var candidatePaths = new List<string>();
        var nestedSteamAppsManifestPath = Path.Combine(Profile.InstallDirectory, "steamapps", $"appmanifest_{DedicatedServerAppId}.acf");
        candidatePaths.Add(nestedSteamAppsManifestPath);

        var installDirectoryInfo = new DirectoryInfo(Profile.InstallDirectory);
        var commonDirectory = installDirectoryInfo.Parent;
        if (commonDirectory is not null && commonDirectory.Name.Equals("common", StringComparison.OrdinalIgnoreCase))
        {
            var steamAppsDirectory = commonDirectory.Parent;
            if (steamAppsDirectory is not null)
            {
                candidatePaths.Add(Path.Combine(steamAppsDirectory.FullName, $"appmanifest_{DedicatedServerAppId}.acf"));
            }
        }

        return candidatePaths
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(File.Exists) ?? string.Empty;
    }

    private static Dictionary<string, string> ParseAcfKeyValues(string filePath)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in File.ReadLines(filePath))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var match = AcfKeyValueRegex.Match(line);
            if (!match.Success)
            {
                continue;
            }

            values[match.Groups["key"].Value] = match.Groups["value"].Value;
        }

        return values;
    }

    private static string ResolveServerBranchText(IReadOnlyDictionary<string, string> manifestValues)
    {
        if (manifestValues.TryGetValue("betakey", out var betaKey) && !string.IsNullOrWhiteSpace(betaKey))
        {
            return betaKey.Equals("unstable", StringComparison.OrdinalIgnoreCase)
                ? "unstable（Build 42 测试分支）"
                : $"{betaKey}（测试分支）";
        }

        return "stable（默认稳定分支）";
    }

    private static string DetectServerVersionFromLog(string logFilePath)
    {
        foreach (var rawLine in File.ReadLines(logFilePath))
        {
            var match = ServerVersionRegex.Match(rawLine);
            if (match.Success)
            {
                return match.Groups["version"].Value;
            }
        }

        return string.Empty;
    }

    private void OpenServerLogFolder()
    {
        var logFilePath = ResolvePrimaryServerLogFilePath();
        var folderPath = ResolvePrimaryServerLogFolderPath();

        try
        {
            if (File.Exists(logFilePath))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{logFilePath}\"",
                    UseShellExecute = true
                });
                return;
            }

            if (!Directory.Exists(folderPath))
            {
                MessageBox.Show(
                    $"未找到日志目录。\n当前尝试路径：{folderPath}",
                    "打开日志文件夹",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{folderPath}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"打开日志文件夹失败：{ex.Message}",
                "打开日志文件夹",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ClearConsoleDisplay()
    {
        _consoleBuffer.Clear();
        ConsoleLogEntries.Clear();
        ConsoleOutput = string.Empty;
        RaiseConsoleViewCommandCanExecuteChanged();
    }

    private void OpenConsoleWorkspace()
    {
        SelectedWorkspacePage = WorkspacePage.Console;
    }

    private void AppendConsoleLine(string line)
    {
        _consoleBuffer.AppendLine(line);

        if (_consoleBuffer.Length > 48000)
        {
            _consoleBuffer.Remove(0, Math.Min(8000, _consoleBuffer.Length));
        }

        ConsoleLogEntries.Add(CreateConsoleLogEntry(line));
        if (ConsoleLogEntries.Count > MaxConsoleLogEntryCount)
        {
            var removeCount = Math.Min(ConsoleLogTrimBatchSize, ConsoleLogEntries.Count);
            for (var index = 0; index < removeCount; index++)
            {
                ConsoleLogEntries.RemoveAt(0);
            }
        }

        ConsoleOutput = _consoleBuffer.ToString();
        RaiseConsoleViewCommandCanExecuteChanged();
    }

    private string ResolvePrimaryServerLogFilePath()
    {
        if (string.IsNullOrWhiteSpace(Profile.CacheDirectory))
        {
            return string.Empty;
        }

        var serverConsolePath = Path.Combine(Profile.CacheDirectory, "server-console.txt");
        if (File.Exists(serverConsolePath))
        {
            return serverConsolePath;
        }

        var logsDirectory = Path.Combine(Profile.CacheDirectory, "Logs");
        if (!Directory.Exists(logsDirectory))
        {
            return serverConsolePath;
        }

        var latestDebugLog = Directory
            .EnumerateFiles(logsDirectory, "*_DebugLog-server.txt", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTime)
            .FirstOrDefault();

        return latestDebugLog ?? serverConsolePath;
    }

    private string ResolvePrimaryServerLogFolderPath()
    {
        if (string.IsNullOrWhiteSpace(Profile.CacheDirectory))
        {
            return string.Empty;
        }

        var logFilePath = ResolvePrimaryServerLogFilePath();
        if (File.Exists(logFilePath))
        {
            return Path.GetDirectoryName(logFilePath) ?? string.Empty;
        }

        var logsDirectory = Path.Combine(Profile.CacheDirectory, "Logs");
        return Directory.Exists(logsDirectory)
            ? logsDirectory
            : Profile.CacheDirectory;
    }

    private static ConsoleLogEntry CreateConsoleLogEntry(string line)
    {
        var timestampText = "--:--:--";
        var content = line.Trim();

        if (content.StartsWith("[", StringComparison.Ordinal))
        {
            var closingBracketIndex = content.IndexOf(']');
            if (closingBracketIndex > 1)
            {
                timestampText = content.Substring(1, closingBracketIndex - 1).Trim();
                content = content[(closingBracketIndex + 1)..].TrimStart();
            }
        }

        var trimmed = content.TrimStart();
        var level = "Default";
        var levelText = "SERVER";
        var messageText = trimmed;

        if (trimmed.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
        {
            level = "Error";
            levelText = "ERROR";
            messageText = trimmed["ERROR:".Length..].TrimStart();
        }
        else if (trimmed.StartsWith("ERR:", StringComparison.OrdinalIgnoreCase))
        {
            level = "Error";
            levelText = "ERROR";
            messageText = trimmed["ERR:".Length..].TrimStart();
        }
        else if (trimmed.StartsWith("WARN:", StringComparison.OrdinalIgnoreCase))
        {
            level = "Warning";
            levelText = "WARN";
            messageText = trimmed["WARN:".Length..].TrimStart();
        }
        else if (trimmed.StartsWith("WARNING", StringComparison.OrdinalIgnoreCase))
        {
            level = "Warning";
            levelText = "WARN";
            messageText = trimmed["WARNING".Length..].TrimStart(' ', ':');
        }
        else if (trimmed.StartsWith("INFO:", StringComparison.OrdinalIgnoreCase))
        {
            level = "Info";
            levelText = "INFO";
            messageText = trimmed["INFO:".Length..].TrimStart();
        }
        else if (trimmed.StartsWith(">", StringComparison.Ordinal))
        {
            level = "Command";
            levelText = "CMD";
            messageText = trimmed[1..].TrimStart();
        }
        else if (trimmed.Contains("command entered via server console", StringComparison.OrdinalIgnoreCase))
        {
            level = "Command";
            levelText = "CMD";
        }
        else if (trimmed.StartsWith("LOG  :", StringComparison.OrdinalIgnoreCase))
        {
            level = "Log";
            levelText = "LOG";
            messageText = trimmed["LOG  :".Length..].TrimStart();
        }
        else if (trimmed.Contains("backup", StringComparison.OrdinalIgnoreCase) ||
                 trimmed.Contains("snapshot", StringComparison.OrdinalIgnoreCase) ||
                 trimmed.Contains("saved", StringComparison.OrdinalIgnoreCase))
        {
            level = "Log";
            levelText = "SAVE";
        }

        return new ConsoleLogEntry
        {
            Text = line,
            Level = level,
            TimestampText = timestampText,
            LevelText = levelText,
            MessageText = string.IsNullOrWhiteSpace(messageText) ? trimmed : messageText
        };
    }

    private void BeginPlayerRefreshCapture()
    {
        _isPlayerRefreshPending = true;
        _playerRefreshCaptureLines.Clear();
        _playerRefreshRequestVersion++;
        _playerRefreshDebounceToken = 0;
    }

    private void CapturePlayerRefreshLine(string line)
    {
        if (!_isPlayerRefreshPending)
        {
            return;
        }

        _playerRefreshCaptureLines.Add(line);
        _playerRefreshDebounceToken++;

        var requestVersion = _playerRefreshRequestVersion;
        var debounceToken = _playerRefreshDebounceToken;
        _ = FinalizePlayerRefreshAsync(requestVersion, debounceToken);
    }

    private async Task FinalizePlayerRefreshAsync(int requestVersion, int debounceToken)
    {
        await Task.Delay(700);

        Application.Current.Dispatcher.Invoke(() =>
        {
            if (!_isPlayerRefreshPending ||
                requestVersion != _playerRefreshRequestVersion ||
                debounceToken != _playerRefreshDebounceToken)
            {
                return;
            }

            FinalizePlayerRefresh();
        });
    }

    private void FinalizePlayerRefresh()
    {
        _isPlayerRefreshPending = false;

        if (!PlayersCommandResponseParser.TryParse(_playerRefreshCaptureLines, out var playerNames))
        {
            PlayerStatusMessage = "未识别 players 回显，请确认服务器输出格式。";
            AppendPlayerActionLog("警告", "玩家列表", "未识别 players 回显，请检查服务器输出格式。");
            return;
        }

        ApplyPlayerRefreshResult(playerNames);
    }

    private void ApplyPlayerRefreshResult(IReadOnlyList<string> onlinePlayerNames)
    {
        var now = DateTime.Now;
        var onlineSet = new HashSet<string>(onlinePlayerNames, StringComparer.OrdinalIgnoreCase);

        foreach (var player in Players)
        {
            if (onlineSet.Contains(player.UserName))
            {
                player.MarkOnline();
            }
            else if (player.IsOnline)
            {
                player.MarkOffline(now);
            }
        }

        foreach (var playerName in onlinePlayerNames)
        {
            if (Players.Any(player => player.UserName.Equals(playerName, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            Players.Add(new PlayerItemViewModel(new PlayerRecord
            {
                UserName = playerName,
                IsOnline = true,
                AccessLevel = PlayerAccessLevel.None,
                LastSeenAt = now,
                IsBanned = false,
                IsFromWhitelist = false,
                IsFromWorldSave = false,
                IsRuntimeDiscovered = true,
                Note = "通过 players 命令自动发现"
            }));

            Players[^1].PropertyChanged += OnPlayerItemPropertyChanged;
        }

        SortPlayers();
        RuntimeSnapshot = CloneRuntimeSnapshot(snapshot => snapshot.OnlinePlayerCount = onlinePlayerNames.Count);
        UpdatePeakOnlinePlayerCount(onlinePlayerNames.Count);
        OnPropertyChanged(nameof(PlayerSummary));
        OnPropertyChanged(nameof(SelectedPlayerSummary));

        PlayerStatusMessage = onlinePlayerNames.Count == 0
            ? "当前没有在线玩家。"
            : $"已刷新在线玩家列表，共 {onlinePlayerNames.Count} 人在线。";
        AppendPlayerActionLog("信息", "玩家列表", PlayerStatusMessage);
    }

    private void LoadSettingsIntoInputs()
    {
        ServerNameInput = Profile.ServerName;
        InstallDirectoryInput = Profile.InstallDirectory;
        CacheDirectoryInput = Profile.CacheDirectory;
        MinMemoryGbInput = (Profile.MinMemoryMb / 1024.0).ToString("0.#");
        MaxMemoryGbInput = (Profile.MaxMemoryMb / 1024.0).ToString("0.#");
        DefaultPortInput = Profile.DefaultPort.ToString();
        UdpPortInput = Profile.UdpPort.ToString();
        MaxPlayersInput = Profile.MaxPlayers.ToString();
        SettingsStatusMessage = string.Empty;
    }

    private void UpdateSettingsField(ref string field, string value)
    {
        if (SetProperty(ref field, value))
        {
            EvaluateSettingsState();
        }
    }

    private void EvaluateSettingsState()
    {
        if (TryCreateProfileFromInputs(out var profile, out var errorMessage))
        {
            ValidationSummary = string.Empty;
            RefreshLaunchPreviewFromProfile(profile);
        }
        else
        {
            ValidationSummary = errorMessage;
            LaunchPreview = $"启动参数预览生成失败：{errorMessage}";
        }

        RaiseSettingsCommandCanExecuteChanged();
    }

    private void RefreshLaunchPreviewFromProfile(ServerProfile profile)
    {
        try
        {
            LaunchPreview = _serverLaunchSettingsBuilder.Build(profile).DisplayCommandLine;
        }
        catch (Exception ex)
        {
            LaunchPreview = $"启动参数预览生成失败：{ex.Message}";
        }
    }

    private void ApplyServerIniFilter()
    {
        VisibleServerOptions.Clear();

        IEnumerable<ServerOptionItemViewModel> items = AllServerOptions;
        if (_selectedServerIniPanelMode == ServerIniPanelMode.IniCategory &&
            !string.IsNullOrWhiteSpace(_selectedServerIniCategory))
        {
            items = items.Where(item => item.Category.Equals(_selectedServerIniCategory, StringComparison.OrdinalIgnoreCase));
        }

        if (ShowOnlyModifiedServerOptions)
        {
            items = items.Where(item => item.IsModified);
        }

        var keyword = ServerIniSearchText.Trim();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            items = items.Where(item =>
                item.Key.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                item.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                item.Category.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                item.Description.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                item.OriginalComment.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var item in items)
        {
            VisibleServerOptions.Add(item);
        }

        RaiseServerIniStateChanged();
    }

    private void SortPlayers()
    {
        var orderedPlayers = Players
            .OrderByDescending(player => player.IsOnline)
            .ThenBy(player => player.UserName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Players.Clear();
        foreach (var player in orderedPlayers)
        {
            Players.Add(player);
        }

        if (SelectedPlayer is not null)
        {
            SelectedPlayer = Players.FirstOrDefault(player =>
                player.UserName.Equals(SelectedPlayer.UserName, StringComparison.OrdinalIgnoreCase));
        }

        RefreshPlayerCollectionView();
    }

    private bool TryCreateProfileFromInputs(out ServerProfile profile, out string errorMessage)
    {
        profile = new ServerProfile();

        var serverName = ServerNameInput.Trim();
        if (string.IsNullOrWhiteSpace(serverName))
        {
            errorMessage = "服务器名不能为空。";
            return false;
        }

        var installDirectory = InstallDirectoryInput.Trim();
        if (string.IsNullOrWhiteSpace(installDirectory))
        {
            errorMessage = "服务器安装目录不能为空。";
            return false;
        }

        if (!Directory.Exists(installDirectory))
        {
            errorMessage = $"未找到服务器安装目录：{installDirectory}";
            return false;
        }

        var manifestPath = Path.Combine(installDirectory, "ProjectZomboid64.json");
        if (!File.Exists(manifestPath))
        {
            errorMessage = "安装目录中未找到 ProjectZomboid64.json。";
            return false;
        }

        var cacheDirectory = CacheDirectoryInput.Trim();
        if (string.IsNullOrWhiteSpace(cacheDirectory))
        {
            errorMessage = "缓存目录不能为空。";
            return false;
        }

        if (!double.TryParse(MinMemoryGbInput.Trim(), out var minMemoryGb) || minMemoryGb <= 0)
        {
            errorMessage = "最小内存必须是大于 0 的数字，单位为 GB。";
            return false;
        }

        if (!double.TryParse(MaxMemoryGbInput.Trim(), out var maxMemoryGb) || maxMemoryGb <= 0)
        {
            errorMessage = "最大内存必须是大于 0 的数字，单位为 GB。";
            return false;
        }

        var minMemoryMb = (int)Math.Round(minMemoryGb * 1024);
        var maxMemoryMb = (int)Math.Round(maxMemoryGb * 1024);
        if (maxMemoryMb < minMemoryMb)
        {
            errorMessage = "最大内存不能小于最小内存。";
            return false;
        }

        var totalPhysicalMemoryMb = GetTotalPhysicalMemoryMb();
        if (maxMemoryMb > totalPhysicalMemoryMb)
        {
            errorMessage = $"最大内存不能超过当前物理内存上限。当前物理内存约 {totalPhysicalMemoryMb / 1024.0:0.#} GB。";
            return false;
        }

        if (!int.TryParse(DefaultPortInput.Trim(), out var defaultPort) || defaultPort is <= 0 or > 65535)
        {
            errorMessage = "默认端口必须在 1 到 65535 之间。";
            return false;
        }

        if (!int.TryParse(UdpPortInput.Trim(), out var udpPort) || udpPort is <= 0 or > 65535)
        {
            errorMessage = "UDP 端口必须在 1 到 65535 之间。";
            return false;
        }

        if (!int.TryParse(MaxPlayersInput.Trim(), out var maxPlayers) || maxPlayers <= 0)
        {
            errorMessage = "最大人数必须是大于 0 的整数。";
            return false;
        }

        profile = new ServerProfile
        {
            ServerName = serverName,
            InstallDirectory = installDirectory,
            CacheDirectory = cacheDirectory,
            MinMemoryMb = minMemoryMb,
            MaxMemoryMb = maxMemoryMb,
            DefaultPort = defaultPort,
            UdpPort = udpPort,
            MaxPlayers = maxPlayers
        };

        errorMessage = string.Empty;
        return true;
    }

    private static int GetTotalPhysicalMemoryMb()
    {
        var memoryStatus = new MemoryStatusEx();
        if (!GlobalMemoryStatusEx(memoryStatus))
        {
            return int.MaxValue;
        }

        var totalPhysicalMemoryBytes = memoryStatus.TotalPhys;
        var totalPhysicalMemoryMb = totalPhysicalMemoryBytes / 1024d / 1024d;
        return (int)Math.Max(1, Math.Min(int.MaxValue, Math.Floor(totalPhysicalMemoryMb)));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx memoryStatus);

    [StructLayout(LayoutKind.Sequential)]
    private sealed class MemoryStatusEx
    {
        public MemoryStatusEx()
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>();
        }

        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    private PlayerItemViewModel? ResolveTargetPlayer(object? parameter)
    {
        return parameter as PlayerItemViewModel ?? SelectedPlayer;
    }

    private bool HasTargetPlayer(object? parameter)
    {
        return CanManagePlayers && ResolveTargetPlayer(parameter) is not null;
    }

    private static bool ConfirmAction(string title, string message)
    {
        return MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
    }

    private static string BuildKickCommand(string userName, string reason)
    {
        var command = $"kickuser {QuoteArgument(userName)}";
        if (!string.IsNullOrWhiteSpace(reason))
        {
            command += $" -r {QuoteArgument(reason.Trim())}";
        }

        return command;
    }

    private static string BuildBanCommand(string userName, string reason)
    {
        var command = $"banuser {QuoteArgument(userName)}";
        if (!string.IsNullOrWhiteSpace(reason))
        {
            command += $" -r {QuoteArgument(reason.Trim())}";
        }

        return command;
    }

    private static string QuoteArgument(string value)
    {
        var escaped = value.Replace("\"", "\\\"", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }

    private bool FilterPlayer(object obj)
    {
        if (obj is not PlayerItemViewModel player)
        {
            return false;
        }

        if (!MatchesPlayerFilterMode(player))
        {
            return false;
        }

        if (ShowOnlyOnlinePlayers && !player.IsOnline)
        {
            return false;
        }

        var keyword = PlayerSearchText.Trim();
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return true;
        }

        return player.UserName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
               player.AccessLevelText.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
               player.DataSourceText.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
               player.AccountStateText.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
               player.Note.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
               player.StatusText.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshPlayerCollectionView()
    {
        PlayerCollectionView.Refresh();
        _visiblePlayerCount = PlayerCollectionView.Cast<object>().Count();
        OnPropertyChanged(nameof(PlayerSummary));
        OnPropertyChanged(nameof(PlayerWorkspaceSummaryText));
        OnPropertyChanged(nameof(PlayerWorkspaceDetailText));
        OnPropertyChanged(nameof(PlayerActionSummary));
    }

    private void RaiseSelectedPlayerDisplayStateChanged()
    {
        OnPropertyChanged(nameof(SelectedPlayerSummary));
        OnPropertyChanged(nameof(SelectedPlayerProfileHintText));
        OnPropertyChanged(nameof(SelectedPlayerAccessMetricText));
        OnPropertyChanged(nameof(SelectedPlayerAccessMetricDetailText));
        OnPropertyChanged(nameof(SelectedPlayerLastSeenMetricText));
        OnPropertyChanged(nameof(SelectedPlayerLastSeenMetricDetailText));
        OnPropertyChanged(nameof(SelectedPlayerSourceText));
        OnPropertyChanged(nameof(SelectedPlayerAccountStateText));
        OnPropertyChanged(nameof(SelectedPlayerDetailNoteText));
    }

    private void AppendPlayerActionLog(string level, string category, string message)
    {
        PlayerActionLogs.Insert(0, new PlayerActionLogEntry
        {
            Timestamp = DateTime.Now,
            Level = level,
            Category = category,
            Message = message
        });

        while (PlayerActionLogs.Count > 40)
        {
            PlayerActionLogs.RemoveAt(PlayerActionLogs.Count - 1);
        }

        OnPropertyChanged(nameof(PlayerActionSummary));
    }

    private static string BuildPlayerActionSummary(string userName, string reason)
    {
        return string.IsNullOrWhiteSpace(reason)
            ? userName
            : $"{userName}，原因：{reason.Trim()}";
    }

    private string GetBackupRootDirectory()
    {
        return Path.Combine(Profile.CacheDirectory, "Backups", Profile.ServerName);
    }

    private void OpenFolderPath(string folderPath, string displayName)
    {
        try
        {
            if (!Directory.Exists(folderPath))
            {
                BackupStatusMessage = $"未找到{displayName}：{folderPath}";
                AppendBackupLog("警告", "打开目录", BackupStatusMessage);
                return;
            }

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{folderPath}\"",
                UseShellExecute = true
            });

            BackupStatusMessage = $"已打开{displayName}。";
            AppendBackupLog("信息", "打开目录", $"{displayName}：{folderPath}");
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"打开目录失败：{ex.Message}";
            AppendBackupLog("错误", "打开目录", BackupStatusMessage);
        }
    }

    private void RefreshBackupList()
    {
        foreach (var backup in RecentBackups)
        {
            backup.PropertyChanged -= OnBackupItemPropertyChanged;
        }

        var selectedDirectoryPath = SelectedBackup?.DirectoryPath;
        RecentBackups.Clear();
        foreach (var inspection in _backupService.InspectBackups(Profile))
        {
            var item = new BackupItemViewModel(inspection);
            item.PropertyChanged += OnBackupItemPropertyChanged;
            RecentBackups.Add(item);
        }

        if (!string.IsNullOrWhiteSpace(selectedDirectoryPath))
        {
            SelectedBackup = RecentBackups.FirstOrDefault(item =>
                item.DirectoryPath.Equals(selectedDirectoryPath, StringComparison.OrdinalIgnoreCase));
        }

        SelectedBackup ??= RecentBackups.FirstOrDefault();
        RefreshBackupSizeCacheAsync();
        OnPropertyChanged(nameof(StorageUsageDetailText));
        RaiseBackupCommandCanExecuteChanged();
    }

    private void RefreshBackupsWithStatusMessage()
    {
        RefreshBackupList();
        BackupStatusMessage = $"已刷新并校验 {RecentBackups.Count} 个备份。";
        BackupProgressMessage = "备份校验完成。";
        AppendBackupLog("信息", "备份校验", $"已刷新并校验 {RecentBackups.Count} 个备份。");
    }

    private void AppendBackupLog(BackupOperationLogEntry entry)
    {
        BackupOperationLogs.Insert(0, entry);
        while (BackupOperationLogs.Count > 60)
        {
            BackupOperationLogs.RemoveAt(BackupOperationLogs.Count - 1);
        }

        OnPropertyChanged(nameof(BackupActionSummary));
    }

    private void AppendBackupLog(string level, string operation, string message)
    {
        AppendBackupLog(new BackupOperationLogEntry
        {
            Timestamp = DateTime.Now,
            Level = level,
            Operation = operation,
            Message = message
        });
    }

    private bool TryGetBackupRetentionCount(out int retentionCount)
    {
        return int.TryParse(BackupRetentionCountInput, out retentionCount) && retentionCount > 0;
    }

    private bool TryGetScheduledBackupIntervalMinutes(out int intervalMinutes)
    {
        return int.TryParse(ScheduledBackupIntervalMinutesInput, out intervalMinutes) && intervalMinutes >= 1;
    }

    private bool TryGetScheduledBackupSaveMaxWaitSeconds(out int maxWaitSeconds)
    {
        return int.TryParse(ScheduledBackupSaveMaxWaitSecondsInput, out maxWaitSeconds) && maxWaitSeconds >= 10;
    }

    private bool TryGetScheduledBackupSaveCompletionKeywords(out string[] keywords)
    {
        keywords = ScheduledBackupSaveCompletionKeywordsInput
            .Split(['\r', '\n', ';', '；'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(keyword => !string.IsNullOrWhiteSpace(keyword))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return keywords.Length > 0;
    }

    private static string FormatExists(bool exists)
    {
        return exists ? "存在" : "不存在";
    }

    private ServerRuntimeSnapshot CloneRuntimeSnapshot(Action<ServerRuntimeSnapshot>? updateAction = null)
    {
        var clone = new ServerRuntimeSnapshot
        {
            Status = RuntimeSnapshot.Status,
            ProcessId = RuntimeSnapshot.ProcessId,
            OnlinePlayerCount = RuntimeSnapshot.OnlinePlayerCount,
            ControlMode = RuntimeSnapshot.ControlMode,
            LastErrorSummary = RuntimeSnapshot.LastErrorSummary,
            LastBackupAt = RuntimeSnapshot.LastBackupAt,
            StartedAt = RuntimeSnapshot.StartedAt,
            StoppedAt = RuntimeSnapshot.StoppedAt,
            LastExitedAt = RuntimeSnapshot.LastExitedAt,
            LastExitCode = RuntimeSnapshot.LastExitCode
        };

        updateAction?.Invoke(clone);
        return clone;
    }

    private void RefreshSystemResourceSnapshot()
    {
        var snapshot = RuntimeSnapshot.ProcessId is > 0
            ? _systemResourceMonitorService.Capture(RuntimeSnapshot)
            : SystemResourceSnapshot.Empty;

        if (!snapshot.IsAvailable)
        {
            _systemResourceMonitorService.Reset();
        }

        SystemResourceSnapshot = snapshot;
    }

    private void UpdatePeakOnlinePlayerCount(int onlinePlayerCount)
    {
        if (onlinePlayerCount > _peakOnlinePlayerCount)
        {
            _peakOnlinePlayerCount = onlinePlayerCount;
            OnPropertyChanged(nameof(OnlinePlayersDetailText));
        }
    }

    private void RefreshBackupSizeCacheAsync()
    {
        var backupPaths = RecentBackups
            .Where(b => Directory.Exists(b.DirectoryPath))
            .Select(b => b.DirectoryPath)
            .ToList();

        _ = Task.Run(() =>
        {
            long totalBytes = 0;
            foreach (var path in backupPaths)
            {
                totalBytes += SafeGetDirectorySize(path);
            }

            return totalBytes;
        }).ContinueWith(task =>
        {
            _cachedBackupSizeBytes = task.IsCompletedSuccessfully ? task.Result : 0L;
            OnPropertyChanged(nameof(StorageUsageMetricText));
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private long CalculateTotalBackupSizeBytes()
    {
        long totalBytes = 0;

        foreach (var backup in RecentBackups)
        {
            if (Directory.Exists(backup.DirectoryPath))
            {
                totalBytes += SafeGetDirectorySize(backup.DirectoryPath);
            }
        }

        return totalBytes;
    }

    private static long SafeGetDirectorySize(string directoryPath)
    {
        try
        {
            return Directory
                .EnumerateFiles(directoryPath, "*", SearchOption.AllDirectories)
                .Select(path => new FileInfo(path).Length)
                .Sum();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Backup] 目录大小计算失败 {directoryPath}: {ex.Message}");
            return 0L;
        }
    }

    private static string FormatDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            duration = TimeSpan.Zero;
        }

        return duration.TotalDays >= 1
            ? $"{(int)duration.TotalDays} 天 {duration.Hours:D2}:{duration.Minutes:D2}:{duration.Seconds:D2}"
            : $"{duration.Hours:D2}:{duration.Minutes:D2}:{duration.Seconds:D2}";
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB"];
        var value = Math.Max(0, bytes);
        var unitIndex = 0;
        double size = value;

        while (size >= 1024 && unitIndex < units.Length - 1)
        {
            size /= 1024;
            unitIndex++;
        }

        return $"{size:0.##} {units[unitIndex]}";
    }

    private string ResolveServerIniPath(ServerProfile profile)
    {
        return Path.Combine(profile.CacheDirectory, "Server", $"{profile.ServerName}.ini");
    }

    private void UnsubscribeServerOptionEvents()
    {
        foreach (var item in AllServerOptions)
        {
            item.PropertyChanged -= OnServerOptionItemPropertyChanged;
        }
    }

    private void RaiseRuntimeSnapshotProperties()
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(RuntimeDurationText));
        OnPropertyChanged(nameof(RuntimeDurationValueText));
        OnPropertyChanged(nameof(LastStartedAtText));
        OnPropertyChanged(nameof(LastStoppedAtText));
        OnPropertyChanged(nameof(LastExitSummaryText));
        OnPropertyChanged(nameof(BackupSummary));
        OnPropertyChanged(nameof(OnlinePlayersMetricText));
        OnPropertyChanged(nameof(OnlinePlayersDetailText));
        OnPropertyChanged(nameof(CanStartServer));
        OnPropertyChanged(nameof(CanStopServer));
        OnPropertyChanged(nameof(CanRestartServer));
        OnPropertyChanged(nameof(CanSendConsoleCommand));
        OnPropertyChanged(nameof(CanReloadServerOptions));
        OnPropertyChanged(nameof(CanManagePlayers));
    }

    private void RaiseSystemResourceProperties()
    {
        OnPropertyChanged(nameof(CpuUsagePercentText));
        OnPropertyChanged(nameof(MemoryUsagePercentText));
        OnPropertyChanged(nameof(MemoryUsageDetailText));
        OnPropertyChanged(nameof(IoUsagePercentText));
        OnPropertyChanged(nameof(IoUsageDetailText));
        OnPropertyChanged(nameof(CpuUsageBarValue));
        OnPropertyChanged(nameof(MemoryUsageBarValue));
        OnPropertyChanged(nameof(IoUsageBarValue));
        OnPropertyChanged(nameof(HardwarePreviewStatusText));
    }

    private void RaiseCommandCanExecuteChanged()
    {
        _startServerCommand.RaiseCanExecuteChanged();
        _stopServerCommand.RaiseCanExecuteChanged();
        _restartServerCommand.RaiseCanExecuteChanged();
        _saveWorldCommand.RaiseCanExecuteChanged();
        _sendConsoleCommandCommand.RaiseCanExecuteChanged();
        RaiseConsoleViewCommandCanExecuteChanged();

        if (SendQuickCommandCommand is RelayCommand quickCommand)
        {
            quickCommand.RaiseCanExecuteChanged();
        }
    }

    private void RaisePlayerCommandCanExecuteChanged()
    {
        OnPropertyChanged(nameof(CanManagePlayers));
        OnPropertyChanged(nameof(HasSelectedPlayer));
        OnPropertyChanged(nameof(CanApplyPlayerAccessLevel));
        OnPropertyChanged(nameof(CanGiveItemToPlayer));
        OnPropertyChanged(nameof(CanGiveXpToPlayer));
        OnPropertyChanged(nameof(CanKickSelectedPlayer));
        OnPropertyChanged(nameof(CanBanSelectedPlayer));
        OnPropertyChanged(nameof(CanTeleportPlayerToPlayer));
        OnPropertyChanged(nameof(PlayerSummary));
        OnPropertyChanged(nameof(SelectedPlayerSummary));

        _refreshPlayersCommand.RaiseCanExecuteChanged();
        _applyPlayerAccessLevelCommand.RaiseCanExecuteChanged();
        _giveItemToPlayerCommand.RaiseCanExecuteChanged();
        _giveXpToPlayerCommand.RaiseCanExecuteChanged();
        _kickPlayerCommand.RaiseCanExecuteChanged();
        _banPlayerCommand.RaiseCanExecuteChanged();
        _fillPlayerNameIntoConsoleCommand.RaiseCanExecuteChanged();
        _setPlayerAdminCommand.RaiseCanExecuteChanged();
        _setPlayerModeratorCommand.RaiseCanExecuteChanged();
        _clearPlayerAccessLevelCommand.RaiseCanExecuteChanged();
        _teleportToPlayerCommand.RaiseCanExecuteChanged();
        _teleportPlayerToPlayerCommand.RaiseCanExecuteChanged();
        _voiceBanPlayerCommand.RaiseCanExecuteChanged();
        _voiceUnbanPlayerCommand.RaiseCanExecuteChanged();
    }

    private void RaiseBackupCommandCanExecuteChanged()
    {
        OnPropertyChanged(nameof(CanCreateManualBackup));
        OnPropertyChanged(nameof(CanRestoreSelectedBackup));
        OnPropertyChanged(nameof(CanOpenBackupRootFolder));
        OnPropertyChanged(nameof(CanOpenSelectedBackupFolder));
        OnPropertyChanged(nameof(CanDeleteSelectedBackup));
        OnPropertyChanged(nameof(CanDeleteMarkedBackups));
        OnPropertyChanged(nameof(CanExecuteRestore));
        OnPropertyChanged(nameof(SelectedBackupSummary));
        OnPropertyChanged(nameof(SelectedBackupDetails));
        OnPropertyChanged(nameof(SelectedBackupName));
        OnPropertyChanged(nameof(BackupSummary));
        OnPropertyChanged(nameof(BackupActionSummary));
        OnPropertyChanged(nameof(StorageUsageMetricText));
        OnPropertyChanged(nameof(StorageUsageDetailText));
        _createManualBackupCommand.RaiseCanExecuteChanged();
        _restoreBackupCommand.RaiseCanExecuteChanged();
        _openBackupRootFolderCommand.RaiseCanExecuteChanged();
        _openSelectedBackupFolderCommand.RaiseCanExecuteChanged();
        _deleteSelectedBackupCommand.RaiseCanExecuteChanged();
        _refreshBackupValidationCommand.RaiseCanExecuteChanged();
        _deleteMarkedBackupsCommand.RaiseCanExecuteChanged();
    }

    private void RaiseSettingsCommandCanExecuteChanged()
    {
        OnPropertyChanged(nameof(CanSaveSettings));
        _saveSettingsCommand.RaiseCanExecuteChanged();
        _resetSettingsCommand.RaiseCanExecuteChanged();
    }

    private void RaiseServerIniStateChanged()
    {
        OnPropertyChanged(nameof(ServerIniSummary));
        OnPropertyChanged(nameof(ModifiedServerOptionsSummaryText));
        OnPropertyChanged(nameof(TotalServerOptionsSummaryText));
        OnPropertyChanged(nameof(CanSaveServerIni));
        OnPropertyChanged(nameof(CanReloadServerOptions));
        _saveServerIniCommand.RaiseCanExecuteChanged();
        _saveAndReloadServerIniCommand.RaiseCanExecuteChanged();
        _reloadServerIniCommand.RaiseCanExecuteChanged();
        RaiseWorkshopCommandCanExecuteChanged();
    }

    private void RaiseProfileChanged()
    {
        OnPropertyChanged(nameof(Profile));
        OnPropertyChanged(nameof(MemorySummary));
        OnPropertyChanged(nameof(WorldDirectoryPath));
        OnPropertyChanged(nameof(NetworkSummary));
        OnPropertyChanged(nameof(DefaultPortText));
        OnPropertyChanged(nameof(UdpPortRangeText));
        OnPropertyChanged(nameof(OnlinePlayersMetricText));
        OnPropertyChanged(nameof(ServerBranchText));
        OnPropertyChanged(nameof(ServerGameVersionText));
        OnPropertyChanged(nameof(ServerBuildIdText));
        OnPropertyChanged(nameof(ServerLastUpdatedText));
        OnPropertyChanged(nameof(CanOpenServerLogFile));
        OnPropertyChanged(nameof(CanOpenServerLogFolder));
        RaiseConsoleViewCommandCanExecuteChanged();
    }

    private void RaiseConsoleViewCommandCanExecuteChanged()
    {
        ConsoleLogCollectionView.Refresh();
        OnPropertyChanged(nameof(CanOpenServerLogFile));
        OnPropertyChanged(nameof(CanOpenServerLogFolder));
        OnPropertyChanged(nameof(CanClearConsoleDisplay));
        OnPropertyChanged(nameof(ConsoleEntriesSummary));
        OnPropertyChanged(nameof(CurrentConsoleViewTitle));
        OnPropertyChanged(nameof(CurrentConsoleViewSubtitle));
        _openServerLogFileCommand.RaiseCanExecuteChanged();
        _openServerLogFolderCommand.RaiseCanExecuteChanged();
        _clearConsoleDisplayCommand.RaiseCanExecuteChanged();
    }

    public void Dispose()
    {
        _scheduledBackupTimer.Stop();
        _scheduledBackupTimer.Tick -= OnScheduledBackupTimerTick;
        _runtimeStatusTimer.Stop();
        _runtimeStatusTimer.Tick -= OnRuntimeStatusTimerTick;
        _scheduledBackupSaveCompletionSource?.TrySetCanceled();
        _scheduledBackupSaveCompletionSource = null;
        _activeScheduledBackupSaveCompletionKeywords = [];
        foreach (var backup in RecentBackups)
        {
            backup.PropertyChanged -= OnBackupItemPropertyChanged;
        }

        ConsoleLogEntries.CollectionChanged -= OnConsoleLogEntriesCollectionChanged;
        Players.CollectionChanged -= OnPlayersCollectionChanged;
        _serverProcessService.SnapshotChanged -= OnSnapshotChanged;
        _serverProcessService.ConsoleOutputReceived -= OnConsoleOutputReceived;
    }

    private void OnConsoleLogEntriesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RaiseConsoleViewCommandCanExecuteChanged();
    }

    private void OnPlayersCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshPlayerCollectionView();
    }
}
