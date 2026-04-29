using PzServerManager.Core.Models.Enums;

namespace PzServerManager.Core.Models;

public sealed class PlayerAccessLevelOption
{
    public required PlayerAccessLevel Level { get; init; }

    public required string DisplayName { get; init; }

    public required string CommandValue { get; init; }
}