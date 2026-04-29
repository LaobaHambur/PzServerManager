using PzServerManager.App.Models;

namespace PzServerManager.App.Services.Abstractions;

public interface IPlayerDirectoryService
{
    IReadOnlyList<PlayerRecord> GetPlayers(ServerProfile profile);
}
