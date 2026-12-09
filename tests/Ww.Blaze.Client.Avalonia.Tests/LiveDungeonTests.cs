using TUnit.Core.Executors;
using System.IO;
using Avalonia.Media.Imaging;
using global::Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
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
using System.Threading.Tasks;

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

    private static async Task Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_level_opens_on_the_dungeon_screen_with_the_start_room_and_its_neighbours()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);
        var m = g.Dungeon.BuildScreen();
        var rooms = m.Map.Map.Rooms;
        await Assert.That(rooms.Where(r => r.Visibility == RoomVisibility.Visited && r.HasParty && r.Kind == Ww.Blaze.Client.Avalonia.Models.RoomKind.Start)).HasSingleItem();
        await Assert.That(rooms.Count(r => r.Visibility == RoomVisibility.Seen) >= 1).IsTrue();
        foreach (var r in rooms.Where(r => r.Visibility == RoomVisibility.Seen)) await Assert.That(r.CanEnter).IsTrue();
        await Assert.That(m.Map.Map.FogOn).IsTrue();
        await Assert.That(m.Surges.Left).IsEqualTo(m.Surges.Max);
        await Assert.That(m.BossDoor.Cleared).IsEqualTo(0);
        await Assert.That(m.BossDoor.Needed).IsEqualTo(6);

        var rail = g.Dungeon.BuildRail();
        await Assert.That(rail.Heroes.Count).IsEqualTo(4);
        await Assert.That(rail.Footer.Label).IsEqualTo("Surge pool");
        await Assert.That(rail.Footer.Value).IsEqualTo(m.Surges.Max.ToString());
        await Assert.That(g.Dungeon.BuildTopBar().LootLabel).IsNotNull();

        // the screen on the window is the Dungeon screen with the map control
        await Assert.That(g.View.DungeonView.Screen).IsNotNull();
        await Assert.That(g.View.DungeonView.Screen!.GetVisualDescendants().Any(v => v is BzLevelMap)).IsTrue();
        await Save(g.Window, "live-dungeon-start.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Clicking_a_room_starts_its_fight_and_the_fight_ends_back_on_the_map()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 4);

        var room = g.Dungeon.BuildScreen().Map.Map.Rooms.First(r => r.CanEnter);
        g.Dungeon.RoomClicked(room.Id);
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Combat);
        await Assert.That(g.View.CombatView.Screen).IsNotNull();
        await Assert.That(g.Combat.BuildScreen().Grid.Units.Count(u => u.Side == UnitSide.Hero)).IsEqualTo(4);
        await Assert.That(g.Combat.BuildTopBar().Breadcrumb).Contains("Fight");
        var head = g.Combat.BuildScreen();                                                    // the dock head: room, place, this floor's loot and essence (board P2Room)
        await Assert.That(head.RoomLabel).IsNotEqualTo("Fight");
        await Assert.That(head.RoomSubtitle).Contains("Floor ");
        await Assert.That(head.Loot).IsNotNull();
        await Save(g.Window, "live-dungeon-fight.png");

        var result = await LiveCombatTests.PlayAsync(g.Combat, 4);
        await Assert.That(result).IsNotNull();
        await Assert.That(g.Combat.BuildScreen().Result!.ButtonText).IsEqualTo("Continue");

        g.Combat.NewFightClicked();      // the overlay's button: Continue
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(result!.Won ? ClientScreen.Dungeon : ClientScreen.Result);
        var m = g.Dungeon.BuildScreen();
        if (result.Won)
        {
            await Assert.That(m.BossDoor.Cleared).IsEqualTo(1);
            await Assert.That(m.Map.Map.Rooms.Single(r => r.Id == room.Id).Cleared).IsTrue();
            await Assert.That(g.Dungeon.BuildTopBar().Loot > 0).IsTrue();
            await Assert.That(m.Surges.Note).Contains("free surge");
            await Save(g.Window, "live-dungeon-after-fight.png");
        }
        else
        {
            await Assert.That(g.Dungeon.BuildResult().Tone).IsEqualTo(ResultTone.Failed);
        }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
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
                    await Assert.That(result).IsNotNull();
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
                        await Assert.That(picker.Single(h => h.Id == hurt.Id).CanHeal).IsTrue();
                        foreach (var h in picker.Where(h => h.Hp >= h.MaxHp)) await Assert.That(h.CanHeal).IsFalse();
                        g.Dungeon.SurgeHeroClicked(hurt.Id);
                        await g.SettleAsync();
                        var after = g.Dungeon.Snapshot!;
                        await Assert.That(after.Pool + after.FreeSurges).IsEqualTo(before - 1);
                        await Assert.That(after.Heroes.Single(h => h.Id == hurt.Id).Hp > hurt.Hp).IsTrue();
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

        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Result);
        await Assert.That(fights >= 1).IsTrue().Because("no fight was played");
        var over = g.Dungeon.BuildResult();
        await Assert.That(over.Rewards.Any(r => r.Label.StartsWith("Loot from"))).IsTrue();
        await Assert.That(over.Heroes.Count).IsEqualTo(4);
        await Save(g.Window, "live-dungeon-result.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Leave_level_asks_twice_then_shows_the_result_and_a_new_level_starts_from_it()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 2);

        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        var armed = g.Dungeon.BuildScreen();
        await Assert.That(armed.LeaveArmed).IsTrue();
        await Assert.That(armed.LeaveNote).Contains("again");
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);

        g.Dungeon.SpendSurgesToggled();          // any other action disarms it
        g.Dungeon.SpendSurgesToggled();
        await Assert.That(g.Dungeon.BuildScreen().LeaveArmed).IsFalse();

        g.Dungeon.LeaveClicked();
        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Result);
        var over = g.Dungeon.BuildResult();
        await Assert.That(over.Title).IsEqualTo("You left the floor");
        await Assert.That(over.Tone).IsEqualTo(ResultTone.Left);
        await Assert.That(over.Rewards.Single(r => r.Big && !r.Label.StartsWith("Essence")).Value).IsEqualTo("0");

        g.Dungeon.ContinueClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);
        await Assert.That(g.Dungeon.Snapshot!.Phase).IsEqualTo("map");
        await Assert.That(g.Dungeon.Snapshot!.RoomsCleared).IsEqualTo(0);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Keys_w_a_s_d_walk_to_the_room_in_that_direction_and_a_closed_door_gives_a_notice()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 6);

        var snap = g.Dungeon.Snapshot!;
        var here = snap.Map.Rooms.Single(r => r.HasParty);
        var next = snap.Map.Rooms.First(r => r.CanEnter);
        var key = (next.Col - here.Col, next.Row - here.Row) switch { (1, 0) => Key.D, (-1, 0) => Key.A, (0, -1) => Key.W, _ => Key.S };
        await Assert.That(g.View.HandleKey(key)).IsTrue();
        await g.SettleAsync();
        // the room is a fight or a corridor (the map does not say before it is visited): either way the party has moved
        await Assert.That(g.View.Current == ClientScreen.Combat || g.Dungeon.Snapshot!.Here == next.Id).IsTrue();

        // a key that leads nowhere does nothing
        await Assert.That(g.View.HandleKey(Key.Q)).IsFalse();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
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

        await Assert.That(view2.Current).IsEqualTo(ClientScreen.Dungeon);
        var after = dungeon2.Snapshot!;
        await Assert.That(after.Here).IsEqualTo(before.Here);
        await Assert.That(after.Map.Rooms.Select(r => r.Id)).IsEquivalentTo(before.Map.Rooms.Select(r => r.Id), CollectionOrdering.Matching);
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
        throw new InvalidOperationException("no seed brought the party to the boss door");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_gate_warning_opens_before_a_final_boss_and_enter_starts_the_fight_with_the_boss_twice_on_the_bar()
    {
        var store = new MemorySaveStore();
        string token = SaveAtBossDoor(store, finalBoss: true);
        await using var server = await Start(store);
        await using var g = await Open(server, level: 10, token: token);

        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);
        var boss = g.Dungeon.BuildScreen().Map.Map.Rooms.Single(r => r.Id == "boss");
        await Assert.That(boss.Visibility).IsEqualTo(RoomVisibility.Seen);
        await Assert.That(boss.CanEnter).IsTrue();
        await Assert.That(g.Dungeon.BuildScreen().Gate).IsNull();

        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        var gate = g.Dungeon.BuildScreen().Gate;
        await Assert.That(gate).IsNotNull();
        await Assert.That(gate!.Eyebrow).IsEqualTo("Final boss of Mossgrave Barrows");
        await Assert.That(gate.Title).IsEqualTo("Hadrec, the Barrow King waits");
        await Assert.That(gate.Facts.Select(f => f.Value)).IsEquivalentTo(["Twice a turn", "Stunned or Dominated", "5 times a room"], CollectionOrdering.Matching);
        var snap = g.Dungeon.Snapshot!;
        await Assert.That(gate.PartyHp).IsEqualTo($"{snap.Heroes.Sum(h => h.Hp)} / {snap.Heroes.Sum(h => h.MaxHp)}");
        await Assert.That(gate.Wounds).IsEqualTo(snap.Heroes.Sum(h => h.Wounds));
        await Assert.That(gate.SurgesLeft).IsEqualTo($"{snap.Pool + snap.FreeSurges} / {snap.PoolMax}");
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);          // still on the map: the warning is an overlay

        // the control: a Level 3 frame in the Danger state, three Level 1 facts, one primary
        var screen = g.View.DungeonView.Screen!;
        var panel = screen.GetVisualDescendants().OfType<BzGateBoss>().Single();
        var frames = panel.GetVisualDescendants().OfType<BzFrame>().ToList();
        await Assert.That(frames.Any(f => f.Level == 3 && f.State == FrameState.Danger)).IsTrue();
        var facts = frames.Where(f => f.Level == 1).ToList();
        await Assert.That(facts.Count).IsEqualTo(3);
        // the facts end inside the text column, on the rule line, not past it (UI review L2)
        double column = facts[0].Parent is Control row ? row.Bounds.Width : 0;
        await Assert.That(facts.All(f => f.Bounds.Right <= column + 0.5)).IsTrue();
        await Assert.That(panel.EnterButton.Kind).IsEqualTo(ButtonKind.Primary);
        await Assert.That(panel.SurgesButton.Kind).IsEqualTo(ButtonKind.Secondary);
        await Assert.That(panel.LeaveButton.Kind).IsEqualTo(ButtonKind.Ghost);
        await Assert.That(panel.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
        await Save(g.Window, "gate-boss.png");

        // Esc closes it without doing anything; the room can be clicked again
        await Assert.That(g.View.HandleKey(Key.Escape)).IsTrue();
        await Assert.That(g.Dungeon.BuildScreen().Gate).IsNull();
        await Assert.That(g.Dungeon.Snapshot!.Phase).IsEqualTo(DungeonPhase.Map.ToString().ToLowerInvariant());
        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        await Assert.That(g.Dungeon.BuildScreen().Gate).IsNotNull();

        g.Dungeon.GateEnterClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Combat);
        var bar = g.Combat.BuildScreen().Initiative!;
        int creatures = g.Combat.State!.Units.Count(u => u.Alive);
        await Assert.That(bar.Tokens.Count).IsEqualTo(creatures + 1);            // the boss shows twice: it acts twice
        await Assert.That(g.Combat.State.Units.Where(u => !u.IsHero).Max(u => u.Actions)).IsEqualTo(2);
        await Save(g.Window, "gate-boss-fight.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_gate_warning_can_send_the_player_to_the_surge_picker_or_out_of_the_level()
    {
        var store = new MemorySaveStore();
        string token = SaveAtBossDoor(store, finalBoss: true);
        await using var server = await Start(store);
        await using var g = await Open(server, level: 10, token: token);

        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        await Assert.That(g.Dungeon.BuildScreen().Gate).IsNotNull();
        g.Dungeon.GateSurgesClicked();
        var m = g.Dungeon.BuildScreen();
        await Assert.That(m.Gate).IsNull();
        await Assert.That(m.SurgeHeroes).IsNotNull();                              // Spend surges first: the picker is open

        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        g.Dungeon.GateLeaveClicked();                               // the first click asks again
        await Assert.That(g.Dungeon.BuildScreen().Gate!.LeaveArmed).IsTrue();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);
        g.Dungeon.GateLeaveClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Result);
        await Assert.That(g.Dungeon.BuildResult().Title).IsEqualTo("You left the floor");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_level_boss_is_entered_at_once_without_a_warning()
    {
        var store = new MemorySaveStore();
        string token = SaveAtBossDoor(store, finalBoss: false);
        await using var server = await Start(store);
        await using var g = await Open(server, level: 10, token: token);

        g.Dungeon.RoomClicked("boss");
        await g.SettleAsync();
        await Assert.That(g.Dungeon.BuildScreen().Gate).IsNull();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Combat);
    }

    // ------------------------------------------------------------------------------------------ M3.7: the level result

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_failed_level_shows_the_failed_result_in_the_danger_frame_with_one_primary_and_the_rail()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 4);

        g.Dungeon.RoomClicked(g.Dungeon.BuildScreen().Map.Map.Rooms.First(r => r.CanEnter).Id);
        await g.SettleAsync();
        var fight = await LiveCombatTests.PlayAsync(g.Combat, 4, passive: true);      // the heroes do nothing: the party falls
        await Assert.That(fight!.Won).IsFalse();
        g.Combat.NewFightClicked();
        await g.SettleAsync();

        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Result);
        await Assert.That(g.Shell.RailVisible).IsTrue();                      // the board keeps the rail beside the result
        var m = g.Dungeon.BuildResult();
        await Assert.That(m.Tone).IsEqualTo(ResultTone.Failed);
        await Assert.That(m.Title).IsEqualTo("The party fell");
        await Assert.That(m.Subtitle).Matches(@"^(Guard post|Barracks|Elite lair), The Undercroft, floor 3 of 5.$");
        await Assert.That(m.Rewards.Where(r => r.Big && !r.Label.StartsWith("Essence")).Select(r => r.Label)).IsEquivalentTo(["Kept"], CollectionOrdering.Matching);
        await Assert.That(m.Rewards[0].Label).StartsWith("Loot from");
        await Assert.That(m.Heroes.Count).IsEqualTo(4);
        await Assert.That(m.Heroes.Any(h => h.NewWounds > 0)).IsTrue();
        await Assert.That(m.PrimaryButton).IsEqualTo("Play again");
        await Assert.That(m.SecondaryButton).IsNull();
        await Assert.That(m.NextNote).Contains("Curing");
        await Assert.That(m.NextNote).Contains("visit fee");

        var screen = g.View.ResultView.Screen!;
        var frames = screen.GetVisualDescendants().OfType<BzFrame>().ToList();
        await Assert.That(frames.Any(f => f.Level == 3 && f.State == FrameState.Danger && f.Width == 1100)).IsTrue();
        await Assert.That(frames.Count(f => f.Level == 1 && f.Width is 470 or 510)).IsEqualTo(2);      // Rewards and Wounds panels (kit: Level 1)
        await Assert.That(screen.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
        await Save(g.Window, "level-failed.png");

        g.Dungeon.PrimaryClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);
        await Assert.That(g.View.DungeonView.Screen!.GetVisualDescendants().OfType<BzPartyPanel>().Count()).IsEqualTo(1);   // the level screen carries its own party panel; the shell's rail is hidden for it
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
            await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Combat);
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
        throw new InvalidOperationException("the party never beat the boss in 8 tries");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_cleared_level_shows_the_result_with_the_boss_reward_and_goes_on_to_the_next_level()
    {
        var (server, g) = await WinTheBoss(finalBoss: false);
        await using var _s = server;
        await using var _g = g;

        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Result);
        var m = g.Dungeon.BuildResult();
        await Assert.That(m.Tone).IsEqualTo(ResultTone.Cleared);
        await Assert.That(m.Title).IsEqualTo("Floor 5 cleared");
        await Assert.That(m.Subtitle).IsEqualTo("Boss defeated. Floor 5 of 5.");      // the sandbox level 10 sits in the fifth dungeon's... see below
        await Assert.That(m.Rewards.Where(r => r.Big && !r.Label.StartsWith("Essence")).Select(r => r.Label)).IsEquivalentTo(["Loot gained"], CollectionOrdering.Matching);
        await Assert.That(m.Rewards.Any(r => r.Label == "Boss reward" && r.TipId == "result.boss")).IsTrue();
        var snap = g.Dungeon.Snapshot!;
        await Assert.That(m.Rewards.Single(r => r.Big && !r.Label.StartsWith("Essence")).Value).IsEqualTo(Math.Round(snap.Result!.Loot).ToString());
        await Assert.That(Math.Round(snap.Result.Loot)).IsEqualTo(Math.Round(snap.Result.RoomLoot) + Math.Round(snap.Result.BossReward));
        await Assert.That(m.SecondaryButton).IsEqualTo("Play again");
        await Assert.That(m.PrimaryButton).IsEqualTo("Next floor");
        await Assert.That(m.NextText).IsEqualTo("The party goes on to the next floor.");

        var screen = g.View.ResultView.Screen!;
        var frames = screen.GetVisualDescendants().OfType<BzFrame>().ToList();
        await Assert.That(frames.Any(f => f.Level == 3 && f.State == FrameState.Normal && f.Width == 1100)).IsTrue();
        await Assert.That(screen.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Primary)).HasSingleItem();
        await Assert.That(screen.GetVisualDescendants().OfType<BzButton>().Where(b => b.Kind == ButtonKind.Secondary)).HasSingleItem();
        await Save(g.Window, "level-cleared.png");

        g.Dungeon.PrimaryClicked();       // Next level
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);
        await Assert.That(g.Dungeon.Snapshot!.Level).IsEqualTo(11);
        await Assert.That(g.Dungeon.Snapshot.RoomsCleared).IsEqualTo(0);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_cleared_final_boss_level_is_named_after_the_dungeon_and_pays_five_times()
    {
        var (server, g) = await WinTheBoss(finalBoss: true);
        await using var _s = server;
        await using var _g = g;

        var m = g.Dungeon.BuildResult();
        await Assert.That(m.Tone).IsEqualTo(ResultTone.Cleared);
        await Assert.That(m.Title).IsEqualTo("Mossgrave Barrows cleared");
        await Assert.That(m.Subtitle).StartsWith("Final boss defeated.");
        await Assert.That(m.Rewards.Any(r => r.Label == "Final boss reward")).IsTrue();
        await Assert.That(m.Breadcrumb).IsEqualTo("Mossgrave Barrows / Floor result");
        await Assert.That(g.Dungeon.BuildResultTopBar().Breadcrumb).IsEqualTo("Mossgrave Barrows / Floor result");
        await Save(g.Window, "level-cleared-final.png");
    }

    [Test]
    public async Task A_click_on_a_room_that_is_not_next_door_says_so_and_only_the_shut_boss_door_talks_about_clearing_rooms()
    {
        MapRoomDto Room(string id, bool visited, bool enter) => new(id, 0, 0, visited ? "easy" : null, visited ? "visited" : "seen", false, false, enter);
        var rooms = new[] { Room("start", true, false), Room("shut", false, false), Room("far", false, false) };
        var snap = new Ww.Blaze.Protocol.DungeonSnapshot(1, 0, "map", 5, false, new DungeonMapDto(10, 8, rooms, [new MapLinkDto("start", "shut"), new MapLinkDto("a", "far")]), "start",
            20, 20, 0, 0, 0, 3, 6, false, [], null);
        await Assert.That(DungeonPresenter.ClosedNotice(snap, rooms[1])).IsEqualTo("This door will not open yet: clear 3 more rooms.");
        await Assert.That(DungeonPresenter.ClosedNotice(snap, rooms[2])).IsEqualTo("That room is not next to you.");
        await Assert.That(DungeonPresenter.ClosedNotice(snap with { BossDoorOpen = true }, rooms[1])).IsEqualTo("That room is not next to you.");
    }
}