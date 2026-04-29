using System.Windows;
using PzServerManager.App.Services.Runtime;
using PzServerManager.App.ViewModels;

namespace PzServerManager.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainWindowViewModel(
            new PzServerManager.App.Services.Runtime.AppSettingsService(),
            new ServerLaunchSettingsBuilder(),
            new PzServerManager.App.Services.Runtime.ServerProcessService(),
            new ServerIniService(),
            new ServerOptionMetadataService(),
            new PzServerManager.App.Services.Runtime.PlayerDirectoryService(),
            new WorkshopModService(),
            new PzServerManager.App.Services.Runtime.BackupService());
    }

    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is IDisposable disposable)
        {
            disposable.Dispose();
        }

        base.OnClosed(e);
    }
}
