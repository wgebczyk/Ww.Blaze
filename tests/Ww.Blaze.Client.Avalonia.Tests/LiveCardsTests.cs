using TUnit.Core.Executors;
using System.IO;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Live;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Server;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>The creature on the map and the power in the turn bar show their cards in a live fight: compact after a short rest, expanded after the hold.</summary>
public class LiveCardsTests
{
    private static async Task<(WebApplication App, GameClient Client, CombatPresenter P, LiveCombatView View, Window Window)> Open()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"]);
        await app.StartAsync();
        var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
        var client = new GameClient(http, new MemoryTokenStore());
        var presenter = new CombatPresenter(client, 1);
        var shell = new AppShell(presenter.BuildTopBar(), presenter.BuildRail());
        var view = new LiveCombatView(presenter, shell);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await presenter.StartAsync(10, "default", sandbox: true);
        await presenter.WhenIdleAsync();
        for (int i = 0; i < 60 && presenter.BuildScreen().TurnBar.Powers.Count == 0; i++) { await presenter.PollAsync(); await presenter.WhenIdleAsync(); Dispatcher.UIThread.RunJobs(); }
        return (app, client, presenter, view, window);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_creature_on_the_map_has_a_card_with_its_numbers_attacks_and_the_chance_to_hit_each_hero()
    {
        var (app, client, p, view, window) = await Open();
        try
        {
            var st = p.State!;
            var monster = st.Units.First(u => !u.IsHero && u.Alive);
            await Assert.That(p.UnitIdAtDrawn(monster.Pos.X + 1, monster.Pos.Y + 1)).IsEqualTo(monster.Id);     // the grid square leads to the unit
            await Assert.That(p.UnitIdAtDrawn(0, 0)).IsNull();                                                 // the wall ring holds nobody

            var card = p.CreatureCard(monster.Id, CardView.Expanded, 1)!;
            await Assert.That(card.Hp).IsEqualTo(monster.Hp);
            await Assert.That(card.Ac).IsEqualTo(monster.Defenses.ArmorClass);
            await Assert.That(card.Attacks).IsNotEmpty();
            foreach (var a in card.Attacks) await Assert.That(a.Text).Contains("vs");
            await Assert.That(card.Threat.Count).IsEqualTo(st.Units.Count(u => u.IsHero));                     // one chance per hero, from base defenses
            foreach (var t in card.Threat) await Assert.That(t).IsBetween(5,95);
            await Assert.That(card.Tier).IsEqualTo(CreatureTier.Regular);
            await Assert.That(card.Subtitle).StartsWith("Level 10");

            var hero = st.Units.First(u => u.IsHero);
            var heroCard = p.CreatureCard(hero.Id, CardView.Compact, 0.2)!;
            await Assert.That(heroCard.Threat).IsEmpty();
            await Assert.That(heroCard.Attacks).IsNotEmpty();                                                  // a hero's card lists his powers
            await Assert.That(heroCard.View).IsEqualTo(CardView.Compact);
        }
        finally { window.Close(); await client.DisposeAsync(); await app.StopAsync(); await app.DisposeAsync(); }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Resting_on_a_creature_shows_the_compact_card_and_holding_grows_it()
    {
        var (app, client, p, view, window) = await Open();
        try
        {
            window.UpdateLayout();                                                              // the screen is in the tree only after a layout pass
            var grid = view.Screen!.GridControl;
            var monster = p.State!.Units.First(u => !u.IsHero && u.Alive);
            var hover = new CardHover((id, v, wait, pin) => p.CreatureCard(id, v, wait) is { } m ? new BzCreatureCard(m with { Pinned = pin }) : null);
            var area = new global::Avalonia.Rect((monster.Pos.X + 1) * grid.TileSize, (monster.Pos.Y + 1) * grid.TileSize, grid.TileSize, grid.TileSize);
            hover.Set(monster.Id, grid, area);
            await Assert.That(hover.Card).IsNull();                                                            // not before the short rest
            hover.Advance(200);
            await Assert.That(((BzCreatureCard)hover.Card!).Model.View).IsEqualTo(CardView.Compact);
            hover.Advance(2600);
            await Assert.That(((BzCreatureCard)hover.Card!).Model.View).IsEqualTo(CardView.Expanded);
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame();
            await Assert.That(frame).IsNotNull();
            var dir = Path.Combine(AppContext.BaseDirectory, "renders");
            Directory.CreateDirectory(dir);
            frame!.Save(Path.Combine(dir, "live-creature-card.png"), PngBitmapEncoderOptions.Default);

            // the pin keeps the card: expanded, in place, and the pointer leaving the area no longer takes it
            var at = (global::Avalonia.Controls.Canvas.GetLeft(hover.Card!), global::Avalonia.Controls.Canvas.GetTop(hover.Card!));
            hover.Pin();
            await Assert.That(hover.Card).IsNull();
            var pinned = await Assert.That((hover.Pinned).Single().Value).IsTypeOf<BzCreatureCard>();
            await Assert.That(pinned!.Model.Pinned).IsTrue();
            await Assert.That(pinned.Model.View).IsEqualTo(CardView.Expanded);
            await Assert.That((global::Avalonia.Controls.Canvas.GetLeft(pinned), global::Avalonia.Controls.Canvas.GetTop(pinned))).IsEqualTo(at);
            hover.Set(monster.Id, grid, area);
            hover.Advance(3000);
            await Assert.That(hover.Card).IsNull();                                                            // the pinned card is the one on screen
            hover.Clear();
            await Assert.That(hover.Pinned).HasSingleItem();
            hover.Unpin(monster.Id);
            await Assert.That(hover.Pinned).IsEmpty();
        }
        finally { window.Close(); await client.DisposeAsync(); await app.StopAsync(); await app.DisposeAsync(); }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_power_slot_has_a_card_with_attack_damage_and_range()
    {
        var (app, client, p, view, window) = await Open();
        try
        {
            var slots = p.BuildScreen().TurnBar.Powers;
            await Assert.That(slots).IsNotEmpty();
            foreach (var s in slots) await Assert.That(s.UseCard).IsTrue();
            var card = p.PowerCard(1, CardView.Expanded, 1)!;
            await Assert.That(card.Name).IsNotEmpty();
            await Assert.That(card.Stats.Any(s => s.Label == "Attack")).IsTrue();
            await Assert.That(card.Chips.Any(c => c.Text.StartsWith("vs "))).IsTrue();
            await Assert.That(p.PowerCard(slots.Count + 1, CardView.Compact, 0)).IsNull();                      // no such slot

            var hover = new CardHover((slot, v, wait, pin) => p.PowerCard(slot, v, wait) is { } m ? new BzPowerCard(m with { Pinned = pin }) : null);
            window.UpdateLayout();
            var button = view.Screen!.TurnBar;
            hover.Set(1, button, new global::Avalonia.Rect(0, 0, 58, 58));
            hover.Advance(200);
            await Assert.That(hover.Card).IsTypeOf<BzPowerCard>();
            hover.Advance(2600);
            await Assert.That(((BzPowerCard)hover.Card!).Model.View).IsEqualTo(CardView.Expanded);
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame();
            var dir = Path.Combine(AppContext.BaseDirectory, "renders");
            frame!.Save(Path.Combine(dir, "live-power-card.png"), PngBitmapEncoderOptions.Default);
        }
        finally { window.Close(); await client.DisposeAsync(); await app.StopAsync(); await app.DisposeAsync(); }
    }
}