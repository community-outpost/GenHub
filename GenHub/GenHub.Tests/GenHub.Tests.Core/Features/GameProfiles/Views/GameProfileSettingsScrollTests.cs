using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GenHub.Features.GameProfiles.ViewModels;
using GenHub.Features.GameProfiles.Views;
using GenHub.Features.Info.ViewModels;
using System.Linq;
using Xunit;

namespace GenHub.Tests.Core.Features.GameProfiles.Views;

/// <summary>
/// Headless tests for the scroll areas of the profile settings window.
/// </summary>
public class GameProfileSettingsScrollTests
{
    private const double WindowsResizeBorderWidth = 8;

    /// <summary>
    /// Verifies each page's scrollbar sits clear of the band Windows reserves for resizing a borderless window.
    /// </summary>
    /// <param name="page">The settings page to show.</param>
    /// <param name="scrollViewerName">The name of the page's scroll viewer.</param>
    [AvaloniaTheory]
    [InlineData(ProfileSettingsPage.General, "GeneralSettingsScrollViewer")]
    [InlineData(ProfileSettingsPage.Game, "GameSelectionScrollViewer")]
    [InlineData(ProfileSettingsPage.Content, "ContentEditorScrollViewer")]
    [InlineData(ProfileSettingsPage.GameSettings, "SettingsScrollViewer")]
    public void PageScrollBar_StaysClearOfWindowResizeBorder(ProfileSettingsPage page, string scrollViewerName)
    {
        var viewModel = DemoViewModelFactory.CreateDemoProfileSettingsViewModel_ProfileTab();
        var window = new GameProfileSettingsWindow { DataContext = viewModel, Width = 1000, Height = 760 };
        window.Show();

        try
        {
            viewModel.SelectedPage = page;
            Dispatcher.UIThread.RunJobs();

            var scrollViewer = window.GetVisualDescendants()
                .OfType<ScrollViewer>()
                .Single(viewer => viewer.Name == scrollViewerName && viewer.IsEffectivelyVisible);
            var rightEdge = scrollViewer.TranslatePoint(new Point(scrollViewer.Bounds.Width, 0), window)!.Value.X;

            Assert.True(
                window.Bounds.Width - rightEdge >= WindowsResizeBorderWidth,
                $"{scrollViewerName} ends {window.Bounds.Width - rightEdge}px from the window edge.");
        }
        finally
        {
            window.Close();
        }
    }
}
