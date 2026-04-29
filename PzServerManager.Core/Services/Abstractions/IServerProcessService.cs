using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IServerProcessService
{
    event EventHandler<ServerRuntimeSnapshot>? SnapshotChanged;

    event EventHandler<string>? ConsoleOutputReceived;

    ServerRuntimeSnapshot GetSnapshot();

    Task StartAsync(ServerLaunchSettings launchSettings, CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);

    Task RestartAsync(ServerLaunchSettings launchSettings, CancellationToken cancellationToken = default);

    Task SendCommandAsync(string command, CancellationToken cancellationToken = default);
}
