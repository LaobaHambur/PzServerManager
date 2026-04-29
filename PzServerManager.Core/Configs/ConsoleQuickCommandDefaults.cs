using PzServerManager.Core.Models;

namespace PzServerManager.Core.Configs;

public static class ConsoleQuickCommandDefaults
{
    public static List<ConsoleQuickCommand> Create()
    {
        return
        [
            new ConsoleQuickCommand { DisplayName = "刷新玩家", CommandText = "players" },
            new ConsoleQuickCommand { DisplayName = "保存世界", CommandText = "save" },
            new ConsoleQuickCommand { DisplayName = "安全退出", CommandText = "quit" },
            new ConsoleQuickCommand { DisplayName = "广播消息", CommandText = "servermsg \"{message}\"" },
            new ConsoleQuickCommand { DisplayName = "发放物品", CommandText = "additem \"{player}\" \"{item}\" {count}" },
            new ConsoleQuickCommand { DisplayName = "踢出玩家", CommandText = "kickuser \"{player}\" -r \"{reason}\"" },
            new ConsoleQuickCommand { DisplayName = "重载配置", CommandText = "reloadoptions" },
            new ConsoleQuickCommand { DisplayName = "显示配置", CommandText = "showoptions" }
        ];
    }
}
