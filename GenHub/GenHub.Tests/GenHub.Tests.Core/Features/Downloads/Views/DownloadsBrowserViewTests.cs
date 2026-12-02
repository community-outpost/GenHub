using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GenHub.Core.Constants;
using GenHub.Core.Interfaces.Content;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.Notifications;
using GenHub.Core.Interfaces.Providers;
using GenHub.Core.Models.Providers;
using GenHub.Core.Models.Results;
using GenHub.Features.Downloads.ViewModels;
using GenHub.Features.Downloads.Views;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using Xunit;

namespace GenHub.Tests.Core.Features.Downloads.Views;

/// <summary>
/// Headless tests for downloads sidebar pane auto-fit behavior.
/// </summary>
public class DownloadsBrowserViewTests
{
    /// <summary>
    /// Verifies that a long publisher name widens the sidebar beyond its default width.
    /// </summary>
    [AvaloniaFact]
    public void Publishers_WithLongDisplayName_ExpandsPaneBeyondDefault()
    {
        using var viewModel = CreateViewModel();
        viewModel.Publishers = new ObservableCollection<PublisherItemViewModel>(
        [
            new("generals-online", "Generals Online"),
            new("long-catalog", new string('M', 40)),
        ]);

        var view = new DownloadsBrowserView { DataContext = viewModel };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();

        try
        {
            Assert.True(viewModel.OpenPaneLength > SidebarConstants.DefaultOpenPaneLength);
            Assert.True(viewModel.OpenPaneLength <= SidebarConstants.MaxPaneLength);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Verifies that auto-fit never exceeds the sidebar maximum width.
    /// </summary>
    [AvaloniaFact]
    public void Publishers_WithExtremelyLongDisplayName_ClampsToMaxPaneLength()
    {
        using var viewModel = CreateViewModel();
        viewModel.Publishers = new ObservableCollection<PublisherItemViewModel>(
        [
            new("huge-catalog", new string('M', 200)),
        ]);

        var view = new DownloadsBrowserView { DataContext = viewModel };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();

        try
        {
            Assert.Equal(SidebarConstants.MaxPaneLength, viewModel.OpenPaneLength);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Verifies that short publisher names leave the default pane width untouched.
    /// </summary>
    [AvaloniaFact]
    public void Publishers_WithShortDisplayNames_KeepsDefaultPaneLength()
    {
        using var viewModel = CreateViewModel();
        viewModel.Publishers = new ObservableCollection<PublisherItemViewModel>(
        [
            new("mods", "Mods"),
            new("maps", "Maps"),
        ]);

        var view = new DownloadsBrowserView { DataContext = viewModel };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();

        try
        {
            Assert.Equal(SidebarConstants.DefaultOpenPaneLength, viewModel.OpenPaneLength);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Verifies that auto-fit only widens the pane and never shrinks a wider pane.
    /// </summary>
    [AvaloniaFact]
    public void Publishers_ReplacedWithShorterNames_KeepsWiderPane()
    {
        using var viewModel = CreateViewModel();
        viewModel.Publishers = new ObservableCollection<PublisherItemViewModel>(
        [
            new("huge-catalog", new string('M', 200)),
        ]);

        var view = new DownloadsBrowserView { DataContext = viewModel };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();

        try
        {
            Assert.Equal(SidebarConstants.MaxPaneLength, viewModel.OpenPaneLength);

            viewModel.Publishers = new ObservableCollection<PublisherItemViewModel>(
            [
                new("mods", "Mods"),
            ]);

            Assert.Equal(SidebarConstants.MaxPaneLength, viewModel.OpenPaneLength);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Verifies the Filters toggle sits at the left when the publisher has no search box, and after the search box otherwise.
    /// </summary>
    /// <param name="publisherId">The selected publisher.</param>
    /// <param name="expectedColumn">The grid column the toggle should occupy.</param>
    /// <param name="expectedSpan">The number of grid columns the toggle should span.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [AvaloniaTheory]
    [InlineData(AODMapsConstants.PublisherType, 0, 3)]
    [InlineData(CNCLabsConstants.PublisherType, 0, 3)]
    [InlineData(PublisherTypeConstants.GenLauncher, 0, 3)]
    [InlineData(ModDBConstants.PublisherType, 2, 1)]
    public async Task FiltersToggle_FollowsSearchBoxAvailabilityAsync(string publisherId, int expectedColumn, int expectedSpan)
    {
        using var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();
        viewModel.SelectedPublisher = viewModel.Publishers.Single(p => p.PublisherId == publisherId);

        var view = new DownloadsBrowserView { DataContext = viewModel };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();

        try
        {
            Dispatcher.UIThread.RunJobs();
            var toggle = view.GetVisualDescendants().OfType<ToggleButton>().Single(t => t.Classes.Contains("search-filter-toggle"));

            Assert.True(viewModel.CanShowFilters);
            Assert.Equal(expectedColumn, Grid.GetColumn(toggle));
            Assert.Equal(expectedSpan, Grid.GetColumnSpan(toggle));
            Assert.Equal(HorizontalAlignment.Left, toggle.HorizontalAlignment);
        }
        finally
        {
            window.Close();
        }
    }

    private static DownloadsBrowserViewModel CreateViewModel()
    {
        var subscriptionStore = new Mock<IPublisherSubscriptionStore>();
        subscriptionStore
            .Setup(store => store.GetSubscriptionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<IReadOnlyList<PublisherSubscription>>.CreateSuccess([]));

        return new DownloadsBrowserViewModel(
            new Mock<IServiceProvider>().Object,
            new Mock<ILogger<DownloadsBrowserViewModel>>().Object,
            [],
            new Mock<IContentStateService>().Object,
            new Mock<IContentOrchestrator>().Object,
            new Mock<IProfileContentService>().Object,
            new Mock<IGameProfileManager>().Object,
            new Mock<INotificationService>().Object,
            new Mock<ILoggerFactory>().Object,
            subscriptionStore.Object);
    }
}
