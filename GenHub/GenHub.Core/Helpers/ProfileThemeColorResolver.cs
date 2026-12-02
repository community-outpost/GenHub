using GenHub.Core.Constants;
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
}
