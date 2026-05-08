using PzServerManager.Core.Models.Enums;

namespace PzServerManager.Core.Models;

public sealed class ServerRuntimeSnapshot
{
    public ServerStatus Status { get; set; }

    public int? ProcessId { get; set; }

    public int OnlinePlayerCount { get; set; }

    public string ControlMode { get; set; } = string.Empty;

    public string LastErrorSummary { get; set; } = string.Empty;

    public DateTime? LastBackupAt { get; set; }

    public DateTime? StartedAt { get; set; }

    public DateTime? StoppedAt { get; set; }

    public DateTime? LastExitedAt { get; set; }

    public int? LastExitCode { get; set; }
}
