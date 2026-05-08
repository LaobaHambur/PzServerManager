using System;
using System.Linq;
using System.Windows;

namespace PzServerManager.App;

public partial class App : Application
{
    private const string LightThemePath = "Themes/LightTheme.xaml";
    private const string DarkThemePath = "Themes/DarkTheme.xaml";

    public void ApplyTheme(string themeMode)
    {
        var desiredPath = string.Equals(themeMode, "Dark", StringComparison.OrdinalIgnoreCase)
            ? DarkThemePath
            : LightThemePath;

        var mergedDictionaries = Resources.MergedDictionaries;
        var existingThemeDictionary = mergedDictionaries.FirstOrDefault(dictionary =>
            dictionary.Source is not null &&
            (dictionary.Source.OriginalString.EndsWith(LightThemePath, StringComparison.OrdinalIgnoreCase) ||
             dictionary.Source.OriginalString.EndsWith(DarkThemePath, StringComparison.OrdinalIgnoreCase)));

        var desiredUri = new Uri(desiredPath, UriKind.Relative);
        if (existingThemeDictionary?.Source == desiredUri)
        {
            return;
        }

        var newThemeDictionary = new ResourceDictionary
        {
            Source = desiredUri
        };

        if (existingThemeDictionary is null)
        {
            mergedDictionaries.Add(newThemeDictionary);
            return;
        }

        var existingIndex = mergedDictionaries.IndexOf(existingThemeDictionary);
        mergedDictionaries.RemoveAt(existingIndex);
        mergedDictionaries.Insert(existingIndex, newThemeDictionary);
    }
}
