using System.Text.Json.Serialization;

namespace PzServerManager.Core.Models;

public sealed class ConsoleQuickCommand
{
    public string DisplayName { get; init; } = string.Empty;

    public string CommandText { get; init; } = string.Empty;

    [JsonIgnore]
    public string DisplayNameOrCommand => string.IsNullOrWhiteSpace(DisplayName)
        ? CommandText
        : DisplayName;

    [JsonIgnore]
    public string DisplayText => string.IsNullOrWhiteSpace(DisplayName)
        ? CommandText
        : $"{DisplayName} {CommandText}";
}