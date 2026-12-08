using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using System.Threading.Tasks;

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
        var snap = await Assert.That(reply).IsTypeOf<CombatSnapshot>();
        c.Player.Pump();
        return snap!;
    }

    [Test]
    public async Task A_headless_client_plays_fights_to_the_end_with_random_legal_commands()
    {
        await using var s = await Start();
        var reactions = 0; var moves = 0; var powers = 0;
        foreach (var (seed, preset, level) in new[] { (1L, "default", 5), (2L, "default", 8), (3L, "duo", 3), (4L, "solo", 2), (5L, "default", 12), (6L, "default", 5) })
        {
            await using var c = new GameClient(s.Http, new MemoryTokenStore());
            await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
            await StartFight(c, level, preset, seed);

            var result = await new HeadlessPlayer(c, new Random((int)seed)).PlayToEndAsync(ct: TestContext.Current!.Execution.CancellationToken);
            await Assert.That(result.Outcome).IsNotNull();
            await Assert.That(result.Refusals).IsEqualTo(0);
            await Assert.That(result.Commands > 0).IsTrue();
            await Assert.That(c.Desynced).IsFalse();
            await Assert.That(c.Player.State!.IsOver).IsTrue();
            reactions += result.ReactionsTaken + result.ReactionsDeclined; moves += result.Moves; powers += result.Powers;
        }
        await Assert.That(moves > 0 && powers > 0).IsTrue();
        await Assert.That(reactions > 0).IsTrue().Because("No reaction prompt came up in any fight.");
    }

    [Test]
    public async Task The_mirror_matches_a_fresh_snapshot_at_every_stage_of_a_fight()
    {
        await using var s = await Start();
        var store = new MemoryTokenStore();
        await using var c = new GameClient(s.Http, store);
        await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await StartFight(c, 8, "default", 21);
        var rng = new Random(9);

        for (int round = 0; round < 12; round++)
        {
            var played = await new HeadlessPlayer(c, rng).PlayToEndAsync(maxCommands: 4 + round, ct: TestContext.Current!.Execution.CancellationToken);   // a few more commands each time (each call counts its own)
            if (played.Outcome is not null) break;
            await c.RequestAsync(q => new LegalActionsQuery(q), ct: TestContext.Current!.Execution.CancellationToken);
            c.Player.Pump();
            var mirror = c.Player.State!;

            // a second connection of the same player takes over and gets the server's own view
            await using var other = new GameClient(s.Http, store);
            await other.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
            await other.RequestAsync(q => new AuraZonesQuery(q), ct: TestContext.Current!.Execution.CancellationToken);     // its reply comes after the snapshot
            other.Player.Pump();
            await Same(mirror, other.Player.State!);

            // the takeover closed the first socket: the first client comes back the same way (the fight is still there)
            await c.ReconnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
            await c.RequestAsync(q => new AuraZonesQuery(q), ct: TestContext.Current!.Execution.CancellationToken);
            c.Player.Pump();
            await Same(other.Player.State!, c.Player.State!);
        }
    }

    private static async Task Same(CombatState mirror, CombatState server)
    {
        await Assert.That(mirror.Round).IsEqualTo(server.Round);
        await Assert.That(mirror.Actor).IsEqualTo(server.Actor);
        await Assert.That(mirror.TurnOwner).IsEqualTo(server.TurnOwner);
        await Assert.That(mirror.Pending).IsEqualTo(server.Pending);
        await Assert.That(mirror.Outcome).IsEqualTo(server.Outcome);
        await Assert.That(mirror.SurgesLeft).IsEqualTo(server.SurgesLeft);
        await Assert.That(mirror.Units.Count).IsEqualTo(server.Units.Count);
        foreach (var u in server.Units)
        {
            var m = mirror.Unit(u.Id);
            await Assert.That((m.Pos, m.Hp, m.Alive)).IsEqualTo((u.Pos, u.Hp, u.Alive));
            await Assert.That(m.Statuses.Order()).IsEquivalentTo(u.Statuses.Order(), CollectionOrdering.Matching);
            await Assert.That(m.Ongoing.Select(o => o.Kind).Order()).IsEquivalentTo(u.Ongoing.Select(o => o.Kind).Order(), CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Reconnecting_asks_for_a_fresh_snapshot_and_the_token_is_kept()
    {
        await using var s = await Start();
        var store = new MemoryTokenStore();
        await using var c = new GameClient(s.Http, store);

        var first = await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await Assert.That(first.Mode).IsEqualTo("menu");
        await Assert.That(store.Load()).IsNotNull();
        string token = c.Token!;
        await StartFight(c, 5, "duo", 5);
        int resets = 0;
        c.Player.Reset += _ => resets++;

        var again = await c.ReconnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await Assert.That(again.Mode).IsEqualTo("combat");
        await Assert.That(c.Token).IsEqualTo(token);                       // the same player: no new registration
        await c.RequestAsync(q => new AuraZonesQuery(q), ct: TestContext.Current!.Execution.CancellationToken);    // after this reply the snapshot is queued
        await Assert.That(c.Player.Waiting).IsEqualTo(1);
        c.Player.Pump();
        await Assert.That(resets).IsEqualTo(1);
        await Assert.That(c.Player.State!.Units.Count(u => u.IsHero)).IsEqualTo(2);
        await Assert.That(c.Desynced).IsFalse();
    }

    [Test]
    public async Task A_stored_token_the_server_does_not_know_is_replaced_by_a_new_registration()
    {
        await using var s = await Start();
        var store = new MemoryTokenStore("no-such-token");
        await using var c = new GameClient(s.Http, store);
        var welcome = await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await Assert.That(welcome.Mode).IsEqualTo("menu");
        await Assert.That(store.Load()).IsNotEqualTo("no-such-token");
    }

    [Test]
    public async Task With_re_registering_off_a_bad_token_is_an_error_that_says_why()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore("no-such-token")) { ReregisterOnBadToken = false };
        var e = await Assert.ThrowsAsync<ServerRefusedException>(() => c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken));
        await Assert.That(e!.Refusal.Reason).IsEqualTo("BadToken");
    }

    [Test]
    public async Task A_takeover_is_reported_as_a_disconnect()
    {
        await using var s = await Start();
        var store = new MemoryTokenStore();
        await using var first = new GameClient(s.Http, store);
        var gone = new TaskCompletionSource<string>();
        first.Disconnected += why => gone.TrySetResult(why);
        await first.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);

        await using var second = new GameClient(s.Http, store);
        await second.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);

        await Assert.That(await gone.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current!.Execution.CancellationToken)).Contains("took over");
        await Assert.That(first.Connected).IsFalse();
        await Assert.That(second.Connected).IsTrue();
    }

    [Test]
    public async Task The_player_shows_one_event_at_a_time_and_a_snapshot_drops_what_came_before()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore());
        await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await StartFight(c, 5, "default", 8);
        await c.RequestAsync(q => new EndTurnCmd(q), ct: TestContext.Current!.Execution.CancellationToken);
        await c.RequestAsync(q => new LegalActionsQuery(q), ct: TestContext.Current!.Execution.CancellationToken);

        var player = c.Player;
        var log = new List<string>();
        player.Playing += (e, st) => log.Add("playing " + e.GetType().Name);
        player.Played += (e, st) => log.Add("played " + e.GetType().Name);
        int waiting = player.Waiting;
        await Assert.That(waiting > 1).IsTrue().Because("Ending a turn should queue several events.");

        await Assert.That(player.Step()).IsNotNull();
        await Assert.That(player.Waiting).IsEqualTo(waiting - 1);
        await Assert.That(log.Count).IsEqualTo(2);
        await Assert.That(log[0]).StartsWith("playing");
        await Assert.That(log[1]).StartsWith("played");

        // a snapshot supersedes whatever is queued
        player.Enqueue(new CombatSnapshot(1, 0, player.State!.Map, "west", 1, [], [], null, null, null, null, null, []));
        await Assert.That(player.Waiting).IsEqualTo(1);
    }

    [Test]
    public async Task A_new_fights_opening_events_reach_the_log_after_the_reset_and_do_not_change_the_state()
    {
        var player = new EventPlayer();
        var seen = new List<string>();
        player.Reset += _ => seen.Add("reset");
        player.History += (e, _) => seen.Add("history " + e.GetType().Name);
        player.Played += (e, _) => seen.Add("played " + e.GetType().Name);
        player.Enqueue(new CombatSnapshot(1, 0, new MapDto(2, ["..", ".#"], 3, []), "west", 1, [], [], null, null, null, null, null, [], null, [new TurnStartedEvent(0, 1, 1)]));
        player.Pump();
        await Assert.That(seen).IsEquivalentTo(["reset", "history TurnStartedEvent"]);
    }

    [Test]
    public async Task The_token_file_round_trips_and_a_missing_file_is_no_token()
    {
        string dir = Path.Combine(Path.GetTempPath(), "blaze-token-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileTokenStore(Path.Combine(dir, "sub", "token.txt"));
            await Assert.That(store.Load()).IsNull();
            store.Save("abc123");
            await Assert.That(new FileTokenStore(Path.Combine(dir, "sub", "token.txt")).Load()).IsEqualTo("abc123");

            // another token does not destroy the first one: it is the only key to its world
            store.Save("abc123");
            await Assert.That(Directory.GetFiles(Path.Combine(dir, "sub"), "*.bak")).IsEmpty();
            store.Save("def456");
            await Assert.That(store.Load()).IsEqualTo("def456");
            await Assert.That(File.ReadAllText(Directory.GetFiles(Path.Combine(dir, "sub"), "*.bak").Single())).IsEqualTo("abc123");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Test]
    public async Task The_same_room_seed_and_the_same_choices_give_the_same_fight_every_time()
    {
        await using var s = await Start();
        var results = new List<(HeadlessResult Result, string State)>();
        for (int run = 0; run < 2; run++)
        {
            await using var c = new GameClient(s.Http, new MemoryTokenStore());
            await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
            await StartFight(c, 6, "default", 77);
            var result = await new HeadlessPlayer(c, new Random(5)).PlayToEndAsync(ct: TestContext.Current!.Execution.CancellationToken);
            var st = c.Player.State!;
            results.Add((result, string.Join(";", st.Units.OrderBy(u => u.Id).Select(u => $"{u.Id}:{u.Hp}:{u.Pos.X},{u.Pos.Y}")) + "|" + st.Round + "|" + st.Outcome));
        }
        await Assert.That(results[1].Result).IsEqualTo(results[0].Result);
        await Assert.That(results[1].State).IsEqualTo(results[0].State);
    }

    [Test]
    public async Task A_fight_goes_on_to_the_end_after_the_connection_is_dropped_and_made_again_in_the_middle()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore());
        await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await StartFight(c, 6, "default", 31);
        var rng = new Random(2);
        var first = await new HeadlessPlayer(c, rng).PlayToEndAsync(maxCommands: 12, ct: TestContext.Current!.Execution.CancellationToken);
        await Assert.That(first.Outcome).IsNull();

        await c.ReconnectAsync(ct: TestContext.Current!.Execution.CancellationToken);                                         // the fight is the player's, not the socket's
        await c.RequestAsync(q => new AuraZonesQuery(q), ct: TestContext.Current!.Execution.CancellationToken);
        c.Player.Pump();
        await Assert.That(c.Player.State).IsNotNull();
        await Assert.That(c.Player.State!.IsOver).IsFalse();

        var rest = await new HeadlessPlayer(c, rng).PlayToEndAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await Assert.That(rest.Outcome).IsNotNull();
        await Assert.That(first.Refusals + rest.Refusals).IsEqualTo(0);
        await Assert.That(c.Desynced).IsFalse();
    }

    [Test]
    public async Task Every_kind_of_message_the_client_can_send_is_answered_over_the_socket()
    {
        await using var s = await Start();
        await using var c = new GameClient(s.Http, new MemoryTokenStore());
        var welcome = await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await Assert.That(welcome.ProtocolVersion).IsEqualTo(ProtocolInfo.Version);
        var catalog = await c.GetCatalogAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await Assert.That(welcome.ContentVersion).IsEqualTo(catalog.Version);
        // the Hello of a reconnect names the catalog the client has; the server's is the same, so it is kept (review P2)
        var again = await c.ReconnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
        await Assert.That(again.CatalogStale).IsFalse();
        await Assert.That(c.Catalog).IsSameReferenceAs(catalog);
        await StartFight(c, 5, "default", 12);

        var seen = new HashSet<string>();
        foreach (var m in new Func<long, ClientMessage>[] { q => new LegalActionsQuery(q), q => new PreviewMoveQuery(q), q => new AuraZonesQuery(q) })
            seen.Add((await c.RequestAsync(m, ct: TestContext.Current!.Execution.CancellationToken)).GetType().Name);
        var legal = (LegalActionsReply)await c.RequestAsync(q => new LegalActionsQuery(q), ct: TestContext.Current!.Execution.CancellationToken);
        var usable = legal.Powers.First(p => p.Usable);
        seen.Add((await c.RequestAsync(q => new PreviewPowerQuery(q, usable.AttackId), ct: TestContext.Current!.Execution.CancellationToken)).GetType().Name);
        seen.Add((await c.CommandAsync(q => new MoveCmd(q, []), ct: TestContext.Current!.Execution.CancellationToken)).Ok ? "MoveOk" : "MoveRefused");           // an empty walk is refused, not a crash
        seen.Add((await c.CommandAsync(q => new EndTurnCmd(q), ct: TestContext.Current!.Execution.CancellationToken)).Ok ? "EndTurnOk" : "EndTurnRefused");
        c.Player.Pump();

        await Assert.That(seen).Contains(nameof(LegalActionsReply));
        await Assert.That(seen).Contains(nameof(MovePreviewReply));
        await Assert.That(seen).Contains(nameof(AuraZonesReply));
        await Assert.That(seen).Contains(nameof(PowerPreviewReply));
        await Assert.That(seen).Contains("EndTurnOk");
        await Assert.That(c.Desynced).IsFalse();
    }

    [Test]
    public async Task A_soak_of_many_fights_over_all_levels_and_presets_ends_without_a_refusal_or_a_gap()
    {
        await using var s = await Start();
        int fights = 0, won = 0, lost = 0;
        var presets = new[] { "default", "duo", "solo" };
        for (int i = 0; i < 90; i++)
        {
            await using var c = new GameClient(s.Http, new MemoryTokenStore());
            await c.ConnectAsync(ct: TestContext.Current!.Execution.CancellationToken);
            await StartFight(c, 1 + (i * 7) % 30, presets[i % 3], 1000 + i);
            var r = await new HeadlessPlayer(c, new Random(i)).PlayToEndAsync(ct: TestContext.Current!.Execution.CancellationToken);
            await Assert.That(r.Outcome).IsNotNull();
            await Assert.That(r.Refusals == 0).IsTrue().Because($"fight {i}: {r.Refusals} refused commands");
            await Assert.That(c.Desynced).IsFalse().Because($"fight {i} lost a message");
            fights++;
            if (r.Outcome == "HeroesWin") won++; else lost++;
        }
        await Assert.That(fights).IsEqualTo(90);
        await Assert.That(won > 0 && lost > 0).IsTrue().Because($"won {won}, lost {lost}: random play should both win and lose some fights");
    }
}
