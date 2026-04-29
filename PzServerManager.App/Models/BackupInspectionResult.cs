namespace PzServerManager.App.Models;

public sealed class BackupInspectionResult
{
    public required BackupRecord Record { get; init; }

    public required BackupValidationResult Validation { get; init; }
}
