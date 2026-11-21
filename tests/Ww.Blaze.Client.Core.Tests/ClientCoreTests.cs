using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Client.Core.Tests;

/// <summary>M2.9: the client core against the real server on a free port.</summary>
public sealed class ClientCoreTests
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

    private static async Task<CombatSnapshot> StartFight(GameClient c, int level = 5, string preset = "default", long seed = 1)
    {
        var reply = await c.RequestAsync(q => new StartSandboxEncounter(q, level, preset, seed));
        var snap = Assert.IsType<CombatSnapshot>(reply);
        c.Player.Pump();
        return snap;
    }

    [Fact]
    public async Task A_headless_client_plays_fights_to_the_end_with_random_legal_commands()
    {
        await using var s = await Start();
        var reactions = 0; var moves = 0; var powers = 0;
        foreach (var (seed, preset, level) in new[] { (1L, "default", 5), (2L, "default", 8), (3L, "duo", 3), (4L, "solo", 2), (5L, "default", 12), (6L, "default", 5) })
        {
            await using var c = new GameClient(s.Http, new MemoryTokenStore());
            await c.ConnectAsync();
            await StartFight(c, level, preset, seed);

            var result = await new HeadlessPlayer(c, new Random((int)seed)).PlayToEndAsync();
            Assert.NotNull(result.Outcome);
            Assert.Equal(0, result.Refusals);
            Assert.True(result.Commands > 0);
            Assert.False(c.Desynced);
            Assert.True(c.Player.State!.IsOver);
            reactions += result.ReactionsTaken + result.ReactionsDeclined; moves += result.Moves; powers += result.Powers;
        }
        Assert.True(moves > 0 && powers > 0);
        Assert.True(reactions > 0, "No reaction prompt came up in any fight.");
    }

    [Fact]
    public async Task The_mirror_matches_a_fresh_snapshot_at_every_stage_of_a_fight()
    {
        await using var s = await Start();
        var store = new MemoryTokenStore();
        await using var c = new GameClient(s.Http, store);
        await c.ConnectAsync();
        await StartFight(c, 8, "default", 21);
        var rng = new Random(9);

        for (int round = 0; round < 12; round++)
        {
            var played = await new HeadlessPlayer(c, rng).PlayToEndAsync(maxCommands: 4 + round);   // a few more commands each time (each call counts its own)
            if (played.Outcome is not null) break;
            await c.RequestAsync(q => new LegalActionsQuery(q));
            c.Player.Pump();
            var mirror = c.Player.State!;

            // a second connection of the same player takes over and gets the server's own view
            await using var other = new GameClient(s.Http, store);
            await other.ConnectAsync();
            await other.RequestAsync(q => new AuraZonesQuery(q));     // its reply comes after the snapshot
            other.Player.Pump();
            Same(mirror, other.Player.State!);

            // the takeover closed the first socket: the first client comes back the same way (the fight is still there)
            await c.ReconnectAsync();
            await c.RequestAsync(q => new AuraZonesQuery(q));
            c.Player.Pump();
            Same(other.Player.State!, c.Player.State!);
        }
    }

    private static void Same(CombatState mirror, CombatState server)
    {
        Assert.Equal(server.Round, mirror.Round);
        Assert.Equal(server.Actor, mirror.Actor);
        Assert.Equal(server.TurnOwner, mirror.TurnOwner);
        Assert.Equal(server.Pending, mirror.Pending);
        Assert.Equal(server.Outcome, mirror.Outcome);
        Assert.Equal(server.SurgesLeft, mirror.SurgesLeft);
        Assert.Equal(server.Units.Count, mirror.Units.Count);
        foreach (var u in server.Units)
        {
            var m = mirror.Unit(u.Id);
            Assert.Equal((u.Pos, u.Hp, u.Alive), (m.Pos, m.Hp, m.Alive));
            Assert.Equal(u.Statuses.Order(), m.Statuses.Order());
            Assert.Equal(u.Ongoing.Select(o => o.Kind).Order(), m.Ongoing.Select(o => o.Kind).Order());
        }
    }

    [Fact]
    public async Task Reconnecting_asks_for_a_fresh_snapshot_and_the_token_is_kept()
    {
        await using var s = await Start();
        var store = new MemoryTokenStore();
        await using var c = new GameClient(s.Http, store);

        var first = await c.ConnectAsync();
        Assert.Equal("menu", first.Mode);
        Assert.NotNull(store.Load());
        string token = c.Token!;
        await StartFight(c, 5, "duo", 5);
        int resets = 0;
        c.Player.Reset += _ => resets++;

        var again = await c.ReconnectAsync();
        Assert.Equal("combat", again.Mode);
        Assert.Equal(token, c.Token);                       // the same player: no new registration
        await c.RequestAsync(q => new AuraZonesQuery(q));    // after this reply the snapshot is queued
        Assert.Equal(1, c.Player.Waiting);
        c.Player.Pump();
        Assert.Equal(1, resets);
        Assert.Equal(2, c.Player.State!.Units.Count(u => u.IsHero));
        Assert.False(c.Desynced);
    }

    [Fact]
    public async Task A_stored_token_the_server_does_not_know_is_replaced_by_a_new_registration()
    {
        await using var s = await Start();
        var store = new MemoryTokenStore("no-such-token");
        await using var c = new GameClient(s.Http, store);
        var welcome = await c.ConnectAsync();
        Assert.Equal("menu", welcome.Mode);
        Assert.NotEqual("no-such-token", store.Load());
    }

    [Fact]
    public async Task With_re_registering_off_a_bad_token_is_an_error_that_says_why()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore("no-such-token")) { ReregisterOnBadToken = false };
        var e = await Assert.ThrowsAsync<ServerRefusedException>(() => c.ConnectAsync());
        Assert.Equal("BadToken", e.Refusal.Reason);
    }

    [Fact]
    public async Task A_takeover_is_reported_as_a_disconnect()
    {
        await using var s = await Start();
        var store = new MemoryTokenStore();
        await using var first = new GameClient(s.Http, store);
        var gone = new TaskCompletionSource<string>();
        first.Disconnected += why => gone.TrySetResult(why);
        await first.ConnectAsync();

        await using var second = new GameClient(s.Http, store);
        await second.ConnectAsync();

        Assert.Contains("took over", await gone.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.False(first.Connected);
        Assert.True(second.Connected);
    }

    [Fact]
    public async Task The_player_shows_one_event_at_a_time_and_a_snapshot_drops_what_came_before()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore());
        await c.ConnectAsync();
        await StartFight(c, 5, "default", 8);
        await c.RequestAsync(q => new EndTurnCmd(q));
        await c.RequestAsync(q => new LegalActionsQuery(q));

        var player = c.Player;
        var log = new List<string>();
        player.Playing += (e, st) => log.Add("playing " + e.GetType().Name);
        player.Played += (e, st) => log.Add("played " + e.GetType().Name);
        int waiting = player.Waiting;
        Assert.True(waiting > 1, "Ending a turn should queue several events.");

        Assert.NotNull(player.Step());
        Assert.Equal(waiting - 1, player.Waiting);
        Assert.Equal(2, log.Count);
        Assert.StartsWith("playing", log[0]);
        Assert.StartsWith("played", log[1]);

        // a snapshot supersedes whatever is queued
        player.Enqueue(new CombatSnapshot(1, 0, player.State!.Map, "west", 1, [], [], null, null, null, null, null, []));
        Assert.Equal(1, player.Waiting);
    }

    [Fact]
    public void The_token_file_round_trips_and_a_missing_file_is_no_token()
    {
        string dir = Path.Combine(Path.GetTempPath(), "blaze-token-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileTokenStore(Path.Combine(dir, "sub", "token.txt"));
            Assert.Null(store.Load());
            store.Save("abc123");
            Assert.Equal("abc123", new FileTokenStore(Path.Combine(dir, "sub", "token.txt")).Load());
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
