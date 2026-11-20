using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;

namespace Ww.Blaze.Client.Avalonia;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var dungeon = Environment.GetCommandLineArgs().Contains("--screen=dungeon");
        Shell = dungeon
            ? new AppShell(MockShell.TopBar, MockShell.Rail())
            : new AppShell(MockCombatScreen.TopBar, MockCombatScreen.Rail());
        // M1 shows one mock screen at a time: Combat by default, Dungeon with --screen=dungeon (the flow between them comes with M3).
        Shell.ScreenHost.Content = dungeon ? new BzDungeonScreen(MockDungeon.Screen()) : new BzCombatScreen(MockCombatScreen.Screen());
        Content = Shell;
    }

    /// <summary>Top bar, party rail and the screen host (empty until the Combat and Dungeon screens, M1.9 and M1.11).</summary>
    public AppShell Shell { get; }
}
