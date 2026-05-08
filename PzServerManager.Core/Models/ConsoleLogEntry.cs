namespace PzServerManager.Core.Models;

public sealed class ConsoleLogEntry
{
    public required string Text { get; init; }

    public required string Level { get; init; }

    public required string TimestampText { get; init; }

    public required string LevelText { get; init; }

    public required string MessageText { get; init; }
}
