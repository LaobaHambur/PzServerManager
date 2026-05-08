using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using PzServerManager.Core.Configs;
using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class WorkshopModService : IWorkshopModService
{
    private static readonly Regex WorkshopIdRegex = new(@"(?<id>\d{6,})", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex LibraryPathRegex = new("\"path\"\\s+\"(?<path>[^\"]+)\"", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ModIdDescriptionRegex = new(@"Mod ID\s*:\s*(?<value>[^\r\n<]+)", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex HtmlBreakRegex = new(@"<br\s*/?>", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex HtmlTagRegex = new(@"<[^>]+>", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<IReadOnlyList<WorkshopItemDescriptor>> ImportFromInputAsync(
        string input,
        ServerProfile profile,
        CancellationToken cancellationToken = default)
    {
        var tokens = input
            .Split(['\r', '\n', ';', '；'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(token => !string.IsNullOrWhiteSpace(token))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (tokens.Length == 0)
        {
            return [];
        }

        using var client = CreateHttpClient();
        var results = new List<WorkshopItemDescriptor>();

        foreach (var token in tokens)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var workshopId = ExtractWorkshopId(token);
            if (string.IsNullOrWhiteSpace(workshopId))
            {
                continue;
            }

            var collectionChildren = await TryGetCollectionChildrenAsync(client, workshopId, cancellationToken);
            if (collectionChildren.Count > 0)
            {
                var collectionItems = await GetPublishedFileDetailsAsync(client, collectionChildren, cancellationToken);
                foreach (var item in collectionItems)
                {
                    results.Add(CombineWithLocalResolution(item, "创意工坊合集导入", profile));
                }

                continue;
            }

            var singleItems = await GetPublishedFileDetailsAsync(client, [workshopId], cancellationToken);
            foreach (var item in singleItems)
            {
                results.Add(CombineWithLocalResolution(item, "创意工坊条目导入", profile));
            }
        }

        return results
            .GroupBy(item => item.WorkshopId, StringComparer.OrdinalIgnoreCase)
            .Select(group => MergeGroup(group.ToList()))
            .ToArray();
    }

    public IReadOnlyList<WorkshopItemDescriptor> ScanInstalledItems(ServerProfile profile)
    {
        var results = new List<WorkshopItemDescriptor>();
        foreach (var location in GetWorkshopScanLocations(profile))
        {
            var root = location.RootPath;
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var directory in Directory.GetDirectories(root))
            {
                var workshopId = Path.GetFileName(directory);
                if (!WorkshopIdRegex.IsMatch(workshopId))
                {
                    continue;
                }

                var item = TryParseInstalledItem(directory, workshopId, "本机已下载扫描");
                if (item is not null)
                {
                    results.Add(item);
                }
            }
        }

        return results
            .GroupBy(item => item.WorkshopId, StringComparer.OrdinalIgnoreCase)
            .Select(group => MergeGroup(group.ToList()))
            .ToArray();
    }

    public IReadOnlyList<WorkshopScanLocationInfo> GetScanLocations(ServerProfile profile)
    {
        return GetWorkshopScanLocations(profile);
    }

    public WorkshopItemDescriptor? TryResolveInstalledItem(string workshopId, ServerProfile profile)
    {
        foreach (var location in GetWorkshopScanLocations(profile))
        {
            var root = location.RootPath;
            var directory = Path.Combine(root, workshopId);
            if (!Directory.Exists(directory))
            {
                continue;
            }

            return TryParseInstalledItem(directory, workshopId, "本机已下载解析");
        }

        return null;
    }

    public async Task<IReadOnlyList<WorkshopItemDescriptor>> GetRemoteDetailsAsync(
        IReadOnlyList<string> workshopIds,
        CancellationToken cancellationToken = default)
    {
        if (workshopIds.Count == 0)
        {
            return [];
        }

        using var client = CreateHttpClient();
        var normalizedIds = workshopIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return await GetPublishedFileDetailsAsync(client, normalizedIds, cancellationToken);
    }

    private WorkshopItemDescriptor CombineWithLocalResolution(
        WorkshopItemDescriptor remoteItem,
        string sourceLabel,
        ServerProfile profile)
    {
        var normalizedRemote = new WorkshopItemDescriptor
        {
            WorkshopId = remoteItem.WorkshopId,
            Title = remoteItem.Title,
            Author = remoteItem.Author,
            SourceLabel = sourceLabel,
            IsLocalInstalled = false,
            LocalDirectoryPath = string.Empty,
            ModIds = [],
            RequiredModIds = [],
            LoadAfter = [],
            LoadBefore = [],
            IncompatibleModIds = [],
            PreviewUrl = remoteItem.PreviewUrl,
            MapFolders = [],
            Notes = remoteItem.Notes.ToList()
        };

        var localItem = TryResolveInstalledItem(remoteItem.WorkshopId, profile);
        if (localItem is null)
        {
            normalizedRemote.Notes.Add("本机未找到已下载目录，当前无法自动解析 Mods 和 Map。");
            return normalizedRemote;
        }

        return MergeGroup([normalizedRemote, localItem]);
    }

    private static WorkshopItemDescriptor MergeGroup(List<WorkshopItemDescriptor> items)
    {
        var primary = items[0];
        var category = items.Select(item => item.Category).FirstOrDefault(c => c != ModCategory.Undefined);
        return new WorkshopItemDescriptor
        {
            WorkshopId = primary.WorkshopId,
            Title = items.Select(item => item.Title).FirstOrDefault(title => !string.IsNullOrWhiteSpace(title)) ?? primary.WorkshopId,
            Author = items.Select(item => item.Author).FirstOrDefault(author => !string.IsNullOrWhiteSpace(author)) ?? string.Empty,
            SourceLabel = string.Join(" / ",
                items.Select(item => item.SourceLabel)
                    .Where(label => !string.IsNullOrWhiteSpace(label))
                    .Distinct(StringComparer.OrdinalIgnoreCase)),
            IsLocalInstalled = items.Any(item => item.IsLocalInstalled),
            LocalDirectoryPath = items.Select(item => item.LocalDirectoryPath).FirstOrDefault(path => !string.IsNullOrWhiteSpace(path)) ?? string.Empty,
            ModIds = items.SelectMany(item => item.ModIds).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            RequiredModIds = items.SelectMany(item => item.RequiredModIds).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            LoadAfter = items.SelectMany(item => item.LoadAfter).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            LoadBefore = items.SelectMany(item => item.LoadBefore).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            IncompatibleModIds = items.SelectMany(item => item.IncompatibleModIds).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Category = category,
            PreviewUrl = items.Select(item => item.PreviewUrl).FirstOrDefault(url => !string.IsNullOrWhiteSpace(url)) ?? string.Empty,
            PreviewImagePath = items.Select(item => item.PreviewImagePath).FirstOrDefault(path => !string.IsNullOrWhiteSpace(path)) ?? string.Empty,
            MapFolders = items.SelectMany(item => item.MapFolders).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Notes = items.SelectMany(item => item.Notes).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    private static async Task<List<string>> TryGetCollectionChildrenAsync(
        HttpClient client,
        string workshopId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.steampowered.com/ISteamRemoteStorage/GetCollectionDetails/v1/")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["collectioncount"] = "1",
                ["publishedfileids[0]"] = workshopId
            })
        };

        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!document.RootElement.TryGetProperty("response", out var responseElement) ||
            !responseElement.TryGetProperty("collectiondetails", out var detailsArray) ||
            detailsArray.ValueKind != JsonValueKind.Array ||
            detailsArray.GetArrayLength() == 0)
        {
            return [];
        }

        var detail = detailsArray[0];
        if (!detail.TryGetProperty("children", out var children) || children.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return children.EnumerateArray()
            .Select(child => child.TryGetProperty("publishedfileid", out var idElement) ? idElement.ToString() : string.Empty)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static async Task<List<WorkshopItemDescriptor>> GetPublishedFileDetailsAsync(
        HttpClient client,
        IReadOnlyList<string> workshopIds,
        CancellationToken cancellationToken)
    {
        if (workshopIds.Count == 0)
        {
            return [];
        }

        var formData = new Dictionary<string, string>
        {
            ["itemcount"] = workshopIds.Count.ToString()
        };

        for (var index = 0; index < workshopIds.Count; index++)
        {
            formData[$"publishedfileids[{index}]"] = workshopIds[index];
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/")
        {
            Content = new FormUrlEncodedContent(formData)
        };

        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!document.RootElement.TryGetProperty("response", out var responseElement) ||
            !responseElement.TryGetProperty("publishedfiledetails", out var detailsArray) ||
            detailsArray.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var results = new List<WorkshopItemDescriptor>();
        foreach (var detail in detailsArray.EnumerateArray())
        {
            var workshopId = detail.TryGetProperty("publishedfileid", out var idElement)
                ? idElement.ToString()
                : string.Empty;

            if (string.IsNullOrWhiteSpace(workshopId))
            {
                continue;
            }

            results.Add(new WorkshopItemDescriptor
            {
                WorkshopId = workshopId,
                Title = detail.TryGetProperty("title", out var titleElement)
                    ? titleElement.GetString() ?? workshopId
                    : workshopId,
                Author = detail.TryGetProperty("creator", out var creatorElement)
                    ? creatorElement.ToString()
                    : string.Empty,
                PreviewUrl = detail.TryGetProperty("preview_url", out var previewElement)
                    ? previewElement.GetString() ?? string.Empty
                    : string.Empty,
                ModIds = ExtractModIdsFromDescription(detail),
                Notes = BuildRemoteDescriptionNotes(detail)
            });
        }

        return results;
    }

    private static WorkshopItemDescriptor? TryParseInstalledItem(string directory, string workshopId, string sourceLabel)
    {
        var modIds = new List<string>();
        var modNames = new List<string>();
        var requiredModIds = new List<string>();
        var loadAfter = new List<string>();
        var loadBefore = new List<string>();
        var incompatibleModIds = new List<string>();

        foreach (var modInfoPath in Directory.EnumerateFiles(directory, "mod.info", SearchOption.AllDirectories))
        {
            var metadata = ParseModInfo(modInfoPath);
            if (string.IsNullOrWhiteSpace(metadata.Id))
            {
                continue;
            }

            if (!modIds.Contains(metadata.Id, StringComparer.OrdinalIgnoreCase))
            {
                modIds.Add(metadata.Id);
            }

            if (!string.IsNullOrWhiteSpace(metadata.Name) &&
                !modNames.Contains(metadata.Name, StringComparer.OrdinalIgnoreCase))
            {
                modNames.Add(metadata.Name);
            }

            foreach (var requiredModId in metadata.RequiredModIds)
            {
                if (!requiredModIds.Contains(requiredModId, StringComparer.OrdinalIgnoreCase))
                {
                    requiredModIds.Add(requiredModId);
                }
            }

            foreach (var modId in metadata.LoadAfter)
            {
                if (!loadAfter.Contains(modId, StringComparer.OrdinalIgnoreCase))
                {
                    loadAfter.Add(modId);
                }
            }

            foreach (var modId in metadata.LoadBefore)
            {
                if (!loadBefore.Contains(modId, StringComparer.OrdinalIgnoreCase))
                {
                    loadBefore.Add(modId);
                }
            }

            foreach (var modId in metadata.IncompatibleModIds)
            {
                if (!incompatibleModIds.Contains(modId, StringComparer.OrdinalIgnoreCase))
                {
                    incompatibleModIds.Add(modId);
                }
            }
        }

        var mapFolders = Directory.EnumerateFiles(directory, "map.info", SearchOption.AllDirectories)
            .Select(path => Directory.GetParent(path)?.Name ?? string.Empty)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var notes = new List<string>();
        if (modIds.Count == 0)
        {
            notes.Add("未在已下载目录中找到可用的 mod.info。");
        }

        if (mapFolders.Count == 0)
        {
            notes.Add("未解析到地图目录；如果这是非地图 Mod，可忽略。");
        }

        var previewImagePath = FindLocalPreviewImage(directory);

        return new WorkshopItemDescriptor
        {
            WorkshopId = workshopId,
            Title = modNames.FirstOrDefault() ?? workshopId,
            SourceLabel = sourceLabel,
            IsLocalInstalled = true,
            LocalDirectoryPath = directory,
            ModIds = modIds,
            RequiredModIds = requiredModIds,
            LoadAfter = loadAfter,
            LoadBefore = loadBefore,
            IncompatibleModIds = incompatibleModIds,
            PreviewImagePath = previewImagePath,
            MapFolders = mapFolders,
            Notes = notes
        };
    }

    private static string FindLocalPreviewImage(string directory)
    {
        var candidates = new[] { "preview.png", "preview.jpg", "preview.jpeg", "poster.png", "poster.jpg" };
        foreach (var candidate in candidates)
        {
            var path = Path.Combine(directory, candidate);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return string.Empty;
    }

    private static ParsedModInfo ParseModInfo(string filePath)
    {
        var metadata = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in File.ReadLines(filePath))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
            {
                continue;
            }

            var separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var key = line[..separatorIndex].Trim();
            var value = line[(separatorIndex + 1)..].Trim();
            if (!metadata.TryGetValue(key, out var values))
            {
                values = [];
                metadata[key] = values;
            }

            values.Add(value);
        }

        var parsed = new ParsedModInfo
        {
            Id = GetFirstValue(metadata, "id"),
            Name = GetFirstValue(metadata, "name")
        };

        foreach (var dependencyKey in new[] { "require", "requires", "requiremod", "requiremods", "dependson", "dependencies" })
        {
            if (!metadata.TryGetValue(dependencyKey, out var values))
            {
                continue;
            }

            foreach (var value in values)
            {
                foreach (var requiredModId in value
                             .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                             .Select(NormalizeModId)
                             .Where(item => !string.IsNullOrWhiteSpace(item)))
                {
                    if (!parsed.RequiredModIds.Contains(requiredModId, StringComparer.OrdinalIgnoreCase))
                    {
                        parsed.RequiredModIds.Add(requiredModId);
                    }
                }
            }
        }

        ParseModInfoField(metadata, ["loadafter", "loadafters"], parsed.LoadAfter);
        ParseModInfoField(metadata, ["loadbefore", "loadbefores"], parsed.LoadBefore);
        ParseModInfoField(metadata, ["incompatiblemods", "incompatible"], parsed.IncompatibleModIds);

        return parsed;
    }

    private static string ExtractWorkshopId(string input)
    {
        var match = WorkshopIdRegex.Match(input);
        return match.Success ? match.Groups["id"].Value : string.Empty;
    }

    private static IReadOnlyList<WorkshopScanLocationInfo> GetWorkshopScanLocations(ServerProfile profile)
    {
        var locations = new Dictionary<string, WorkshopScanLocationInfo>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(profile.InstallDirectory))
        {
            AddScanLocation(
                locations,
                Path.Combine(profile.InstallDirectory, "steamapps", "workshop", "content", ProjectConstants.ProjectZomboidAppId),
                "安装目录旁的 content");
            AddScanLocation(
                locations,
                Path.Combine(profile.InstallDirectory, "steamapps", "workshop", "downloads", ProjectConstants.ProjectZomboidAppId),
                "安装目录旁的 downloads");

            var commonDirectory = Directory.GetParent(profile.InstallDirectory);
            if (commonDirectory is not null && commonDirectory.Name.Equals("common", StringComparison.OrdinalIgnoreCase))
            {
                var steamAppsDirectory = commonDirectory.Parent;
                if (steamAppsDirectory is not null)
                {
                    AddScanLocation(
                        locations,
                        Path.Combine(steamAppsDirectory.FullName, "workshop", "content", ProjectConstants.ProjectZomboidAppId),
                        "安装目录回推的 content");
                    AddScanLocation(
                        locations,
                        Path.Combine(steamAppsDirectory.FullName, "workshop", "downloads", ProjectConstants.ProjectZomboidAppId),
                        "安装目录回推的 downloads");
                    AddLibraryFolderLocations(locations, Path.Combine(steamAppsDirectory.FullName, "libraryfolders.vdf"));
                }
            }

            var nestedSteamAppsDirectory = Path.Combine(profile.InstallDirectory, "steamapps");
            AddLibraryFolderLocations(locations, Path.Combine(nestedSteamAppsDirectory, "libraryfolders.vdf"));
        }

        return locations.Values.ToArray();
    }

    private static void AddLibraryFolderLocations(
        IDictionary<string, WorkshopScanLocationInfo> locations,
        string libraryFoldersFilePath)
    {
        if (string.IsNullOrWhiteSpace(libraryFoldersFilePath) || !File.Exists(libraryFoldersFilePath))
        {
            return;
        }

        foreach (var libraryRoot in ParseSteamLibraryRoots(libraryFoldersFilePath))
        {
            AddScanLocation(
                locations,
                Path.Combine(libraryRoot, "steamapps", "workshop", "content", ProjectConstants.ProjectZomboidAppId),
                $"Steam 库 content：{libraryRoot}");
            AddScanLocation(
                locations,
                Path.Combine(libraryRoot, "steamapps", "workshop", "downloads", ProjectConstants.ProjectZomboidAppId),
                $"Steam 库 downloads：{libraryRoot}");
        }
    }

    private static IEnumerable<string> ParseSteamLibraryRoots(string libraryFoldersFilePath)
    {
        foreach (var line in File.ReadLines(libraryFoldersFilePath))
        {
            var match = LibraryPathRegex.Match(line);
            if (!match.Success)
            {
                continue;
            }

            var rawPath = match.Groups["path"].Value.Trim();
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                continue;
            }

            yield return rawPath.Replace("\\\\", "\\", StringComparison.Ordinal);
        }
    }

    private static void AddScanLocation(
        IDictionary<string, WorkshopScanLocationInfo> locations,
        string rootPath,
        string sourceLabel)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return;
        }

        if (locations.ContainsKey(rootPath))
        {
            return;
        }

        var exists = Directory.Exists(rootPath);
        var candidateDirectoryCount = 0;
        if (exists)
        {
            try
            {
                candidateDirectoryCount = Directory.GetDirectories(rootPath)
                    .Count(directory => WorkshopIdRegex.IsMatch(Path.GetFileName(directory)));
            }
            catch
            {
                candidateDirectoryCount = 0;
            }
        }

        locations[rootPath] = new WorkshopScanLocationInfo
        {
            RootPath = rootPath,
            SourceLabel = sourceLabel,
            Exists = exists,
            CandidateDirectoryCount = candidateDirectoryCount
        };
    }

    private static readonly HttpClient SharedHttpClient = new() { Timeout = TimeSpan.FromSeconds(20) };

    private static HttpClient CreateHttpClient()
    {
        return SharedHttpClient;
    }

    private static string GetFirstValue(Dictionary<string, List<string>> metadata, string key)
    {
        return metadata.TryGetValue(key, out var values)
            ? values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty
            : string.Empty;
    }

    private static void ParseModInfoField(Dictionary<string, List<string>> metadata, string[] keys, List<string> target)
    {
        foreach (var key in keys)
        {
            if (!metadata.TryGetValue(key, out var values))
            {
                continue;
            }

            foreach (var value in values)
            {
                foreach (var modId in value
                             .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                             .Select(NormalizeModId)
                             .Where(item => !string.IsNullOrWhiteSpace(item)))
                {
                    if (!target.Contains(modId, StringComparer.OrdinalIgnoreCase))
                    {
                        target.Add(modId);
                    }
                }
            }
        }
    }

    private static string NormalizeModId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        normalized = normalized.Trim('"', '\'');
        normalized = normalized.TrimStart('\\', '/');
        return normalized.Trim();
    }

    private static List<string> ExtractModIdsFromDescription(JsonElement detail)
    {
        if (!detail.TryGetProperty("file_description", out var descriptionElement))
        {
            return [];
        }

        var description = NormalizeWorkshopDescription(descriptionElement.GetString());
        if (string.IsNullOrWhiteSpace(description))
        {
            return [];
        }

        return ModIdDescriptionRegex.Matches(description)
            .Select(match => NormalizeModId(match.Groups["value"].Value))
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<string> BuildRemoteDescriptionNotes(JsonElement detail)
    {
        var modIds = ExtractModIdsFromDescription(detail);
        if (modIds.Count == 0)
        {
            return [];
        }

        return ["已从创意工坊页面说明提取 Mod ID。"];
    }

    private static string NormalizeWorkshopDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return string.Empty;
        }

        var normalized = WebUtility.HtmlDecode(description);
        normalized = HtmlBreakRegex.Replace(normalized, Environment.NewLine);
        normalized = HtmlTagRegex.Replace(normalized, " ");
        return normalized;
    }

    private sealed class ParsedModInfo
    {
        public string Id { get; init; } = string.Empty;

        public string Name { get; init; } = string.Empty;

        public List<string> RequiredModIds { get; } = [];

        public List<string> LoadAfter { get; } = [];

        public List<string> LoadBefore { get; } = [];

        public List<string> IncompatibleModIds { get; } = [];
    }
}
