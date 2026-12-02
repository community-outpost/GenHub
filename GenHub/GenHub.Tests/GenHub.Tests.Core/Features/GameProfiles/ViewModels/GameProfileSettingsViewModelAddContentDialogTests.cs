using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.Content;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.GameSettings;
using GenHub.Core.Interfaces.Manifest;
using GenHub.Core.Models.Content;
using GenHub.Core.Models.Manifest;
using GenHub.Core.Models.Results;
using GenHub.Features.GameProfiles.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using ContentDisplayItem = GenHub.Features.GameProfiles.ViewModels.ContentDisplayItem;
using ContentType = GenHub.Core.Models.Enums.ContentType;
using GameInstallationType = GenHub.Core.Models.Enums.GameInstallationType;
using GameType = GenHub.Core.Models.Enums.GameType;

namespace GenHub.Tests.Core.Features.GameProfiles.ViewModels;

/// <summary>
/// Tests the Add Content dialog hosted inside <see cref="GameProfileSettingsViewModel"/>.
/// </summary>
public class GameProfileSettingsViewModelAddContentDialogTests
{
    /// <summary>
    /// Verifies the Add Content command opens the dialog in the settings window and closes it on cancel.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task AddLocalContentCommand_OpensDialogUntilCancelledAsync()
    {
        var viewModel = CreateViewModel();

        var command = viewModel.AddLocalContentCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsAddContentDialogOpen);
        var dialog = Assert.IsType<AddLocalContentViewModel>(viewModel.AddContentDialog);

        dialog.CancelCommand.Execute(null);
        await command;

        Assert.False(viewModel.IsAddContentDialogOpen);
        Assert.Null(viewModel.AddContentDialog);
    }

    /// <summary>
    /// Verifies closing the settings window cancels an open dialog so its command completes.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task CancelPendingOperations_ClosesOpenDialogAsync()
    {
        var viewModel = CreateViewModel();
        var command = viewModel.AddLocalContentCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsAddContentDialogOpen);

        viewModel.CancelPendingOperations();
        await command;

        Assert.False(viewModel.IsAddContentDialogOpen);
    }

    /// <summary>
    /// Verifies the dialog targets the game of the profile's installation, falling back to the profile's game.
    /// </summary>
    /// <param name="installationGame">The game of the selected installation, or null for none.</param>
    /// <param name="profileGame">The profile's game filter.</param>
    /// <param name="expected">The game the dialog should target.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(null, GameType.Generals, GameType.Generals)]
    [InlineData(GameType.Generals, GameType.ZeroHour, GameType.Generals)]
    [InlineData(GameType.ZeroHour, GameType.Generals, GameType.ZeroHour)]
    [InlineData(GameType.Unknown, GameType.Generals, GameType.Generals)]
    public async Task AddLocalContentCommand_PreselectsProfileGameAsync(GameType? installationGame, GameType profileGame, GameType expected)
    {
        var viewModel = CreateViewModel();
        if (installationGame.HasValue)
        {
            viewModel.SelectedGameInstallation = new ContentDisplayItem
            {
                Id = "install",
                ManifestId = ManifestId.Create("1.0.local.gameinstallation.test"),
                DisplayName = "Install",
                ContentType = ContentType.GameInstallation,
                GameType = installationGame.Value,
                InstallationType = GameInstallationType.Steam,
            };
        }

        viewModel.GameTypeFilter = profileGame;

        var command = viewModel.AddLocalContentCommand.ExecuteAsync(null);

        var dialog = Assert.IsType<AddLocalContentViewModel>(viewModel.AddContentDialog);
        Assert.Equal(expected, dialog.SelectedGameType);

        dialog.CancelCommand.Execute(null);
        await command;
    }

    /// <summary>
    /// Verifies dropped files open the dialog with the suggested type and game, and block other dialogs while it is open.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportDroppedFilesAsync_OpensDialogWithSuggestionsAndBlocksOtherDialogsAsync()
    {
        using var source = new TempFolder();
        File.WriteAllText(Path.Combine(source.Path, "patch.big"), "data");
        var viewModel = CreateViewModel();

        var drop = viewModel.ImportDroppedFilesAsync([source.Path], ContentType.Patch, GameType.Generals);
        var dialog = await WaitForDialogAsync(viewModel, drop);

        Assert.Equal(ContentType.Patch, dialog.SelectedContentType);
        Assert.Equal(GameType.Generals, dialog.SelectedGameType);
        Assert.NotEmpty(dialog.FileTree);
        Assert.True(viewModel.IsDropImportInProgress);

        await viewModel.AddLocalContentCommand.ExecuteAsync(null);
        await viewModel.ImportDroppedFilesAsync([source.Path]);
        Assert.Same(dialog, viewModel.AddContentDialog);
        Assert.True(viewModel.IsDropImportInProgress);

        dialog.CancelCommand.Execute(null);
        await drop;
        Assert.False(viewModel.IsAddContentDialogOpen);
        Assert.False(viewModel.IsDropImportInProgress);
    }

    /// <summary>
    /// Verifies a dialog still loading claims the slot, and closing the window drops it before it is shown.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task EditContentCommand_WhileLoading_BlocksOtherDialogsAndCancelsOnCloseAsync()
    {
        var storage = new Mock<IContentStorageService>();
        storage
            .Setup(x => x.RetrieveContentAsync(It.IsAny<ManifestId>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns<ManifestId, string, CancellationToken>(async (_, path, cancellationToken) =>
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return OperationResult<string>.CreateSuccess(path);
            });
        var viewModel = CreateViewModel(storage: storage.Object);

        var edit = viewModel.EditContentCommand.ExecuteAsync(new ContentDisplayItem
        {
            Id = "1.0.local.mod.test",
            ManifestId = ManifestId.Create("1.0.local.mod.test"),
            DisplayName = "Test Mod",
            ContentType = ContentType.Mod,
            GameType = GameType.ZeroHour,
            InstallationType = GameInstallationType.Unknown,
            IsEditable = true,
        });

        await viewModel.AddLocalContentCommand.ExecuteAsync(null);
        Assert.Null(viewModel.AddContentDialog);

        viewModel.CancelPendingOperations();
        await edit.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Null(viewModel.AddContentDialog);
        var add = viewModel.AddLocalContentCommand.ExecuteAsync(null);
        Assert.NotNull(viewModel.AddContentDialog);
        viewModel.AddContentDialog!.CancelCommand.Execute(null);
        await add;
    }

    /// <summary>
    /// Verifies a confirmed dialog adds the created content to the profile.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task AddLocalContentCommand_WhenConfirmed_AddsCreatedContentAsync()
    {
        using var source = new TempFolder();
        File.WriteAllText(Path.Combine(source.Path, "mod.big"), "data");
        var manifest = new ContentManifest
        {
            Id = ManifestId.Create("1.0.local.mod.added"),
            Name = "Added Mod",
            ContentType = ContentType.Mod,
            TargetGame = GameType.ZeroHour,
        };
        var localContent = new Mock<ILocalContentService>();
        localContent
            .Setup(x => x.CreateLocalContentManifestAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<ContentType>(),
                It.IsAny<GameType>(),
                It.IsAny<LocalContentOptions?>()))
            .ReturnsAsync(OperationResult<ContentManifest>.CreateSuccess(manifest));
        var viewModel = CreateViewModel(localContent: localContent.Object);

        var command = viewModel.AddLocalContentCommand.ExecuteAsync(null);
        var dialog = Assert.IsType<AddLocalContentViewModel>(viewModel.AddContentDialog);
        await dialog.ImportContentAsync(source.Path);
        await dialog.AddContentCommand.ExecuteAsync(null);
        await command.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(viewModel.IsAddContentDialogOpen);
        Assert.Contains(viewModel.EnabledContent, item => item.ManifestId.Value == manifest.Id.Value);
    }

    private static async Task<AddLocalContentViewModel> WaitForDialogAsync(GameProfileSettingsViewModel viewModel, Task command)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (viewModel.AddContentDialog == null && !command.IsCompleted && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        return Assert.IsType<AddLocalContentViewModel>(viewModel.AddContentDialog);
    }

    private static GameProfileSettingsViewModel CreateViewModel(
        IContentStorageService? storage = null,
        ILocalContentService? localContent = null) =>
        new(
            Mock.Of<IGameProfileManager>(),
            Mock.Of<IGameSettingsService>(),
            Mock.Of<IConfigurationProviderService>(),
            Mock.Of<IProfileContentLoader>(),
            null,
            null,
            Mock.Of<IContentManifestPool>(),
            storage ?? Mock.Of<IContentStorageService>(),
            localContent ?? Mock.Of<ILocalContentService>(),
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);

    private sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Directory.CreateDirectory(Path);
        }

        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "GenHub_AddContentTests_" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, true);
            }
        }
    }
}
