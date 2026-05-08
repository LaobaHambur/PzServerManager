using PzServerManager.Core.Models.Enums;

namespace PzServerManager.Core.Models;

public sealed class PlayerRecord
{
    public required string UserName { get; init; }

    public required bool IsOnline { get; init; }

    public required PlayerAccessLevel AccessLevel { get; init; }

    public DateTime? LastSeenAt { get; init; }

    public bool IsBanned { get; init; }

    public bool IsFromWhitelist { get; init; }

    public bool IsFromWorldSave { get; init; }

    public bool IsRuntimeDiscovered { get; init; }

    public required string Note { get; init; }
}
