using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using PzServerManager.Core.Models;
using PzServerManager.App.ViewModels;

namespace PzServerManager.App.Views.Pages;

public partial class OverviewPage : UserControl
{
    private MainWindowViewModel? _viewModel;

    public OverviewPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(DataContext as MainWindowViewModel);
        RebuildOverviewConsoleDocument();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(null);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        AttachViewModel(e.NewValue as MainWindowViewModel);
        RebuildOverviewConsoleDocument();
    }

    private void AttachViewModel(MainWindowViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel))
        {
            return;
        }

        if (_viewModel is not null)
        {
            _viewModel.ConsoleLogEntries.CollectionChanged -= OnConsoleLogEntriesCollectionChanged;
        }

        _viewModel = viewModel;

        if (_viewModel is not null)
        {
            _viewModel.ConsoleLogEntries.CollectionChanged += OnConsoleLogEntriesCollectionChanged;
        }
    }

    private void OnConsoleLogEntriesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Dispatcher.Invoke(RebuildOverviewConsoleDocument);
    }

    private void RebuildOverviewConsoleDocument()
    {
        var document = new FlowDocument
        {
            PagePadding = new Thickness(0),
            Background = Brushes.Transparent,
            FontFamily = new FontFamily("Consolas, Cascadia Mono"),
            FontSize = 12,
            Foreground = TryFindBrush("ConsoleTextBrush"),
            LineHeight = 18
        };

        if (_viewModel is not null)
        {
            foreach (var entry in _viewModel.ConsoleLogEntries)
            {
                document.Blocks.Add(CreateLogParagraph(entry));
            }
        }

        OverviewConsoleRichTextBox.Document = document;
        OverviewConsoleRichTextBox.ScrollToEnd();
    }

    private Paragraph CreateLogParagraph(ConsoleLogEntry entry)
    {
        var paragraph = new Paragraph
        {
            Margin = new Thickness(0),
            LineHeight = 18
        };

        paragraph.Inlines.Add(new Run(PadRight(entry.TimestampText, 10))
        {
            Foreground = TryFindBrush("TextMutedBrush")
        });

        paragraph.Inlines.Add(new Run(PadRight(entry.LevelText, 6))
        {
            Foreground = ResolveLevelBrush(entry.Level),
            FontWeight = FontWeights.SemiBold
        });

        paragraph.Inlines.Add(new Run(entry.MessageText)
        {
            Foreground = TryFindBrush("ConsoleTextBrush")
        });

        return paragraph;
    }

    private Brush ResolveLevelBrush(string level)
    {
        return level switch
        {
            "Error" => TryFindBrush("ConsoleErrorBrush"),
            "Warning" => TryFindBrush("ConsoleWarningBrush"),
            "Info" => TryFindBrush("ConsoleInfoBrush"),
            "Command" => TryFindBrush("ConsoleCommandBrush"),
            "Log" => TryFindBrush("SuccessBrush"),
            _ => TryFindBrush("ConsoleTextBrush")
        };
    }

    private Brush TryFindBrush(string key)
    {
        return TryFindResource(key) as Brush ?? Brushes.White;
    }

    private static string PadRight(string value, int totalWidth)
    {
        return (value ?? string.Empty).PadRight(totalWidth);
    }
}
