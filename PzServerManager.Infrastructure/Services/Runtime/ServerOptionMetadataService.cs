using System.Text;
using PzServerManager.Core.Models;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class ServerOptionMetadataService : IServerOptionMetadataService
{
    private static readonly Dictionary<string, ServerOptionMetadata> SpecificMetadata = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PVP"] = new() { DisplayName = "玩家互相伤害", Category = "玩家", Description = "控制服务器是否允许玩家之间互相攻击与击杀。", EditorType = ServerOptionEditorType.Boolean },
        ["PauseEmpty"] = new() { DisplayName = "无人时暂停时间", Category = "时间", Description = "没有玩家在线时是否暂停世界时间流逝。", EditorType = ServerOptionEditorType.Boolean },
        ["GlobalChat"] = new() { DisplayName = "全局聊天", Category = "聊天", Description = "控制服务器是否启用全局聊天频道。", EditorType = ServerOptionEditorType.Boolean },
        ["ChatStreams"] = new() { DisplayName = "聊天频道列表", Category = "聊天", Description = "定义默认可用的聊天频道缩写列表。" },
        ["Open"] = new() { DisplayName = "开放加入", Category = "账号", Description = "允许玩家直接加入，还是必须先有白名单账号。", EditorType = ServerOptionEditorType.Boolean },
        ["ServerWelcomeMessage"] = new() { DisplayName = "服务器欢迎消息", Category = "聊天", Description = "玩家进入服务器后立刻看到的欢迎文本。", EditorType = ServerOptionEditorType.LongText, CardWidth = 560 },
        ["AutoCreateUserInWhiteList"] = new() { DisplayName = "自动加入白名单", Category = "账号", Description = "开放服务器模式下，未知用户名加入时是否自动加入白名单。", EditorType = ServerOptionEditorType.Boolean },
        ["DisplayUserName"] = new() { DisplayName = "显示用户名", Category = "玩家", Description = "是否在游戏中显示玩家用户名。", EditorType = ServerOptionEditorType.Boolean },
        ["ShowFirstAndLastName"] = new() { DisplayName = "显示角色姓名", Category = "玩家", Description = "是否显示角色的名和姓，而不是仅显示用户名。", EditorType = ServerOptionEditorType.Boolean },
        ["SpawnPoint"] = new() { DisplayName = "固定出生点", Category = "出生", Description = "为所有新玩家指定固定的出生坐标。" },
        ["SafetySystem"] = new() { DisplayName = "PVP 安全系统", Category = "玩家", Description = "启用后，玩家需要切换到 PVP 状态才能互相伤害。", EditorType = ServerOptionEditorType.Boolean },
        ["ShowSafety"] = new() { DisplayName = "显示 PVP 标记", Category = "玩家", Description = "是否在玩家头顶显示 PVP 状态标记。", EditorType = ServerOptionEditorType.Boolean },
        ["SpawnItems"] = new() { DisplayName = "新玩家初始物品", Category = "出生", Description = "定义新角色创建时随身携带的物品列表。" },
        ["DefaultPort"] = new() { DisplayName = "默认端口", Category = "网络", Description = "玩家连接服务器使用的主端口。", EditorType = ServerOptionEditorType.Integer },
        ["UDPPort"] = new() { DisplayName = "UDP 端口", Category = "网络", Description = "服务器额外使用的 UDP 端口。", EditorType = ServerOptionEditorType.Integer },
        ["Mods"] = new() { DisplayName = "模组列表", Category = "模组", Description = "填写服务器加载的 Mod ID 列表。" },
        ["Map"] = new() { DisplayName = "地图列表", Category = "地图", Description = "定义服务器加载的地图目录顺序。地图 Mod 通常需要把解析出的地图目录写在这里，而不是创意工坊标题。" },
        ["DoLuaChecksum"] = new() { DisplayName = "Lua 校验", Category = "反作弊", Description = "开启后会校验客户端 Lua 文件，防止文件不一致。", EditorType = ServerOptionEditorType.Boolean },
        ["Public"] = new() { DisplayName = "公开服务器", Category = "公开信息", Description = "决定服务器是否在游戏公共列表中显示。", EditorType = ServerOptionEditorType.Boolean },
        ["PublicName"] = new() { DisplayName = "公开名称", Category = "公开信息", Description = "玩家在公共列表和 Steam 浏览器中看到的服务器名称。" },
        ["PublicDescription"] = new() { DisplayName = "公开描述", Category = "公开信息", Description = "显示在公共服务器浏览器中的描述文本。", EditorType = ServerOptionEditorType.LongText, CardWidth = 560 },
        ["MaxPlayers"] = new() { DisplayName = "最大人数", Category = "网络", Description = "服务器允许同时在线的最大玩家数量。", EditorType = ServerOptionEditorType.Integer },
        ["PingLimit"] = new() { DisplayName = "Ping 限制", Category = "网络", Description = "超过该延迟阈值的玩家会被踢出。", EditorType = ServerOptionEditorType.Integer },
        ["HoursForLootRespawn"] = new() { DisplayName = "战利品刷新小时", Category = "战利品", Description = "控制已被搜索过的容器过多久会重新刷新物资。", EditorType = ServerOptionEditorType.Integer },
        ["NoFire"] = new() { DisplayName = "禁用火焰伤害", Category = "世界", Description = "是否禁用大多数火焰造成的世界伤害。", EditorType = ServerOptionEditorType.Boolean },
        ["AnnounceDeath"] = new() { DisplayName = "广播死亡消息", Category = "聊天", Description = "玩家死亡时是否向全服广播消息。", EditorType = ServerOptionEditorType.Boolean },
        ["SaveWorldEveryMinutes"] = new() { DisplayName = "自动保存间隔", Category = "世界", Description = "按分钟控制世界自动保存频率。", EditorType = ServerOptionEditorType.Integer },
        ["PlayerSafehouse"] = new() { DisplayName = "允许玩家占领安全屋", Category = "安全屋", Description = "是否允许普通玩家申领安全屋。", EditorType = ServerOptionEditorType.Boolean },
        ["AdminSafehouse"] = new() { DisplayName = "仅管理员安全屋", Category = "安全屋", Description = "是否仅允许管理员申领安全屋。", EditorType = ServerOptionEditorType.Boolean },
        ["RCONPort"] = new() { DisplayName = "RCON 端口", Category = "远程管理", Description = "远程控制台使用的网络端口。", EditorType = ServerOptionEditorType.Integer },
        ["RCONPassword"] = new() { DisplayName = "RCON 密码", Category = "远程管理", Description = "远程控制台连接所需密码。", EditorType = ServerOptionEditorType.Password },
        ["Password"] = new() { DisplayName = "加入密码", Category = "账号", Description = "玩家加入服务器时需要输入的服务器密码。", EditorType = ServerOptionEditorType.Password },
        ["WorkshopItems"] = new() { DisplayName = "创意工坊项目", Category = "模组", Description = "服务器自动下载与同步的创意工坊项目 ID 列表。" },
        ["SteamScoreboard"] = new() { DisplayName = "显示 Steam 信息", Category = "Steam", Description = "控制玩家列表中是否显示 Steam 用户名和头像。", EditorType = ServerOptionEditorType.Boolean },
        ["SteamVAC"] = new() { DisplayName = "启用 Steam VAC", Category = "Steam", Description = "是否启用 Steam VAC 反作弊。", EditorType = ServerOptionEditorType.Boolean },
        ["UPnP"] = new() { DisplayName = "自动端口映射", Category = "网络", Description = "尝试通过 UPnP 自动配置路由器端口映射。", EditorType = ServerOptionEditorType.Boolean },
        ["VoiceEnable"] = new() { DisplayName = "启用语音", Category = "语音", Description = "控制服务器是否启用语音聊天。", EditorType = ServerOptionEditorType.Boolean },
        ["VoiceMinDistance"] = new() { DisplayName = "语音最小距离", Category = "语音", Description = "语音最小听见距离。", EditorType = ServerOptionEditorType.Decimal },
        ["VoiceMaxDistance"] = new() { DisplayName = "语音最大距离", Category = "语音", Description = "语音最大听见距离。", EditorType = ServerOptionEditorType.Decimal },
        ["Voice3D"] = new() { DisplayName = "三维语音", Category = "语音", Description = "是否启用方向性三维语音效果。", EditorType = ServerOptionEditorType.Boolean },
        ["LoginQueueEnabled"] = new() { DisplayName = "登录排队", Category = "网络", Description = "服务器繁忙时是否启用登录排队机制。", EditorType = ServerOptionEditorType.Boolean },
        ["LoginQueueConnectTimeout"] = new() { DisplayName = "排队连接超时", Category = "网络", Description = "登录排队连接超时时间，单位为秒。", EditorType = ServerOptionEditorType.Integer },
        ["Faction"] = new() { DisplayName = "启用派系", Category = "派系", Description = "是否允许玩家创建派系。", EditorType = ServerOptionEditorType.Boolean },
        ["FactionDaySurvivedToCreate"] = new() { DisplayName = "创建派系生存天数", Category = "派系", Description = "玩家创建派系前需要生存的天数。", EditorType = ServerOptionEditorType.Integer },
        ["FactionPlayersRequiredForTag"] = new() { DisplayName = "派系标签人数要求", Category = "派系", Description = "派系拥有标签前所需的成员人数。", EditorType = ServerOptionEditorType.Integer },
        ["ClientCommandFilter"] = new() { DisplayName = "客户端命令日志过滤", Category = "日志", Description = "控制哪些客户端命令写入服务器命令日志。" },
        ["ClientActionLogs"] = new() { DisplayName = "客户端行为日志", Category = "日志", Description = "控制哪些客户端行为写入服务器行为日志。" }
    };

    private static readonly Dictionary<string, string> TokenTranslations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["server"] = "服务器",
        ["welcome"] = "欢迎",
        ["message"] = "消息",
        ["auto"] = "自动",
        ["create"] = "创建",
        ["user"] = "用户",
        ["white"] = "白名单",
        ["list"] = "列表",
        ["display"] = "显示",
        ["show"] = "显示",
        ["first"] = "名",
        ["last"] = "姓",
        ["name"] = "名称",
        ["spawn"] = "出生",
        ["point"] = "坐标",
        ["safety"] = "安全",
        ["toggle"] = "切换",
        ["cooldown"] = "冷却",
        ["timer"] = "计时",
        ["items"] = "物品",
        ["default"] = "默认",
        ["port"] = "端口",
        ["udp"] = "UDP",
        ["reset"] = "重置",
        ["map"] = "地图",
        ["public"] = "公开",
        ["description"] = "说明",
        ["max"] = "最大",
        ["players"] = "人数",
        ["player"] = "玩家",
        ["ping"] = "延迟",
        ["limit"] = "限制",
        ["hours"] = "小时",
        ["loot"] = "物资",
        ["respawn"] = "刷新",
        ["construction"] = "建筑",
        ["death"] = "死亡",
        ["minutes"] = "分钟",
        ["page"] = "页",
        ["save"] = "保存",
        ["world"] = "世界",
        ["safehouse"] = "安全屋",
        ["allow"] = "允许",
        ["fire"] = "火焰",
        ["admin"] = "管理员",
        ["only"] = "仅",
        ["destroy"] = "破坏",
        ["rcon"] = "RCON",
        ["password"] = "密码",
        ["discord"] = "Discord",
        ["token"] = "令牌",
        ["channel"] = "频道",
        ["workshop"] = "创意工坊",
        ["steam"] = "Steam",
        ["voice"] = "语音",
        ["distance"] = "距离",
        ["speed"] = "速度",
        ["login"] = "登录",
        ["queue"] = "排队",
        ["connect"] = "连接",
        ["timeout"] = "超时",
        ["respawnwith"] = "重生位置",
        ["fast"] = "快速",
        ["forward"] = "快进",
        ["multiplier"] = "倍率",
        ["disable"] = "禁用",
        ["faction"] = "派系",
        ["radio"] = "无线电",
        ["moderator"] = "版主",
        ["overseer"] = "监督员",
        ["invisible"] = "隐身",
        ["command"] = "命令",
        ["filter"] = "过滤",
        ["action"] = "行为",
        ["logs"] = "日志",
        ["browser"] = "浏览器",
        ["announced"] = "公告",
        ["ip"] = "IP",
        ["open"] = "开放",
        ["global"] = "全局",
        ["chat"] = "聊天",
        ["pvp"] = "PVP",
        ["pause"] = "暂停",
        ["empty"] = "无人",
        ["mods"] = "模组",
        ["checksum"] = "校验",
        ["sleep"] = "睡眠",
        ["needed"] = "需求",
        ["allowed"] = "允许",
        ["scoreboard"] = "计分板",
        ["vac"] = "VAC",
        ["upnp"] = "UPnP"
    };

    public ServerOptionMetadata GetMetadata(ServerIniOptionEntry optionEntry)
    {
        if (SpecificMetadata.TryGetValue(optionEntry.Key, out var specific))
        {
            return specific;
        }

        var displayName = BuildDisplayName(optionEntry.Key);
        var category = InferCategory(optionEntry.Key);
        var description = $"用于配置“{displayName}”这一项服务器设置。";

        return new ServerOptionMetadata
        {
            DisplayName = displayName,
            Category = category,
            Description = description,
            EditorType = InferEditorType(optionEntry),
            CardWidth = InferCardWidth(optionEntry)
        };
    }

    private static ServerOptionEditorType InferEditorType(ServerIniOptionEntry optionEntry)
    {
        var value = optionEntry.Value.Trim();
        var key = optionEntry.Key;

        if (key.Contains("Password", StringComparison.OrdinalIgnoreCase))
        {
            return ServerOptionEditorType.Password;
        }

        if (value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return ServerOptionEditorType.Boolean;
        }

        if (int.TryParse(value, out _))
        {
            return ServerOptionEditorType.Integer;
        }

        if (double.TryParse(value, out _))
        {
            return ServerOptionEditorType.Decimal;
        }

        if (key.Contains("Description", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Message", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("<LINE>", StringComparison.OrdinalIgnoreCase) ||
            value.Length > 120)
        {
            return ServerOptionEditorType.LongText;
        }

        return ServerOptionEditorType.Text;
    }

    private static double InferCardWidth(ServerIniOptionEntry optionEntry)
    {
        var editorType = InferEditorType(optionEntry);
        return editorType switch
        {
            ServerOptionEditorType.LongText => 620,
            ServerOptionEditorType.Password => 420,
            _ => 340
        };
    }

    private static string BuildDisplayName(string key)
    {
        var tokens = SplitTokens(key);
        if (tokens.Count == 0)
        {
            return key;
        }

        var translated = tokens.Select(token =>
            TokenTranslations.TryGetValue(token, out var chinese)
                ? chinese
                : token.ToUpperInvariant() == token
                    ? token
                    : token);

        return string.Join(" ", translated);
    }

    private static string InferCategory(string key)
    {
        if (key.Contains("Port", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Ping", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("LoginQueue", StringComparison.OrdinalIgnoreCase))
        {
            return "网络";
        }

        if (key.Contains("Voice", StringComparison.OrdinalIgnoreCase))
        {
            return "语音";
        }

        if (key.Contains("Safehouse", StringComparison.OrdinalIgnoreCase))
        {
            return "安全屋";
        }

        if (key.Contains("Faction", StringComparison.OrdinalIgnoreCase))
        {
            return "派系";
        }

        if (key.Contains("Workshop", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Mods", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Map", StringComparison.OrdinalIgnoreCase))
        {
            return "模组与地图";
        }

        if (key.Contains("Discord", StringComparison.OrdinalIgnoreCase))
        {
            return "Discord";
        }

        if (key.Contains("Steam", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("RCON", StringComparison.OrdinalIgnoreCase))
        {
            return "平台与远程";
        }

        if (key.Contains("Spawn", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Respawn", StringComparison.OrdinalIgnoreCase))
        {
            return "出生";
        }

        if (key.Contains("PVP", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Player", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Safety", StringComparison.OrdinalIgnoreCase))
        {
            return "玩家";
        }

        if (key.Contains("Loot", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Fire", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("World", StringComparison.OrdinalIgnoreCase))
        {
            return "世界";
        }

        if (key.Contains("Chat", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Message", StringComparison.OrdinalIgnoreCase))
        {
            return "聊天";
        }

        if (key.Contains("Log", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("Command", StringComparison.OrdinalIgnoreCase))
        {
            return "日志";
        }

        return "其他";
    }

    private static List<string> SplitTokens(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return [];
        }

        var buffer = new StringBuilder();
        var tokens = new List<string>();

        foreach (var ch in key)
        {
            if (ch == '_')
            {
                Flush();
                continue;
            }

            if (char.IsUpper(ch) && buffer.Length > 0 && !char.IsUpper(buffer[^1]))
            {
                Flush();
            }

            buffer.Append(char.ToLowerInvariant(ch));
        }

        Flush();
        return tokens;

        void Flush()
        {
            if (buffer.Length == 0)
            {
                return;
            }

            tokens.Add(buffer.ToString());
            buffer.Clear();
        }
    }
}
