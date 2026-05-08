namespace PzServerManager.App.ViewModels;

public enum ConsoleViewMode
{
    /// <summary>实时模式 — 显示所有日志条目，按时间倒序排列。</summary>
    Realtime,

    /// <summary>历史模式 — 显示所有日志条目，与 Realtime 行为一致但 UI 布局不同（完整时间戳 + 更多列）。</summary>
    History,

    /// <summary>错误模式 — 仅显示 Warning 和 Error 级别的日志条目。</summary>
    Errors
}
