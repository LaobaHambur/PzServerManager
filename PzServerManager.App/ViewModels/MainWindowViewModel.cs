using System.Collections.ObjectModel;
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
    private readonly RelayCommand _saveSettingsCommand;
    private readonly RelayCommand _resetSettingsCommand;
    private readonly RelayCommand _browseInstallDirectoryCommand;
    private readonly RelayCommand _browseCacheDirectoryCommand;
    private readonly RelayCommand _reloadServerIniCommand;
    private readonly RelayCommand _saveServerIniCommand;
    private readonly RelayCommand _saveAndReloadServerIniCommand;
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
    private bool _isScheduledBackupRunning;
    private bool _isPlayerRefreshPending;
    private int _playerRefreshRequestVersion;
    private int _playerRefreshDebounceToken;
    private int _consoleCommandHistoryIndex = -1;
    private bool _isApplyingConsoleCommandHistory;
    private ServerIniDocument? _serverIniDocument;
    private PlayerItemViewModel? _selectedPlayer;
    private BackupItemViewModel? _selectedBackup;
    private ConsoleQuickCommand? _editingQuickCommand;
    private PlayerAccessLevelOption? _selectedPlayerAccessLevel;
    private PlayerSkillOption? _selectedPlayerSkill;
    private int _visiblePlayerCount;

    public MainWindowViewModel(MainWindowViewModelDependencies dependencies)
        : this(
            dependencies.AppSettingsService,
            dependencies.ServerLaunchSettingsBuilder,
            dependencies.ServerProcessService,
            dependencies.ServerIniService,
            dependencies.ServerOptionMetadataService,
            dependencies.PlayerDirectoryService,
            dependencies.WorkshopModService,
            dependencies.BackupService)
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
        IBackupService backupService)
    {
        _appSettingsService = appSettingsService;
        _serverLaunchSettingsBuilder = serverLaunchSettingsBuilder;
        _serverProcessService = serverProcessService;
        _serverIniService = serverIniService;
        _serverOptionMetadataService = serverOptionMetadataService;
        _workshopModService = workshopModService;
        _backupService = backupService;

        _settings = appSettingsService.Load();
        _appSettingsService.Save(_settings);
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
        _saveSettingsCommand = new RelayCommand(_ => SaveSettings(), _ => CanSaveSettings);
        _resetSettingsCommand = new RelayCommand(_ => ResetSettings());
        _browseInstallDirectoryCommand = new RelayCommand(_ => BrowseInstallDirectory());
        _browseCacheDirectoryCommand = new RelayCommand(_ => BrowseCacheDirectory());
        _reloadServerIniCommand = new RelayCommand(_ => ReloadServerIni());
        _saveServerIniCommand = new RelayCommand(_ => SaveServerIni(), _ => CanSaveServerIni);
        _saveAndReloadServerIniCommand = new RelayCommand(_ => SaveAndReloadServerIni(), _ => CanSaveServerIni && CanReloadServerOptions);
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
        SaveSettingsCommand = _saveSettingsCommand;
        ResetSettingsCommand = _resetSettingsCommand;
        BrowseInstallDirectoryCommand = _browseInstallDirectoryCommand;
        BrowseCacheDirectoryCommand = _browseCacheDirectoryCommand;
        ReloadServerIniCommand = _reloadServerIniCommand;
        SaveServerIniCommand = _saveServerIniCommand;
        SaveAndReloadServerIniCommand = _saveAndReloadServerIniCommand;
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

        Players.CollectionChanged += (_, _) => RefreshPlayerCollectionView();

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
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(RuntimeDurationText));
                OnPropertyChanged(nameof(LastStartedAtText));
                OnPropertyChanged(nameof(LastStoppedAtText));
                OnPropertyChanged(nameof(LastExitSummaryText));
                OnPropertyChanged(nameof(BackupSummary));
                OnPropertyChanged(nameof(CanStartServer));
                OnPropertyChanged(nameof(CanStopServer));
                OnPropertyChanged(nameof(CanRestartServer));
                OnPropertyChanged(nameof(CanSendConsoleCommand));
                OnPropertyChanged(nameof(CanReloadServerOptions));
                OnPropertyChanged(nameof(CanManagePlayers));
                RaiseCommandCanExecuteChanged();
                RaiseServerIniStateChanged();
                RaisePlayerCommandCanExecuteChanged();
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
                OnPropertyChanged(nameof(SelectedPlayerSummary));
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

    public string ServerBranchText => _serverBranchText;

    public string ServerGameVersionText => _serverGameVersionText;

    public string ServerBuildIdText => _serverBuildIdText;

    public string ServerLastUpdatedText => _serverLastUpdatedText;

    public string BackupSummary => RuntimeSnapshot.LastBackupAt is null
        ? "暂无备份记录"
        : $"最近备份：{RuntimeSnapshot.LastBackupAt:yyyy-MM-dd HH:mm:ss}";

    public string ServerIniSummary => $"共 {AllServerOptions.Count} 项，当前显示 {VisibleServerOptions.Count} 项，已修改 {AllServerOptions.Count(item => item.IsModified)} 项";

    public string PlayerSummary => $"在线 {Players.Count(player => player.IsOnline)} 人 / 已记录 {Players.Count} 人 / 当前显示 {_visiblePlayerCount} 人";

    public string SelectedPlayerSummary => SelectedPlayer is null
        ? "尚未选择玩家。"
        : $"{SelectedPlayer.UserName} | {SelectedPlayer.StatusText} | {SelectedPlayer.AccessLevelText}";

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
            RuntimeSnapshot = new ServerRuntimeSnapshot
            {
                Status = ServerStatus.Error,
                ControlMode = RuntimeSnapshot.ControlMode,
                OnlinePlayerCount = RuntimeSnapshot.OnlinePlayerCount,
                LastBackupAt = RuntimeSnapshot.LastBackupAt,
                LastErrorSummary = ex.Message,
                StartedAt = RuntimeSnapshot.StartedAt,
                StoppedAt = RuntimeSnapshot.StoppedAt,
                LastExitedAt = RuntimeSnapshot.LastExitedAt,
                LastExitCode = RuntimeSnapshot.LastExitCode
            };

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

    private void RefreshPlayers()
    {
        if (!CanManagePlayers)
        {
            PlayerStatusMessage = "服务器未运行，无法刷新在线玩家。";
            AppendPlayerActionLog("警告", "玩家列表", "服务器未运行，无法刷新在线玩家。");
            return;
        }

        SendConsoleCommand("players");
        PlayerStatusMessage = "正在刷新在线玩家列表...";
        AppendPlayerActionLog("信息", "玩家列表", "已发送 players 命令，等待服务器返回在线玩家。");
    }

    private void ApplySelectedPlayerAccessLevel()
    {
        if (SelectedPlayer is null || SelectedPlayerAccessLevel is null)
        {
            PlayerStatusMessage = "请先选择玩家和目标权限。";
            return;
        }

        var command = $"setaccesslevel {QuoteArgument(SelectedPlayer.UserName)} {QuoteArgument(SelectedPlayerAccessLevel.CommandValue)}";
        _ = _serverProcessService.SendCommandAsync(command);

        SelectedPlayer.AccessLevel = SelectedPlayerAccessLevel.Level;
        PlayerStatusMessage = $"已向服务器发送提权命令：{SelectedPlayer.UserName} -> {SelectedPlayerAccessLevel.DisplayName}";
        OnPropertyChanged(nameof(SelectedPlayerSummary));
        AppendPlayerActionLog("信息", "权限", $"{SelectedPlayer.UserName} -> {SelectedPlayerAccessLevel.DisplayName}");
        AppendConsoleLine($"INFO: 已发送玩家提权命令，目标玩家：{SelectedPlayer.UserName}，权限：{SelectedPlayerAccessLevel.DisplayName}");
    }

    private void GiveItemToSelectedPlayer()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        var itemScript = PlayerItemScript.Trim();
        if (string.IsNullOrWhiteSpace(itemScript))
        {
            PlayerStatusMessage = "请输入要发放的物资脚本名，例如 Base.Axe。";
            return;
        }

        if (!int.TryParse(PlayerItemCountInput.Trim(), out var count) || count <= 0)
        {
            PlayerStatusMessage = "物资数量必须是大于 0 的整数。";
            return;
        }

        var command = $"additem {QuoteArgument(SelectedPlayer.UserName)} {itemScript} {count}";
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已向玩家 {SelectedPlayer.UserName} 发放物资：{itemScript} x{count}";
        AppendPlayerActionLog("信息", "物资", $"{SelectedPlayer.UserName} <- {itemScript} x{count}");
        AppendConsoleLine($"INFO: 已发送发物资命令，目标玩家：{SelectedPlayer.UserName}，物资：{itemScript}，数量：{count}");
    }

    private void GiveXpToSelectedPlayer()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        if (SelectedPlayerSkill is null)
        {
            PlayerStatusMessage = "请选择要发放经验的技能。";
            return;
        }

        if (!int.TryParse(PlayerXpAmountInput.Trim(), out var xpAmount) || xpAmount <= 0)
        {
            PlayerStatusMessage = "经验值必须是大于 0 的整数。";
            return;
        }

        var command = $"addxp {QuoteArgument(SelectedPlayer.UserName)} {SelectedPlayerSkill.CommandName}={xpAmount}";
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已向玩家 {SelectedPlayer.UserName} 发放技能经验：{SelectedPlayerSkill.DisplayName} +{xpAmount}";
        AppendPlayerActionLog("信息", "经验", $"{SelectedPlayer.UserName} <- {SelectedPlayerSkill.DisplayName} +{xpAmount}");
        AppendConsoleLine($"INFO: 已发送技能经验命令，目标玩家：{SelectedPlayer.UserName}，技能：{SelectedPlayerSkill.CommandName}，经验：{xpAmount}");
    }

    private void KickSelectedPlayer()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        var message = string.IsNullOrWhiteSpace(PlayerKickReasonInput)
            ? $"确认要踢出玩家 {SelectedPlayer.UserName} 吗？"
            : $"确认要踢出玩家 {SelectedPlayer.UserName} 吗？\n原因：{PlayerKickReasonInput.Trim()}";

        if (!ConfirmAction("踢出玩家", message))
        {
            return;
        }

        var command = BuildKickCommand(SelectedPlayer.UserName, PlayerKickReasonInput);
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已发送踢出命令：{SelectedPlayer.UserName}";
        AppendPlayerActionLog("警告", "踢出", BuildPlayerActionSummary(SelectedPlayer.UserName, PlayerKickReasonInput));
        AppendConsoleLine($"INFO: 已发送踢出命令，目标玩家：{SelectedPlayer.UserName}");
    }

    private void BanSelectedPlayer()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        var message = string.IsNullOrWhiteSpace(PlayerBanReasonInput)
            ? $"确认要封禁玩家 {SelectedPlayer.UserName} 吗？"
            : $"确认要封禁玩家 {SelectedPlayer.UserName} 吗？\n原因：{PlayerBanReasonInput.Trim()}";

        if (!ConfirmAction("封禁玩家", message))
        {
            return;
        }

        var command = BuildBanCommand(SelectedPlayer.UserName, PlayerBanReasonInput);
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已发送封禁命令：{SelectedPlayer.UserName}";
        AppendPlayerActionLog("警告", "封禁", BuildPlayerActionSummary(SelectedPlayer.UserName, PlayerBanReasonInput));
        AppendConsoleLine($"INFO: 已发送封禁命令，目标玩家：{SelectedPlayer.UserName}");
    }

    private void ApplyPlayerXpPreset(object? parameter)
    {
        if (parameter is null)
        {
            return;
        }

        var presetText = parameter.ToString();
        if (string.IsNullOrWhiteSpace(presetText))
        {
            return;
        }

        PlayerXpAmountInput = presetText;
    }

    private void KickPlayerCommandExecute(object? parameter)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        SelectedPlayer = player;
        KickSelectedPlayer();
    }

    private void BanPlayerCommandExecute(object? parameter)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        SelectedPlayer = player;
        BanSelectedPlayer();
    }

    private void FillPlayerNameIntoConsole(object? parameter)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            return;
        }

        ConsoleCommandText = QuoteArgument(player.UserName);
        PlayerStatusMessage = $"已将玩家名填充到控制台命令输入框：{player.UserName}";
    }

    private void SetPlayerAccessLevel(object? parameter, PlayerAccessLevel accessLevel)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            return;
        }

        var option = PlayerAccessLevelOptions.FirstOrDefault(item => item.Level == accessLevel);
        if (option is null)
        {
            return;
        }

        SelectedPlayer = player;
        SelectedPlayerAccessLevel = option;
        ApplySelectedPlayerAccessLevel();
    }

    private void TeleportToPlayer(object? parameter)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        SelectedPlayer = player;
        var command = $"teleport {QuoteArgument(player.UserName)}";
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已发送传送到玩家命令：{player.UserName}";
        AppendPlayerActionLog("信息", "传送", $"传送到玩家：{player.UserName}");
        AppendConsoleLine($"INFO: 已发送传送命令，目标玩家：{player.UserName}");
    }

    private void TeleportSelectedPlayerToTarget()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        var targetPlayer = Players.FirstOrDefault(player =>
            player.IsOnline &&
            !player.UserName.Equals(SelectedPlayer.UserName, StringComparison.OrdinalIgnoreCase));
        if (targetPlayer is null)
        {
            PlayerStatusMessage = "没有可作为目标的其他在线玩家。";
            return;
        }

        var command = $"teleport {QuoteArgument(SelectedPlayer.UserName)} {QuoteArgument(targetPlayer.UserName)}";
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已发送传送玩家命令：{SelectedPlayer.UserName} -> {targetPlayer.UserName}";
        AppendPlayerActionLog("信息", "传送", $"{SelectedPlayer.UserName} -> {targetPlayer.UserName}");
        AppendConsoleLine($"INFO: 已发送传送玩家命令：{SelectedPlayer.UserName} -> {targetPlayer.UserName}");
    }

    private void VoiceBanPlayer(object? parameter, bool isBanned)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        SelectedPlayer = player;
        var command = $"voiceban {QuoteArgument(player.UserName)} {(isBanned ? "-true" : "-false")}";
        _ = _serverProcessService.SendCommandAsync(command);

        var actionText = isBanned ? "语音封禁" : "解除语音封禁";
        PlayerStatusMessage = $"已发送{actionText}命令：{player.UserName}";
        AppendPlayerActionLog("警告", "语音", $"{actionText}：{player.UserName}");
        AppendConsoleLine($"INFO: 已发送{actionText}命令，目标玩家：{player.UserName}");
    }

    private void SendQuickCommand(object? parameter)
    {
        if (parameter is not string command || string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var resolvedCommand = ResolveQuickCommandTemplate(command.Trim());
        if (string.IsNullOrWhiteSpace(resolvedCommand))
        {
            return;
        }

        SendConsoleCommand(resolvedCommand);
    }

    private string? ResolveQuickCommandTemplate(string command)
    {
        var parameterNames = QuickCommandParameterRegex
            .Matches(command)
            .Select(match => match.Groups["name"].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (parameterNames.Count == 0)
        {
            return command;
        }

        var suggestedValues = BuildQuickCommandParameterSuggestions(parameterNames);
        var defaultValues = BuildQuickCommandParameterDefaults(parameterNames, suggestedValues);
        var dialog = new QuickCommandParameterDialog(command, parameterNames, suggestedValues, defaultValues)
        {
            Owner = Application.Current.MainWindow
        };

        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        var values = dialog.Values;
        return QuickCommandParameterRegex.Replace(command, match =>
        {
            var parameterName = match.Groups["name"].Value;
            return values.TryGetValue(parameterName, out var value)
                ? value
            : match.Value;
        });
    }

    private IReadOnlyDictionary<string, IReadOnlyList<string>> BuildQuickCommandParameterSuggestions(IEnumerable<string> parameterNames)
    {
        var onlinePlayerNames = Players
            .Where(player => player.IsOnline)
            .Select(player => player.UserName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(playerName => playerName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var suggestions = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var parameterName in parameterNames)
        {
            if (IsPlayerParameter(parameterName))
            {
                suggestions[parameterName] = onlinePlayerNames;
            }
        }

        return suggestions;
    }

    private IReadOnlyDictionary<string, string> BuildQuickCommandParameterDefaults(
        IEnumerable<string> parameterNames,
        IReadOnlyDictionary<string, IReadOnlyList<string>> suggestedValues)
    {
        var defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameterName in parameterNames)
        {
            if (!suggestedValues.TryGetValue(parameterName, out var values) || values.Count == 0)
            {
                continue;
            }

            if (parameterName.Equals("target", StringComparison.OrdinalIgnoreCase))
            {
                var targetName = SelectedPlayer is null
                    ? values.First()
                    : values.FirstOrDefault(value => !value.Equals(SelectedPlayer.UserName, StringComparison.OrdinalIgnoreCase));
                defaults[parameterName] = targetName ?? values.First();
                continue;
            }

            if (SelectedPlayer is not null &&
                values.Any(value => value.Equals(SelectedPlayer.UserName, StringComparison.OrdinalIgnoreCase)))
            {
                defaults[parameterName] = SelectedPlayer.UserName;
            }
            else
            {
                defaults[parameterName] = values.First();
            }
        }

        return defaults;
    }

    private static bool IsPlayerParameter(string parameterName)
    {
        return parameterName.Equals("player", StringComparison.OrdinalIgnoreCase) ||
               parameterName.Equals("target", StringComparison.OrdinalIgnoreCase) ||
               parameterName.Equals("user", StringComparison.OrdinalIgnoreCase) ||
               parameterName.Equals("username", StringComparison.OrdinalIgnoreCase);
    }

    private void SendConsoleCommand(object? parameter)
    {
        var command = parameter as string;
        if (string.IsNullOrWhiteSpace(command))
        {
            command = ConsoleCommandText;
        }

        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var trimmedCommand = command.Trim();
        RecordConsoleCommandHistory(trimmedCommand);

        if (trimmedCommand.Equals("players", StringComparison.OrdinalIgnoreCase))
        {
            BeginPlayerRefreshCapture();
        }

        _ = _serverProcessService.SendCommandAsync(trimmedCommand);

        if (parameter is null)
        {
            ConsoleCommandText = string.Empty;
        }
    }

    private void RecordConsoleCommandHistory(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var trimmedCommand = command.Trim();
        if (_consoleCommandHistory.Count > 0 &&
            string.Equals(_consoleCommandHistory[^1], trimmedCommand, StringComparison.Ordinal))
        {
            ResetConsoleCommandHistoryNavigation();
            return;
        }

        _consoleCommandHistory.RemoveAll(item => string.Equals(item, trimmedCommand, StringComparison.Ordinal));
        _consoleCommandHistory.Add(trimmedCommand);

        var limit = _settings.ConsoleCommandHistoryLimit <= 0
            ? 50
            : _settings.ConsoleCommandHistoryLimit;
        while (_consoleCommandHistory.Count > limit)
        {
            _consoleCommandHistory.RemoveAt(0);
        }

        _settings.ConsoleCommandHistory = [.. _consoleCommandHistory];
        _settings.ConsoleCommandHistoryLimit = limit;
        _appSettingsService.Save(_settings);
        ResetConsoleCommandHistoryNavigation();
    }

    private void ApplyConsoleCommandHistoryText(string command)
    {
        _isApplyingConsoleCommandHistory = true;
        try
        {
            ConsoleCommandText = command;
        }
        finally
        {
            _isApplyingConsoleCommandHistory = false;
        }
    }

    private void ResetConsoleCommandHistoryNavigation()
    {
        _consoleCommandHistoryIndex = -1;
        _consoleCommandDraft = string.Empty;
    }

    private void SaveQuickCommand()
    {
        var commandText = QuickCommandTextInput.Trim();
        if (string.IsNullOrWhiteSpace(commandText))
        {
            return;
        }

        var quickCommand = new ConsoleQuickCommand
        {
            DisplayName = QuickCommandNameInput.Trim(),
            CommandText = commandText
        };

        if (_editingQuickCommand is null)
        {
            ConsoleQuickCommands.Add(quickCommand);
            QuickCommandStatusMessage = $"已新增快捷命令：{quickCommand.DisplayText}";
        }
        else
        {
            var index = ConsoleQuickCommands.IndexOf(_editingQuickCommand);
            if (index >= 0)
            {
                ConsoleQuickCommands[index] = quickCommand;
                QuickCommandStatusMessage = $"已保存快捷命令：{quickCommand.DisplayText}";
            }
            else
            {
                ConsoleQuickCommands.Add(quickCommand);
                QuickCommandStatusMessage = $"原命令不存在，已按新增保存：{quickCommand.DisplayText}";
            }
        }

        PersistQuickCommands();
        ClearQuickCommandEditor(clearStatus: false);
    }

    private void EditQuickCommand(object? parameter)
    {
        if (parameter is not ConsoleQuickCommand quickCommand)
        {
            return;
        }

        _editingQuickCommand = quickCommand;
        QuickCommandNameInput = quickCommand.DisplayName;
        QuickCommandTextInput = quickCommand.CommandText;
        QuickCommandStatusMessage = $"正在编辑快捷命令：{quickCommand.DisplayText}";
        OnPropertyChanged(nameof(QuickCommandSaveButtonText));
    }

    private void DeleteQuickCommand(object? parameter)
    {
        if (parameter is not ConsoleQuickCommand quickCommand)
        {
            return;
        }

        if (!ConfirmAction("删除快捷命令", $"确定要删除快捷命令“{quickCommand.DisplayText}”吗？\n\n该操作会立即保存到本地配置。"))
        {
            return;
        }

        var removed = ConsoleQuickCommands.Remove(quickCommand);
        if (!removed)
        {
            return;
        }

        if (ReferenceEquals(_editingQuickCommand, quickCommand))
        {
            ClearQuickCommandEditor(clearStatus: false);
        }

        PersistQuickCommands();
        QuickCommandStatusMessage = $"已删除快捷命令：{quickCommand.DisplayText}";
    }

    private void ClearQuickCommandEditor(bool clearStatus = true)
    {
        _editingQuickCommand = null;
        QuickCommandNameInput = string.Empty;
        QuickCommandTextInput = string.Empty;
        if (clearStatus)
        {
            QuickCommandStatusMessage = "可以新增或编辑控制台快捷命令。";
        }

        OnPropertyChanged(nameof(QuickCommandSaveButtonText));
    }

    private void RestoreDefaultQuickCommands()
    {
        ConsoleQuickCommands.Clear();
        foreach (var quickCommand in ConsoleQuickCommandDefaults.Create())
        {
            ConsoleQuickCommands.Add(quickCommand);
        }

        PersistQuickCommands();
        ClearQuickCommandEditor(clearStatus: false);
        QuickCommandStatusMessage = "已恢复默认快捷命令。";
    }

    private void PersistQuickCommands()
    {
        _settings.ConsoleQuickCommands = ConsoleQuickCommands.ToList();
        _appSettingsService.Save(_settings);
    }

    private void SaveSettings()
    {
        if (!TryCreateProfileFromInputs(out var profile, out var errorMessage))
        {
            ValidationSummary = errorMessage;
            SettingsStatusMessage = "保存失败，请先修正配置页中的参数。";
            RaiseSettingsCommandCanExecuteChanged();
            return;
        }

        Profile.ServerName = profile.ServerName;
        Profile.InstallDirectory = profile.InstallDirectory;
        Profile.CacheDirectory = profile.CacheDirectory;
        Profile.MinMemoryMb = profile.MinMemoryMb;
        Profile.MaxMemoryMb = profile.MaxMemoryMb;
        Profile.DefaultPort = profile.DefaultPort;
        Profile.UdpPort = profile.UdpPort;
        Profile.MaxPlayers = profile.MaxPlayers;

        _settings.ServerProfile = Profile;
        _appSettingsService.Save(_settings);

        SettingsStatusMessage = "本地启动配置已保存。";
        ValidationSummary = string.Empty;
        RefreshLaunchPreviewFromProfile(profile);
        RefreshServerVersionMetadata();
        RaiseProfileChanged();
        ReloadServerIni();
        RaiseSettingsCommandCanExecuteChanged();
        AppendConsoleLine("INFO: 本地启动配置已更新。");
    }

    private void ResetSettings()
    {
        LoadSettingsIntoInputs();
        EvaluateSettingsState();
        SettingsStatusMessage = "已恢复为上次保存的启动配置。";
    }

    private void BrowseInstallDirectory()
    {
        var selectedPath = SelectFolder("请选择 Project Zomboid Dedicated Server 安装目录", InstallDirectoryInput);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        InstallDirectoryInput = selectedPath;
        SettingsStatusMessage = "已更新服务器安装目录，请确认预览和校验结果。";
    }

    private void BrowseCacheDirectory()
    {
        var selectedPath = SelectFolder("请选择服务器缓存目录", CacheDirectoryInput);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        CacheDirectoryInput = selectedPath;
        SettingsStatusMessage = "已更新服务器缓存目录，请确认预览和校验结果。";
    }

    private static string? SelectFolder(string description, string currentPath)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = description
        };

        if (!string.IsNullOrWhiteSpace(currentPath) && Directory.Exists(currentPath))
        {
            dialog.InitialDirectory = currentPath.Trim();
        }

        var result = dialog.ShowDialog();
        return result == true
            ? dialog.FolderName
            : null;
    }

    private void ReloadServerIni()
    {
        try
        {
            UnsubscribeServerOptionEvents();

            var iniPath = ResolveServerIniPath(Profile);
            ServerIniFilePath = iniPath;
            _serverIniDocument = _serverIniService.Load(iniPath);

            AllServerOptions.Clear();
            foreach (var option in _serverIniDocument.Options)
            {
                var metadata = _serverOptionMetadataService.GetMetadata(option);
                var item = new ServerOptionItemViewModel(option, metadata);
                item.PropertyChanged += OnServerOptionItemPropertyChanged;
                AllServerOptions.Add(item);
            }

            ApplyServerIniFilter();
            ServerIniStatusMessage = "服务器 ini 已加载，可以直接搜索和编辑全部字段。";
            ReloadWorkshopManager();
        }
        catch (Exception ex)
        {
            AllServerOptions.Clear();
            VisibleServerOptions.Clear();
            ServerIniStatusMessage = $"加载服务器 ini 失败：{ex.Message}";
            WorkshopStatusMessage = "服务器 ini 加载失败，Mod 管理页暂时不可用。";
        }

        RaiseServerIniStateChanged();
    }

    private void SaveServerIni()
    {
        if (_serverIniDocument is null)
        {
            ServerIniStatusMessage = "当前没有可保存的 ini 文档。";
            return;
        }

        try
        {
            _serverIniService.Save(_serverIniDocument);
            foreach (var item in AllServerOptions)
            {
                item.MarkSaved();
            }

            ServerIniStatusMessage = "servertest.ini 已保存。修改是否立即生效取决于具体配置，必要时请重启或执行 reloadoptions。";
            RaiseServerIniStateChanged();
            AppendConsoleLine("INFO: 服务器 ini 配置已保存。");
        }
        catch (Exception ex)
        {
            ServerIniStatusMessage = $"保存服务器 ini 失败：{ex.Message}";
        }
    }

    private void SaveAndReloadServerIni()
    {
        if (!CanReloadServerOptions)
        {
            ServerIniStatusMessage = "服务器未运行，无法执行 reloadoptions。";
            return;
        }

        SaveServerIni();

        if (!CanReloadServerOptions || CanSaveServerIni)
        {
            return;
        }

        _ = _serverProcessService.SendCommandAsync("reloadoptions");
        ServerIniStatusMessage = "servertest.ini 已保存，并已向服务器发送 reloadoptions。";
        AppendConsoleLine("INFO: 已发送 reloadoptions 以应用服务器配置。");
    }

    private void CreateManualBackup()
    {
        _ = CreateManualBackupAsync();
    }

    private async Task CreateManualBackupAsync()
    {
        try
        {
            _isBackupBusy = true;
            RaiseBackupCommandCanExecuteChanged();

            var note = string.IsNullOrWhiteSpace(ManualBackupNoteInput)
                ? "手动创建备份"
                : ManualBackupNoteInput.Trim();

            BackupStatusMessage = "正在创建手动备份...";
            if (!await PrepareBackupSaveAsync("手动备份"))
            {
                return;
            }

            BackupProgressMessage = "正在复制服务器配置与世界存档...";
            var result = await _backupService.CreateBackupAsync(Profile, BackupType.Manual, note);

            foreach (var log in result.Logs)
            {
                AppendBackupLog(log);
            }

            await ApplyBackupRetentionPolicyAsync(result.Record.DirectoryPath);
            RefreshBackupList();
            SelectedBackup = RecentBackups.FirstOrDefault(item => item.Record.Name == result.Record.Name) ?? RecentBackups.FirstOrDefault();
            BackupStatusMessage = $"备份创建完成：{result.Record.Name}";
            RuntimeSnapshot = new ServerRuntimeSnapshot
            {
                Status = RuntimeSnapshot.Status,
                ControlMode = RuntimeSnapshot.ControlMode,
                OnlinePlayerCount = RuntimeSnapshot.OnlinePlayerCount,
                LastErrorSummary = RuntimeSnapshot.LastErrorSummary,
                LastBackupAt = result.Record.CreatedAt,
                StartedAt = RuntimeSnapshot.StartedAt,
                StoppedAt = RuntimeSnapshot.StoppedAt,
                LastExitedAt = RuntimeSnapshot.LastExitedAt,
                LastExitCode = RuntimeSnapshot.LastExitCode
            };

            ManualBackupNoteInput = string.Empty;
            BackupProgressMessage = "手动备份已完成。";
            AppendConsoleLine($"INFO: 已创建手动备份：{result.Record.Name}");
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"创建备份失败：{ex.Message}";
            BackupProgressMessage = "手动备份失败。";
            AppendBackupLog("错误", "备份", BackupStatusMessage);
        }
        finally
        {
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private void RestoreSelectedBackup()
    {
        _ = RestoreSelectedBackupAsync();
    }

    private async Task RestoreSelectedBackupAsync()
    {
        if (SelectedBackup is null)
        {
            BackupStatusMessage = "请先选择一个备份。";
            return;
        }

        if (!CanRestoreSelectedBackup)
        {
            BackupStatusMessage = "当前状态不允许回档。请先停止服务器。";
            return;
        }

        var selectedInspection = _backupService.InspectBackups(Profile)
            .FirstOrDefault(inspection => inspection.Record.DirectoryPath.Equals(SelectedBackup.DirectoryPath, StringComparison.OrdinalIgnoreCase));
        if (selectedInspection is null || !selectedInspection.Validation.CanRestore)
        {
            BackupStatusMessage = "当前备份校验未通过，无法回档。";
            BackupProgressMessage = selectedInspection?.Validation.Detail ?? "未找到目标备份目录。";
            RefreshBackupList();
            return;
        }

        var selectedRecord = selectedInspection.Record;
        var message = $"确认回档到备份 {SelectedBackup.Name} 吗？\n回档前会自动创建安全备份，并覆盖当前世界数据。";
        if (!ConfirmAction("确认回档", message))
        {
            return;
        }

        try
        {
            _isBackupBusy = true;
            RaiseBackupCommandCanExecuteChanged();

            BackupStatusMessage = $"正在回档到：{SelectedBackup.Name}";
            BackupProgressMessage = "正在执行安全校验并准备恢复数据...";
            var logs = await _backupService.RestoreBackupAsync(Profile, selectedRecord, _settings.BackupBeforeRestore);

            foreach (var log in logs)
            {
                AppendBackupLog(log);
            }

            await ApplyBackupRetentionPolicyAsync(selectedRecord.DirectoryPath);
            RefreshBackupList();
            BackupStatusMessage = $"回档完成：{SelectedBackup.Name}";
            RuntimeSnapshot = new ServerRuntimeSnapshot
            {
                Status = RuntimeSnapshot.Status,
                ControlMode = RuntimeSnapshot.ControlMode,
                OnlinePlayerCount = RuntimeSnapshot.OnlinePlayerCount,
                LastErrorSummary = RuntimeSnapshot.LastErrorSummary,
                LastBackupAt = DateTime.Now,
                StartedAt = RuntimeSnapshot.StartedAt,
                StoppedAt = RuntimeSnapshot.StoppedAt,
                LastExitedAt = RuntimeSnapshot.LastExitedAt,
                LastExitCode = RuntimeSnapshot.LastExitCode
            };

            BackupProgressMessage = "回档数据恢复完成。";
            AppendConsoleLine($"INFO: 已完成回档：{SelectedBackup.Name}");

            if (StartServerAfterRestore)
            {
                BackupProgressMessage = "回档完成，正在自动启动服务器...";
                AppendBackupLog("信息", "回档", "回档完成，已开始自动启动服务器。");
                await StartServerAsync();
                BackupProgressMessage = "回档完成，已执行自动启动流程。";
            }
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"回档失败：{ex.Message}";
            BackupProgressMessage = "回档失败。";
            AppendBackupLog("错误", "回档", BackupStatusMessage);
        }
        finally
        {
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private async Task ApplyBackupRetentionPolicyAsync(string keepDirectoryPath)
    {
        if (!TryGetBackupRetentionCount(out var retentionCount))
        {
            AppendBackupLog("警告", "备份清理", "备份保留数量无效，已跳过自动清理。");
            return;
        }

        try
        {
            BackupProgressMessage = "正在清理超过保留数量的旧备份...";
            var cleanupLogs = await _backupService.CleanupBackupsAsync(Profile, retentionCount, keepDirectoryPath);
            foreach (var log in cleanupLogs)
            {
                AppendBackupLog(log);
            }
        }
        catch (Exception ex)
        {
            AppendBackupLog("警告", "备份清理", $"自动清理失败：{ex.Message}");
        }
    }

    private void ConfigureScheduledBackupTimer()
    {
        _scheduledBackupTimer.Stop();

        if (!EnableScheduledBackup)
        {
            ScheduledBackupStatusText = "计划自动备份未启用。";
            return;
        }

        if (!TryGetScheduledBackupIntervalMinutes(out var intervalMinutes))
        {
            ScheduledBackupStatusText = "计划备份间隔必须是大于等于 1 的整数分钟。";
            return;
        }

        _scheduledBackupTimer.Interval = TimeSpan.FromMinutes(intervalMinutes);
        _scheduledBackupTimer.Start();
        ScheduledBackupStatusText = $"已启用，每 {intervalMinutes} 分钟自动备份一次。";
    }

    private async void OnScheduledBackupTimerTick(object? sender, EventArgs e)
    {
        _scheduledBackupTimer.Stop();

        try
        {
            await RunScheduledBackupAsync();
        }
        finally
        {
            ConfigureScheduledBackupTimer();
        }
    }

    private async Task RunScheduledBackupAsync()
    {
        if (!EnableScheduledBackup)
        {
            return;
        }

        if (!TryGetScheduledBackupIntervalMinutes(out _))
        {
            AppendBackupLog("警告", "计划备份", "计划备份间隔无效，已跳过本轮自动备份。");
            return;
        }

        if (_isBackupBusy || _isScheduledBackupRunning)
        {
            AppendBackupLog("信息", "计划备份", "当前存在备份或回档操作，已跳过本轮自动备份。");
            ScheduledBackupStatusText = "本轮计划备份因忙碌状态被跳过。";
            return;
        }

        try
        {
            _isBackupBusy = true;
            _isScheduledBackupRunning = true;
            RaiseBackupCommandCanExecuteChanged();

            BackupStatusMessage = "正在执行计划自动备份...";
            ScheduledBackupStatusText = "计划自动备份执行中。";

            if (!await PrepareBackupSaveAsync("计划备份"))
            {
                return;
            }

            BackupProgressMessage = "正在复制服务器配置与世界存档...";
            var result = await _backupService.CreateBackupAsync(Profile, BackupType.Scheduled, "计划自动备份");
            foreach (var log in result.Logs)
            {
                AppendBackupLog(log);
            }

            await ApplyBackupRetentionPolicyAsync(result.Record.DirectoryPath);
            RefreshBackupList();
            SelectedBackup = RecentBackups.FirstOrDefault(item => item.Record.Name == result.Record.Name) ?? RecentBackups.FirstOrDefault();
            BackupStatusMessage = $"计划自动备份完成：{result.Record.Name}";
            RuntimeSnapshot = new ServerRuntimeSnapshot
            {
                Status = RuntimeSnapshot.Status,
                ControlMode = RuntimeSnapshot.ControlMode,
                OnlinePlayerCount = RuntimeSnapshot.OnlinePlayerCount,
                LastErrorSummary = RuntimeSnapshot.LastErrorSummary,
                LastBackupAt = result.Record.CreatedAt,
                StartedAt = RuntimeSnapshot.StartedAt,
                StoppedAt = RuntimeSnapshot.StoppedAt,
                LastExitedAt = RuntimeSnapshot.LastExitedAt,
                LastExitCode = RuntimeSnapshot.LastExitCode
            };

            BackupProgressMessage = "计划自动备份已完成。";
            AppendConsoleLine($"INFO: 已创建计划自动备份：{result.Record.Name}");
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"计划自动备份失败：{ex.Message}";
            BackupProgressMessage = "计划自动备份失败。";
            AppendBackupLog("错误", "计划备份", BackupStatusMessage);
        }
        finally
        {
            _isScheduledBackupRunning = false;
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private async Task<bool> PrepareBackupSaveAsync(string operationName)
    {
        if (!SaveWorldBeforeScheduledBackup)
        {
            AppendBackupLog("信息", operationName, "未启用备份前保存世界，直接开始备份。");
            return true;
        }

        if (RuntimeSnapshot.Status is not ServerStatus.Running)
        {
            AppendBackupLog("信息", operationName, "服务器未处于运行状态，跳过 save 指令并直接备份。");
            return true;
        }

        if (!TryGetScheduledBackupSaveMaxWaitSeconds(out var maxWaitSeconds))
        {
            AppendBackupLog("警告", operationName, "保存完成日志最大等待时间无效，已中止本轮备份。");
            ScheduledBackupStatusText = "保存完成日志最大等待时间无效，本轮备份已中止。";
            return false;
        }

        if (!TryGetScheduledBackupSaveCompletionKeywords(out var keywords))
        {
            AppendBackupLog("警告", operationName, "保存完成日志关键字为空，已中止本轮备份。");
            ScheduledBackupStatusText = "保存完成日志关键字为空，本轮备份已中止。";
            return false;
        }

        _activeScheduledBackupSaveCompletionKeywords = keywords;
        _scheduledBackupSaveCompletionSource = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            BackupProgressMessage = "正在向服务器发送 save 指令...";
            ScheduledBackupStatusText = "已发送 save，正在等待保存完成日志。";
            AppendBackupLog("信息", operationName, "备份前正在发送 save 指令。");
            await _serverProcessService.SendCommandAsync("save");

            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(maxWaitSeconds));
            var completedTask = await Task.WhenAny(_scheduledBackupSaveCompletionSource.Task, timeoutTask);
            if (completedTask != _scheduledBackupSaveCompletionSource.Task)
            {
                AppendBackupLog("警告", operationName, $"等待 {maxWaitSeconds} 秒后仍未识别保存完成日志，已中止本轮备份。");
                BackupProgressMessage = "未识别保存完成日志，备份已中止。";
                ScheduledBackupStatusText = "未识别保存完成日志，本轮备份已中止。";
                return false;
            }

            var matchedLine = await _scheduledBackupSaveCompletionSource.Task;
            AppendBackupLog("信息", operationName, $"已识别保存完成日志：{matchedLine}");
            BackupProgressMessage = "已识别保存完成日志，开始创建备份。";
            ScheduledBackupStatusText = "保存完成，正在创建备份。";
            return true;
        }
        catch (Exception ex)
        {
            AppendBackupLog("错误", operationName, $"备份前 save 指令处理失败：{ex.Message}");
            BackupProgressMessage = "备份前保存世界失败。";
            ScheduledBackupStatusText = "备份前保存世界失败，本轮备份已中止。";
            return false;
        }
        finally
        {
            _scheduledBackupSaveCompletionSource = null;
            _activeScheduledBackupSaveCompletionKeywords = [];
        }
    }

    private void OpenBackupRootFolder()
    {
        OpenFolderPath(GetBackupRootDirectory(), "备份根目录");
    }

    private void OpenSelectedBackupFolder()
    {
        if (SelectedBackup is null)
        {
            BackupStatusMessage = "请先选择一个备份。";
            return;
        }

        OpenFolderPath(SelectedBackup.DirectoryPath, "备份目录");
    }

    private void DeleteSelectedBackup()
    {
        _ = DeleteSelectedBackupAsync();
    }

    private async Task DeleteSelectedBackupAsync()
    {
        if (SelectedBackup is null)
        {
            BackupStatusMessage = "请先选择一个备份。";
            return;
        }

        if (!CanDeleteSelectedBackup)
        {
            BackupStatusMessage = "当前状态不允许删除备份。";
            return;
        }

        var backupToDelete = SelectedBackup;
        var backupRecord = backupToDelete.Record;
        var message = $"确认删除备份 {backupToDelete.Name} 吗？\n目录：{backupToDelete.DirectoryPath}\n删除后不能从管理工具内恢复。";
        if (!ConfirmAction("删除备份", message))
        {
            return;
        }

        try
        {
            _isBackupBusy = true;
            RaiseBackupCommandCanExecuteChanged();

            BackupStatusMessage = $"正在删除备份：{backupToDelete.Name}";
            BackupProgressMessage = "正在校验备份目录并删除文件...";
            var logs = await _backupService.DeleteBackupAsync(Profile, backupRecord);
            foreach (var log in logs)
            {
                AppendBackupLog(log);
            }

            RefreshBackupList();
            BackupStatusMessage = $"备份已删除：{backupToDelete.Name}";
            BackupProgressMessage = "备份删除完成。";
            AppendConsoleLine($"INFO: 已删除备份：{backupToDelete.Name}");
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"删除备份失败：{ex.Message}";
            BackupProgressMessage = "备份删除失败。";
            AppendBackupLog("错误", "删除备份", BackupStatusMessage);
        }
        finally
        {
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private void DeleteMarkedBackups()
    {
        _ = DeleteMarkedBackupsAsync();
    }

    private async Task DeleteMarkedBackupsAsync()
    {
        var backupsToDelete = RecentBackups
            .Where(item => item.IsMarkedForDeletion)
            .ToList();
        if (backupsToDelete.Count == 0)
        {
            BackupStatusMessage = "请先勾选要删除的备份。";
            return;
        }

        if (!CanDeleteMarkedBackups)
        {
            BackupStatusMessage = "当前状态不允许批量删除备份。";
            return;
        }

        var previewNames = string.Join("\n", backupsToDelete.Take(5).Select(item => item.Name));
        var moreText = backupsToDelete.Count > 5 ? $"\n其余 {backupsToDelete.Count - 5} 个备份不再展开显示。" : string.Empty;
        var message = $"确认删除已勾选的 {backupsToDelete.Count} 个备份吗？\n{previewNames}{moreText}\n删除后不能从管理工具内恢复。";
        if (!ConfirmAction("批量删除备份", message))
        {
            return;
        }

        try
        {
            _isBackupBusy = true;
            RaiseBackupCommandCanExecuteChanged();

            BackupStatusMessage = $"正在批量删除 {backupsToDelete.Count} 个备份...";
            BackupProgressMessage = "正在逐个校验备份目录并删除文件...";
            var successCount = 0;
            foreach (var backup in backupsToDelete)
            {
                try
                {
                    var logs = await _backupService.DeleteBackupAsync(Profile, backup.Record);
                    foreach (var log in logs)
                    {
                        AppendBackupLog(log);
                    }

                    successCount++;
                }
                catch (Exception ex)
                {
                    AppendBackupLog("错误", "批量删除", $"删除失败：{backup.Name}，原因：{ex.Message}");
                }
            }

            RefreshBackupList();
            BackupStatusMessage = $"批量删除完成：成功 {successCount} 个，失败 {backupsToDelete.Count - successCount} 个。";
            BackupProgressMessage = "批量删除备份完成。";
            AppendConsoleLine($"INFO: 已批量删除备份，成功 {successCount} 个。");
        }
        finally
        {
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private void OnSnapshotChanged(object? sender, ServerRuntimeSnapshot snapshot)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            RuntimeSnapshot = snapshot;
            RefreshServerVersionMetadata();
        });
    }

    private void OnRuntimeStatusTimerTick(object? sender, EventArgs e)
    {
        if (RuntimeSnapshot.Status is not (ServerStatus.Starting or ServerStatus.Running))
        {
            return;
        }

        OnPropertyChanged(nameof(RuntimeDurationText));
    }

    private void OnConsoleOutputReceived(object? sender, string line)
    {
        Application.Current.Dispatcher.Invoke(() =>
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
            e.PropertyName == nameof(PlayerItemViewModel.Note))
        {
            RefreshPlayerCollectionView();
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
        var trimmed = line.TrimStart();
        var level = "Default";

        if (trimmed.Contains("ERROR:", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("ERR:", StringComparison.OrdinalIgnoreCase))
        {
            level = "Error";
        }
        else if (trimmed.Contains("WARN:", StringComparison.OrdinalIgnoreCase) ||
                 trimmed.Contains("WARNING", StringComparison.OrdinalIgnoreCase))
        {
            level = "Warning";
        }
        else if (trimmed.Contains("INFO:", StringComparison.OrdinalIgnoreCase))
        {
            level = "Info";
        }
        else if (trimmed.StartsWith(">", StringComparison.Ordinal))
        {
            level = "Command";
        }
        else if (trimmed.Contains("command entered via server console", StringComparison.OrdinalIgnoreCase))
        {
            level = "Command";
        }
        else if (trimmed.Contains("LOG  :", StringComparison.OrdinalIgnoreCase))
        {
            level = "Log";
        }

        return new ConsoleLogEntry
        {
            Text = line,
            Level = level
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
                Note = "通过 players 命令自动发现"
            }));

            Players[^1].PropertyChanged += OnPlayerItemPropertyChanged;
        }

        SortPlayers();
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
               player.Note.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
               player.StatusText.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshPlayerCollectionView()
    {
        PlayerCollectionView.Refresh();
        _visiblePlayerCount = PlayerCollectionView.Cast<object>().Count();
        OnPropertyChanged(nameof(PlayerSummary));
        OnPropertyChanged(nameof(PlayerActionSummary));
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
        OnPropertyChanged(nameof(SelectedBackupSummary));
        OnPropertyChanged(nameof(SelectedBackupDetails));
        OnPropertyChanged(nameof(BackupSummary));
        OnPropertyChanged(nameof(BackupActionSummary));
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
        OnPropertyChanged(nameof(CanOpenServerLogFile));
        OnPropertyChanged(nameof(CanOpenServerLogFolder));
        OnPropertyChanged(nameof(CanClearConsoleDisplay));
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

        _serverProcessService.SnapshotChanged -= OnSnapshotChanged;
        _serverProcessService.ConsoleOutputReceived -= OnConsoleOutputReceived;
    }
}
