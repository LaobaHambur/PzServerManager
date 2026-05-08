namespace PzServerManager.Core.Models;

public sealed class ModPreset
{
    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<string> EnabledWorkshopIds { get; set; } = [];

    public List<string> FavoriteWorkshopIds { get; set; } = [];

    public string WorkshopItemsText { get; set; } = string.Empty;

    public string ModsText { get; set; } = string.Empty;

    public string MapText { get; set; } = string.Empty;
}
