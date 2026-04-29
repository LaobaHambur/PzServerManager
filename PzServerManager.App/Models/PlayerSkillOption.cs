namespace PzServerManager.App.Models;

public sealed class PlayerSkillOption
{
    public required string DisplayName { get; init; }

    public required string CommandName { get; init; }

    public string Description { get; init; } = string.Empty;
}
