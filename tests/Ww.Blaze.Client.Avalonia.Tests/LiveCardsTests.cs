using Avalonia.Headless;
using Avalonia.Headless.XUnit;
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
using Xunit;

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

    [AvaloniaFact]
    public async Task A_creature_on_the_map_has_a_card_with_its_numbers_attacks_and_the_chance_to_hit_each_hero()
    {
        var (app, client, p, view, window) = await Open();
        try
        {
            var st = p.State!;
            var monster = st.Units.First(u => !u.IsHero && u.Alive);
            Assert.Equal(monster.Id, p.UnitIdAtDrawn(monster.Pos.X + 1, monster.Pos.Y + 1));     // the grid square leads to the unit
            Assert.Null(p.UnitIdAtDrawn(0, 0));                                                 // the wall ring holds nobody

            var card = p.CreatureCard(monster.Id, CardView.Expanded, 1)!;
            Assert.Equal(monster.Hp, card.Hp);
            Assert.Equal(monster.Defenses.ArmorClass, card.Ac);
            Assert.NotEmpty(card.Attacks);
            Assert.All(card.Attacks, a => Assert.Contains("vs", a.Text));
            Assert.Equal(st.Units.Count(u => u.IsHero), card.Threat.Count);                     // one chance per hero, from base defenses
            Assert.All(card.Threat, t => Assert.InRange(t, 5, 95));
            Assert.Equal(CreatureTier.Regular, card.Tier);
            Assert.StartsWith("Level 10", card.Subtitle);

            var hero = st.Units.First(u => u.IsHero);
            var heroCard = p.CreatureCard(hero.Id, CardView.Compact, 0.2)!;
            Assert.Empty(heroCard.Threat);
            Assert.NotEmpty(heroCard.Attacks);                                                  // a hero's card lists his powers
            Assert.Equal(CardView.Compact, heroCard.View);
        }
        finally { window.Close(); await client.DisposeAsync(); await app.StopAsync(); await app.DisposeAsync(); }
    }

    [AvaloniaFact]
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
            Assert.Null(hover.Card);                                                            // not before the short rest
            hover.Advance(200);
            Assert.Equal(CardView.Compact, ((BzCreatureCard)hover.Card!).Model.View);
            hover.Advance(2600);
            Assert.Equal(CardView.Expanded, ((BzCreatureCard)hover.Card!).Model.View);
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            var dir = Path.Combine(AppContext.BaseDirectory, "renders");
            Directory.CreateDirectory(dir);
            frame!.Save(Path.Combine(dir, "live-creature-card.png"), PngBitmapEncoderOptions.Default);

            // the pin keeps the card: expanded, in place, and the pointer leaving the area no longer takes it
            var at = (global::Avalonia.Controls.Canvas.GetLeft(hover.Card!), global::Avalonia.Controls.Canvas.GetTop(hover.Card!));
            hover.Pin();
            Assert.Null(hover.Card);
            var pinned = Assert.IsType<BzCreatureCard>(Assert.Single(hover.Pinned).Value);
            Assert.True(pinned.Model.Pinned);
            Assert.Equal(CardView.Expanded, pinned.Model.View);
            Assert.Equal(at, (global::Avalonia.Controls.Canvas.GetLeft(pinned), global::Avalonia.Controls.Canvas.GetTop(pinned)));
            hover.Set(monster.Id, grid, area);
            hover.Advance(3000);
            Assert.Null(hover.Card);                                                            // the pinned card is the one on screen
            hover.Clear();
            Assert.Single(hover.Pinned);
            hover.Unpin(monster.Id);
            Assert.Empty(hover.Pinned);
        }
        finally { window.Close(); await client.DisposeAsync(); await app.StopAsync(); await app.DisposeAsync(); }
    }

    [AvaloniaFact]
    public async Task A_power_slot_has_a_card_with_attack_damage_and_range()
    {
        var (app, client, p, view, window) = await Open();
        try
        {
            var slots = p.BuildScreen().TurnBar.Powers;
            Assert.NotEmpty(slots);
            Assert.All(slots, s => Assert.True(s.UseCard));
            var card = p.PowerCard(1, CardView.Expanded, 1)!;
            Assert.NotEmpty(card.Name);
            Assert.Contains(card.Stats, s => s.Label == "Attack");
            Assert.Contains(card.Chips, c => c.Text.StartsWith("vs "));
            Assert.Null(p.PowerCard(slots.Count + 1, CardView.Compact, 0));                      // no such slot

            var hover = new CardHover((slot, v, wait, pin) => p.PowerCard(slot, v, wait) is { } m ? new BzPowerCard(m with { Pinned = pin }) : null);
            window.UpdateLayout();
            var button = view.Screen!.TurnBar;
            hover.Set(1, button, new global::Avalonia.Rect(0, 0, 58, 58));
            hover.Advance(200);
            Assert.IsType<BzPowerCard>(hover.Card);
            hover.Advance(2600);
            Assert.Equal(CardView.Expanded, ((BzPowerCard)hover.Card!).Model.View);
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame();
            var dir = Path.Combine(AppContext.BaseDirectory, "renders");
            frame!.Save(Path.Combine(dir, "live-power-card.png"), PngBitmapEncoderOptions.Default);
        }
        finally { window.Close(); await client.DisposeAsync(); await app.StopAsync(); await app.DisposeAsync(); }
    }
}
