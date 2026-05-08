using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IModSortService
{
    ModSortResult TopologicalSort(IReadOnlyList<WorkshopItemDescriptor> enabledItems);

    ModDependencyCycle[] DetectCycles(IReadOnlyList<WorkshopItemDescriptor> enabledItems);
}
