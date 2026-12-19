using GenHub.Core.Constants;
using GenHub.Core.Interfaces.Common;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameProfile;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GenHub.Features.GameProfiles.Services;

/// <summary>
/// Service for managing profile resources like icons and covers.
/// </summary>
public class ProfileResourceService(ILogger<ProfileResourceService> logger, ILocalizationService localizationService)
{
    /// <summary>
    /// The built-in Generals icon path.
    /// </summary>
    public const string GeneralsIconPath = IconsPath + "/" + UriConstants.GeneralsProfileIconFilename;

    /// <summary>
    /// The built-in Zero Hour icon path.
    /// </summary>
    public const string ZeroHourIconPath = IconsPath + "/" + UriConstants.ZeroHourProfileIconFilename;

    /// <summary>
    /// The built-in Generals cover path.
    /// </summary>
    public const string GeneralsCoverPath = CoversPath + "/" + UriConstants.GeneralsProfileCoverFilename;

    /// <summary>
    /// The built-in Zero Hour cover path.
    /// </summary>
    public const string ZeroHourCoverPath = CoversPath + "/" + UriConstants.ZeroHourProfileCoverFilename;

    private const string IconsPath = UriConstants.IconsBasePath;
    private const string CoversPath = UriConstants.CoversBasePath;
    private const string GeneralsGameType = nameof(GameType.Generals);
    private const string ZeroHourGameType = nameof(GameType.ZeroHour);
    private const string GeneralsNameKey = "Common.Game.Generals";
    private const string ZeroHourNameKey = "Common.Game.ZeroHour";
    private const string IconFormatKey = "GameProfiles.Resources.IconFormat";
    private const string CoverFormatKey = "GameProfiles.Resources.CoverFormat";

    private readonly object _initLock = new();
    private IReadOnlyList<ProfileResourceItem> _icons = [];
    private IReadOnlyList<ProfileResourceItem> _covers = [];
    private bool _initialized = false;
    private string? _resolvedCultureName;

    /// <summary>
    /// Gets all available icons.
    /// </summary>
    /// <returns>A read-only list of all icons.</returns>
    public IReadOnlyList<ProfileResourceItem> GetAvailableIcons()
    {
        EnsureInitialized();
        return _icons;
    }

    /// <summary>
    /// Gets all available covers.
    /// </summary>
    /// <returns>A read-only list of all covers.</returns>
    public IReadOnlyList<ProfileResourceItem> GetAvailableCovers()
    {
        EnsureInitialized();
        return _covers;
    }

    /// <summary>
    /// Gets icons filtered by game type.
    /// </summary>
    /// <param name="gameType">The game type to filter by.</param>
    /// <returns>A read-only list of icons for the specified game type, or all icons when the game type is not recognized.</returns>
    public IReadOnlyList<ProfileResourceItem> GetIconsForGameType(string? gameType)
    {
        EnsureInitialized();
        return FilterByGameType(_icons, gameType);
    }

    /// <summary>
    /// Gets covers filtered by game type.
    /// </summary>
    /// <param name="gameType">The game type to filter by.</param>
    /// <returns>A read-only list of covers for the specified game type, or all covers when the game type is not recognized.</returns>
    public IReadOnlyList<ProfileResourceItem> GetCoversForGameType(string? gameType)
    {
        EnsureInitialized();
        return FilterByGameType(_covers, gameType);
    }

    /// <summary>
    /// Gets the default icon path for a game type.
    /// </summary>
    /// <param name="gameType">The game type.</param>
    /// <returns>The default icon path for the game type.</returns>
    public string GetDefaultIconPath(string gameType)
    {
        EnsureInitialized();
        var icon = _icons.FirstOrDefault(i => i.GameType == gameType);
        return icon?.Path ?? ZeroHourIconPath;
    }

    /// <summary>
    /// Gets the default cover path for a game type.
    /// </summary>
    /// <param name="gameType">The game type.</param>
    /// <returns>The default cover path for the game type.</returns>
    public string GetDefaultCoverPath(string gameType)
    {
        EnsureInitialized();
        var cover = _covers.FirstOrDefault(c => c.GameType == gameType);
        return cover?.Path ?? ZeroHourCoverPath;
    }

    private static IReadOnlyList<ProfileResourceItem> FilterByGameType(IReadOnlyList<ProfileResourceItem> items, string? gameType)
    {
        var matches = items.Where(i => i.GameType == null || i.GameType == gameType).ToList();
        return matches.Count > 0 ? matches.AsReadOnly() : items;
    }

    private static ProfileResourceItem CreateBuiltInItem(string path, string displayName, string gameType) => new()
    {
        Id = Path.GetFileNameWithoutExtension(path),
        Path = path,
        DisplayName = displayName,
        IsBuiltIn = true,
        GameType = gameType,
    };

    /// <summary>
    /// Ensures resources are initialized (thread-safe), rebuilding display names when the UI culture changed.
    /// Rebuilds publish a new immutable snapshot so readers never observe a partially rebuilt collection.
    /// </summary>
    private void EnsureInitialized()
    {
        var cultureName = localizationService.CurrentCulture.Name;
        if (!_initialized || !string.Equals(_resolvedCultureName, cultureName, StringComparison.Ordinal))
        {
            lock (_initLock)
            {
                cultureName = localizationService.CurrentCulture.Name;
                if (!_initialized || !string.Equals(_resolvedCultureName, cultureName, StringComparison.Ordinal))
                {
                    var (icons, covers) = LoadBuiltInResources();
                    _icons = icons;
                    _covers = covers;
                    _initialized = true;
                    _resolvedCultureName = cultureName;
                    logger.LogInformation(
                        "ProfileResourceService initialized with {IconCount} icons and {CoverCount} covers",
                        icons.Count,
                        covers.Count);
                }
            }
        }
    }

    /// <summary>
    /// Builds the built-in icon and cover for each game.
    /// Display names resolve through localized format keys so pickers localize with the rest of the UI.
    /// Older built-in assets stay bundled so profiles that still reference them keep rendering.
    /// </summary>
    /// <returns>The built-in icons and covers.</returns>
    private (IReadOnlyList<ProfileResourceItem> Icons, IReadOnlyList<ProfileResourceItem> Covers) LoadBuiltInResources()
    {
        var games = new (string GameType, string NameKey, string IconPath, string CoverPath)[]
        {
            (GeneralsGameType, GeneralsNameKey, GeneralsIconPath, GeneralsCoverPath),
            (ZeroHourGameType, ZeroHourNameKey, ZeroHourIconPath, ZeroHourCoverPath),
        };

        var icons = new List<ProfileResourceItem>();
        var covers = new List<ProfileResourceItem>();
        foreach (var (gameType, nameKey, iconPath, coverPath) in games)
        {
            var gameName = localizationService.GetString(nameKey);
            icons.Add(CreateBuiltInItem(iconPath, localizationService.GetString(IconFormatKey, gameName), gameType));
            covers.Add(CreateBuiltInItem(coverPath, localizationService.GetString(CoverFormatKey, gameName), gameType));
        }

        logger.LogDebug(
            "Loaded {IconCount} built-in icons and {CoverCount} built-in covers",
            icons.Count,
            covers.Count);
        return (icons, covers);
    }
}
