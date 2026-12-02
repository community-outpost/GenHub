using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.Content;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.GameSettings;
using GenHub.Core.Interfaces.Manifest;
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
