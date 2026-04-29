using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;

namespace PzServerManager.Core.Services.Abstractions;

public interface IBackupService
{
    IReadOnlyList<BackupRecord> GetRecentBackups(ServerProfile profile);

    IReadOnlyList<BackupInspectionResult> InspectBackups(ServerProfile profile);

    Task<BackupCreationResult> CreateBackupAsync(
        ServerProfile profile,
        BackupType backupType,
        string note,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupOperationLogEntry>> RestoreBackupAsync(
        ServerProfile profile,
        BackupRecord backupRecord,
        bool createSafetyBackup,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupOperationLogEntry>> CleanupBackupsAsync(
        ServerProfile profile,
        int retentionCount,
        string? keepDirectoryPath = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupOperationLogEntry>> DeleteBackupAsync(
        ServerProfile profile,
        BackupRecord backupRecord,
        CancellationToken cancellationToken = default);
}
