using System.Diagnostics;
using System.Text.Json;
using PzServerManager.Core.Models;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class ModPresetService : IModPresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private string PresetsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PzServerManager",
        "presets");

    public IReadOnlyList<ModPreset> LoadPresets()
    {
        var directory = PresetsDirectory;
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var presets = new List<ModPreset>();
        foreach (var file in Directory.GetFiles(directory, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var preset = JsonSerializer.Deserialize<ModPreset>(json, JsonOptions);
                if (preset is not null && !string.IsNullOrWhiteSpace(preset.Name))
                {
                    presets.Add(preset);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ModPresetService] 跳过损坏的预设文件 {file}: {ex.Message}");
            }
        }

        return presets.OrderByDescending(p => p.CreatedAt).ToList();
    }

    public void SavePreset(ModPreset preset)
    {
        if (string.IsNullOrWhiteSpace(preset.Name))
        {
            throw new ArgumentException("预设名称不能为空。");
        }

        var directory = PresetsDirectory;
        Directory.CreateDirectory(directory);

        var filePath = Path.Combine(directory, SanitizeFileName(preset.Name) + ".json");
        var json = JsonSerializer.Serialize(preset, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public void DeletePreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var filePath = Path.Combine(PresetsDirectory, SanitizeFileName(name) + ".json");
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
    }

    public string ExportPreset(ModPreset preset)
    {
        return JsonSerializer.Serialize(preset, JsonOptions);
    }

    public ModPreset? ImportPreset(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ModPreset>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = string.Join("_", name.Split(invalid, StringSplitOptions.RemoveEmptyEntries)).Trim();
        return string.IsNullOrWhiteSpace(sanitized) ? "unnamed" : sanitized;
    }
}
