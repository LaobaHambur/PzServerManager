namespace PzServerManager.Core.Models;

public sealed class PlayerActionLogEntry
{
    public required DateTime Timestamp { get; init; }

    public required string Level { get; init; }

    public required string Category { get; init; }

    public required string Message { get; init; }

    public string TimestampText => Timestamp.ToString("HH:mm:ss");
}