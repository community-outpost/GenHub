using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.Content;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.GameSettings;
using GenHub.Core.Interfaces.Manifest;
using GenHub.Core.Models.Enums;
using GenHub.Features.GameProfiles.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Threading.Tasks;
using Xunit;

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
    /// Verifies the dialog targets the game of the profile it was opened from.
    /// </summary>
    /// <param name="profileGame">The profile's game.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(GameType.Generals)]
    [InlineData(GameType.ZeroHour)]
    public async Task AddLocalContentCommand_PreselectsProfileGameAsync(GameType profileGame)
    {
        var viewModel = CreateViewModel();
        viewModel.GameTypeFilter = profileGame;

        var command = viewModel.AddLocalContentCommand.ExecuteAsync(null);

        var dialog = Assert.IsType<AddLocalContentViewModel>(viewModel.AddContentDialog);
        Assert.Equal(profileGame, dialog.SelectedGameType);

        dialog.CancelCommand.Execute(null);
        await command;
    }

    private static GameProfileSettingsViewModel CreateViewModel() =>
        new(
            Mock.Of<IGameProfileManager>(),
            Mock.Of<IGameSettingsService>(),
            Mock.Of<IConfigurationProviderService>(),
            Mock.Of<IProfileContentLoader>(),
            null,
            null,
            Mock.Of<IContentManifestPool>(),
            Mock.Of<IContentStorageService>(),
            Mock.Of<ILocalContentService>(),
            null,
            null,
            NullLogger<GameProfileSettingsViewModel>.Instance,
            NullLogger<GameSettingsViewModel>.Instance);
}
