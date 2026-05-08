using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private static readonly Dictionary<string, (int Order, string Title, string Subtitle)> ServerIniCategoryDefinitions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["网络"] = (10, "基础网络 (Network)", "端口、登录队列与连接入口"),
            ["玩家"] = (20, "玩家权限 (Access)", "PVP、安全系统与玩家显示"),
            ["账号"] = (30, "账号与白名单 (Account)", "加入密码、开放策略与白名单"),
            ["出生"] = (40, "出生与初始物资 (Spawn)", "固定出生点与新玩家初始物资"),
            ["世界"] = (50, "世界与地图 (World)", "世界规则、保存频率与环境行为"),
            ["地图"] = (60, "地图与场景 (Map)", "地图目录顺序与世界载入项"),
            ["聊天"] = (70, "聊天与广播 (Chat)", "聊天频道、欢迎消息与广播行为"),
            ["模组"] = (80, "模组与工坊 (Mods)", "WorkshopItems、Mods 与地图联动"),
            ["公开信息"] = (90, "公开信息 (Public)", "服务器公开名称与描述"),
            ["语音"] = (100, "语音与距离 (Voice)", "语音聊天开关和距离参数"),
            ["远程管理"] = (110, "远程管理 (RCON)", "RCON 端口与访问密码"),
            ["安全屋"] = (120, "安全屋 (Safehouse)", "安全屋占领规则"),
            ["派系"] = (130, "派系与组织 (Faction)", "派系创建条件与标签规则"),
            ["战利品"] = (140, "战利品与刷新 (Loot)", "物资刷新周期与分布"),
            ["时间"] = (150, "时间与暂停 (Time)", "无人在线暂停与时间流逝"),
            ["反作弊"] = (160, "反作弊 (Anti-Cheat)", "Lua 校验与防护开关"),
            ["Steam"] = (170, "Steam 集成 (Steam)", "Steam 展示与 VAC"),
            ["日志"] = (180, "日志与审计 (Logs)", "客户端行为日志与命令过滤")
        };

    private ICollectionView _consoleLogCollectionView = null!;
    private readonly ObservableCollection<ServerIniPanelItem> _serverIniPanelItems = [];
    private ConsoleViewMode _selectedConsoleViewMode = ConsoleViewMode.Realtime;
    private PlayerFilterMode _selectedPlayerFilterMode = PlayerFilterMode.All;
    private ServerIniPanelItem? _selectedServerIniPanelItem;
    private ServerIniPanelMode _selectedServerIniPanelMode = ServerIniPanelMode.Launch;
    private string _selectedServerIniCategory = string.Empty;

    public ICollectionView ConsoleLogCollectionView => _consoleLogCollectionView;

    public ObservableCollection<ServerIniPanelItem> ServerIniPanelItems => _serverIniPanelItems;

    public ConsoleViewMode SelectedConsoleViewMode
    {
        get => _selectedConsoleViewMode;
        set
        {
            if (SetProperty(ref _selectedConsoleViewMode, value))
            {
                _consoleLogCollectionView.Refresh();
                OnPropertyChanged(nameof(CurrentConsoleViewTitle));
                OnPropertyChanged(nameof(CurrentConsoleViewSubtitle));
                OnPropertyChanged(nameof(ConsoleEntriesSummary));
            }
        }
    }

    public PlayerFilterMode SelectedPlayerFilterMode
    {
        get => _selectedPlayerFilterMode;
        set
        {
            if (SetProperty(ref _selectedPlayerFilterMode, value))
            {
                RefreshPlayerCollectionView();
            }
        }
    }

    public ServerIniPanelItem? SelectedServerIniPanelItem
    {
        get => _selectedServerIniPanelItem;
        set
        {
            if (SetProperty(ref _selectedServerIniPanelItem, value) && value is not null)
            {
                _selectedServerIniPanelMode = value.Mode;
                _selectedServerIniCategory = value.Category;
                OnPropertyChanged(nameof(IsLaunchPanelSelected));
                OnPropertyChanged(nameof(IsServerIniPanelSelected));
                OnPropertyChanged(nameof(CurrentServerIniPanelTitle));
                OnPropertyChanged(nameof(CurrentServerIniPanelSubtitle));
                ApplyServerIniFilter();
            }
        }
    }

    public bool IsLaunchPanelSelected => _selectedServerIniPanelMode == ServerIniPanelMode.Launch;

    public bool IsServerIniPanelSelected => _selectedServerIniPanelMode == ServerIniPanelMode.IniCategory;

    public string CurrentServerIniPanelTitle => SelectedServerIniPanelItem?.Title ?? "启动参数 (Launch)";

    public string CurrentServerIniPanelSubtitle => SelectedServerIniPanelItem?.Subtitle ?? "本地启动配置、命令预览与目录设置。";

    public string CurrentConsoleViewTitle => SelectedConsoleViewMode switch
    {
        ConsoleViewMode.Realtime => "实时输出",
        ConsoleViewMode.History => "历史日志",
        ConsoleViewMode.Errors => "错误监控",
        _ => "控制台"
    };

    public string CurrentConsoleViewSubtitle => SelectedConsoleViewMode switch
    {
        ConsoleViewMode.Realtime => "跟随当前服务器输出，适合在线巡检与即时命令回显。",
        ConsoleViewMode.History => "复用当前日志集合，用于回看最近会话内的重要输出。",
        ConsoleViewMode.Errors => "只聚焦 Warning 与 Error，快速排查异常。",
        _ => string.Empty
    };

    public string ConsoleEntriesSummary =>
        $"当前 {CurrentConsoleViewTitle}：共 {ConsoleLogEntries.Count} 条 / 警告 {ConsoleLogEntries.Count(IsWarningLogEntry)} 条 / 错误 {ConsoleLogEntries.Count(IsErrorLogEntry)} 条";

    private void InitializeWorkspaceDisplayFeatures()
    {
        _consoleLogCollectionView = CollectionViewSource.GetDefaultView(ConsoleLogEntries);
        _consoleLogCollectionView.Filter = FilterConsoleLogEntry;
    }

    private void RebuildServerIniPanelItems()
    {
        var previousMode = _selectedServerIniPanelMode;
        var previousCategory = _selectedServerIniCategory;

        _serverIniPanelItems.Clear();
        _serverIniPanelItems.Add(new ServerIniPanelItem
        {
            Mode = ServerIniPanelMode.Launch,
            Title = "启动参数 (Launch)",
            Subtitle = "本地启动配置、命令预览与目录设置。"
        });

        foreach (var category in AllServerOptions
                     .Select(item => item.Category)
                     .Where(category => !string.IsNullOrWhiteSpace(category))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(ResolveServerIniCategoryOrder)
                     .ThenBy(category => category, StringComparer.OrdinalIgnoreCase))
        {
            var definition = ResolveServerIniCategoryDefinition(category);
            _serverIniPanelItems.Add(new ServerIniPanelItem
            {
                Mode = ServerIniPanelMode.IniCategory,
                Category = category,
                Title = definition.Title,
                Subtitle = definition.Subtitle
            });
        }

        ServerIniPanelItem? nextItem = null;
        if (previousMode == ServerIniPanelMode.IniCategory && !string.IsNullOrWhiteSpace(previousCategory))
        {
            nextItem = _serverIniPanelItems.FirstOrDefault(item =>
                item.Mode == ServerIniPanelMode.IniCategory &&
                item.Category.Equals(previousCategory, StringComparison.OrdinalIgnoreCase));
        }

        nextItem ??= _serverIniPanelItems.FirstOrDefault(item => item.Mode == ServerIniPanelMode.Launch);
        SelectedServerIniPanelItem = nextItem;
    }

    private void SelectLaunchSettingsPanel()
    {
        var launchItem = _serverIniPanelItems.FirstOrDefault(item => item.Mode == ServerIniPanelMode.Launch);
        if (launchItem is not null)
        {
            SelectedServerIniPanelItem = launchItem;
        }
    }

    private void SelectServerIniEditorPanel()
    {
        var currentIniItem = SelectedServerIniPanelItem is not null && SelectedServerIniPanelItem.Mode == ServerIniPanelMode.IniCategory
            ? SelectedServerIniPanelItem
            : null;

        var nextIniItem = currentIniItem ??
                          _serverIniPanelItems.FirstOrDefault(item => item.Mode == ServerIniPanelMode.IniCategory);
        if (nextIniItem is not null)
        {
            SelectedServerIniPanelItem = nextIniItem;
        }
    }

    private static int ResolveServerIniCategoryOrder(string category)
    {
        return ResolveServerIniCategoryDefinition(category).Order;
    }

    private static (int Order, string Title, string Subtitle) ResolveServerIniCategoryDefinition(string category)
    {
        if (ServerIniCategoryDefinitions.TryGetValue(category, out var definition))
        {
            return definition;
        }

        return (999, category, "该分类下的服务器 INI 设置项。");
    }

    private bool FilterConsoleLogEntry(object obj)
    {
        if (obj is not ConsoleLogEntry entry)
        {
            return false;
        }

        return SelectedConsoleViewMode switch
        {
            ConsoleViewMode.Errors => IsWarningLogEntry(entry) || IsErrorLogEntry(entry),
            _ => true
        };
    }

    private static bool IsWarningLogEntry(ConsoleLogEntry entry)
    {
        return string.Equals(entry.Level, "Warning", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsErrorLogEntry(ConsoleLogEntry entry)
    {
        return string.Equals(entry.Level, "Error", StringComparison.OrdinalIgnoreCase);
    }

    private bool MatchesPlayerFilterMode(PlayerItemViewModel player)
    {
        return SelectedPlayerFilterMode switch
        {
            PlayerFilterMode.Online => player.IsOnline,
            PlayerFilterMode.AdminLike => player.AccessLevel != PlayerAccessLevel.None,
            PlayerFilterMode.Normal => player.AccessLevel == PlayerAccessLevel.None,
            _ => true
        };
    }
}
