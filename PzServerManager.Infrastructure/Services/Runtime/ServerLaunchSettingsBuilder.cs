using System.IO;
using System.Text.Json;
using PzServerManager.Core.Models;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class ServerLaunchSettingsBuilder : IServerLaunchSettingsBuilder
{
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public ServerLaunchSettings Build(ServerProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.InstallDirectory))
        {
            throw new InvalidOperationException("服务器安装目录未配置。");
        }

        if (!Directory.Exists(profile.InstallDirectory))
        {
            throw new DirectoryNotFoundException($"未找到服务器安装目录：{profile.InstallDirectory}");
        }

        if (profile.MinMemoryMb <= 0 || profile.MaxMemoryMb <= 0 || profile.MinMemoryMb > profile.MaxMemoryMb)
        {
            throw new InvalidOperationException("JVM 内存参数无效，请检查最小内存和最大内存配置。");
        }

        var manifestPath = Path.Combine(profile.InstallDirectory, "ProjectZomboid64.json");
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException("未找到 ProjectZomboid64.json，无法构建启动参数。", manifestPath);
        }

        var manifest = JsonSerializer.Deserialize<LauncherManifest>(File.ReadAllText(manifestPath), ManifestJsonOptions);
        if (manifest is null)
        {
            throw new InvalidOperationException("ProjectZomboid64.json 解析失败。");
        }

        if (string.IsNullOrWhiteSpace(manifest.MainClass))
        {
            throw new InvalidOperationException("ProjectZomboid64.json 中缺少 mainClass，无法启动服务器。");
        }

        if (manifest.Classpath.Count == 0)
        {
            throw new InvalidOperationException("ProjectZomboid64.json 中缺少 classpath，无法启动服务器。");
        }

        var javaPath = Path.Combine(profile.InstallDirectory, "jre64", "bin", "java.exe");
        if (!File.Exists(javaPath))
        {
            javaPath = Path.Combine(profile.InstallDirectory, "jre", "bin", "java.exe");
        }

        if (!File.Exists(javaPath))
        {
            throw new FileNotFoundException("未找到 java.exe，无法启动服务器。", javaPath);
        }

        var vmArgs = new List<string>();
        foreach (var arg in manifest.VmArgs)
        {
            if (arg.StartsWith("-Xms", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("-Xmx", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            vmArgs.Add(arg);
        }

        vmArgs.Add(GetWindowsGcArg(manifest));
        vmArgs.Add($"-Xms{profile.MinMemoryMb}m");
        vmArgs.Add($"-Xmx{profile.MaxMemoryMb}m");

        var classpathEntries = manifest.Classpath
            .Where(entry => !string.IsNullOrWhiteSpace(entry))
            .Select(entry => ResolveClasspathEntry(profile.InstallDirectory, entry.Trim()))
            .ToList();

        if (classpathEntries.Count == 0)
        {
            throw new InvalidOperationException("启动 classpath 解析结果为空，无法启动服务器。");
        }

        var classpath = string.Join(";", classpathEntries);
        var mainClass = manifest.MainClass.Replace('/', '.');

        var arguments = new List<string>(vmArgs)
        {
            "-cp",
            classpath,
            mainClass,
            "-statistic",
            "0",
            $"-cachedir={profile.CacheDirectory}",
            profile.ServerName
        };

        var displayCommandLine = $"{javaPath} {string.Join(" ", arguments.Select(QuoteIfNeeded))}";

        return new ServerLaunchSettings
        {
            ExecutablePath = javaPath,
            WorkingDirectory = profile.InstallDirectory,
            DisplayCommandLine = displayCommandLine,
            ArgumentList = arguments
        };
    }

    private static string GetWindowsGcArg(LauncherManifest manifest)
    {
        if (manifest.Windows.TryGetValue("10", out var windows10) && windows10.VmArgs.Count > 0)
        {
            return windows10.VmArgs[0];
        }

        if (manifest.Windows.TryGetValue("7", out var windows7) && windows7.VmArgs.Count > 0)
        {
            return windows7.VmArgs[0];
        }

        return "-XX:+UseG1GC";
    }

    private static string ResolveClasspathEntry(string installDirectory, string entry)
    {
        var normalized = entry.Replace('/', Path.DirectorySeparatorChar);
        var directPath = Path.Combine(installDirectory, normalized);
        if (File.Exists(directPath) || Directory.Exists(directPath))
        {
            return normalized;
        }

        var javaRelative = Path.Combine("java", normalized).Replace('\\', Path.DirectorySeparatorChar);
        var javaPath = Path.Combine(installDirectory, javaRelative);
        return File.Exists(javaPath) || Directory.Exists(javaPath)
            ? javaRelative
            : normalized;
    }

    private static string QuoteIfNeeded(string value)
    {
        return value.Contains(' ') ? $"\"{value}\"" : value;
    }

    private sealed class LauncherManifest
    {
        public string MainClass { get; set; } = string.Empty;

        public List<string> Classpath { get; set; } = [];

        public List<string> VmArgs { get; set; } = [];

        public Dictionary<string, LauncherManifestWindows> Windows { get; set; } = [];
    }

    private sealed class LauncherManifestWindows
    {
        public List<string> VmArgs { get; set; } = [];
    }
}
