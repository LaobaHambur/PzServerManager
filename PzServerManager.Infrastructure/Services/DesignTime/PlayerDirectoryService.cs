using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.DesignTime;

public sealed class PlayerDirectoryService : IPlayerDirectoryService
{
    public IReadOnlyList<PlayerRecord> GetPlayers(ServerProfile profile)
    {
        return
        [
            new PlayerRecord
            {
                UserName = "Alpha",
                IsOnline = true,
                AccessLevel = PlayerAccessLevel.Moderator,
                LastSeenAt = DateTime.Now.AddMinutes(-5),
                Note = "常驻管理员，适合作为提权测试样例"
            },
            new PlayerRecord
            {
                UserName = "Bravo",
                IsOnline = false,
                AccessLevel = PlayerAccessLevel.None,
                LastSeenAt = DateTime.Now.AddHours(-12),
                Note = "最近在线玩家，适合作为封禁与白名单样例"
            }
        ];
    }
}
