using Ww.Blaze.Client.Avalonia.Live;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>The combat screen's choosing state and its shared operation runner, without a server (review 2026-12-07, C4 and C6).</summary>
public class CombatTargetingTests
{
    // a line of squares east from the hero at (0,0): (1,0) costs 1, (2,0) costs 2, (3,0) only by dashing
    private static MovePreviewReply Reach() => new(0, 0, 1, 2,
    [
        new MoveTileDto(new Square(0, 0), 0, null, true),
        new MoveTileDto(new Square(1, 0), 1, new Square(0, 0), true),
        new MoveTileDto(new Square(2, 0), 2, new Square(1, 0), true),
    ]);

    private static MovePreviewReply DashReach() => new(0, 0, 1, 4,
    [
        new MoveTileDto(new Square(0, 0), 0, null, true),
        new MoveTileDto(new Square(1, 0), 1, new Square(0, 0), true),
        new MoveTileDto(new Square(2, 0), 2, new Square(1, 0), true),
        new MoveTileDto(new Square(3, 0), 3, new Square(2, 0), true),
    ]);

    private static PowerStateDto Slot(string id = "strike") => new(id, null, "Strike", "Melee", "AtWill", false, true, null);

    private static PowerOptionDto On(int unit) => new(unit, null, true, [new AffectedDto(unit, true, 0.6, 4, 9, 0, [])]);

    private static PowerPreviewReply Single(params PowerOptionDto[] options) => new(0, 0, "strike", null, "single", true, null, 1, null, false, options);

    private static UnitState Foe(int id, int x, int y) => new() { Id = id, Pos = new Square(x, y), Alive = true, Name = "Brute" };

    [Test]
    public async Task A_path_leads_from_the_hero_to_the_square_and_leaves_the_start_out()
    {
        var path = CombatTargeting.PathIn(Reach(), new Square(2, 0));
        await Assert.That(path).IsNotNull();
        await Assert.That(path!).IsEquivalentTo(new[] { new Square(1, 0), new Square(2, 0) });
        await Assert.That(CombatTargeting.PathIn(Reach(), new Square(0, 0))).IsNull();   // the hero's own square is no move
        await Assert.That(CombatTargeting.PathIn(Reach(), new Square(5, 5))).IsNull();
    }

    [Test]
    public async Task A_click_in_reach_walks_and_one_past_it_dashes()
    {
        var t = new CombatTargeting();
        t.StartMove(Reach(), DashReach());

        await Assert.That(t.Click([], new Square(2, 0), out var walk)).IsEqualTo(TileClick.Walk);
        await Assert.That(walk!.Count).IsEqualTo(2);
        await Assert.That(t.Click([], new Square(3, 0), out var dash)).IsEqualTo(TileClick.Dash);
        await Assert.That(dash!.Count).IsEqualTo(3);
        await Assert.That(t.Click([], new Square(9, 9), out _)).IsEqualTo(TileClick.None);
    }

    [Test]
    public async Task Clicking_a_creature_aims_the_power_and_cancel_steps_back_once()
    {
        var t = new CombatTargeting();
        await Assert.That(t.StartPower(Slot(), Single(On(7)))).IsTrue();
        await Assert.That(t.Mode).IsEqualTo(CombatMode.Target);

        await Assert.That(t.Click([Foe(7, 1, 0)], new Square(1, 0), out _)).IsEqualTo(TileClick.Aimed);
        await Assert.That(t.Aimed?.Target).IsEqualTo(7);

        t.Cancel();      // back to choosing, the power still picked
        await Assert.That(t.Aimed).IsNull();
        await Assert.That(t.Mode).IsEqualTo(CombatMode.Target);

        t.Cancel();      // nothing chosen
        await Assert.That(t.Mode).IsEqualTo(CombatMode.Idle);
        await Assert.That(t.PowerSlot).IsNull();
    }

    [Test]
    public async Task A_power_with_nothing_to_aim_at_is_refused_unless_it_can_be_walked_up_to()
    {
        var t = new CombatTargeting();
        var ray = new PowerPreviewReply(0, 0, "ray", null, "line", true, null, 5, null, false, []);
        await Assert.That(t.StartPower(Slot("ray"), ray)).IsFalse();
        await Assert.That(t.Mode).IsEqualTo(CombatMode.Idle);

        await Assert.That(t.StartPower(Slot(), Single())).IsTrue();     // a single power out of reach: the pointer shows where to walk
        await Assert.That(t.Mode).IsEqualTo(CombatMode.Target);
    }

    [Test]
    public async Task A_far_target_is_picked_then_another_square_to_stand_on_is_chosen()
    {
        var t = new CombatTargeting();
        t.StartPower(Slot(), Single());
        var at = new Square(6, 0);
        var approach = new ApproachPreviewReply(0, 0, "strike", at, 1, false, 0, 6,
            [new MoveTileDto(new Square(5, 0), 5, null, true), new MoveTileDto(new Square(5, 1), 5, null, true), new MoveTileDto(new Square(4, 0), 4, null, true)]);

        t.HoverAt(6, 0);
        await Assert.That(t.ApproachArrived("other-power", at, approach)).IsFalse();     // the power moved on meanwhile
        await Assert.That(t.ApproachArrived("strike", at, approach)).IsTrue();
        await Assert.That(t.ShownApproach()).IsEqualTo(approach);

        // where to stand by default: the cheapest square the server offered
        await Assert.That(t.Click([Foe(7, 6, 0)], at, out _)).IsEqualTo(TileClick.FarPicked);
        await Assert.That(t.FarStand).IsEqualTo(new Square(4, 0));

        await Assert.That(t.Click([Foe(7, 6, 0)], new Square(5, 1), out _)).IsEqualTo(TileClick.StandChosen);
        await Assert.That(t.FarStand).IsEqualTo(new Square(5, 1));

        t.Cancel();      // drops the far pick, keeps the power
        await Assert.That(t.FarSel).IsNull();
        await Assert.That(t.Mode).IsEqualTo(CombatMode.Target);
    }

    [Test]
    public async Task Moving_the_pointer_off_the_square_drops_its_approach()
    {
        var t = new CombatTargeting();
        t.StartPower(Slot(), Single());
        var at = new Square(6, 0);
        t.HoverAt(6, 0);
        t.ApproachArrived("strike", at, new ApproachPreviewReply(0, 0, "strike", at, 1, false, 2, 6, []));

        await Assert.That(t.HoverAt(6, 0)).IsFalse();       // the same square: nothing changes
        await Assert.That(t.DropStaleApproach()).IsFalse();
        await Assert.That(t.HoverAt(3, 3)).IsTrue();
        await Assert.That(t.DropStaleApproach()).IsTrue();
        await Assert.That(t.Approach).IsNull();
    }

    [Test]
    public async Task The_best_blast_takes_in_the_creature_and_the_most_others()
    {
        var small = new PowerOptionDto(null, new Square(1, 0), true, [new AffectedDto(7, true, 0.5, 1, 2, 0, [])]);
        var big = new PowerOptionDto(null, new Square(1, 1), true, [new AffectedDto(7, true, 0.5, 1, 2, 0, []), new AffectedDto(8, true, 0.5, 1, 2, 0, [])]);
        var without = new PowerOptionDto(null, new Square(0, 1), true, [new AffectedDto(8, true, 0.5, 1, 2, 0, []), new AffectedDto(9, true, 0.5, 1, 2, 0, []), new AffectedDto(10, true, 0.5, 1, 2, 0, [])]);
        var blast = new PowerPreviewReply(0, 0, "blast", null, "blast", true, null, 3, null, false, [small, big, without]);

        await Assert.That(CombatTargeting.BestBlast(blast, 7)?.Origin).IsEqualTo(new Square(1, 1));
        await Assert.That(CombatTargeting.BestBlast(blast, 42)).IsNull();
    }

    [Test]
    public async Task An_unexpected_failure_becomes_the_notice_and_the_operation_does_not_throw()
    {
        string? notice = null;
        int redraws = 0;
        var ui = new UiCommand(n => notice = n, () => redraws++);

        await ui.RunAsync(() => throw new NullReferenceException("boom"));
        await Assert.That(notice).IsEqualTo("Something went wrong: boom");
        await Assert.That(redraws).IsEqualTo(1);
        await Assert.That(ui.Busy).IsFalse();

        await ui.RunAsync(() => throw new TimeoutException());
        await Assert.That(notice).IsEqualTo("The server did not answer.");
    }

    [Test]
    public async Task Operations_run_one_at_a_time_and_a_failing_redraw_does_not_throw()
    {
        string? notice = null;
        var ui = new UiCommand(n => notice = n, () => throw new InvalidCastException("view"), announceStart: true);
        var gate = new TaskCompletionSource();
        int order = 0, first = 0, second = 0;

        var a = ui.RunAsync(async () => { await gate.Task; first = ++order; });
        var b = ui.RunAsync(() => { second = ++order; return Task.CompletedTask; });
        await Assert.That(ui.Busy).IsTrue();
        gate.SetResult();
        await Task.WhenAll(a, b);

        await Assert.That(first).IsEqualTo(1);
        await Assert.That(second).IsEqualTo(2);
        await Assert.That(ui.Busy).IsFalse();
        await Assert.That(notice).IsEqualTo("Something went wrong: view");
    }

    [Test]
    public async Task Inspected_enemy_draws_movement_contour_in_idle_mode_and_clears_on_mode_change()
    {
        var t = new CombatTargeting();
        var map = new MapDto(8, Enumerable.Repeat("........", 8).ToArray(), 0, []);
        var heroDto = new UnitDto(0, true, "hero", "Hero", 1, new Square(0, 0), 20, 20, true, false, 6, new DefensesDto(15, 12, 12, 12), [], [], [], [], false, false);
        var foeDto = new UnitDto(1, false, "foe", "Foe", 1, new Square(4, 4), 20, 20, true, false, 6, new DefensesDto(15, 12, 12, 12), [], [], [], [], false, false);
        var st = CombatState.From(new CombatSnapshot(0, 0, map, "west", 1, [heroDto, foeDto], [0, 1], 0, null, null, null, null, [], 0));
        var hero = st.Unit(0);

        t.InspectedUnit = (1, false, [new Square(4, 4), new Square(4, 5), new Square(5, 4)]);
        var g = new CombatGridState(10, 10);
        t.Draw(g, st, hero);
        await Assert.That(g.EnemyMoveContour).Contains((5, 5));
        await Assert.That(g.EnemyMoveContour).Contains((5, 6));
        await Assert.That(g.EnemyMoveContour).Contains((6, 5));

        t.HoveredUnit = (0, true, [new Square(0, 0), new Square(1, 0)]);
        var gHover = new CombatGridState(10, 10);
        t.Draw(gHover, st, hero);
        await Assert.That(gHover.AllyMoveContour).Contains((1, 1));
        await Assert.That(gHover.AllyMoveContour).Contains((2, 1));
        await Assert.That(gHover.EnemyMoveContour).IsEmpty();

        t.Cancel();
        await Assert.That(t.InspectedUnit).IsNull();
        await Assert.That(t.HoveredUnit).IsNull();
        var g2 = new CombatGridState(10, 10);
        t.Draw(g2, st, hero);
        await Assert.That(g2.EnemyMoveContour).IsEmpty();
    }

    [Test]
    public async Task Known_flag_propagates_from_unit_dto_to_unit_state()
    {
        var foeDto = new UnitDto(1, false, "foe", "Foe", 1, new Square(4, 4), 20, 20, true, false, 6, new DefensesDto(15, 12, 12, 12), [], [], [], [], false, false, Known: true);
        var state = UnitState.From(foeDto);
        await Assert.That(state.Known).IsTrue();
    }
}
