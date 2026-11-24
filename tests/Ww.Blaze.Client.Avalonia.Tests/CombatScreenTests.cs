using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class CombatScreenTests
{
    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [AvaloniaFact]
    public void Combat_screen_fits_the_screen_host_and_renders()
    {
        var window = new MainWindow { Width = 1600, Height = 900 };
        window.Show();
        var screen = window.GetVisualDescendants().OfType<BzCombatScreen>().Single();
        Assert.True(screen.Bounds.Width <= 1312 + 0.5 && screen.Bounds.Height <= 836 + 0.5, $"{screen.Bounds}");
        var content = screen.GetVisualDescendants().OfType<BzFrame>().Where(f => f.Level == 2).ToList();
        var gridFrame = content.First(f => f.Width == 780);
        Assert.Equal(780, gridFrame.Bounds.Width);
        Assert.Equal(636, gridFrame.Bounds.Height, 1);
        Save(window, "combat-screen.png");
    }

    [AvaloniaFact]
    public void Screen_has_targeting_panel_in_the_current_frame_with_one_primary()
    {
        var window = new MainWindow { Width = 1600, Height = 900 };
        window.Show();
        var targets = window.GetVisualDescendants().OfType<BzTargetsPanel>().Single();
        Assert.Equal(FrameState.Current, targets.GetVisualDescendants().OfType<BzFrame>().First(f => f.Level == 2).State);
        var screen = window.GetVisualDescendants().OfType<BzCombatScreen>().Single();
        var buttons = screen.GetVisualDescendants().OfType<BzButton>().ToList();
        Assert.Single(buttons, b => b.Kind == ButtonKind.Primary);
        Assert.Contains(buttons, b => b.Kind == ButtonKind.Ghost); // Cancel
    }

    [AvaloniaFact]
    public void Targeting_panel_locks_the_row_without_line_of_sight()
    {
        var panel = new BzTargetsPanel(MockCombatScreen.Targets);
        var window = new Window { Width = 600, Height = 300, Content = panel };
        window.Show();
        var rows = panel.GetVisualDescendants().OfType<BzFrame>().Where(f => f.Level == 1).ToList();
        Assert.Equal([FrameState.Normal, FrameState.Locked], rows.Select(r => r.State));
    }

    [AvaloniaFact]
    public void Log_rows_carry_hover_tips()
    {
        var log = new BzCombatLog(MockCombatScreen.Log);
        var window = new Window { Width = 600, Height = 500, Content = log };
        window.Show();
        var rows = log.GetVisualDescendants().OfType<Border>().Where(b => Ww.Blaze.Client.Avalonia.Interaction.Hover.GetTip(b) is not null).ToList();
        Assert.Equal(MockCombatScreen.Log.Rows.Count, rows.Count);
    }

    [AvaloniaTheory]
    [InlineData(TurnBarCase.Start)]
    [InlineData(TurnBarCase.Moved)]
    [InlineData(TurnBarCase.Attacked)]
    [InlineData(TurnBarCase.SurgeUsed)]
    [InlineData(TurnBarCase.Stunned)]
    [InlineData(TurnBarCase.Dazed)]
    [InlineData(TurnBarCase.Down)]
    public void Turn_bar_states_render(TurnBarCase c)
    {
        var bar = new BzTurnBar(MockCombatScreen.TurnBar(c)) { Width = 1264 };
        var window = new Window { Width = 1300, Height = 100, Content = new Border { Padding = new Thickness(16), Background = (IBrush)Application.Current!.FindResource("BzGroundBrush")!, Child = bar } };
        window.Show();
        Save(window, $"turnbar-{c.ToString().ToLowerInvariant()}.png");
    }

    [AvaloniaFact]
    public void Turn_bar_chips_follow_the_state()
    {
        var chips = (TurnBarCase c) =>
        {
            var bar = new BzTurnBar(MockCombatScreen.TurnBar(c));
            new Window { Width = 1300, Height = 100, Content = bar }.Show();
            return bar.GetVisualDescendants().OfType<BzActionChip>().ToDictionary(x => x.Kind, x => x.State);
        };
        var start = chips(TurnBarCase.Start);
        Assert.Equal(ActionChipState.Ready, start[ActionKind.Move]);
        Assert.Equal(ActionChipState.Unavailable, start[ActionKind.Minor]);
        var attacked = chips(TurnBarCase.Attacked);
        Assert.Equal(ActionChipState.Used, attacked[ActionKind.Move]);
        Assert.Equal(ActionChipState.Used, attacked[ActionKind.Standard]);
        Assert.Equal(ActionChipState.Ready, attacked[ActionKind.Reaction]);
        var stunned = chips(TurnBarCase.Stunned);
        Assert.All(stunned.Where(k => k.Key != ActionKind.Minor), k => Assert.Equal(ActionChipState.Used, k.Value));
    }

    [AvaloniaFact]
    public void Turn_bar_has_four_power_slots_and_one_selected()
    {
        var bar = new BzTurnBar(MockCombatScreen.TurnBar());
        new Window { Width = 1300, Height = 100, Content = bar }.Show();
        var slots = bar.GetVisualDescendants().OfType<BzIconButton>().Where(b => b.SlotState != PowerSlotState.Available || true).ToList();
        Assert.Equal(1 + 4 + 1, slots.Count); // move, four powers, end turn
        Assert.Single(slots, s => s.SlotState == PowerSlotState.Selected);
        Assert.Single(slots, s => s.SlotState == PowerSlotState.Used);
    }

    [AvaloniaFact]
    public void Reaction_prompt_renders_over_the_screen()
    {
        var window = new Window { Width = 1600, Height = 900, Content = new AppShell(MockCombatScreen.TopBar, MockCombatScreen.Rail()) };
        ((AppShell)window.Content).ScreenHost.Content = new BzCombatScreen(MockCombatScreen.Screen(withReaction: true));
        window.Show();
        Assert.Single(window.GetVisualDescendants().OfType<BzReactionPrompt>());
        Save(window, "combat-reaction.png");
    }
}
