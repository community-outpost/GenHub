using GenHub.Core.Constants;
using GenHub.Core.Helpers;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameClients;
using GenHub.Core.Models.GameProfile;
using Xunit;

namespace GenHub.Tests.Core.Helpers;

/// <summary>
/// Tests for <see cref="ProfileThemeColorResolver"/>.
/// </summary>
public class ProfileThemeColorResolverTests
{
    private const string Accent = "#10B981";

    /// <summary>
    /// Verifies known publisher brand colors are kept.
    /// </summary>
    /// <param name="brandColor">The brand color.</param>
    [Theory]
    [InlineData(GeneralsOnlineConstants.ThemeColor)]
    [InlineData(SuperHackersConstants.ZeroHourThemeColor)]
    [InlineData(SuperHackersConstants.GeneralsThemeColor)]
    [InlineData(CommunityOutpostConstants.ThemeColor)]
    public void Resolve_BrandColor_KeepsBrandColor(string brandColor)
    {
        Assert.True(ProfileThemeColorResolver.IsBrandColor(brandColor));
        Assert.Equal(brandColor, ProfileThemeColorResolver.Resolve(brandColor, Accent));
    }

    /// <summary>
    /// Verifies brand matching ignores case and surrounding whitespace.
    /// </summary>
    [Fact]
    public void Resolve_BrandColorWithDifferentCase_KeepsBrandColor()
    {
        Assert.Equal("#00a3ff", ProfileThemeColorResolver.Resolve(" #00a3ff ", Accent));
    }

    /// <summary>
    /// Verifies legacy per-profile colors, game defaults, and missing colors follow the accent.
    /// </summary>
    /// <param name="storedColor">The stored profile color.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#ABCDEF")]
    [InlineData(UiConstants.GeneralsThemeColor)]
    [InlineData(UiConstants.ZeroHourThemeColor)]
    [InlineData(ProfileSharingConstants.DefaultThemeColor)]
    public void Resolve_NonBrandColor_UsesAccent(string? storedColor)
    {
        Assert.False(ProfileThemeColorResolver.IsBrandColor(storedColor));
        Assert.Equal(Accent, ProfileThemeColorResolver.Resolve(storedColor, Accent));
    }

    /// <summary>
    /// Verifies a padded SuperHackers color on a Community Outpost profile resolves to the Community Outpost color.
    /// </summary>
    [Fact]
    public void GetBrandColor_PaddedSuperHackersColorOnCommunityOutpostProfile_UsesCommunityOutpostColor()
    {
        var profile = new GameProfile
        {
            ThemeColor = $" {SuperHackersConstants.ZeroHourThemeColor} ",
            GameClient = new GameClient { PublisherType = CommunityOutpostConstants.PublisherType, GameType = GameType.ZeroHour },
        };

        Assert.Equal(CommunityOutpostConstants.ThemeColor, ProfileThemeColorResolver.GetBrandColor(profile));
    }

    /// <summary>
    /// Verifies a branded enabled patch is found after an unbranded one.
    /// </summary>
    [Fact]
    public void GetBrandColor_BrandedPatchAfterUnbrandedPatch_UsesBrandedPatchColor()
    {
        var profile = new GameProfile
        {
            GameClient = new GameClient { Id = "retail-client", GameType = GameType.ZeroHour },
            EnabledContentIds = ["1.0.someauthor.patch.fixes", "1.0.generalsonline.patch.netcode"],
        };

        Assert.Equal(GeneralsOnlineConstants.ThemeColor, ProfileThemeColorResolver.GetBrandColor(profile));
    }

    /// <summary>
    /// Verifies accent lookup by theme identifier and the default fallback.
    /// </summary>
    [Fact]
    public void GetAccentHex_ResolvesThemeOrDefault()
    {
        Assert.Equal(ThemeConstants.EmeraldTheme.PrimaryHex, ProfileThemeColorResolver.GetAccentHex(ThemeConstants.EmeraldTheme.Id));
        Assert.Equal(ThemeConstants.DefaultTheme.PrimaryHex, ProfileThemeColorResolver.GetAccentHex("missing-theme"));
        Assert.Equal(ThemeConstants.DefaultTheme.PrimaryHex, ProfileThemeColorResolver.GetAccentHex((GenHub.Core.Models.Theming.ColorTheme?)null));
    }

    /// <summary>
    /// Verifies no selectable accent collides with a brand color, so accent profiles are never mistaken for branded ones.
    /// </summary>
    [Fact]
    public void AccentThemes_AreNotBrandColors()
    {
        Assert.All(ThemeConstants.AllThemes, theme => Assert.False(ProfileThemeColorResolver.IsBrandColor(theme.PrimaryHex), theme.Id));
    }
}
