using System.IO;
using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.DesignTime;

public sealed class BackupService : IBackupService
{
    public IReadOnlyList<BackupRecord> GetRecentBackups(ServerProfile profile)
    {
        return InspectBackups(profile)
            .Where(inspection => inspection.Validation.CanRestore)
            .Select(inspection => inspection.Record)
            .ToList();
    }

    public IReadOnlyList<BackupInspectionResult> InspectBackups(ServerProfile profile)
    {
        var healthyRecord = new BackupRecord
        {
            Name = "startup-2026-04-22-125646",
            Type = BackupType.BeforeStart,
            CreatedAt = new DateTime(2026, 4, 22, 12, 56, 46),
            SizeText = "56 KB",
            Note = "服务器启动前自动备份",
            DirectoryPath = Path.Combine(profile.CacheDirectory, "Backups", profile.ServerName, "startup-2026-04-22-125646"),
            SourceCacheDirectory = profile.CacheDirectory,
            ServerName = profile.ServerName
        };
        var invalidRecord = new BackupRecord
        {
            Name = "manual-2026-04-22-130000",
            Type = BackupType.Manual,
            CreatedAt = new DateTime(2026, 4, 22, 13, 0, 0),
            SizeText = "18 KB",
            Note = "装模组前手动备份",
            DirectoryPath = Path.Combine(profile.CacheDirectory, "Backups", profile.ServerName, "manual-2026-04-22-130000"),
            SourceCacheDirectory = profile.CacheDirectory,
            ServerName = profile.ServerName
        };

        return
        [
            new BackupInspectionResult
            {
                Record = healthyRecord,
                Validation = new BackupValidationResult
                {
                    Status = BackupValidationStatus.Healthy,
                    StatusText = "正常",
                    Detail = "备份结构完整，可以用于回档。",
                    CanRestore = true,
                    ServerDirectoryExists = true,
                    WorldDirectoryExists = true,
                    DbDirectoryExists = true
                }
            },
            new BackupInspectionResult
            {
                Record = invalidRecord,
                Validation = new BackupValidationResult
                {
                    Status = BackupValidationStatus.WorldDirectoryMissing,
                    StatusText = "缺少 World",
                    Detail = "备份缺少 World 世界目录，无法回档。",
                    CanRestore = false,
                    ServerDirectoryExists = true,
                    WorldDirectoryExists = false,
                    DbDirectoryExists = true
                }
            }
        ];
    }

    public Task<BackupCreationResult> CreateBackupAsync(
        ServerProfile profile,
        BackupType backupType,
        string note,
        CancellationToken cancellationToken = default)
    {
        var backupName = $"manual-{DateTime.Now:yyyy-MM-dd-HHmmss}";
        var record = new BackupRecord
        {
            Name = backupName,
            Type = backupType,
            CreatedAt = DateTime.Now,
            SizeText = "0 KB",
            Note = note,
            DirectoryPath = Path.Combine(profile.CacheDirectory, "Backups", profile.ServerName, backupName),
            SourceCacheDirectory = profile.CacheDirectory,
            ServerName = profile.ServerName
        };

        return Task.FromResult(new BackupCreationResult
        {
            Record = record,
            Logs =
            [
                new BackupOperationLogEntry
                {
                    Timestamp = DateTime.Now,
                    Level = "信息",
                    Operation = "备份",
                    Message = $"设计时服务已模拟创建备份：{record.Name}"
                }
            ]
        });
    }

    public Task<IReadOnlyList<BackupOperationLogEntry>> RestoreBackupAsync(
        ServerProfile profile,
        BackupRecord backupRecord,
        bool createSafetyBackup,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BackupOperationLogEntry> logs =
        [
            new BackupOperationLogEntry
            {
                Timestamp = DateTime.Now,
                Level = "信息",
                Operation = "回档",
                Message = $"设计时服务已模拟回档到：{backupRecord.Name}"
            }
        ];

        return Task.FromResult(logs);
    }

    public Task<IReadOnlyList<BackupOperationLogEntry>> CleanupBackupsAsync(
        ServerProfile profile,
        int retentionCount,
        string? keepDirectoryPath = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BackupOperationLogEntry> logs =
        [
            new BackupOperationLogEntry
            {
                Timestamp = DateTime.Now,
                Level = "信息",
                Operation = "备份清理",
                Message = $"设计时服务已模拟执行保留策略：最多保留 {Math.Max(1, retentionCount)} 个备份"
            }
        ];

        return Task.FromResult(logs);
    }

    public Task<IReadOnlyList<BackupOperationLogEntry>> DeleteBackupAsync(
        ServerProfile profile,
        BackupRecord backupRecord,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BackupOperationLogEntry> logs =
        [
            new BackupOperationLogEntry
            {
                Timestamp = DateTime.Now,
                Level = "信息",
                Operation = "删除备份",
                Message = $"设计时服务已模拟删除备份：{backupRecord.Name}"
            }
        ];

        return Task.FromResult(logs);
    }
}
