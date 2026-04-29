namespace PzServerManager.App.ViewModels;

public sealed class WorkshopMapItemViewModel : ViewModelBase
{
    private bool _isSelected;

    public required string MapFolder { get; init; }

    public required string SourceSummary { get; init; }

    public bool IsLocked { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string DisplayTitle => IsLocked ? $"{MapFolder} (固定在最后)" : MapFolder;
}
