using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using PzServerManager.Core.Models;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private const string DefaultBaseMapName = "Muldraugh, KY";

    private RelayCommand _importWorkshopInputCommand = null!;
    private RelayCommand _scanInstalledWorkshopItemsCommand = null!;
    private RelayCommand _reloadWorkshopManagerCommand = null!;
    private RelayCommand _regenerateWorkshopPreviewCommand = null!;
    private RelayCommand _applyWorkshopPreviewCommand = null!;
    private RelayCommand _applyAndSaveWorkshopPreviewCommand = null!;
    private RelayCommand _openWorkshopPageCommand = null!;
    private RelayCommand _openLocalWorkshopDirectoryCommand = null!;
    private RelayCommand _enableMarkedWorkshopItemsCommand = null!;
    private RelayCommand _disableMarkedWorkshopItemsCommand = null!;
    private RelayCommand _removeMarkedWorkshopItemsCommand = null!;
    private RelayCommand _clearMarkedWorkshopItemsCommand = null!;
    private RelayCommand _resolveWorkshopDependenciesCommand = null!;
    private RelayCommand _resolveSelectedWorkshopDependenciesCommand = null!;
    private RelayCommand _moveWorkshopMapUpCommand = null!;
    private RelayCommand _moveWorkshopMapDownCommand = null!;
    private RelayCommand _applyValidationSuggestionCommand = null!;
    private RelayCommand _removeSingleWorkshopItemCommand = null!;
    private RelayCommand _toggleFavoriteWorkshopItemCommand = null!;

    private string _workshopImportInput = string.Empty;
    private string _workshopStatusMessage = "尚未导入任何创意工坊条目。";
    private string _workshopConfigurationWarningText = string.Empty;
    private string _currentWorkshopItemsText = string.Empty;
    private string _currentModsText = string.Empty;
    private string _currentMapText = string.Empty;
    private string _workshopPreviewWorkshopItemsText = string.Empty;
    private string _workshopPreviewModsText = string.Empty;
    private string _workshopPreviewMapText = string.Empty;
    private string _validationSuggestedWorkshopItemsText = string.Empty;
    private string _validationSuggestedModsText = string.Empty;
    private string _validationSuggestedMapText = string.Empty;
    private string _workshopSearchText = string.Empty;
    private string _workshopScanDiagnosticsText = "尚未执行 Workshop 路径诊断。";
    private string _highlightedValidationTarget = string.Empty;
    private bool _showOnlyEnabledWorkshopItems;
    private bool _showOnlyInstalledWorkshopItems;
    private bool _showOnlyMapWorkshopItems;
    private bool _showOnlyWarningWorkshopItems;
    private bool _isWorkshopBusy;
    private bool _isSynchronizingWorkshopMapItems;
    private WorkshopFilterMode _selectedWorkshopFilterMode = WorkshopFilterMode.All;
    private int _visibleWorkshopCount;
    private int _workshopReloadToken;
    private WorkshopItemViewModel? _selectedWorkshopItem;
    private WorkshopMapItemViewModel? _selectedWorkshopMapItem;
    private ServerOptionValidationIssue? _selectedWorkshopValidationIssue;
    private readonly Dictionary<string, WorkshopItemDescriptor> _installedWorkshopDescriptorCache = new(StringComparer.OrdinalIgnoreCase);

    public ObservableCollection<WorkshopItemViewModel> WorkshopItems { get; } = [];

    public ObservableCollection<WorkshopMapItemViewModel> WorkshopMapItems { get; } = [];

    public ObservableCollection<ServerOptionValidationIssue> WorkshopValidationIssues { get; } = [];

    public ICollectionView? WorkshopCollectionView { get; private set; }

    public ICommand ImportWorkshopInputCommand => _importWorkshopInputCommand;

    public ICommand ScanInstalledWorkshopItemsCommand => _scanInstalledWorkshopItemsCommand;

    public ICommand ReloadWorkshopManagerCommand => _reloadWorkshopManagerCommand;

    public ICommand RegenerateWorkshopPreviewCommand => _regenerateWorkshopPreviewCommand;

    public ICommand ApplyWorkshopPreviewCommand => _applyWorkshopPreviewCommand;

    public ICommand ApplyAndSaveWorkshopPreviewCommand => _applyAndSaveWorkshopPreviewCommand;

    public ICommand OpenWorkshopPageCommand => _openWorkshopPageCommand;

    public ICommand OpenLocalWorkshopDirectoryCommand => _openLocalWorkshopDirectoryCommand;

    public ICommand EnableMarkedWorkshopItemsCommand => _enableMarkedWorkshopItemsCommand;

    public ICommand DisableMarkedWorkshopItemsCommand => _disableMarkedWorkshopItemsCommand;

    public ICommand RemoveMarkedWorkshopItemsCommand => _removeMarkedWorkshopItemsCommand;

    public ICommand ClearMarkedWorkshopItemsCommand => _clearMarkedWorkshopItemsCommand;

    public ICommand ResolveWorkshopDependenciesCommand => _resolveWorkshopDependenciesCommand;

    public ICommand ResolveSelectedWorkshopDependenciesCommand => _resolveSelectedWorkshopDependenciesCommand;

    public ICommand MoveWorkshopMapUpCommand => _moveWorkshopMapUpCommand;

    public ICommand MoveWorkshopMapDownCommand => _moveWorkshopMapDownCommand;

    public ICommand ApplyValidationSuggestionCommand => _applyValidationSuggestionCommand;

    public ICommand RemoveSingleWorkshopItemCommand => _removeSingleWorkshopItemCommand;

    public ICommand ToggleFavoriteWorkshopItemCommand => _toggleFavoriteWorkshopItemCommand;

    public string WorkshopImportInput
    {
        get => _workshopImportInput;
        set
        {
            if (SetProperty(ref _workshopImportInput, value))
            {
                RaiseWorkshopCommandCanExecuteChanged();
            }
        }
    }

    public string WorkshopStatusMessage
    {
        get => _workshopStatusMessage;
        private set => SetProperty(ref _workshopStatusMessage, value);
    }

    public string CurrentWorkshopItemsText
    {
        get => _currentWorkshopItemsText;
        private set => SetProperty(ref _currentWorkshopItemsText, value);
    }

    public string CurrentModsText
    {
        get => _currentModsText;
        private set => SetProperty(ref _currentModsText, value);
    }

    public string CurrentMapText
    {
        get => _currentMapText;
        private set => SetProperty(ref _currentMapText, value);
    }

    public string WorkshopConfigurationWarningText
    {
        get => _workshopConfigurationWarningText;
        private set => SetProperty(ref _workshopConfigurationWarningText, value);
    }

    public string WorkshopPreviewWorkshopItemsText
    {
        get => _workshopPreviewWorkshopItemsText;
        set => SetProperty(ref _workshopPreviewWorkshopItemsText, value);
    }

    public string WorkshopPreviewModsText
    {
        get => _workshopPreviewModsText;
        set => SetProperty(ref _workshopPreviewModsText, value);
    }

    public string WorkshopPreviewMapText
    {
        get => _workshopPreviewMapText;
        set => SetProperty(ref _workshopPreviewMapText, NormalizeMapPreview(value));
    }

    public string ValidationSuggestedWorkshopItemsText
    {
        get => _validationSuggestedWorkshopItemsText;
        private set => SetProperty(ref _validationSuggestedWorkshopItemsText, value);
    }

    public string ValidationSuggestedModsText
    {
        get => _validationSuggestedModsText;
        private set => SetProperty(ref _validationSuggestedModsText, value);
    }

    public string ValidationSuggestedMapText
    {
        get => _validationSuggestedMapText;
        private set => SetProperty(ref _validationSuggestedMapText, value);
    }

    public string WorkshopSearchText
    {
        get => _workshopSearchText;
        set
        {
            if (SetProperty(ref _workshopSearchText, value))
            {
                RefreshWorkshopCollectionView();
            }
        }
    }

    public string WorkshopScanDiagnosticsText
    {
        get => _workshopScanDiagnosticsText;
        private set => SetProperty(ref _workshopScanDiagnosticsText, value);
    }

    public bool ShowOnlyEnabledWorkshopItems
    {
        get => _showOnlyEnabledWorkshopItems;
        set
        {
            if (SetProperty(ref _showOnlyEnabledWorkshopItems, value))
            {
                RefreshWorkshopCollectionView();
            }
        }
    }

    public bool ShowOnlyInstalledWorkshopItems
    {
        get => _showOnlyInstalledWorkshopItems;
        set
        {
            if (SetProperty(ref _showOnlyInstalledWorkshopItems, value))
            {
                RefreshWorkshopCollectionView();
            }
        }
    }

    public bool ShowOnlyMapWorkshopItems
    {
        get => _showOnlyMapWorkshopItems;
        set
        {
            if (SetProperty(ref _showOnlyMapWorkshopItems, value))
            {
                RefreshWorkshopCollectionView();
            }
        }
    }

    public bool ShowOnlyWarningWorkshopItems
    {
        get => _showOnlyWarningWorkshopItems;
        set
        {
            if (SetProperty(ref _showOnlyWarningWorkshopItems, value))
            {
                RefreshWorkshopCollectionView();
            }
        }
    }

    public WorkshopFilterMode SelectedWorkshopFilterMode
    {
        get => _selectedWorkshopFilterMode;
        set
        {
            if (SetProperty(ref _selectedWorkshopFilterMode, value))
            {
                ShowOnlyEnabledWorkshopItems = value == WorkshopFilterMode.Enabled;
                ShowOnlyInstalledWorkshopItems = value == WorkshopFilterMode.Installed;
                ShowOnlyMapWorkshopItems = value == WorkshopFilterMode.MapMods;
                ShowOnlyWarningWorkshopItems = value == WorkshopFilterMode.Warning;
                ShowOnlyFavoritesWorkshopItems = value == WorkshopFilterMode.Favorites;
                RefreshWorkshopCollectionView();
            }
        }
    }

    private bool _showOnlyFavoritesWorkshopItems;

    public bool ShowOnlyFavoritesWorkshopItems
    {
        get => _showOnlyFavoritesWorkshopItems;
        set
        {
            if (SetProperty(ref _showOnlyFavoritesWorkshopItems, value))
            {
                RefreshWorkshopCollectionView();
            }
        }
    }

    public WorkshopItemViewModel? SelectedWorkshopItem
    {
        get => _selectedWorkshopItem;
        set
        {
            if (SetProperty(ref _selectedWorkshopItem, value))
            {
                OnPropertyChanged(nameof(SelectedWorkshopItemTitle));
                OnPropertyChanged(nameof(SelectedWorkshopItemDetail));
                OnPropertyChanged(nameof(SelectedWorkshopItemSourceSummary));
                OnPropertyChanged(nameof(SelectedWorkshopItemModIdsText));
                OnPropertyChanged(nameof(SelectedWorkshopItemRequiredModIdsText));
                OnPropertyChanged(nameof(SelectedWorkshopItemMapFoldersText));
                OnPropertyChanged(nameof(SelectedWorkshopItemNote));
                OnPropertyChanged(nameof(SelectedWorkshopItemWarningSummary));
                OnPropertyChanged(nameof(SelectedWorkshopItemMissingDependenciesText));
                OnPropertyChanged(nameof(SelectedWorkshopItemLocalDirectoryPath));
                RaiseWorkshopCommandCanExecuteChanged();
            }
        }
    }

    public WorkshopMapItemViewModel? SelectedWorkshopMapItem
    {
        get => _selectedWorkshopMapItem;
        set
        {
            if (SetProperty(ref _selectedWorkshopMapItem, value))
            {
                RaiseWorkshopCommandCanExecuteChanged();
            }
        }
    }

    public ServerOptionValidationIssue? SelectedWorkshopValidationIssue
    {
        get => _selectedWorkshopValidationIssue;
        set
        {
            if (SetProperty(ref _selectedWorkshopValidationIssue, value))
            {
                FocusValidationIssue(value);
            }
        }
    }

    public string WorkshopSummary => $"共 {WorkshopItems.Count} 个条目，启用 {WorkshopItems.Count(item => item.IsEnabled)} 个，已下载 {WorkshopItems.Count(item => item.IsLocalInstalled)} 个，已勾选 {MarkedWorkshopItemsCount} 个，当前显示 {_visibleWorkshopCount} 个";

    public string WorkshopPreviewHint => $"自动生成时会优先放入已启用地图 Mod 的地图目录，并强制把 {DefaultBaseMapName} 放在最后。你仍然可以手动微调，但应用前会再次纠正默认地图顺序。";

    public string WorkshopMapEditorHint => $"地图目录列表会自动汇总已启用地图 Mod 与当前 Map 配置中的额外目录。{DefaultBaseMapName} 固定在最后，不能上移或下移。";

    public string SelectedWorkshopItemTitle => SelectedWorkshopItem?.Title ?? "未选择条目";

    public string SelectedWorkshopItemDetail => SelectedWorkshopItem?.DetailSummary ?? "请先在左侧选择一个 Workshop 条目。";

    public string SelectedWorkshopItemSourceSummary => SelectedWorkshopItem?.SourceSummary ?? "未选择条目";

    public string SelectedWorkshopItemModIdsText => SelectedWorkshopItem?.ModIdsText ?? "未选择条目";

    public string SelectedWorkshopItemRequiredModIdsText => SelectedWorkshopItem?.RequiredModIdsText ?? "未选择条目";

    public string SelectedWorkshopItemMapFoldersText => SelectedWorkshopItem?.MapFoldersText ?? "未选择条目";

    public string SelectedWorkshopItemNote => SelectedWorkshopItem?.NoteSummary ?? "未选择条目";

    public string SelectedWorkshopItemWarningSummary => SelectedWorkshopItem?.WarningSummary ?? "未选择条目";

    public string SelectedWorkshopItemMissingDependenciesText => GetSelectedWorkshopItemMissingDependenciesText();

    public string SelectedWorkshopItemLocalDirectoryPath => SelectedWorkshopItem?.LocalDirectoryPath ?? string.Empty;

    public int MarkedWorkshopItemsCount => WorkshopItems.Count(item => item.IsMarked);

    public string WorkshopValidationSummary => WorkshopValidationIssues.Count == 0
        ? "当前没有检测到明显的 Workshop / Mods / Map 配置问题。"
        : $"已发现 {WorkshopValidationIssues.Count} 项配置问题或提示。";

    public Brush WorkshopItemsFieldBorderBrush => IsValidationTargetHighlighted("WorkshopItems") ? Brushes.OrangeRed : Brushes.Silver;

    public Brush ModsFieldBorderBrush => IsValidationTargetHighlighted("Mods") ? Brushes.OrangeRed : Brushes.Silver;

    public Brush MapFieldBorderBrush => IsValidationTargetHighlighted("Map") ? Brushes.OrangeRed : Brushes.Silver;

    public double WorkshopItemsFieldBorderThickness => IsValidationTargetHighlighted("WorkshopItems") ? 2 : 1;

    public double ModsFieldBorderThickness => IsValidationTargetHighlighted("Mods") ? 2 : 1;

    public double MapFieldBorderThickness => IsValidationTargetHighlighted("Map") ? 2 : 1;

    public bool CanImportWorkshopInput => !_isWorkshopBusy && !string.IsNullOrWhiteSpace(WorkshopImportInput);

    public bool CanScanInstalledWorkshopItems => !_isWorkshopBusy;

    public bool CanReloadWorkshopManager => !_isWorkshopBusy;

    public bool CanRegenerateWorkshopPreview => !_isWorkshopBusy && WorkshopItems.Count > 0;

    public bool CanApplyWorkshopPreview => !_isWorkshopBusy && _serverIniDocument is not null && AllServerOptions.Count > 0;

    public bool CanOpenSelectedWorkshopPage => SelectedWorkshopItem is not null;

    public bool CanOpenSelectedLocalWorkshopDirectory => SelectedWorkshopItem is not null &&
                                                         !string.IsNullOrWhiteSpace(SelectedWorkshopItem.LocalDirectoryPath) &&
                                                         Directory.Exists(SelectedWorkshopItem.LocalDirectoryPath);

    public bool CanBatchOperateWorkshopItems => !_isWorkshopBusy && WorkshopItems.Any(item => item.IsMarked);

    public bool CanResolveWorkshopDependencies => !_isWorkshopBusy &&
                                                 WorkshopItems.Any(item => item.IsEnabled && item.RequiredModIds.Count > 0);

    public bool CanResolveSelectedWorkshopDependencies => !_isWorkshopBusy &&
                                                          SelectedWorkshopItem is not null &&
                                                          SelectedWorkshopItem.RequiredModIds.Count > 0;

    public bool CanMoveSelectedWorkshopMapUp => CanMoveWorkshopMap(SelectedWorkshopMapItem, -1);

    public bool CanMoveSelectedWorkshopMapDown => CanMoveWorkshopMap(SelectedWorkshopMapItem, 1);

    public bool CanApplyValidationSuggestion => !_isWorkshopBusy &&
                                                (!string.Equals(WorkshopPreviewWorkshopItemsText, ValidationSuggestedWorkshopItemsText, StringComparison.Ordinal) ||
                                                 !string.Equals(WorkshopPreviewModsText, ValidationSuggestedModsText, StringComparison.Ordinal) ||
                                                 !string.Equals(WorkshopPreviewMapText, ValidationSuggestedMapText, StringComparison.Ordinal));

    private void InitializeWorkshopFeature()
    {
        WorkshopCollectionView = CollectionViewSource.GetDefaultView(WorkshopItems);
        WorkshopCollectionView.Filter = FilterWorkshopItem;
        WorkshopItems.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(WorkshopSummary));
            OnPropertyChanged(nameof(MarkedWorkshopItemsCount));
            OnPropertyChanged(nameof(WorkshopValidationSummary));
            RefreshWorkshopCollectionView();
            RaiseWorkshopCommandCanExecuteChanged();
        };
        WorkshopMapItems.CollectionChanged += (_, _) => RaiseWorkshopCommandCanExecuteChanged();
        InitializeSortingCommands();
        InitializePresetCommands();
        RefreshWorkshopScanDiagnostics();
    }

    private void InitializeWorkshopCommands()
    {
        _importWorkshopInputCommand = new RelayCommand(_ => ImportWorkshopInput(), _ => CanImportWorkshopInput);
        _scanInstalledWorkshopItemsCommand = new RelayCommand(_ => ScanInstalledWorkshopItems(), _ => CanScanInstalledWorkshopItems);
        _reloadWorkshopManagerCommand = new RelayCommand(_ => ReloadWorkshopManager(), _ => CanReloadWorkshopManager);
        _regenerateWorkshopPreviewCommand = new RelayCommand(_ => RegenerateWorkshopPreview(), _ => CanRegenerateWorkshopPreview);
        _applyWorkshopPreviewCommand = new RelayCommand(_ => ApplyWorkshopPreview(false), _ => CanApplyWorkshopPreview);
        _applyAndSaveWorkshopPreviewCommand = new RelayCommand(_ => ApplyWorkshopPreview(true), _ => CanApplyWorkshopPreview);
        _openWorkshopPageCommand = new RelayCommand(_ => OpenSelectedWorkshopPage(), _ => CanOpenSelectedWorkshopPage);
        _openLocalWorkshopDirectoryCommand = new RelayCommand(_ => OpenSelectedLocalWorkshopDirectory(), _ => CanOpenSelectedLocalWorkshopDirectory);
        _enableMarkedWorkshopItemsCommand = new RelayCommand(_ => SetMarkedWorkshopItemsEnabled(true), _ => CanBatchOperateWorkshopItems);
        _disableMarkedWorkshopItemsCommand = new RelayCommand(_ => SetMarkedWorkshopItemsEnabled(false), _ => CanBatchOperateWorkshopItems);
        _removeMarkedWorkshopItemsCommand = new RelayCommand(_ => RemoveMarkedWorkshopItems(), _ => CanBatchOperateWorkshopItems);
        _clearMarkedWorkshopItemsCommand = new RelayCommand(_ => ClearMarkedWorkshopItems(), _ => CanBatchOperateWorkshopItems);
        _resolveWorkshopDependenciesCommand = new RelayCommand(_ => ResolveWorkshopDependencies(), _ => CanResolveWorkshopDependencies);
        _resolveSelectedWorkshopDependenciesCommand = new RelayCommand(_ => ResolveSelectedWorkshopDependencies(), _ => CanResolveSelectedWorkshopDependencies);
        _moveWorkshopMapUpCommand = new RelayCommand(MoveWorkshopMapUp, parameter => CanMoveWorkshopMap(parameter as WorkshopMapItemViewModel, -1));
        _moveWorkshopMapDownCommand = new RelayCommand(MoveWorkshopMapDown, parameter => CanMoveWorkshopMap(parameter as WorkshopMapItemViewModel, 1));
        _applyValidationSuggestionCommand = new RelayCommand(_ => ApplyValidationSuggestion(), _ => CanApplyValidationSuggestion);
        _removeSingleWorkshopItemCommand = new RelayCommand(param => RemoveSingleWorkshopItem(param as WorkshopItemViewModel), param => param is WorkshopItemViewModel);
        _toggleFavoriteWorkshopItemCommand = new RelayCommand(param => ToggleFavoriteWorkshopItem(param as WorkshopItemViewModel), param => param is WorkshopItemViewModel);
    }

    private void RaiseWorkshopCommandCanExecuteChanged()
    {
        OnPropertyChanged(nameof(WorkshopSummary));
        OnPropertyChanged(nameof(MarkedWorkshopItemsCount));
        OnPropertyChanged(nameof(CanImportWorkshopInput));
        OnPropertyChanged(nameof(CanScanInstalledWorkshopItems));
        OnPropertyChanged(nameof(CanReloadWorkshopManager));
        OnPropertyChanged(nameof(CanRegenerateWorkshopPreview));
        OnPropertyChanged(nameof(CanApplyWorkshopPreview));
        OnPropertyChanged(nameof(CanOpenSelectedWorkshopPage));
        OnPropertyChanged(nameof(CanOpenSelectedLocalWorkshopDirectory));
        OnPropertyChanged(nameof(CanBatchOperateWorkshopItems));
        OnPropertyChanged(nameof(CanResolveWorkshopDependencies));
        OnPropertyChanged(nameof(CanResolveSelectedWorkshopDependencies));
        OnPropertyChanged(nameof(CanMoveSelectedWorkshopMapUp));
        OnPropertyChanged(nameof(CanMoveSelectedWorkshopMapDown));
        OnPropertyChanged(nameof(CanApplyValidationSuggestion));
        OnPropertyChanged(nameof(WorkshopValidationSummary));
        _importWorkshopInputCommand?.RaiseCanExecuteChanged();
        _scanInstalledWorkshopItemsCommand?.RaiseCanExecuteChanged();
        _reloadWorkshopManagerCommand?.RaiseCanExecuteChanged();
        _regenerateWorkshopPreviewCommand?.RaiseCanExecuteChanged();
        _applyWorkshopPreviewCommand?.RaiseCanExecuteChanged();
        _applyAndSaveWorkshopPreviewCommand?.RaiseCanExecuteChanged();
        _openWorkshopPageCommand?.RaiseCanExecuteChanged();
        _openLocalWorkshopDirectoryCommand?.RaiseCanExecuteChanged();
        _enableMarkedWorkshopItemsCommand?.RaiseCanExecuteChanged();
        _disableMarkedWorkshopItemsCommand?.RaiseCanExecuteChanged();
        _removeMarkedWorkshopItemsCommand?.RaiseCanExecuteChanged();
        _clearMarkedWorkshopItemsCommand?.RaiseCanExecuteChanged();
        _resolveWorkshopDependenciesCommand?.RaiseCanExecuteChanged();
        _resolveSelectedWorkshopDependenciesCommand?.RaiseCanExecuteChanged();
        _moveWorkshopMapUpCommand?.RaiseCanExecuteChanged();
        _moveWorkshopMapDownCommand?.RaiseCanExecuteChanged();
        _applyValidationSuggestionCommand?.RaiseCanExecuteChanged();
        _removeSingleWorkshopItemCommand?.RaiseCanExecuteChanged();
        _sortWorkshopItemsCommand?.RaiseCanExecuteChanged();
        _detectDependencyCyclesCommand?.RaiseCanExecuteChanged();
        _saveModPresetCommand?.RaiseCanExecuteChanged();
        _loadModPresetCommand?.RaiseCanExecuteChanged();
        _deleteModPresetCommand?.RaiseCanExecuteChanged();
        _exportModPresetCommand?.RaiseCanExecuteChanged();
        _importModPresetCommand?.RaiseCanExecuteChanged();
        RaiseSortCommandCanExecuteChanged();
    }

    private bool FilterWorkshopItem(object item)
    {
        if (item is not WorkshopItemViewModel workshopItem)
        {
            return false;
        }

        if (workshopItem.IsHighlighted)
        {
            return true;
        }

        if (ShowOnlyEnabledWorkshopItems && !workshopItem.IsEnabled)
        {
            return false;
        }

        if (ShowOnlyInstalledWorkshopItems && !workshopItem.IsLocalInstalled)
        {
            return false;
        }

        if (ShowOnlyMapWorkshopItems && !workshopItem.IsMapMod)
        {
            return false;
        }

        if (ShowOnlyWarningWorkshopItems && !workshopItem.HasWarnings)
        {
            return false;
        }

        if (ShowOnlyFavoritesWorkshopItems && !workshopItem.IsFavorite)
        {
            return false;
        }

        var keyword = WorkshopSearchText.Trim();
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return true;
        }

        return workshopItem.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
               workshopItem.WorkshopId.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
               workshopItem.ModIds.Any(modId => modId.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
               workshopItem.RequiredModIds.Any(modId => modId.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private void RefreshWorkshopCollectionView()
    {
        WorkshopCollectionView?.Refresh();
        _visibleWorkshopCount = WorkshopCollectionView?.Cast<object>().Count() ?? 0;
        OnPropertyChanged(nameof(WorkshopSummary));
        OnPropertyChanged(nameof(MarkedWorkshopItemsCount));
    }

    private void ImportWorkshopInput()
    {
        _ = ImportWorkshopInputAsync();
    }

    private async Task ImportWorkshopInputAsync()
    {
        try
        {
            _isWorkshopBusy = true;
            RaiseWorkshopCommandCanExecuteChanged();
            WorkshopStatusMessage = "正在从创意工坊获取条目详情...";

            var importedItems = await _workshopModService.ImportFromInputAsync(WorkshopImportInput, Profile);
            if (importedItems.Count == 0)
            {
                WorkshopStatusMessage = "没有识别到可导入的 Workshop 条目，请检查 URL 或 ID。";
                return;
            }

            AddOrMergeWorkshopItems(importedItems, true, preventSuspiciousAutoEnable: true);
            RegenerateWorkshopPreview();
            RefreshWorkshopValidation();
            if (SelectedWorkshopValidationIssue is not null)
            {
                FocusValidationIssue(SelectedWorkshopValidationIssue);
            }
            var suspiciousCount = importedItems.Count(IsSuspiciousWorkshopDescriptor);
            WorkshopStatusMessage = suspiciousCount == 0
                ? $"已导入 {importedItems.Count} 个 Workshop 条目。"
                : $"已导入 {importedItems.Count} 个 Workshop 条目，其中 {suspiciousCount} 个存在可访问性或解析风险，已默认保持未启用。";
        }
        catch (Exception ex)
        {
            WorkshopStatusMessage = $"导入 Workshop 失败：{ex.Message}";
        }
        finally
        {
            _isWorkshopBusy = false;
            RaiseWorkshopCommandCanExecuteChanged();
        }
    }

    private void ScanInstalledWorkshopItems()
    {
        _ = ScanInstalledWorkshopItemsAsync();
    }

    private async Task ScanInstalledWorkshopItemsAsync()
    {
        try
        {
            _isWorkshopBusy = true;
            RaiseWorkshopCommandCanExecuteChanged();

            RefreshWorkshopScanDiagnostics();
            WorkshopStatusMessage = "正在后台扫描本机已下载的 Workshop 内容...";
            var installedItems = await RefreshInstalledWorkshopDescriptorCacheAsync(forceRefresh: true);
            AddOrMergeWorkshopItems(installedItems, false);
            _ = EnrichWorkshopTitlesAsync(installedItems, false);
            RefreshWorkshopValidation();
            if (SelectedWorkshopValidationIssue is not null)
            {
                FocusValidationIssue(SelectedWorkshopValidationIssue);
            }
            WorkshopStatusMessage = installedItems.Count == 0
                ? "未在本机扫描到已下载的 Project Zomboid Workshop 内容。"
                : $"已扫描并加入 {installedItems.Count} 个本机已下载条目。";
        }
        catch (Exception ex)
        {
            WorkshopStatusMessage = $"扫描本机已下载 Workshop 失败：{ex.Message}";
        }
        finally
        {
            _isWorkshopBusy = false;
            RaiseWorkshopCommandCanExecuteChanged();
        }
    }

    private void ReloadWorkshopManager()
    {
        _ = ReloadWorkshopManagerAsync();
    }

    private async Task ReloadWorkshopManagerAsync()
    {
        var reloadToken = Interlocked.Increment(ref _workshopReloadToken);

        try
        {
            _isWorkshopBusy = true;
            RaiseWorkshopCommandCanExecuteChanged();
            RefreshWorkshopScanDiagnostics();
            SyncWorkshopTextsFromCurrentIni();

            foreach (var item in WorkshopItems)
            {
                item.PropertyChanged -= OnWorkshopItemPropertyChanged;
            }

            SelectedWorkshopItem = null;
            WorkshopItems.Clear();

            var currentWorkshopIds = ParseSemicolonList(CurrentWorkshopItemsText);
            if (currentWorkshopIds.Count == 0)
            {
                WorkshopPreviewWorkshopItemsText = CurrentWorkshopItemsText;
                WorkshopPreviewModsText = CurrentModsText;
                WorkshopPreviewMapText = CurrentMapText;
                RebuildWorkshopMapItems();
                WorkshopStatusMessage = "当前服务器配置中还没有创意工坊条目，可以直接导入或扫描本机已下载内容。";
                RaiseWorkshopCommandCanExecuteChanged();
                return;
            }

            var placeholderDescriptors = currentWorkshopIds
                .Select(CreateCurrentConfigPlaceholderDescriptor)
                .ToList();
            AddOrMergeWorkshopItems(placeholderDescriptors, true);

            WorkshopPreviewWorkshopItemsText = CurrentWorkshopItemsText;
            WorkshopPreviewModsText = CurrentModsText;
            WorkshopPreviewMapText = CurrentMapText;
            RebuildWorkshopMapItems();
            WorkshopStatusMessage = "已载入当前配置，正在后台补齐本机已下载内容...";

            var installedItems = await RefreshInstalledWorkshopDescriptorCacheAsync(forceRefresh: true);
            if (reloadToken != _workshopReloadToken)
            {
                return;
            }

            var installedMap = installedItems.ToDictionary(item => item.WorkshopId, StringComparer.OrdinalIgnoreCase);
            var resolvedDescriptors = currentWorkshopIds
                .Select(workshopId => installedMap.TryGetValue(workshopId, out var descriptor)
                    ? descriptor
                    : CreateCurrentConfigPlaceholderDescriptor(workshopId))
                .ToList();

            AddOrMergeWorkshopItems(resolvedDescriptors, true);
            RegenerateWorkshopPreview();
            _ = EnrichWorkshopTitlesAsync(resolvedDescriptors, true, reloadToken);

            RefreshWorkshopValidation();
            if (SelectedWorkshopValidationIssue is not null)
            {
                FocusValidationIssue(SelectedWorkshopValidationIssue);
            }
            WorkshopStatusMessage = $"已从当前 ini 重载 {currentWorkshopIds.Count} 个创意工坊条目，并自动补齐可解析的 Mods / Map。";
        }
        catch (Exception ex)
        {
            WorkshopStatusMessage = $"重载 Mod 管理页失败：{ex.Message}";
        }
        finally
        {
            _isWorkshopBusy = false;
            RaiseWorkshopCommandCanExecuteChanged();
        }
    }

    private async Task<List<WorkshopItemDescriptor>> MergeRemoteWorkshopTitlesAsync(IEnumerable<WorkshopItemDescriptor> descriptors)
    {
        var descriptorList = descriptors.ToList();
        var workshopIds = descriptors
            .Select(item => item.WorkshopId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (workshopIds.Length == 0)
        {
            return descriptorList;
        }

        var remoteDetails = await _workshopModService.GetRemoteDetailsAsync(workshopIds);
        var remoteDetailMap = remoteDetails.ToDictionary(item => item.WorkshopId, StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < descriptorList.Count; index++)
        {
            var descriptor = descriptorList[index];
            if (!remoteDetailMap.TryGetValue(descriptor.WorkshopId, out var remoteDetail))
            {
                continue;
            }

            descriptorList[index] = new WorkshopItemDescriptor
            {
                WorkshopId = descriptor.WorkshopId,
                Title = !string.IsNullOrWhiteSpace(remoteDetail.Title) ? remoteDetail.Title : descriptor.Title,
                Author = !string.IsNullOrWhiteSpace(remoteDetail.Author) ? remoteDetail.Author : descriptor.Author,
                SourceLabel = descriptor.SourceLabel,
                IsLocalInstalled = descriptor.IsLocalInstalled,
                LocalDirectoryPath = descriptor.LocalDirectoryPath,
                ModIds = descriptor.ModIds
                    .Concat(remoteDetail.ModIds)
                    .Where(modId => !string.IsNullOrWhiteSpace(modId))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                RequiredModIds = descriptor.RequiredModIds,
                LoadAfter = descriptor.LoadAfter,
                LoadBefore = descriptor.LoadBefore,
                IncompatibleModIds = descriptor.IncompatibleModIds,
                Category = descriptor.Category != Core.Models.Enums.ModCategory.Undefined ? descriptor.Category : remoteDetail.Category,
                PreviewUrl = !string.IsNullOrWhiteSpace(remoteDetail.PreviewUrl) ? remoteDetail.PreviewUrl : descriptor.PreviewUrl,
                PreviewImagePath = !string.IsNullOrWhiteSpace(descriptor.PreviewImagePath) ? descriptor.PreviewImagePath : remoteDetail.PreviewImagePath,
                MapFolders = descriptor.MapFolders,
                Notes = descriptor.Notes
                    .Concat(remoteDetail.Notes)
                    .Where(note => !string.IsNullOrWhiteSpace(note))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
            };
        }

        return descriptorList;
    }

    private async Task<List<WorkshopItemDescriptor>> RefreshInstalledWorkshopDescriptorCacheAsync(bool forceRefresh)
    {
        if (!forceRefresh && _installedWorkshopDescriptorCache.Count > 0)
        {
            return _installedWorkshopDescriptorCache.Values.ToList();
        }

        RefreshWorkshopScanDiagnostics();
        var installedItems = await Task.Run(() => _workshopModService.ScanInstalledItems(Profile).ToList());
        _installedWorkshopDescriptorCache.Clear();
        foreach (var item in installedItems)
        {
            _installedWorkshopDescriptorCache[item.WorkshopId] = item;
        }

        return installedItems;
    }

    private void RefreshWorkshopScanDiagnostics()
    {
        var locations = _workshopModService.GetScanLocations(Profile);
        if (locations.Count == 0)
        {
            WorkshopScanDiagnosticsText = "当前未推断到任何 Workshop 扫描路径，请先确认服务器安装目录是否正确。";
            return;
        }

        WorkshopScanDiagnosticsText = string.Join(
            Environment.NewLine,
            locations.Select(location =>
                $"{location.SourceLabel} | {(location.Exists ? "已找到" : "不存在")} | 候选目录 {location.CandidateDirectoryCount} 个 | {location.RootPath}"));
    }

    private async Task EnrichWorkshopTitlesAsync(
        IEnumerable<WorkshopItemDescriptor> descriptors,
        bool enableImportedItems,
        int? expectedReloadToken = null)
    {
        try
        {
            var enrichedDescriptors = await MergeRemoteWorkshopTitlesAsync(descriptors);
            if (expectedReloadToken.HasValue && expectedReloadToken.Value != _workshopReloadToken)
            {
                return;
            }

            AddOrMergeWorkshopItems(enrichedDescriptors, enableImportedItems);
        }
        catch
        {
            // 远程标题补全失败时保留本地已解析结果，不阻断页面使用。
        }
    }

    private static WorkshopItemDescriptor CreateCurrentConfigPlaceholderDescriptor(string workshopId)
    {
        return new WorkshopItemDescriptor
        {
            WorkshopId = workshopId,
            Title = workshopId,
            SourceLabel = "当前服务器配置",
            Notes = ["当前条目未在本机找到已下载内容，无法自动补全 Mods / Map。"]
        };
    }

    private static WorkshopItemDescriptor CreateWorkshopItemSnapshotDescriptor(WorkshopItemViewModel item)
    {
        return new WorkshopItemDescriptor
        {
            WorkshopId = item.WorkshopId,
            Title = item.Title,
            Author = item.Author,
            SourceLabel = item.SourceSummary,
            IsLocalInstalled = item.IsLocalInstalled,
            LocalDirectoryPath = item.LocalDirectoryPath,
            ModIds = item.ModIds.ToList(),
            RequiredModIds = item.RequiredModIds.ToList(),
            LoadAfter = item.LoadAfter.ToList(),
            LoadBefore = item.LoadBefore.ToList(),
            IncompatibleModIds = item.IncompatibleModIds.ToList(),
            Category = item.Category,
            PreviewUrl = item.PreviewUrl,
            PreviewImagePath = item.PreviewImagePath,
            MapFolders = item.MapFolders.ToList(),
            Notes = []
        };
    }

    private void AddOrMergeWorkshopItems(
        IEnumerable<WorkshopItemDescriptor> descriptors,
        bool enableImportedItems,
        bool preventSuspiciousAutoEnable = false)
    {
        foreach (var descriptor in descriptors.Where(item => !string.IsNullOrWhiteSpace(item.WorkshopId)))
        {
            var existing = WorkshopItems.FirstOrDefault(item =>
                item.WorkshopId.Equals(descriptor.WorkshopId, StringComparison.OrdinalIgnoreCase));
            var shouldEnableItem = enableImportedItems &&
                                   (!preventSuspiciousAutoEnable || !IsSuspiciousWorkshopDescriptor(descriptor));

            if (existing is null)
            {
                var effectiveDescriptor = descriptor;
                if (descriptor.Category == Core.Models.Enums.ModCategory.Undefined &&
                    !string.IsNullOrWhiteSpace(descriptor.LocalDirectoryPath))
                {
                    var inferredCategory = _modCategoryService.InferCategory(descriptor.LocalDirectoryPath);
                    if (inferredCategory != Core.Models.Enums.ModCategory.Undefined)
                    {
                        effectiveDescriptor = new WorkshopItemDescriptor
                        {
                            WorkshopId = descriptor.WorkshopId,
                            Title = descriptor.Title,
                            Author = descriptor.Author,
                            SourceLabel = descriptor.SourceLabel,
                            IsLocalInstalled = descriptor.IsLocalInstalled,
                            LocalDirectoryPath = descriptor.LocalDirectoryPath,
                            ModIds = descriptor.ModIds,
                            RequiredModIds = descriptor.RequiredModIds,
                            LoadAfter = descriptor.LoadAfter,
                            LoadBefore = descriptor.LoadBefore,
                            IncompatibleModIds = descriptor.IncompatibleModIds,
                            Category = inferredCategory,
                            PreviewUrl = descriptor.PreviewUrl,
                            PreviewImagePath = descriptor.PreviewImagePath,
                            MapFolders = descriptor.MapFolders,
                            Notes = descriptor.Notes
                        };
                    }
                }

                var item = new WorkshopItemViewModel(effectiveDescriptor, shouldEnableItem);
                item.PropertyChanged += OnWorkshopItemPropertyChanged;
                WorkshopItems.Add(item);
                continue;
            }

            existing.Merge(descriptor, shouldEnableItem ? true : null);
        }

        UpdateWorkshopWarnings();

        if (SelectedWorkshopItem is null && WorkshopItems.Count > 0)
        {
            SelectedWorkshopItem = WorkshopItems[0];
        }

        RefreshWorkshopValidation();
        if (SelectedWorkshopValidationIssue is not null)
        {
            FocusValidationIssue(SelectedWorkshopValidationIssue);
        }
    }

    private void OnWorkshopItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkshopItemViewModel.IsEnabled))
        {
            UpdateWorkshopWarnings();
            RegenerateWorkshopPreview();
            RefreshWorkshopValidation();
            OnPropertyChanged(nameof(SelectedWorkshopItemMissingDependenciesText));
            if (SelectedWorkshopValidationIssue is not null)
            {
                FocusValidationIssue(SelectedWorkshopValidationIssue);
            }
            RaiseWorkshopCommandCanExecuteChanged();
            return;
        }

        if (e.PropertyName == nameof(WorkshopItemViewModel.IsMarked))
        {
            OnPropertyChanged(nameof(WorkshopSummary));
            OnPropertyChanged(nameof(MarkedWorkshopItemsCount));
            RaiseWorkshopCommandCanExecuteChanged();
            return;
        }

        if (e.PropertyName == nameof(WorkshopItemViewModel.HasWarnings) ||
            e.PropertyName == nameof(WorkshopItemViewModel.IsMapMod))
        {
            RefreshWorkshopCollectionView();
            OnPropertyChanged(nameof(SelectedWorkshopItemMissingDependenciesText));
            RaiseWorkshopCommandCanExecuteChanged();
        }
    }

    private void UpdateWorkshopWarnings()
    {
        var enabledItems = WorkshopItems.Where(item => item.IsEnabled).ToList();

        var duplicateModIdMap = enabledItems
            .SelectMany(item => item.ModIds.Select(modId => new { Item = item, ModId = modId }))
            .GroupBy(entry => entry.ModId, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(entry => entry.Item.WorkshopId).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            .ToDictionary(
                group => group.Key,
                group => group.Select(entry => entry.Item.Title).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                StringComparer.OrdinalIgnoreCase);

        var enabledModIds = enabledItems
            .SelectMany(item => item.ModIds)
            .Select(NormalizeWorkshopDependencyId)
            .Where(modId => !string.IsNullOrWhiteSpace(modId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var enabledMapItems = enabledItems.Where(item => item.IsMapMod).ToList();
        var enabledWorkshopIds = enabledItems
            .Select(item => item.WorkshopId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var effectiveMapOrder = ParseSemicolonList(WorkshopPreviewMapText);
        if (effectiveMapOrder.Count == 0)
        {
            effectiveMapOrder = ParseSemicolonList(CurrentMapText);
        }

        var baseMapIndex = effectiveMapOrder.FindIndex(map =>
            map.Equals(DefaultBaseMapName, StringComparison.OrdinalIgnoreCase));
        var hasBaseMapOrderProblem = baseMapIndex >= 0 && baseMapIndex < effectiveMapOrder.Count - 1;
        var enabledMapFolders = enabledMapItems
            .SelectMany(item => item.MapFolders)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mapCoverageMismatch = effectiveMapOrder
            .Where(map => !map.Equals(DefaultBaseMapName, StringComparison.OrdinalIgnoreCase))
            .Any(map => !enabledMapFolders.Contains(map)) ||
            enabledMapFolders.Any(map => !effectiveMapOrder.Contains(map, StringComparer.OrdinalIgnoreCase));

        foreach (var item in WorkshopItems)
        {
            var warnings = new List<string>();

            if (!item.IsLocalInstalled)
            {
                warnings.Add("本机未下载此条目，当前无法完整校验依赖与地图。");
            }

            if (IsSuspiciousWorkshopItem(item))
            {
                warnings.Add("未能解析公开标题或 Mod ID，条目可能已失效、隐藏、不兼容，或当前未成功完成下载。");
            }

            foreach (var requiredModId in item.RequiredModIds)
            {
                if (!enabledModIds.Contains(NormalizeWorkshopDependencyId(requiredModId)))
                {
                    warnings.Add(BuildMissingDependencyWarning(requiredModId));
                }
            }

            foreach (var incompatibleModId in item.IncompatibleModIds)
            {
                if (enabledModIds.Contains(NormalizeWorkshopDependencyId(incompatibleModId)))
                {
                    warnings.Add($"与 {incompatibleModId} 不兼容");
                }
            }

            foreach (var modId in item.ModIds)
            {
                if (duplicateModIdMap.TryGetValue(modId, out var owners))
                {
                    warnings.Add($"Mod ID 冲突：{modId} 同时来自 {string.Join(" / ", owners)}");
                }

                if (enabledWorkshopIds.Contains(modId))
                {
                    warnings.Add($"疑似误填：{modId} 看起来是 Workshop ID，不应直接写入 Mods。");
                }

                if (IsSuspiciousPreviewModId(modId))
                {
                    warnings.Add($"Mod ID 格式可疑：{modId}，建议在写回前清理为标准 mod.info id。");
                }
            }

            if (item.IsMapMod)
            {
                if (hasBaseMapOrderProblem)
                {
                    warnings.Add($"地图 Mod 需要排在 {DefaultBaseMapName} 之前。");
                }

                if (mapCoverageMismatch)
                {
                    warnings.Add("当前地图目录列表与已启用地图 Mod 不完全一致，请检查 Map 顺序和缺失项。");
                }
            }

            item.SetWarnings(warnings);
        }

        RefreshWorkshopCollectionView();

        if (SelectedWorkshopItem is not null)
        {
            OnPropertyChanged(nameof(SelectedWorkshopItemWarningSummary));
        }
    }

    private void RegenerateWorkshopPreview()
    {
        var enabledItems = WorkshopItems.Where(item => item.IsEnabled).ToList();

        // 按依赖关系拓扑排序
        var sortDescriptors = CreateSortDescriptors(enabledItems);

        var sortResult = _modSortService.TopologicalSort(sortDescriptors);
        var sortedWorkshopIdSet = sortResult.SortedWorkshopIds
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // 按排序结果重排 enabledItems
        var sortedEnabledItems = new List<WorkshopItemViewModel>();
        foreach (var workshopId in sortResult.SortedWorkshopIds)
        {
            var item = enabledItems.FirstOrDefault(i =>
                i.WorkshopId.Equals(workshopId, StringComparison.OrdinalIgnoreCase));
            if (item is not null)
            {
                sortedEnabledItems.Add(item);
            }
        }

        foreach (var item in enabledItems)
        {
            if (!sortedWorkshopIdSet.Contains(item.WorkshopId))
            {
                sortedEnabledItems.Add(item);
            }
        }

        var enabledWorkshopIds = sortedEnabledItems
            .Select(item => item.WorkshopId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var generatedModIds = sortedEnabledItems
            .SelectMany(item => item.ModIds)
            .Select(TryNormalizePreviewModId)
            .Where(modId => !string.IsNullOrWhiteSpace(modId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var preservedManualModIds = ParseSemicolonList(CurrentModsText)
            .Select(TryNormalizePreviewModId)
            .Where(modId => !string.IsNullOrWhiteSpace(modId))
            .Where(modId => !generatedModIds.Contains(modId, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var generatedMapFolders = sortedEnabledItems
            .SelectMany(item => item.MapFolders)
            .Where(map => !string.IsNullOrWhiteSpace(map))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var preservedCurrentMaps = ParseSemicolonList(CurrentMapText)
            .Where(map => !generatedMapFolders.Contains(map, StringComparer.OrdinalIgnoreCase))
            .ToList();

        WorkshopPreviewWorkshopItemsText = string.Join(';', enabledWorkshopIds);
        WorkshopPreviewModsText = string.Join(';', generatedModIds.Concat(preservedManualModIds).Distinct(StringComparer.OrdinalIgnoreCase));
        WorkshopPreviewMapText = NormalizeMapPreview(string.Join(';', generatedMapFolders.Concat(preservedCurrentMaps).Distinct(StringComparer.OrdinalIgnoreCase)));
        RebuildWorkshopMapItems();

        if (sortedEnabledItems.Count == 0)
        {
            WorkshopPreviewWorkshopItemsText = string.Empty;
            WorkshopPreviewModsText = string.Join(';', preservedManualModIds);
            WorkshopPreviewMapText = NormalizeMapPreview(string.Join(';', preservedCurrentMaps));
            RebuildWorkshopMapItems();
        }
    }

    private void ApplyWorkshopPreview(bool saveImmediately)
    {
        if (_serverIniDocument is null)
        {
            WorkshopStatusMessage = "当前没有已加载的服务器 ini，无法应用 Mod 预览。";
            return;
        }

        var workshopOption = FindServerOption("WorkshopItems");
        var modsOption = FindServerOption("Mods");
        var mapOption = FindServerOption("Map");
        if (workshopOption is null || modsOption is null || mapOption is null)
        {
            WorkshopStatusMessage = "当前 ini 中未找到 WorkshopItems / Mods / Map 字段。";
            return;
        }

        WorkshopPreviewMapText = NormalizeMapPreview(WorkshopPreviewMapText);
        workshopOption.Value = WorkshopPreviewWorkshopItemsText.Trim();
        modsOption.Value = WorkshopPreviewModsText.Trim();
        mapOption.Value = WorkshopPreviewMapText.Trim();

        SyncWorkshopTextsFromCurrentIni();
        WorkshopStatusMessage = saveImmediately
            ? "已应用 Mod 预览，并准备保存到服务器 ini。"
            : "已把生成结果写入当前 ini 编辑状态，尚未保存到文件。";

        if (saveImmediately)
        {
            SaveServerIni();
            SyncWorkshopTextsFromCurrentIni();
            WorkshopStatusMessage = "已应用 Mod 预览并保存到服务器 ini。";
        }
    }

    private void SetMarkedWorkshopItemsEnabled(bool enabled)
    {
        foreach (var item in WorkshopItems.Where(item => item.IsMarked))
        {
            item.IsEnabled = enabled;
        }

        UpdateWorkshopWarnings();
        RegenerateWorkshopPreview();
        RefreshWorkshopValidation();
        if (SelectedWorkshopValidationIssue is not null)
        {
            FocusValidationIssue(SelectedWorkshopValidationIssue);
        }
        WorkshopStatusMessage = enabled ? "已批量启用勾选条目。" : "已批量禁用勾选条目。";
        RaiseWorkshopCommandCanExecuteChanged();
    }

    private void RemoveMarkedWorkshopItems()
    {
        var markedItems = WorkshopItems.Where(item => item.IsMarked).ToList();
        foreach (var item in markedItems)
        {
            item.PropertyChanged -= OnWorkshopItemPropertyChanged;
            WorkshopItems.Remove(item);
        }

        if (SelectedWorkshopItem is not null && !WorkshopItems.Contains(SelectedWorkshopItem))
        {
            SelectedWorkshopItem = WorkshopItems.FirstOrDefault();
        }

        UpdateWorkshopWarnings();
        RegenerateWorkshopPreview();
        RefreshWorkshopValidation();
        if (SelectedWorkshopValidationIssue is not null)
        {
            FocusValidationIssue(SelectedWorkshopValidationIssue);
        }
        WorkshopStatusMessage = $"已从 Mod 管理列表移除 {markedItems.Count} 个勾选条目。";
        RaiseWorkshopCommandCanExecuteChanged();
    }

    private void RemoveSingleWorkshopItem(WorkshopItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.PropertyChanged -= OnWorkshopItemPropertyChanged;
        WorkshopItems.Remove(item);

        if (SelectedWorkshopItem == item)
        {
            SelectedWorkshopItem = WorkshopItems.FirstOrDefault();
        }

        UpdateWorkshopWarnings();
        RegenerateWorkshopPreview();
        RefreshWorkshopValidation();
        if (SelectedWorkshopValidationIssue is not null)
        {
            FocusValidationIssue(SelectedWorkshopValidationIssue);
        }
        WorkshopStatusMessage = $"已移除条目：{item.Title}";
        RaiseWorkshopCommandCanExecuteChanged();
    }

    private void ToggleFavoriteWorkshopItem(WorkshopItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsFavorite = !item.IsFavorite;
        WorkshopStatusMessage = item.IsFavorite
            ? $"已收藏：{item.Title}"
            : $"已取消收藏：{item.Title}";
    }

    private void ClearMarkedWorkshopItems()
    {
        foreach (var item in WorkshopItems.Where(item => item.IsMarked))
        {
            item.IsMarked = false;
        }

        WorkshopStatusMessage = "已清除批量勾选状态。";
        RaiseWorkshopCommandCanExecuteChanged();
    }

    private void ResolveWorkshopDependencies()
    {
        _ = ResolveWorkshopDependenciesAsync(null);
    }

    private void ResolveSelectedWorkshopDependencies()
    {
        _ = ResolveWorkshopDependenciesAsync(SelectedWorkshopItem);
    }

    private async Task ResolveWorkshopDependenciesAsync(WorkshopItemViewModel? targetItem)
    {
        try
        {
            _isWorkshopBusy = true;
            RaiseWorkshopCommandCanExecuteChanged();
            WorkshopStatusMessage = targetItem is null
                ? "正在补齐已启用条目的依赖项..."
                : $"正在补齐条目 {targetItem.Title} 的依赖项...";

            await RefreshInstalledWorkshopDescriptorCacheAsync(forceRefresh: true);
            var remoteResolvableItems = WorkshopItems
                .Where(item => item.ModIds.Count == 0)
                .Select(CreateWorkshopItemSnapshotDescriptor)
                .ToList();

            if (remoteResolvableItems.Count > 0)
            {
                var remotelyEnrichedItems = await MergeRemoteWorkshopTitlesAsync(remoteResolvableItems);
                AddOrMergeWorkshopItems(remotelyEnrichedItems, false);
            }

            var addedDescriptors = new List<WorkshopItemDescriptor>();
            var enabledWorkshopIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var unresolvedDependencies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var providerMap = _installedWorkshopDescriptorCache.Values
                .SelectMany(item => item.ModIds.Select(modId => new
                {
                    ModId = NormalizeWorkshopDependencyId(modId),
                    Descriptor = item
                }))
                .Where(entry => !string.IsNullOrWhiteSpace(entry.ModId))
                .GroupBy(entry => entry.ModId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First().Descriptor, StringComparer.OrdinalIgnoreCase);

            var seedItems = targetItem is null
                ? WorkshopItems.Where(item => item.IsEnabled && item.RequiredModIds.Count > 0).ToList()
                : (targetItem.RequiredModIds.Count > 0 ? [targetItem] : []);

            if (seedItems.Count == 0)
            {
                WorkshopStatusMessage = targetItem is null
                    ? "当前没有需要补齐的依赖项。"
                    : $"条目 {targetItem?.Title} 当前没有需要补齐的依赖项。";
                return;
            }

            var pendingItems = new Queue<WorkshopItemViewModel>(seedItems);
            var visitedWorkshopIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            while (true)
            {
                var enabledItems = WorkshopItems.Where(item => item.IsEnabled).ToList();
                var enabledModIds = enabledItems
                    .SelectMany(item => item.ModIds)
                    .Select(NormalizeWorkshopDependencyId)
                    .Where(modId => !string.IsNullOrWhiteSpace(modId))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var changed = false;

                var processingBatch = new List<WorkshopItemViewModel>();
                while (pendingItems.Count > 0)
                {
                    var currentItem = pendingItems.Dequeue();
                    if (visitedWorkshopIds.Add(currentItem.WorkshopId))
                    {
                        processingBatch.Add(currentItem);
                    }
                }

                if (processingBatch.Count == 0)
                {
                    break;
                }

                var missingDependencies = processingBatch
                    .SelectMany(item => item.RequiredModIds)
                    .Where(modId => !enabledModIds.Contains(NormalizeWorkshopDependencyId(modId)))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var requiredModId in missingDependencies)
                {
                    var normalizedRequiredModId = NormalizeWorkshopDependencyId(requiredModId);
                    var existingProvider = WorkshopItems.FirstOrDefault(item =>
                        item.ModIds.Any(modId => NormalizeWorkshopDependencyId(modId).Equals(normalizedRequiredModId, StringComparison.OrdinalIgnoreCase)));

                    if (existingProvider is not null)
                    {
                        if (!existingProvider.IsEnabled)
                        {
                            existingProvider.IsEnabled = true;
                            enabledWorkshopIds.Add(existingProvider.WorkshopId);
                            changed = true;
                        }

                        pendingItems.Enqueue(existingProvider);
                        continue;
                    }

                    if (providerMap.TryGetValue(normalizedRequiredModId, out var descriptor))
                    {
                        AddOrMergeWorkshopItems([descriptor], true);
                        addedDescriptors.Add(descriptor);
                        enabledWorkshopIds.Add(descriptor.WorkshopId);
                        changed = true;
                        var addedItem = WorkshopItems.FirstOrDefault(item =>
                            item.WorkshopId.Equals(descriptor.WorkshopId, StringComparison.OrdinalIgnoreCase));
                        if (addedItem is not null)
                        {
                            pendingItems.Enqueue(addedItem);
                        }
                        continue;
                    }

                    unresolvedDependencies.Add(BuildDependencyDisplayValue(requiredModId));
                }

                if (!changed && pendingItems.Count == 0)
                {
                    break;
                }
            }

            if (addedDescriptors.Count > 0)
            {
                _ = EnrichWorkshopTitlesAsync(
                    addedDescriptors.DistinctBy(item => item.WorkshopId, StringComparer.OrdinalIgnoreCase).ToList(),
                    true);
            }

            UpdateWorkshopWarnings();
            RegenerateWorkshopPreview();
            RefreshWorkshopValidation();
            if (SelectedWorkshopValidationIssue is not null)
            {
                FocusValidationIssue(SelectedWorkshopValidationIssue);
            }

            var messageParts = new List<string>();
            if (enabledWorkshopIds.Count > 0)
            {
                messageParts.Add($"已启用或加入 {enabledWorkshopIds.Count} 个依赖条目");
            }

            if (unresolvedDependencies.Count > 0)
            {
                messageParts.Add($"仍有 {unresolvedDependencies.Count} 个依赖未能自动补齐");
            }

            WorkshopStatusMessage = messageParts.Count == 0
                ? (targetItem is null
                    ? "当前没有需要补齐的依赖项。"
                    : $"条目 {targetItem.Title} 当前没有需要补齐的依赖项。")
                : BuildDependencyResolutionStatusMessage(targetItem, messageParts, unresolvedDependencies);
        }
        catch (Exception ex)
        {
            WorkshopStatusMessage = $"补齐依赖项失败：{ex.Message}";
        }
        finally
        {
            _isWorkshopBusy = false;
            RaiseWorkshopCommandCanExecuteChanged();
        }
    }

    private static string BuildDependencyResolutionStatusMessage(
        WorkshopItemViewModel? targetItem,
        List<string> messageParts,
        HashSet<string> unresolvedDependencies)
    {
        var prefix = targetItem is null
            ? string.Empty
            : $"条目 {targetItem.Title}：";

        if (unresolvedDependencies.Count == 0)
        {
            return $"{prefix}{string.Join("，", messageParts)}。";
        }

        var unresolvedPreview = string.Join("; ", unresolvedDependencies.Take(8));
        var suffix = unresolvedDependencies.Count > 8 ? " ..." : string.Empty;
        return $"{prefix}{string.Join("，", messageParts)}。未补齐示例：{unresolvedPreview}{suffix}";
    }

    private static string BuildMissingDependencyWarning(string rawDependencyId)
    {
        var normalizedDependencyId = NormalizeWorkshopDependencyId(rawDependencyId);
        return string.Equals(rawDependencyId, normalizedDependencyId, StringComparison.Ordinal)
            ? $"缺少依赖 Mod：{normalizedDependencyId}"
            : $"缺少依赖 Mod：{rawDependencyId} -> {normalizedDependencyId}";
    }

    private static string BuildDependencyDisplayValue(string rawDependencyId)
    {
        var normalizedDependencyId = NormalizeWorkshopDependencyId(rawDependencyId);
        return string.Equals(rawDependencyId, normalizedDependencyId, StringComparison.Ordinal)
            ? normalizedDependencyId
            : $"{rawDependencyId} -> {normalizedDependencyId}";
    }

    private static string NormalizeWorkshopDependencyId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        normalized = normalized.Trim('"', '\'');
        normalized = normalized.TrimStart('\\', '/');
        return normalized.Trim();
    }

    private static bool IsSuspiciousWorkshopDescriptor(WorkshopItemDescriptor descriptor)
    {
        return !descriptor.IsLocalInstalled &&
               descriptor.ModIds.Count == 0 &&
               (string.IsNullOrWhiteSpace(descriptor.Title) ||
                descriptor.Title.Equals(descriptor.WorkshopId, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsSuspiciousWorkshopItem(WorkshopItemViewModel item)
    {
        return !item.IsLocalInstalled &&
               item.ModIds.Count == 0 &&
               item.Title.Equals(item.WorkshopId, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSuspiciousPreviewModId(string modId)
    {
        if (string.IsNullOrWhiteSpace(modId))
        {
            return false;
        }

        var normalized = modId.Trim();
        return long.TryParse(normalized, out _) || normalized.Contains('/') || normalized.Contains('\\');
    }

    private static string TryNormalizePreviewModId(string rawModId)
    {
        if (string.IsNullOrWhiteSpace(rawModId))
        {
            return string.Empty;
        }

        var normalized = rawModId.Trim().Trim('"', '\'');
        var workshopPrefixSeparatorIndex = normalized.IndexOf('/');
        if (workshopPrefixSeparatorIndex > 0 &&
            long.TryParse(normalized[..workshopPrefixSeparatorIndex], out _))
        {
            normalized = normalized[(workshopPrefixSeparatorIndex + 1)..].Trim();
        }

        if (normalized.Contains('/') || normalized.Contains('\\'))
        {
            return string.Empty;
        }

        return long.TryParse(normalized, out _) ? string.Empty : normalized;
    }

    private void OpenSelectedWorkshopPage()
    {
        if (SelectedWorkshopItem is null)
        {
            return;
        }

        try
        {
            var url = $"https://steamcommunity.com/sharedfiles/filedetails/?id={SelectedWorkshopItem.WorkshopId}";
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            WorkshopStatusMessage = $"已打开 Workshop 页面：{SelectedWorkshopItem.Title}";
        }
        catch (Exception ex)
        {
            WorkshopStatusMessage = $"打开 Workshop 页面失败：{ex.Message}";
        }
    }

    private void OpenSelectedLocalWorkshopDirectory()
    {
        if (!CanOpenSelectedLocalWorkshopDirectory || SelectedWorkshopItem is null)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(SelectedWorkshopItem.LocalDirectoryPath) { UseShellExecute = true });
            WorkshopStatusMessage = $"已打开本地 Mod 目录：{SelectedWorkshopItem.LocalDirectoryPath}";
        }
        catch (Exception ex)
        {
            WorkshopStatusMessage = $"打开本地 Mod 目录失败：{ex.Message}";
        }
    }

    private void SyncWorkshopTextsFromCurrentIni()
    {
        CurrentWorkshopItemsText = FindServerOption("WorkshopItems")?.Value ?? string.Empty;
        CurrentModsText = FindServerOption("Mods")?.Value ?? string.Empty;
        CurrentMapText = NormalizeMapPreview(FindServerOption("Map")?.Value ?? string.Empty);
        WorkshopConfigurationWarningText = BuildWorkshopConfigurationWarning();
        RefreshWorkshopValidation();
    }

    private ServerOptionItemViewModel? FindServerOption(string key)
    {
        return AllServerOptions.FirstOrDefault(item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    private static List<string> ParseSemicolonList(string text)
    {
        return text
            .Split(['\r', '\n', ';', '；'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private string GetSelectedWorkshopItemMissingDependenciesText()
    {
        if (SelectedWorkshopItem is null)
        {
            return "未选择条目";
        }

        if (SelectedWorkshopItem.RequiredModIds.Count == 0)
        {
            return "当前条目未声明依赖 Mod。";
        }

        var enabledModIds = WorkshopItems
            .Where(item => item.IsEnabled)
            .SelectMany(item => item.ModIds)
            .Select(NormalizeWorkshopDependencyId)
            .Where(modId => !string.IsNullOrWhiteSpace(modId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missingDependencies = SelectedWorkshopItem.RequiredModIds
            .Where(modId => !enabledModIds.Contains(NormalizeWorkshopDependencyId(modId)))
            .Select(BuildDependencyDisplayValue)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return missingDependencies.Count == 0
            ? "当前条目依赖已满足。"
            : string.Join("; ", missingDependencies);
    }

    private void RebuildWorkshopMapItems()
    {
        if (_isSynchronizingWorkshopMapItems)
        {
            return;
        }

        _isSynchronizingWorkshopMapItems = true;
        try
        {
            var existingState = WorkshopMapItems
                .Select((item, index) => new
                {
                    item.MapFolder,
                    item.IsSelected,
                    Index = index
                })
                .ToDictionary(item => item.MapFolder, StringComparer.OrdinalIgnoreCase);

            var previewMaps = ParseSemicolonList(WorkshopPreviewMapText);
            var currentMaps = ParseSemicolonList(CurrentMapText);
            var enabledItems = WorkshopItems.Where(item => item.IsEnabled).ToList();
            var mapSourceMap = enabledItems
                .SelectMany(item => item.MapFolders.Select(mapFolder => new { MapFolder = mapFolder, ItemTitle = item.Title }))
                .GroupBy(entry => entry.MapFolder, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(entry => entry.ItemTitle).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    StringComparer.OrdinalIgnoreCase);

            var orderedFolders = new List<string>();
            AppendMapFolders(orderedFolders, WorkshopMapItems.Select(item => item.MapFolder));
            AppendMapFolders(orderedFolders, previewMaps);
            AppendMapFolders(orderedFolders, currentMaps);
            AppendMapFolders(orderedFolders, mapSourceMap.Keys.OrderBy(map => map, StringComparer.OrdinalIgnoreCase));
            orderedFolders.RemoveAll(map => map.Equals(DefaultBaseMapName, StringComparison.OrdinalIgnoreCase));

            foreach (var existingItem in WorkshopMapItems)
            {
                existingItem.PropertyChanged -= OnWorkshopMapItemPropertyChanged;
            }

            WorkshopMapItems.Clear();
            foreach (var mapFolder in orderedFolders)
            {
                var isSelected = existingState.TryGetValue(mapFolder, out var existing)
                    ? existing.IsSelected
                    : previewMaps.Contains(mapFolder, StringComparer.OrdinalIgnoreCase) ||
                      currentMaps.Contains(mapFolder, StringComparer.OrdinalIgnoreCase) ||
                      mapSourceMap.ContainsKey(mapFolder);

                var sourceSummary = mapSourceMap.TryGetValue(mapFolder, out var owners)
                    ? string.Join(" / ", owners)
                    : "当前 Map 配置";

                var item = new WorkshopMapItemViewModel
                {
                    MapFolder = mapFolder,
                    SourceSummary = sourceSummary,
                    IsSelected = isSelected
                };
                item.PropertyChanged += OnWorkshopMapItemPropertyChanged;
                WorkshopMapItems.Add(item);
            }

            if (previewMaps.Contains(DefaultBaseMapName, StringComparer.OrdinalIgnoreCase) ||
                currentMaps.Contains(DefaultBaseMapName, StringComparer.OrdinalIgnoreCase) ||
                WorkshopMapItems.Count > 0)
            {
                var baseItem = new WorkshopMapItemViewModel
                {
                    MapFolder = DefaultBaseMapName,
                    SourceSummary = "基础地图",
                    IsLocked = true,
                    IsSelected = true
                };
                baseItem.PropertyChanged += OnWorkshopMapItemPropertyChanged;
                WorkshopMapItems.Add(baseItem);
            }

            var selectedMapFolder = SelectedWorkshopMapItem?.MapFolder;
            if (!string.IsNullOrWhiteSpace(selectedMapFolder))
            {
                SelectedWorkshopMapItem = WorkshopMapItems.FirstOrDefault(item =>
                    item.MapFolder.Equals(selectedMapFolder, StringComparison.OrdinalIgnoreCase));
            }
        }
        finally
        {
            _isSynchronizingWorkshopMapItems = false;
            RaiseWorkshopCommandCanExecuteChanged();
        }
    }

    private static void AppendMapFolders(List<string> target, IEnumerable<string> values)
    {
        foreach (var value in values.Where(value => !string.IsNullOrWhiteSpace(value)))
        {
            if (!target.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                target.Add(value);
            }
        }
    }

    private void OnWorkshopMapItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isSynchronizingWorkshopMapItems || e.PropertyName != nameof(WorkshopMapItemViewModel.IsSelected))
        {
            return;
        }

        UpdateWorkshopPreviewMapFromMapItems();
        RefreshWorkshopValidation();
        if (SelectedWorkshopValidationIssue is not null)
        {
            FocusValidationIssue(SelectedWorkshopValidationIssue);
        }
    }

    private void UpdateWorkshopPreviewMapFromMapItems()
    {
        var selectedMaps = WorkshopMapItems
            .Where(item => item.IsSelected && !item.IsLocked)
            .Select(item => item.MapFolder)
            .ToList();

        if (WorkshopMapItems.Any(item => item.IsLocked && item.IsSelected))
        {
            selectedMaps.Add(DefaultBaseMapName);
        }

        WorkshopPreviewMapText = string.Join(';', selectedMaps);
    }

    private bool CanMoveWorkshopMap(WorkshopMapItemViewModel? item, int direction)
    {
        if (_isWorkshopBusy || item is null || item.IsLocked)
        {
            return false;
        }

        var index = WorkshopMapItems.IndexOf(item);
        if (index < 0)
        {
            return false;
        }

        var targetIndex = index + direction;
        if (targetIndex < 0 || targetIndex >= WorkshopMapItems.Count)
        {
            return false;
        }

        return !WorkshopMapItems[targetIndex].IsLocked;
    }

    private void MoveWorkshopMapUp(object? parameter)
    {
        MoveWorkshopMap(parameter as WorkshopMapItemViewModel, -1);
    }

    private void MoveWorkshopMapDown(object? parameter)
    {
        MoveWorkshopMap(parameter as WorkshopMapItemViewModel, 1);
    }

    private void MoveWorkshopMap(WorkshopMapItemViewModel? item, int direction)
    {
        if (!CanMoveWorkshopMap(item, direction) || item is null)
        {
            return;
        }

        var index = WorkshopMapItems.IndexOf(item);
        var targetIndex = index + direction;
        WorkshopMapItems.Move(index, targetIndex);
        SelectedWorkshopMapItem = item;
        UpdateWorkshopPreviewMapFromMapItems();
        RefreshWorkshopValidation();
        if (SelectedWorkshopValidationIssue is not null)
        {
            FocusValidationIssue(SelectedWorkshopValidationIssue);
        }
        RaiseWorkshopCommandCanExecuteChanged();
    }

    private static string NormalizeMapPreview(string text)
    {
        var maps = ParseSemicolonList(text)
            .Where(map => !map.Equals(DefaultBaseMapName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (text.Contains(DefaultBaseMapName, StringComparison.OrdinalIgnoreCase))
        {
            maps.Add(DefaultBaseMapName);
        }

        return string.Join(';', maps);
    }

    private string BuildWorkshopConfigurationWarning()
    {
        var workshopIds = ParseSemicolonList(CurrentWorkshopItemsText).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var suspiciousModIds = ParseSemicolonList(CurrentModsText)
            .Where(modId => workshopIds.Contains(modId))
            .ToList();
        var malformedModIds = ParseSemicolonList(CurrentModsText)
            .Where(IsSuspiciousPreviewModId)
            .ToList();

        if (suspiciousModIds.Count == 0 && malformedModIds.Count == 0)
        {
            return string.Empty;
        }

        var warningParts = new List<string>();
        if (suspiciousModIds.Count > 0)
        {
            warningParts.Add($"当前 Mods 中发现疑似误填的 Workshop ID：{string.Join("; ", suspiciousModIds)}");
        }

        if (malformedModIds.Count > 0)
        {
            warningParts.Add($"当前 Mods 中发现格式可疑的条目：{string.Join("; ", malformedModIds)}");
        }

        return string.Join("。", warningParts) + "。Mods 应填写 mod.info 的 id，而不是 Workshop 数字 ID 或 WorkshopID/ModID 组合。";
    }

    private void RefreshWorkshopValidation()
    {
        var previousSelection = SelectedWorkshopValidationIssue;
        var issues = new List<ServerOptionValidationIssue>();

        var currentWorkshopIds = ParseSemicolonList(CurrentWorkshopItemsText);
        var currentModIds = ParseSemicolonList(CurrentModsText);
        var currentMaps = ParseSemicolonList(CurrentMapText);

        var enabledItems = WorkshopItems.Where(item => item.IsEnabled).ToList();
        var availableWorkshopIds = WorkshopItems
            .Select(item => item.WorkshopId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var availableModIds = enabledItems
            .SelectMany(item => item.ModIds)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var availableMapFolders = enabledItems
            .SelectMany(item => item.MapFolders)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var workshopId in currentWorkshopIds.Where(workshopId => !availableWorkshopIds.Contains(workshopId)))
        {
            issues.Add(new ServerOptionValidationIssue
            {
                Severity = "警告",
                Target = "WorkshopItems",
                Message = $"当前配置中的 {workshopId} 未在已导入或已扫描条目中找到，无法进一步校验。",
                RelatedWorkshopId = workshopId
            });
        }

        foreach (var modId in currentModIds.Where(modId => currentWorkshopIds.Contains(modId, StringComparer.OrdinalIgnoreCase)))
        {
            issues.Add(new ServerOptionValidationIssue
            {
                Severity = "错误",
                Target = "Mods",
                Message = $"{modId} 疑似误填为 Workshop ID，Mods 应填写 mod.info 的 id。",
                RelatedWorkshopId = modId,
                RelatedModId = modId
            });
        }

        foreach (var modId in currentModIds.Where(modId => !availableModIds.Contains(modId) && !currentWorkshopIds.Contains(modId, StringComparer.OrdinalIgnoreCase)))
        {
            issues.Add(new ServerOptionValidationIssue
            {
                Severity = "提示",
                Target = "Mods",
                Message = $"{modId} 当前未匹配到任何已启用条目提供的 Mod ID，可能是历史残留、未下载条目或手动追加项。",
                RelatedModId = modId
            });
        }

        foreach (var item in enabledItems.Where(item => item.ModIds.Count > 0))
        {
            foreach (var modId in item.ModIds.Where(modId => !currentModIds.Contains(modId, StringComparer.OrdinalIgnoreCase)))
            {
                issues.Add(new ServerOptionValidationIssue
                {
                    Severity = "警告",
                    Target = "Mods",
                    Message = $"已启用条目 {item.Title} 提供 Mod ID {modId}，但当前 Mods 配置中缺失。",
                    RelatedWorkshopId = item.WorkshopId,
                    RelatedModId = modId
                });
            }
        }

        foreach (var item in enabledItems.Where(item => item.MapFolders.Count > 0))
        {
            foreach (var mapFolder in item.MapFolders.Where(mapFolder => !currentMaps.Contains(mapFolder, StringComparer.OrdinalIgnoreCase)))
            {
                issues.Add(new ServerOptionValidationIssue
                {
                    Severity = "警告",
                    Target = "Map",
                    Message = $"已启用地图条目 {item.Title} 提供地图目录 {mapFolder}，但当前 Map 配置中缺失。",
                    RelatedWorkshopId = item.WorkshopId,
                    RelatedMapFolder = mapFolder
                });
            }
        }

        foreach (var mapFolder in currentMaps.Where(mapFolder => !availableMapFolders.Contains(mapFolder) && !mapFolder.Equals(DefaultBaseMapName, StringComparison.OrdinalIgnoreCase)))
        {
            issues.Add(new ServerOptionValidationIssue
            {
                Severity = "提示",
                Target = "Map",
                Message = $"{mapFolder} 当前未匹配到任何已启用地图条目，可能是连接地图、历史残留或未下载条目。",
                RelatedMapFolder = mapFolder
            });
        }

        if (currentMaps.Count > 0 && !currentMaps.Last().Equals(DefaultBaseMapName, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ServerOptionValidationIssue
            {
                Severity = "错误",
                Target = "Map",
                Message = $"{DefaultBaseMapName} 必须位于最后，否则服务器地图加载可能异常。",
                RelatedMapFolder = DefaultBaseMapName
            });
        }

        WorkshopValidationIssues.Clear();
        foreach (var issue in issues)
        {
            WorkshopValidationIssues.Add(issue);
        }

        if (previousSelection is not null)
        {
            SelectedWorkshopValidationIssue = WorkshopValidationIssues.FirstOrDefault(issue =>
                issue.Target.Equals(previousSelection.Target, StringComparison.OrdinalIgnoreCase) &&
                issue.Message.Equals(previousSelection.Message, StringComparison.Ordinal) &&
                issue.RelatedWorkshopId.Equals(previousSelection.RelatedWorkshopId, StringComparison.OrdinalIgnoreCase) &&
                issue.RelatedModId.Equals(previousSelection.RelatedModId, StringComparison.OrdinalIgnoreCase) &&
                issue.RelatedMapFolder.Equals(previousSelection.RelatedMapFolder, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            SelectedWorkshopValidationIssue = null;
        }

        ValidationSuggestedWorkshopItemsText = WorkshopPreviewWorkshopItemsText;
        ValidationSuggestedModsText = WorkshopPreviewModsText;
        ValidationSuggestedMapText = WorkshopPreviewMapText;

        RaiseWorkshopCommandCanExecuteChanged();
    }

    private void ApplyValidationSuggestion()
    {
        WorkshopPreviewWorkshopItemsText = ValidationSuggestedWorkshopItemsText;
        WorkshopPreviewModsText = ValidationSuggestedModsText;
        WorkshopPreviewMapText = ValidationSuggestedMapText;
        RebuildWorkshopMapItems();
        WorkshopStatusMessage = "已将校验建议结果应用到当前预览，可继续检查后保存。";
        RaiseWorkshopCommandCanExecuteChanged();
    }

    private void FocusValidationIssue(ServerOptionValidationIssue? issue)
    {
        ClearValidationHighlights();

        if (issue is null)
        {
            RefreshWorkshopCollectionView();
            return;
        }

        _highlightedValidationTarget = issue.Target;

        WorkshopItemViewModel? matchedItem = null;
        if (!string.IsNullOrWhiteSpace(issue.RelatedWorkshopId))
        {
            matchedItem = WorkshopItems.FirstOrDefault(item =>
                item.WorkshopId.Equals(issue.RelatedWorkshopId, StringComparison.OrdinalIgnoreCase));
        }

        if (matchedItem is null && !string.IsNullOrWhiteSpace(issue.RelatedModId))
        {
            matchedItem = WorkshopItems.FirstOrDefault(item =>
                item.ModIds.Any(modId => modId.Equals(issue.RelatedModId, StringComparison.OrdinalIgnoreCase)));
        }

        if (matchedItem is null && !string.IsNullOrWhiteSpace(issue.RelatedMapFolder))
        {
            matchedItem = WorkshopItems.FirstOrDefault(item =>
                item.MapFolders.Any(map => map.Equals(issue.RelatedMapFolder, StringComparison.OrdinalIgnoreCase)));
        }

        if (matchedItem is not null)
        {
            matchedItem.IsHighlighted = true;
            RefreshWorkshopCollectionView();
            SelectedWorkshopItem = matchedItem;
        }
        else
        {
            RefreshWorkshopCollectionView();
        }

        RaiseWorkshopHighlightStateChanged();
    }

    private void ClearValidationHighlights()
    {
        _highlightedValidationTarget = string.Empty;
        foreach (var item in WorkshopItems.Where(item => item.IsHighlighted))
        {
            item.IsHighlighted = false;
        }

        RaiseWorkshopHighlightStateChanged();
    }

    private bool IsValidationTargetHighlighted(string target)
    {
        return _highlightedValidationTarget.Equals(target, StringComparison.OrdinalIgnoreCase);
    }

    private void RaiseWorkshopHighlightStateChanged()
    {
        OnPropertyChanged(nameof(WorkshopItemsFieldBorderBrush));
        OnPropertyChanged(nameof(ModsFieldBorderBrush));
        OnPropertyChanged(nameof(MapFieldBorderBrush));
        OnPropertyChanged(nameof(WorkshopItemsFieldBorderThickness));
        OnPropertyChanged(nameof(ModsFieldBorderThickness));
        OnPropertyChanged(nameof(MapFieldBorderThickness));
    }
}
