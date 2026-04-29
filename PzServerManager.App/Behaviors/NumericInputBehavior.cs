using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PzServerManager.App.Behaviors;

public static class NumericInputBehavior
{
    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.RegisterAttached(
            "Mode",
            typeof(string),
            typeof(NumericInputBehavior),
            new PropertyMetadata(null, OnModeChanged));

    public static string? GetMode(DependencyObject obj)
    {
        return (string?)obj.GetValue(ModeProperty);
    }

    public static void SetMode(DependencyObject obj, string? value)
    {
        obj.SetValue(ModeProperty, value);
    }

    private static void OnModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox textBox)
        {
            return;
        }

        textBox.PreviewTextInput -= OnPreviewTextInput;
        DataObject.RemovePastingHandler(textBox, OnPaste);

        if (e.NewValue is string)
        {
            textBox.PreviewTextInput += OnPreviewTextInput;
            DataObject.AddPastingHandler(textBox, OnPaste);
        }
    }

    private static void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        e.Handled = !IsTextAllowed(textBox, e.Text);
    }

    private static void OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        if (!e.DataObject.GetDataPresent(typeof(string)))
        {
            e.CancelCommand();
            return;
        }

        var pastedText = e.DataObject.GetData(typeof(string)) as string ?? string.Empty;
        if (!IsTextAllowed(textBox, pastedText))
        {
            e.CancelCommand();
        }
    }

    private static bool IsTextAllowed(TextBox textBox, string input)
    {
        var mode = GetMode(textBox);
        var proposed = GetProposedText(textBox, input);

        return mode switch
        {
            "Integer" => int.TryParse(proposed, out _) || string.IsNullOrWhiteSpace(proposed) || proposed == "-",
            "Decimal" => double.TryParse(proposed, out _) || string.IsNullOrWhiteSpace(proposed) || proposed is "-" or "." or "-.",
            _ => true
        };
    }

    private static string GetProposedText(TextBox textBox, string input)
    {
        var current = textBox.Text ?? string.Empty;
        if (textBox.SelectionLength > 0)
        {
            current = current.Remove(textBox.SelectionStart, textBox.SelectionLength);
        }

        return current.Insert(textBox.CaretIndex, input);
    }
}
