using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using PzServerManager.Core.Models;

namespace PzServerManager.App.Views.Dialogs;

public partial class QuickCommandParameterDialog : Window
{
    public QuickCommandParameterDialog(
        string templateText,
        IEnumerable<string> parameterNames,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? suggestedValues = null,
        IReadOnlyDictionary<string, string>? defaultValues = null)
    {
        TemplateText = templateText;
        Parameters = new ObservableCollection<QuickCommandParameterInput>(
            parameterNames.Select(name =>
            {
                IReadOnlyList<string>? parameterSuggestions = null;
                string? defaultValue = null;
                suggestedValues?.TryGetValue(name, out parameterSuggestions);
                defaultValues?.TryGetValue(name, out defaultValue);
                return new QuickCommandParameterInput(name, parameterSuggestions, defaultValue ?? string.Empty);
            }));

        InitializeComponent();
        DataContext = this;
    }

    public string TemplateText { get; }

    public ObservableCollection<QuickCommandParameterInput> Parameters { get; }

    public IReadOnlyDictionary<string, string> Values => Parameters.ToDictionary(
        parameter => parameter.Name,
        parameter => parameter.Value.Trim(),
        StringComparer.OrdinalIgnoreCase);

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        var missingParameter = Parameters.FirstOrDefault(parameter => string.IsNullOrWhiteSpace(parameter.Value));
        if (missingParameter is not null)
        {
            MessageBox.Show(
                this,
                $"请填写“{missingParameter.DisplayName}”。",
                "参数不完整",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            FocusParameterInput(missingParameter);
            return;
        }

        DialogResult = true;
    }

    private void FocusParameterInput(QuickCommandParameterInput parameter)
    {
        var container = FindVisualChild<ItemsControl>(this);
        if (container is null)
        {
            return;
        }

        var item = container.ItemContainerGenerator.ContainerFromItem(parameter) as DependencyObject;
        var comboBox = item is null ? null : FindVisualChild<ComboBox>(item);
        comboBox?.Focus();
    }

    private static T? FindVisualChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, index);
            if (child is T typedChild)
            {
                return typedChild;
            }

            var nestedChild = FindVisualChild<T>(child);
            if (nestedChild is not null)
            {
                return nestedChild;
            }
        }

        return null;
    }
}
