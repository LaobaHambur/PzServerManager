using System;
using System.Windows.Input;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private RelayCommand _toggleThemeCommand = null!;
    private WorkspacePage _selectedWorkspacePage = WorkspacePage.Overview;
    private bool _isDarkTheme;

    public ICommand ToggleThemeCommand => _toggleThemeCommand;

    public WorkspacePage SelectedWorkspacePage
    {
        get => _selectedWorkspacePage;
        set
        {
            if (SetProperty(ref _selectedWorkspacePage, value))
            {
                OnPropertyChanged(nameof(CurrentWorkspaceTitle));
                OnPropertyChanged(nameof(CurrentWorkspaceSubtitle));
            }
        }
    }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        private set
        {
            if (SetProperty(ref _isDarkTheme, value))
            {
                OnPropertyChanged(nameof(CurrentThemeDisplayText));
                OnPropertyChanged(nameof(CurrentThemeGlyph));
            }
        }
    }

    public string CurrentThemeDisplayText => IsDarkTheme ? "暗色" : "浅色";

    public string CurrentThemeGlyph => IsDarkTheme ? "☾" : "☼";

    public string CurrentWorkspaceTitle => SelectedWorkspacePage switch
    {
        WorkspacePage.Overview => "工作区总览",
        WorkspacePage.Players => "玩家管理",
        WorkspacePage.Config => "配置编辑",
        WorkspacePage.Console => "控制台工作台",
        WorkspacePage.Mods => "模组管理",
        WorkspacePage.Backup => "备份与回档",
        _ => "工作区"
    };

    public string CurrentWorkspaceSubtitle => SelectedWorkspacePage switch
    {
        WorkspacePage.Overview => "实时监控服务器核心指标与运行轨迹。",
        WorkspacePage.Players => "在线玩家、权限操作与玩家回显集中管理。",
        WorkspacePage.Config => "本地启动配置与 servertest.ini 全量编辑器。",
        WorkspacePage.Console => "实时日志、命令发送与快捷命令编排。",
        WorkspacePage.Mods => "Workshop、依赖关系、地图与冲突诊断。",
        WorkspacePage.Backup => "备份计划、回档约束与操作审计。",
        _ => string.Empty
    };

    private void InitializeShellFeature()
    {
        _toggleThemeCommand = new RelayCommand(_ => ToggleTheme());
        IsDarkTheme = string.Equals(_settings.ThemeMode, "Dark", StringComparison.OrdinalIgnoreCase);
    }

    private void ToggleTheme()
    {
        IsDarkTheme = !IsDarkTheme;
        _settings.ThemeMode = IsDarkTheme ? "Dark" : "Light";
        _appSettingsService.Save(_settings);
    }
}
