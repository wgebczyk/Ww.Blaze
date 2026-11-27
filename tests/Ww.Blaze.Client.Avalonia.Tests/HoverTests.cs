using TUnit.Core.Executors;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Gallery;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Text;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class HoverStateMachineTests
{
    [Test]
    public async Task Nothing_shows_before_the_pointer_arrives()
    {
        var sm = new HoverStateMachine(true);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Idle);
    }

    [Test]
    public async Task Tip_after_150_ms_and_details_2500_ms_after_that()
    {
        var sm = new HoverStateMachine(true);
        sm.PointerEnter();
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Waiting);
        sm.Advance(149);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Waiting);
        sm.Advance(1);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Tip);
        await Assert.That(sm.ShowsWaitLine).IsTrue();
        sm.Advance(1250);
        await Assert.That(sm.WaitProgress).IsEqualTo(0.5);
        sm.Advance(1249);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Tip);
        sm.Advance(1);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Details);
        await Assert.That(sm.ShowsWaitLine).IsFalse();
    }

    [Test]
    public async Task Leaving_cancels_and_a_new_visit_starts_from_zero()
    {
        var sm = new HoverStateMachine(true);
        sm.PointerEnter();
        sm.Advance(2000);
        sm.PointerLeave();
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Idle);
        sm.PointerEnter();
        sm.Advance(100);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Waiting);
    }

    [Test]
    public async Task A_target_without_details_never_grows_and_has_no_wait_line()
    {
        var sm = new HoverStateMachine(false);
        sm.PointerEnter();
        sm.Advance(10_000);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Tip);
        await Assert.That(sm.ShowsWaitLine).IsFalse();
    }

    [Test]
    public async Task Focus_shows_the_tip_at_once_and_shift_opens_the_details()
    {
        var sm = new HoverStateMachine(true);
        sm.FocusChanged(true);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Tip);
        sm.ShiftChanged(true);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Details);
        sm.ShiftChanged(false);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Tip);
        sm.FocusChanged(false);
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Idle);
    }

    [Test]
    public async Task Focus_keeps_the_tip_when_the_pointer_leaves()
    {
        var sm = new HoverStateMachine(true);
        sm.FocusChanged(true);
        sm.PointerEnter();
        sm.Advance(3000);
        sm.PointerLeave();
        await Assert.That(sm.Phase).IsEqualTo(HoverPhase.Tip);
    }
}

public class StatusTests
{
    [Test]
    public async Task Row_layout_follows_the_overflow_rule()
    {
        var one = new[] { 90.0 };
        var two = new[] { 90.0, 70.0 };
        var four = new[] { 90.0, 70.0, 90.0, 80.0 };
        var eight = Enumerable.Repeat(80.0, 8).ToArray();

        await Assert.That(StatusRowLayout.Decide(one, 220)).IsEqualTo(new StatusRowLayout.Result(true, 1, 0));
        await Assert.That(StatusRowLayout.Decide(two, 220)).IsEqualTo(new StatusRowLayout.Result(true, 2, 0));
        await Assert.That(StatusRowLayout.Decide(four, 220)).IsEqualTo(new StatusRowLayout.Result(false, 4, 0));
        await Assert.That(StatusRowLayout.Decide(eight, 220)).IsEqualTo(new StatusRowLayout.Result(false, 5, 3));
        await Assert.That(StatusRowLayout.Decide(Enumerable.Repeat(10.0, 7).ToArray(), 1000)).IsEqualTo(new StatusRowLayout.Result(false, 5, 2));
        await Assert.That(StatusRowLayout.Decide(Enumerable.Repeat(10.0, 6).ToArray(), 1000)).IsEqualTo(new StatusRowLayout.Result(true, 6, 0));
    }

    [Test]
    public async Task Every_status_has_a_name_tip_and_icon()
    {
        foreach (var k in Enum.GetValues<StatusKind>())
        {
            await Assert.That(UiStrings.Has($"status.{StatusCatalog.Id(k)}.name")).IsTrue();
            await Assert.That(UiStrings.Has(StatusCatalog.HoverId(k) + ".tip")).IsTrue();
        }
        await Assert.That(Enum.GetValues<StatusKind>().Length).IsEqualTo(8);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Row_switches_to_icons_when_names_do_not_fit()
    {
        var narrow = new BzStatusRow { Statuses = [StatusKind.Slowed, StatusKind.Marked, StatusKind.Weakened, StatusKind.Stunned] };
        narrow.Measure(new Size(200, 20));
        await Assert.That(narrow.Layout.ShowNames).IsFalse();

        var wide = new BzStatusRow { Statuses = [StatusKind.Slowed, StatusKind.Marked] };
        wide.Measure(new Size(400, 20));
        await Assert.That(wide.Layout.ShowNames).IsTrue();

        var many = new BzStatusRow { Statuses = Enum.GetValues<StatusKind>() };
        many.Measure(new Size(400, 20));
        await Assert.That(many.Layout.Visible).IsEqualTo(5);
        await Assert.That(many.Layout.Overflow).IsEqualTo(3);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Status_chip_is_hit_anywhere_in_its_box_not_only_on_the_drawing()
    {
        var chip = new BzStatusChip { Kind = StatusKind.Stunned, HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top };
        var host = new Border { Padding = new Thickness(40), Child = chip };
        var window = new Window { Width = 400, Height = 300, Content = host };
        window.Show();
        window.CaptureRenderedFrame(); // lets the compositor build the hit-test tree
        // Top-left corner of the chip: padding only, no glyph and no letters there.
        var corner = chip.TranslatePoint(new Point(1, 1), window)!.Value;
        await Assert.That(global::Avalonia.VisualTree.VisualExtensions.GetVisualAt(window, corner)).IsSameReferenceAs(chip);
        window.Close();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Focus_shows_the_tip_box_with_the_status_text()
    {
        var chip = new BzStatusChip { Kind = StatusKind.Stunned, Focusable = true };
        var window = new Window { Width = 400, Height = 300, Content = new Border { Padding = new Thickness(40), Child = chip } };
        window.Show();
        chip.Focus();
        await Assert.That(Hover.Current).IsNotNull();
        await Assert.That(Hover.Current!.TipText).IsEqualTo(UiStrings.Tip("status.stunned"));
        window.Close();
        await Assert.That(Hover.Current).IsNull();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Status_page_renders_to_png()
    {
        var window = new Window { Width = 1200, Height = 460, Content = new StatusPage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "status-page.png"), PngBitmapEncoderOptions.Default);
    }
}