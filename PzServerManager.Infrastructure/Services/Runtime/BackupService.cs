using System.IO;
using System.Text.Json;
using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class BackupService : IBackupService
{
    private const string MetadataFileName = "metadata.json";

    public IReadOnlyList<BackupRecord> GetRecentBackups(ServerProfile profile)
    {
        return InspectBackups(profile)
            .Where(inspection => inspection.Validation.Status == BackupValidationStatus.Healthy)
            .Select(inspection => inspection.Record)
            .ToList();
    }

    public IReadOnlyList<BackupInspectionResult> InspectBackups(ServerProfile profile)
    {
        ValidateProfile(profile);

        var backupRoot = GetBackupRoot(profile);
        if (!Directory.Exists(backupRoot))
        {
            return [];
        }

        return Directory.GetDirectories(backupRoot)
            .Select(directory => InspectBackupDirectory(profile, directory))
            .OrderByDescending(inspection => inspection.Record.CreatedAt)
            .ThenByDescending(inspection => inspection.Record.Name)
            .ToList();
    }

    public Task<BackupCreationResult> CreateBackupAsync(
        ServerProfile profile,
        BackupType backupType,
        string note,
        CancellationToken cancellationToken = default)
    {
        ValidateProfile(profile);

        var operationLogs = new List<BackupOperationLogEntry>();
        var backupName = BuildBackupName(backupType);
        var backupRoot = GetBackupRoot(profile);
        var backupDirectory = Path.Combine(backupRoot, backupName);
        var sourceServerDirectory = GetServerDirectory(profile);
        var sourceWorldDirectory = GetWorldDirectory(profile);
        var sourceDbDirectory = GetDbDirectory(profile);

        Directory.CreateDirectory(backupRoot);
        Directory.CreateDirectory(backupDirectory);

        AppendLog(operationLogs, "信息", "备份", $"开始创建备份：{backupName}");
        AppendLog(operationLogs, "信息", "备份", $"源配置目录：{sourceServerDirectory}");
        AppendLog(operationLogs, "信息", "备份", $"源世界目录：{sourceWorldDirectory}");
        AppendLog(operationLogs, "信息", "备份", $"源数据库目录：{sourceDbDirectory}");

        CopyDirectory(sourceServerDirectory, Path.Combine(backupDirectory, "Server"), cancellationToken);
        CopyDirectory(sourceWorldDirectory, Path.Combine(backupDirectory, "World"), cancellationToken);
        CopyDirectory(sourceDbDirectory, Path.Combine(backupDirectory, "db"), cancellationToken);

        var record = BuildBackupRecord(
            profile,
            backupType,
            note,
            backupDirectory,
            GetDirectorySize(Path.Combine(backupDirectory, "Server")) +
            GetDirectorySize(Path.Combine(backupDirectory, "World")) +
            GetDirectorySize(Path.Combine(backupDirectory, "db")));

        WriteMetadata(record);
        AppendLog(operationLogs, "信息", "备份", $"备份创建完成：{record.Name}");

        return Task.FromResult(new BackupCreationResult
        {
            Record = record,
            Logs = operationLogs
        });
    }

    public async Task<IReadOnlyList<BackupOperationLogEntry>> RestoreBackupAsync(
        ServerProfile profile,
        BackupRecord backupRecord,
        bool createSafetyBackup,
        CancellationToken cancellationToken = default)
    {
        ValidateProfile(profile);
        ValidateBackupRecord(profile, backupRecord);

        var logs = new List<BackupOperationLogEntry>();
        AppendLog(logs, "信息", "回档", $"开始回档：{backupRecord.Name}");

        if (createSafetyBackup)
        {
            AppendLog(logs, "信息", "回档", "回档前正在创建安全备份。");
            var safetyResult = await CreateBackupAsync(
                profile,
                BackupType.BeforeRestore,
                $"回档前安全备份，目标备份：{backupRecord.Name}",
                cancellationToken);
            logs.AddRange(safetyResult.Logs);
        }

        var targetServerDirectory = GetServerDirectory(profile);
        var targetWorldDirectory = GetWorldDirectory(profile);
        var targetDbDirectory = GetDbDirectory(profile);
        var backupServerDirectory = Path.Combine(backupRecord.DirectoryPath, "Server");
        var backupWorldDirectory = Path.Combine(backupRecord.DirectoryPath, "World");
        var backupDbDirectory = Path.Combine(backupRecord.DirectoryPath, "db");

        EnsureSubPath(GetCacheRoot(profile), targetServerDirectory);
        EnsureSubPath(GetCacheRoot(profile), targetWorldDirectory);
        EnsureSubPath(GetCacheRoot(profile), targetDbDirectory);

        if (Directory.Exists(targetServerDirectory))
        {
            Directory.Delete(targetServerDirectory, true);
        }

        if (Directory.Exists(targetWorldDirectory))
        {
            Directory.Delete(targetWorldDirectory, true);
        }

        if (Directory.Exists(targetDbDirectory))
        {
            Directory.Delete(targetDbDirectory, true);
        }

        AppendLog(logs, "信息", "回档", $"已清空目标配置目录：{targetServerDirectory}");
        AppendLog(logs, "信息", "回档", $"已清空目标世界目录：{targetWorldDirectory}");
        AppendLog(logs, "信息", "回档", $"已清空目标数据库目录：{targetDbDirectory}");

        CopyDirectory(backupServerDirectory, targetServerDirectory, cancellationToken);
        CopyDirectory(backupWorldDirectory, targetWorldDirectory, cancellationToken);
        CopyDirectory(backupDbDirectory, targetDbDirectory, cancellationToken);

        AppendLog(logs, "信息", "回档", $"已恢复配置目录：{targetServerDirectory}");
        AppendLog(logs, "信息", "回档", $"已恢复世界目录：{targetWorldDirectory}");
        AppendLog(logs, "信息", "回档", $"已恢复数据库目录：{targetDbDirectory}");
        AppendLog(logs, "信息", "回档", $"回档完成：{backupRecord.Name}");

        return logs;
    }

    public Task<IReadOnlyList<BackupOperationLogEntry>> CleanupBackupsAsync(
        ServerProfile profile,
        int retentionCount,
        string? keepDirectoryPath = null,
        CancellationToken cancellationToken = default)
    {
        ValidateProfile(profile);

        var logs = new List<BackupOperationLogEntry>();
        var backupRoot = GetBackupRoot(profile);
        if (!Directory.Exists(backupRoot))
        {
            AppendLog(logs, "信息", "备份清理", "备份根目录不存在，跳过自动清理。");
            return Task.FromResult<IReadOnlyList<BackupOperationLogEntry>>(logs);
        }

        var normalizedRetentionCount = Math.Max(1, retentionCount);
        var keepPath = string.IsNullOrWhiteSpace(keepDirectoryPath)
            ? null
            : NormalizePath(keepDirectoryPath);
        var backupDirectories = Directory.GetDirectories(backupRoot);
        var entries = backupDirectories
            .Select(directory => TryReadBackupEntry(profile, directory))
            .Where(entry => entry is not null)
            .Cast<BackupDirectoryEntry>()
            .OrderByDescending(entry => entry.Record.CreatedAt)
            .ThenByDescending(entry => entry.Record.Name)
            .ToList();
        var ignoredDirectoryCount = backupDirectories.Length - entries.Count;

        AppendLog(
            logs,
            "信息",
            "备份清理",
            $"开始执行保留策略：可识别备份 {entries.Count} 个，最多保留 {normalizedRetentionCount} 个。");

        if (ignoredDirectoryCount > 0)
        {
            AppendLog(logs, "信息", "备份清理", $"已跳过 {ignoredDirectoryCount} 个未被管理工具识别的目录。");
        }

        var deleteEntries = entries
            .Skip(normalizedRetentionCount)
            .Where(entry => keepPath is null || !IsSamePath(entry.DirectoryPath, keepPath))
            .ToList();

        if (deleteEntries.Count == 0)
        {
            AppendLog(logs, "信息", "备份清理", "没有超过保留数量的旧备份需要清理。");
            return Task.FromResult<IReadOnlyList<BackupOperationLogEntry>>(logs);
        }

        foreach (var entry in deleteEntries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                EnsureSubPath(backupRoot, entry.DirectoryPath);
                Directory.Delete(entry.DirectoryPath, true);
                AppendLog(logs, "信息", "备份清理", $"已清理旧备份：{entry.Record.Name}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppendLog(logs, "警告", "备份清理", $"旧备份清理失败：{entry.Record.Name}，原因：{ex.Message}");
            }
        }

        return Task.FromResult<IReadOnlyList<BackupOperationLogEntry>>(logs);
    }

    public Task<IReadOnlyList<BackupOperationLogEntry>> DeleteBackupAsync(
        ServerProfile profile,
        BackupRecord backupRecord,
        CancellationToken cancellationToken = default)
    {
        ValidateProfile(profile);

        var logs = new List<BackupOperationLogEntry>();
        ValidateDeletableBackupRecord(profile, backupRecord);

        cancellationToken.ThrowIfCancellationRequested();
        Directory.Delete(backupRecord.DirectoryPath, true);

        AppendLog(logs, "信息", "删除备份", $"已删除备份：{backupRecord.Name}");
        AppendLog(logs, "信息", "删除备份", $"删除目录：{backupRecord.DirectoryPath}");

        return Task.FromResult<IReadOnlyList<BackupOperationLogEntry>>(logs);
    }

    private static BackupInspectionResult InspectBackupDirectory(ServerProfile profile, string backupDirectory)
    {
        var serverDirectoryExists = Directory.Exists(Path.Combine(backupDirectory, "Server"));
        var worldDirectoryExists = Directory.Exists(Path.Combine(backupDirectory, "World"));
        var dbDirectoryExists = Directory.Exists(Path.Combine(backupDirectory, "db"));

        if (!Directory.Exists(backupDirectory))
        {
            var missingRecord = BuildPlaceholderBackupRecord(profile, backupDirectory, "备份目录不存在");
            return BuildInspectionResult(
                missingRecord,
                BackupValidationStatus.DirectoryMissing,
                "目录不存在",
                "备份目录不存在，无法回档。",
                false,
                false,
                false);
        }

        var metadataPath = Path.Combine(backupDirectory, MetadataFileName);
        if (!File.Exists(metadataPath))
        {
            var missingMetadataRecord = BuildPlaceholderBackupRecord(profile, backupDirectory, "缺少 metadata.json");
            return BuildInspectionResult(
                missingMetadataRecord,
                BackupValidationStatus.MetadataMissing,
                "缺少 metadata",
                "备份目录缺少 metadata.json，无法确认来源与完整性。",
                serverDirectoryExists,
                worldDirectoryExists,
                dbDirectoryExists);
        }

        BackupRecord? record;
        try
        {
            var json = File.ReadAllText(metadataPath);
            record = JsonSerializer.Deserialize<BackupRecord>(json);
        }
        catch (JsonException)
        {
            var invalidMetadataRecord = BuildPlaceholderBackupRecord(profile, backupDirectory, "metadata.json 无效");
            return BuildInspectionResult(
                invalidMetadataRecord,
                BackupValidationStatus.MetadataInvalid,
                "metadata 无效",
                "metadata.json 无法解析，无法确认备份来源与完整性。",
                serverDirectoryExists,
                worldDirectoryExists,
                dbDirectoryExists);
        }

        if (record is null)
        {
            var emptyMetadataRecord = BuildPlaceholderBackupRecord(profile, backupDirectory, "metadata.json 无效");
            return BuildInspectionResult(
                emptyMetadataRecord,
                BackupValidationStatus.MetadataInvalid,
                "metadata 无效",
                "metadata.json 内容为空或格式不完整。",
                serverDirectoryExists,
                worldDirectoryExists,
                dbDirectoryExists);
        }

        if (!record.ServerName.Equals(profile.ServerName, StringComparison.OrdinalIgnoreCase))
        {
            return BuildInspectionResult(
                record,
                BackupValidationStatus.ServerNameMismatch,
                "服务器不匹配",
                $"备份来源服务器为 {record.ServerName}，当前服务器为 {profile.ServerName}。",
                serverDirectoryExists,
                worldDirectoryExists,
                dbDirectoryExists);
        }

        if (!serverDirectoryExists)
        {
            return BuildInspectionResult(
                record,
                BackupValidationStatus.ServerDirectoryMissing,
                "缺少 Server",
                "备份缺少 Server 配置目录，无法回档。",
                false,
                worldDirectoryExists,
                dbDirectoryExists);
        }

        if (!worldDirectoryExists)
        {
            return BuildInspectionResult(
                record,
                BackupValidationStatus.WorldDirectoryMissing,
                "缺少 World",
                "备份缺少 World 世界目录，无法回档。",
                serverDirectoryExists,
                false,
                dbDirectoryExists);
        }

        if (!dbDirectoryExists)
        {
            return BuildInspectionResult(
                record,
                BackupValidationStatus.DbDirectoryMissing,
                "缺少 db",
                "备份缺少 db 数据库目录，无法回档。",
                serverDirectoryExists,
                worldDirectoryExists,
                false);
        }

        return BuildInspectionResult(
            record,
            BackupValidationStatus.Healthy,
            "正常",
            "备份结构完整，可以用于回档。",
            true,
            true,
            true);
    }

    private static BackupDirectoryEntry? TryReadBackupEntry(ServerProfile profile, string backupDirectory)
    {
        var metadataPath = Path.Combine(backupDirectory, MetadataFileName);
        if (!File.Exists(metadataPath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(metadataPath);
            var record = JsonSerializer.Deserialize<BackupRecord>(json);
            if (record is null || !record.ServerName.Equals(profile.ServerName, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return new BackupDirectoryEntry
            {
                Record = record,
                DirectoryPath = backupDirectory
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static BackupRecord BuildBackupRecord(
        ServerProfile profile,
        BackupType backupType,
        string note,
        string backupDirectory,
        long totalSizeBytes)
    {
        return new BackupRecord
        {
            Name = Path.GetFileName(backupDirectory),
            Type = backupType,
            CreatedAt = DateTime.Now,
            SizeText = FormatSize(totalSizeBytes),
            Note = note,
            DirectoryPath = backupDirectory,
            SourceCacheDirectory = profile.CacheDirectory,
            ServerName = profile.ServerName
        };
    }

    private static BackupRecord BuildPlaceholderBackupRecord(ServerProfile profile, string backupDirectory, string note)
    {
        return new BackupRecord
        {
            Name = Path.GetFileName(backupDirectory),
            Type = BackupType.Manual,
            CreatedAt = Directory.Exists(backupDirectory)
                ? Directory.GetCreationTime(backupDirectory)
                : DateTime.MinValue,
            SizeText = FormatSize(GetDirectorySize(backupDirectory)),
            Note = note,
            DirectoryPath = backupDirectory,
            SourceCacheDirectory = profile.CacheDirectory,
            ServerName = profile.ServerName
        };
    }

    private static BackupInspectionResult BuildInspectionResult(
        BackupRecord record,
        BackupValidationStatus status,
        string statusText,
        string detail,
        bool serverDirectoryExists,
        bool worldDirectoryExists,
        bool dbDirectoryExists)
    {
        return new BackupInspectionResult
        {
            Record = record,
            Validation = new BackupValidationResult
            {
                Status = status,
                StatusText = statusText,
                Detail = detail,
                CanRestore = status == BackupValidationStatus.Healthy,
                ServerDirectoryExists = serverDirectoryExists,
                WorldDirectoryExists = worldDirectoryExists,
                DbDirectoryExists = dbDirectoryExists
            }
        };
    }

    private static void WriteMetadata(BackupRecord record)
    {
        var metadataPath = Path.Combine(record.DirectoryPath, MetadataFileName);
        var json = JsonSerializer.Serialize(record, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        File.WriteAllText(metadataPath, json);
    }

    private static void CopyDirectory(string sourceDirectory, string targetDirectory, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            throw new DirectoryNotFoundException($"未找到目录：{sourceDirectory}");
        }

        Directory.CreateDirectory(targetDirectory);

        foreach (var directory in Directory.GetDirectories(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePath = Path.GetRelativePath(sourceDirectory, directory);
            Directory.CreateDirectory(Path.Combine(targetDirectory, relativePath));
        }

        foreach (var file in Directory.GetFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePath = Path.GetRelativePath(sourceDirectory, file);
            var destinationPath = Path.Combine(targetDirectory, relativePath);
            var destinationDirectory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrWhiteSpace(destinationDirectory))
            {
                Directory.CreateDirectory(destinationDirectory);
            }

            File.Copy(file, destinationPath, true);
        }
    }

    private static void ValidateProfile(ServerProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.CacheDirectory))
        {
            throw new InvalidOperationException("缓存目录为空，无法执行备份操作。");
        }

        if (string.IsNullOrWhiteSpace(profile.ServerName))
        {
            throw new InvalidOperationException("服务器名为空，无法执行备份操作。");
        }
    }

    private static void ValidateBackupRecord(ServerProfile profile, BackupRecord backupRecord)
    {
        var backupRoot = GetBackupRoot(profile);
        EnsureSubPath(backupRoot, backupRecord.DirectoryPath);

        if (!Directory.Exists(backupRecord.DirectoryPath))
        {
            throw new DirectoryNotFoundException($"未找到目标备份目录：{backupRecord.DirectoryPath}");
        }

        if (!Directory.Exists(Path.Combine(backupRecord.DirectoryPath, "Server")) ||
            !Directory.Exists(Path.Combine(backupRecord.DirectoryPath, "World")) ||
            !Directory.Exists(Path.Combine(backupRecord.DirectoryPath, "db")))
        {
            throw new InvalidOperationException("目标备份缺少 Server、World 或 db 目录，无法执行回档。");
        }
    }

    private static void ValidateDeletableBackupRecord(ServerProfile profile, BackupRecord backupRecord)
    {
        var backupRoot = GetBackupRoot(profile);
        EnsureSubPath(backupRoot, backupRecord.DirectoryPath);
        EnsureDirectChild(backupRoot, backupRecord.DirectoryPath);

        if (IsSamePath(backupRoot, NormalizePath(backupRecord.DirectoryPath)))
        {
            throw new InvalidOperationException("不能删除备份根目录。");
        }

        if (!Directory.Exists(backupRecord.DirectoryPath))
        {
            throw new DirectoryNotFoundException($"未找到目标备份目录：{backupRecord.DirectoryPath}");
        }

        var inspection = InspectBackupDirectory(profile, backupRecord.DirectoryPath);
        if (inspection.Validation.Status == BackupValidationStatus.DirectoryMissing)
        {
            throw new InvalidOperationException("目标备份目录不存在，已中止删除。");
        }
    }

    private static string BuildBackupName(BackupType backupType)
    {
        var prefix = backupType switch
        {
            BackupType.BeforeStart => "before-start",
            BackupType.BeforeRestore => "before-restore",
            BackupType.Scheduled => "scheduled",
            _ => "manual"
        };

        return $"{prefix}-{DateTime.Now:yyyy-MM-dd-HHmmss}";
    }

    private static string GetCacheRoot(ServerProfile profile)
    {
        return Path.GetFullPath(profile.CacheDirectory);
    }

    private static string GetBackupRoot(ServerProfile profile)
    {
        return Path.Combine(GetCacheRoot(profile), "Backups", profile.ServerName);
    }

    private static string GetServerDirectory(ServerProfile profile)
    {
        return Path.Combine(GetCacheRoot(profile), "Server");
    }

    private static string GetWorldDirectory(ServerProfile profile)
    {
        return Path.Combine(GetCacheRoot(profile), "Saves", "Multiplayer", profile.ServerName);
    }

    private static string GetDbDirectory(ServerProfile profile)
    {
        return Path.Combine(GetCacheRoot(profile), "db");
    }

    private static long GetDirectorySize(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            return 0;
        }

        return Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories)
            .Select(path => new FileInfo(path).Length)
            .Sum();
    }

    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        var value = (double)bytes;
        var unitIndex = 0;

        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return $"{value:0.##} {units[unitIndex]}";
    }

    private static void AppendLog(ICollection<BackupOperationLogEntry> logs, string level, string operation, string message)
    {
        logs.Add(new BackupOperationLogEntry
        {
            Timestamp = DateTime.Now,
            Level = level,
            Operation = operation,
            Message = message
        });
    }

    private static void EnsureSubPath(string rootPath, string targetPath)
    {
        var fullRootPath = NormalizePath(rootPath);
        var fullTargetPath = NormalizePath(targetPath);

        if (!fullTargetPath.Equals(fullRootPath, StringComparison.OrdinalIgnoreCase) &&
            !fullTargetPath.StartsWith(fullRootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"检测到越界路径，已中止操作：{fullTargetPath}");
        }
    }

    private static void EnsureDirectChild(string rootPath, string targetPath)
    {
        var fullRootPath = NormalizePath(rootPath);
        var fullTargetPath = NormalizePath(targetPath);
        var parentPath = Directory.GetParent(fullTargetPath)?.FullName;

        if (parentPath is null || !NormalizePath(parentPath).Equals(fullRootPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"目标不是备份根目录下的直接子目录，已中止操作：{fullTargetPath}");
        }
    }

    private static bool IsSamePath(string path, string normalizedTargetPath)
    {
        return NormalizePath(path).Equals(normalizedTargetPath, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePath(string path)
    {
        return Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private sealed class BackupDirectoryEntry
    {
        public required BackupRecord Record { get; init; }

        public required string DirectoryPath { get; init; }
    }
}
