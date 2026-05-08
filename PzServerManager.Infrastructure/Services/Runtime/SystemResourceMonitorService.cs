using System.Diagnostics;
using System.Runtime.InteropServices;
using PzServerManager.Core.Models;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class SystemResourceMonitorService : ISystemResourceMonitorService
{
    private const double IoReferenceBytesPerSecond = 16d * 1024d * 1024d;
    private readonly object _syncRoot = new();
    private int? _lastProcessId;
    private DateTime _lastSampleTimeUtc;
    private TimeSpan _lastCpuTime;
    private ulong _lastIoTransferBytes;

    public SystemResourceSnapshot Capture(ServerRuntimeSnapshot runtimeSnapshot)
    {
        if (runtimeSnapshot.ProcessId is null or <= 0)
        {
            Reset();
            return new SystemResourceSnapshot
            {
                FailureReason = "服务器未运行，暂无硬件采样。"
            };
        }

        try
        {
            using var process = Process.GetProcessById(runtimeSnapshot.ProcessId.Value);
            if (process.HasExited)
            {
                Reset();
                return new SystemResourceSnapshot
                {
                    FailureReason = "服务器进程已退出，硬件采样不可用。"
                };
            }

            var sampleTimeUtc = DateTime.UtcNow;
            var cpuTime = process.TotalProcessorTime;
            var memoryUsedBytes = process.WorkingSet64;
            var memoryTotalBytes = GetTotalPhysicalMemoryBytes();
            var memoryUsagePercent = memoryTotalBytes <= 0
                ? 0
                : ClampToPercentage(memoryUsedBytes / (double)memoryTotalBytes * 100d);

            var cpuUsagePercent = 0d;
            var ioBytesPerSecond = 0d;
            var hasCpuSample = false;
            var hasIoSample = false;

            lock (_syncRoot)
            {
                if (_lastProcessId == process.Id && _lastSampleTimeUtc != default)
                {
                    var elapsed = sampleTimeUtc - _lastSampleTimeUtc;
                    if (elapsed > TimeSpan.Zero)
                    {
                        var cpuDelta = cpuTime - _lastCpuTime;
                        cpuUsagePercent = ClampToPercentage(
                            cpuDelta.TotalMilliseconds /
                            (elapsed.TotalMilliseconds * Environment.ProcessorCount) * 100d);
                        hasCpuSample = true;

                        if (TryGetProcessIoTransferBytes(process, out var ioTransferBytes) &&
                            ioTransferBytes >= _lastIoTransferBytes)
                        {
                            ioBytesPerSecond = (ioTransferBytes - _lastIoTransferBytes) / elapsed.TotalSeconds;
                            _lastIoTransferBytes = ioTransferBytes;
                            hasIoSample = true;
                        }
                        else
                        {
                            _lastIoTransferBytes = 0;
                        }
                    }
                }
                else
                {
                    if (TryGetProcessIoTransferBytes(process, out var ioTransferBytes))
                    {
                        _lastIoTransferBytes = ioTransferBytes;
                    }
                    else
                    {
                        _lastIoTransferBytes = 0;
                    }
                }

                _lastProcessId = process.Id;
                _lastSampleTimeUtc = sampleTimeUtc;
                _lastCpuTime = cpuTime;
            }

            return new SystemResourceSnapshot
            {
                IsAvailable = true,
                HasCpuSample = hasCpuSample,
                HasIoSample = hasIoSample,
                CpuUsagePercent = cpuUsagePercent,
                MemoryUsagePercent = memoryUsagePercent,
                MemoryUsedBytes = memoryUsedBytes,
                MemoryTotalBytes = memoryTotalBytes,
                IoUsagePercent = !hasIoSample || ioBytesPerSecond <= 0
                    ? 0d
                    : ClampToPercentage(ioBytesPerSecond / IoReferenceBytesPerSecond * 100d),
                IoBytesPerSecond = ioBytesPerSecond
            };
        }
        catch (Exception ex)
        {
            Reset();
            return new SystemResourceSnapshot
            {
                FailureReason = $"资源采样失败：{ex.Message}"
            };
        }
    }

    public void Reset()
    {
        lock (_syncRoot)
        {
            _lastProcessId = null;
            _lastSampleTimeUtc = default;
            _lastCpuTime = TimeSpan.Zero;
            _lastIoTransferBytes = 0;
        }
    }

    private static bool TryGetProcessIoTransferBytes(Process process, out ulong totalTransferBytes)
    {
        totalTransferBytes = 0;

        if (!GetProcessIoCounters(process.Handle, out var counters))
        {
            return false;
        }

        totalTransferBytes = counters.ReadTransferCount + counters.WriteTransferCount;
        return true;
    }

    private static long GetTotalPhysicalMemoryBytes()
    {
        var status = new MemoryStatusEx();
        status.Length = (uint)Marshal.SizeOf<MemoryStatusEx>();
        return GlobalMemoryStatusEx(ref status)
            ? (long)Math.Min(status.TotalPhys, (ulong)long.MaxValue)
            : 0L;
    }

    private static double ClampToPercentage(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return 0d;
        }

        return Math.Max(0d, Math.Min(100d, value));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessIoCounters(IntPtr hProcess, out IoCounters lpIoCounters);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
}
