using TUnit.Core.Executors;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class StoryScreenTests
{
    private static async Task<Window> Show(string breadcrumb, Control screen, string png)
    {
        var shell = new AppShell(new TopBarModel(breadcrumb), MockCombatScreen.Rail());
        shell.SetRailVisible(false);
        shell.ScreenHost.Content = screen;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, png), PngBitmapEncoderOptions.Default);
        return window;
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Main_menu_has_one_primary_in_a_level3_frame()
    {
        var w = await Show("Main menu", new BzMainMenu(), "screen-main-menu.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
        await Assert.That(w.GetVisualDescendants().OfType<BzFrame>().Any(f => f.Level == 3)).IsTrue();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Main_menu_without_a_world_makes_new_game_the_primary()
    {
        var w = await Show("Main menu", new BzMainMenu(hasWorld: false), "screen-main-menu-new.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Single(b => b.Kind == ButtonKind.Primary).Content).IsEqualTo("New game");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>] public async Task Hero_joins_renders() => await Show("Prologue / A hero joins", new BzHeroJoins(), "screen-hero-joins.png");
    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Prologue_has_one_primary()
    {
        var w = await Show("Prologue / Level 1 of 5", new BzPrologue(), "screen-prologue.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task New_hero_has_four_steps_and_one_primary()
    {
        var w = await Show("New hero", new BzNewHero(), "screen-new-hero.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzFrame>().Count(f => f.Level == 2 && double.IsNaN(f.Width))).IsEqualTo(4);
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Temple_has_one_primary_and_cure_all_dialog_adds_another_level3_frame()
    {
        var w = await Show("Cinder Vault / Town / Temple", new BzTemple(), "screen-temple.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
        var d = await Show("Cinder Vault / Town / Temple", new BzTemple(withDialog: true), "screen-cure-all.png");
        await Assert.That(d.GetVisualDescendants().OfType<BzFrame>().Where(f => f.Level == 3)).HasSingleItem();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task World_map_has_six_places_and_one_primary()
    {
        var w = await Show("Cinder Vault / World", new BzWorldMap(), "screen-world.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzMedallion>().Count()).IsEqualTo(6);
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Forge_has_one_primary()
    {
        var w = await Show("Cinder Vault / Town / Forge", new BzForge(), "screen-forge.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>] public async Task XP_kit_renders() => await Show("Kit / XP", Ww.Blaze.Client.Avalonia.Gallery.XpKitPage.Create(), "kit-xp.png");
    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_result_with_XP_shows_a_row_per_hero()
    {
        ResultHeroModel Hero(string name, XpBarModel bar, int from, int level, XpRateKind rate = XpRateKind.Full, int wounds = 0) =>
            new(name, "#2f4a7a", wounds, false, new ResultXpModel(bar, from, level, 54, 36, rate, 40), wounds, 3);
        var m = new LevelResultScreenModel(ResultTone.Cleared, "Floor 2 cleared", "Boss defeated. Floor 2 of 4.",
            [new("Loot from 6 rooms", "80"), new("Boss reward", "47"), new("Loot gained", "127", Big: true), new("Essence gained", "6", Big: true)],
            [
                Hero("Brann", new XpBarModel(11, 410, 1100, "+90 this level", 90), 11, 11, XpRateKind.Strong, 1),
                Hero("Isolde", new XpBarModel(11, 120, 1100, "Level 10 → 11", 120, 10), 10, 11),
                Hero("Kess", new XpBarModel(10, 80, 1000, "Level 8 → 10", 80, 8), 8, 10, XpRateKind.Weak),
                Hero("Orm", new XpBarModel(25, 0, 0, "no further XP"), 25, 25),
            ],
            "The party goes on to the next floor.", "The party has no Wounds to cure.", null, "Level up 2 heroes", "Floor result", 127);
        await Show("Level result", new BzLevelResult(m), "result-xp.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>] public async Task Hero_sheet_renders() => await Show("Cinder Vault / Town / Party hall", new BzHeroSheet(), "screen-hero-sheet.png");

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Respec_has_one_primary_and_the_preview_adds_a_level3_dialog()
    {
        var w = await Show("Cinder Vault / Town / Party hall", new BzRespec(), "screen-respec.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
        var d = await Show("Cinder Vault / Town / Party hall", new BzRespec(withDialog: true), "screen-respec-preview.png");
        await Assert.That(d.GetVisualDescendants().OfType<BzFrame>().Where(f => f.Level == 3)).HasSingleItem();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Level_up_has_one_primary()
    {
        var w = await Show("Cinder Vault / Level up", new BzLevelUp(), "screen-level-up.png");
        await Assert.That(w.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>] public async Task Epilogue_renders() => await Show("After the last boss", new BzEpilogue(), "screen-epilogue.png");
}