using PzServerManager.Core.Models.Enums;

namespace PzServerManager.Core.Models;

public sealed class BackupValidationResult
{
    public required BackupValidationStatus Status { get; init; }

    public required string StatusText { get; init; }

    public required string Detail { get; init; }

    public required bool CanRestore { get; init; }

    public required bool ServerDirectoryExists { get; init; }

    public required bool WorldDirectoryExists { get; init; }

    public required bool DbDirectoryExists { get; init; }
}