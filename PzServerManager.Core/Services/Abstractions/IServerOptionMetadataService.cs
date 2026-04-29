using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IServerOptionMetadataService
{
    ServerOptionMetadata GetMetadata(ServerIniOptionEntry optionEntry);
}
