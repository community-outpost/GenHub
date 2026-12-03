using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GenHub.Common.Controls;
using GenHub.Features.Downloads.Views;
using GenHub.Features.GameProfiles.Views;
using GenHub.Features.Info.Views;
using GenHub.Features.Settings.Views;
using GenHub.Features.Tools.ReplayManager.Views;
using System;
using System.Linq;
using Xunit;

namespace GenHub.Tests.Core.Common.Controls;

/// <summary>
/// Headless tests that keep scrollbars out of the band Windows reserves for resizing a borderless window.
/// </summary>
public class WindowEdgeScrollBarTests
{
    private const double WindowsResizeBorderWidth = 8;

    /// <summary>
    /// Verifies a scroll viewer that reaches the window's right side ends clear of the resize band, with any sidebar pane closed.
    /// </summary>
    /// <param name="viewType">The window, or the page hosted edge to edge in the main window.</param>
    /// <param name="scrollViewerName">The name of the scroll viewer to measure.</param>
    [AvaloniaTheory]
    [InlineData(typeof(GameProfileLauncherView), "LibraryDetailScrollViewer")]
    [InlineData(typeof(SettingsView), "SettingsScrollViewer")]
    [InlineData(typeof(FaqSectionView), "FaqScrollViewer")]
    [InlineData(typeof(GenHubInfoSectionView), "InfoContentScrollViewer")]
    [InlineData(typeof(GameClientSelectionView), "ClientListScrollViewer")]
    [InlineData(typeof(ProfileSelectionView), "ProfileListScrollViewer")]
    public void ScrollViewer_StaysClearOfWindowResizeBorder(Type viewType, string scrollViewerName)
    {
        var view = Activator.CreateInstance(viewType)!;
        var window = view as Window ?? new Window { Content = view };
        window.Width = 1000;
        window.Height = 700;
        window.Show();

        try
        {
            Dispatcher.UIThread.RunJobs();
            foreach (var layout in window.GetVisualDescendants().OfType<SidebarLayout>())
            {
                layout.IsPaneOpen = false;
            }

            Dispatcher.UIThread.RunJobs();

            var scrollViewer = window.GetVisualDescendants()
                .OfType<ScrollViewer>()
                .Single(viewer => viewer.Name == scrollViewerName);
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
