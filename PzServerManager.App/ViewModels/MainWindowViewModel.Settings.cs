using System.IO;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private void SaveSettings()
    {
        if (!TryCreateProfileFromInputs(out var profile, out var errorMessage))
        {
            ValidationSummary = errorMessage;
            SettingsStatusMessage = "保存失败，请先修正配置页中的参数。";
            RaiseSettingsCommandCanExecuteChanged();
            return;
        }

        Profile.ServerName = profile.ServerName;
        Profile.InstallDirectory = profile.InstallDirectory;
        Profile.CacheDirectory = profile.CacheDirectory;
        Profile.MinMemoryMb = profile.MinMemoryMb;
        Profile.MaxMemoryMb = profile.MaxMemoryMb;
        Profile.DefaultPort = profile.DefaultPort;
        Profile.UdpPort = profile.UdpPort;
        Profile.MaxPlayers = profile.MaxPlayers;

        _settings.ServerProfile = Profile;
        _appSettingsService.Save(_settings);

        SettingsStatusMessage = "本地启动配置已保存。";
        ValidationSummary = string.Empty;
        RefreshLaunchPreviewFromProfile(profile);
        RefreshServerVersionMetadata();
        RaiseProfileChanged();
        ReloadServerIni();
        RaiseSettingsCommandCanExecuteChanged();
        AppendConsoleLine("INFO: 本地启动配置已更新。");
    }

    private void ResetSettings()
    {
        LoadSettingsIntoInputs();
        EvaluateSettingsState();
        SettingsStatusMessage = "已恢复为上次保存的启动配置。";
    }

    private void BrowseInstallDirectory()
    {
        var selectedPath = SelectFolder("请选择 Project Zomboid Dedicated Server 安装目录", InstallDirectoryInput);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        InstallDirectoryInput = selectedPath;
        SettingsStatusMessage = "已更新服务器安装目录，请确认预览和校验结果。";
    }

    private void BrowseCacheDirectory()
    {
        var selectedPath = SelectFolder("请选择服务器缓存目录", CacheDirectoryInput);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        CacheDirectoryInput = selectedPath;
        SettingsStatusMessage = "已更新服务器缓存目录，请确认预览和校验结果。";
    }

    private static string? SelectFolder(string description, string currentPath)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = description
        };

        if (!string.IsNullOrWhiteSpace(currentPath) && Directory.Exists(currentPath))
        {
            dialog.InitialDirectory = currentPath.Trim();
        }

        var result = dialog.ShowDialog();
        return result == true
            ? dialog.FolderName
            : null;
    }
}
