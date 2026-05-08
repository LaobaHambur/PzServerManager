using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PzServerManager.Core.Models;
using PzServerManager.App.ViewModels;

namespace PzServerManager.App.Views.Pages;

public partial class ConsolePage : UserControl
{
    public ConsolePage()
    {
        InitializeComponent();
    }

    private void OnConsoleCommandPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            viewModel.SendConsoleCommandCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Up)
        {
            e.Handled = viewModel.TryNavigateConsoleCommandHistory(-1);
            return;
        }

        if (e.Key == Key.Down)
        {
            e.Handled = viewModel.TryNavigateConsoleCommandHistory(1);
            return;
        }

        if (e.Key == Key.Escape)
        {
            SuggestionPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void OnHistoryButtonClick(object sender, RoutedEventArgs e)
    {
        SuggestionPanel.Visibility = SuggestionPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void OnQuickCommandTokenClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string token } || string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        var selectionStart = QuickCommandTextBox.SelectionStart;
        var selectionLength = QuickCommandTextBox.SelectionLength;
        QuickCommandTextBox.Text = QuickCommandTextBox.Text.Remove(selectionStart, selectionLength)
            .Insert(selectionStart, token);
        QuickCommandTextBox.SelectionStart = selectionStart + token.Length;
        QuickCommandTextBox.SelectionLength = 0;
        QuickCommandTextBox.Focus();
        QuickCommandTextBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    private void OnCopyConsoleLogClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { CommandParameter: ConsoleLogEntry entry })
        {
            return;
        }

        Clipboard.SetText(entry.Text);
    }
}
