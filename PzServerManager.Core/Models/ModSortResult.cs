namespace PzServerManager.Core.Models;

public sealed class ModSortResult
{
    public IReadOnlyList<string> SortedWorkshopIds { get; init; } = [];

    public IReadOnlyList<string> SortedModIds { get; init; } = [];

    public IReadOnlyList<ModDependencyCycle> Cycles { get; init; } = [];

    public bool HasCycles => Cycles.Count > 0;
}

public sealed class ModDependencyCycle
{
    public required IReadOnlyList<string> WorkshopIdsInCycle { get; init; }

    public string Description { get; init; } = string.Empty;
}
