using PzServerManager.App.Models;

namespace PzServerManager.App.Services.Abstractions;

public interface IAppSettingsService
{
    string SettingsFilePath { get; }

    AppSettings Load();

    void Save(AppSettings settings);
}
