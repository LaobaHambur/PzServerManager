namespace PzServerManager.App.Models;

public sealed class ConsoleLogEntry
{
    public required string Text { get; init; }

    public required string Level { get; init; }
}
