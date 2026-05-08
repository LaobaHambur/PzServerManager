using System.IO;
using System.Text.Json;
using PzServerManager.Core.Configs;
using PzServerManager.Core.Models;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class AppSettingsService : IAppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public string SettingsFilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ProjectConstants.AppSettingsFolderName,
        ProjectConstants.AppSettingsFileName);

    public AppSettings Load()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFilePath)!);

        if (!File.Exists(SettingsFilePath))
        {
            var defaultSettings = CreateDefaultSettings();
            Save(defaultSettings);
            return defaultSettings;
        }

        try
        {
            var json = File.ReadAllText(SettingsFilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);

            if (settings is null)
            {
                var defaultSettings = CreateDefaultSettings();
                Save(defaultSettings);
                return defaultSettings;
            }

            Normalize(settings);
            Save(settings);
            return settings;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AppSettings] 配置文件读取失败，使用默认配置：{ex.Message}");
            var defaultSettings = CreateDefaultSettings();
            Save(defaultSettings);
            return defaultSettings;
        }
    }

    public void Save(AppSettings settings)
    {
        Normalize(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFilePath)!);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
    }

    private static AppSettings CreateDefaultSettings()
    {
        return new AppSettings
        {
            ThemeMode = "Light",
            BackupBeforeStart = true,
            BackupBeforeRestore = true,
            BackupRetentionCount = 20,
            ScheduledBackupIntervalMinutes = 30,
            SaveWorldBeforeScheduledBackup = true,
            ScheduledBackupSaveMaxWaitSeconds = 120,
            ScheduledBackupSaveCompletionKeywords = ProjectConstants.DefaultScheduledBackupSaveCompletionKeywords,
            ConsoleCommandHistoryLimit = 50,
            ConsoleQuickCommands = ConsoleQuickCommandDefaults.Create(),
            ServerProfile = new ServerProfile
            {
                ServerName = ProjectConstants.DefaultServerName,
                InstallDirectory = ProjectConstants.DefaultInstallDirectory,
                CacheDirectory = ProjectConstants.DefaultCacheDirectory,
                MinMemoryMb = 4096,
                MaxMemoryMb = 8192,
                DefaultPort = 16261,
                UdpPort = 16262,
                MaxPlayers = 32
            }
        };
    }

    private static void Normalize(AppSettings settings)
    {
        settings.ThemeMode = string.Equals(settings.ThemeMode, "Dark", StringComparison.OrdinalIgnoreCase)
            ? "Dark"
            : "Light";

        settings.ServerProfile ??= new ServerProfile();

        settings.ServerProfile.ServerName = string.IsNullOrWhiteSpace(settings.ServerProfile.ServerName)
            ? ProjectConstants.DefaultServerName
            : settings.ServerProfile.ServerName.Trim();

        settings.ServerProfile.InstallDirectory = string.IsNullOrWhiteSpace(settings.ServerProfile.InstallDirectory)
            ? string.Empty
            : settings.ServerProfile.InstallDirectory.Trim();

        settings.ServerProfile.CacheDirectory = string.IsNullOrWhiteSpace(settings.ServerProfile.CacheDirectory)
            ? ProjectConstants.DefaultCacheDirectory
            : settings.ServerProfile.CacheDirectory.Trim();

        settings.ServerProfile.MinMemoryMb = settings.ServerProfile.MinMemoryMb <= 0
            ? 4096
            : settings.ServerProfile.MinMemoryMb;

        settings.ServerProfile.MaxMemoryMb = settings.ServerProfile.MaxMemoryMb < settings.ServerProfile.MinMemoryMb
            ? settings.ServerProfile.MinMemoryMb
            : settings.ServerProfile.MaxMemoryMb;

        settings.ServerProfile.DefaultPort = settings.ServerProfile.DefaultPort <= 0
            ? 16261
            : settings.ServerProfile.DefaultPort;

        settings.ServerProfile.UdpPort = settings.ServerProfile.UdpPort <= 0
            ? 16262
            : settings.ServerProfile.UdpPort;

        settings.ServerProfile.MaxPlayers = settings.ServerProfile.MaxPlayers <= 0
            ? 32
            : settings.ServerProfile.MaxPlayers;

        settings.BackupRetentionCount = settings.BackupRetentionCount <= 0
            ? 20
            : settings.BackupRetentionCount;

        settings.ScheduledBackupIntervalMinutes = settings.ScheduledBackupIntervalMinutes < 1
            ? 30
            : settings.ScheduledBackupIntervalMinutes;

        settings.ScheduledBackupSaveMaxWaitSeconds = settings.ScheduledBackupSaveMaxWaitSeconds < 10
            ? 120
            : settings.ScheduledBackupSaveMaxWaitSeconds;

        settings.ScheduledBackupSaveCompletionKeywords = string.IsNullOrWhiteSpace(settings.ScheduledBackupSaveCompletionKeywords)
            ? ProjectConstants.DefaultScheduledBackupSaveCompletionKeywords
            : settings.ScheduledBackupSaveCompletionKeywords.Trim();

        settings.ConsoleCommandHistory ??= [];
        settings.ConsoleCommandHistoryLimit = settings.ConsoleCommandHistoryLimit <= 0
            ? 50
            : settings.ConsoleCommandHistoryLimit;

        if (settings.ConsoleCommandHistory.Count > 0)
        {
            settings.ConsoleCommandHistory = settings.ConsoleCommandHistory
                .Where(command => !string.IsNullOrWhiteSpace(command))
                .Select(command => command.Trim())
                .TakeLast(settings.ConsoleCommandHistoryLimit)
                .ToList();
        }

        settings.ConsoleQuickCommands ??= [];
        settings.ConsoleQuickCommands = settings.ConsoleQuickCommands
            .Where(command => !string.IsNullOrWhiteSpace(command.CommandText))
            .Select(command => new ConsoleQuickCommand
            {
                DisplayName = command.DisplayName?.Trim() ?? string.Empty,
                CommandText = command.CommandText.Trim()
            })
            .ToList();

        if (settings.ConsoleQuickCommands.Count == 0)
        {
            settings.ConsoleQuickCommands = ConsoleQuickCommandDefaults.Create();
        }
    }
}
