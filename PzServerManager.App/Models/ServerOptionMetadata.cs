namespace PzServerManager.App.Models;

public sealed class ServerOptionMetadata
{
    public string DisplayName { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public ServerOptionEditorType EditorType { get; init; } = ServerOptionEditorType.Text;

    public double CardWidth { get; init; } = 320;
}
