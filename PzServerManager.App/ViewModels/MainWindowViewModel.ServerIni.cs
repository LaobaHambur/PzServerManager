namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private void ReloadServerIni()
    {
        try
        {
            UnsubscribeServerOptionEvents();

            var iniPath = ResolveServerIniPath(Profile);
            ServerIniFilePath = iniPath;
            _serverIniDocument = _serverIniService.Load(iniPath);

            AllServerOptions.Clear();
            foreach (var option in _serverIniDocument.Options)
            {
                var metadata = _serverOptionMetadataService.GetMetadata(option);
                var item = new ServerOptionItemViewModel(option, metadata);
                item.PropertyChanged += OnServerOptionItemPropertyChanged;
                AllServerOptions.Add(item);
            }

            RebuildServerIniPanelItems();
            ApplyServerIniFilter();
            ServerIniStatusMessage = "服务器 ini 已加载，可以直接搜索和编辑全部字段。";
            ReloadWorkshopManager();
        }
        catch (Exception ex)
        {
            AllServerOptions.Clear();
            VisibleServerOptions.Clear();
            ServerIniPanelItems.Clear();
            ServerIniStatusMessage = $"加载服务器 ini 失败：{ex.Message}";
            WorkshopStatusMessage = "服务器 ini 加载失败，Mod 管理页暂时不可用。";
        }

        RaiseServerIniStateChanged();
    }

    private void SaveServerIni()
    {
        if (_serverIniDocument is null)
        {
            ServerIniStatusMessage = "当前没有可保存的 ini 文档。";
            return;
        }

        try
        {
            _serverIniService.Save(_serverIniDocument);
            foreach (var item in AllServerOptions)
            {
                item.MarkSaved();
            }

            ServerIniStatusMessage = "servertest.ini 已保存。修改是否立即生效取决于具体配置，必要时请重启或执行 reloadoptions。";
            RaiseServerIniStateChanged();
            AppendConsoleLine("INFO: 服务器 ini 配置已保存。");
        }
        catch (Exception ex)
        {
            ServerIniStatusMessage = $"保存服务器 ini 失败：{ex.Message}";
        }
    }

    private void SaveAndReloadServerIni()
    {
        if (!CanReloadServerOptions)
        {
            ServerIniStatusMessage = "服务器未运行，无法执行 reloadoptions。";
            return;
        }

        SaveServerIni();

        if (!CanReloadServerOptions || CanSaveServerIni)
        {
            return;
        }

        _ = _serverProcessService.SendCommandAsync("reloadoptions");
        ServerIniStatusMessage = "servertest.ini 已保存，并已向服务器发送 reloadoptions。";
        AppendConsoleLine("INFO: 已发送 reloadoptions 以应用服务器配置。");
    }
}
