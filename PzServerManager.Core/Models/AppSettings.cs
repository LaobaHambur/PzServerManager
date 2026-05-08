namespace PzServerManager.Core.Models;

public sealed class AppSettings
{
    public string ThemeMode { get; set; } = "Light";

    public ServerProfile ServerProfile { get; set; } = new();

    public bool BackupBeforeStart { get; set; }

    public bool BackupBeforeRestore { get; set; }

    public bool StartServerAfterRestore { get; set; }

    public int BackupRetentionCount { get; set; } = 20;

    public bool EnableScheduledBackup { get; set; }

    public int ScheduledBackupIntervalMinutes { get; set; } = 30;

    public bool SaveWorldBeforeScheduledBackup { get; set; } = true;

    public int ScheduledBackupSaveMaxWaitSeconds { get; set; } = 120;

    public string ScheduledBackupSaveCompletionKeywords { get; set; } = string.Empty;

    public List<string> ConsoleCommandHistory { get; set; } = [];

    public int ConsoleCommandHistoryLimit { get; set; } = 50;

    public List<ConsoleQuickCommand> ConsoleQuickCommands { get; set; } = [];
}
