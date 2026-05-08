using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class ModSortService : IModSortService
{
    private static readonly Dictionary<ModCategory, int> CategoryPriority = new()
    {
        [ModCategory.CoreRequirement] = 0,
        [ModCategory.Tweaks] = 1,
        [ModCategory.Code] = 2,
        [ModCategory.Resource] = 3,
        [ModCategory.Clothes] = 4,
        [ModCategory.Vehicle] = 5,
        [ModCategory.Ui] = 6,
        [ModCategory.Map] = 7,
        [ModCategory.Translation] = 8,
        [ModCategory.Other] = 9,
        [ModCategory.Undefined] = 10
    };

    public ModSortResult TopologicalSort(IReadOnlyList<WorkshopItemDescriptor> enabledItems)
    {
        if (enabledItems.Count == 0)
        {
            return new ModSortResult();
        }

        var modIdToWorkshopId = BuildModIdIndex(enabledItems);
        var adjacency = BuildAdjacencyList(enabledItems, modIdToWorkshopId);
        var cycles = FindCyclesInternal(adjacency);

        var sorted = DfsTopologicalSort(enabledItems, adjacency);

        var sortedModIds = sorted
            .SelectMany(item => item.ModIds)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ModSortResult
        {
            SortedWorkshopIds = sorted.Select(item => item.WorkshopId).ToList(),
            SortedModIds = sortedModIds,
            Cycles = cycles
        };
    }

    public ModDependencyCycle[] DetectCycles(IReadOnlyList<WorkshopItemDescriptor> enabledItems)
    {
        if (enabledItems.Count == 0)
        {
            return [];
        }

        var modIdToWorkshopId = BuildModIdIndex(enabledItems);
        var adjacency = BuildAdjacencyList(enabledItems, modIdToWorkshopId);
        return FindCyclesInternal(adjacency);
    }

    private static Dictionary<string, string> BuildModIdIndex(IReadOnlyList<WorkshopItemDescriptor> items)
    {
        var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            foreach (var modId in item.ModIds)
            {
                var normalized = NormalizeId(modId);
                if (!string.IsNullOrWhiteSpace(normalized) && !index.ContainsKey(normalized))
                {
                    index[normalized] = item.WorkshopId;
                }
            }
        }

        return index;
    }

    private static Dictionary<string, List<string>> BuildAdjacencyList(
        IReadOnlyList<WorkshopItemDescriptor> items,
        Dictionary<string, string> modIdToWorkshopId)
    {
        var workshopIds = new HashSet<string>(
            items.Select(i => i.WorkshopId),
            StringComparer.OrdinalIgnoreCase);

        var adjacency = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            adjacency[item.WorkshopId] = [];
        }

        foreach (var item in items)
        {
            foreach (var requiredModId in item.RequiredModIds)
            {
                var normalized = NormalizeId(requiredModId);
                if (!string.IsNullOrWhiteSpace(normalized) &&
                    modIdToWorkshopId.TryGetValue(normalized, out var targetWorkshopId) &&
                    !targetWorkshopId.Equals(item.WorkshopId, StringComparison.OrdinalIgnoreCase) &&
                    workshopIds.Contains(targetWorkshopId))
                {
                    adjacency[item.WorkshopId].Add(targetWorkshopId);
                }
            }

            foreach (var loadAfterModId in item.LoadAfter)
            {
                var normalized = NormalizeId(loadAfterModId);
                if (!string.IsNullOrWhiteSpace(normalized) &&
                    modIdToWorkshopId.TryGetValue(normalized, out var targetWorkshopId) &&
                    !targetWorkshopId.Equals(item.WorkshopId, StringComparison.OrdinalIgnoreCase) &&
                    workshopIds.Contains(targetWorkshopId))
                {
                    adjacency[item.WorkshopId].Add(targetWorkshopId);
                }
            }

            foreach (var loadBeforeModId in item.LoadBefore)
            {
                var normalized = NormalizeId(loadBeforeModId);
                if (!string.IsNullOrWhiteSpace(normalized) &&
                    modIdToWorkshopId.TryGetValue(normalized, out var targetWorkshopId) &&
                    !targetWorkshopId.Equals(item.WorkshopId, StringComparison.OrdinalIgnoreCase) &&
                    workshopIds.Contains(targetWorkshopId))
                {
                    adjacency[targetWorkshopId].Add(item.WorkshopId);
                }
            }
        }

        return adjacency;
    }

    private static ModDependencyCycle[] FindCyclesInternal(Dictionary<string, List<string>> adjacency)
    {
        var colors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in adjacency.Keys)
        {
            colors[key] = 0;
        }

        var cycles = new List<ModDependencyCycle>();
        var path = new List<string>();

        foreach (var node in adjacency.Keys)
        {
            if (colors[node] == 0)
            {
                DfsDetectCycles(node, adjacency, colors, path, cycles);
            }
        }

        return cycles.ToArray();
    }

    private static void DfsDetectCycles(
        string node,
        Dictionary<string, List<string>> adjacency,
        Dictionary<string, int> colors,
        List<string> path,
        List<ModDependencyCycle> cycles)
    {
        colors[node] = 1;
        path.Add(node);

        if (adjacency.TryGetValue(node, out var neighbors))
        {
            foreach (var neighbor in neighbors)
            {
                if (!colors.TryGetValue(neighbor, out var color))
                {
                    continue;
                }

                if (color == 1)
                {
                    var cycleStartIndex = path.IndexOf(neighbor);
                    if (cycleStartIndex >= 0)
                    {
                        var cycleNodes = path.GetRange(cycleStartIndex, path.Count - cycleStartIndex);
                        cycleNodes.Add(neighbor);
                        cycles.Add(new ModDependencyCycle
                        {
                            WorkshopIdsInCycle = cycleNodes,
                            Description = string.Join(" -> ", cycleNodes)
                        });
                    }
                }
                else if (color == 0)
                {
                    DfsDetectCycles(neighbor, adjacency, colors, path, cycles);
                }
            }
        }

        path.RemoveAt(path.Count - 1);
        colors[node] = 2;
    }

    private static List<WorkshopItemDescriptor> DfsTopologicalSort(
        IReadOnlyList<WorkshopItemDescriptor> items,
        Dictionary<string, List<string>> adjacency)
    {
        var sorted = new List<WorkshopItemDescriptor>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var itemMap = items.ToDictionary(i => i.WorkshopId, StringComparer.OrdinalIgnoreCase);

        var orderedItems = items
            .OrderBy(item => GetCategoryPriority(item.Category))
            .ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var item in orderedItems)
        {
            if (!visited.Contains(item.WorkshopId))
            {
                DfsVisit(item.WorkshopId, adjacency, visited, sorted, itemMap);
            }
        }

        return sorted;
    }

    private static void DfsVisit(
        string workshopId,
        Dictionary<string, List<string>> adjacency,
        HashSet<string> visited,
        List<WorkshopItemDescriptor> sorted,
        Dictionary<string, WorkshopItemDescriptor> itemMap)
    {
        if (!visited.Add(workshopId))
        {
            return;
        }

        if (adjacency.TryGetValue(workshopId, out var neighbors))
        {
            foreach (var neighbor in neighbors)
            {
                if (!visited.Contains(neighbor))
                {
                    DfsVisit(neighbor, adjacency, visited, sorted, itemMap);
                }
            }
        }

        if (itemMap.TryGetValue(workshopId, out var item))
        {
            sorted.Insert(0, item);
        }
    }

    private static int GetCategoryPriority(ModCategory category)
    {
        return CategoryPriority.TryGetValue(category, out var priority) ? priority : CategoryPriority[ModCategory.Undefined];
    }

    private static string NormalizeId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        normalized = normalized.Trim('"', '\'');
        normalized = normalized.TrimStart('\\', '/');
        return normalized.Trim();
    }
}
