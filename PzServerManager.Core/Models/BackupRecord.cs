using System.IO;
using PzServerManager.Core.Models.Enums;

namespace PzServerManager.Core.Models;

public sealed class BackupRecord
{
    public required string Name { get; init; }

    public required BackupType Type { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required string SizeText { get; init; }

    public required string Note { get; init; }

    public required string DirectoryPath { get; init; }

    public required string SourceCacheDirectory { get; init; }

    public required string ServerName { get; init; }

    public string ServerDirectoryPath => Path.Combine(DirectoryPath, "Server");

    public string WorldDirectoryPath => Path.Combine(DirectoryPath, "World");

    public string DbDirectoryPath => Path.Combine(DirectoryPath, "db");
}