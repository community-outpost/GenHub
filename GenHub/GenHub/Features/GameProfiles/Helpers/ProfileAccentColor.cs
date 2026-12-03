using GenHub.Core.Helpers;
using GenHub.Core.Interfaces.Common;

namespace GenHub.Features.GameProfiles.Helpers;

/// <summary>
/// Provides the live application accent color that non-branded profiles render with.
/// </summary>
public static class ProfileAccentColor
{
    /// <summary>
    /// Gets the hex value of the active accent color, or the default theme accent when no theme service is available.
    /// </summary>
    public static string Current => ProfileThemeColorResolver.GetAccentHex(AppLocator.GetServiceOrDefault<IThemeService>()?.CurrentTheme);
}
