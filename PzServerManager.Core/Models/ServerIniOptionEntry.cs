namespace PzServerManager.Core.Models;

public sealed class ServerIniOptionEntry
{
    public string Key { get; init; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public string OriginalValue { get; set; } = string.Empty;

    public int LineIndex { get; init; }

    public List<string> CommentLines { get; init; } = [];

    public string OriginalCommentText => string.Join(Environment.NewLine, CommentLines);
}