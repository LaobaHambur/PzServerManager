using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IModPresetService
{
    IReadOnlyList<ModPreset> LoadPresets();

    void SavePreset(ModPreset preset);

    void DeletePreset(string name);

    string ExportPreset(ModPreset preset);

    ModPreset? ImportPreset(string json);
}
