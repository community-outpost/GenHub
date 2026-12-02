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
using ContentType = GenHub.Core.Models.Enums.ContentType;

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

    /// <summary>
    /// Verifies Escape closes the dialog, not the settings window, when focus sits outside the dialog.
    /// </summary>
    [AvaloniaFact]
    public void Escape_WithFocusOutsideDialog_ClosesOnlyTheDialog()
    {
        var viewModel = CreateViewModel();
        var window = new GameProfileSettingsWindow { DataContext = viewModel };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var command = viewModel.AddLocalContentCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var overlay = window.GetVisualDescendants().OfType<AddContentDialogOverlay>().Single();
            var outside = window.GetVisualDescendants()
                .OfType<Button>()
                .First(button => button.IsEffectivelyVisible && button.FindAncestorOfType<AddContentDialogOverlay>() == null);
            Assert.True(outside.Focus());
            Dispatcher.UIThread.RunJobs();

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

    /// <summary>
    /// Verifies the subtype chip follows the picked category and shows only for categories with several subtypes.
    /// </summary>
    [AvaloniaFact]
    public void CategoryPicker_KeepsSubtypeChipInStep()
    {
        using var dialog = new AddLocalContentViewModel(Mock.Of<ILocalContentService>(), null, null, null);
        var view = new AddLocalContentView { DataContext = dialog };
        var window = new Window { Width = 900, Height = 650, Content = view };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var combos = view.GetVisualDescendants().OfType<ComboBox>().ToList();
            var category = combos.Single(combo => ReferenceEquals(combo.ItemsSource, AddLocalContentViewModel.ContentCategories));
            var chip = combos.Single(combo => combo.Classes.Contains("form-compact"));
            Assert.False(chip.IsEffectivelyVisible);

            dialog.SelectedCategory = AddLocalContentViewModel.ContentCategories.Single(c => c.Group == ProfileContentGroup.Maps);
            Dispatcher.UIThread.RunJobs();
            Assert.True(chip.IsEffectivelyVisible);
            Assert.Equal(ContentType.Map, chip.SelectedItem);

            dialog.SelectedContentType = ContentType.Patch;
            Dispatcher.UIThread.RunJobs();
            Assert.Same(dialog.SelectedCategory, category.SelectedItem);
            Assert.Equal(ProfileContentGroup.Addons, dialog.SelectedCategory.Group);
            Assert.Equal(ContentType.Patch, chip.SelectedItem);

            chip.SelectedItem = ContentType.Addon;
            Assert.Equal(ContentType.Addon, dialog.SelectedContentType);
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
