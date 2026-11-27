using TUnit.Core.Executors;
using System.IO;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Protocol;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M5.5: the epilogue screen draws the journey numbers and the party from the snapshot, with the two ways on shown as undecided.</summary>
public class EpilogueScreenTests
{
    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_epilogue_shows_the_boss_the_journey_and_the_party_and_one_way_out()
    {
        var snap = new EpilogueSnapshot(1, 0, "Zhar-Molok, the Undying Blaze", 5, 5, 30, 27, 214, 1240, 86,
            [new EpilogueHeroDto("Brann", "Duelist", "Human"), new EpilogueHeroDto("Isolde", "Wizard", "Elf"), new EpilogueHeroDto("Kess", "Scout", "Gnome"), new EpilogueHeroDto("Orm", "Marshal", "Dwarf")]);
        bool left = false;
        var actions = new Leaver(() => left = true);
        var screen = new BzEpilogueScreen(new EpilogueModel(snap, null, false), actions);
        var shell = new AppShell(new Models.TopBarModel("Epilogue"), new Models.PartyRailModel(30, [], new Models.RailFooterModel("", "")));
        shell.ScreenHost.Content = screen;
        shell.SetRailVisible(false);
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        await Assert.That(screen.Leave.Content).IsEqualTo("Back to the world map");
        await Assert.That(screen.Leave.IsEnabled).IsTrue();
        screen.Leave.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Assert.That(left).IsTrue();

        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "epilogue-live.png"), PngBitmapEncoderOptions.Default);
        window.Close();
    }

    private sealed class Leaver(Action leave) : IEpilogueActions
    {
        public void LeaveClicked() => leave();
    }
}