using PzServerManager.Core.Models.Enums;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class ModCategoryService : IModCategoryService
{
    private static readonly string[] MapMarkers = ["media/maps/", "map.info"];
    private static readonly string[] VehicleMarkers = ["media/models_X/vehicles/"];
    private static readonly string[] ClothesMarkers = ["media/textures/", "media/models_X/Skinned/"];
    private static readonly string[] UiMarkers = ["media/textures/ui/", "media/ui/"];
    private static readonly string[] TranslationMarkers = ["media/lua/shared/Translate/"];
    private static readonly string[] ResourceMarkers = ["media/scripts/"];
    private static readonly string[] CodeMarkers = ["media/lua/"];
    private static readonly string[] TweaksNameFragments = ["framework", "api", "tweak", "library", "hook", "patch"];

    private const int MaxScanDepth = 3;

    public ModCategory InferCategory(string localDirectoryPath)
    {
        if (string.IsNullOrWhiteSpace(localDirectoryPath) || !Directory.Exists(localDirectoryPath))
        {
            return ModCategory.Undefined;
        }

        var dirName = Path.GetFileName(localDirectoryPath);
        if (TweaksNameFragments.Any(f => dirName.Contains(f, StringComparison.OrdinalIgnoreCase)))
        {
            return ModCategory.Tweaks;
        }

        try
        {
            var enumerationOptions = new EnumerationOptions
            {
                MaxRecursionDepth = MaxScanDepth,
                RecurseSubdirectories = true
            };

            var directories = Directory.GetDirectories(localDirectoryPath, "*", enumerationOptions)
                .Concat([localDirectoryPath])
                .Select(d => d.Replace(localDirectoryPath, string.Empty, StringComparison.OrdinalIgnoreCase)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Replace('\\', '/'))
                .ToList();

            var files = Directory.GetFiles(localDirectoryPath, "*", enumerationOptions)
                .Select(f => f.Replace(localDirectoryPath, string.Empty, StringComparison.OrdinalIgnoreCase)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Replace('\\', '/'))
                .ToList();

            var allPaths = directories.Concat(files).ToList();

            if (ContainsMarker(allPaths, MapMarkers))
            {
                return ModCategory.Map;
            }

            if (ContainsMarker(allPaths, VehicleMarkers))
            {
                return ModCategory.Vehicle;
            }

            if (ContainsMarker(allPaths, TranslationMarkers))
            {
                return ModCategory.Translation;
            }

            if (ContainsMarker(allPaths, UiMarkers))
            {
                return ModCategory.Ui;
            }

            if (ContainsMarker(allPaths, ClothesMarkers) && !ContainsMarker(allPaths, CodeMarkers))
            {
                return ModCategory.Clothes;
            }

            if (ContainsMarker(allPaths, ResourceMarkers))
            {
                return ModCategory.Resource;
            }

            if (ContainsMarker(allPaths, CodeMarkers))
            {
                return ModCategory.Code;
            }
        }
        catch
        {
            return ModCategory.Undefined;
        }

        return ModCategory.Other;
    }

    private static bool ContainsMarker(List<string> paths, string[] markers)
    {
        return paths.Any(path => markers.Any(marker =>
            path.Contains(marker, StringComparison.OrdinalIgnoreCase)));
    }
}
