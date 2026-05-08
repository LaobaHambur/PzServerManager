namespace PzServerManager.Core.Models;

public sealed class SystemResourceSnapshot
{
    public static SystemResourceSnapshot Empty { get; } = new();

    public bool IsAvailable { get; init; }

    public bool HasCpuSample { get; init; }

    public bool HasIoSample { get; init; }

    public string FailureReason { get; init; } = string.Empty;

    public double CpuUsagePercent { get; init; }

    public double MemoryUsagePercent { get; init; }

    public long MemoryUsedBytes { get; init; }

    public long MemoryTotalBytes { get; init; }

    public double IoUsagePercent { get; init; }

    public double IoBytesPerSecond { get; init; }
}
