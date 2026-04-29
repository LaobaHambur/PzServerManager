using PzServerManager.App.Models;

namespace PzServerManager.App.Services.Abstractions;

public interface IServerOptionMetadataService
{
    ServerOptionMetadata GetMetadata(ServerIniOptionEntry optionEntry);
}
