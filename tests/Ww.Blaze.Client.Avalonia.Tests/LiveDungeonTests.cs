using Avalonia.Media.Imaging;
using global::Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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
using Ww.Blaze.Protocol;
using Ww.Blaze.Rules;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M3.5: the live Dungeon screen against the real server. The "player" clicks what a person would: rooms on the map, Spend surges and a hero, Leave level twice, Continue after a fight.</summary>
public class LiveDungeonTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start(ISaveStore? store = null)
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], store);
        await app.StartAsync();
        return new Running { App = app, Http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
    }

    private sealed class Game(Window window, LiveGameView view, CombatPresenter combat, DungeonPresenter dungeon, GameClient client, AppShell shell) : IAsyncDisposable
    {
        public Window Window => window;
        public LiveGameView View => view;
        public CombatPresenter Combat => combat;
        public DungeonPresenter Dungeon => dungeon;
        public GameClient Client => client;
        public AppShell Shell => shell;
        public async ValueTask DisposeAsync() { window.Close(); await client.DisposeAsync(); }

        /// <summary>Waits for what a click started and runs the UI jobs it posted (the screen swap).</summary>
        public async Task SettleAsync()
        {
            await dungeon.WhenIdleAsync();
            await combat.WhenIdleAsync();
            Dispatcher.UIThread.RunJobs();
            await dungeon.WhenIdleAsync();
            await combat.WhenIdleAsync();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static async Task<Game> Open(Running s, int level = 3, string preset = "default", int rooms = 8, int seed = 1, string? token = null)
    {
        var client = new GameClient(s.Http, new MemoryTokenStore(token));
        var combat = new CombatPresenter(client, seed);
        var dungeon = new DungeonPresenter(client, seed);
        var shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
        var view = new LiveGameView(client, shell, combat, dungeon);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await view.StartAsync(level, preset, rooms);
        var game = new Game(window, view, combat, dungeon, client, shell);
        await game.SettleAsync();
        return game;
    }

    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [AvaloniaFact]
    public async Task A_level_opens_on_the_dungeon_screen_with_the_start_room_and_its_neighbours()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        var m = g.Dungeon.BuildScreen();
        var rooms = m.Map.Map.Rooms;
        Assert.Single(rooms, r => r.Visibility == RoomVisibility.Visited && r.HasParty && r.Kind == Ww.Blaze.Client.Avalonia.Models.RoomKind.Start);
        Assert.True(rooms.Count(r => r.Visibility == RoomVisibility.Seen) >= 1);
        Assert.All(rooms.Where(r => r.Visibility == RoomVisibility.Seen), r => Assert.True(r.CanEnter));
        Assert.True(m.Map.Map.FogOn);
        Assert.Equal(m.Surges.Max, m.Surges.Left);
        Assert.Equal(0, m.BossDoor.Cleared);
        Assert.Equal(6, m.BossDoor.Needed);

        var rail = g.Dungeon.BuildRail();
        Assert.Equal(4, rail.Heroes.Count);
        Assert.Equal("Surge pool", rail.Footer.Label);
        Assert.Equal(m.Surges.Max.ToString(), rail.Footer.Value);
        Assert.NotNull(g.Dungeon.BuildTopBar().LootLabel);

        // the screen on the window is the Dungeon screen with the map control
        Assert.NotNull(g.View.DungeonView.Screen);
        Assert.Contains(g.View.DungeonView.Screen!.GetVisualDescendants(), v => v is BzDungeonMap);
        Save(g.Window, "live-dungeon-start.png");
    }

    [AvaloniaFact]
    public async Task Clicking_a_room_starts_its_fight_and_the_fight_ends_back_on_the_map()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 4);

        var room = g.Dungeon.BuildScreen().Map.Map.Rooms.First(r => r.CanEnter);
        g.Dungeon.RoomClicked(room.Id);
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Combat, g.View.Current);
        Assert.NotNull(g.View.CombatView.Screen);
        Assert.Equal(4, g.Combat.BuildScreen().Grid.Units.Count(u => u.Side == UnitSide.Hero));
        Assert.Contains("Fight", g.Combat.BuildTopBar().Breadcrumb);
        Save(g.Window, "live-dungeon-fight.png");

        var result = await LiveCombatTests.PlayAsync(g.Combat, 4);
        Assert.NotNull(result);
        Assert.Equal("Continue", g.Combat.BuildScreen().Result!.ButtonText);

        g.Combat.NewFightClicked();      // the overlay's button: Continue
        await g.SettleAsync();
        Assert.Equal(result!.Won ? ClientScreen.Dungeon : ClientScreen.Result, g.View.Current);
        var m = g.Dungeon.BuildScreen();
        if (result.Won)
        {
            Assert.Equal(1, m.BossDoor.Cleared);
            Assert.True(m.Map.Map.Rooms.Single(r => r.Id == room.Id).Cleared);
            Assert.True(g.Dungeon.BuildTopBar().Loot > 0);
            Assert.Contains("free surge", m.Surges.Note);
            Save(g.Window, "live-dungeon-after-fight.png");
        }
        else
        {
            Assert.Equal(ResultTone.Failed, g.Dungeon.BuildResult().Tone);
        }
    }

    [AvaloniaFact]
    public async Task Walking_a_level_fights_its_rooms_spends_surges_and_ends_with_a_result()
    {
        await using var server = await Start();
        await using var g = await Open(server, level: 3, rooms: 7, seed: 9);

        int fights = 0, surgesUsed = 0;
        var entered = new Dictionary<string, int>();
        for (int step = 0; step < 80 && g.View.Current != ClientScreen.Result; step++)
        {
            await g.SettleAsync();
            switch (g.View.Current)
            {
                case ClientScreen.Combat:
                    var result = await LiveCombatTests.PlayAsync(g.Combat, 100 + step);
                    Assert.NotNull(result);
                    fights++;
                    g.Combat.NewFightClicked();
                    break;

                case ClientScreen.Dungeon:
                    var snap = g.Dungeon.Snapshot!;
                    // heal the weakest hero first, as a person would
                    var hurt = snap.Heroes.Where(h => h.Hp < h.MaxHp).OrderBy(h => h.Hp / (double)h.MaxHp).FirstOrDefault();
                    if (hurt is not null && snap.Pool + snap.FreeSurges > 0)
                    {
                        int before = snap.Pool + snap.FreeSurges;
                        g.Dungeon.SpendSurgesToggled();
                        var picker = g.Dungeon.BuildScreen().SurgeHeroes!;
                        Assert.True(picker.Single(h => h.Id == hurt.Id).CanHeal);
                        Assert.All(picker.Where(h => h.Hp >= h.MaxHp), h => Assert.False(h.CanHeal));
                        g.Dungeon.SurgeHeroClicked(hurt.Id);
                        await g.SettleAsync();
                        var after = g.Dungeon.Snapshot!;
                        Assert.Equal(before - 1, after.Pool + after.FreeSurges);
                        Assert.True(after.Heroes.Single(h => h.Id == hurt.Id).Hp > hurt.Hp);
                        surgesUsed++;
                        g.Dungeon.SpendSurgesToggled();
                    }
                    // the boss when its door is open, otherwise the nearest room to fight
                    // (corridors are never "cleared": the room walked into least often goes first, so the walk goes on through them and does not turn back and forth)
                    var enter = g.Dungeon.BuildScreen().Map.Map.Rooms.Where(r => r.CanEnter).ToList();
                    var go = (snap.BossDoorOpen && snap.RoomsCleared >= 7 && enter.FirstOrDefault(r => r.Id == "boss") is { } boss ? boss
                        : enter.OrderBy(r => r.Cleared ? 1 : 0).ThenBy(r => entered.GetValueOrDefault(r.Id)).ThenBy(r => r.Id).First());
                    entered[go.Id] = entered.GetValueOrDefault(go.Id) + 1;
                    g.Dungeon.RoomClicked(go.Id);
                    break;
            }
        }
        await g.SettleAsync();

        Assert.Equal(ClientScreen.Result, g.View.Current);
        Assert.True(fights >= 1, "no fight was played");
        var over = g.Dungeon.BuildResult();
        Assert.Contains(over.Rewards, r => r.Label.StartsWith("Loot from"));
        Assert.Equal(4, over.Heroes.Count);
        Save(g.Window, "live-dungeon-result.png");
    }

    [AvaloniaFact]
    public async Task Leave_level_asks_twice_then_shows_the_result_and_a_new_level_starts_from_it()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 2);

        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        var armed = g.Dungeon.BuildScreen();
        Assert.True(armed.LeaveArmed);
        Assert.Contains("again", armed.LeaveNote);
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);

        g.Dungeon.SpendSurgesToggled();          // any other action disarms it
        g.Dungeon.SpendSurgesToggled();
        Assert.False(g.Dungeon.BuildScreen().LeaveArmed);

        g.Dungeon.LeaveClicked();
        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Result, g.View.Current);
        var over = g.Dungeon.BuildResult();
        Assert.Equal("You left the level", over.Title);
        Assert.Equal(ResultTone.Left, over.Tone);
        Assert.Equal("0", over.Rewards.Single(r => r.Big && !r.Label.StartsWith("Essence")).Value);

        g.Dungeon.ContinueClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        Assert.Equal("map", g.Dungeon.Snapshot!.Phase);
        Assert.Equal(0, g.Dungeon.Snapshot!.RoomsCleared);
    }

    [AvaloniaFact]
    public async Task Keys_w_a_s_d_walk_to_the_room_in_that_direction_and_a_closed_door_gives_a_notice()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 6);

        var snap = g.Dungeon.Snapshot!;
        var here = snap.Map.Rooms.Single(r => r.HasParty);
        var next = snap.Map.Rooms.First(r => r.CanEnter);
        var key = (next.Col - here.Col, next.Row - here.Row) switch { (1, 0) => Key.D, (-1, 0) => Key.A, (0, -1) => Key.W, _ => Key.S };
        Assert.True(g.View.HandleKey(key));
        await g.SettleAsync();
        // the room is a fight or a corridor (the map does not say before it is visited): either way the party has moved
        Assert.True(g.View.Current == ClientScreen.Combat || g.Dungeon.Snapshot!.Here == next.Id);

        // a key that leads nowhere does nothing
        Assert.False(g.View.HandleKey(Key.Q));
    }

    [AvaloniaFact]
    public async Task A_level_in_progress_is_picked_up_after_a_reconnect()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 8);
        var before = g.Dungeon.Snapshot!;

        // a second window for the same player (same token): the server takes the session over and sends the map again
        var token = g.Client.Token!;
        var client2 = new GameClient(server.Http, new MemoryTokenStore(token));
        var combat2 = new CombatPresenter(client2, 1);
        var dungeon2 = new DungeonPresenter(client2, 1);
        var shell2 = new AppShell(dungeon2.BuildTopBar(), dungeon2.BuildRail());
        var view2 = new LiveGameView(client2, shell2, combat2, dungeon2);
        await using var _ = client2;
        await view2.StartAsync(3, "default", 8);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(ClientScreen.Dungeon, view2.Current);
        var after = dungeon2.Snapshot!;
        Assert.Equal(before.Here, after.Here);
        Assert.Equal(before.Map.Rooms.Select(r => r.Id), after.Map.Rooms.Select(r => r.Id));
    }

    // ------------------------------------------------------------------------------------------ M3.6: the gate-boss warning

    private static readonly PartySpec Strong = new(["fighter", "mage", "rogue", "fighter"]);

    /// <summary>A saved level 10 with the party next to the boss room and the boss door open (the first seed whose party survives the six rooms, played by the bot).</summary>
    private static string SaveAtBossDoor(ISaveStore store, bool finalBoss, long fromSeed = 1)
    {
        string token = store.Register(), player = store.PlayerOf(token)!;
        var level = new LevelSpec(10, 8, finalBoss);
        for (long seed = fromSeed; seed < fromSeed + 200; seed++)
        {
            var state = DungeonSaves.Start(Strong, level, seed);
            bool ok = true;
            while (ok && state.Phase != DungeonPhase.Over && !(state.Phase == DungeonPhase.Map && state.BossDoorOpen && state.Map.Neighbours(state.Here).Any(r => r.Kind == Ww.Blaze.Rules.RoomKind.Boss)))
            {
                if (state.Phase == DungeonPhase.Fight)
                {
                    while (state.Phase == DungeonPhase.Fight) state.ApplyFight(state.Fight!.BotCommand()!);
                    continue;
                }
                state.SpendAll();
                var first = new Dictionary<string, string> { [state.Here] = "" };
                var queue = new Queue<string>([state.Here]);
                string? step = null;
                while (queue.Count > 0 && step is null)
                {
                    var id = queue.Dequeue();
                    foreach (var n in state.Map.Neighbours(id))
                    {
                        if (first.ContainsKey(n.Id)) continue;
                        first[n.Id] = id == state.Here ? n.Id : first[id];
                        if (n.Kind == Ww.Blaze.Rules.RoomKind.Boss) { step = first[n.Id]; break; }
                        queue.Enqueue(n.Id);
                    }
                }
                ok = state.Apply(new MoveToRoom(step!)).Ok;
            }
            if (state.Phase != DungeonPhase.Map) continue;
            store.SaveWorld(player, DungeonSaves.Capture(state, Strong, level));
            return token;
        }
        throw new Xunit.Sdk.XunitException("no seed brought the party to the boss door");
    }

    [AvaloniaFact]
    public async Task The_gate_warning_opens_before_a_final_boss_and_enter_starts_the_fight_with_the_boss_twice_on_the_bar()
    {
        var store = new MemorySaveStore();
        string token = SaveAtBossDoor(store, finalBoss: true);
        await using var server = await Start(store);
        await using var g = await Open(server, level: 10, token: token);

        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        var boss = g.Dungeon.BuildScreen().Map.Map.Rooms.Single(r => r.Id == "boss");
        Assert.Equal(RoomVisibility.Seen, boss.Visibility);
        Assert.True(boss.CanEnter);
        Assert.Null(g.Dungeon.BuildScreen().Gate);

        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        var gate = g.Dungeon.BuildScreen().Gate;
        Assert.NotNull(gate);
        Assert.Equal("Final boss of Mossgrave Barrows", gate!.Eyebrow);
        Assert.Equal("Hadrec, the Barrow King waits", gate.Title);
        Assert.Equal(["Twice a turn", "Stunned or Dominated", "5 times a room"], gate.Facts.Select(f => f.Value));
        var snap = g.Dungeon.Snapshot!;
        Assert.Equal($"{snap.Heroes.Sum(h => h.Hp)} of {snap.Heroes.Sum(h => h.MaxHp)}", gate.PartyHp);
        Assert.Equal(snap.Heroes.Sum(h => h.Wounds), gate.Wounds);
        Assert.Equal($"{snap.Pool + snap.FreeSurges} of {snap.PoolMax}", gate.SurgesLeft);
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);          // still on the map: the warning is an overlay

        // the control: a Level 3 frame in the Danger state, three Level 1 facts, one primary
        var screen = g.View.DungeonView.Screen!;
        var panel = screen.GetVisualDescendants().OfType<BzGateBoss>().Single();
        var frames = panel.GetVisualDescendants().OfType<BzFrame>().ToList();
        Assert.Contains(frames, f => f.Level == 3 && f.State == FrameState.Danger);
        Assert.Equal(3, frames.Count(f => f.Level == 1 && f.Width == 250));
        Assert.Equal(ButtonKind.Primary, panel.EnterButton.Kind);
        Assert.Equal(ButtonKind.Secondary, panel.SurgesButton.Kind);
        Assert.Equal(ButtonKind.Ghost, panel.LeaveButton.Kind);
        Assert.Single(panel.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
        Save(g.Window, "gate-boss.png");

        // Esc closes it without doing anything; the room can be clicked again
        Assert.True(g.View.HandleKey(Key.Escape));
        Assert.Null(g.Dungeon.BuildScreen().Gate);
        Assert.Equal(DungeonPhase.Map.ToString().ToLowerInvariant(), g.Dungeon.Snapshot!.Phase);
        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        Assert.NotNull(g.Dungeon.BuildScreen().Gate);

        g.Dungeon.GateEnterClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Combat, g.View.Current);
        var bar = g.Combat.BuildScreen().Initiative!;
        int creatures = g.Combat.State!.Units.Count(u => u.Alive);
        Assert.Equal(creatures + 1, bar.Tokens.Count);            // the boss shows twice: it acts twice
        Assert.Equal(2, g.Combat.State.Units.Where(u => !u.IsHero).Max(u => u.Actions));
        Save(g.Window, "gate-boss-fight.png");
    }

    [AvaloniaFact]
    public async Task The_gate_warning_can_send_the_player_to_the_surge_picker_or_out_of_the_level()
    {
        var store = new MemorySaveStore();
        string token = SaveAtBossDoor(store, finalBoss: true);
        await using var server = await Start(store);
        await using var g = await Open(server, level: 10, token: token);

        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        Assert.NotNull(g.Dungeon.BuildScreen().Gate);
        g.Dungeon.GateSurgesClicked();
        var m = g.Dungeon.BuildScreen();
        Assert.Null(m.Gate);
        Assert.NotNull(m.SurgeHeroes);                              // Spend surges first: the picker is open

        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        g.Dungeon.GateLeaveClicked();                               // the first click asks again
        Assert.True(g.Dungeon.BuildScreen().Gate!.LeaveArmed);
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        g.Dungeon.GateLeaveClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Result, g.View.Current);
        Assert.Equal("You left the level", g.Dungeon.BuildResult().Title);
    }

    [AvaloniaFact]
    public async Task A_level_boss_is_entered_at_once_without_a_warning()
    {
        var store = new MemorySaveStore();
        string token = SaveAtBossDoor(store, finalBoss: false);
        await using var server = await Start(store);
        await using var g = await Open(server, level: 10, token: token);

        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        Assert.Null(g.Dungeon.BuildScreen().Gate);
        Assert.Equal(ClientScreen.Combat, g.View.Current);
    }

    // ------------------------------------------------------------------------------------------ M3.7: the level result

    [AvaloniaFact]
    public async Task A_failed_level_shows_the_failed_result_in_the_danger_frame_with_one_primary_and_the_rail()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 4);

        g.Dungeon.RoomClicked(g.Dungeon.BuildScreen().Map.Map.Rooms.First(r => r.CanEnter).Id);
        await g.SettleAsync();
        var fight = await LiveCombatTests.PlayAsync(g.Combat, 4, passive: true);      // the heroes do nothing: the party falls
        Assert.False(fight!.Won);
        g.Combat.NewFightClicked();
        await g.SettleAsync();

        Assert.Equal(ClientScreen.Result, g.View.Current);
        Assert.True(g.Shell.RailVisible);                      // the board keeps the rail beside the result
        var m = g.Dungeon.BuildResult();
        Assert.Equal(ResultTone.Failed, m.Tone);
        Assert.Equal("The party fell", m.Title);
        Assert.Matches(@"^(Guard post|Barracks|Elite lair), The Undercroft level 3 of 5\.$", m.Subtitle);
        Assert.Equal(["Kept"], m.Rewards.Where(r => r.Big && !r.Label.StartsWith("Essence")).Select(r => r.Label));
        Assert.StartsWith("Loot from", m.Rewards[0].Label);
        Assert.Equal(4, m.Heroes.Count);
        Assert.Contains(m.Heroes, h => h.NewWounds > 0);
        Assert.Equal("Back to the sandbox", m.PrimaryButton);
        Assert.Null(m.SecondaryButton);
        Assert.Contains("Curing", m.NextNote);
        Assert.Contains("visit fee", m.NextNote);

        var screen = g.View.ResultView.Screen!;
        var frames = screen.GetVisualDescendants().OfType<BzFrame>().ToList();
        Assert.Contains(frames, f => f.Level == 3 && f.State == FrameState.Danger && f.Width == 1100);
        Assert.Equal(2, frames.Count(f => f.Level == 1 && f.Width is 470 or 510));      // Rewards and Wounds panels (kit: Level 1)
        Assert.Single(screen.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
        Save(g.Window, "level-failed.png");

        g.Dungeon.PrimaryClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        Assert.True(g.Shell.RailVisible);
    }

    private static async Task<(Running Server, Game G)> WinTheBoss(bool finalBoss)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            var store = new MemorySaveStore();
            string token = SaveAtBossDoor(store, finalBoss, fromSeed: 1 + attempt * 200);
            var server = await Start(store);
            var g = await Open(server, level: 10, token: token);
            if (finalBoss) { g.Dungeon.RoomClicked("boss"); await g.SettleAsync(); g.Dungeon.GateEnterClicked(); }
            else g.Dungeon.RoomClicked("boss");
            await g.SettleAsync();
            Assert.Equal(ClientScreen.Combat, g.View.Current);
            var result = await LiveCombatTests.PlayAsync(g.Combat, 7 + attempt);
            if (result is { Won: true })
            {
                g.Combat.NewFightClicked();
                await g.SettleAsync();
                return (server, g);
            }
            await g.DisposeAsync();
            await server.DisposeAsync();
        }
        throw new Xunit.Sdk.XunitException("the party never beat the boss in 8 tries");
    }

    [AvaloniaFact]
    public async Task A_cleared_level_shows_the_result_with_the_boss_reward_and_goes_on_to_the_next_level()
    {
        var (server, g) = await WinTheBoss(finalBoss: false);
        await using var _s = server;
        await using var _g = g;

        Assert.Equal(ClientScreen.Result, g.View.Current);
        var m = g.Dungeon.BuildResult();
        Assert.Equal(ResultTone.Cleared, m.Tone);
        Assert.Equal("Level 10 cleared", m.Title);
        Assert.Equal("Boss defeated. Level 5 of 5.", m.Subtitle);      // the sandbox level 10 sits in the fifth dungeon's... see below
        Assert.Equal(["Loot gained"], m.Rewards.Where(r => r.Big && !r.Label.StartsWith("Essence")).Select(r => r.Label));
        Assert.Contains(m.Rewards, r => r.Label == "Boss reward" && r.TipId == "result.boss");
        var snap = g.Dungeon.Snapshot!;
        Assert.Equal(Math.Round(snap.Result!.Loot).ToString(), m.Rewards.Single(r => r.Big && !r.Label.StartsWith("Essence")).Value);
        Assert.Equal(Math.Round(snap.Result.RoomLoot) + Math.Round(snap.Result.BossReward), Math.Round(snap.Result.Loot), 0);
        Assert.Equal("Back to the sandbox", m.SecondaryButton);
        Assert.Equal("Next level", m.PrimaryButton);
        Assert.Equal("The party goes on to level 11.", m.NextText);

        var screen = g.View.ResultView.Screen!;
        var frames = screen.GetVisualDescendants().OfType<BzFrame>().ToList();
        Assert.Contains(frames, f => f.Level == 3 && f.State == FrameState.Normal && f.Width == 1100);
        Assert.Single(screen.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Primary);
        Assert.Single(screen.GetVisualDescendants().OfType<BzButton>(), b => b.Kind == ButtonKind.Secondary);
        Save(g.Window, "level-cleared.png");

        g.Dungeon.PrimaryClicked();       // Next level
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        Assert.Equal(11, g.Dungeon.Snapshot!.Level);
        Assert.Equal(0, g.Dungeon.Snapshot.RoomsCleared);
    }

    [AvaloniaFact]
    public async Task A_cleared_final_boss_level_is_named_after_the_dungeon_and_pays_five_times()
    {
        var (server, g) = await WinTheBoss(finalBoss: true);
        await using var _s = server;
        await using var _g = g;

        var m = g.Dungeon.BuildResult();
        Assert.Equal(ResultTone.Cleared, m.Tone);
        Assert.Equal("Mossgrave Barrows cleared", m.Title);
        Assert.StartsWith("Final boss defeated.", m.Subtitle);
        Assert.Contains(m.Rewards, r => r.Label == "Final boss reward");
        Assert.Equal("Mossgrave Barrows / Level result", m.Breadcrumb);
        Assert.Equal("Mossgrave Barrows / Level result", g.Dungeon.BuildResultTopBar().Breadcrumb);
        Save(g.Window, "level-cleared-final.png");
    }

    [Fact]
    public void A_click_on_a_room_that_is_not_next_door_says_so_and_only_the_shut_boss_door_talks_about_clearing_rooms()
    {
        MapRoomDto Room(string id, bool visited, bool enter) => new(id, 0, 0, visited ? "easy" : null, visited ? "visited" : "seen", false, false, enter);
        var rooms = new[] { Room("start", true, false), Room("shut", false, false), Room("far", false, false) };
        var snap = new Ww.Blaze.Protocol.DungeonSnapshot(1, 0, "map", 5, false, new DungeonMapDto(10, 8, rooms, [new MapLinkDto("start", "shut"), new MapLinkDto("a", "far")]), "start",
            20, 20, 0, 0, 0, 3, 6, false, [], null);
        Assert.Equal("This door will not open yet: clear 3 more rooms.", DungeonPresenter.ClosedNotice(snap, rooms[1]));
        Assert.Equal("That room is not next to you.", DungeonPresenter.ClosedNotice(snap, rooms[2]));
        Assert.Equal("That room is not next to you.", DungeonPresenter.ClosedNotice(snap with { BossDoorOpen = true }, rooms[1]));
    }
}
