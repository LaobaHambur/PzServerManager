using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;

namespace PzServerManager.App.ViewModels;

public sealed class WorkshopItemViewModel : ViewModelBase
{
    private readonly HashSet<string> _origins = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _notes = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _modIds = [];
    private readonly List<string> _requiredModIds = [];
    private readonly List<string> _loadAfter = [];
    private readonly List<string> _loadBefore = [];
    private readonly List<string> _incompatibleModIds = [];
    private readonly List<string> _mapFolders = [];
    private readonly List<string> _warnings = [];
    private bool _hasConflict;
    private bool _isMarked;
    private bool _isHighlighted;
    private bool _isEnabled;
    private bool _isFavorite;
    private string _title;
    private string _author = string.Empty;
    private bool _isLocalInstalled;
    private string _localDirectoryPath = string.Empty;
    private string _previewUrl = string.Empty;
    private string _previewImagePath = string.Empty;
    private ModCategory _category = ModCategory.Undefined;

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
                OnPropertyChanged(nameof(StatusText));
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

    public IReadOnlyList<string> LoadAfter => _loadAfter;

    public IReadOnlyList<string> LoadBefore => _loadBefore;

    public IReadOnlyList<string> IncompatibleModIds => _incompatibleModIds;

    public IReadOnlyList<string> MapFolders => _mapFolders;

    public string SourceSummary => _origins.Count == 0 ? "未知来源" : string.Join(" / ", _origins);

    public string LocalStateText => IsLocalInstalled ? "已下载并完成本地解析" : "本机未找到已下载内容";

    public bool IsMapMod => _mapFolders.Count > 0;

    public ModCategory Category
    {
        get => _category;
        private set
        {
            if (SetProperty(ref _category, value))
            {
                OnPropertyChanged(nameof(CategoryDisplayName));
            }
        }
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (SetProperty(ref _isFavorite, value))
            {
                OnPropertyChanged(nameof(CategoryDisplayName));
            }
        }
    }

    public string PreviewUrl
    {
        get => _previewUrl;
        private set => SetProperty(ref _previewUrl, value);
    }

    public string PreviewImagePath
    {
        get => _previewImagePath;
        private set => SetProperty(ref _previewImagePath, value);
    }

    /// <summary>
    /// 优先使用本地预览图路径，其次使用远程 URL。两者都为空时返回空字符串。
    /// </summary>
    public string PreviewImageSource => !string.IsNullOrWhiteSpace(_previewImagePath)
        ? _previewImagePath
        : _previewUrl;

    public bool HasPreviewImage => !string.IsNullOrWhiteSpace(PreviewImageSource);

    public string CategoryDisplayName => _category switch
    {
        ModCategory.CoreRequirement => "核心依赖",
        ModCategory.Tweaks => "框架/调整",
        ModCategory.Resource => "资源",
        ModCategory.Map => "地图",
        ModCategory.Vehicle => "载具",
        ModCategory.Code => "代码",
        ModCategory.Clothes => "服装",
        ModCategory.Ui => "界面",
        ModCategory.Translation => "翻译",
        ModCategory.Other => "其他",
        _ => "未分类"
    };

    public bool HasWarnings => _warnings.Count > 0;

    public bool HasConflict => _hasConflict;

    public int WarningCount => _warnings.Count;

    public string ModIdsText => _modIds.Count == 0 ? "未解析到 Mod ID" : string.Join("; ", _modIds);

    public string RequiredModIdsText => _requiredModIds.Count == 0 ? "未解析到依赖 Mod ID" : string.Join("; ", _requiredModIds);

    public string LoadAfterText => _loadAfter.Count == 0 ? "无加载顺序约束" : string.Join("; ", _loadAfter);

    public string IncompatibleModIdsText => _incompatibleModIds.Count == 0 ? "无已知不兼容" : string.Join("; ", _incompatibleModIds);

    public string MapFoldersText => _mapFolders.Count == 0 ? "未解析到地图目录" : string.Join("; ", _mapFolders);

    public string NoteSummary => _notes.Count == 0
        ? (IsLocalInstalled ? "可直接生成 Mods 与 Map 预览。" : "当前只能拿到工坊条目信息，无法自动补全 Mods / Map。")
        : string.Join("；", _notes);

    public string WarningSummary => _warnings.Count == 0 ? "无警告" : string.Join("；", _warnings);

    public string DetailSummary => $"Workshop ID：{WorkshopId} / Mod {ModIds.Count} 个 / 依赖 {RequiredModIds.Count} 个 / 地图 {MapFolders.Count} 个";

    public string AuthorDisplayText => string.IsNullOrWhiteSpace(Author) ? "未知作者" : Author;

    public string DisplayModId => _modIds.Count > 0 ? _modIds[0] : string.Empty;

    public string StatusText
    {
        get
        {
            if (HasConflict) return "冲突";
            if (IsLocalInstalled) return "已安装";
            if (IsEnabled) return "已启用";
            return "待处理";
        }
    }

    public string StatusDetailText
    {
        get
        {
            if (HasConflict)
            {
                var conflictWarning = _warnings.FirstOrDefault(w =>
                    w.Contains("冲突", StringComparison.Ordinal) ||
                    w.Contains("疑似误填", StringComparison.Ordinal) ||
                    w.Contains("缺少依赖", StringComparison.Ordinal));
                return conflictWarning ?? WarningSummary;
            }
            if (!IsLocalInstalled) return "本机未下载";
            if (IsMapMod) return "地图模组";
            return "已就绪";
        }
    }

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

        foreach (var modId in descriptor.LoadAfter.Where(modId => !string.IsNullOrWhiteSpace(modId)))
        {
            if (!_loadAfter.Contains(modId, StringComparer.OrdinalIgnoreCase))
            {
                _loadAfter.Add(modId);
            }
        }

        foreach (var modId in descriptor.LoadBefore.Where(modId => !string.IsNullOrWhiteSpace(modId)))
        {
            if (!_loadBefore.Contains(modId, StringComparer.OrdinalIgnoreCase))
            {
                _loadBefore.Add(modId);
            }
        }

        foreach (var modId in descriptor.IncompatibleModIds.Where(modId => !string.IsNullOrWhiteSpace(modId)))
        {
            if (!_incompatibleModIds.Contains(modId, StringComparer.OrdinalIgnoreCase))
            {
                _incompatibleModIds.Add(modId);
            }
        }

        if (descriptor.Category != ModCategory.Undefined && _category == ModCategory.Undefined)
        {
            Category = descriptor.Category;
        }

        if (string.IsNullOrWhiteSpace(_previewImagePath) && !string.IsNullOrWhiteSpace(descriptor.PreviewImagePath))
        {
            PreviewImagePath = descriptor.PreviewImagePath;
            OnPropertyChanged(nameof(PreviewImageSource));
            OnPropertyChanged(nameof(HasPreviewImage));
        }

        if (string.IsNullOrWhiteSpace(_previewUrl) && !string.IsNullOrWhiteSpace(descriptor.PreviewUrl))
        {
            PreviewUrl = descriptor.PreviewUrl;
            OnPropertyChanged(nameof(PreviewImageSource));
            OnPropertyChanged(nameof(HasPreviewImage));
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
        OnPropertyChanged(nameof(LoadAfter));
        OnPropertyChanged(nameof(LoadBefore));
        OnPropertyChanged(nameof(IncompatibleModIds));
        OnPropertyChanged(nameof(MapFolders));
        OnPropertyChanged(nameof(IsMapMod));
        OnPropertyChanged(nameof(ModIdsText));
        OnPropertyChanged(nameof(RequiredModIdsText));
        OnPropertyChanged(nameof(LoadAfterText));
        OnPropertyChanged(nameof(IncompatibleModIdsText));
        OnPropertyChanged(nameof(MapFoldersText));
        OnPropertyChanged(nameof(NoteSummary));
        OnPropertyChanged(nameof(WarningSummary));
        OnPropertyChanged(nameof(DetailSummary));
        OnPropertyChanged(nameof(AuthorDisplayText));
        OnPropertyChanged(nameof(StatusText));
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

        _hasConflict = _warnings.Any(w =>
            w.Contains("冲突", StringComparison.Ordinal) ||
            w.Contains("疑似误填", StringComparison.Ordinal) ||
            w.Contains("缺少依赖", StringComparison.Ordinal));

        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(HasConflict));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(WarningSummary));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusDetailText));
    }
}
