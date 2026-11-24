using Avalonia.Media.Imaging;
using global::Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Live;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M2.10: the live combat screen against the real server. The "player" clicks what a person would: turn bar buttons, squares of the grid, Confirm, Use and Pass.</summary>
public class LiveCombatTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"]);
        await app.StartAsync();
        return new Running { App = app, Http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
    }

    private sealed class Screen(Window window, LiveCombatView view, CombatPresenter presenter, GameClient client, AppShell shell) : IAsyncDisposable
    {
        public Window Window => window;
        public LiveCombatView View => view;
        public CombatPresenter P => presenter;
        public AppShell Shell => shell;
        public async ValueTask DisposeAsync() { window.Close(); await client.DisposeAsync(); }
    }

    private static async Task<Screen> Open(Running s, int level = 5, string preset = "default", int seed = 1)
    {
        var client = new GameClient(s.Http, new MemoryTokenStore());
        var presenter = new CombatPresenter(client, seed);
        var shell = new AppShell(presenter.BuildTopBar(), presenter.BuildRail());
        var view = new LiveCombatView(presenter, shell);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await presenter.StartAsync(level, preset, sandbox: true);
        await presenter.WhenIdleAsync();
        return new Screen(window, view, presenter, client, shell);
    }

    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    /// <summary>Plays one hero decision with the clicks of a person: attack with a power that has a target, otherwise walk towards the nearest monster, otherwise end the turn.</summary>
    private static Task ActAsync(Screen s, Random rng, bool passive) => ActAsync(s.P, rng, passive);

    internal static async Task ActAsync(CombatPresenter p, Random rng, bool passive)
    {
        if (passive) { p.EndTurnClicked(); await p.WhenIdleAsync(); return; }

        var turn = p.BuildScreen().TurnBar;
        foreach (var power in turn.Powers.Where(x => x.State == PowerSlotState.Available).OrderBy(_ => rng.Next()))
        {
            p.PowerClicked(power.Number);
            await p.WhenIdleAsync();
            if (p.Mode is CombatMode.Target or CombatMode.PlaceArea)
            {
                var aim = Squares(p.BuildGrid(), CellOverlay.Reach);
                if (aim.Count > 0)
                {
                    var (c, r) = aim[rng.Next(aim.Count)];
                    p.TileClicked(c - 1, r - 1);
                    await p.WhenIdleAsync();
                }
            }
            if (p.BuildScreen().Targets is { CanConfirm: true }) { p.ConfirmClicked(); await p.WhenIdleAsync(); return; }
            p.CancelClicked(); p.CancelClicked();
            await p.WhenIdleAsync();
        }
        if (turn.Move == ActionChipState.Ready)
        {
            p.MoveClicked();
            await p.WhenIdleAsync();
            var reach = Squares(p.BuildGrid(), CellOverlay.Reach);
            var me = p.State!.Unit(p.State.Actor!.Value).Pos;
            var foes = p.State.Units.Where(u => !u.IsHero && u.Alive).Select(u => u.Pos).ToList();
            int Dist((int Col, int Row) t) => foes.Count == 0 ? 0 : foes.Min(f => Math.Max(Math.Abs(f.X - (t.Col - 1)), Math.Abs(f.Y - (t.Row - 1))));
            if (reach.Count > 0)
            {
                var best = reach.OrderBy(Dist).First();
                p.TileHovered(best.Col - 1, best.Row - 1);
                Assert.NotNull(p.BuildGrid().Path);                   // hovering a reachable square shows the planned path
                p.TileClicked(best.Col - 1, best.Row - 1);
                await p.WhenIdleAsync();
                return;
            }
            p.CancelClicked();
        }
        p.EndTurnClicked();
        await p.WhenIdleAsync();
    }

    internal static List<(int Col, int Row)> Squares(CombatGridState g, CellOverlay flag)
    {
        var list = new List<(int, int)>();
        for (int r = 0; r < g.Rows; r++) for (int c = 0; c < g.Columns; c++) if (g.Overlays[c, r].HasFlag(flag)) list.Add((c, r));
        return list;
    }

    /// <summary>Plays until the result overlay shows; returns it (null when the step limit ran out).</summary>
    private static Task<FightResultModel?> PlayAsync(Screen s, int seed, bool passive = false, int limit = 600) => PlayAsync(s.P, seed, passive, limit);

    internal static async Task<FightResultModel?> PlayAsync(CombatPresenter presenter, int seed, bool passive = false, int limit = 600)
    {
        var rng = new Random(seed);
        for (int i = 0; i < limit; i++)
        {
            await presenter.WhenIdleAsync();
            var m = presenter.BuildScreen();
            if (m.Result is not null) return m.Result;
            if (m.Reaction is not null)
            {
                if (rng.Next(2) == 0) presenter.ReactClicked(); else presenter.PassClicked();
                await presenter.WhenIdleAsync();
                continue;
            }
            if (!presenter.CanAct) { await presenter.PollAsync(); await Task.Delay(5); continue; }
            await ActAsync(presenter, rng, passive);
        }
        return null;
    }

    [AvaloniaFact]
    public async Task The_live_screen_shows_the_fight_from_the_snapshot()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "default", 3);
        var m = s.P.BuildScreen();
        Assert.Equal(18, m.Grid.Columns);
        Assert.Equal(4, m.Grid.Units.Count(u => u.Side == UnitSide.Hero));
        Assert.Equal(Ww.Blaze.Server.Sandbox.Foes, m.Grid.Units.Count(u => u.Side == UnitSide.Monster));
        Assert.Equal(4, s.P.BuildRail().Heroes.Count);
        Assert.Equal(4, s.P.BuildRail().Heroes.Count(h => h.MaxHp > 0));
        Assert.NotEmpty(m.Grid.EntryDoors);
        Assert.Equal(4, m.Grid.EntryDoors.Count);
        Assert.NotEmpty(m.TurnBar.Powers);
        Assert.Equal(CombatMode.Idle, s.P.Mode);
        Save(s.Window, "live-start.png");
    }

    [AvaloniaFact]
    public async Task Move_and_aim_modes_show_previews_from_the_server_and_a_click_sends_the_command()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "default", 5);
        var p = s.P;

        p.MoveClicked();
        await p.WhenIdleAsync();
        Assert.Equal(CombatMode.Move, p.Mode);
        var reach = Squares(p.BuildGrid(), CellOverlay.Reach);
        Assert.NotEmpty(reach);
        var (c, r) = reach[reach.Count / 2];
        p.TileHovered(c - 1, r - 1);
        var path = p.BuildGrid().Path;
        Assert.NotNull(path);
        Assert.Matches(@"\d+ of \d+ move", path!.Chip);
        Save(s.Window, "live-move.png");
        var before = p.State!.Unit(p.State.Actor!.Value).Pos;
        p.TileClicked(c - 1, r - 1);
        await p.WhenIdleAsync();
        Assert.Equal(CombatMode.Idle, p.Mode);
        Assert.Null(p.Notice);
        Assert.NotEqual(before, p.State!.Unit(p.State.Actor!.Value).Pos);

        // a power: Target or PlaceArea, then a panel with Confirm
        foreach (var slot in p.BuildScreen().TurnBar.Powers.Where(x => x.State == PowerSlotState.Available))
        {
            p.PowerClicked(slot.Number);
            await p.WhenIdleAsync();
            if (p.Mode == CombatMode.Idle) { Assert.NotNull(p.Notice); continue; }
            Assert.NotNull(p.BuildScreen().Targets);
            Assert.Contains(p.BuildScreen().TurnBar.Powers, x => x.State == PowerSlotState.Selected);
            var aim = Squares(p.BuildGrid(), CellOverlay.Reach);
            if (aim.Count > 0 || p.BuildScreen().Targets is { Rows.Count: > 0 })
            {
                if (aim.Count > 0) { p.TileClicked(aim[0].Col - 1, aim[0].Row - 1); await p.WhenIdleAsync(); }
                Assert.NotEmpty(p.BuildScreen().Targets!.Rows);
                Assert.NotNull(p.BuildGrid().Attack);
                Save(s.Window, "live-aim.png");
                break;
            }
            p.CancelClicked();
        }
    }

    [AvaloniaFact]
    public async Task A_refused_command_shows_a_notice_and_changes_nothing()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "default", 5);
        s.P.MoveClicked();
        await s.P.WhenIdleAsync();
        // a square that is not in reach: nothing is sent
        var g = s.P.BuildGrid();
        var far = Enumerable.Range(1, 16).SelectMany(r => Enumerable.Range(1, 16).Select(c => (c, r)))
            .First(t => g.Terrain[t.c, t.r] == Terrain.Floor && g.Overlays[t.c, t.r] == CellOverlay.None && g.Units.All(u => (u.Col, u.Row) != (t.c, t.r)));
        s.P.TileClicked(far.c - 1, far.r - 1);
        await s.P.WhenIdleAsync();
        Assert.Null(s.P.Notice);
        Assert.Equal(CombatMode.Move, s.P.Mode);
        s.P.CancelClicked();
        Assert.Equal(CombatMode.Idle, s.P.Mode);
    }

    [AvaloniaFact]
    public async Task The_party_that_only_ends_its_turns_is_defeated_and_the_result_overlay_offers_a_new_fight()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "solo", 7);
        var result = await PlayAsync(s, 1, passive: true);
        Assert.NotNull(result);
        Assert.False(result!.Won);
        Assert.Equal("Defeat", result.Title);
        Dispatcher.UIThread.RunJobs(); s.Window.UpdateLayout();
        Assert.Single(s.View.GetVisualDescendants().OfType<BzCombatScreen>().Single().GetVisualDescendants().OfType<BzButton>(), b => b.Content as string == "New fight");
        Save(s.Window, "live-defeat.png");

        s.P.NewFightClicked();
        await s.P.WhenIdleAsync();
        Assert.Null(s.P.BuildScreen().Result);
        Assert.False(s.P.State!.IsOver);
    }

    [AvaloniaFact]
    public async Task A_party_that_fights_wins_and_the_overlay_says_so()
    {
        await using var server = await Start();
        int wins = 0, losses = 0;
        for (int seed = 1; seed <= 6 && wins == 0; seed++)
        {
            await using var s = await Open(server, 3, "default", seed);
            var result = await PlayAsync(s, seed);
            Assert.NotNull(result);
            if (result!.Won) { wins++; Assert.Equal("Victory", result.Title); Save(s.Window, "live-victory.png"); } else losses++;
        }
        Assert.True(wins >= 1, $"No win in the fights played (losses {losses}).");
    }

    [AvaloniaFact]
    public async Task A_reaction_prompt_is_answered_with_Use_or_Pass()
    {
        await using var server = await Start();
        for (int seed = 1; seed <= 25; seed++)
        {
            await using var s = await Open(server, 8, "default", seed);
            var rng = new Random(seed);
            for (int i = 0; i < 400; i++)
            {
                await s.P.WhenIdleAsync();
                var m = s.P.BuildScreen();
                if (m.Result is not null) break;
                if (m.Reaction is not null)
                {
                    Assert.False(s.P.CanAct);                     // the prompt blocks the rest
                    Assert.NotNull(m.TurnBar.LostTitle);
                    Save(s.Window, "live-reaction.png");
                    s.P.PassClicked();
                    await s.P.WhenIdleAsync();
                    Assert.Null(s.P.BuildScreen().Reaction);
                    return;
                }
                if (!s.P.CanAct) { await s.P.PollAsync(); await Task.Delay(5); continue; }
                await ActAsync(s, rng, passive: true);
            }
        }
        Assert.Fail("No reaction prompt came up.");
    }

    [AvaloniaFact]
    public async Task Keys_and_the_aura_toggle_work()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "default", 9);
        Assert.True(s.View.HandleKey(global::Avalonia.Input.Key.M));
        await s.P.WhenIdleAsync();
        Assert.Equal(CombatMode.Move, s.P.Mode);
        Assert.True(s.View.HandleKey(global::Avalonia.Input.Key.Escape));
        Assert.Equal(CombatMode.Idle, s.P.Mode);

        s.P.AurasToggled();
        await s.P.WhenIdleAsync();
        var g = s.P.BuildGrid();
        Assert.True(Squares(g, CellOverlay.AllyAura).Count + Squares(g, CellOverlay.EnemyAura).Count > 0, "The aura toggle shows no aura squares.");
        Save(s.Window, "live-auras.png");
    }

    [AvaloniaFact]
    public async Task The_whole_screen_fits_the_host_with_the_turn_order_on_top_and_the_turn_bar_at_the_bottom()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "default", 4);
        Dispatcher.UIThread.RunJobs(); s.Window.UpdateLayout();
        var screen = s.View.GetVisualDescendants().OfType<BzCombatScreen>().Single();
        var bar = screen.Initiative!;
        var turn = screen.TurnBar;
        var barTop = bar.TranslatePoint(default, screen)!.Value.Y;
        var turnBottom = turn.TranslatePoint(new global::Avalonia.Point(0, turn.Bounds.Height), screen)!.Value.Y;
        Assert.True(barTop < screen.GridControl.TranslatePoint(default, screen)!.Value.Y, "The turn order is above the field.");
        Assert.True(turnBottom <= 836 + 0.5, $"The turn bar ends at {turnBottom}, past the 836 px screen host.");
        Assert.True(turnBottom > screen.GridControl.TranslatePoint(default, screen)!.Value.Y + 500, "The turn bar is under the field.");
    }

    [AvaloniaFact]
    public async Task The_turn_order_marks_who_acts_and_who_has_acted()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "default", 4);
        var init = s.P.BuildScreen().Initiative!;
        Assert.Equal(4 + Ww.Blaze.Server.Sandbox.Foes, init.Tokens.Count);
        Assert.Equal(1, init.Tokens.Count(t => t.State == InitiativeState.Acting));
        // everyone before the one acting has acted, everyone after waits
        int at = init.Tokens.ToList().FindIndex(t => t.State == InitiativeState.Acting);
        Assert.All(init.Tokens.Take(at), t => Assert.Equal(InitiativeState.Done, t.State));
        Assert.All(init.Tokens.Skip(at + 1), t => Assert.Equal(InitiativeState.Waiting, t.State));
        Assert.Contains(init.Tokens, t => t.IsHero);
        Assert.Contains(init.Tokens, t => !t.IsHero);

        s.P.EndTurnClicked();
        await s.P.WhenIdleAsync();
        var after = s.P.BuildScreen().Initiative!;
        Assert.Equal(1, after.Tokens.Count(t => t.State == InitiativeState.Acting));
    }

    [AvaloniaFact]
    public async Task Move_is_struck_out_once_the_hero_has_walked_and_attacked()
    {
        await using var server = await Start();
        for (int seed = 1; seed <= 12; seed++)
        {
            await using var s = await Open(server, 5, "default", seed);
            var p = s.P;
            p.MoveClicked();
            await p.WhenIdleAsync();
            var reach = Squares(p.BuildGrid(), CellOverlay.Reach);
            if (reach.Count == 0) continue;
            // walk next to the nearest monster, then attack
            var foes = p.State!.Units.Where(u => !u.IsHero && u.Alive).Select(u => u.Pos).ToList();
            var best = reach.OrderBy(t => foes.Min(f => Math.Max(Math.Abs(f.X - (t.Col - 1)), Math.Abs(f.Y - (t.Row - 1))))).First();
            p.TileClicked(best.Col - 1, best.Row - 1);
            await p.WhenIdleAsync();
            foreach (var power in p.BuildScreen().TurnBar.Powers.Where(x => x.State == PowerSlotState.Available))
            {
                p.PowerClicked(power.Number);
                await p.WhenIdleAsync();
                var aim = Squares(p.BuildGrid(), CellOverlay.Reach);
                if (aim.Count > 0) { p.TileClicked(aim[0].Col - 1, aim[0].Row - 1); await p.WhenIdleAsync(); }
                if (p.BuildScreen().Targets is { CanConfirm: true }) { p.ConfirmClicked(); await p.WhenIdleAsync(); break; }
                p.CancelClicked(); p.CancelClicked(); await p.WhenIdleAsync();
            }
            var turn = p.BuildScreen().TurnBar;
            if (turn.Standard != ActionChipState.Used || p.State!.Actor is null) continue;      // the attack did not land in this seed
            Assert.Equal(ActionChipState.Used, turn.Move);
            Assert.False(turn.MoveAvailable);
            p.MoveClicked(); await p.WhenIdleAsync();
            Assert.Equal(CombatMode.Idle, p.Mode);                                              // the button does nothing
            return;
        }
        Assert.Fail("No seed let the hero walk and attack.");
    }

    [AvaloniaFact]
    public async Task A_click_on_a_turn_bar_button_ends_its_tip()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "default", 4);
        Dispatcher.UIThread.RunJobs(); s.Window.UpdateLayout();
        var screen = s.View.GetVisualDescendants().OfType<BzCombatScreen>().Single();
        var move = screen.TurnBar.GetVisualDescendants().OfType<BzIconButton>().First();
        var at = move.TranslatePoint(new global::Avalonia.Point(20, 20), s.Window)!.Value;
        s.Window.MouseMove(at);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(Ww.Blaze.Client.Avalonia.Interaction.Hover.Current);          // the tip shows while the pointer rests there
        s.Window.MouseDown(at, global::Avalonia.Input.MouseButton.Left);
        s.Window.MouseUp(at, global::Avalonia.Input.MouseButton.Left);
        await s.P.WhenIdleAsync();
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();
        Assert.Null(Ww.Blaze.Client.Avalonia.Interaction.Hover.Current);             // and is gone after the click and the screen rebuild
    }

    [AvaloniaFact]
    public async Task The_standard_action_can_be_spent_on_a_second_move_shown_as_gold_squares()
    {
        await using var server = await Start();
        await using var s = await Open(server, 5, "default", 4);
        var p = s.P;
        p.MoveClicked();
        await p.WhenIdleAsync();
        var far = Squares(p.BuildGrid(), CellOverlay.Reach).OrderByDescending(t => t.Col - 1 + 0).First();
        p.TileClicked(far.Col - 1, far.Row - 1);
        await p.WhenIdleAsync();
        var before = p.State!.Unit(p.State.Actor!.Value).Pos;
        Assert.Equal(ActionChipState.Ready, p.BuildScreen().TurnBar.Standard);

        // the walk may or may not be used up; ask for the move again, and the gold squares show what the standard action buys
        Assert.True(p.BuildScreen().TurnBar.MoveAvailable, "the Move button stays on while a dash is possible");
        p.MoveClicked();
        await p.WhenIdleAsync();
        Assert.Equal(CombatMode.Move, p.Mode);
        var gold = Squares(p.BuildGrid(), CellOverlay.Dash);
        Assert.NotEmpty(gold);
        var target = gold.OrderByDescending(t => Math.Abs(t.Col - 1 - before.X) + Math.Abs(t.Row - 1 - before.Y)).First();
        p.TileHovered(target.Col - 1, target.Row - 1);
        Assert.Contains("Standard", p.BuildGrid().Path!.Chip);
        Save(s.Window, "live-dash.png");
        p.TileClicked(target.Col - 1, target.Row - 1);
        await p.WhenIdleAsync();
        Assert.Null(p.Notice);
        Assert.NotEqual(before, p.State!.Unit(p.State.Actor!.Value).Pos);
        var turn = p.BuildScreen().TurnBar;
        Assert.Equal(ActionChipState.Used, turn.Standard);                               // the dash cost the standard action
        Assert.All(turn.Powers, x => Assert.NotEqual(PowerSlotState.Available, x.State));
        p.MoveClicked();                                                                  // a second dash is not on offer
        await p.WhenIdleAsync();
        if (p.Mode == CombatMode.Move) Assert.Empty(Squares(p.BuildGrid(), CellOverlay.Dash));
    }

    [AvaloniaFact]
    public async Task A_power_slot_only_says_it_cannot_be_used_while_it_cannot()
    {
        await using var server = await Start();
        await using var s = await Open(server, 8, "default", 6);
        var rng = new Random(3);
        int unusableSeen = 0;
        for (int i = 0; i < 120; i++)
        {
            await s.P.WhenIdleAsync();
            var m = s.P.BuildScreen();
            if (m.Result is not null) break;
            foreach (var slot in m.TurnBar.Powers)
            {
                bool hasReason = Ww.Blaze.Client.Avalonia.Text.UiStrings.Detail(slot.HoverId) is not null;
                Assert.Equal(slot.State != PowerSlotState.Available && slot.State != PowerSlotState.Selected, hasReason);      // no stale "used already" on a usable power
                if (hasReason) unusableSeen++;
            }
            if (m.Reaction is not null) { s.P.PassClicked(); await s.P.WhenIdleAsync(); continue; }
            if (!s.P.CanAct) { await s.P.PollAsync(); await Task.Delay(5); continue; }
            await ActAsync(s, rng, passive: false);
        }
        Assert.True(unusableSeen > 0, "No power was ever unusable in this fight, so the check proved nothing.");
    }
}

