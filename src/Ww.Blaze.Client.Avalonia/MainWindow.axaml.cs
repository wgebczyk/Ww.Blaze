using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;

namespace Ww.Blaze.Client.Avalonia;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Shell = new AppShell(MockCombatScreen.TopBar, MockCombatScreen.Rail());
        Shell.ScreenHost.Content = new BzCombatScreen(MockCombatScreen.Screen());
        Content = Shell;
    }

    /// <summary>Top bar, party rail and the screen host (empty until the Combat and Dungeon screens, M1.9 and M1.11).</summary>
    public AppShell Shell { get; }
}
