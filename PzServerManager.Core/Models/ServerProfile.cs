namespace PzServerManager.Core.Models;

public sealed class ServerProfile
{
    public string ServerName { get; set; } = string.Empty;

    public string InstallDirectory { get; set; } = string.Empty;

    public string CacheDirectory { get; set; } = string.Empty;

    public int MinMemoryMb { get; set; }

    public int MaxMemoryMb { get; set; }

    public int DefaultPort { get; set; }

    public int UdpPort { get; set; }

    public int MaxPlayers { get; set; }
}