using PzServerManager.Core.Services.Abstractions;
using PzServerManager.Infrastructure.Services.Runtime;

namespace PzServerManager.Infrastructure.Composition;

public static class DesktopServiceFactory
{
    public static MainWindowViewModelDependencies CreateMainWindowViewModelDependencies()
    {
        return new MainWindowViewModelDependencies
        {
            AppSettingsService = new AppSettingsService(),
            ServerLaunchSettingsBuilder = new ServerLaunchSettingsBuilder(),
            ServerProcessService = new ServerProcessService(),
            ServerIniService = new ServerIniService(),
            ServerOptionMetadataService = new ServerOptionMetadataService(),
            PlayerDirectoryService = new PlayerDirectoryService(),
            WorkshopModService = new WorkshopModService(),
            BackupService = new BackupService(),
            SystemResourceMonitorService = new SystemResourceMonitorService(),
            ModSortService = new ModSortService(),
            ModCategoryService = new ModCategoryService(),
            ModPresetService = new ModPresetService()
        };
    }
}
