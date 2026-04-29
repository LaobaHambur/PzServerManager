using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IPlayerDirectoryService
{
    IReadOnlyList<PlayerRecord> GetPlayers(ServerProfile profile);
}
