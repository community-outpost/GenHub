using GenHub.Core.Constants;
using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.GameSettings;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameClients;
using GenHub.Core.Models.GameProfile;
using GenHub.Core.Models.Results;
using GenHub.Core.Models.Theming;
using GenHub.Features.GameProfiles.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using ContentType = GenHub.Core.Models.Enums.ContentType;
using CoreContentDisplayItem = GenHub.Core.Models.Content.ContentDisplayItem;

namespace GenHub.Tests.Core.Features.GameProfiles.ViewModels;

/// <summary>
/// Verifies non-branded profiles follow the live application accent from <see cref="IThemeService"/>.
/// </summary>
[Collection(ProfileLiveAccentCollection.Name)]
public sealed class ProfileLiveAccentTests : IDisposable
{
    private static readonly ColorTheme LiveTheme = ThemeConstants.EmeraldTheme;

    private readonly IServiceProvider? _previousServices;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileLiveAccentTests"/> class with a non-default live theme.
    /// </summary>
    public ProfileLiveAccentTests()
    {
        var themeService = new Mock<IThemeService>();
        themeService.SetupGet(t => t.CurrentTheme).Returns(LiveTheme);
        _previousServices = AppLocator.Services;
        AppLocator.Services = new ServiceCollection().AddSingleton(themeService.Object).BuildServiceProvider();
    }

    /// <inheritdoc/>
    public void Dispose() => AppLocator.Services = _previousServices;

    /// <summary>
    /// Verifies the live theme is not the default, so these tests cannot pass on the fallback.
    /// </summary>
    [Fact]
    public void LiveTheme_DiffersFromDefault()
    {
        Assert.NotEqual(ThemeConstants.DefaultTheme.PrimaryHex, LiveTheme.PrimaryHex);
    }

    /// <summary>
    /// Verifies a card with a legacy custom color renders with the live accent.
    /// </summary>
    [Fact]
    public void ProfileCard_NonBrandColor_UsesLiveAccent()
    {
        var profile = new GameProfile { Id = "live-accent", Name = "Zero Hour", ThemeColor = "#ABCDEF" };

        var vm = new GameProfileItemViewModel(profile.Id, profile, string.Empty, string.Empty);

        Assert.Equal(LiveTheme.PrimaryHex, vm.ColorValue);
    }

    /// <summary>
    /// Verifies the share header resolves a non-branded profile to the live accent.
    /// </summary>
    [Fact]
    public void ShareDialog_NonBrandColor_UsesLiveAccent()
    {
        var profile = new GameProfile { Id = "live-share", Name = "Zero Hour", ThemeColor = UiConstants.ZeroHourThemeColor };

        var vm = new ShareProfileDialogViewModel(
            profile.Id,
            profile,
            "genhub://profile/import?data=TEST_DATA",
            new Mock<IProfileSharingService>().Object,
            NullLogger<ShareProfileDialogViewModel>.Instance);

        Assert.Equal(LiveTheme.PrimaryHex, vm.ThemeColor);
    }

    /// <summary>
    /// Verifies the card, share dialog, and import preview agree on the publisher color of a profile with a legacy custom color.
    /// </summary>
    /// <param name="publisherType">The publisher type of the game client.</param>
    /// <param name="gameType">The game the client runs.</param>
    /// <param name="brandColor">The expected brand color.</param>
    [Theory]
    [InlineData(PublisherTypeConstants.GeneralsOnline, GameType.ZeroHour, GeneralsOnlineConstants.ThemeColor)]
    [InlineData(PublisherTypeConstants.TheSuperHackers, GameType.ZeroHour, SuperHackersConstants.ZeroHourThemeColor)]
    [InlineData(PublisherTypeConstants.TheSuperHackers, GameType.Generals, SuperHackersConstants.GeneralsThemeColor)]
    [InlineData(PublisherTypeConstants.LegacySuperHackers, GameType.ZeroHour, SuperHackersConstants.ZeroHourThemeColor)]
    [InlineData(CommunityOutpostConstants.PublisherType, GameType.ZeroHour, CommunityOutpostConstants.ThemeColor)]
    public void PublisherProfile_LegacyColor_UsesSameBrandColorInAllViews(string publisherType, GameType gameType, string brandColor)
    {
        var clientId = $"1.0.{publisherType}.gameclient.zh";
        var profile = new GameProfile
        {
            Id = "branded",
            Name = "Zero Hour",
            ThemeColor = "#ABCDEF",
            GameClient = new GameClient { Id = clientId, Name = "Client", PublisherType = publisherType, GameType = gameType },
        };
        var package = new SharedGameProfilePackage
        {
            SchemaVersion = 1,
            Profile = new SharedProfileMetadata { Name = profile.Name, ThemeColor = profile.ThemeColor, GameType = gameType, GameClientManifestId = clientId },
            RequiredManifests = [],
        };
        var inspection = new SharedProfileInspectionResult
        {
            ProfileMetadata = package.Profile,
            Manifests = [],
            HasValidGameInstallation = false,
            MatchedGameInstallationId = null,
            CompatibleInstallations = [],
            TotalDownloadBytesRequired = 0,
            CachedManifestCount = 0,
            MissingManifestCount = 0,
            HasNameConflict = false,
            SuggestedProfileName = profile.Name,
            SecurityWarnings = [],
            Package = package,
        };
        var sharingService = new Mock<IProfileSharingService>().Object;

        var card = new GameProfileItemViewModel(profile.Id, profile, string.Empty, string.Empty);
        var share = new ShareProfileDialogViewModel(
            profile.Id,
            profile,
            "genhub://profile/import?data=TEST_DATA",
            sharingService,
            NullLogger<ShareProfileDialogViewModel>.Instance);
        var import = new ImportProfileInspectionViewModel(
            inspection,
            sharingService,
            null,
            NullLogger<ImportProfileInspectionViewModel>.Instance);

        Assert.Equal(brandColor, card.ColorValue);
        Assert.Equal(brandColor, share.ThemeColor);
        Assert.Equal(brandColor, import.ThemeColor);
    }

    /// <summary>
    /// Verifies a new profile and the Generals and Zero Hour branding switches use the live accent.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task SettingsNewProfile_AndGameBrandingSwitch_UseLiveAccentAsync()
    {
        var contentLoader = new Mock<IProfileContentLoader>();
        contentLoader
            .Setup(x => x.LoadAvailableGameInstallationsAsync())
            .ReturnsAsync(new ObservableCollection<CoreContentDisplayItem>
            {
                CreateInstallation("1.108.steam.gameinstallation.generals", "Command & Conquer: Generals", GameType.Generals),
                CreateInstallation("1.04.steam.gameinstallation.zh", "Zero Hour", GameType.ZeroHour),
            });
        contentLoader
            .Setup(x => x.LoadAvailableContentAsync(It.IsAny<ContentType>(), It.IsAny<ObservableCollection<CoreContentDisplayItem>>(), It.IsAny<IReadOnlyList<string>>()))
            .ReturnsAsync([]);
        var configProvider = new Mock<IConfigurationProviderService>();
        configProvider.Setup(x => x.GetDefaultWorkspaceStrategy()).Returns(WorkspaceStrategy.HardLink);
        var vm = CreateSettingsViewModel(null, contentLoader.Object, configProvider.Object);

        await vm.InitializeForNewProfileAsync();
        Assert.Equal(LiveTheme.PrimaryHex, vm.ColorValue);

        var generals = vm.AvailableGameInstallations.First(i => i.GameType == GameType.Generals);
        vm.SelectedGameInstallation = generals;
        Assert.Equal(LiveTheme.PrimaryHex, vm.ColorValue);

        await vm.DisableContentCommand.ExecuteAsync(generals);
        vm.SelectedGameInstallation = vm.AvailableGameInstallations.First(i => i.GameType == GameType.ZeroHour);
        Assert.Equal(LiveTheme.PrimaryHex, vm.ColorValue);
    }

    /// <summary>
    /// Verifies a loaded profile with a legacy custom color shows the live accent.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task SettingsLoadedProfile_LegacyColor_UsesLiveAccentAsync()
    {
        var profile = new GameProfile
        {
            Id = "live-loaded",
            Name = "My Config",
            ThemeColor = "#ABCDEF",
            GameClient = new GameClient { Id = "zh-client", Name = "Zero Hour", GameType = GameType.ZeroHour },
        };
        var profileManager = new Mock<IGameProfileManager>();
        profileManager
            .Setup(p => p.GetProfileAsync(profile.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProfileOperationResult<GameProfile>.CreateSuccess(profile));
        var contentLoader = new Mock<IProfileContentLoader>();
        contentLoader.Setup(c => c.LoadEnabledContentForProfileAsync(profile)).ReturnsAsync([]);
        contentLoader.Setup(c => c.LoadAvailableGameInstallationsAsync()).ReturnsAsync([]);
        contentLoader
            .Setup(c => c.LoadAvailableContentAsync(It.IsAny<ContentType>(), It.IsAny<ObservableCollection<CoreContentDisplayItem>>(), It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync([]);
        var vm = CreateSettingsViewModel(profileManager.Object, contentLoader.Object, new Mock<IConfigurationProviderService>().Object);

        await vm.InitializeForProfileAsync(profile.Id);

        Assert.Equal(LiveTheme.PrimaryHex, vm.ColorValue);
    }

    private static GameProfileSettingsViewModel CreateSettingsViewModel(
        IGameProfileManager? profileManager,
        IProfileContentLoader contentLoader,
        IConfigurationProviderService configProvider) => new(
            profileManager!,
            new Mock<IGameSettingsService>().Object,
            configProvider,
            contentLoader,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);

    private static CoreContentDisplayItem CreateInstallation(string id, string name, GameType gameType) => new()
    {
        Id = id,
        ManifestId = id,
        DisplayName = name,
        ContentType = ContentType.GameInstallation,
        GameType = gameType,
        InstallationType = GameInstallationType.Steam,
    };
}
