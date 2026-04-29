namespace PzServerManager.App.Models;

public sealed class WorkshopScanLocationInfo
{
    public required string RootPath { get; init; }

    public required string SourceLabel { get; init; }

    public required bool Exists { get; init; }

    public required int CandidateDirectoryCount { get; init; }
}
