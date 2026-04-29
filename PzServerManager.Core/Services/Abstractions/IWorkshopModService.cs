using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IWorkshopModService
{
    Task<IReadOnlyList<WorkshopItemDescriptor>> ImportFromInputAsync(
        string input,
        ServerProfile profile,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WorkshopItemDescriptor>> GetRemoteDetailsAsync(
        IReadOnlyList<string> workshopIds,
        CancellationToken cancellationToken = default);

    IReadOnlyList<WorkshopScanLocationInfo> GetScanLocations(ServerProfile profile);

    IReadOnlyList<WorkshopItemDescriptor> ScanInstalledItems(ServerProfile profile);

    WorkshopItemDescriptor? TryResolveInstalledItem(string workshopId, ServerProfile profile);
}
