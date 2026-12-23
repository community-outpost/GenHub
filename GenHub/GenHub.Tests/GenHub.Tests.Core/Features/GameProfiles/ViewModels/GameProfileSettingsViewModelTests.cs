using CommunityToolkit.Mvvm.Messaging;
using GenHub.Core.Constants;
using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.GameSettings;
using GenHub.Core.Interfaces.Manifest;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameClients;
using GenHub.Core.Models.GameProfile;
using GenHub.Core.Models.GameProfiles;
using GenHub.Core.Models.Manifest;
using GenHub.Core.Models.Results;
using GenHub.Features.GameProfiles.ViewModels;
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
/// Contains tests for <see cref="GameProfileSettingsViewModel"/>.
/// </summary>
public class GameProfileSettingsViewModelTests
{
    /// <summary>
    /// Verifies that the ViewModel can initialize for a new profile with required services.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task InitializeForNewProfileAsync_WithRequiredServices_SetsDefaultsAndLoadsContentAsync()
    {
        // Arrange
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockConfigProvider = new Mock<IConfigurationProviderService>();

        var availableInstallations = new ObservableCollection<CoreContentDisplayItem>
        {
            new()
            {
                Id = "1.108.steam.gameinstallation.generals",
                ManifestId = "1.108.steam.gameinstallation.generals",
                DisplayName = "Command & Conquer: Generals",
                ContentType = GenHub.Core.Models.Enums.ContentType.GameInstallation,
                GameType = GenHub.Core.Models.Enums.GameType.Generals,
                InstallationType = GenHub.Core.Models.Enums.GameInstallationType.Steam,
            },
            new()
            {
                Id = "1.108.steam.gameinstallation.zh",
                ManifestId = "1.108.steam.gameinstallation.zh",
                DisplayName = "Zero Hour",
                ContentType = GenHub.Core.Models.Enums.ContentType.GameInstallation,
                GameType = GenHub.Core.Models.Enums.GameType.ZeroHour,
                InstallationType = GenHub.Core.Models.Enums.GameInstallationType.Steam,
            },
        };

        mockContentLoader
            .Setup(x => x.LoadAvailableGameInstallationsAsync())
            .ReturnsAsync(availableInstallations);

        mockContentLoader
            .Setup(x => x.LoadAvailableContentAsync(
                It.IsAny<GenHub.Core.Models.Enums.ContentType>(),
                It.IsAny<ObservableCollection<CoreContentDisplayItem>>(),
                It.IsAny<IReadOnlyList<string>>()))
            .ReturnsAsync([]);

        mockConfigProvider
            .Setup(x => x.GetDefaultWorkspaceStrategy())
            .Returns(WorkspaceStrategy.HardLink);

        var nullLogger = NullLogger<GameProfileSettingsViewModel>.Instance;
        var gameSettingsLogger = NullLogger<GameSettingsViewModel>.Instance;

        var vm = new GameProfileSettingsViewModel(
            null!,
            mockGameSettingsService.Object,
            mockConfigProvider.Object,
            mockContentLoader.Object,
            null, // ProfileResourceService
            null, // INotificationService
            null, // IContentManifestPool
            null, // IContentStorageService
            null, // ILocalContentService
            null, // IGenLauncherNormalizationService
            null, // IDialogService
            nullLogger,
            gameSettingsLogger);

        // Act
        await vm.InitializeForNewProfileAsync();

        // Assert
        Assert.Equal("New Profile", vm.Name);
        Assert.Equal(string.Empty, vm.Description);
        Assert.Equal(ThemeConstants.DefaultTheme.PrimaryHex, vm.ColorValue);
        Assert.Equal(WorkspaceStrategy.HardLink, vm.SelectedWorkspaceStrategy);
        Assert.NotEmpty(vm.AvailableGameInstallations);
        Assert.Equal(2, vm.AvailableGameInstallations.Count);
    }

    /// <summary>
    /// Verifies that initializing for an existing profile without a GameProfileManager sets error state.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task InitializeForProfileAsync_WithoutProfileManager_SetsLoadingErrorAsync()
    {
        // Arrange
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var nullLogger = NullLogger<GameProfileSettingsViewModel>.Instance;
        var gameSettingsLogger = NullLogger<GameSettingsViewModel>.Instance;

        var vm = new GameProfileSettingsViewModel(
            null!,
            mockGameSettingsService.Object,
            null,
            null,
            null, // ProfileResourceService
            null, // INotificationService
            null, // IContentManifestPool
            null, // IContentStorageService
            null, // ILocalContentService
            null, // IGenLauncherNormalizationService
            null, // IDialogService
            nullLogger,
            gameSettingsLogger);

        // Act
        await vm.InitializeForProfileAsync("test-profile-id");

        // Assert
        Assert.True(vm.LoadingError);
        Assert.Equal("Error loading profile", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that receiving a <see cref="ManifestReplacedMessage"/> updates enabled content without duplication.
    /// </summary>
    /// <returns>A task representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ReceiveManifestReplacedMessage_UpdatesEnabledContent_WithoutDuplicationAsync()
    {
        // Arrange
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockManifestPool = new Mock<IContentManifestPool>();

        var oldId = "1.0.test.mod.modv1";
        var newId = "1.0.test.mod.modv2";

        var oldItem = new GenHub.Features.GameProfiles.ViewModels.ContentDisplayItem
        {
            ManifestId = GenHub.Core.Models.Manifest.ManifestId.Create(oldId),
            DisplayName = "My Mod v1",
            IsEnabled = true,
            ContentType = GenHub.Core.Models.Enums.ContentType.Mod,
            GameType = GenHub.Core.Models.Enums.GameType.Generals,
            InstallationType = GenHub.Core.Models.Enums.GameInstallationType.Steam,
        };

        var manifest = new ContentManifest
        {
            Id = GenHub.Core.Models.Manifest.ManifestId.Create(newId),
            Name = "My Mod v2",
            Version = "2.0",
            ContentType = GenHub.Core.Models.Enums.ContentType.Mod,
            TargetGame = GenHub.Core.Models.Enums.GameType.Generals,
        };

        mockManifestPool
            .Setup(m => m.GetManifestAsync(It.Is<GenHub.Core.Models.Manifest.ManifestId>(id => id.Value == newId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenHub.Core.Models.Results.OperationResult<ContentManifest?>.CreateSuccess(manifest));

        mockContentLoader
            .Setup(c => c.CreateManifestDisplayItem(manifest, It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool>()))
            .Returns(new GenHub.Core.Models.Content.ContentDisplayItem
            {
                Id = newId,
                ManifestId = newId,
                DisplayName = "My Mod v2",
                IsEnabled = true,
                ContentType = GenHub.Core.Models.Enums.ContentType.Mod,
                GameType = GenHub.Core.Models.Enums.GameType.Generals,
                InstallationType = GenHub.Core.Models.Enums.GameInstallationType.Steam,
            });

        mockContentLoader
            .Setup(c => c.LoadAvailableContentAsync(
                It.IsAny<GenHub.Core.Models.Enums.ContentType>(),
                It.IsAny<System.Collections.ObjectModel.ObservableCollection<GenHub.Core.Models.Content.ContentDisplayItem>>(),
                It.IsAny<System.Collections.Generic.IEnumerable<string>>()))
            .ReturnsAsync(new System.Collections.ObjectModel.ObservableCollection<GenHub.Core.Models.Content.ContentDisplayItem>());

        var logger = NullLogger<GameProfileSettingsViewModel>.Instance;
        var vm = new GameProfileSettingsViewModel(
            null, // gameProfileManager
            mockGameSettingsService.Object,
            null, // configurationProvider
            mockContentLoader.Object,
            null, // ProfileResourceService
            null, // INotificationService
            mockManifestPool.Object,
            null, // IContentStorageService
            null, // ILocalContentService
            null, // IGenLauncherNormalizationService
            null, // IDialogService
            logger,
            NullLogger<GameSettingsViewModel>.Instance);

        // Directly populate the EnabledContent collection to simulate state
        vm.EnabledContent.Add(oldItem);

        // Act - call handler directly to avoid Dispatcher issues in test
        await vm.HandleManifestReplacementAsync(oldId, newId);

        // Assert
        // 1. Old item should be gone from EnabledContent
        Assert.DoesNotContain(vm.EnabledContent, c => c.ManifestId.Value == oldId);

        // 2. New item should be present in EnabledContent
        Assert.Contains(vm.EnabledContent, c => c.ManifestId.Value == newId);

        // 3. New item should be enabled
        var item = vm.EnabledContent.FirstOrDefault(c => c.ManifestId.Value == newId);
        Assert.NotNull(item);
        Assert.True(item.IsEnabled);
    }

    /// <summary>
    /// Verifies that saving a new profile with a fallback GameClient item preserves date-based versions without decimal conversion.
    /// </summary>
    /// <param name="manifestId">The manifest ID of the game client item.</param>
    /// <param name="expectedVersion">The expected version string on the created GameClient.</param>
    /// <param name="expectedPublisher">The expected publisher string on the created GameClient.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("1.20260821.thesuperhackers.gameclient.zerohour", "20260821", "thesuperhackers")]
    [InlineData("1.104.steam.gameclient.zerohour", "1.04", "steam")]
    [InlineData("1.104.generalsonline.gameclient.zerohour", "000104", "generalsonline")]
    public async Task SaveCommand_ForNewProfile_WithFallbackGameClientItem_ResolvesExpectedVersionAsync(
        string manifestId,
        string expectedVersion,
        string expectedPublisher)
    {
        // Arrange
        var mockProfileManager = new Mock<IGameProfileManager>();
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockConfigProvider = new Mock<IConfigurationProviderService>();

        mockProfileManager
            .Setup(m => m.CreateProfileAsync(It.IsAny<CreateProfileRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProfileOperationResult<GameProfile>.CreateSuccess(new GameProfile { Id = "new-profile" }));

        var vm = new GameProfileSettingsViewModel(
            mockProfileManager.Object,
            mockGameSettingsService.Object,
            mockConfigProvider.Object,
            mockContentLoader.Object,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance)
        {
            Name = "Test Profile",
            SelectedGameInstallation = new GenHub.Features.GameProfiles.ViewModels.ContentDisplayItem
            {
                Id = "1.108.steam.gameinstallation.zh",
                ManifestId = GenHub.Core.Models.Manifest.ManifestId.Create("1.108.steam.gameinstallation.zh"),
                DisplayName = "Zero Hour",
                ContentType = ContentType.GameInstallation,
                GameType = GameType.ZeroHour,
                InstallationType = GameInstallationType.Steam,
                SourceId = "steam-zh",
                GameClient = new GameClient
                {
                    Id = "client-zh",
                    Name = "Zero Hour Client",
                    GameType = GameType.ZeroHour,
                    ExecutablePath = "generals.exe",
                    WorkingDirectory = "C:\\Games\\ZH",
                },
            },
        };

        var clientItem = new GenHub.Features.GameProfiles.ViewModels.ContentDisplayItem
        {
            ManifestId = GenHub.Core.Models.Manifest.ManifestId.Create(manifestId),
            DisplayName = "Test Client",
            ContentType = ContentType.GameClient,
            GameType = GameType.ZeroHour,
            InstallationType = GameInstallationType.Steam,
            IsEnabled = true,
        };
        vm.EnabledContent.Add(clientItem);

        // Act
        await vm.SaveCommand.ExecuteAsync(null);

        // Assert
        mockProfileManager.Verify(
            m => m.CreateProfileAsync(
                It.Is<CreateProfileRequest>(r =>
                    r.GameClient != null && // skipcq: CS-R1136
                    r.GameClient.Version == expectedVersion &&
                    r.GameClient.PublisherType == expectedPublisher &&
                    r.GameClient.ExecutablePath == "generals.exe" &&
                    r.GameClient.WorkingDirectory == "C:\\Games\\ZH"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Verifies that changing the game type filter while initializing does not trigger content reload.
    /// </summary>
    [Fact]
    public void OnGameTypeFilterChanged_WhenIsInitializing_DoesNotTriggerContentReload()
    {
        // Arrange
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockManifestPool = new Mock<IContentManifestPool>();

        // skipcq: CS-R1048
        var vm = new GameProfileSettingsViewModel(
            null,
            mockGameSettingsService.Object,
            null,
            mockContentLoader.Object,
            null,
            null,
            mockManifestPool.Object,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance)
        {
            IsInitializing = true,
        };

        // Act
        vm.GameTypeFilter = GameType.ZeroHour;

        // Assert - verify content loader was never called while IsInitializing is true
        mockContentLoader.Verify(
            x => x.LoadAvailableContentAsync(
                It.IsAny<GenHub.Core.Models.Enums.ContentType>(),
                It.IsAny<ObservableCollection<CoreContentDisplayItem>>(),
                It.IsAny<List<string>>()),
            Times.Never);
    }

    /// <summary>
    /// Verifies that changing the game type filter when not initializing triggers reload and populates matching content.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task OnGameTypeFilterChanged_WhenNotInitializing_LoadsFilteredContentAsync()
    {
        // Arrange
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockManifestPool = new Mock<IContentManifestPool>();

        var zhItem = new CoreContentDisplayItem
        {
            Id = "1.0.moddb.mod.zhmod",
            ManifestId = "1.0.moddb.mod.zhmod",
            DisplayName = "ZH Mod",
            GameType = GameType.ZeroHour,
            ContentType = GenHub.Core.Models.Enums.ContentType.Mod,
        };

        var genItem = new CoreContentDisplayItem
        {
            Id = "1.0.moddb.mod.genmod",
            ManifestId = "1.0.moddb.mod.genmod",
            DisplayName = "Generals Mod",
            GameType = GameType.Generals,
            ContentType = GenHub.Core.Models.Enums.ContentType.Mod,
        };

        mockContentLoader
            .Setup(x => x.LoadAvailableContentAsync(
                It.IsAny<GenHub.Core.Models.Enums.ContentType>(),
                It.IsAny<ObservableCollection<CoreContentDisplayItem>>(),
                It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync([zhItem, genItem]);

        // skipcq: CS-R1048
        var vm = new GameProfileSettingsViewModel(
            null,
            mockGameSettingsService.Object,
            null,
            mockContentLoader.Object,
            null,
            null,
            mockManifestPool.Object,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance)
        {
            IsInitializing = false,
        };

        // Act
        vm.GameTypeFilter = GameType.ZeroHour;
        await vm.RefreshFiltersAndContentAsync();

        // Assert
        Assert.Single(vm.AvailableContent);
        Assert.Equal("ZH Mod", vm.AvailableContent[0].DisplayName);
    }

    /// <summary>
    /// Verifies Issue #549: selecting Generals installation, removing it, and selecting Zero Hour updates the title bar, color, and icon.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Fact]
    public async Task Issue549_SelectingGenerals_RemovingIt_AndSelectingZeroHour_UpdatesTitleAndBrandingAsync()
    {
        // Arrange
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockConfigProvider = new Mock<IConfigurationProviderService>();

        var generalsInstallation = new CoreContentDisplayItem
        {
            Id = "1.108.steam.gameinstallation.generals",
            ManifestId = "1.108.steam.gameinstallation.generals",
            DisplayName = "Command & Conquer: Generals",
            ContentType = ContentType.GameInstallation,
            GameType = GameType.Generals,
            InstallationType = GameInstallationType.Steam,
        };

        var zhInstallation = new CoreContentDisplayItem
        {
            Id = "1.04.steam.gameinstallation.zh",
            ManifestId = "1.04.steam.gameinstallation.zh",
            DisplayName = "Zero Hour",
            ContentType = ContentType.GameInstallation,
            GameType = GameType.ZeroHour,
            InstallationType = GameInstallationType.Steam,
        };

        var availableInstallations = new ObservableCollection<CoreContentDisplayItem>
        {
            generalsInstallation,
            zhInstallation,
        };

        mockContentLoader
            .Setup(x => x.LoadAvailableGameInstallationsAsync())
            .ReturnsAsync(availableInstallations);

        mockContentLoader
            .Setup(x => x.LoadAvailableContentAsync(
                It.IsAny<ContentType>(),
                It.IsAny<ObservableCollection<CoreContentDisplayItem>>(),
                It.IsAny<IReadOnlyList<string>>()))
            .ReturnsAsync([]);

        mockConfigProvider
            .Setup(x => x.GetDefaultWorkspaceStrategy())
            .Returns(WorkspaceStrategy.HardLink);

        var vm = new GameProfileSettingsViewModel(
            null!,
            mockGameSettingsService.Object,
            mockConfigProvider.Object,
            mockContentLoader.Object,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);

        await vm.InitializeForNewProfileAsync();
        Assert.Equal("New Profile", vm.Name);

        // Act 1: Select Generals installation from AvailableGameInstallations
        var vmGeneralsItem = vm.AvailableGameInstallations.First(i => i.GameType == GameType.Generals);
        vm.SelectedGameInstallation = vmGeneralsItem;

        // Assert 1: Updates to Generals branding
        Assert.Equal("Command & Conquer: Generals", vm.Name);
        Assert.Equal(ThemeConstants.DefaultTheme.PrimaryHex, vm.ColorValue);
        Assert.Equal(UriConstants.GeneralsProfileIconUri, vm.IconPath);

        // Act 2: Disable / remove Generals installation
        await vm.DisableContentCommand.ExecuteAsync(vmGeneralsItem);

        // Assert 2: Resets title back to DefaultProfileName
        Assert.Equal(ProfileConstants.DefaultProfileName, vm.Name);

        // Act 3: Select Zero Hour installation from AvailableGameInstallations
        var vmZhItem = vm.AvailableGameInstallations.First(i => i.GameType == GameType.ZeroHour);
        vm.SelectedGameInstallation = vmZhItem;

        // Assert 3: Updates to Zero Hour branding
        Assert.Equal("Zero Hour", vm.Name);
        Assert.Equal(ThemeConstants.DefaultTheme.PrimaryHex, vm.ColorValue);
        Assert.Equal(UriConstants.ZeroHourProfileIconUri, vm.IconPath);
    }

    /// <summary>
    /// Verifies that scanned / uncustomized profiles inherit client branding (title, color, icon, cover) when switching game clients.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Fact]
    public async Task SwitchClient_AutoInheritsPublisherStyle_WhenNotCustomizedAsync()
    {
        // Arrange
        var mockProfileManager = new Mock<IGameProfileManager>();
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockConfigProvider = new Mock<IConfigurationProviderService>();
        var mockManifestPool = new Mock<IContentManifestPool>();

        var profileId = "scanned-go-profile";
        var existingProfile = new GameProfile
        {
            Id = profileId,
            Name = "GeneralsOnline 60Hz",
            Description = "Auto-created profile for GeneralsOnline",
            ThemeColor = GeneralsOnlineConstants.ThemeColor,
            IconPath = UriConstants.GeneralsOnlineLogoUri,
            CoverPath = GeneralsOnlineConstants.CoverSource,
            GameClient = new GameClient
            {
                Id = "go-client-id",
                Name = "GeneralsOnline 60Hz",
                PublisherType = PublisherTypeConstants.GeneralsOnline,
                GameType = GameType.ZeroHour,
            },
        };

        mockProfileManager
            .Setup(p => p.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProfileOperationResult<GameProfile>.CreateSuccess(existingProfile));

        var goClientItem = new CoreContentDisplayItem
        {
            Id = "1.0.generalsonline.gameclient.zh",
            ManifestId = "1.0.generalsonline.gameclient.zh",
            DisplayName = "GeneralsOnline 60Hz",
            ContentType = ContentType.GameClient,
            GameType = GameType.ZeroHour,
            Publisher = PublisherTypeConstants.GeneralsOnline,
            IsEnabled = true,
        };

        mockContentLoader
            .Setup(c => c.LoadEnabledContentForProfileAsync(existingProfile))
            .ReturnsAsync([goClientItem]);

        mockContentLoader
            .Setup(c => c.LoadAvailableGameInstallationsAsync())
            .ReturnsAsync([]);

        mockContentLoader
            .Setup(c => c.LoadAvailableContentAsync(It.IsAny<ContentType>(), It.IsAny<ObservableCollection<CoreContentDisplayItem>>(), It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync([]);

        mockManifestPool
            .Setup(m => m.GetAllManifestsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<IEnumerable<ContentManifest>>.CreateSuccess([]));

        var vm = new GameProfileSettingsViewModel(
            mockProfileManager.Object,
            mockGameSettingsService.Object,
            mockConfigProvider.Object,
            mockContentLoader.Object,
            null,
            null,
            mockManifestPool.Object,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);

        await vm.InitializeForProfileAsync(profileId);

        Assert.Equal("GeneralsOnline 60Hz", vm.Name);
        Assert.Equal(GeneralsOnlineConstants.ThemeColor, vm.ColorValue);

        // Act: Switch to TheSuperHackers client
        var tshClient = new ContentDisplayItem
        {
            Id = "1.0.thesuperhackers.gameclient.zh",
            ManifestId = ManifestId.Create("1.0.thesuperhackers.gameclient.zh"),
            DisplayName = "SuperHackers - Zero Hour",
            ContentType = ContentType.GameClient,
            GameType = GameType.ZeroHour,
            InstallationType = GameInstallationType.Unknown,
            Publisher = PublisherTypeConstants.TheSuperHackers,
            IsEnabled = false,
        };

        await vm.EnableContentCommand.ExecuteAsync(tshClient);

        // Assert: Title, color, and icon updated to SuperHackers
        Assert.Equal("SuperHackers - Zero Hour", vm.Name);
        Assert.Equal(SuperHackersConstants.ZeroHourThemeColor, vm.ColorValue);
        Assert.Equal(UriConstants.SuperHackersLogoUri, vm.IconPath);
    }

    /// <summary>
    /// Verifies that user-customized profile settings (Name, Icon, Cover) are preserved when switching game clients,
    /// while a legacy custom color is ignored and the client brand color applies.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Fact]
    public async Task UserCustomizedSettings_ArePreserved_WhenSwitchingClientsAsync()
    {
        // Arrange
        var mockProfileManager = new Mock<IGameProfileManager>();
        var mockGameSettingsService = new Mock<IGameSettingsService>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockConfigProvider = new Mock<IConfigurationProviderService>();
        var mockManifestPool = new Mock<IContentManifestPool>();

        var profileId = "user-custom-profile";
        var existingProfile = new GameProfile
        {
            Id = profileId,
            Name = "My Tournament Config",
            Description = "Custom profile configured by user",
            ThemeColor = "#ABCDEF",
            IconPath = @"C:\Custom\my-icon.ico",
            CoverPath = @"C:\Custom\my-cover.jpg",
            GameClient = new GameClient
            {
                Id = "go-client-id",
                Name = "GeneralsOnline 60Hz",
                PublisherType = PublisherTypeConstants.GeneralsOnline,
                GameType = GameType.ZeroHour,
            },
        };

        mockProfileManager
            .Setup(p => p.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProfileOperationResult<GameProfile>.CreateSuccess(existingProfile));

        var goClientItem = new CoreContentDisplayItem
        {
            Id = "1.0.generalsonline.gameclient.zh",
            ManifestId = "1.0.generalsonline.gameclient.zh",
            DisplayName = "GeneralsOnline 60Hz",
            ContentType = ContentType.GameClient,
            GameType = GameType.ZeroHour,
            Publisher = PublisherTypeConstants.GeneralsOnline,
            IsEnabled = true,
        };

        mockContentLoader
            .Setup(c => c.LoadEnabledContentForProfileAsync(existingProfile))
            .ReturnsAsync([goClientItem]);

        mockContentLoader
            .Setup(c => c.LoadAvailableGameInstallationsAsync())
            .ReturnsAsync([]);

        mockContentLoader
            .Setup(c => c.LoadAvailableContentAsync(It.IsAny<ContentType>(), It.IsAny<ObservableCollection<CoreContentDisplayItem>>(), It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync([]);

        mockManifestPool
            .Setup(m => m.GetAllManifestsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<IEnumerable<ContentManifest>>.CreateSuccess([]));

        var vm = new GameProfileSettingsViewModel(
            mockProfileManager.Object,
            mockGameSettingsService.Object,
            mockConfigProvider.Object,
            mockContentLoader.Object,
            null,
            null,
            mockManifestPool.Object,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);

        await vm.InitializeForProfileAsync(profileId);

        Assert.Equal("My Tournament Config", vm.Name);
        Assert.Equal(GeneralsOnlineConstants.ThemeColor, vm.ColorValue);
        Assert.Equal(@"C:\Custom\my-icon.ico", vm.IconPath);
        Assert.Equal(@"C:\Custom\my-cover.jpg", vm.CoverPath);

        // Act: Switch client to TheSuperHackers
        var tshClient = new ContentDisplayItem
        {
            Id = "1.0.thesuperhackers.gameclient.zh",
            ManifestId = ManifestId.Create("1.0.thesuperhackers.gameclient.zh"),
            DisplayName = "SuperHackers - Zero Hour",
            ContentType = ContentType.GameClient,
            GameType = GameType.ZeroHour,
            InstallationType = GameInstallationType.Unknown,
            Publisher = PublisherTypeConstants.TheSuperHackers,
            IsEnabled = false,
        };

        await vm.EnableContentCommand.ExecuteAsync(tshClient);

        // Assert: User customization is preserved and the color follows the new client brand
        Assert.Equal("My Tournament Config", vm.Name);
        Assert.Equal(SuperHackersConstants.ZeroHourThemeColor, vm.ColorValue);
        Assert.Equal(@"C:\Custom\my-icon.ico", vm.IconPath);
        Assert.Equal(@"C:\Custom\my-cover.jpg", vm.CoverPath);
    }

    /// <summary>
    /// Verifies that saving an unrelated edit keeps the stored custom color instead of the displayed color.
    /// </summary>
    /// <param name="publisherType">The publisher type of the game client, or null for no client.</param>
    /// <param name="brandColor">The brand color the editor shows, or null for the accent.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Theory]
    [InlineData(null, null)]
    [InlineData(PublisherTypeConstants.GeneralsOnline, GeneralsOnlineConstants.ThemeColor)]
    public async Task SaveCommand_ForExistingProfile_PreservesStoredCustomColorAsync(string? publisherType, string? brandColor)
    {
        var mockProfileManager = new Mock<IGameProfileManager>();
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockManifestPool = new Mock<IContentManifestPool>();

        const string profileId = "custom-color-profile";
        const string storedColor = "#ABCDEF";
        var existingProfile = new GameProfile
        {
            Id = profileId,
            Name = "My Profile",
            ThemeColor = storedColor,
            GameClient = publisherType == null
                ? null
                : new GameClient { Id = $"1.0.{publisherType}.gameclient.zh", Name = "Client", PublisherType = publisherType, GameType = GameType.ZeroHour },
        };

        mockProfileManager
            .Setup(p => p.GetProfileAsync(profileId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProfileOperationResult<GameProfile>.CreateSuccess(existingProfile));
        mockProfileManager
            .Setup(p => p.UpdateProfileAsync(profileId, It.IsAny<UpdateProfileRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProfileOperationResult<GameProfile>.CreateSuccess(existingProfile));
        mockContentLoader
            .Setup(c => c.LoadEnabledContentForProfileAsync(existingProfile))
            .ReturnsAsync([]);
        mockContentLoader
            .Setup(c => c.LoadAvailableGameInstallationsAsync())
            .ReturnsAsync([]);
        mockContentLoader
            .Setup(c => c.LoadAvailableContentAsync(It.IsAny<ContentType>(), It.IsAny<ObservableCollection<CoreContentDisplayItem>>(), It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync([]);
        mockManifestPool
            .Setup(m => m.GetAllManifestsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<IEnumerable<ContentManifest>>.CreateSuccess([]));

        var vm = new GameProfileSettingsViewModel(
            mockProfileManager.Object,
            new Mock<IGameSettingsService>().Object,
            new Mock<IConfigurationProviderService>().Object,
            mockContentLoader.Object,
            null,
            null,
            mockManifestPool.Object,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);

        await vm.InitializeForProfileAsync(profileId);
        Assert.Equal(brandColor ?? ThemeConstants.DefaultTheme.PrimaryHex, vm.ColorValue);

        vm.SelectedGameInstallation = new GenHub.Features.GameProfiles.ViewModels.ContentDisplayItem
        {
            Id = "1.108.steam.gameinstallation.zh",
            ManifestId = ManifestId.Create("1.108.steam.gameinstallation.zh"),
            DisplayName = "Zero Hour",
            ContentType = ContentType.GameInstallation,
            GameType = GameType.ZeroHour,
            InstallationType = GameInstallationType.Steam,
            SourceId = "steam-zh",
        };
        vm.EnabledContent.Add(new GenHub.Features.GameProfiles.ViewModels.ContentDisplayItem
        {
            ManifestId = ManifestId.Create("1.104.steam.gameclient.zerohour"),
            DisplayName = "Zero Hour",
            ContentType = ContentType.GameClient,
            GameType = GameType.ZeroHour,
            InstallationType = GameInstallationType.Steam,
            IsEnabled = true,
        });
        vm.Name = "Renamed Profile";
        await vm.SaveCommand.ExecuteAsync(null);

        mockProfileManager.Verify(
            p => p.UpdateProfileAsync(
                profileId,
                It.Is<UpdateProfileRequest>(r => r.Name == "Renamed Profile" && r.ThemeColor == storedColor),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Verifies that a new profile gets the official Zero Hour icon and cover when no installation exists.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Fact]
    public async Task InitializeForNewProfileAsync_WithoutInstallations_SetsOfficialArtworkAsync()
    {
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockConfigProvider = new Mock<IConfigurationProviderService>();
        mockContentLoader
            .Setup(x => x.LoadAvailableGameInstallationsAsync())
            .ReturnsAsync([]);
        mockContentLoader
            .Setup(x => x.LoadAvailableContentAsync(
                It.IsAny<ContentType>(),
                It.IsAny<ObservableCollection<CoreContentDisplayItem>>(),
                It.IsAny<IReadOnlyList<string>>()))
            .ReturnsAsync([]);
        mockConfigProvider
            .Setup(x => x.GetDefaultWorkspaceStrategy())
            .Returns(WorkspaceStrategy.HardLink);

        var vm = new GameProfileSettingsViewModel(
            null!,
            new Mock<IGameSettingsService>().Object,
            mockConfigProvider.Object,
            mockContentLoader.Object,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);

        await vm.InitializeForNewProfileAsync();

        Assert.Equal(UriConstants.ZeroHourProfileIconUri, vm.IconPath);
        Assert.Equal(UriConstants.ZeroHourProfileCoverUri, vm.CoverPath);
    }

    /// <summary>
    /// Verifies that reopening profile creation without installations resets a retained Generals filter to match the Zero Hour artwork.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Fact]
    public async Task InitializeForNewProfileAsync_WithoutInstallationsAndRetainedGeneralsFilter_ResetsFilterToZeroHourAsync()
    {
        var mockContentLoader = new Mock<IProfileContentLoader>();
        var mockConfigProvider = new Mock<IConfigurationProviderService>();
        mockContentLoader
            .Setup(x => x.LoadAvailableGameInstallationsAsync())
            .ReturnsAsync([]);
        mockContentLoader
            .Setup(x => x.LoadAvailableContentAsync(
                It.IsAny<ContentType>(),
                It.IsAny<ObservableCollection<CoreContentDisplayItem>>(),
                It.IsAny<IReadOnlyList<string>>()))
            .ReturnsAsync([]);
        mockConfigProvider
            .Setup(x => x.GetDefaultWorkspaceStrategy())
            .Returns(WorkspaceStrategy.HardLink);

        var vm = new GameProfileSettingsViewModel(
            null!,
            new Mock<IGameSettingsService>().Object,
            mockConfigProvider.Object,
            mockContentLoader.Object,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);

        await vm.InitializeForNewProfileAsync();
        vm.GameTypeFilter = GameType.Generals;

        await vm.InitializeForNewProfileAsync();

        Assert.Equal(GameType.ZeroHour, vm.GameTypeFilter);
        Assert.Equal(UriConstants.ZeroHourProfileIconUri, vm.IconPath);
        Assert.Equal(UriConstants.ZeroHourProfileCoverUri, vm.CoverPath);
    }
}
