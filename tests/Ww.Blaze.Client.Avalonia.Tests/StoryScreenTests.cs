using Avalonia.Media.Imaging;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class StoryScreenTests
{
    private static Window Show(string breadcrumb, Control screen, string png)
    {
        var shell = new AppShell(new TopBarModel(breadcrumb), MockCombatScreen.Rail());
        shell.SetRailVisible(false);
        shell.ScreenHost.Content = screen;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, png), PngBitmapEncoderOptions.Default);
        return window;
    }

    [AvaloniaFact]
    public void Main_menu_has_one_primary_in_a_level3_frame()
    {
        var w = Show("Main menu", new BzMainMenu(), "screen-main-menu.png");
        Assert.Single(w.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
        Assert.Contains(w.GetVisualDescendants().OfType<BzFrame>(), f => f.Level == 3);
    }

    [AvaloniaFact]
    public void Main_menu_without_a_world_makes_new_game_the_primary()
    {
        var w = Show("Main menu", new BzMainMenu(hasWorld: false), "screen-main-menu-new.png");
        Assert.Equal("New game", w.GetVisualDescendants().OfType<BzButton>().Single(b => b.Kind == ButtonKind.Primary).Content);
    }

    [AvaloniaFact] public void Hero_joins_renders() => Show("Prologue / A hero joins", new BzHeroJoins(), "screen-hero-joins.png");
    [AvaloniaFact]
    public void Prologue_has_one_primary()
    {
        var w = Show("Prologue / Level 1 of 5", new BzPrologue(), "screen-prologue.png");
        Assert.Single(w.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
    }

    [AvaloniaFact]
    public void New_hero_has_four_steps_and_one_primary()
    {
        var w = Show("New hero", new BzNewHero(), "screen-new-hero.png");
        Assert.Equal(4, w.GetVisualDescendants().OfType<BzFrame>().Count(f => f.Level == 2 && double.IsNaN(f.Width)));
        Assert.Single(w.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
    }

    [AvaloniaFact]
    public void Temple_has_one_primary_and_cure_all_dialog_adds_another_level3_frame()
    {
        var w = Show("Cinder Vault / Town / Temple", new BzTemple(), "screen-temple.png");
        Assert.Single(w.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
        var d = Show("Cinder Vault / Town / Temple", new BzTemple(withDialog: true), "screen-cure-all.png");
        Assert.Single(d.GetVisualDescendants().OfType<BzFrame>(), f => f.Level == 3);
    }

    [AvaloniaFact]
    public void World_map_has_six_places_and_one_primary()
    {
        var w = Show("Cinder Vault / World", new BzWorldMap(), "screen-world.png");
        Assert.Equal(6, w.GetVisualDescendants().OfType<BzMedallion>().Count());
        Assert.Single(w.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
    }

    [AvaloniaFact]
    public void Forge_has_one_primary()
    {
        var w = Show("Cinder Vault / Town / Forge", new BzForge(), "screen-forge.png");
        Assert.Single(w.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
    }

    [AvaloniaFact] public void Hero_sheet_renders() => Show("Cinder Vault / Town / Party hall", new BzHeroSheet(), "screen-hero-sheet.png");

    [AvaloniaFact]
    public void Respec_has_one_primary_and_the_preview_adds_a_level3_dialog()
    {
        var w = Show("Cinder Vault / Town / Party hall", new BzRespec(), "screen-respec.png");
        Assert.Single(w.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
        var d = Show("Cinder Vault / Town / Party hall", new BzRespec(withDialog: true), "screen-respec-preview.png");
        Assert.Single(d.GetVisualDescendants().OfType<BzFrame>(), f => f.Level == 3);
    }

    [AvaloniaFact]
    public void Level_up_has_one_primary()
    {
        var w = Show("Cinder Vault / Level up", new BzLevelUp(), "screen-level-up.png");
        Assert.Single(w.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
    }

    [AvaloniaFact] public void Epilogue_renders() => Show("After the last boss", new BzEpilogue(), "screen-epilogue.png");
}
