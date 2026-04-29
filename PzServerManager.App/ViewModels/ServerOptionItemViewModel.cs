using PzServerManager.Core.Models;
using System.Windows;

namespace PzServerManager.App.ViewModels;

public sealed class ServerOptionItemViewModel : ViewModelBase
{
    private string _value;
    private bool _showPassword;

    public ServerOptionItemViewModel(ServerIniOptionEntry entry, ServerOptionMetadata metadata)
    {
        Entry = entry;
        Key = entry.Key;
        DisplayName = metadata.DisplayName;
        Category = metadata.Category;
        Description = metadata.Description;
        EditorType = metadata.EditorType;
        CardWidth = metadata.CardWidth;
        OriginalComment = entry.OriginalCommentText.Replace("\\n", Environment.NewLine);
        _value = entry.Value;
    }

    public ServerIniOptionEntry Entry { get; }

    public string Key { get; }

    public string DisplayName { get; }

    public string Category { get; }

    public string Description { get; }

    public ServerOptionEditorType EditorType { get; }

    public double CardWidth { get; }

    public string OriginalComment { get; }

    public string Value
    {
        get => _value;
        set
        {
            if (SetProperty(ref _value, value))
            {
                Entry.Value = value;
                OnPropertyChanged(nameof(IsModified));
            }
        }
    }

    public bool BoolValue
    {
        get => Value.Equals("true", StringComparison.OrdinalIgnoreCase);
        set => Value = value ? "true" : "false";
    }

    public string PasswordValue
    {
        get => Value;
        set => Value = value;
    }

    public bool ShowPassword
    {
        get => _showPassword;
        set
        {
            if (SetProperty(ref _showPassword, value))
            {
                OnPropertyChanged(nameof(PasswordBoxVisibility));
                OnPropertyChanged(nameof(PlainTextPasswordVisibility));
            }
        }
    }

    public bool IsModified => !string.Equals(Entry.OriginalValue, Value, StringComparison.Ordinal);

    public bool IsBooleanEditor => EditorType == ServerOptionEditorType.Boolean;

    public bool IsIntegerEditor => EditorType == ServerOptionEditorType.Integer;

    public bool IsDecimalEditor => EditorType == ServerOptionEditorType.Decimal;

    public bool IsPasswordEditor => EditorType == ServerOptionEditorType.Password;

    public bool IsLongTextEditor => EditorType == ServerOptionEditorType.LongText;

    public bool IsTextEditor => EditorType == ServerOptionEditorType.Text;

    public Visibility BooleanEditorVisibility => IsBooleanEditor ? Visibility.Visible : Visibility.Collapsed;

    public Visibility IntegerEditorVisibility => IsIntegerEditor ? Visibility.Visible : Visibility.Collapsed;

    public Visibility DecimalEditorVisibility => IsDecimalEditor ? Visibility.Visible : Visibility.Collapsed;

    public Visibility PasswordEditorVisibility => IsPasswordEditor ? Visibility.Visible : Visibility.Collapsed;

    public Visibility LongTextEditorVisibility => IsLongTextEditor ? Visibility.Visible : Visibility.Collapsed;

    public Visibility TextEditorVisibility => IsTextEditor ? Visibility.Visible : Visibility.Collapsed;

    public Visibility PasswordBoxVisibility => IsPasswordEditor && !ShowPassword ? Visibility.Visible : Visibility.Collapsed;

    public Visibility PlainTextPasswordVisibility => IsPasswordEditor && ShowPassword ? Visibility.Visible : Visibility.Collapsed;

    public void MarkSaved()
    {
        Entry.OriginalValue = Value;
        OnPropertyChanged(nameof(IsModified));
    }
}
