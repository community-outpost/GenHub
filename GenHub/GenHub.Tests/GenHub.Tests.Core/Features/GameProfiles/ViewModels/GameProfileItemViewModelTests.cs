using CommunityToolkit.Mvvm.Messaging;
using GenHub.Core.Constants;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Messages;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameInstallations;
using GenHub.Features.GameProfiles.ViewModels;
using Moq;

namespace GenHub.Tests.Core.Features.GameProfiles.ViewModels;

/// <summary>
/// Tests for <see cref="GameProfileItemViewModel"/>.
/// </summary>
public class GameProfileItemViewModelTests
{
    /// <summary>
    /// Verifies construction of <see cref="GameProfileItemViewModel"/>.
    /// </summary>
    [Fact]
    public void CanConstruct()
    {
        var mockProfile = new Mock<IGameProfile>();
        mockProfile.SetupGet(p => p.Version).Returns("1.0");
        mockProfile.SetupGet(p => p.ExecutablePath).Returns("C:/fake/path.exe");
        var vm = new GameProfileItemViewModel("test-profile-id", mockProfile.Object, "icon.png", "cover.jpg");
        Assert.NotNull(vm);
        Assert.Equal("test-profile-id", vm.ProfileId);
    }

    /// <summary>
    /// Verifies that version display is suppressed for local content even if GameClient has a version.
    /// </summary>
    [Fact]
    public void Construction_WithLocalContent_SuppressVersionDisplay()
    {
        // Arrange
        var gameClient = new GenHub.Core.Models.GameClients.GameClient
        {
            Id = "schema.1.local.map.some-map", // local publisher in ID
            Version = "1.0", // Has a version that should be suppressed
            Name = "Local Map",
        };

        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-local",
            Name = "Test Local Profile",
            GameClient = gameClient,
        };

        // Act
        var vm = new GameProfileItemViewModel("test-profile-local", profile, null!, null!);

        // Assert
        Assert.Equal("Local", vm.Publisher); // Extracted from "local" segment
        Assert.Empty(vm.GameVersion ?? string.Empty); // Suppressed
    }

    /// <summary>
    /// Verifies that the copy profile command calls the copy action when executed.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task CopyProfileCommand_CallsCopyActionAsync()
    {
        // Arrange
        var mockProfile = new Mock<IGameProfile>();
        mockProfile.SetupGet(p => p.Version).Returns("1.0");
        mockProfile.SetupGet(p => p.ExecutablePath).Returns("C:/fake/path.exe");

        var vm = new GameProfileItemViewModel("test-profile-id", mockProfile.Object, "icon.png", "cover.jpg");

        GameProfileItemViewModel? passedVm = null;
        vm.CopyProfileAction = viewModel =>
        {
            passedVm = viewModel;
            return Task.CompletedTask;
        };

        // Act
        await vm.CopyProfileCommand.ExecuteAsync(null);

        // Assert
        Assert.NotNull(passedVm);
        Assert.Same(vm, passedVm);
    }

    /// <summary>
    /// Verifies that the copy profile command can be executed when copy action is set.
    /// </summary>
    [Fact]
    public void CopyProfileCommand_CanExecute_WhenActionIsSet()
    {
        // Arrange
        var mockProfile = new Mock<IGameProfile>();
        mockProfile.SetupGet(p => p.Version).Returns("1.0");
        mockProfile.SetupGet(p => p.ExecutablePath).Returns("C:/fake/path.exe");

        var vm = new GameProfileItemViewModel("test-profile-id", mockProfile.Object, "icon.png", "cover.jpg")
        {
            CopyProfileAction = _ => Task.CompletedTask,
        };

        // Act & Assert
        Assert.True(vm.CopyProfileCommand.CanExecute(null));
    }

    /// <summary>
    /// Verifies that the copy profile command can be executed even when copy action is null.
    /// </summary>
    [Fact]
    public void CopyProfileCommand_CanExecute_WhenActionIsNull()
    {
        // Arrange
        var mockProfile = new Mock<IGameProfile>();
        mockProfile.SetupGet(p => p.Version).Returns("1.0");
        mockProfile.SetupGet(p => p.ExecutablePath).Returns("C:/fake/path.exe");

        var vm = new GameProfileItemViewModel("test-profile-id", mockProfile.Object, "icon.png", "cover.jpg");

        // Don't set CopyProfileAction

        // Act & Assert
        Assert.True(vm.CopyProfileCommand.CanExecute(null));
    }

    /// <summary>
    /// Verifies that the copy profile command execution is safe when copy action is null.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task CopyProfileCommand_Execute_WhenActionIsNull_DoesNotThrowAsync()
    {
        // Arrange
        var mockProfile = new Mock<IGameProfile>();
        mockProfile.SetupGet(p => p.Version).Returns("1.0");
        mockProfile.SetupGet(p => p.ExecutablePath).Returns("C:/fake/path.exe");

        var vm = new GameProfileItemViewModel("test-profile-id", mockProfile.Object, "icon.png", "cover.jpg");

        // Don't set CopyProfileAction (null)

        // Act & Assert - should not throw
        var exception = await Record.ExceptionAsync(() => vm.CopyProfileCommand.ExecuteAsync(null));
        Assert.Null(exception);
    }

    /// <summary>
    /// Verifies that constructing with a publisher game client properly sets version and publisher badges.
    /// </summary>
    [Fact]
    public void Construction_WithPublisherGameClient_SetsVersionAndPublisherBadges()
    {
        // Arrange
        var gameClient = new GenHub.Core.Models.GameClients.GameClient
        {
            Id = "1.104.generalsonline.gameclient.zerohour",
            Name = "Generals Online",
            Version = "000104",
            PublisherType = "GeneralsOnline",
        };

        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-go",
            Name = "Test GO Profile",
            GameClient = gameClient,
        };

        // Act
        var vm = new GameProfileItemViewModel("test-profile-go", profile, null!, null!);

        // Assert
        Assert.Equal("Generals Online", vm.Publisher);
        Assert.Equal("000104", vm.GameVersion);
        Assert.Contains("Generals Online", vm.Description);
    }

    /// <summary>
    /// Verifies a profile with a legacy custom color, or no color, renders with the application accent.
    /// </summary>
    /// <param name="storedColor">The color stored on the profile.</param>
    [Theory]
    [InlineData("#ABCDEF")]
    [InlineData(UiConstants.ZeroHourThemeColor)]
    [InlineData(null)]
    public void Constructor_NonBrandThemeColor_UsesAccentColor(string? storedColor)
    {
        var profile = CreateRetailProfile(storedColor);

        var vm = new GameProfileItemViewModel(profile.Id, profile, string.Empty, string.Empty);

        Assert.Equal(ThemeConstants.DefaultTheme.PrimaryHex, vm.ColorValue);
    }

    /// <summary>
    /// Verifies a profile stored with a publisher brand color keeps it.
    /// </summary>
    [Fact]
    public void Constructor_BrandThemeColor_KeepsBrandColor()
    {
        var profile = CreateRetailProfile(GeneralsOnlineConstants.ThemeColor);

        var vm = new GameProfileItemViewModel(profile.Id, profile, string.Empty, string.Empty);

        Assert.Equal(GeneralsOnlineConstants.ThemeColor, vm.ColorValue);
    }

    /// <summary>
    /// Verifies a Generals Online client keeps its brand color even when the stored color is a legacy custom one.
    /// </summary>
    [Fact]
    public void Constructor_GeneralsOnlineClientWithLegacyColor_UsesBrandColor()
    {
        var profile = CreateRetailProfile("#ABCDEF");
        profile.GameClient = new GenHub.Core.Models.GameClients.GameClient
        {
            Id = "1.0.generalsonline.gameclient.zh",
            Name = "GeneralsOnline 60Hz",
            PublisherType = PublisherTypeConstants.GeneralsOnline,
            GameType = GameType.ZeroHour,
        };

        var vm = new GameProfileItemViewModel(profile.Id, profile, string.Empty, string.Empty);

        Assert.Equal(GeneralsOnlineConstants.ThemeColor, vm.ColorValue);
    }

    /// <summary>
    /// Verifies changing the application accent recolors accent profiles but leaves branded profiles alone.
    /// </summary>
    [Fact]
    public void ThemeChanged_UpdatesAccentProfilesOnly()
    {
        var accentProfile = CreateRetailProfile("#ABCDEF");
        var brandProfile = CreateRetailProfile(CommunityOutpostConstants.ThemeColor);
        var accentVm = new GameProfileItemViewModel(accentProfile.Id, accentProfile, string.Empty, string.Empty);
        var brandVm = new GameProfileItemViewModel(brandProfile.Id, brandProfile, string.Empty, string.Empty);

        WeakReferenceMessenger.Default.Send(new ThemeChangedMessage(ThemeConstants.EmeraldTheme.Id));

        Assert.Equal(ThemeConstants.EmeraldTheme.PrimaryHex, accentVm.ColorValue);
        Assert.Equal(CommunityOutpostConstants.ThemeColor, brandVm.ColorValue);
    }

    /// <summary>
    /// Verifies a profile updated from a branded color to a plain one switches to the accent.
    /// </summary>
    [Fact]
    public void UpdateFromProfile_BrandToPlain_SwitchesToAccent()
    {
        var profile = CreateRetailProfile(GeneralsOnlineConstants.ThemeColor);
        var vm = new GameProfileItemViewModel(profile.Id, profile, string.Empty, string.Empty);

        vm.UpdateFromProfile(CreateRetailProfile(UiConstants.ZeroHourThemeColor));

        Assert.Equal(ThemeConstants.DefaultTheme.PrimaryHex, vm.ColorValue);
    }

    /// <summary>
    /// Verifies that calling UpdateFromProfile normalizes stale SuperHackers theme color on a Community Outpost profile.
    /// </summary>
    [Fact]
    public void UpdateFromProfile_WithStaleSuperHackersThemeColor_NormalizesToCommunityOutpostThemeColor()
    {
        // Arrange
        var initialProfile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-color",
            Name = "Initial Profile",
        };

        var vm = new GameProfileItemViewModel("test-profile-color", initialProfile, null!, null!);

        var updatedClient = new GenHub.Core.Models.GameClients.GameClient
        {
            Id = "1.000.communityoutpost.gameclient.zerohour",
            Name = "Community Patch",
            PublisherType = "TheSuperHackers",
        };

        var updatedProfile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-color",
            Name = "Community Patch",
            GameClient = updatedClient,
            ThemeColor = SuperHackersConstants.ZeroHourThemeColor,
        };

        // Act
        vm.UpdateFromProfile(updatedProfile);

        // Assert
        Assert.Equal(CommunityOutpostConstants.ThemeColor, vm.ColorValue);
    }

    /// <summary>
    /// Verifies that release-date versions like 20260821 are not divided into v202608.21.
    /// </summary>
    [Fact]
    public void Construction_WithDateBasedGameClient_PreservesFullDateVersion()
    {
        // Arrange
        var gameClient = new GenHub.Core.Models.GameClients.GameClient
        {
            Id = "1.20260821.thesuperhackers.gameclient.zerohour",
            Name = "The Super Hackers",
            Version = "20260821",
            PublisherType = "thesuperhackers",
        };

        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-tsh",
            Name = "Test TSH Profile",
            GameClient = gameClient,
        };

        // Act
        var vm = new GameProfileItemViewModel("test-profile-tsh", profile, null!, null!);

        // Assert
        Assert.Equal("The Super Hackers", vm.Publisher);
        Assert.Equal("20260821", vm.GameVersion);
    }

    /// <summary>
    /// Verifies that enabling a patch manifest overrides the version and publisher badges.
    /// </summary>
    [Fact]
    public void Construction_WithEnabledCommunityPatch_SetsVersionAndPublisherBadges()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-patch",
            Name = "Test Patch Profile",
            EnabledContentIds = ["1.106.communityoutpost.patch.zerohour"],
        };

        // Act
        var vm = new GameProfileItemViewModel("test-profile-patch", profile, null!, null!);

        // Assert
        Assert.Equal("Community Outpost", vm.Publisher);
        Assert.Equal("v1.06", vm.GameVersion);
        Assert.Contains("v1.06", vm.Description);
    }

    /// <summary>
    /// Verifies that enabling a patch manifest overrides the publisher and version when using a standard non-publisher game client.
    /// </summary>
    [Fact]
    public void Construction_WithStandardClientAndEnabledPatch_OverridesPublisherAndVersion()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-steam-patch",
            Name = "Steam Patch Profile",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "steam",
                Name = "Steam Client",
                PublisherType = "Steam",
                Version = "1.04",
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
            },
            EnabledContentIds = ["1.106.communityoutpost.patch.zerohour"],
        };

        // Act
        var vm = new GameProfileItemViewModel("test-steam-patch", profile, null!, null!);

        // Assert
        Assert.Equal("Community Outpost", vm.Publisher);
        Assert.Equal("v1.06", vm.GameVersion);
    }

    /// <summary>
    /// Verifies that enabling a patch manifest on a publisher game client preserves the publisher while overriding the version.
    /// </summary>
    [Fact]
    public void Construction_WithPublisherClientAndEnabledPatch_PreservesPublisherAndOverridesVersion()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-go-patch",
            Name = "Generals Online Patch Profile",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "1.000104.generalsonline.gameclient.zerohour",
                Name = "Generals Online",
                PublisherType = "GeneralsOnline",
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
            },
            EnabledContentIds = ["1.106.communityoutpost.patch.zerohour"],
        };

        // Act
        var vm = new GameProfileItemViewModel("test-go-patch", profile, null!, null!);

        // Assert
        Assert.Equal("Generals Online", vm.Publisher);
        Assert.Equal("v1.06", vm.GameVersion);
    }

    /// <summary>
    /// Verifies that calling UpdateFromProfile updates version and publisher badges when the client changes.
    /// </summary>
    [Fact]
    public void UpdateFromProfile_WithChangedGameClient_UpdatesBadges()
    {
        // Arrange
        var initialProfile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-updating",
            Name = "Initial Profile",
        };

        var vm = new GameProfileItemViewModel("test-profile-updating", initialProfile, null!, null!);
        Assert.Empty(vm.GameVersion ?? string.Empty);

        var updatedClient = new GenHub.Core.Models.GameClients.GameClient
        {
            Id = "1.104.generalsonline.gameclient.zerohour",
            Name = "Generals Online",
            Version = "000104",
            PublisherType = "GeneralsOnline",
        };

        var updatedProfile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-updating",
            Name = "Updated Profile",
            GameClient = updatedClient,
        };

        // Act
        vm.UpdateFromProfile(updatedProfile);

        // Assert
        Assert.Equal("Generals Online", vm.Publisher);
        Assert.Equal("000104", vm.GameVersion);
        Assert.Contains("Generals Online", vm.Description);
    }

    /// <summary>
    /// Verifies that non-numeric version strings in manifest ID are preserved or formatted with v prefix.
    /// </summary>
    [Fact]
    public void Construction_WithNonNumericVersion_SetsVersionBadge()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-nonnumeric",
            Name = "Test Non-Numeric Profile",
            EnabledContentIds = ["1.v104b.thesuperhackers.gameclient.zerohour"],
        };

        // Act
        var vm = new GameProfileItemViewModel("test-profile-nonnumeric", profile, null!, null!);

        // Assert
        Assert.Equal("The Super Hackers", vm.Publisher);
        Assert.Equal("v104b", vm.GameVersion);
    }

    /// <summary>
    /// Verifies that a Generals Online profile receives the non-retail compatible badge.
    /// </summary>
    [Fact]
    public void Construction_WithGeneralsOnlineClient_SetsNonRetailCompatibleBadge()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-go-compat",
            Name = "Generals Online Profile",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "1.000104.generalsonline.gameclient.zerohour",
                Name = "Generals Online",
                PublisherType = "GeneralsOnline",
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
            },
        };

        // Act
        var vm = new GameProfileItemViewModel("test-go-compat", profile, null!, null!);

        // Assert
        Assert.True(vm.HasCompatibilityBadge);
        Assert.False(vm.IsRetailCompatible);
        Assert.Equal("Non-Retail Compatible", vm.CompatibilityBadgeText);
        Assert.Contains("1.04", vm.CompatibilityTooltip);
    }

    /// <summary>
    /// Verifies that a Community Patch non-retail profile receives the non-retail compatible badge.
    /// </summary>
    [Fact]
    public void Construction_WithNonRetailCommunityPatchClient_SetsNonRetailCompatibleBadge()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-cp-nonretail-compat",
            Name = "CP Non-Retail Profile",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "1.106.communityoutpost.gameclient.zerohour.nonretail",
                Name = "Community Patch 1.06 (Non-Retail)",
                PublisherType = "CommunityOutpost",
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
            },
        };

        // Act
        var vm = new GameProfileItemViewModel("test-cp-nonretail-compat", profile, null!, null!);

        // Assert
        Assert.True(vm.HasCompatibilityBadge);
        Assert.False(vm.IsRetailCompatible);
        Assert.Equal("Non-Retail Compatible", vm.CompatibilityBadgeText);
    }

    /// <summary>
    /// Verifies that a Community Patch retail profile receives the retail compatible badge.
    /// </summary>
    [Fact]
    public void Construction_WithRetailCommunityPatchClient_SetsRetailCompatibleBadge()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-cp-retail-compat",
            Name = "CP Retail Profile",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "1.106.communityoutpost.gameclient.zerohour.retail",
                Name = "Community Patch 1.06 (Retail)",
                PublisherType = "CommunityOutpost",
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
            },
        };

        // Act
        var vm = new GameProfileItemViewModel("test-cp-retail-compat", profile, null!, null!);

        // Assert
        Assert.True(vm.HasCompatibilityBadge);
        Assert.True(vm.IsRetailCompatible);
        Assert.Equal("Retail Compatible", vm.CompatibilityBadgeText);
        Assert.Contains("1.04", vm.CompatibilityTooltip);
    }

    /// <summary>
    /// Verifies that a retail Steam profile receives the retail compatible badge.
    /// </summary>
    [Fact]
    public void Construction_WithSteamClient_SetsRetailCompatibleBadge()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-steam-compat",
            Name = "Steam Retail Profile",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "steam",
                Name = "Command & Conquer Generals Zero Hour (Steam)",
                PublisherType = "Steam",
                Version = "1.04",
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
            },
        };

        // Act
        var vm = new GameProfileItemViewModel("test-steam-compat", profile, null!, null!);

        // Assert
        Assert.True(vm.HasCompatibilityBadge);
        Assert.True(vm.IsRetailCompatible);
        Assert.Equal("Retail Compatible", vm.CompatibilityBadgeText);
    }

    /// <summary>
    /// Verifies that a profile without a GameClient has no compatibility badge.
    /// </summary>
    [Fact]
    public void Construction_WithoutGameClient_HasNoCompatibilityBadge()
    {
        // Arrange
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-noclient-compat",
            Name = "No Client Profile",
            GameClient = null,
        };

        // Act
        var vm = new GameProfileItemViewModel("test-noclient-compat", profile, null!, null!);

        // Assert
        Assert.False(vm.HasCompatibilityBadge);
        Assert.Empty(vm.CompatibilityBadgeText ?? string.Empty);
    }

    /// <summary>
    /// Verifies that UpdateFromProfile updates the compatibility badge when client switches from retail to non-retail.
    /// </summary>
    [Fact]
    public void UpdateFromProfile_WhenClientChangesToNonRetail_UpdatesCompatibilityBadge()
    {
        // Arrange
        var initialProfile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-updating-compat",
            Name = "Updating Profile",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "steam",
                Name = "Steam Client",
                PublisherType = "Steam",
                Version = "1.04",
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
            },
        };

        var vm = new GameProfileItemViewModel("test-updating-compat", initialProfile, null!, null!);
        Assert.True(vm.HasCompatibilityBadge);
        Assert.True(vm.IsRetailCompatible);
        Assert.Equal("Retail Compatible", vm.CompatibilityBadgeText);

        var updatedProfile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-updating-compat",
            Name = "Updating Profile",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "1.000104.generalsonline.gameclient.zerohour",
                Name = "Generals Online",
                PublisherType = "GeneralsOnline",
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
            },
        };

        // Act
        vm.UpdateFromProfile(updatedProfile);

        // Assert
        Assert.True(vm.HasCompatibilityBadge);
        Assert.False(vm.IsRetailCompatible);
        Assert.Equal("Non-Retail Compatible", vm.CompatibilityBadgeText);
    }

    /// <summary>
    /// Verifies legacy PNG faction covers stored in profiles migrate to the re-encoded JPEG covers.
    /// </summary>
    /// <param name="legacyPath">The stored legacy path.</param>
    /// <param name="expectedPath">The expected migrated path.</param>
    [Theory]
    [InlineData("avares://GenHub/Assets/Covers/china-cover.png", "avares://GenHub/Assets/Covers/china-cover.jpg")]
    [InlineData("avares://GenHub/Assets/Covers/usa-cover.png", "avares://GenHub/Assets/Covers/usa-cover.jpg")]
    [InlineData("avares://GenHub/Assets/Covers/gla-cover.png", "avares://GenHub/Assets/Covers/gla-cover.jpg")]
    public void NormalizeCoverPath_LegacyPngCover_MigratesToJpeg(string legacyPath, string expectedPath)
    {
        Assert.Equal(expectedPath, GameProfileItemViewModel.NormalizeCoverPath(legacyPath));
    }

    /// <summary>
    /// Verifies legacy poster paths migrate to the re-encoded JPEG covers.
    /// </summary>
    [Fact]
    public void NormalizeCoverPath_LegacyPoster_MigratesToJpegCover()
    {
        Assert.Equal(
            "avares://GenHub/Assets/Covers/china-cover.jpg",
            GameProfileItemViewModel.NormalizeCoverPath("avares://GenHub/Assets/Images/china-poster.png"));
    }

    /// <summary>
    /// Verifies current JPEG covers and empty paths pass through unchanged.
    /// </summary>
    [Fact]
    public void NormalizeCoverPath_CurrentPaths_PassThroughUnchanged()
    {
        Assert.Equal(
            "avares://GenHub/Assets/Covers/usa-cover.jpg",
            GameProfileItemViewModel.NormalizeCoverPath("avares://GenHub/Assets/Covers/usa-cover.jpg"));
        Assert.Equal(string.Empty, GameProfileItemViewModel.NormalizeCoverPath(string.Empty));
    }

    /// <summary>
    /// Verifies that custom covers ending with the default cover filename are not overwritten by publisher branding.
    /// </summary>
    [Fact]
    public void Construction_CustomCoverEndingWithUsaCoverFilename_PreservedByPublisherBranding()
    {
        var customCoverPath = "/custom/path/my-usa-cover.jpg";
        var customProfile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-custom-cover",
            Name = "Custom Cover Profile",
            CoverPath = customCoverPath,
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "1.000.thesuperhackers.gameclient.zerohour",
                Name = "The Super Hackers",
                PublisherType = "thesuperhackers",
            },
        };

        var vmCustom = new GameProfileItemViewModel("test-profile-custom-cover", customProfile, null!, customCoverPath);
        Assert.Equal(customCoverPath, vmCustom.CoverImagePath);
    }

    /// <summary>
    /// Verifies that default USA cover sentinels (URI, legacy relative, and backslash paths) are replaced with publisher branding.
    /// </summary>
    /// <param name="sentinelCoverPath">The sentinel cover path representation to test.</param>
    [Theory]
    [InlineData(UriConstants.UsaCoverUri)]
    [InlineData("/Assets/Covers/usa-cover.jpg")]
    [InlineData(@"Assets\Covers\usa-cover.jpg")]
    [InlineData("/assets/covers/USA-Cover.jpg")]
    [InlineData("avares://GenHub/assets/covers/USA-Cover.jpg")]
    public void Construction_DefaultUsaCoverSentinels_ReplacedByPublisherBranding(string sentinelCoverPath)
    {
        var sentinelProfile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-profile-sentinel-cover",
            Name = "Sentinel Cover Profile",
            CoverPath = sentinelCoverPath,
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "1.000.thesuperhackers.gameclient.zerohour",
                Name = "The Super Hackers",
                PublisherType = "thesuperhackers",
            },
        };

        var vmSentinel = new GameProfileItemViewModel("test-profile-sentinel-cover", sentinelProfile, null!, sentinelCoverPath);
        Assert.Equal(SuperHackersConstants.ZeroHourCoverSource, vmSentinel.CoverImagePath);
    }

    /// <summary>
    /// Verifies that IsSteamIntegrationSupported evaluates both Steam installation and Windows binary format.
    /// </summary>
    [Fact]
    public void IsSteamIntegrationSupported_EvaluatesInstallationAndBinaryFormat()
    {
        var steamRetail = CreateSteamTestViewModel(GameInstallationType.Steam, "generals.exe");
        Assert.True(Guid.TryParse(((GenHub.Core.Models.GameProfile.GameProfile)steamRetail.Profile).GameInstallationId, out _));
        Assert.True(steamRetail.IsSteamInstallation);
        Assert.True(steamRetail.IsSteamIntegrationSupported);

        var steamNonRetail = CreateSteamTestViewModel(GameInstallationType.Steam, "com.fbraz3.GeneralsXZH.flatpakref");
        Assert.True(steamNonRetail.IsSteamInstallation);
        Assert.False(steamNonRetail.IsSteamIntegrationSupported);

        var eaApp = CreateSteamTestViewModel(GameInstallationType.EaApp, "generals.exe");
        Assert.False(eaApp.IsSteamInstallation);
        Assert.False(eaApp.IsSteamIntegrationSupported);
    }

    /// <summary>
    /// Verifies that a late installation type uses the latest saved profile. A saved choice of off stays
    /// off, and no saved choice turns Steam launch on.
    /// </summary>
    /// <param name="savedChoice">The Steam launch choice in the saved profile.</param>
    /// <param name="expected">The expected Steam launch state.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(null, true)]
    public void InstallationTypeSetAfterUpdate_UsesSavedSteamLaunchChoice(bool? savedChoice, bool expected)
    {
        var original = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "steam",
            Name = "Steam",
            UseSteamLaunch = true,
            GameClient = new GenHub.Core.Models.GameClients.GameClient { Id = "client", ExecutablePath = "generals.exe" },
        };
        var vm = new GameProfileItemViewModel(original.Id, original, null!, null!);
        var saved = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = original.Id,
            Name = original.Name,
            UseSteamLaunch = savedChoice,
            GameClient = original.GameClient,
        };

        vm.UpdateFromProfile(saved);
        vm.InstallationType = GameInstallationType.Steam;

        Assert.True(vm.IsSteamInstallation);
        Assert.Equal(expected, vm.UseSteamLaunch);
    }

    /// <summary>
    /// Verifies that moving a profile to another installation clears the type resolved for the old one.
    /// </summary>
    [Fact]
    public void UpdateFromProfile_InstallationChanged_ResetsInstallationType()
    {
        var vm = CreateSteamTestViewModel(GameInstallationType.Steam, "generals.exe");
        var original = (GenHub.Core.Models.GameProfile.GameProfile)vm.Profile;
        var moved = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = original.Id,
            Name = original.Name,
            GameInstallationId = Guid.NewGuid().ToString(),
            GameClient = original.GameClient,
        };

        vm.UpdateFromProfile(moved);

        Assert.Equal(GameInstallationType.Unknown, vm.InstallationType);
        Assert.False(vm.IsSteamInstallation);
    }

    /// <summary>
    /// Verifies that saving a profile on the same installation keeps its resolved type.
    /// </summary>
    [Fact]
    public void UpdateFromProfile_SameInstallation_KeepsInstallationType()
    {
        var vm = CreateSteamTestViewModel(GameInstallationType.Steam, "generals.exe");
        var original = (GenHub.Core.Models.GameProfile.GameProfile)vm.Profile;
        var saved = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = original.Id,
            Name = "Renamed",
            GameInstallationId = original.GameInstallationId,
            GameClient = original.GameClient,
        };

        vm.UpdateFromProfile(saved);

        Assert.Equal(GameInstallationType.Steam, vm.InstallationType);
        Assert.True(vm.IsSteamInstallation);
    }

    /// <summary>
    /// Verifies that setting IsSteamInstallation notifies property change for IsSteamIntegrationSupported.
    /// </summary>
    [Fact]
    public void SettingIsSteamInstallation_RaisesPropertyChangedForIsSteamIntegrationSupported()
    {
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = "test-notify",
            Name = "Test Notify",
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "test-client",
                ExecutablePath = "generals.exe",
            },
        };

        var vm = new GameProfileItemViewModel("test-notify", profile, null!, null!);
        var notifiedProperties = new List<string>();
        vm.PropertyChanged += (sender, args) =>
        {
            if (args.PropertyName != null)
            {
                notifiedProperties.Add(args.PropertyName);
            }
        };

        vm.IsSteamInstallation = true;

        Assert.Contains(nameof(GameProfileItemViewModel.IsSteamInstallation), notifiedProperties);
        Assert.Contains(nameof(GameProfileItemViewModel.IsSteamIntegrationSupported), notifiedProperties);
    }

    private static GameProfileItemViewModel CreateSteamTestViewModel(GameInstallationType installationType, string executablePath)
    {
        var installationPath = Path.Combine(Path.GetTempPath(), "GenHub.SteamDetectionTests", installationType.ToString());
        var profile = new GenHub.Core.Models.GameProfile.GameProfile
        {
            Id = $"test-{installationType}",
            Name = installationType.ToString(),
            GameInstallationId = GameInstallation.CreateStableId(installationType, installationPath),
            GameClient = new GenHub.Core.Models.GameClients.GameClient
            {
                Id = "client",
                ExecutablePath = executablePath,
            },
        };

        return new GameProfileItemViewModel(profile.Id, profile, null!, null!)
        {
            InstallationType = installationType,
        };
    }

    private static GenHub.Core.Models.GameProfile.GameProfile CreateRetailProfile(string? themeColor) => new()
    {
        Id = "accent-profile",
        Name = "Zero Hour",
        ThemeColor = themeColor,
    };
}
