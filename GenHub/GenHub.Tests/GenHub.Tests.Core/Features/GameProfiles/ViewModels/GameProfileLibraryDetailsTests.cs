using GenHub.Core.Constants;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameClients;
using GenHub.Core.Models.GameProfile;
using GenHub.Features.GameProfiles.ViewModels;
using System.Globalization;

namespace GenHub.Tests.Core.Features.GameProfiles.ViewModels;

/// <summary>
/// Regression tests for read-only library metadata and runtime launch captions.
/// </summary>
public class GameProfileLibraryDetailsTests
{
    /// <summary>
    /// Verifies that refreshing a profile replaces the library's saved data snapshot.
    /// </summary>
    [Fact]
    public void UpdateFromProfile_RefreshesSavedLibraryDetails()
    {
        var original = CreateProfile("Original description", "-window");
        var item = CreateItem(original);
        var refreshed = CreateProfile("Updated description", "-quickstart");
        refreshed.GameClient!.Name = "Updated game name";

        item.UpdateFromProfile(refreshed);

        Assert.Same(refreshed, item.LibraryProfile);
        Assert.Same(original, item.Profile);
        Assert.Equal("Updated game name", item.LibraryGameName);
        Assert.Equal("Updated game name · v1.04", item.LibraryHeaderMetadata);
        Assert.Equal("-quickstart", item.LibraryArguments);
    }

    /// <summary>
    /// Verifies that refreshing a Steam profile applies its saved launch method without resetting runtime state.
    /// </summary>
    [Fact]
    public void UpdateFromProfile_RefreshesSavedSteamLaunchSetting()
    {
        var original = CreateProfile(string.Empty, string.Empty);
        original.UseSteamLaunch = false;
        var item = CreateItem(original);
        item.InstallationType = GameInstallationType.Steam;
        var localLaunch = item.LibraryLaunchMethod;
        item.IsProcessRunning = true;
        var refreshed = CreateProfile(string.Empty, string.Empty);
        refreshed.UseSteamLaunch = true;

        item.UpdateFromProfile(refreshed);

        Assert.True(item.UseSteamLaunch);
        Assert.NotEqual(localLaunch, item.LibraryLaunchMethod);
        Assert.True(item.IsProcessRunning);
    }

    /// <summary>
    /// Verifies that a saved custom description does not replace the generated card summary.
    /// </summary>
    [Fact]
    public void SavedDescription_DoesNotReplaceGeneratedSummary()
    {
        var generated = CreateItem(CreateProfile(string.Empty, string.Empty)).Description;

        var item = CreateItem(CreateProfile("My LAN configuration", string.Empty));

        Assert.False(string.IsNullOrWhiteSpace(generated));
        Assert.Equal(generated, item.Description);
        Assert.DoesNotContain("My LAN configuration", item.Description, StringComparison.Ordinal);

        item.UpdateFromProfile(CreateProfile("Updated description", string.Empty));

        Assert.Equal(generated, item.Description);
    }

    /// <summary>
    /// Verifies that runtime changes notify status and launch mode bindings.
    /// </summary>
    [Fact]
    public void RuntimeStateChanges_RefreshLibraryCaptions()
    {
        var item = CreateItem(CreateProfile(string.Empty, string.Empty));
        var properties = new List<string?>();
        item.PropertyChanged += (_, e) => properties.Add(e.PropertyName);
        var available = item.LibraryLaunchStatus;
        var localLaunch = item.LibraryLaunchMethod;

        item.IsPreparingWorkspace = true;
        var preparing = item.LibraryLaunchStatus;
        item.IsProcessRunning = true;
        var running = item.LibraryLaunchStatus;
        item.UseSteamLaunch = true;

        Assert.NotEqual(available, preparing);
        Assert.NotEqual(preparing, running);
        Assert.NotEqual(localLaunch, item.LibraryLaunchMethod);
        Assert.Equal(2, properties.Count(p => p == nameof(item.LibraryLaunchStatus)));
        Assert.Contains(nameof(item.LibraryLaunchMethod), properties);
    }

    /// <summary>
    /// Verifies that explicitly suppressed versions remain hidden in the library.
    /// </summary>
    [Fact]
    public void LibraryVersion_DoesNotRestoreSuppressedLocalVersion()
    {
        var profile = CreateProfile(string.Empty, string.Empty);
        profile.GameClient!.Id = "schema.1.local.map.local-map";
        profile.GameClient.Version = "1.0";
        var item = CreateItem(profile);

        Assert.Empty(item.GameVersion ?? string.Empty);
        Assert.Empty(item.LibraryVersion);
    }

    /// <summary>
    /// Verifies that the header identifies custom profiles without repeating the default game title.
    /// </summary>
    /// <param name="profileName">The profile title.</param>
    /// <param name="gameName">The underlying game name.</param>
    /// <param name="version">The already formatted display version.</param>
    /// <param name="expected">The compact metadata caption.</param>
    [Theory]
    [InlineData("Zero Hour", "Zero Hour", "v1.04", "v1.04")]
    [InlineData(" zero HOUR ", "Zero Hour", "v1.04", "v1.04")]
    [InlineData("Zero Hour · Community Patch", "Zero Hour", "v1.04", "v1.04")]
    [InlineData("Zero Hour - LAN", "Zero Hour", "v1.04", "v1.04")]
    [InlineData("Zero Hourglass", "Zero Hour", "v1.04", "Zero Hour · v1.04")]
    [InlineData("LAN night", "Zero Hour", "v1.04", "Zero Hour · v1.04")]
    [InlineData("LAN night", "Zero Hour", "", "Zero Hour")]
    [InlineData("Zero Hour", "Zero Hour", "", "")]
    [InlineData("Генералы", "Генералы", "v1.08", "v1.08")]
    public void LibraryHeaderMetadata_ShowsOnlyDistinctInformation(string profileName, string gameName, string version, string expected)
    {
        var profile = CreateProfile(string.Empty, string.Empty);
        profile.Name = profileName;
        profile.GameClient!.Name = gameName;
        var item = CreateItem(profile);
        item.GameVersion = version;

        Assert.Equal(expected, item.LibraryHeaderMetadata);
    }

    /// <summary>
    /// Verifies that renaming a profile and changing its display version refresh the compact header.
    /// </summary>
    [Fact]
    public void LibraryHeaderMetadata_RefreshesAfterRenameAndVersionChange()
    {
        var item = CreateItem(CreateProfile(string.Empty, string.Empty));
        var properties = new List<string?>();
        item.PropertyChanged += (_, e) => properties.Add(e.PropertyName);

        item.Name = "Zero Hour";
        Assert.Equal("v1.04", item.LibraryHeaderMetadata);
        Assert.Contains(nameof(item.LibraryHeaderMetadata), properties);

        properties.Clear();
        item.Name = "LAN night";
        Assert.Equal("Zero Hour · v1.04", item.LibraryHeaderMetadata);
        Assert.Contains(nameof(item.LibraryHeaderMetadata), properties);

        properties.Clear();
        item.GameVersion = "v1.05";
        Assert.Equal("Zero Hour · v1.05", item.LibraryHeaderMetadata);
        Assert.Contains(nameof(item.LibraryHeaderMetadata), properties);
    }

    /// <summary>
    /// Verifies that a never-played profile shows a caption and a launch timestamp replaces it.
    /// </summary>
    [Fact]
    public void LibraryLastPlayed_ShowsNeverUntilLaunchedThenLocalTime()
    {
        var item = CreateItem(CreateProfile(string.Empty, string.Empty));
        var properties = new List<string?>();
        item.PropertyChanged += (_, e) => properties.Add(e.PropertyName);
        var never = item.LibraryLastPlayed;
        var launchedUtc = new DateTime(2026, 11, 28, 15, 30, 0, DateTimeKind.Utc);

        item.LastPlayedAt = launchedUtc;

        Assert.False(string.IsNullOrWhiteSpace(never));
        Assert.Equal(launchedUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), item.LibraryLastPlayed);
        Assert.Contains(nameof(item.LibraryLastPlayed), properties);
    }

    /// <summary>
    /// Verifies that unspecified-kind timestamps loaded from disk are treated as UTC.
    /// </summary>
    [Fact]
    public void LibraryLastPlayed_TreatsUnspecifiedKindAsUtc()
    {
        var profile = CreateProfile(string.Empty, string.Empty);
        profile.LastPlayedAt = new DateTime(2026, 11, 28, 15, 30, 0, DateTimeKind.Unspecified);
        var item = CreateItem(profile);

        var expected = new DateTime(2026, 11, 28, 15, 30, 0, DateTimeKind.Utc).ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        Assert.Equal(expected, item.LibraryLastPlayed);
    }

    /// <summary>
    /// Verifies that the created caption hides when the profile has no creation date.
    /// </summary>
    [Fact]
    public void LibraryCreated_HiddenWithoutCreationDate()
    {
        var profile = CreateProfile(string.Empty, string.Empty);
        profile.CreatedAt = default;
        var item = CreateItem(profile);

        Assert.False(item.HasLibraryCreated);
        Assert.Empty(item.LibraryCreated);

        item.CreatedAt = new DateTime(2026, 1, 2, 3, 4, 0, DateTimeKind.Utc);

        Assert.True(item.HasLibraryCreated);
        Assert.NotEmpty(item.LibraryCreated);
    }

    /// <summary>
    /// Verifies that the enabled content count follows the saved profile snapshot.
    /// </summary>
    [Fact]
    public void LibraryEnabledContentCount_RefreshesFromSavedProfile()
    {
        var original = CreateProfile(string.Empty, string.Empty);
        original.EnabledContentIds = ["a"];
        var item = CreateItem(original);
        var properties = new List<string?>();
        item.PropertyChanged += (_, e) => properties.Add(e.PropertyName);
        var refreshed = CreateProfile(string.Empty, string.Empty);
        refreshed.EnabledContentIds = ["a", "b", "c"];

        Assert.Equal(1, item.LibraryEnabledContentCount);

        item.UpdateFromProfile(refreshed);

        Assert.Equal(3, item.LibraryEnabledContentCount);
        Assert.Contains(nameof(item.LibraryEnabledContentCount), properties);
    }

    /// <summary>
    /// Verifies that the base game installation and game client are not counted as enabled content.
    /// </summary>
    [Fact]
    public void LibraryEnabledContentCount_ExcludesInstallationAndClient()
    {
        var profile = CreateProfile(string.Empty, string.Empty);
        const string installationManifestId = "1.104.steam.gameinstallation.zerohour";
        profile.GameInstallationId = "6f1c2d3e-steam-installation";
        profile.EnabledContentIds = [installationManifestId.ToUpperInvariant(), profile.GameClient!.Id];
        var item = CreateItem(profile);

        Assert.Equal(0, item.LibraryEnabledContentCount);

        var withMod = CreateProfile(string.Empty, string.Empty);
        withMod.GameInstallationId = profile.GameInstallationId;
        withMod.EnabledContentIds = [installationManifestId, withMod.GameClient!.Id, "1.0.community.mappack.maps"];
        item.UpdateFromProfile(withMod);

        Assert.Equal(1, item.LibraryEnabledContentCount);
    }

    private static GameProfile CreateProfile(string description, string arguments)
    {
        return new GameProfile
        {
            Id = "library-details-test",
            Name = "My profile",
            Description = description,
            CommandLineArguments = arguments,
            GameClient = new GameClient
            {
                Id = "1.104.steam.gameclient.zerohour",
                Name = "Zero Hour",
                Version = "1.04",
                GameType = GameType.ZeroHour,
                PublisherType = PublisherTypeConstants.Steam,
            },
        };
    }

    private static GameProfileItemViewModel CreateItem(GameProfile profile)
    {
        return new GameProfileItemViewModel(profile.Id, profile, UriConstants.ZeroHourIconUri, string.Empty);
    }
}
