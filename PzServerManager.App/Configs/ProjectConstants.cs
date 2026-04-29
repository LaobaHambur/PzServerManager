using System.IO;

namespace PzServerManager.App.Configs;

internal static class ProjectConstants
{
    public const string AppTitle = "僵尸毁灭工程服务器管理工具";
    public const string DefaultServerName = "servertest";
    public static readonly string DefaultInstallDirectory = string.Empty;
    public static readonly string DefaultCacheDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Project Zomboid Server");
    public const string ProjectZomboidAppId = "108600";
    public const string AppSettingsFolderName = "PzServerManager";
    public const string AppSettingsFileName = "appsettings.json";
    public const string DefaultScheduledBackupSaveCompletionKeywords = "Saving finish";
}
