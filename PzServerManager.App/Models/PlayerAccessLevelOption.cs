using PzServerManager.App.Models.Enums;

namespace PzServerManager.App.Models;

public sealed class PlayerAccessLevelOption
{
    public required PlayerAccessLevel Level { get; init; }

    public required string DisplayName { get; init; }

    public required string CommandValue { get; init; }
}
