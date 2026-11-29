using GenHub.Core.Constants;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Infrastructure.Converters;
using System;
using System.Globalization;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// Read-only profile metadata for the library detail pane.
/// </summary>
public partial class GameProfileItemViewModel
{
    /// <summary>
    /// Gets the game name without replacing the user's profile name.
    /// </summary>
    public string LibraryGameName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(LibraryProfile.GameClient?.Name))
            {
                return LibraryProfile.GameClient.Name;
            }

            if (!string.IsNullOrWhiteSpace(SourceTypeName))
            {
                return SourceTypeName;
            }

            return GetLibraryText("GameProfiles.Library.UnknownGame", "Game profile");
        }
    }

    /// <summary>
    /// Gets the display version, retaining intentional suppression of local/default versions.
    /// </summary>
    public string LibraryVersion => GameVersion ?? Version;

    /// <summary>
    /// Gets one metadata line, omitting the game name when the profile title already supplies it.
    /// </summary>
    public string LibraryHeaderMetadata
    {
        get
        {
            var gameName = LibraryGameName.Trim();
            var version = LibraryVersion.Trim();
            var profileName = Name?.Trim() ?? string.Empty;
            if (TitleIdentifiesGame(profileName, gameName))
            {
                return version;
            }

            if (string.IsNullOrEmpty(version))
            {
                return gameName;
            }

            return string.Concat(gameName, GameProfileLibraryConstants.MetadataSeparator, version);
        }
    }

    /// <summary>
    /// Gets the current process/preparation state without claiming file validation.
    /// </summary>
    public string LibraryLaunchStatus
    {
        get
        {
            if (IsProcessRunning)
            {
                return GetLibraryText("GameProfiles.Library.Running", "Running");
            }

            if (IsPreparingWorkspace)
            {
                return GetLibraryText("GameProfiles.Library.Preparing", "Preparing workspace…");
            }

            return GetLibraryText("GameProfiles.Library.LaunchAvailable", "Available to launch");
        }
    }

    /// <summary>
    /// Gets the effective launch mode shown beside the launch action.
    /// </summary>
    public string LibraryLaunchMethod => UseSteamLaunch
        ? GetLibraryText("GameProfiles.Library.SteamLaunch", "Launch through Steam")
        : GetLibraryText("GameProfiles.Library.LocalLaunch", "Local launch");

    /// <summary>
    /// Gets the local date the profile was last launched, or an empty string when it was never played.
    /// </summary>
    public string LibraryLastPlayed => LastPlayedAt is { } lastPlayed
        ? FormatLastPlayed(lastPlayed, TimeZoneInfo.Local, CultureInfo.CurrentCulture)
        : string.Empty;

    /// <summary>
    /// Gets a value indicating whether the profile has been played.
    /// </summary>
    public bool HasLibraryLastPlayed => LastPlayedAt.HasValue;

    /// <summary>
    /// Gets the latest saved profile snapshot behind the library captions.
    /// </summary>
    internal IGameProfile LibraryProfile => _libraryProfile ?? Profile;

    /// <summary>
    /// Formats a last played timestamp as a short date in the given time zone, treating unspecified kinds as UTC.
    /// </summary>
    /// <param name="timestamp">The saved last played timestamp.</param>
    /// <param name="timeZone">The time zone to show the date in.</param>
    /// <param name="culture">The culture that formats the date.</param>
    /// <returns>The short date string.</returns>
    internal static string FormatLastPlayed(DateTime timestamp, TimeZoneInfo timeZone, CultureInfo culture)
    {
        var utc = timestamp.Kind == DateTimeKind.Local
            ? timestamp.ToUniversalTime()
            : DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone).ToString("d", culture);
    }

    /// <summary>
    /// Refreshes captions when saved profile data or application language changes.
    /// </summary>
    internal void NotifyLibraryPropertiesChanged()
    {
        NotifyLibraryCaptionsChanged();
        OnPropertyChanged(nameof(LibraryVersion));
        OnPropertyChanged(nameof(LibraryProfile));
    }

    /// <summary>
    /// Refreshes localized captions without signaling a saved profile change.
    /// </summary>
    internal void NotifyLibraryCaptionsChanged()
    {
        OnPropertyChanged(nameof(LibraryGameName));
        OnPropertyChanged(nameof(LibraryHeaderMetadata));
        OnPropertyChanged(nameof(LibraryLaunchStatus));
        OnPropertyChanged(nameof(LibraryLaunchMethod));
    }

    private static bool TitleIdentifiesGame(string profileName, string gameName)
    {
        if (!profileName.StartsWith(gameName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return profileName.Length == gameName.Length || !char.IsLetterOrDigit(profileName[gameName.Length]);
    }

    private static string GetLibraryText(string key, string fallback)
    {
        return LocalizationConverterHelper.GetLocalizedOrDefault(
            LocalizationConverterHelper.ResolveLocalizationService(),
            key,
            fallback);
    }
}
