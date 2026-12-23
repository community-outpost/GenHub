using GenHub.Core.Constants;
using GenHub.Features.GameProfiles.Services;
using GenHub.Tests.Core.Features.UI;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO;
using System.Linq;
using Xunit;

namespace GenHub.Tests.Core.Features.GameProfiles.Services;

/// <summary>
/// Tests for <see cref="ProfileResourceService"/>.
/// </summary>
public class ProfileResourceServiceTests
{
    private const string Generals = "Generals";
    private const string ZeroHour = "ZeroHour";

    private static readonly string GenHubProjectDirectory = Path.Combine(UiTestPathHelper.FindSolutionDirectory(), "GenHub");

    private readonly ProfileResourceService _service = new(
        NullLogger<ProfileResourceService>.Instance,
        new MarkerLocalizationService());

    /// <summary>
    /// Verifies the icon picker offers exactly one built-in icon per game.
    /// </summary>
    [Fact]
    public void GetAvailableIcons_OffersOneIconPerGame()
    {
        var icons = _service.GetAvailableIcons();

        Assert.Equal(2, icons.Count);
        Assert.Single(icons, i => i.GameType == Generals);
        Assert.Single(icons, i => i.GameType == ZeroHour);
        Assert.All(icons, i => Assert.True(i.IsBuiltIn));
    }

    /// <summary>
    /// Verifies the cover picker offers exactly one built-in cover per game.
    /// </summary>
    [Fact]
    public void GetAvailableCovers_OffersOneCoverPerGame()
    {
        var covers = _service.GetAvailableCovers();

        Assert.Equal(2, covers.Count);
        Assert.Single(covers, c => c.GameType == Generals);
        Assert.Single(covers, c => c.GameType == ZeroHour);
    }

    /// <summary>
    /// Verifies the defaults point at the official Steam icon and library hero for each game.
    /// </summary>
    [Fact]
    public void GetDefaultPaths_PointAtOfficialAssets()
    {
        Assert.Equal($"{UriConstants.IconsBasePath}/{UriConstants.GeneralsProfileIconFilename}", _service.GetDefaultIconPath(Generals));
        Assert.Equal($"{UriConstants.IconsBasePath}/{UriConstants.ZeroHourProfileIconFilename}", _service.GetDefaultIconPath(ZeroHour));
        Assert.Equal($"{UriConstants.CoversBasePath}/{UriConstants.GeneralsProfileCoverFilename}", _service.GetDefaultCoverPath(Generals));
        Assert.Equal($"{UriConstants.CoversBasePath}/{UriConstants.ZeroHourProfileCoverFilename}", _service.GetDefaultCoverPath(ZeroHour));
    }

    /// <summary>
    /// Verifies an unrecognized game type falls back to the Zero Hour defaults.
    /// </summary>
    [Fact]
    public void GetDefaultPaths_UnknownGameType_FallsBackToZeroHour()
    {
        Assert.Equal(ProfileResourceService.ZeroHourIconPath, _service.GetDefaultIconPath("Unknown"));
        Assert.Equal(ProfileResourceService.ZeroHourCoverPath, _service.GetDefaultCoverPath("Unknown"));
    }

    /// <summary>
    /// Verifies per-game filtering returns that game's single icon and cover.
    /// </summary>
    [Fact]
    public void GetForGameType_ReturnsOnlyThatGamesResources()
    {
        Assert.Equal(ProfileResourceService.GeneralsIconPath, Assert.Single(_service.GetIconsForGameType(Generals)).Path);
        Assert.Equal(ProfileResourceService.ZeroHourCoverPath, Assert.Single(_service.GetCoversForGameType(ZeroHour)).Path);
    }

    /// <summary>
    /// Verifies an unrecognized game type still offers every built-in resource instead of an empty picker.
    /// </summary>
    [Fact]
    public void GetForGameType_UnknownGameType_ReturnsAllResources()
    {
        Assert.Equal(2, _service.GetIconsForGameType("Unknown").Count);
        Assert.Equal(2, _service.GetCoversForGameType(null).Count);
    }

    /// <summary>
    /// Verifies display names resolve through the localized game name and format keys.
    /// </summary>
    [Fact]
    public void DisplayNames_AreLocalized()
    {
        var icon = _service.GetIconsForGameType(ZeroHour).Single();

        Assert.Equal(
            MarkerLocalizationService.Marker("GameProfiles.Resources.IconFormat", MarkerLocalizationService.Marker("Common.Game.ZeroHour")),
            icon.DisplayName);
    }

    /// <summary>
    /// Verifies every offered resource is bundled under Assets.
    /// </summary>
    [Fact]
    public void OfferedResources_ExistInAssets()
    {
        var paths = _service.GetAvailableIcons().Concat(_service.GetAvailableCovers()).Select(r => r.Path);

        Assert.All(paths, path => Assert.True(File.Exists(ToAssetFile(path)), path));
    }

    /// <summary>
    /// Verifies assets that existing profiles may still reference remain bundled after the picker was trimmed.
    /// </summary>
    /// <param name="path">A previously offered built-in asset path.</param>
    [Theory]
    [InlineData("/Assets/Icons/generals-icon.png")]
    [InlineData("/Assets/Icons/zerohour-icon.png")]
    [InlineData("/Assets/Icons/generalshub-icon.png")]
    [InlineData("/Assets/Icons/Factions/usa.png")]
    [InlineData("/Assets/Logos/generalsonline-logo.png")]
    [InlineData("/Assets/Logos/thesuperhackers-logo.png")]
    [InlineData("/Assets/Logos/communityoutpost-logo.png")]
    [InlineData("/Assets/Images/zero-hour-logo.png")]
    [InlineData("/Assets/Covers/generals-cover.png")]
    [InlineData("/Assets/Covers/generals-cover-2.png")]
    [InlineData("/Assets/Covers/zerohour-cover.png")]
    [InlineData("/Assets/Covers/usa-cover.jpg")]
    [InlineData("/Assets/Covers/china-cover.jpg")]
    [InlineData("/Assets/Covers/gla-cover.jpg")]
    [InlineData("/Assets/background.jpg")]
    public void LegacyBuiltInAssets_RemainBundled(string path)
    {
        Assert.True(File.Exists(ToAssetFile(path)), path);
    }

    /// <summary>
    /// Verifies the new defaults keep the substrings that publisher reconcilers use to detect a default icon or cover.
    /// </summary>
    [Fact]
    public void ZeroHourDefaults_KeepDefaultAssetMarkers()
    {
        Assert.Contains(UriConstants.ZeroHourIconMarker, _service.GetDefaultIconPath(ZeroHour));
        Assert.Contains(UriConstants.ZeroHourCoverMarker, _service.GetDefaultCoverPath(ZeroHour));
    }

    private static string ToAssetFile(string path) =>
        Path.Combine(GenHubProjectDirectory, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
}
