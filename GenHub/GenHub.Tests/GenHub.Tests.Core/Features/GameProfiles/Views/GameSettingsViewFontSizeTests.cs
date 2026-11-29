using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GenHub.Core.Constants;
using GenHub.Features.GameProfiles.Views;
using GenHub.Features.Info.ViewModels;
using Xunit;

namespace GenHub.Tests.Core.Features.GameProfiles.Views;

/// <summary>
/// Tests the in-game font size inputs on the Game Settings page.
/// </summary>
public class GameSettingsViewFontSizeTests
{
    /// <summary>
    /// Verifies that a font size of zero, which hides the display in game, survives binding to the number boxes.
    /// </summary>
    [AvaloniaFact]
    public void FontSizes_AcceptZeroAndUseEngineRange()
    {
        var settings = DemoViewModelFactory.CreateDemoProfileSettingsViewModel_ProfileTab().GameSettingsViewModel;
        settings.UpdateApplicableClientVisibility(true, false);
        settings.GameTimeFontSize = 0;
        settings.TshSystemTimeFontSize = 0;
        settings.TshNetworkLatencyFontSize = 0;
        settings.TshRenderFpsFontSize = 0;
        var view = new GameSettingsView { DataContext = settings };
        var window = new Window { Width = 900, Height = 800, Content = view };
        window.Show();

        try
        {
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(0, settings.GameTimeFontSize);
            Assert.Equal(0, settings.TshSystemTimeFontSize);
            Assert.Equal(0, settings.TshNetworkLatencyFontSize);
            Assert.Equal(0, settings.TshRenderFpsFontSize);

            var zeroBoxes = view.GetVisualDescendants().OfType<NumericUpDown>().Where(box => box.Value == 0m).ToList();
            Assert.Equal(4, zeroBoxes.Count);
            Assert.All(zeroBoxes, box =>
            {
                Assert.Equal(GameSettingsTheSuperHackersConstants.MinFontSize, (int)box.Minimum);
                Assert.Equal(GameSettingsTheSuperHackersConstants.MaxFontSize, (int)box.Maximum);
            });
        }
        finally
        {
            window.Close();
        }
    }
}
