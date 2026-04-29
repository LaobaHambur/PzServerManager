namespace PzServerManager.Core.Models;

public sealed class BackupOperationLogEntry
{
    public required DateTime Timestamp { get; init; }

    public required string Level { get; init; }

    public required string Operation { get; init; }

    public required string Message { get; init; }

    public string TimestampText => Timestamp.ToString("yyyy-MM-dd HH:mm:ss");
}