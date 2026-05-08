namespace PzServerManager.Core.Services.Abstractions;

public sealed class MainWindowViewModelDependencies
{
    public required IAppSettingsService AppSettingsService { get; init; }
    public required IServerLaunchSettingsBuilder ServerLaunchSettingsBuilder { get; init; }
    public required IServerProcessService ServerProcessService { get; init; }
    public required IServerIniService ServerIniService { get; init; }
    public required IServerOptionMetadataService ServerOptionMetadataService { get; init; }
    public required IPlayerDirectoryService PlayerDirectoryService { get; init; }
    public required IWorkshopModService WorkshopModService { get; init; }
    public required IBackupService BackupService { get; init; }
    public required ISystemResourceMonitorService SystemResourceMonitorService { get; init; }
    public required IModSortService ModSortService { get; init; }
    public required IModCategoryService ModCategoryService { get; init; }
    public required IModPresetService ModPresetService { get; init; }
}
