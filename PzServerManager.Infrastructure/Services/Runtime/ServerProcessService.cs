using System.Diagnostics;
using System.IO;
using System.Text;
using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class ServerProcessService : IServerProcessService
{
    private readonly object _syncRoot = new();
    private Process? _process;
    private StreamWriter? _inputWriter;
    private ServerRuntimeSnapshot _snapshot = new()
    {
        Status = ServerStatus.Stopped,
        OnlinePlayerCount = 0,
        ControlMode = "本机控制台接管",
        LastErrorSummary = "尚未启动服务器。"
    };

    public event EventHandler<ServerRuntimeSnapshot>? SnapshotChanged;

    public event EventHandler<string>? ConsoleOutputReceived;

    public ServerRuntimeSnapshot GetSnapshot()
    {
        lock (_syncRoot)
        {
            return CloneSnapshot(_snapshot);
        }
    }

    public Task StartAsync(ServerLaunchSettings launchSettings, CancellationToken cancellationToken = default)
    {
        lock (_syncRoot)
        {
            if (_process is not null && !_process.HasExited)
            {
                EmitConsoleLine("WARN: 服务器已经在运行，无需重复启动。");
                return Task.CompletedTask;
            }
        }

        var processStartInfo = new ProcessStartInfo
        {
            FileName = launchSettings.ExecutablePath,
            WorkingDirectory = launchSettings.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (var arg in launchSettings.ArgumentList)
        {
            processStartInfo.ArgumentList.Add(arg);
        }

        var process = new Process
        {
            StartInfo = processStartInfo,
            EnableRaisingEvents = true
        };

        process.OutputDataReceived += (_, args) => HandleOutput(args.Data, false);
        process.ErrorDataReceived += (_, args) => HandleOutput(args.Data, true);
        process.Exited += (_, _) => HandleProcessExited(process.ExitCode);

        UpdateSnapshot(snapshot =>
        {
            snapshot.Status = ServerStatus.Starting;
            snapshot.ProcessId = null;
            snapshot.LastErrorSummary = "正在启动服务器进程。";
            snapshot.StartedAt = DateTime.Now;
            snapshot.LastExitedAt = null;
            snapshot.LastExitCode = null;
        });

        EmitConsoleLine($"INFO: 正在启动服务器：{launchSettings.DisplayCommandLine}");

        if (!process.Start())
        {
            UpdateSnapshot(snapshot =>
            {
                snapshot.Status = ServerStatus.Error;
                snapshot.LastErrorSummary = "服务器进程启动失败。";
                snapshot.LastExitedAt = DateTime.Now;
            });

            EmitConsoleLine("ERROR: 服务器进程启动失败。");
            return Task.CompletedTask;
        }

        lock (_syncRoot)
        {
            _process = process;
            _inputWriter = process.StandardInput;
        }

        UpdateSnapshot(snapshot =>
        {
            snapshot.ProcessId = process.Id;
        });

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        Process? process;

        lock (_syncRoot)
        {
            process = _process;
        }

        if (process is null || process.HasExited)
        {
            EmitConsoleLine("WARN: 当前没有运行中的服务器进程。");
            return;
        }

        UpdateSnapshot(snapshot =>
        {
            snapshot.Status = ServerStatus.Stopping;
            snapshot.LastErrorSummary = "正在发送停服命令。";
        });

        await SendCommandAsync("save", cancellationToken);
        await Task.Delay(500, cancellationToken);
        await SendCommandAsync("quit", cancellationToken);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            await process.WaitForExitAsync(linked.Token);
        }
        catch (OperationCanceledException)
        {
            UpdateSnapshot(snapshot =>
            {
                snapshot.Status = ServerStatus.Error;
                snapshot.LastErrorSummary = "等待服务器停服超时，请检查控制台输出。";
            });

            EmitConsoleLine("ERROR: 等待服务器停服超时，请确认控制台是否仍有阻塞。");
        }
    }

    public async Task RestartAsync(ServerLaunchSettings launchSettings, CancellationToken cancellationToken = default)
    {
        await StopAsync(cancellationToken);

        var snapshot = GetSnapshot();
        if (snapshot.Status == ServerStatus.Stopped || snapshot.Status == ServerStatus.Error)
        {
            await StartAsync(launchSettings, cancellationToken);
        }
    }

    public Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return Task.CompletedTask;
        }

        lock (_syncRoot)
        {
            if (_process is null || _process.HasExited || _inputWriter is null)
            {
                EmitConsoleLine("WARN: 服务器未运行，命令未发送。");
                return Task.CompletedTask;
            }

            _inputWriter.WriteLine(command);
            _inputWriter.Flush();
        }

        EmitConsoleLine($"> {command}");
        return Task.CompletedTask;
    }

    private void HandleOutput(string? line, bool isError)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        EmitConsoleLine(isError ? $"ERR: {line}" : line);

        if (line.Contains("Initialising Server Systems", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("server name is", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Start making backup", StringComparison.OrdinalIgnoreCase))
        {
            UpdateSnapshot(snapshot =>
            {
                snapshot.Status = ServerStatus.Running;
                snapshot.LastErrorSummary = "服务器正在运行。";
            });
        }

        if (line.Contains("ERROR:", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Exception", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("fatal error", StringComparison.OrdinalIgnoreCase))
        {
            UpdateSnapshot(snapshot =>
            {
                snapshot.LastErrorSummary = line;
            });
        }
    }

    private void HandleProcessExited(int exitCode)
    {
        lock (_syncRoot)
        {
            _inputWriter = null;
            _process = null;
        }

        UpdateSnapshot(snapshot =>
        {
            snapshot.Status = exitCode == 0 ? ServerStatus.Stopped : ServerStatus.Error;
            snapshot.ProcessId = null;
            snapshot.OnlinePlayerCount = 0;
            snapshot.LastErrorSummary = exitCode == 0
                ? "服务器已停止。"
                : $"服务器进程异常退出，退出码：{exitCode}";
            snapshot.StoppedAt = DateTime.Now;
            snapshot.LastExitedAt = exitCode == 0 ? null : DateTime.Now;
            snapshot.LastExitCode = exitCode;
        });

        EmitConsoleLine(exitCode == 0
            ? "INFO: 服务器进程已正常退出。"
            : $"ERROR: 服务器进程异常退出，退出码：{exitCode}");
    }

    private void EmitConsoleLine(string line)
    {
        ConsoleOutputReceived?.Invoke(this, $"[{DateTime.Now:HH:mm:ss}] {line}");
    }

    private void UpdateSnapshot(Action<ServerRuntimeSnapshot> updateAction)
    {
        ServerRuntimeSnapshot snapshot;

        lock (_syncRoot)
        {
            updateAction(_snapshot);
            snapshot = CloneSnapshot(_snapshot);
        }

        SnapshotChanged?.Invoke(this, snapshot);
    }

    private static ServerRuntimeSnapshot CloneSnapshot(ServerRuntimeSnapshot source)
    {
        return new ServerRuntimeSnapshot
        {
            Status = source.Status,
            ProcessId = source.ProcessId,
            OnlinePlayerCount = source.OnlinePlayerCount,
            ControlMode = source.ControlMode,
            LastErrorSummary = source.LastErrorSummary,
            LastBackupAt = source.LastBackupAt,
            StartedAt = source.StartedAt,
            StoppedAt = source.StoppedAt,
            LastExitedAt = source.LastExitedAt,
            LastExitCode = source.LastExitCode
        };
    }
}
