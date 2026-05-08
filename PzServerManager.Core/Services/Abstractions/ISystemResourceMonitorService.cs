using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface ISystemResourceMonitorService
{
    SystemResourceSnapshot Capture(ServerRuntimeSnapshot runtimeSnapshot);

    void Reset();
}
