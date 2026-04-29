using PzServerManager.Core.Models;

namespace PzServerManager.App.ViewModels;

public sealed class WorkshopItemViewModel : ViewModelBase
{
    private readonly HashSet<string> _origins = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _notes = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _modIds = [];
    private readonly List<string> _requiredModIds = [];
    private readonly List<string> _mapFolders = [];
    private readonly List<string> _warnings = [];
    private bool _isMarked;
    private bool _isHighlighted;
    private bool _isEnabled;
    private string _title;
    private string _author = string.Empty;
    private bool _isLocalInstalled;
    private string _localDirectoryPath = string.Empty;

    public WorkshopItemViewModel(WorkshopItemDescriptor descriptor, bool isEnabled)
    {
        WorkshopId = descriptor.WorkshopId;
        _title = descriptor.Title;
        _isEnabled = isEnabled;
        Merge(descriptor, isEnabled);
    }

    public string WorkshopId { get; }

    public string Title
    {
        get => string.IsNullOrWhiteSpace(_title) ? WorkshopId : _title;
        private set => SetProperty(ref _title, value);
    }

    public string Author
    {
        get => _author;
        private set => SetProperty(ref _author, value);
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }

    public bool IsMarked
    {
        get => _isMarked;
        set => SetProperty(ref _isMarked, value);
    }

    public bool IsHighlighted
    {
        get => _isHighlighted;
        set => SetProperty(ref _isHighlighted, value);
    }

    public bool IsLocalInstalled
    {
        get => _isLocalInstalled;
        private set
        {
            if (SetProperty(ref _isLocalInstalled, value))
            {
                OnPropertyChanged(nameof(LocalStateText));
                OnPropertyChanged(nameof(DetailSummary));
            }
        }
    }

    public string LocalDirectoryPath
    {
        get => _localDirectoryPath;
        private set => SetProperty(ref _localDirectoryPath, value);
    }

    public IReadOnlyList<string> ModIds => _modIds;

    public IReadOnlyList<string> RequiredModIds => _requiredModIds;

    public IReadOnlyList<string> MapFolders => _mapFolders;

    public string SourceSummary => _origins.Count == 0 ? "未知来源" : string.Join(" / ", _origins);

    public string LocalStateText => IsLocalInstalled ? "已下载并完成本地解析" : "本机未找到已下载内容";

    public bool IsMapMod => _mapFolders.Count > 0;

    public bool HasWarnings => _warnings.Count > 0;

    public int WarningCount => _warnings.Count;

    public string ModIdsText => _modIds.Count == 0 ? "未解析到 Mod ID" : string.Join("; ", _modIds);

    public string RequiredModIdsText => _requiredModIds.Count == 0 ? "未解析到依赖 Mod ID" : string.Join("; ", _requiredModIds);

    public string MapFoldersText => _mapFolders.Count == 0 ? "未解析到地图目录" : string.Join("; ", _mapFolders);

    public string NoteSummary => _notes.Count == 0
        ? (IsLocalInstalled ? "可直接生成 Mods 与 Map 预览。" : "当前只能拿到工坊条目信息，无法自动补全 Mods / Map。")
        : string.Join("；", _notes);

    public string WarningSummary => _warnings.Count == 0 ? "无警告" : string.Join("；", _warnings);

    public string DetailSummary => $"Workshop ID：{WorkshopId} / Mod {ModIds.Count} 个 / 依赖 {RequiredModIds.Count} 个 / 地图 {MapFolders.Count} 个";

    public void Merge(WorkshopItemDescriptor descriptor, bool? forceEnable = null)
    {
        if (!string.IsNullOrWhiteSpace(descriptor.Title))
        {
            Title = descriptor.Title;
        }

        if (!string.IsNullOrWhiteSpace(descriptor.Author))
        {
            Author = descriptor.Author;
        }

        if (!string.IsNullOrWhiteSpace(descriptor.SourceLabel))
        {
            _origins.Add(descriptor.SourceLabel);
        }

        foreach (var note in descriptor.Notes.Where(note => !string.IsNullOrWhiteSpace(note)))
        {
            _notes.Add(note.Trim());
        }

        if (descriptor.IsLocalInstalled || descriptor.ModIds.Count > 0 || descriptor.MapFolders.Count > 0)
        {
            RemoveResolutionFailureNotes();
        }

        foreach (var modId in descriptor.ModIds.Where(modId => !string.IsNullOrWhiteSpace(modId)))
        {
            if (!_modIds.Contains(modId, StringComparer.OrdinalIgnoreCase))
            {
                _modIds.Add(modId);
            }
        }

        foreach (var requiredModId in descriptor.RequiredModIds.Where(requiredModId => !string.IsNullOrWhiteSpace(requiredModId)))
        {
            if (!_requiredModIds.Contains(requiredModId, StringComparer.OrdinalIgnoreCase))
            {
                _requiredModIds.Add(requiredModId);
            }
        }

        foreach (var mapFolder in descriptor.MapFolders.Where(mapFolder => !string.IsNullOrWhiteSpace(mapFolder)))
        {
            if (!_mapFolders.Contains(mapFolder, StringComparer.OrdinalIgnoreCase))
            {
                _mapFolders.Add(mapFolder);
            }
        }

        if (descriptor.IsLocalInstalled)
        {
            IsLocalInstalled = true;
        }

        if (!string.IsNullOrWhiteSpace(descriptor.LocalDirectoryPath))
        {
            LocalDirectoryPath = descriptor.LocalDirectoryPath;
        }

        if (forceEnable.HasValue)
        {
            IsEnabled = forceEnable.Value;
        }

        OnPropertyChanged(nameof(SourceSummary));
        OnPropertyChanged(nameof(ModIds));
        OnPropertyChanged(nameof(RequiredModIds));
        OnPropertyChanged(nameof(MapFolders));
        OnPropertyChanged(nameof(IsMapMod));
        OnPropertyChanged(nameof(ModIdsText));
        OnPropertyChanged(nameof(RequiredModIdsText));
        OnPropertyChanged(nameof(MapFoldersText));
        OnPropertyChanged(nameof(NoteSummary));
        OnPropertyChanged(nameof(WarningSummary));
        OnPropertyChanged(nameof(DetailSummary));
    }

    private void RemoveResolutionFailureNotes()
    {
        _notes.Remove("当前条目未在本机找到已下载内容，无法自动补全 Mods / Map。");
        _notes.Remove("本机未找到已下载目录，当前无法自动解析 Mods 和 Map。");
        _notes.Remove("未在已下载目录中找到可用的 mod.info。");
    }

    public void SetWarnings(IEnumerable<string> warnings)
    {
        _warnings.Clear();
        foreach (var warning in warnings.Where(warning => !string.IsNullOrWhiteSpace(warning)))
        {
            var normalized = warning.Trim();
            if (!_warnings.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                _warnings.Add(normalized);
            }
        }

        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(WarningSummary));
    }
}
