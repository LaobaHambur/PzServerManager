namespace PzServerManager.Core.Models;

public sealed class BackupCreationResult
{
    public required BackupRecord Record { get; init; }

    public required List<BackupOperationLogEntry> Logs { get; init; }
}