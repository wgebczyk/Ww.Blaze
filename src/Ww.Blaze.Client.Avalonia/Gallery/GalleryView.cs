using Avalonia.Controls;
using Avalonia.Layout;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Gallery;

/// <summary>Review view for <c>--screen=gallery</c>: a page picker on the left, the chosen design-system page or story screen on the right.</summary>
public sealed class GalleryView : UserControl
{
    private static Control Story(string breadcrumb, Control screen)
    {
        var shell = new AppShell(new TopBarModel(breadcrumb), MockCombatScreen.Rail());
        shell.SetRailVisible(false);
        shell.ScreenHost.Content = screen;
        return shell;
    }

    private static readonly (string Name, Func<Control> Make)[] Pages =
    [
        ("Kit (buttons, bars, steppers)", () => new KitPage()),
        ("Frames", () => new FramesPage()),
        ("Type", () => new TypePage()),
        ("Status", () => new StatusPage()),
        ("XP", XpKitPage.Create),
        ("Combat grid", () => new CombatGridPage()),
        ("Cards: creature states", CreatureCardStatesPage.Create),
        ("Cards: creature tiers", CreatureCardTiersPage.Create),
        ("Cards: pinned tray", PinnedTrayPage.Create),
        ("Cards: powers", PowerCardsPage.Create),
        ("Screen: main menu", () => Story("Main menu", new BzMainMenu())),
        ("Screen: main menu (new)", () => Story("Main menu", new BzMainMenu(hasWorld: false))),
        ("Screen: hero joins", () => Story("Prologue / A hero joins", new BzHeroJoins())),
        ("Screen: prologue", () => Story("Prologue / Level 1 of 5", new BzPrologue())),
        ("Screen: new hero", () => Story("New hero", new BzNewHero())),
        ("Screen: temple", () => Story("Cinder Vault / Town / Temple", new BzTemple())),
        ("Screen: temple cure-all", () => Story("Cinder Vault / Town / Temple", new BzTemple(withDialog: true))),
        ("Screen: world map", () => Story("Cinder Vault / World", new BzWorldMap())),
        ("Screen: forge", () => Story("Cinder Vault / Town / Forge", new BzForge())),
        ("Screen: hero sheet", () => Story("Cinder Vault / Town / Party hall", new BzHeroSheet())),
        ("Screen: respec", () => Story("Cinder Vault / Town / Party hall", new BzRespec())),
        ("Screen: respec preview", () => Story("Cinder Vault / Town / Party hall", new BzRespec(withDialog: true))),
        ("Screen: level up", () => Story("Cinder Vault / Level up", new BzLevelUp())),
        ("Screen: epilogue", () => Story("After the last boss", new BzEpilogue())),
        ("Combat (mock)", () => { var s = new AppShell(MockCombatScreen.TopBar, MockCombatScreen.Rail()); s.SetImmersive(true); s.ScreenHost.Content = new BzCombatScreen(MockCombatScreen.Screen(), null, MockCombatScreen.Rail(), s.RequestMenu); return s; }),
        ("Dungeon (mock)", () => { var s = new AppShell(MockShell.TopBar, MockShell.Rail()); s.SetImmersive(true); s.ScreenHost.Content = new BzDungeonScreen(MockDungeon.Screen(), null, MockCombatScreen.Rail(), s.RequestMenu); return s; }),
    ];

    public GalleryView()
    {
        var host = new ScrollViewer { HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var picker = new ListBox { ItemsSource = Pages.Select(p => p.Name).ToList(), Width = 250 };
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex >= 0) host.Content = Pages[picker.SelectedIndex].Make();
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        grid.Children.Add(picker);
        Grid.SetColumn(host, 1);
        grid.Children.Add(host);
        Content = grid;
        picker.SelectedIndex = 0;
    }
}
