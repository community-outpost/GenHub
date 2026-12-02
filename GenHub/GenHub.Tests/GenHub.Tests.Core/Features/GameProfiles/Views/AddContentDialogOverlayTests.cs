using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.Content;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.GameSettings;
using GenHub.Core.Interfaces.Manifest;
using GenHub.Features.GameProfiles.ViewModels;
using GenHub.Features.GameProfiles.Views;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Linq;
using Xunit;

namespace GenHub.Tests.Core.Features.GameProfiles.Views;

/// <summary>
/// Tests the Add Content dialog shown over the profile settings window.
/// </summary>
public class AddContentDialogOverlayTests
{
    /// <summary>
    /// Verifies the dialog opens inside the settings window, takes focus, and Escape cancels it.
    /// </summary>
    [AvaloniaFact]
    public void AddContent_ShowsOverlayInSettingsWindowAndEscapeCancels()
    {
        var viewModel = CreateViewModel();
        var window = new GameProfileSettingsWindow { DataContext = viewModel };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var overlay = window.GetVisualDescendants().OfType<AddContentDialogOverlay>().Single();
            Assert.False(overlay.IsVisible);

            var command = viewModel.AddLocalContentCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Assert.True(overlay.IsVisible);
            var content = overlay.GetVisualDescendants().OfType<AddLocalContentView>().Single();
            Assert.Same(viewModel.AddContentDialog, content.DataContext);
            var focused = window.FocusManager?.GetFocusedElement() as Visual;
            Assert.NotNull(focused);
            Assert.Same(content, focused!.FindAncestorOfType<AddLocalContentView>());

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            Assert.True(command.IsCompleted);
            Assert.False(overlay.IsVisible);
            Assert.True(window.IsVisible);
        }
        finally
        {
            window.Close();
        }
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
