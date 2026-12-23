using GenHub.Core.Constants;
using GenHub.Core.Extensions;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameProfile;
using GenHub.Core.Models.Theming;

namespace GenHub.Core.Helpers;

/// <summary>
/// Resolves the color a profile renders with. Known publisher clients keep their brand color;
/// every other profile follows the application accent color.
/// </summary>
public static class ProfileThemeColorResolver
{
    private static readonly string[] BrandColors =
    [
        GeneralsOnlineConstants.ThemeColor,
        SuperHackersConstants.ZeroHourThemeColor,
        SuperHackersConstants.GeneralsThemeColor,
        CommunityOutpostConstants.ThemeColor,
    ];

    /// <summary>
    /// Determines whether a stored profile color is a publisher brand color.
    /// </summary>
    /// <param name="color">The stored color.</param>
    /// <returns><see langword="true"/> when the color belongs to a known publisher client.</returns>
    public static bool IsBrandColor(string? color) =>
        !string.IsNullOrWhiteSpace(color) &&
        BrandColors.Any(brand => string.Equals(brand, color.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Gets the accent color hex for a theme, falling back to the default theme.
    /// </summary>
    /// <param name="theme">The active theme, if known.</param>
    /// <returns>The accent color hex.</returns>
    public static string GetAccentHex(ColorTheme? theme) => theme?.PrimaryHex ?? ThemeConstants.DefaultTheme.PrimaryHex;

    /// <summary>
    /// Gets the accent color hex for a theme identifier, falling back to the default theme.
    /// </summary>
    /// <param name="themeId">The theme identifier or display name.</param>
    /// <returns>The accent color hex.</returns>
    public static string GetAccentHex(string? themeId) => GetAccentHex(ThemeConstants.AllThemes.FirstOrDefault(t =>
        string.Equals(t.Id, themeId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t.DisplayName, themeId, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Resolves the color a profile renders with.
    /// </summary>
    /// <param name="storedColor">The color stored on the profile.</param>
    /// <param name="accentHex">The current application accent color.</param>
    /// <returns>The brand color when the stored color is one, otherwise the accent color.</returns>
    public static string Resolve(string? storedColor, string accentHex) =>
        IsBrandColor(storedColor) ? storedColor!.Trim() : accentHex;

    /// <summary>
    /// Resolves the color a profile renders with, using its publisher when the stored color is not a brand color.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <param name="accentHex">The current application accent color.</param>
    /// <returns>The brand color of the profile's publisher, otherwise the accent color.</returns>
    public static string Resolve(GameProfile profile, string accentHex) => GetBrandColor(profile) ?? accentHex;

    /// <summary>
    /// Gets the publisher brand color of a profile.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The brand color, or <see langword="null"/> when the profile follows the accent color.</returns>
    public static string? GetBrandColor(GameProfile profile)
    {
        if (IsBrandColor(profile.ThemeColor))
        {
            var storedColor = profile.ThemeColor!.Trim();
            var isSuperHackersColor =
                string.Equals(storedColor, SuperHackersConstants.ZeroHourThemeColor, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(storedColor, SuperHackersConstants.GeneralsThemeColor, StringComparison.OrdinalIgnoreCase);

            return isSuperHackersColor && profile.IsCommunityOutpostProfile()
                ? CommunityOutpostConstants.ThemeColor
                : storedColor;
        }

        if (profile.IsCommunityOutpostProfile())
        {
            return CommunityOutpostConstants.ThemeColor;
        }

        var client = profile.GameClient;
        var clientColor = GetPublisherColor(client?.PublisherType, client?.GameType) ?? GetManifestPublisherColor(client?.Id, client?.GameType);
        if (client?.IsPublisherClient == true)
        {
            return clientColor;
        }

        return GetEnabledContentColor(profile, ManifestConstants.PatchManifestSegment)
            ?? GetEnabledContentColor(profile, ManifestConstants.GameClientManifestSegment)
            ?? clientColor
            ?? (string.IsNullOrEmpty(client?.PublisherType) &&
                client?.Name?.Contains(GeneralsOnlineConstants.ClientName, StringComparison.OrdinalIgnoreCase) == true
                ? GeneralsOnlineConstants.ThemeColor
                : null);
    }

    private static string? GetEnabledContentColor(GameProfile profile, string manifestSegment) =>
        profile.EnabledContentIds?
            .Where(id => id.Contains(manifestSegment, StringComparison.OrdinalIgnoreCase))
            .Select(id => GetManifestPublisherColor(id, profile.GameClient?.GameType))
            .FirstOrDefault(color => color != null);

    private static string? GetManifestPublisherColor(string? manifestId, GameType? gameType)
    {
        var segments = manifestId?.Split(ManifestConstants.ManifestIdSegmentSeparator);
        return segments?.Length >= ManifestConstants.ManifestStructuredIdMinimumSegments
            ? GetPublisherColor(segments[ManifestConstants.ManifestPublisherSegmentIndex], gameType)
            : null;
    }

    private static string? GetPublisherColor(string? publisher, GameType? gameType) => publisher?.ToLowerInvariant() switch
    {
        PublisherTypeConstants.TheSuperHackers or PublisherTypeConstants.LegacySuperHackers =>
            gameType == GameType.Generals ? SuperHackersConstants.GeneralsThemeColor : SuperHackersConstants.ZeroHourThemeColor,
        PublisherTypeConstants.GeneralsOnline => GeneralsOnlineConstants.ThemeColor,
        CommunityOutpostConstants.PublisherType => CommunityOutpostConstants.ThemeColor,
        _ => null,
    };
}
