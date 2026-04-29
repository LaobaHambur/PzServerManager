namespace PzServerManager.Core.Models;

public sealed class ServerOptionValidationIssue
{
    public string Severity { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public string Target { get; init; } = string.Empty;

    public string RelatedWorkshopId { get; init; } = string.Empty;

    public string RelatedModId { get; init; } = string.Empty;

    public string RelatedMapFolder { get; init; } = string.Empty;

    public string DisplayText => string.IsNullOrWhiteSpace(Target)
        ? $"[{Severity}] {Message}"
        : $"[{Severity}] {Target}: {Message}";
}