using System.Text.RegularExpressions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public static partial class PlayersCommandResponseParser
{
    public static bool TryParse(IReadOnlyList<string> lines, out IReadOnlyList<string> playerNames)
    {
        var normalizedLines = lines
            .Select(NormalizePayload)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();

        if (normalizedLines.Count == 0)
        {
            playerNames = [];
            return false;
        }

        if (normalizedLines.Any(IsNoPlayerResponse))
        {
            playerNames = [];
            return true;
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sawPlayerHeader = false;

        foreach (var line in normalizedLines)
        {
            if (ContainsPlayerHeader(line))
            {
                sawPlayerHeader = true;
                AddQuotedNames(line, names);
                AddInlineNames(line, names);
                continue;
            }

            if (TryExtractListedName(line, out var listedName))
            {
                names.Add(listedName);
                continue;
            }

            AddQuotedNames(line, names);
        }

        playerNames = names
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return sawPlayerHeader || playerNames.Count > 0;
    }

    private static bool ContainsPlayerHeader(string line)
    {
        return line.Contains("players connected", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("list of players", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("connected players", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNoPlayerResponse(string line)
    {
        return line.Contains("no players connected", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("there are no connected players", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("there are no players connected", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("players connected (0)", StringComparison.OrdinalIgnoreCase);
    }

    private static void AddInlineNames(string line, ISet<string> names)
    {
        var colonIndex = line.IndexOf(':');
        if (colonIndex < 0 || colonIndex >= line.Length - 1)
        {
            return;
        }

        var tail = line[(colonIndex + 1)..].Trim();
        if (string.IsNullOrWhiteSpace(tail))
        {
            return;
        }

        foreach (var segment in tail.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = CleanupCandidate(segment);
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                names.Add(candidate);
            }
        }
    }

    private static bool TryExtractListedName(string line, out string name)
    {
        name = string.Empty;

        var match = ListedPlayerRegex().Match(line);
        if (!match.Success)
        {
            return false;
        }

        name = CleanupCandidate(match.Groups["name"].Value);
        return !string.IsNullOrWhiteSpace(name);
    }

    private static void AddQuotedNames(string line, ISet<string> names)
    {
        foreach (Match match in QuotedNameRegex().Matches(line))
        {
            var candidate = CleanupCandidate(match.Groups["name"].Value);
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                names.Add(candidate);
            }
        }
    }

    private static string CleanupCandidate(string candidate)
    {
        var value = candidate.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        value = value.Trim('"', '\'', '-', ' ');

        var bracketIndex = value.IndexOfAny(['(', '[', '{']);
        if (bracketIndex > 0)
        {
            value = value[..bracketIndex].Trim();
        }

        if (value.Contains("steamid", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("ip=", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("x=", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        return value;
    }

    private static string NormalizePayload(string line)
    {
        var payload = line.Trim();

        var timestampSeparator = payload.IndexOf("] ", StringComparison.Ordinal);
        if (payload.StartsWith('[') && timestampSeparator >= 0)
        {
            payload = payload[(timestampSeparator + 2)..].Trim();
        }

        if (payload.StartsWith("> ", StringComparison.Ordinal))
        {
            return string.Empty;
        }

        if (payload.StartsWith("ERR: ", StringComparison.OrdinalIgnoreCase))
        {
            payload = payload[5..].Trim();
        }

        if (payload.Contains("command entered via server console", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var logMarker = payload.LastIndexOf('>');
        if (payload.Contains("LOG", StringComparison.OrdinalIgnoreCase) &&
            logMarker >= 0 &&
            logMarker < payload.Length - 1)
        {
            payload = payload[(logMarker + 1)..].Trim();
        }

        return payload;
    }

    [GeneratedRegex("\"(?<name>[^\"]+)\"", RegexOptions.Compiled)]
    private static partial Regex QuotedNameRegex();

    [GeneratedRegex("^(?:-|\\*|\\d+\\.)\\s*(?<name>.+)$", RegexOptions.Compiled)]
    private static partial Regex ListedPlayerRegex();
}
