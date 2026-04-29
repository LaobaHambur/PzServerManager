using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IServerLaunchSettingsBuilder
{
    ServerLaunchSettings Build(ServerProfile profile);
}
