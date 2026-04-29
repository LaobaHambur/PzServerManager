namespace PzServerManager.Core.Models;

public sealed class ServerLaunchSettings
{
    public string ExecutablePath { get; init; } = string.Empty;

    public string WorkingDirectory { get; init; } = string.Empty;

    public string DisplayCommandLine { get; init; } = string.Empty;

    public IReadOnlyList<string> ArgumentList { get; init; } = Array.Empty<string>();
}