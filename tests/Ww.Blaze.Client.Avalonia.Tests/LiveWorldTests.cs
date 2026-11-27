using Avalonia.Headless;
using Avalonia.Headless.XUnit;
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
using Xunit;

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

    private sealed class Game(Window window, LiveGameView view, DungeonPresenter dungeon, GameClient client, AppShell shell) : IAsyncDisposable
    {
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
        var game = new Game(window, view, dungeon, client, shell);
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
    public async Task The_campaign_opens_on_the_world_map_with_the_next_level_ready()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        Assert.Equal(ClientScreen.World, g.View.Current);
        var screen = g.View.WorldView.Screen;
        Assert.NotNull(screen);
        Assert.Contains(g.View.WorldView.GetVisualDescendants(), v => v is BzWorldMap);
        Assert.Equal("Enter level 6", screen!.Enter.Content);
        Assert.True(screen.Enter.IsEnabled);
        Assert.True(screen.Town.IsEnabled);

        var m = g.View.World.BuildScreen();
        Assert.Equal(6, m.Nodes.Count);                            // the town and five dungeons
        Assert.Equal(WorldNodeState.Current, m.Nodes[1].State);
        Assert.All(m.Nodes.Skip(2), n => Assert.Equal(WorldNodeState.Locked, n.State));
        Assert.Equal("Dungeon 1 of 5 · levels 6 to 10", m.Panel.Eyebrow);
        Assert.Equal(5, m.Panel.Levels);
        Assert.Equal(0, m.Panel.Cleared);
        Assert.Null(m.Panel.Warning);                              // no Wounds yet

        var bar = g.View.World.BuildTopBar();
        Assert.Equal("World map", bar.Breadcrumb);
        Assert.Equal("Essence", bar.EssenceLabel);
        Assert.True(g.Shell.RailVisible);                          // the party rail stays on the left (P56)
        var rail = g.View.World.BuildRail();
        Assert.Equal(4, rail.Heroes.Count);
        Assert.All(rail.Heroes, h => { Assert.Equal(6, h.Level); Assert.True(h.MaxHp > 0); Assert.Equal(h.MaxHp, h.Hp); });
        Assert.Equal("Wounds in party", rail.Footer.Label);
        Save(g.Window, "live-world.png");
    }

    [AvaloniaFact]
    public async Task Enter_starts_the_next_level_and_its_result_leads_back_to_the_world_map()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        g.View.World.EnterLevelClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        Assert.Equal(6, g.Dungeon.Snapshot!.Level);

        g.Dungeon.LeaveClicked();                                  // asks first
        await g.SettleAsync();
        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Result, g.View.Current);

        var result = g.Dungeon.BuildResult();
        Assert.Equal("Back to the world map", result.PrimaryButton);
        Assert.Null(result.SecondaryButton);
        Assert.Contains(result.Rewards, r => r.Label == "Essence kept");      // essence is part of what a level pays
        Assert.Equal("Essence", g.Dungeon.BuildResultTopBar().EssenceLabel);

        g.Dungeon.PrimaryClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.World, g.View.Current);
        Assert.Equal(5, g.View.World.Snapshot!.HighestCleared);    // left, not cleared
        Assert.Equal("Enter level 6", g.View.WorldView.Screen!.Enter.Content);
    }

    [AvaloniaFact]
    public async Task The_forge_lists_runes_forges_with_essence_and_breaks_stash_runes()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 500, essence: 20, runes: ["slowed:1"]);
        g.View.World.TownClicked();
        await g.SettleAsync();

        g.View.Town.ForgeTileClicked();
        await g.SettleAsync();
        var forge = g.View.TownView.Forge;
        Assert.NotNull(forge);
        Assert.Equal("World map / Town / Forge", g.View.Town.BuildTopBar().Breadcrumb);
        var m = g.View.Forge.BuildModel()!;
        Assert.Equal(["Damage", "Status", "Movement", "Healing"], m.Groups.Select(x => x.Caption).Take(4));
        Assert.Equal(2, m.Tier);
        Assert.Single(m.Stash);
        Assert.Equal(1, forge!.BreakButtons.Count);
        Assert.Equal("20", m.Have);

        // Ongoing II costs 36: not enough, and the tip says how much is missing
        g.View.Forge.ItemPicked("ongoing");
        await g.SettleAsync();
        m = g.View.Forge.BuildModel()!;
        Assert.Equal("Ongoing II", m.SelectedName);
        Assert.False(m.CanForge);
        Assert.Contains("16 more essence", m.WhyNot);
        Assert.False(g.View.TownView.Forge!.Forge.IsEnabled);
        Save(g.Window, "live-forge.png");

        // tier I is 12: affordable
        g.View.Forge.TierPicked(1);
        await g.SettleAsync();
        m = g.View.Forge.BuildModel()!;
        Assert.True(m.CanForge);
        Assert.Equal("12 essence", m.PriceValue);
        Assert.Equal("8", m.After);
        Assert.True(g.View.TownView.Forge!.Forge.IsEnabled);
        g.View.Forge.ForgeConfirmed();
        await g.SettleAsync();
        Assert.Equal(8, g.View.Town.Snapshot!.Essence);
        Assert.Equal(2, g.View.Forge.BuildModel()!.Stash.Count);

        // the defense tab lists the defense runes
        g.View.Forge.TabPicked(1);
        await g.SettleAsync();
        Assert.Equal(["Guard", "Ward", "Resist"], g.View.Forge.BuildModel()!.Groups.Select(x => x.Caption));

        // breaking gives half back
        g.View.Forge.BreakClicked(g.View.Forge.Forge!.Stash[0].Serial);
        await g.SettleAsync();
        Assert.Single(g.View.Forge.BuildModel()!.Stash);
        Assert.True(g.View.Town.Snapshot!.Essence > 8);

        // the stash tile shows the same screen, and the choices are forgotten on leaving
        g.View.Town.StashTileClicked();
        await g.SettleAsync();
        Assert.Equal("World map / Town / Stash", g.View.Town.BuildTopBar().Breadcrumb);
        Assert.NotNull(g.View.TownView.Forge);
        g.View.Town.StashTileClicked();
        await g.SettleAsync();
        Assert.NotNull(g.View.TownView.Hub);
        Assert.Null(g.View.Forge.Forge);
    }

    [AvaloniaFact]
    public async Task The_hero_sheet_opens_the_forge_in_town()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 500, essence: 20);
        g.View.World.TownClicked();
        await g.SettleAsync();
        g.View.Sheet.Open(0);
        await g.SettleAsync();
        Assert.True(g.View.SheetView.Sheet!.OpenForge.IsEnabled);
        g.View.Sheet.OpenForgeClicked();
        await g.SettleAsync();
        Assert.False(g.View.Sheet.IsOpen);
        Assert.NotNull(g.View.TownView.Forge);
    }

    [AvaloniaFact]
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
        Assert.NotNull(hall);
        Assert.Equal("World map / Town / Party hall", g.View.Town.BuildTopBar().Breadcrumb);
        Assert.Equal(4, g.View.Hall.BuildModel()!.Tabs.Count);
        Assert.Equal(3, hall!.Steppers.Count);
        Assert.False(hall.Confirm.IsEnabled);                          // nothing has moved
        Assert.All(hall.Steppers, s => Assert.False(s.CanIncrease));   // every point is placed
        Assert.All(hall.Steppers, s => Assert.True(s.CanDecrease));

        // take two points from the weakest attribute and give them to the strongest
        var m0 = g.View.Hall.BuildModel()!;
        int weak = Enumerable.Range(0, 3).OrderBy(i => m0.Attributes[i].Value).First(), strong = Enumerable.Range(0, 3).OrderByDescending(i => m0.Attributes[i].Value).First();
        hall.Steppers[weak].Step(-1);
        await g.SettleAsync();
        hall = g.View.TownView.PartyHall!;
        Assert.False(hall.Confirm.IsEnabled);                          // a point is still to place
        Assert.Contains("1 point still to place", g.View.Hall.BuildModel()!.Intro);
        hall.Steppers[strong].Step(1);
        await g.SettleAsync();
        hall = g.View.TownView.PartyHall!;
        Assert.True(hall.Confirm.IsEnabled);
        var m = g.View.Hall.BuildModel()!;
        Assert.Equal(g.View.Town.Snapshot!.RespecPrice.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), m.CostValue);
        Assert.Contains("loot", m.ConfirmText);
        Assert.Equal(6, m.Numbers.Count);
        Assert.Contains(m.Numbers, n => n.Dir != 0);
        Save(g.Window, "live-party-hall.png");

        g.View.Hall.ConfirmClicked();
        await g.SettleAsync();
        Assert.NotNull(g.View.Hall.BuildModel()!.Dialog);
        Assert.NotNull(g.View.TownView.PartyHall!.DialogConfirm);
        Save(g.Window, "live-party-hall-dialog.png");
        g.View.Hall.DialogBack();
        await g.SettleAsync();
        Assert.Null(g.View.Hall.BuildModel()!.Dialog);
        Assert.Equal(loot, g.View.Town.Snapshot!.Loot);                // nothing spent yet

        g.View.Hall.ConfirmClicked();
        g.View.Hall.DialogConfirmed();
        await g.SettleAsync();
        Assert.Equal(loot - g.View.Town.Snapshot!.RespecPrice, g.View.Town.Snapshot.Loot);
        var after = g.View.Hall.BuildModel()!;
        Assert.False(g.View.TownView.PartyHall!.Confirm.IsEnabled);    // loaded again, nothing moved
        Assert.Equal(m.Attributes.Select(a => a.Value), after.Attributes.Select(a => a.Value));

        // another hero's tab, then back to the square: the drafts are forgotten
        g.View.Hall.HeroPicked(1);
        await g.SettleAsync();
        Assert.Equal(1, g.View.Hall.BuildModel()!.Selected);
        g.View.Town.PartyHallClicked();
        await g.SettleAsync();
        Assert.NotNull(g.View.TownView.Hub);
        Assert.Null(g.View.Hall.Preview);
    }

    [AvaloniaFact]
    public async Task The_prologue_town_shows_locked_places_and_a_quest_briefing_that_starts_the_quest()
    {
        await using var server = await Start();
        await using var g = await Open(server, level: 2, preset: "duo");   // two heroes, level 1 done: the town with every place locked
        Assert.Equal(ClientScreen.Town, g.View.Current);
        var hub = g.View.TownView.Hub!;
        Assert.Equal("Quest: Reopen the temple", g.View.Town.LockedQuest(0) is { } q ? "Quest: " + q : null);
        Assert.Null(g.View.Town.LockedQuest(3));   // the stash is open
        Assert.False(hub.Nav.Leave.IsEnabled);
        Assert.Null(hub.Begin);
        Save(g.Window, "live-town-prologue.png");

        // from the stash (open) the forge is not: the stash shows no forge, and a locked tile still brings the briefing
        g.View.Town.StashTileClicked();
        await g.SettleAsync();
        Assert.NotNull(g.View.TownView.Forge);
        Assert.Empty(g.View.TownView.Forge!.Items);
        Assert.False(g.View.TownView.Forge.Nav!.Leave.IsEnabled);
        Save(g.Window, "live-town-stash-locked.png");
        g.View.Town.QuestClicked(0);
        await g.SettleAsync();
        Assert.NotNull(g.View.TownView.Hub);
        Assert.NotNull(g.View.TownView.Hub!.Begin);

        g.View.Town.QuestClicked(1);
        await g.SettleAsync();
        Assert.NotNull(g.View.TownView.Hub!.Begin);
        Save(g.Window, "live-town-quest.png");

        g.View.Town.BeginQuestClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
    }

    [AvaloniaFact]
    public async Task The_party_goes_to_town_pays_the_fee_and_cures_in_the_temple()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 1000, wounds: [1, 0, 2, 0]);
        Assert.True(g.View.WorldView.Screen!.Town.IsEnabled);
        Assert.Contains("Wounds", g.View.World.BuildScreen().Panel.Warning);

        g.View.World.TownClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Town, g.View.Current);
        var hub = g.View.TownView.Hub;
        Assert.NotNull(hub);
        Assert.Equal(4, hub!.Nav.Tiles.Count(t => t.Opacity == 1));       // every place is built
        Assert.Equal("World map / Town", g.View.Town.BuildTopBar().Breadcrumb);
        Assert.True(g.View.Town.Snapshot!.FeePaid > 0);
        Assert.Equal(1000 - g.View.Town.Snapshot!.FeePaid, g.View.Town.Snapshot.Loot);

        g.View.Town.TempleClicked();
        await g.SettleAsync();
        var temple = g.View.TownView.Temple;
        Assert.NotNull(temple);
        Assert.Equal(2, temple!.CureButtons.Count);                      // two hurt heroes
        Assert.All(temple.CureButtons, b => Assert.True(b.IsEnabled));
        Assert.True(temple.CureAll.IsEnabled);
        var m = g.View.Town.BuildTemple();
        Assert.Equal(4, m.Heroes.Count);
        Assert.Equal(3, m.Heroes.Sum(h => h.Wounds));
        Save(g.Window, "live-temple.png");

        g.View.Town.CureClicked(0);
        await g.SettleAsync();
        Assert.Equal(2, g.View.Town.Snapshot!.PartyWounds);
        Assert.Single(g.View.TownView.Temple!.CureButtons);

        g.View.Town.CureAllClicked();                                    // asks first
        await g.SettleAsync();
        Assert.NotNull(g.View.Town.BuildTemple().Dialog);
        Assert.NotNull(g.View.TownView.Temple!.DialogConfirm);
        Save(g.Window, "live-temple-dialog.png");
        g.View.Town.CureAllDismissed();
        await g.SettleAsync();
        Assert.Equal(2, g.View.Town.Snapshot!.PartyWounds);

        g.View.Town.CureAllClicked();
        g.View.Town.CureAllConfirmed();
        await g.SettleAsync();
        Assert.Equal(0, g.View.Town.Snapshot!.PartyWounds);
        Assert.False(g.View.TownView.Temple!.CureAll.IsEnabled);

        g.View.Town.LeaveTownClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.World, g.View.Current);
        Assert.Null(g.View.World.BuildScreen().Panel.Warning);           // no Wounds any more
    }

    [AvaloniaFact]
    public async Task A_party_that_cannot_pay_sees_Cure_disabled_with_the_reason()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 0, wounds: [3, 3, 3, 3]);
        g.View.World.TownClicked();
        await g.SettleAsync();
        g.View.Town.TempleClicked();
        await g.SettleAsync();

        var m = g.View.Town.BuildTemple();
        Assert.False(m.CanCureAll);
        Assert.Contains("curing everyone costs", m.CureAllWhyNot);
        Assert.All(m.Heroes, h => { Assert.False(h.CanCure); Assert.NotNull(h.WhyNot); });
        Assert.All(g.View.TownView.Temple!.CureButtons, b => Assert.False(b.IsEnabled));
        Assert.False(g.View.TownView.Temple.CureAll.IsEnabled);
    }
}
