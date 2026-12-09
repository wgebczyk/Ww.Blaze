using TUnit.Core.Executors;
using System.IO;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Controls;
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
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M4.2: the live world map against the real server: the campaign opens on it, Enter starts the next level, and a level's result leads back to it.</summary>
public class LiveWorldTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        return new Running { App = app, Http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
    }

    private sealed class Game(Window window, LiveGameView view, DungeonPresenter dungeon, GameClient client, AppShell shell, CombatPresenter combat) : IAsyncDisposable
    {
        public CombatPresenter Combat => combat;
        public GameClient Client => client;
        public Window Window => window;
        public LiveGameView View => view;
        public DungeonPresenter Dungeon => dungeon;
        public AppShell Shell => shell;
        public async ValueTask DisposeAsync() { window.Close(); await client.DisposeAsync(); }

        public async Task SettleAsync()
        {
            for (int i = 0; i < 2; i++)
            {
                await dungeon.WhenIdleAsync();
                await view.World.WhenIdleAsync();
                await view.Town.WhenIdleAsync();
                await view.Hall.WhenIdleAsync();
                await view.Forge.WhenIdleAsync();
                await view.Sheet.WhenIdleAsync();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }

    private static async Task<Game> Open(Running s, int level = 6, double loot = 0, int[]? wounds = null, double essence = 0, string[]? runes = null, string preset = "default")
    {
        var client = new GameClient(s.Http, new MemoryTokenStore(null));
        var combat = new CombatPresenter(client, 1);
        var dungeon = new DungeonPresenter(client, 1);
        var shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
        var view = new LiveGameView(client, shell, combat, dungeon);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await view.StartAsync(level, preset, campaign: true, loot: loot, wounds: wounds, essence: essence, runes: runes);
        var game = new Game(window, view, dungeon, client, shell, combat);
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
    public async Task The_campaign_opens_on_the_world_map_with_the_next_level_ready()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.World);
        var screen = g.View.WorldView.Screen;
        await Assert.That(screen).IsNotNull();
        await Assert.That(g.View.WorldView.GetVisualDescendants().Any(v => v is BzWorldMap)).IsTrue();
        await Assert.That(screen!.Enter.Content).IsEqualTo("Enter floor 1");
        await Assert.That(screen.Enter.IsEnabled).IsTrue();
        await Assert.That(screen.Town.IsEnabled).IsTrue();

        var m = g.View.World.BuildScreen();
        await Assert.That(m.Nodes.Count).IsEqualTo(6);                            // the town and five dungeons
        await Assert.That(m.Nodes[1].State).IsEqualTo(WorldNodeState.Current);
        foreach (var n in m.Nodes.Skip(2)) await Assert.That(n.State).IsEqualTo(WorldNodeState.Locked);
        await Assert.That(m.Panel.Eyebrow).StartsWith("Dungeon 1 of 5 · for heroes ");
        await Assert.That(m.Panel.Levels).IsEqualTo(5);
        await Assert.That(m.Panel.Cleared).IsEqualTo(0);
        await Assert.That(m.Panel.Warning).IsNull();                              // no Wounds yet

        var bar = g.View.World.BuildTopBar();
        await Assert.That(bar.Breadcrumb).IsEqualTo("World map");
        await Assert.That(bar.EssenceLabel).IsEqualTo("Essence");
        await Assert.That(g.Shell.RailVisible).IsTrue();                          // the party rail stays on the left (P56)
        var rail = g.View.World.BuildRail();
        await Assert.That(rail.Heroes.Count).IsEqualTo(4);
        foreach (var h in rail.Heroes) { await Assert.That(h.Level).IsEqualTo(6); await Assert.That(h.MaxHp > 0).IsTrue(); await Assert.That(h.Hp).IsEqualTo(h.MaxHp); }
        await Assert.That(rail.Footer.Label).IsEqualTo("Wounds in party");
        await Save(g.Window, "live-world.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_stepper_picks_a_cleared_level_and_Enter_replays_it()
    {
        await using var server = await Start();
        await using var g = await Open(server);
        await Assert.That(g.View.World.BuildScreen().Panel.LevelChoice).IsNull();   // nothing cleared past the prologue yet
        await g.View.World.StartCampaignAsync("default", 11);
        await g.SettleAsync();

        var panel = g.View.World.BuildScreen().Panel;
        await Assert.That((panel.LevelChoice, panel.EnterLabel, panel.CanLater)).IsEqualTo(("Floor 2 of 4", "Enter floor 2", false));
        g.View.World.LevelStepClicked(-1);
        g.View.World.LevelStepClicked(-1);
        g.View.World.LevelStepClicked(-1);
        panel = g.View.World.BuildScreen().Panel;
        await Assert.That(panel.EnterLabel).IsEqualTo("Replay floor 4");
        await Assert.That(panel.Eyebrow).StartsWith("Dungeon 1 of 5 · for heroes ");
        await g.SettleAsync();
        await Save(g.Window, "live-world-replay.png");

        g.View.World.EnterLevelClicked();
        await g.SettleAsync();
        await Assert.That(g.Dungeon.Snapshot!.Level).IsEqualTo(9);
    }

    /// <summary>M6.7: a level far below the party warns on the map and in the level, never blocks, and the log says what each kill gave.</summary>
    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_level_below_the_party_warns_and_the_log_shows_the_cut_shares()
    {
        await using var server = await Start();
        await using var g = await Open(server, level: 11);
        var ct = TestContext.Current!.Execution.CancellationToken;
        await Assert.That(g.View.World.BuildScreen().Panel.XpRate).IsEqualTo("full");   // the next level
        await Assert.That(g.View.World.BuildScreen().Panel.Xp).IsNull();

        for (int i = 0; i < 5; i++) g.View.World.LevelStepClicked(-1);   // level 6, far below the heroes
        var screen = g.View.World.BuildScreen();
        await Assert.That((screen.Panel.XpRate, screen.Panel.CanEnter)).IsEqualTo(("0 full, 4 reduced", true));
        await Assert.That(screen.Panel.Xp!.Cuts.All(c => c.Rate == Ww.Blaze.Client.Avalonia.Models.XpRateKind.Strong && c.Percent < 100)).IsTrue();
        await Assert.That(screen.Nodes.Count(n => n.Xp is not null)).IsEqualTo(1);
        await g.SettleAsync();
        await Save(g.Window, "live-world-xp.png");

        g.View.World.EnterLevelClicked();
        await g.SettleAsync();
        await Assert.That(g.Dungeon.BuildScreen().Xp!.Cuts.Count).IsEqualTo(4);
        await Save(g.Window, "live-dungeon-xp.png");

        await new HeadlessLevelPlayer(g.Client, new Random(1)).PlayLevelAsync(6, "default", 10, 1, ct: ct);
        await g.Client.FlushAsync(ct);
        for (int i = 0; i < 400 && !g.Combat.BuildScreen().Log.Rows.Any(r => r.Xp?.Summary is not null); i++) { await Task.Delay(10); Dispatcher.UIThread.RunJobs(); }
        var rows = g.Combat.BuildScreen().Log.Rows;
        await Assert.That(rows.Any(r => r.Xp is { Summary: not null, CutLine: not null })).IsTrue();
        // M7.7: one line per kill, "+12 XP · Brann +5", or one number when everyone got the same; here every hero is far above the level, so every share is cut
        var lines = rows.Where(r => r.Xp is not null).Select(r => r.Xp!.Each).ToList();
        await Assert.That(lines.All(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^(\+\d+ XP|XP)( · \w+ \+\d+(, \w+ \+\d+)*)?$"))).IsTrue().Because(string.Join(" | ", lines));
        await Assert.That(lines.Any(l => l.Contains("each"))).IsFalse();
        await Assert.That(rows.Last(r => r.Xp?.Summary is not null).Xp!.CutLine!).Contains("too strong, about");
        var shot = new Window { Width = 470, Height = 640, Content = new Controls.BzCombatLog(g.Combat.BuildScreen().Log, 440) };
        shot.Show();
        await Save(shot, "live-combat-log-xp.png");
        shot.Close();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Enter_starts_the_next_level_and_its_result_leads_back_to_the_world_map()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        g.View.World.EnterLevelClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);
        await Assert.That(g.Dungeon.Snapshot!.Level).IsEqualTo(6);

        g.Dungeon.LeaveClicked();                                  // asks first
        await g.SettleAsync();
        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Result);

        var result = g.Dungeon.BuildResult();
        await Assert.That(result.PrimaryButton).IsEqualTo("Back to the map");
        await Assert.That(result.SecondaryButton).IsNull();
        await Assert.That(result.Heroes.All(h => h.Xp is { Bonus: 0 })).IsTrue();            // an XP row each, no clear bonus for a level left (M6.8)
        await Assert.That(result.Rewards.Any(r => r.Label == "Essence kept")).IsTrue();      // essence is part of what a level pays
        await Assert.That(g.Dungeon.BuildResultTopBar().EssenceLabel).IsEqualTo("Essence");

        g.Dungeon.PrimaryClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.World);
        await Assert.That(g.View.World.Snapshot!.HighestCleared).IsEqualTo(5);    // left, not cleared
        await Assert.That(g.View.WorldView.Screen!.Enter.Content).IsEqualTo("Enter floor 1");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_forge_lists_runes_forges_with_essence_and_breaks_stash_runes()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 500, essence: 20, runes: ["slowed:1"]);
        g.View.World.TownClicked();
        await g.SettleAsync();

        g.View.Town.ForgeTileClicked();
        await g.SettleAsync();
        var forge = g.View.TownView.Forge;
        await Assert.That(forge).IsNotNull();
        await Assert.That(g.View.Town.BuildTopBar().Breadcrumb).IsEqualTo("Town / Forge");
        var m = g.View.Forge.BuildModel()!;
        await Assert.That(m.Groups.Select(x => x.Caption).Take(4)).IsEquivalentTo(["Damage", "Status", "Movement", "Healing"], CollectionOrdering.Matching);
        await Assert.That(m.Tier).IsEqualTo(1);                       // the forge opens on tier I
        await Assert.That(m.Stash).HasSingleItem();
        await Assert.That(forge!.BreakButtons.Count).IsEqualTo(1);
        await Assert.That(m.Have).IsEqualTo("20");

        // Ongoing II costs 36: not enough, and the tip says how much is missing
        g.View.Forge.ItemPicked("ongoing");
        g.View.Forge.TierPicked(2);
        await g.SettleAsync();
        m = g.View.Forge.BuildModel()!;
        await Assert.That(m.SelectedName).IsEqualTo("Ongoing II");
        await Assert.That(m.CanForge).IsFalse();
        await Assert.That(m.WhyNot).Contains("16 more essence");
        await Assert.That(g.View.TownView.Forge!.Forge.IsEnabled).IsFalse();
        await Save(g.Window, "live-forge.png");

        // tier I is 12: affordable
        g.View.Forge.TierPicked(1);
        await g.SettleAsync();
        m = g.View.Forge.BuildModel()!;
        await Assert.That(m.CanForge).IsTrue();
        await Assert.That(m.PriceValue).IsEqualTo("12 essence");
        await Assert.That(m.After).IsEqualTo("8");
        await Assert.That(g.View.TownView.Forge!.Forge.IsEnabled).IsTrue();
        g.View.Forge.ForgeConfirmed();
        await g.SettleAsync();
        await Assert.That(g.View.Town.Snapshot!.Essence).IsEqualTo(8);
        await Assert.That(g.View.Forge.BuildModel()!.Stash.Count).IsEqualTo(2);

        // the defense tab lists the defense runes
        g.View.Forge.TabPicked(1);
        await g.SettleAsync();
        await Assert.That(g.View.Forge.BuildModel()!.Groups.Select(x => x.Caption)).IsEquivalentTo(["Guard", "Ward", "Resist"], CollectionOrdering.Matching);

        // breaking gives half back
        g.View.Forge.BreakClicked(g.View.Forge.Forge!.Stash[0].Serial);
        await g.SettleAsync();
        await Assert.That(g.View.Forge.BuildModel()!.Stash).HasSingleItem();
        await Assert.That(g.View.Town.Snapshot!.Essence > 8).IsTrue();

        // the stash tile shows the same screen, and the choices are forgotten on leaving
        g.View.Town.StashTileClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Town.BuildTopBar().Breadcrumb).IsEqualTo("Town / Stash");
        await Assert.That(g.View.TownView.Forge).IsNotNull();
        var tiles = g.View.TownView.Forge!.Nav!.Tiles;
        await Assert.That(tiles.Where(t => t.State == FrameState.Current).Count()).IsEqualTo(1);
        await Assert.That(tiles[3].State).IsEqualTo(FrameState.Current);
        g.View.Town.StashTileClicked();
        await g.SettleAsync();
        await Assert.That(g.View.TownView.Hub).IsNotNull();
        await Assert.That(g.View.Forge.Forge).IsNull();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_hero_sheet_opens_the_forge_in_town()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 500, essence: 20);
        g.View.World.TownClicked();
        await g.SettleAsync();
        g.View.Sheet.Open(0);
        await g.SettleAsync();
        await Assert.That(g.View.SheetView.Sheet!.OpenForge.IsEnabled).IsTrue();
        g.View.Sheet.OpenForgeClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Sheet.IsOpen).IsFalse();
        await Assert.That(g.View.TownView.Forge).IsNotNull();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_party_hall_moves_points_shows_the_gear_check_and_a_confirmed_respec_costs_loot()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 1000);
        g.View.World.TownClicked();
        await g.SettleAsync();
        double loot = g.View.Town.Snapshot!.Loot;

        g.View.Town.PartyHallClicked();
        await g.SettleAsync();
        var hall = g.View.TownView.PartyHall;
        await Assert.That(hall).IsNotNull();
        await Assert.That(g.View.Town.BuildTopBar().Breadcrumb).IsEqualTo("Town / Party hall");
        await Assert.That(g.View.Hall.BuildModel()!.Tabs.Count).IsEqualTo(4);
        await Assert.That(hall!.Steppers.Count).IsEqualTo(3);
        await Assert.That(hall.Confirm.IsEnabled).IsFalse();                          // nothing has moved
        foreach (var s in hall.Steppers) await Assert.That(s.CanIncrease).IsFalse();   // every point is placed
        foreach (var s in hall.Steppers) await Assert.That(s.CanDecrease).IsTrue();

        // take two points from the weakest attribute and give them to the strongest
        var m0 = g.View.Hall.BuildModel()!;
        int weak = Enumerable.Range(0, 3).OrderBy(i => m0.Attributes[i].Value).First(), strong = Enumerable.Range(0, 3).OrderByDescending(i => m0.Attributes[i].Value).First();
        hall.Steppers[weak].Step(-1);
        await g.SettleAsync();
        hall = g.View.TownView.PartyHall!;
        await Assert.That(hall.Confirm.IsEnabled).IsFalse();                          // a point is still to place
        await Assert.That(g.View.Hall.BuildModel()!.Intro).Contains("1 point still to place");   // the line shows only while points are off (V13)
        hall.Steppers[strong].Step(1);
        await g.SettleAsync();
        hall = g.View.TownView.PartyHall!;
        await Assert.That(hall.Confirm.IsEnabled).IsTrue();
        var m = g.View.Hall.BuildModel()!;
        await Assert.That(m.CostValue).IsEqualTo(g.View.Town.Snapshot!.RespecPrice.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
        await Assert.That(m.ConfirmText).Contains("loot");
        await Assert.That(m.Numbers.Count).IsEqualTo(6);
        await Assert.That(m.Numbers.Any(n => n.Dir != 0)).IsTrue();
        await Save(g.Window, "live-party-hall.png");

        g.View.Hall.ConfirmClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Hall.BuildModel()!.Dialog).IsNotNull();
        await Assert.That(g.View.TownView.PartyHall!.DialogConfirm).IsNotNull();
        await Save(g.Window, "live-party-hall-dialog.png");
        g.View.Hall.DialogBack();
        await g.SettleAsync();
        await Assert.That(g.View.Hall.BuildModel()!.Dialog).IsNull();
        await Assert.That(g.View.Town.Snapshot!.Loot).IsEqualTo(loot);                // nothing spent yet

        g.View.Hall.ConfirmClicked();
        g.View.Hall.DialogConfirmed();
        await g.SettleAsync();
        await Assert.That(g.View.Town.Snapshot.Loot).IsEqualTo(loot - g.View.Town.Snapshot!.RespecPrice);
        var after = g.View.Hall.BuildModel()!;
        await Assert.That(g.View.TownView.PartyHall!.Confirm.IsEnabled).IsFalse();    // loaded again, nothing moved
        await Assert.That(after.Attributes.Select(a => a.Value)).IsEquivalentTo(m.Attributes.Select(a => a.Value), CollectionOrdering.Matching);

        // another hero's tab, then back to the square: the drafts are forgotten
        g.View.Hall.HeroPicked(1);
        await g.SettleAsync();
        await Assert.That(g.View.Hall.BuildModel()!.Selected).IsEqualTo(1);
        g.View.Town.PartyHallClicked();
        await g.SettleAsync();
        await Assert.That(g.View.TownView.Hub).IsNotNull();
        await Assert.That(g.View.Hall.Preview).IsNull();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_prologue_town_shows_locked_places_and_a_quest_briefing_that_starts_the_quest()
    {
        await using var server = await Start();
        await using var g = await Open(server, level: 2, preset: "duo");   // two heroes, level 1 done: the town with every place locked
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Town);
        var hub = g.View.TownView.Hub!;
        await Assert.That(g.View.Town.LockedQuest(0) is { } q ? "Quest: " + q : null).IsEqualTo("Quest: Reopen the temple");
        await Assert.That(g.View.Town.LockedQuest(3)).IsNull();   // the stash is open
        await Assert.That(hub.Nav.Leave.IsEnabled).IsFalse();
        await Assert.That(hub.Begin).IsNull();
        await Save(g.Window, "live-town-prologue.png");

        // a selected quest is forgotten on opening another place: only the Stash tile is lit
        g.View.Town.QuestClicked(1);
        await g.SettleAsync();
        g.View.Town.StashTileClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Town.QuestSelected(1)).IsFalse();
        await Assert.That(g.View.TownView.Forge!.Nav!.Tiles.Where(t => t.State == FrameState.Current).Count()).IsEqualTo(1);
        g.View.Town.StashTileClicked();
        await g.SettleAsync();

        // from the stash (open) the forge is not: the stash shows no forge, and a locked tile still brings the briefing
        g.View.Town.StashTileClicked();
        await g.SettleAsync();
        await Assert.That(g.View.TownView.Forge).IsNotNull();
        await Assert.That(g.View.TownView.Forge!.Items).IsEmpty();
        await Assert.That(g.View.TownView.Forge.Nav!.Leave.IsEnabled).IsFalse();
        await Save(g.Window, "live-town-stash-locked.png");
        g.View.Town.QuestClicked(0);
        await g.SettleAsync();
        await Assert.That(g.View.TownView.Hub).IsNotNull();
        await Assert.That(g.View.TownView.Hub!.Begin).IsNotNull();

        g.View.Town.QuestClicked(1);
        await g.SettleAsync();
        await Assert.That(g.View.TownView.Hub!.Begin).IsNotNull();
        await Save(g.Window, "live-town-quest.png");

        g.View.Town.BeginQuestClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Dungeon);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_party_goes_to_town_pays_the_fee_and_cures_in_the_temple()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 1000, wounds: [1, 0, 2, 0]);
        await Assert.That(g.View.WorldView.Screen!.Town.IsEnabled).IsTrue();
        await Assert.That(g.View.World.BuildScreen().Panel.Warning).Contains("Wounds");

        g.View.World.TownClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.Town);
        var hub = g.View.TownView.Hub;
        await Assert.That(hub).IsNotNull();
        await Assert.That(hub!.Nav.Tiles.Count(t => t.Opacity == 1)).IsEqualTo(4);       // every place is built
        await Assert.That(g.View.Town.BuildTopBar().Breadcrumb).IsEqualTo("Town");
        await Assert.That(g.View.Town.Snapshot!.FeePaid > 0).IsTrue();
        await Assert.That(g.View.Town.Snapshot.Loot).IsEqualTo(1000 - g.View.Town.Snapshot!.FeePaid);

        g.View.Town.TempleClicked();
        await g.SettleAsync();
        var temple = g.View.TownView.Temple;
        await Assert.That(temple).IsNotNull();
        await Assert.That(temple!.CureButtons.Count).IsEqualTo(2);                      // two hurt heroes
        foreach (var b in temple.CureButtons) await Assert.That(b.IsEnabled).IsTrue();
        await Assert.That(temple.CureAll.IsEnabled).IsTrue();
        var m = g.View.Town.BuildTemple();
        await Assert.That(m.Heroes.Count).IsEqualTo(4);
        await Assert.That(m.Heroes.Sum(h => h.Wounds)).IsEqualTo(3);
        await Save(g.Window, "live-temple.png");

        g.View.Town.CureClicked(0);
        await g.SettleAsync();
        await Assert.That(g.View.Town.Snapshot!.PartyWounds).IsEqualTo(2);
        await Assert.That(g.View.TownView.Temple!.CureButtons).HasSingleItem();

        g.View.Town.CureAllClicked();                                    // asks first
        await g.SettleAsync();
        await Assert.That(g.View.Town.BuildTemple().Dialog).IsNotNull();
        await Assert.That(g.View.TownView.Temple!.DialogConfirm).IsNotNull();
        await Save(g.Window, "live-temple-dialog.png");
        g.View.Town.CureAllDismissed();
        await g.SettleAsync();
        await Assert.That(g.View.Town.Snapshot!.PartyWounds).IsEqualTo(2);

        g.View.Town.CureAllClicked();
        g.View.Town.CureAllConfirmed();
        await g.SettleAsync();
        await Assert.That(g.View.Town.Snapshot!.PartyWounds).IsEqualTo(0);
        await Assert.That(g.View.TownView.Temple!.CureAll.IsEnabled).IsFalse();

        g.View.Town.LeaveTownClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.World);
        await Assert.That(g.View.World.BuildScreen().Panel.Warning).IsNull();           // no Wounds any more
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_party_that_cannot_pay_sees_Cure_disabled_with_the_reason()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 0, wounds: [3, 3, 3, 3]);
        g.View.World.TownClicked();
        await g.SettleAsync();
        g.View.Town.TempleClicked();
        await g.SettleAsync();

        var m = g.View.Town.BuildTemple();
        await Assert.That(m.CanCureAll).IsFalse();
        await Assert.That(m.CureAllWhyNot).Contains("curing everyone costs");
        foreach (var h in m.Heroes) { await Assert.That(h.CanCure).IsFalse(); await Assert.That(h.WhyNot).IsNotNull(); }
        foreach (var b in g.View.TownView.Temple!.CureButtons) await Assert.That(b.IsEnabled).IsFalse();
        await Assert.That(g.View.TownView.Temple.CureAll.IsEnabled).IsFalse();
    }
}