using System.Collections.ObjectModel;

namespace PzServerManager.Core.Models;

public sealed class QuickCommandParameterInput
{
    public QuickCommandParameterInput(
        string name,
        IEnumerable<string>? suggestedValues = null,
        string defaultValue = "")
    {
        Name = name;
        SuggestedValues = new ObservableCollection<string>(suggestedValues ?? []);
        Value = defaultValue;
    }

    public string Name { get; }

    public string Value { get; set; } = string.Empty;

    public ObservableCollection<string> SuggestedValues { get; }

    public string DisplayName => Name.ToLowerInvariant() switch
    {
        "player" => "玩家名",
        "target" => "目标玩家",
        "user" => "玩家名",
        "username" => "玩家名",
        "item" => "物品代码",
        "count" => "数量",
        "message" => "消息内容",
        "reason" => "原因",
        "skill" => "技能名",
        "xp" => "经验值",
        "x" => "X 坐标",
        "y" => "Y 坐标",
        "z" => "Z 坐标",
        "duration" => "持续时间",
        "intensity" => "强度",
        _ => $"参数 {Name}"
    };

    public string Hint => Name.ToLowerInvariant() switch
    {
        "player" => "可从在线玩家中选择，也可以手动输入。",
        "target" => "用于传送等命令中的目标玩家，可从在线玩家中选择。",
        "user" => "可从在线玩家中选择，也可以手动输入。",
        "username" => "可从在线玩家中选择，也可以手动输入。",
        "item" => "例如 Base.Axe、Base.WaterBottleFull。",
        "count" => "请输入整数。",
        "message" => "广播或服务器消息内容。",
        "reason" => "踢出、封禁等操作的原因。",
        "skill" => "例如 Electricity、Mechanics、Aiming。",
        "xp" => "请输入要增加的技能经验值。",
        "x" or "y" or "z" => "请输入地图坐标数字。",
        "duration" => "请输入游戏内小时数或命令要求的持续值。",
        "intensity" => "请输入命令要求的强度值。",
        _ => "该值会直接替换到命令模板中。"
    };
}