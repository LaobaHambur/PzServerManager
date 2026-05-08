using System.Windows.Input;
using PzServerManager.Core.Models;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private RelayCommand _saveModPresetCommand = null!;
    private RelayCommand _loadModPresetCommand = null!;
    private RelayCommand _deleteModPresetCommand = null!;
    private RelayCommand _exportModPresetCommand = null!;
    private RelayCommand _importModPresetCommand = null!;

    private string _modPresetNameInput = string.Empty;
    private string _modPresetDescriptionInput = string.Empty;
    private string _modPresetImportJsonInput = string.Empty;
    private string _modPresetStatusMessage = "尚未保存或加载任何预设。";
    private ModPreset? _selectedModPreset;

    public ICommand SaveModPresetCommand => _saveModPresetCommand;
    public ICommand LoadModPresetCommand => _loadModPresetCommand;
    public ICommand DeleteModPresetCommand => _deleteModPresetCommand;
    public ICommand ExportModPresetCommand => _exportModPresetCommand;
    public ICommand ImportModPresetCommand => _importModPresetCommand;

    public string ModPresetNameInput
    {
        get => _modPresetNameInput;
        set => SetProperty(ref _modPresetNameInput, value);
    }

    public string ModPresetDescriptionInput
    {
        get => _modPresetDescriptionInput;
        set => SetProperty(ref _modPresetDescriptionInput, value);
    }

    public string ModPresetImportJsonInput
    {
        get => _modPresetImportJsonInput;
        set => SetProperty(ref _modPresetImportJsonInput, value);
    }

    public string ModPresetStatusMessage
    {
        get => _modPresetStatusMessage;
        private set => SetProperty(ref _modPresetStatusMessage, value);
    }

    public ModPreset? SelectedModPreset
    {
        get => _selectedModPreset;
        set => SetProperty(ref _selectedModPreset, value);
    }

    private void InitializePresetCommands()
    {
        _saveModPresetCommand = new RelayCommand(_ => SaveModPreset(), _ => CanSaveModPreset);
        _loadModPresetCommand = new RelayCommand(_ => LoadModPreset(), _ => CanLoadModPreset);
        _deleteModPresetCommand = new RelayCommand(_ => DeleteModPreset(), _ => CanDeleteModPreset);
        _exportModPresetCommand = new RelayCommand(_ => ExportModPreset(), _ => CanExportModPreset);
        _importModPresetCommand = new RelayCommand(_ => ImportModPreset(), _ => CanImportModPreset);
    }

    public bool CanSaveModPreset => !_isWorkshopBusy && !string.IsNullOrWhiteSpace(ModPresetNameInput) && WorkshopItems.Count > 0;
    public bool CanLoadModPreset => !_isWorkshopBusy && _selectedModPreset is not null;
    public bool CanDeleteModPreset => !_isWorkshopBusy && _selectedModPreset is not null;
    public bool CanExportModPreset => !_isWorkshopBusy && _selectedModPreset is not null;
    public bool CanImportModPreset => !_isWorkshopBusy && !string.IsNullOrWhiteSpace(ModPresetImportJsonInput);

    private void SaveModPreset()
    {
        try
        {
            var preset = new ModPreset
            {
                Name = ModPresetNameInput.Trim(),
                Description = ModPresetDescriptionInput.Trim(),
                CreatedAt = DateTime.UtcNow,
                EnabledWorkshopIds = WorkshopItems.Where(i => i.IsEnabled).Select(i => i.WorkshopId).ToList(),
                FavoriteWorkshopIds = WorkshopItems.Where(i => i.IsFavorite).Select(i => i.WorkshopId).ToList(),
                WorkshopItemsText = WorkshopPreviewWorkshopItemsText,
                ModsText = WorkshopPreviewModsText,
                MapText = WorkshopPreviewMapText
            };

            _modPresetService.SavePreset(preset);
            ModPresetStatusMessage = $"已保存预设：{preset.Name}";
            ModPresetNameInput = string.Empty;
            ModPresetDescriptionInput = string.Empty;
        }
        catch (Exception ex)
        {
            ModPresetStatusMessage = $"保存预设失败：{ex.Message}";
        }
    }

    private void LoadModPreset()
    {
        var preset = _selectedModPreset;
        if (preset is null)
        {
            return;
        }

        try
        {
            foreach (var item in WorkshopItems)
            {
                item.IsEnabled = preset.EnabledWorkshopIds.Contains(item.WorkshopId, StringComparer.OrdinalIgnoreCase);
                item.IsFavorite = preset.FavoriteWorkshopIds.Contains(item.WorkshopId, StringComparer.OrdinalIgnoreCase);
            }

            WorkshopPreviewWorkshopItemsText = preset.WorkshopItemsText;
            WorkshopPreviewModsText = preset.ModsText;
            WorkshopPreviewMapText = preset.MapText;

            UpdateWorkshopWarnings();
            RegenerateWorkshopPreview();
            RefreshWorkshopValidation();

            ModPresetStatusMessage = $"已加载预设：{preset.Name}";
        }
        catch (Exception ex)
        {
            ModPresetStatusMessage = $"加载预设失败：{ex.Message}";
        }
    }

    private void DeleteModPreset()
    {
        var preset = _selectedModPreset;
        if (preset is null)
        {
            return;
        }

        try
        {
            _modPresetService.DeletePreset(preset.Name);
            ModPresetStatusMessage = $"已删除预设：{preset.Name}";
            SelectedModPreset = null;
        }
        catch (Exception ex)
        {
            ModPresetStatusMessage = $"删除预设失败：{ex.Message}";
        }
    }

    private void ExportModPreset()
    {
        var preset = _selectedModPreset;
        if (preset is null)
        {
            return;
        }

        try
        {
            var json = _modPresetService.ExportPreset(preset);
            ModPresetImportJsonInput = json;
            ModPresetStatusMessage = $"已导出预设 {preset.Name} 的 JSON 到输入框。";
        }
        catch (Exception ex)
        {
            ModPresetStatusMessage = $"导出预设失败：{ex.Message}";
        }
    }

    private void ImportModPreset()
    {
        try
        {
            var preset = _modPresetService.ImportPreset(ModPresetImportJsonInput);
            if (preset is null)
            {
                ModPresetStatusMessage = "导入失败：JSON 格式无效。";
                return;
            }

            _modPresetService.SavePreset(preset);
            ModPresetStatusMessage = $"已导入并保存预设：{preset.Name}";
            ModPresetImportJsonInput = string.Empty;
        }
        catch (Exception ex)
        {
            ModPresetStatusMessage = $"导入预设失败：{ex.Message}";
        }
    }
}
