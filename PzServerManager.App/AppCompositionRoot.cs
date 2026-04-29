using PzServerManager.App.ViewModels;
using PzServerManager.Infrastructure.Composition;

namespace PzServerManager.App;

internal static class AppCompositionRoot
{
    public static MainWindowViewModel CreateMainWindowViewModel()
    {
        return new MainWindowViewModel(DesktopServiceFactory.CreateMainWindowViewModelDependencies());
    }
}
