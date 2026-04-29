using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IAppSettingsService
{
    string SettingsFilePath { get; }

    AppSettings Load();

    void Save(AppSettings settings);
}
