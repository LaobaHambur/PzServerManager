using PzServerManager.App.Models;

namespace PzServerManager.App.Services.Abstractions;

public interface IServerIniService
{
    ServerIniDocument Load(string filePath);

    void Save(ServerIniDocument document);
}
