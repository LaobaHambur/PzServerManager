using System.Windows;
using PzServerManager.App.ViewModels;

namespace PzServerManager.App;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = AppCompositionRoot.CreateMainWindowViewModel();
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        DataContext = _viewModel;
        ApplyThemeFromViewModel();
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        if (DataContext is IDisposable disposable)
        {
            disposable.Dispose();
        }

        base.OnClosed(e);
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.IsDarkTheme))
        {
            ApplyThemeFromViewModel();
        }
    }

    private void ApplyThemeFromViewModel()
    {
        if (Application.Current is App app && _viewModel is not null)
        {
            app.ApplyTheme(_viewModel.IsDarkTheme ? "Dark" : "Light");
        }
    }
}
