using PzServerManager.Core.Models.Enums;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private void RefreshPlayers()
    {
        if (!CanManagePlayers)
        {
            PlayerStatusMessage = "服务器未运行，无法刷新在线玩家。";
            AppendPlayerActionLog("警告", "玩家列表", "服务器未运行，无法刷新在线玩家。");
            return;
        }

        SendConsoleCommand("players");
        PlayerStatusMessage = "正在刷新在线玩家列表...";
        AppendPlayerActionLog("信息", "玩家列表", "已发送 players 命令，等待服务器返回在线玩家。");
    }

    private void ApplySelectedPlayerAccessLevel()
    {
        if (SelectedPlayer is null || SelectedPlayerAccessLevel is null)
        {
            PlayerStatusMessage = "请先选择玩家和目标权限。";
            return;
        }

        var command = $"setaccesslevel {QuoteArgument(SelectedPlayer.UserName)} {QuoteArgument(SelectedPlayerAccessLevel.CommandValue)}";
        _ = _serverProcessService.SendCommandAsync(command);

        SelectedPlayer.AccessLevel = SelectedPlayerAccessLevel.Level;
        PlayerStatusMessage = $"已向服务器发送提权命令：{SelectedPlayer.UserName} -> {SelectedPlayerAccessLevel.DisplayName}";
        OnPropertyChanged(nameof(SelectedPlayerSummary));
        AppendPlayerActionLog("信息", "权限", $"{SelectedPlayer.UserName} -> {SelectedPlayerAccessLevel.DisplayName}");
        AppendConsoleLine($"INFO: 已发送玩家提权命令，目标玩家：{SelectedPlayer.UserName}，权限：{SelectedPlayerAccessLevel.DisplayName}");
    }

    private void GiveItemToSelectedPlayer()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        var itemScript = PlayerItemScript.Trim();
        if (string.IsNullOrWhiteSpace(itemScript))
        {
            PlayerStatusMessage = "请输入要发放的物资脚本名，例如 Base.Axe。";
            return;
        }

        if (!int.TryParse(PlayerItemCountInput.Trim(), out var count) || count <= 0)
        {
            PlayerStatusMessage = "物资数量必须是大于 0 的整数。";
            return;
        }

        var command = $"additem {QuoteArgument(SelectedPlayer.UserName)} {itemScript} {count}";
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已向玩家 {SelectedPlayer.UserName} 发放物资：{itemScript} x{count}";
        AppendPlayerActionLog("信息", "物资", $"{SelectedPlayer.UserName} <- {itemScript} x{count}");
        AppendConsoleLine($"INFO: 已发送发物资命令，目标玩家：{SelectedPlayer.UserName}，物资：{itemScript}，数量：{count}");
    }

    private void GiveXpToSelectedPlayer()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        if (SelectedPlayerSkill is null)
        {
            PlayerStatusMessage = "请选择要发放经验的技能。";
            return;
        }

        if (!int.TryParse(PlayerXpAmountInput.Trim(), out var xpAmount) || xpAmount <= 0)
        {
            PlayerStatusMessage = "经验值必须是大于 0 的整数。";
            return;
        }

        var command = $"addxp {QuoteArgument(SelectedPlayer.UserName)} {SelectedPlayerSkill.CommandName}={xpAmount}";
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已向玩家 {SelectedPlayer.UserName} 发放技能经验：{SelectedPlayerSkill.DisplayName} +{xpAmount}";
        AppendPlayerActionLog("信息", "经验", $"{SelectedPlayer.UserName} <- {SelectedPlayerSkill.DisplayName} +{xpAmount}");
        AppendConsoleLine($"INFO: 已发送技能经验命令，目标玩家：{SelectedPlayer.UserName}，技能：{SelectedPlayerSkill.CommandName}，经验：{xpAmount}");
    }

    private void KickSelectedPlayer()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        var message = string.IsNullOrWhiteSpace(PlayerKickReasonInput)
            ? $"确认要踢出玩家 {SelectedPlayer.UserName} 吗？"
            : $"确认要踢出玩家 {SelectedPlayer.UserName} 吗？\n原因：{PlayerKickReasonInput.Trim()}";

        if (!ConfirmAction("踢出玩家", message))
        {
            return;
        }

        var command = BuildKickCommand(SelectedPlayer.UserName, PlayerKickReasonInput);
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已发送踢出命令：{SelectedPlayer.UserName}";
        AppendPlayerActionLog("警告", "踢出", BuildPlayerActionSummary(SelectedPlayer.UserName, PlayerKickReasonInput));
        AppendConsoleLine($"INFO: 已发送踢出命令，目标玩家：{SelectedPlayer.UserName}");
    }

    private void BanSelectedPlayer()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        var message = string.IsNullOrWhiteSpace(PlayerBanReasonInput)
            ? $"确认要封禁玩家 {SelectedPlayer.UserName} 吗？"
            : $"确认要封禁玩家 {SelectedPlayer.UserName} 吗？\n原因：{PlayerBanReasonInput.Trim()}";

        if (!ConfirmAction("封禁玩家", message))
        {
            return;
        }

        var command = BuildBanCommand(SelectedPlayer.UserName, PlayerBanReasonInput);
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已发送封禁命令：{SelectedPlayer.UserName}";
        AppendPlayerActionLog("警告", "封禁", BuildPlayerActionSummary(SelectedPlayer.UserName, PlayerBanReasonInput));
        AppendConsoleLine($"INFO: 已发送封禁命令，目标玩家：{SelectedPlayer.UserName}");
    }

    private void ApplyPlayerXpPreset(object? parameter)
    {
        if (parameter is null)
        {
            return;
        }

        var presetText = parameter.ToString();
        if (string.IsNullOrWhiteSpace(presetText))
        {
            return;
        }

        PlayerXpAmountInput = presetText;
    }

    private void KickPlayerCommandExecute(object? parameter)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        SelectedPlayer = player;
        KickSelectedPlayer();
    }

    private void BanPlayerCommandExecute(object? parameter)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        SelectedPlayer = player;
        BanSelectedPlayer();
    }

    private void FillPlayerNameIntoConsole(object? parameter)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            return;
        }

        ConsoleCommandText = QuoteArgument(player.UserName);
        PlayerStatusMessage = $"已将玩家名填充到控制台命令输入框：{player.UserName}";
    }

    private void SetPlayerAccessLevel(object? parameter, PlayerAccessLevel accessLevel)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            return;
        }

        var option = PlayerAccessLevelOptions.FirstOrDefault(item => item.Level == accessLevel);
        if (option is null)
        {
            return;
        }

        SelectedPlayer = player;
        SelectedPlayerAccessLevel = option;
        ApplySelectedPlayerAccessLevel();
    }

    private void TeleportToPlayer(object? parameter)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        SelectedPlayer = player;
        var command = $"teleport {QuoteArgument(player.UserName)}";
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已发送传送到玩家命令：{player.UserName}";
        AppendPlayerActionLog("信息", "传送", $"传送到玩家：{player.UserName}");
        AppendConsoleLine($"INFO: 已发送传送命令，目标玩家：{player.UserName}");
    }

    private void TeleportSelectedPlayerToTarget()
    {
        if (SelectedPlayer is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        var targetPlayer = Players.FirstOrDefault(player =>
            player.IsOnline &&
            !player.UserName.Equals(SelectedPlayer.UserName, StringComparison.OrdinalIgnoreCase));
        if (targetPlayer is null)
        {
            PlayerStatusMessage = "没有可作为目标的其他在线玩家。";
            return;
        }

        var command = $"teleport {QuoteArgument(SelectedPlayer.UserName)} {QuoteArgument(targetPlayer.UserName)}";
        _ = _serverProcessService.SendCommandAsync(command);

        PlayerStatusMessage = $"已发送传送玩家命令：{SelectedPlayer.UserName} -> {targetPlayer.UserName}";
        AppendPlayerActionLog("信息", "传送", $"{SelectedPlayer.UserName} -> {targetPlayer.UserName}");
        AppendConsoleLine($"INFO: 已发送传送玩家命令：{SelectedPlayer.UserName} -> {targetPlayer.UserName}");
    }

    private void VoiceBanPlayer(object? parameter, bool isBanned)
    {
        var player = ResolveTargetPlayer(parameter);
        if (player is null)
        {
            PlayerStatusMessage = "请先选择一个玩家。";
            return;
        }

        SelectedPlayer = player;
        var command = $"voiceban {QuoteArgument(player.UserName)} {(isBanned ? "-true" : "-false")}";
        _ = _serverProcessService.SendCommandAsync(command);

        var actionText = isBanned ? "语音封禁" : "解除语音封禁";
        PlayerStatusMessage = $"已发送{actionText}命令：{player.UserName}";
        AppendPlayerActionLog("警告", "语音", $"{actionText}：{player.UserName}");
        AppendConsoleLine($"INFO: 已发送{actionText}命令，目标玩家：{player.UserName}");
    }
}
