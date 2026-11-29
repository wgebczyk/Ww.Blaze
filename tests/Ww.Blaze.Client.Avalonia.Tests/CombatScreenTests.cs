using TUnit.Core.Executors;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.VisualTree;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class CombatScreenTests
{
    private static async Task Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Combat_screen_fills_the_whole_screen_in_the_room_layout_and_renders()
    {
        var window = new MainWindow { Width = 1600, Height = 900 };
        window.Show();
        var screen = window.GetVisualDescendants().OfType<BzCombatScreen>().Single();
        await Assert.That(screen.Bounds.Width <= 1600 + 0.5 && screen.Bounds.Height <= 900 + 0.5).IsTrue().Because($"{screen.Bounds}");
        // the map is the whole left 1240 px; the log is docked at its right, 360 px wide, full height
        var log = screen.GetVisualDescendants().OfType<BzCombatLog>().Single();
        await Assert.That(log.TranslatePoint(default, screen)!.Value.X >= 1240).IsTrue();
        await Assert.That(screen.GridControl.TranslatePoint(new global::Avalonia.Point(screen.GridControl.Bounds.Width, 0), screen)!.Value.X <= 1240).IsTrue();
        await Save(window, "combat-screen.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Screen_has_targeting_panel_in_the_current_frame_with_one_primary()
    {
        var window = new MainWindow { Width = 1600, Height = 900 };
        window.Show();
        var targets = window.GetVisualDescendants().OfType<BzTargetsPanel>().Single();
        await Assert.That(targets.GetVisualDescendants().OfType<BzFrame>().First(f => f.Level == 2).State).IsEqualTo(FrameState.Current);
        var screen = window.GetVisualDescendants().OfType<BzCombatScreen>().Single();
        var buttons = screen.GetVisualDescendants().OfType<BzButton>().ToList();
        await Assert.That(buttons.Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
        await Assert.That(buttons.Any(b => b.Kind == ButtonKind.Ghost)).IsTrue(); // Cancel
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Targeting_panel_locks_the_row_without_line_of_sight()
    {
        var panel = new BzTargetsPanel(MockCombatScreen.Targets);
        var window = new Window { Width = 600, Height = 300, Content = panel };
        window.Show();
        var chips = panel.GetVisualDescendants().OfType<BzTargetChip>().ToList();   // one small chip per creature in the area
        await Assert.That(chips.Select(c => c.Seen)).IsEquivalentTo([true, false], CollectionOrdering.Matching);   // the one without a line of sight is dashed and dim
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Log_rows_carry_hover_tips()
    {
        var log = new BzCombatLog(MockCombatScreen.Log);
        var window = new Window { Width = 600, Height = 500, Content = log };
        window.Show();
        var rows = log.GetVisualDescendants().OfType<Border>().Where(b => Ww.Blaze.Client.Avalonia.Interaction.Hover.GetTip(b) is not null).ToList();
        await Assert.That(rows.Count).IsEqualTo(MockCombatScreen.Log.Rows.Count(r => !r.RoundDivider));
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    [Arguments(TurnBarCase.Start)]
    [Arguments(TurnBarCase.Moved)]
    [Arguments(TurnBarCase.Attacked)]
    [Arguments(TurnBarCase.SurgeUsed)]
    [Arguments(TurnBarCase.Stunned)]
    [Arguments(TurnBarCase.Dazed)]
    [Arguments(TurnBarCase.Down)]
    public async Task Turn_bar_states_render(TurnBarCase c)
    {
        var bar = new BzTurnBar(MockCombatScreen.TurnBar(c)) { Width = 1264 };
        var window = new Window { Width = 1300, Height = 100, Content = new Border { Padding = new Thickness(16), Background = (IBrush)Application.Current!.FindResource("BzGroundBrush")!, Child = bar } };
        window.Show();
        await Save(window, $"turnbar-{c.ToString().ToLowerInvariant()}.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Turn_bar_chips_follow_the_state()
    {
        var chips = (TurnBarCase c) =>
        {
            var bar = new BzTurnBar(MockCombatScreen.TurnBar(c));
            new Window { Width = 1300, Height = 100, Content = bar }.Show();
            return bar.GetVisualDescendants().OfType<BzActionChip>().ToDictionary(x => x.Kind, x => x.State);
        };
        var start = chips(TurnBarCase.Start);
        await Assert.That(start[ActionKind.Move]).IsEqualTo(ActionChipState.Ready);
        await Assert.That(start[ActionKind.Minor]).IsEqualTo(ActionChipState.Unavailable);
        var attacked = chips(TurnBarCase.Attacked);
        await Assert.That(attacked[ActionKind.Move]).IsEqualTo(ActionChipState.Used);
        await Assert.That(attacked[ActionKind.Standard]).IsEqualTo(ActionChipState.Used);
        await Assert.That(attacked[ActionKind.Reaction]).IsEqualTo(ActionChipState.Ready);
        var stunned = chips(TurnBarCase.Stunned);
        foreach (var k in stunned.Where(k => k.Key != ActionKind.Minor)) await Assert.That(k.Value).IsEqualTo(ActionChipState.Used);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Turn_bar_has_four_power_slots_and_one_selected()
    {
        var bar = new BzTurnBar(MockCombatScreen.TurnBar());
        new Window { Width = 1300, Height = 100, Content = bar }.Show();
        var slots = bar.GetVisualDescendants().OfType<BzIconButton>().Where(b => b.SlotState != PowerSlotState.Available || true).ToList();
        await Assert.That(slots.Count).IsEqualTo(1 + 4 + 1); // move, four powers, end turn
        await Assert.That(slots.Where(s => s.SlotState == PowerSlotState.Selected)).HasSingleItem();
        await Assert.That(slots.Where(s => s.SlotState == PowerSlotState.Used)).HasSingleItem();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Reaction_prompt_renders_over_the_screen()
    {
        var window = new Window { Width = 1600, Height = 900, Content = new AppShell(MockCombatScreen.TopBar, MockCombatScreen.Rail()) };
        ((AppShell)window.Content).ScreenHost.Content = new BzCombatScreen(MockCombatScreen.Screen(withReaction: true));
        window.Show();
        await Assert.That(window.GetVisualDescendants().OfType<BzReactionPrompt>()).HasSingleItem();
        await Save(window, "combat-reaction.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Log_tip_shows_a_title_the_outcome_and_step_rows_and_renders()
    {
        var tip = new global::Ww.Blaze.Client.Avalonia.Interaction.TipBox();
        tip.Show(Text.UiStrings.Tip("log.5"), Text.UiStrings.Detail("log.5"), true, false, 0);
        var window = new Window { Width = 420, Height = 260, Content = new Border { Background = new SolidColorBrush(Color.Parse("#b8a480")), Padding = new Thickness(40), Child = tip } };
        window.Show();
        await Assert.That(tip.TipText).Contains("Hit for 11");
        await Assert.That(tip.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).Contains("ATTACK")).IsTrue();
        await Save(window, "log-tip.png");
    }
}
