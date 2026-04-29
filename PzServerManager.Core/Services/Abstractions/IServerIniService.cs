using PzServerManager.Core.Models;

namespace PzServerManager.Core.Services.Abstractions;

public interface IServerIniService
{
    ServerIniDocument Load(string filePath);

    void Save(ServerIniDocument document);
}
