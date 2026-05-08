using System.Windows.Input;
using PzServerManager.Core.Models;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private RelayCommand _sortWorkshopItemsCommand = null!;
    private RelayCommand _detectDependencyCyclesCommand = null!;

    public ICommand SortWorkshopItemsCommand => _sortWorkshopItemsCommand;

    public ICommand DetectDependencyCyclesCommand => _detectDependencyCyclesCommand;

    private void InitializeSortingCommands()
    {
        _sortWorkshopItemsCommand = new RelayCommand(_ => ApplyTopologicalSort(), _ => CanSortWorkshopItems);
        _detectDependencyCyclesCommand = new RelayCommand(_ => RunCycleDetection(), _ => CanDetectDependencyCycles);
    }

    public bool CanSortWorkshopItems => !_isWorkshopBusy && WorkshopItems.Count(item => item.IsEnabled) > 1;

    public bool CanDetectDependencyCycles => !_isWorkshopBusy && WorkshopItems.Any(item => item.IsEnabled);

    private void ApplyTopologicalSort()
    {
        var enabledItems = WorkshopItems.Where(item => item.IsEnabled).ToList();
        if (enabledItems.Count <= 1)
        {
            WorkshopStatusMessage = "已启用条目不足 2 个，无需排序。";
            return;
        }

        var descriptors = CreateSortDescriptors(enabledItems);

        var result = _modSortService.TopologicalSort(descriptors);

        if (result.HasCycles)
        {
            var cycleInfo = string.Join("; ", result.Cycles.Select(c => c.Description));
            WorkshopStatusMessage = $"检测到 {result.Cycles.Count} 个循环依赖，排序结果可能不准确：{cycleInfo}";
        }
        else
        {
            WorkshopStatusMessage = "已按依赖关系和分类优先级重新排序。";
        }

        var sortedWorkshopIds = result.SortedWorkshopIds
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var reordered = new List<WorkshopItemViewModel>();
        foreach (var workshopId in result.SortedWorkshopIds)
        {
            var item = WorkshopItems.FirstOrDefault(i =>
                i.WorkshopId.Equals(workshopId, StringComparison.OrdinalIgnoreCase));
            if (item is not null)
            {
                reordered.Add(item);
            }
        }

        foreach (var item in WorkshopItems.ToList())
        {
            if (!sortedWorkshopIds.Contains(item.WorkshopId))
            {
                reordered.Add(item);
            }
        }

        WorkshopItems.Clear();
        foreach (var item in reordered)
        {
            WorkshopItems.Add(item);
        }

        RegenerateWorkshopPreview();
        RaiseSortCommandCanExecuteChanged();
    }

    private void RunCycleDetection()
    {
        var enabledItems = WorkshopItems.Where(item => item.IsEnabled).ToList();
        var descriptors = CreateSortDescriptors(enabledItems);

        var cycles = _modSortService.DetectCycles(descriptors);

        if (cycles.Length == 0)
        {
            WorkshopStatusMessage = "未检测到循环依赖，所有已启用模组的依赖关系正常。";
        }
        else
        {
            var cycleInfo = string.Join("; ", cycles.Select(c => c.Description));
            WorkshopStatusMessage = $"检测到 {cycles.Length} 个循环依赖：{cycleInfo}";

            // 清除之前的循环依赖检测结果
            var existingIssues = WorkshopValidationIssues
                .Where(i => !i.Message.StartsWith("循环依赖", StringComparison.Ordinal))
                .ToList();
            WorkshopValidationIssues.Clear();
            foreach (var issue in existingIssues)
            {
                WorkshopValidationIssues.Add(issue);
            }

            foreach (var cycle in cycles)
            {
                WorkshopValidationIssues.Add(new ServerOptionValidationIssue
                {
                    Severity = "错误",
                    Target = "WorkshopItems",
                    Message = $"循环依赖：{cycle.Description}"
                });
            }
        }

        RaiseSortCommandCanExecuteChanged();
    }

    private List<WorkshopItemDescriptor> CreateSortDescriptors(IEnumerable<WorkshopItemViewModel> items)
    {
        return items.Select(item => new WorkshopItemDescriptor
        {
            WorkshopId = item.WorkshopId,
            ModIds = item.ModIds.ToList(),
            RequiredModIds = item.RequiredModIds.ToList(),
            LoadAfter = item.LoadAfter.ToList(),
            LoadBefore = item.LoadBefore.ToList(),
            Category = item.Category,
            Title = item.Title
        }).ToList();
    }

    private void RaiseSortCommandCanExecuteChanged()
    {
        OnPropertyChanged(nameof(CanSortWorkshopItems));
        OnPropertyChanged(nameof(CanDetectDependencyCycles));
        _sortWorkshopItemsCommand?.RaiseCanExecuteChanged();
        _detectDependencyCyclesCommand?.RaiseCanExecuteChanged();
    }
}
