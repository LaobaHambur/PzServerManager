using PzServerManager.Core.Models.Enums;

namespace PzServerManager.Core.Models;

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

    public List<string> LoadAfter { get; init; } = [];

    public List<string> LoadBefore { get; init; } = [];

    public List<string> IncompatibleModIds { get; init; } = [];

    public ModCategory Category { get; init; } = ModCategory.Undefined;

    public string PreviewUrl { get; init; } = string.Empty;

    public string PreviewImagePath { get; init; } = string.Empty;

    public List<string> MapFolders { get; init; } = [];

    public List<string> Notes { get; init; } = [];
}