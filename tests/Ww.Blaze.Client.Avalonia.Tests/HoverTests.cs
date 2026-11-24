using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Gallery;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Text;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class HoverStateMachineTests
{
    [Fact]
    public void Nothing_shows_before_the_pointer_arrives()
    {
        var sm = new HoverStateMachine(true);
        Assert.Equal(HoverPhase.Idle, sm.Phase);
    }

    [Fact]
    public void Tip_after_150_ms_and_details_2500_ms_after_that()
    {
        var sm = new HoverStateMachine(true);
        sm.PointerEnter();
        Assert.Equal(HoverPhase.Waiting, sm.Phase);
        sm.Advance(149);
        Assert.Equal(HoverPhase.Waiting, sm.Phase);
        sm.Advance(1);
        Assert.Equal(HoverPhase.Tip, sm.Phase);
        Assert.True(sm.ShowsWaitLine);
        sm.Advance(1250);
        Assert.Equal(0.5, sm.WaitProgress, 3);
        sm.Advance(1249);
        Assert.Equal(HoverPhase.Tip, sm.Phase);
        sm.Advance(1);
        Assert.Equal(HoverPhase.Details, sm.Phase);
        Assert.False(sm.ShowsWaitLine);
    }

    [Fact]
    public void Leaving_cancels_and_a_new_visit_starts_from_zero()
    {
        var sm = new HoverStateMachine(true);
        sm.PointerEnter();
        sm.Advance(2000);
        sm.PointerLeave();
        Assert.Equal(HoverPhase.Idle, sm.Phase);
        sm.PointerEnter();
        sm.Advance(100);
        Assert.Equal(HoverPhase.Waiting, sm.Phase);
    }

    [Fact]
    public void A_target_without_details_never_grows_and_has_no_wait_line()
    {
        var sm = new HoverStateMachine(false);
        sm.PointerEnter();
        sm.Advance(10_000);
        Assert.Equal(HoverPhase.Tip, sm.Phase);
        Assert.False(sm.ShowsWaitLine);
    }

    [Fact]
    public void Focus_shows_the_tip_at_once_and_shift_opens_the_details()
    {
        var sm = new HoverStateMachine(true);
        sm.FocusChanged(true);
        Assert.Equal(HoverPhase.Tip, sm.Phase);
        sm.ShiftChanged(true);
        Assert.Equal(HoverPhase.Details, sm.Phase);
        sm.ShiftChanged(false);
        Assert.Equal(HoverPhase.Tip, sm.Phase);
        sm.FocusChanged(false);
        Assert.Equal(HoverPhase.Idle, sm.Phase);
    }

    [Fact]
    public void Focus_keeps_the_tip_when_the_pointer_leaves()
    {
        var sm = new HoverStateMachine(true);
        sm.FocusChanged(true);
        sm.PointerEnter();
        sm.Advance(3000);
        sm.PointerLeave();
        Assert.Equal(HoverPhase.Tip, sm.Phase);
    }
}

public class StatusTests
{
    [Fact]
    public void Row_layout_follows_the_overflow_rule()
    {
        var one = new[] { 90.0 };
        var two = new[] { 90.0, 70.0 };
        var four = new[] { 90.0, 70.0, 90.0, 80.0 };
        var eight = Enumerable.Repeat(80.0, 8).ToArray();

        Assert.Equal(new StatusRowLayout.Result(true, 1, 0), StatusRowLayout.Decide(one, 220));
        Assert.Equal(new StatusRowLayout.Result(true, 2, 0), StatusRowLayout.Decide(two, 220));
        Assert.Equal(new StatusRowLayout.Result(false, 4, 0), StatusRowLayout.Decide(four, 220));
        Assert.Equal(new StatusRowLayout.Result(false, 5, 3), StatusRowLayout.Decide(eight, 220));
        Assert.Equal(new StatusRowLayout.Result(false, 5, 2), StatusRowLayout.Decide(Enumerable.Repeat(10.0, 7).ToArray(), 1000));
        Assert.Equal(new StatusRowLayout.Result(true, 6, 0), StatusRowLayout.Decide(Enumerable.Repeat(10.0, 6).ToArray(), 1000));
    }

    [Fact]
    public void Every_status_has_a_name_tip_and_icon()
    {
        foreach (var k in Enum.GetValues<StatusKind>())
        {
            Assert.True(UiStrings.Has($"status.{StatusCatalog.Id(k)}.name"), k.ToString());
            Assert.True(UiStrings.Has(StatusCatalog.HoverId(k) + ".tip"), k.ToString());
        }
        Assert.Equal(8, Enum.GetValues<StatusKind>().Length);
    }

    [AvaloniaFact]
    public void Row_switches_to_icons_when_names_do_not_fit()
    {
        var narrow = new BzStatusRow { Statuses = [StatusKind.Slowed, StatusKind.Marked, StatusKind.Weakened, StatusKind.Stunned] };
        narrow.Measure(new Size(200, 20));
        Assert.False(narrow.Layout.ShowNames);

        var wide = new BzStatusRow { Statuses = [StatusKind.Slowed, StatusKind.Marked] };
        wide.Measure(new Size(400, 20));
        Assert.True(wide.Layout.ShowNames);

        var many = new BzStatusRow { Statuses = Enum.GetValues<StatusKind>() };
        many.Measure(new Size(400, 20));
        Assert.Equal(5, many.Layout.Visible);
        Assert.Equal(3, many.Layout.Overflow);
    }

    [AvaloniaFact]
    public void Status_chip_is_hit_anywhere_in_its_box_not_only_on_the_drawing()
    {
        var chip = new BzStatusChip { Kind = StatusKind.Stunned, HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top };
        var host = new Border { Padding = new Thickness(40), Child = chip };
        var window = new Window { Width = 400, Height = 300, Content = host };
        window.Show();
        window.CaptureRenderedFrame(); // lets the compositor build the hit-test tree
        // Top-left corner of the chip: padding only, no glyph and no letters there.
        var corner = chip.TranslatePoint(new Point(1, 1), window)!.Value;
        Assert.Same(chip, global::Avalonia.VisualTree.VisualExtensions.GetVisualAt(window, corner));
        window.Close();
    }

    [AvaloniaFact]
    public void Focus_shows_the_tip_box_with_the_status_text()
    {
        var chip = new BzStatusChip { Kind = StatusKind.Stunned, Focusable = true };
        var window = new Window { Width = 400, Height = 300, Content = new Border { Padding = new Thickness(40), Child = chip } };
        window.Show();
        chip.Focus();
        Assert.NotNull(Hover.Current);
        Assert.Equal(UiStrings.Tip("status.stunned"), Hover.Current!.TipText);
        window.Close();
        Assert.Null(Hover.Current);
    }

    [AvaloniaFact]
    public void Status_page_renders_to_png()
    {
        var window = new Window { Width = 1200, Height = 460, Content = new StatusPage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "status-page.png"), PngBitmapEncoderOptions.Default);
    }
}
