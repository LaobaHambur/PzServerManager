namespace PzServerManager.App.Models;

public sealed class ServerIniDocument
{
    public string FilePath { get; init; } = string.Empty;

    public List<string> Lines { get; init; } = [];

    public List<ServerIniOptionEntry> Options { get; init; } = [];
}
