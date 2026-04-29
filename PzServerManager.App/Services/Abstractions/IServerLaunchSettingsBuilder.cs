using PzServerManager.App.Models;

namespace PzServerManager.App.Services.Abstractions;

public interface IServerLaunchSettingsBuilder
{
    ServerLaunchSettings Build(ServerProfile profile);
}
