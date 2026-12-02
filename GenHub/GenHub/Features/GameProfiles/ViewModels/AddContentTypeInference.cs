using GenHub.Core.Constants;
using GenHub.Core.Models.Enums;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// Infers the exact content type of imported files within the category the user picked.
/// </summary>
internal static class AddContentTypeInference
{
    private static readonly char[] NameSeparators = [' ', '-', '_', '.', '(', ')', '[', ']', '{', '}'];

    private static readonly string[] PatchTokens = ["patch", "patches"];

    /// <summary>
    /// Infers the content type of staged files.
    /// </summary>
    /// <param name="category">The category the user picked.</param>
    /// <param name="stagingPath">The directory holding the staged files.</param>
    /// <param name="sourcePath">The path the files were imported from, if known.</param>
    /// <returns>The inferred type, always one of the category's subtypes.</returns>
    public static ContentType Infer(AddContentCategory category, string stagingPath, string? sourcePath)
    {
        var inferred = category.Group switch
        {
            null => ContentType.GameClient,
            ProfileContentGroup.Maps => InferMapType(stagingPath, sourcePath),
            ProfileContentGroup.Addons => InferAddonType(sourcePath),
            ProfileContentGroup.Tools => InferToolType(stagingPath),
            _ => ContentType.Mod,
        };

        return category.ContentTypes.Contains(inferred) ? inferred : category.ContentTypes[0];
    }

    private static ContentType InferMapType(string stagingPath, string? sourcePath)
    {
        var mapNames = EnumerateFiles(stagingPath)
            .Where(file => string.Equals(Path.GetExtension(file), MapManagerConstants.MapFileExtension, StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileNameWithoutExtension)
            .ToList();

        var names = mapNames.Append(GetSourceName(sourcePath));
        if (names.Any(name => SteamWorkshopConstants.MissionKeywords.Any(keyword => name?.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true)))
        {
            return ContentType.Mission;
        }

        return mapNames.Count > 1 ? ContentType.MapPack : ContentType.Map;
    }

    private static ContentType InferAddonType(string? sourcePath)
    {
        var tokens = GetSourceName(sourcePath).Split(NameSeparators, StringSplitOptions.RemoveEmptyEntries);
        return tokens.Any(token => PatchTokens.Contains(token, StringComparer.OrdinalIgnoreCase))
            ? ContentType.Patch
            : ContentType.Addon;
    }

    private static ContentType InferToolType(string stagingPath) =>
        EnumerateFiles(stagingPath).Any(file => GameClientConstants.ValidGameExecutableNames.Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase))
            ? ContentType.Executable
            : ContentType.ModdingTool;

    private static string GetSourceName(string? sourcePath) =>
        string.IsNullOrWhiteSpace(sourcePath)
            ? string.Empty
            : Path.GetFileNameWithoutExtension(sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    private static IEnumerable<string> EnumerateFiles(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        try
        {
            return Directory.GetFiles(directory, "*", SearchOption.AllDirectories);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
