namespace PzServerManager.App.ViewModels;

public sealed class ServerIniPanelItem
{
    public required ServerIniPanelMode Mode { get; init; }

    public required string Title { get; init; }

    public required string Subtitle { get; init; }

    public string Category { get; init; } = string.Empty;
}
