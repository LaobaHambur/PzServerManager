namespace PzServerManager.App.Models;

public sealed class WorkshopItemDescriptor
{
    public string WorkshopId { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Author { get; init; } = string.Empty;

    public string SourceLabel { get; init; } = string.Empty;

    public bool IsLocalInstalled { get; init; }

    public string LocalDirectoryPath { get; init; } = string.Empty;

    public List<string> ModIds { get; init; } = [];

    public List<string> RequiredModIds { get; init; } = [];

    public List<string> MapFolders { get; init; } = [];

    public List<string> Notes { get; init; } = [];
}
