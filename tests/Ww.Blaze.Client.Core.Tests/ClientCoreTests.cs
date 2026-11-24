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
            await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
            await StartFight(c, level, preset, seed);

            var result = await new HeadlessPlayer(c, new Random((int)seed)).PlayToEndAsync(ct: TestContext.Current.CancellationToken);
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
        await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
        await StartFight(c, 8, "default", 21);
        var rng = new Random(9);

        for (int round = 0; round < 12; round++)
        {
            var played = await new HeadlessPlayer(c, rng).PlayToEndAsync(maxCommands: 4 + round, ct: TestContext.Current.CancellationToken);   // a few more commands each time (each call counts its own)
            if (played.Outcome is not null) break;
            await c.RequestAsync(q => new LegalActionsQuery(q), ct: TestContext.Current.CancellationToken);
            c.Player.Pump();
            var mirror = c.Player.State!;

            // a second connection of the same player takes over and gets the server's own view
            await using var other = new GameClient(s.Http, store);
            await other.ConnectAsync(ct: TestContext.Current.CancellationToken);
            await other.RequestAsync(q => new AuraZonesQuery(q), ct: TestContext.Current.CancellationToken);     // its reply comes after the snapshot
            other.Player.Pump();
            Same(mirror, other.Player.State!);

            // the takeover closed the first socket: the first client comes back the same way (the fight is still there)
            await c.ReconnectAsync(ct: TestContext.Current.CancellationToken);
            await c.RequestAsync(q => new AuraZonesQuery(q), ct: TestContext.Current.CancellationToken);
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

        var first = await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
        Assert.Equal("menu", first.Mode);
        Assert.NotNull(store.Load());
        string token = c.Token!;
        await StartFight(c, 5, "duo", 5);
        int resets = 0;
        c.Player.Reset += _ => resets++;

        var again = await c.ReconnectAsync(ct: TestContext.Current.CancellationToken);
        Assert.Equal("combat", again.Mode);
        Assert.Equal(token, c.Token);                       // the same player: no new registration
        await c.RequestAsync(q => new AuraZonesQuery(q), ct: TestContext.Current.CancellationToken);    // after this reply the snapshot is queued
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
        var welcome = await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
        Assert.Equal("menu", welcome.Mode);
        Assert.NotEqual("no-such-token", store.Load());
    }

    [Fact]
    public async Task With_re_registering_off_a_bad_token_is_an_error_that_says_why()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore("no-such-token")) { ReregisterOnBadToken = false };
        var e = await Assert.ThrowsAsync<ServerRefusedException>(() => c.ConnectAsync(ct: TestContext.Current.CancellationToken));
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
        await first.ConnectAsync(ct: TestContext.Current.CancellationToken);

        await using var second = new GameClient(s.Http, store);
        await second.ConnectAsync(ct: TestContext.Current.CancellationToken);

        Assert.Contains("took over", await gone.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.False(first.Connected);
        Assert.True(second.Connected);
    }

    [Fact]
    public async Task The_player_shows_one_event_at_a_time_and_a_snapshot_drops_what_came_before()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore());
        await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
        await StartFight(c, 5, "default", 8);
        await c.RequestAsync(q => new EndTurnCmd(q), ct: TestContext.Current.CancellationToken);
        await c.RequestAsync(q => new LegalActionsQuery(q), ct: TestContext.Current.CancellationToken);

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

    [Fact]
    public async Task The_same_room_seed_and_the_same_choices_give_the_same_fight_every_time()
    {
        await using var s = await Start();
        var results = new List<(HeadlessResult Result, string State)>();
        for (int run = 0; run < 2; run++)
        {
            await using var c = new GameClient(s.Http, new MemoryTokenStore());
            await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
            await StartFight(c, 6, "default", 77);
            var result = await new HeadlessPlayer(c, new Random(5)).PlayToEndAsync(ct: TestContext.Current.CancellationToken);
            var st = c.Player.State!;
            results.Add((result, string.Join(";", st.Units.OrderBy(u => u.Id).Select(u => $"{u.Id}:{u.Hp}:{u.Pos.X},{u.Pos.Y}")) + "|" + st.Round + "|" + st.Outcome));
        }
        Assert.Equal(results[0].Result, results[1].Result);
        Assert.Equal(results[0].State, results[1].State);
    }

    [Fact]
    public async Task A_fight_goes_on_to_the_end_after_the_connection_is_dropped_and_made_again_in_the_middle()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore());
        await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
        await StartFight(c, 6, "default", 31);
        var rng = new Random(2);
        var first = await new HeadlessPlayer(c, rng).PlayToEndAsync(maxCommands: 12, ct: TestContext.Current.CancellationToken);
        Assert.Null(first.Outcome);

        await c.ReconnectAsync(ct: TestContext.Current.CancellationToken);                                         // the fight is the player's, not the socket's
        await c.RequestAsync(q => new AuraZonesQuery(q), ct: TestContext.Current.CancellationToken);
        c.Player.Pump();
        Assert.NotNull(c.Player.State);
        Assert.False(c.Player.State!.IsOver);

        var rest = await new HeadlessPlayer(c, rng).PlayToEndAsync(ct: TestContext.Current.CancellationToken);
        Assert.NotNull(rest.Outcome);
        Assert.Equal(0, first.Refusals + rest.Refusals);
        Assert.False(c.Desynced);
    }

    [Fact]
    public async Task Every_kind_of_message_the_client_can_send_is_answered_over_the_socket()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore());
        var welcome = await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
        Assert.Equal(ProtocolInfo.Version, welcome.ProtocolVersion);
        var catalog = await c.GetCatalogAsync(ct: TestContext.Current.CancellationToken);
        Assert.Equal(catalog.Version, welcome.ContentVersion);
        await StartFight(c, 5, "default", 12);

        var seen = new HashSet<string>();
        foreach (var m in new Func<long, ClientMessage>[] { q => new LegalActionsQuery(q), q => new PreviewMoveQuery(q), q => new AuraZonesQuery(q) })
            seen.Add((await c.RequestAsync(m, ct: TestContext.Current.CancellationToken)).GetType().Name);
        var legal = (LegalActionsReply)await c.RequestAsync(q => new LegalActionsQuery(q), ct: TestContext.Current.CancellationToken);
        var usable = legal.Powers.First(p => p.Usable);
        seen.Add((await c.RequestAsync(q => new PreviewPowerQuery(q, usable.AttackId), ct: TestContext.Current.CancellationToken)).GetType().Name);
        seen.Add((await c.CommandAsync(q => new MoveCmd(q, []), ct: TestContext.Current.CancellationToken)).Ok ? "MoveOk" : "MoveRefused");           // an empty walk is refused, not a crash
        seen.Add((await c.CommandAsync(q => new EndTurnCmd(q), ct: TestContext.Current.CancellationToken)).Ok ? "EndTurnOk" : "EndTurnRefused");
        c.Player.Pump();

        Assert.Contains(nameof(LegalActionsReply), seen);
        Assert.Contains(nameof(MovePreviewReply), seen);
        Assert.Contains(nameof(AuraZonesReply), seen);
        Assert.Contains(nameof(PowerPreviewReply), seen);
        Assert.Contains("EndTurnOk", seen);
        Assert.False(c.Desynced);
    }

    [Fact]
    public async Task A_soak_of_many_fights_over_all_levels_and_presets_ends_without_a_refusal_or_a_gap()
    {
        await using var s = await Start();
        int fights = 0, won = 0, lost = 0;
        var presets = new[] { "default", "duo", "solo" };
        for (int i = 0; i < 90; i++)
        {
            await using var c = new GameClient(s.Http, new MemoryTokenStore());
            await c.ConnectAsync(ct: TestContext.Current.CancellationToken);
            await StartFight(c, 1 + (i * 7) % 30, presets[i % 3], 1000 + i);
            var r = await new HeadlessPlayer(c, new Random(i)).PlayToEndAsync(ct: TestContext.Current.CancellationToken);
            Assert.NotNull(r.Outcome);
            Assert.True(r.Refusals == 0, $"fight {i}: {r.Refusals} refused commands");
            Assert.False(c.Desynced, $"fight {i} lost a message");
            fights++;
            if (r.Outcome == "HeroesWin") won++; else lost++;
        }
        Assert.Equal(90, fights);
        Assert.True(won > 0 && lost > 0, $"won {won}, lost {lost}: random play should both win and lose some fights");
    }
}

