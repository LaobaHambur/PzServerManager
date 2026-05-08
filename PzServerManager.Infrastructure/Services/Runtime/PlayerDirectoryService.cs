using System.IO;
using Microsoft.Data.Sqlite;
using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class PlayerDirectoryService : IPlayerDirectoryService
{
    public IReadOnlyList<PlayerRecord> GetPlayers(ServerProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.CacheDirectory) ||
            string.IsNullOrWhiteSpace(profile.ServerName))
        {
            return [];
        }

        var players = new Dictionary<string, PlayerRecord>(StringComparer.OrdinalIgnoreCase);
        LoadWhitelistPlayers(profile, players);
        LoadWorldPlayers(profile, players);

        return players.Values
            .OrderByDescending(player => player.LastSeenAt)
            .ThenBy(player => player.UserName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void LoadWhitelistPlayers(ServerProfile profile, IDictionary<string, PlayerRecord> players)
    {
        var whitelistDatabasePath = Path.Combine(profile.CacheDirectory, "db", $"{profile.ServerName}.db");
        if (!File.Exists(whitelistDatabasePath))
        {
            return;
        }

        try
        {
            using var connection = OpenSqliteConnection(whitelistDatabasePath);
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT username, accesslevel, admin, moderator, banned, lastConnection
                FROM whitelist
                WHERE username IS NOT NULL AND TRIM(username) <> ''
                  AND (world = $world OR world IS NULL OR TRIM(world) = '')
                ORDER BY username COLLATE NOCASE
                """;
            command.Parameters.AddWithValue("$world", profile.ServerName);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var userName = reader.GetString(0).Trim();
                if (string.IsNullOrWhiteSpace(userName))
                {
                    continue;
                }

                var accessLevel = ParseAccessLevel(
                    ReadNullableString(reader, 1),
                    ReadBoolean(reader, 2),
                    ReadBoolean(reader, 3));
                var banned = ReadBoolean(reader, 4);
                var lastSeenAt = ParseNullableDateTime(ReadNullableString(reader, 5));
                var note = banned ? "来自 whitelist，当前为封禁状态" : "来自 whitelist";

                players[userName] = new PlayerRecord
                {
                    UserName = userName,
                    IsOnline = false,
                    AccessLevel = accessLevel,
                    LastSeenAt = lastSeenAt,
                    IsBanned = banned,
                    IsFromWhitelist = true,
                    IsFromWorldSave = false,
                    IsRuntimeDiscovered = false,
                    Note = note
                };
            }
        }
        catch (SqliteException)
        {
        }
    }

    private static void LoadWorldPlayers(ServerProfile profile, IDictionary<string, PlayerRecord> players)
    {
        var playersDatabasePath = Path.Combine(profile.CacheDirectory, "Saves", "Multiplayer", profile.ServerName, "players.db");
        if (!File.Exists(playersDatabasePath))
        {
            return;
        }

        try
        {
            using var connection = OpenSqliteConnection(playersDatabasePath);
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT username, MAX(id)
                FROM networkPlayers
                WHERE username IS NOT NULL AND TRIM(username) <> ''
                  AND (world = $world OR world IS NULL OR TRIM(world) = '')
                GROUP BY username
                ORDER BY MAX(id) DESC
                """;
            command.Parameters.AddWithValue("$world", profile.ServerName);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var userName = reader.GetString(0).Trim();
                if (string.IsNullOrWhiteSpace(userName))
                {
                    continue;
                }

                if (players.TryGetValue(userName, out var existingRecord))
                {
                    players[userName] = new PlayerRecord
                    {
                        UserName = existingRecord.UserName,
                        IsOnline = existingRecord.IsOnline,
                        AccessLevel = existingRecord.AccessLevel,
                        LastSeenAt = existingRecord.LastSeenAt,
                        IsBanned = existingRecord.IsBanned,
                        IsFromWhitelist = existingRecord.IsFromWhitelist,
                        IsFromWorldSave = true,
                        IsRuntimeDiscovered = existingRecord.IsRuntimeDiscovered,
                        Note = existingRecord.Note
                    };
                    continue;
                }

                players[userName] = new PlayerRecord
                {
                    UserName = userName,
                    IsOnline = false,
                    AccessLevel = PlayerAccessLevel.None,
                    LastSeenAt = null,
                    IsBanned = false,
                    IsFromWhitelist = false,
                    IsFromWorldSave = true,
                    IsRuntimeDiscovered = false,
                    Note = "来自 players.db 角色记录"
                };
            }
        }
        catch (SqliteException)
        {
        }
    }

    private static SqliteConnection OpenSqliteConnection(string databasePath)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString());
        connection.Open();
        return connection;
    }

    private static string? ReadNullableString(SqliteDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    private static bool ReadBoolean(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return false;
        }

        var rawValue = reader.GetValue(ordinal);
        return rawValue switch
        {
            bool booleanValue => booleanValue,
            long longValue => longValue != 0,
            int intValue => intValue != 0,
            string stringValue => string.Equals(stringValue, "true", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(stringValue, "1", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static DateTime? ParseNullableDateTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTime.TryParse(value, out var parsedDateTime))
        {
            return parsedDateTime;
        }

        if (long.TryParse(value, out var unixValue))
        {
            if (unixValue > 10_000_000_000)
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(unixValue).LocalDateTime;
            }

            if (unixValue > 0)
            {
                return DateTimeOffset.FromUnixTimeSeconds(unixValue).LocalDateTime;
            }
        }

        return null;
    }

    private static PlayerAccessLevel ParseAccessLevel(string? accessLevel, bool isAdmin, bool isModerator)
    {
        if (!string.IsNullOrWhiteSpace(accessLevel) &&
            Enum.TryParse<PlayerAccessLevel>(accessLevel, true, out var parsedAccessLevel))
        {
            return parsedAccessLevel;
        }

        if (isAdmin)
        {
            return PlayerAccessLevel.Admin;
        }

        if (isModerator)
        {
            return PlayerAccessLevel.Moderator;
        }

        return PlayerAccessLevel.None;
    }
}
