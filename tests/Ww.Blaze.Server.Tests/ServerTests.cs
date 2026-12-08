using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using System.Threading.Tasks;

namespace Ww.Blaze.Server.Tests;

/// <summary>M2.8: the real host on a free port, real sockets, JSON in and out.</summary>
public sealed class ServerTests
{
    internal sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public HttpClient Client { get; } = new();
        public async Task<string> RegisterAsync() => (await (await Client.PostAsync(new Uri(Http, "/register"), null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        public async ValueTask DisposeAsync() { Client.Dispose(); await App.StopAsync(); await App.DisposeAsync(); }
    }

    internal static async Task<Running> Start(bool development = true, double reactionSeconds = 30, string? saveFile = null, ISaveStore? store = null, double idleSeconds = 1800)
    {
        var app = ServerHost.Build(new ServerOptions { Development = development, ReactionTimeout = TimeSpan.FromSeconds(reactionSeconds), HelloTimeout = TimeSpan.FromSeconds(2), SaveFile = saveFile, SessionIdleTimeout = TimeSpan.FromSeconds(idleSeconds) },
            ["--urls", "http://127.0.0.1:0"], store);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new Running { App = app, Http = new Uri(address) };
    }

    /// <summary>A client of the socket: sends client messages with its own sequence, reads server messages.</summary>
    internal sealed class Client : IAsyncDisposable
    {
        private readonly ClientWebSocket _ws = new();
        private long _seq;
        public static async Task<Client> Open(Running s)
        {
            var c = new Client();
            await c._ws.ConnectAsync(new Uri(new UriBuilder(s.Http) { Scheme = "ws", Path = "/ws" }.ToString()), CancellationToken.None);
            return c;
        }
        public WebSocketState State => _ws.State;
        public WebSocketCloseStatus? CloseStatus => _ws.CloseStatus;

        public async Task<long> Send(Func<long, ClientMessage> make)
        {
            var m = make(++_seq);
            await _ws.SendAsync(Encoding.UTF8.GetBytes(ProtocolJson.Write(m)), WebSocketMessageType.Text, true, CancellationToken.None);
            return m.Seq;
        }

        public Task<long> Hello(string token) => Send(s => new Hello(s, token));

        public async Task SendRaw(string text) => await _ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

        /// <summary>The next server message, or null when the socket closed.</summary>
        public async Task<ServerMessage?> Next(double seconds = 10)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
            var buffer = new byte[16 * 1024];
            using var all = new MemoryStream();
            while (true)
            {
                var r = await _ws.ReceiveAsync(buffer, cts.Token);
                if (r.MessageType == WebSocketMessageType.Close)
                {
                    try { await _ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); } catch (WebSocketException) { }
                    return null;
                }
                all.Write(buffer, 0, r.Count);
                if (r.EndOfMessage) return ProtocolJson.ReadServer(Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length));
            }
        }

        public async Task<T> Expect<T>() where T : ServerMessage
        {
            var m = await Next();
            await Assert.That(m).IsNotNull();
            return (await Assert.That(m).IsTypeOf<T>())!;
        }

        /// <summary>Reads until a message of the type shows up (events and replies in between are skipped).</summary>
        public async Task<T> Until<T>(Func<T, bool>? where = null, int limit = 2000) where T : ServerMessage
        {
            for (int i = 0; i < limit; i++)
            {
                var m = await Next() ?? throw new InvalidOperationException("The socket closed while waiting for " + typeof(T).Name);
                if (m is T t && (where is null || where(t))) return t;
            }
            throw new InvalidOperationException("Not seen: " + typeof(T).Name);
        }

        /// <summary>Walks on from the map, through any corridors (a room not seen yet may be one: the server does not say), into the first fight; the fight and the last map before it.</summary>
        public async Task<(CombatSnapshot Fight, DungeonSnapshot LastMap)> WalkToFight(DungeonSnapshot map)
        {
            for (int step = 0; step < 20; step++)
            {
                var room = map.Map.Rooms.First(r => r.CanEnter && r.Kind != "boss" && r.Visibility == "seen");
                await Send(q => new MoveToRoomCmd(q, room.Id));
                await Assert.That((await Until<CommandResult>()).Ok).IsTrue();
                while (true)
                {
                    var next = await Next() ?? throw new InvalidOperationException("The socket closed on the way to a fight");
                    if (next is CombatSnapshot fight) return (fight, map);
                    if (next is DungeonSnapshot d) { map = d; break; }
                }
            }
            throw new InvalidOperationException("No fight found on the way");
        }

        public async ValueTask DisposeAsync()
        {
            try { if (_ws.State == WebSocketState.Open) await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); } catch (WebSocketException) { }
            _ws.Dispose();
        }
    }

    [Test]
    public async Task Health_and_register_work_and_every_token_is_new()
    {
        await using var s = await Start();
        var health = await s.Client.GetFromJsonAsync<JsonElement>(new Uri(s.Http, "/health"), TestContext.Current!.Execution.CancellationToken);
        await Assert.That(health.GetProperty("status").GetString()).IsEqualTo("ok");
        string a = await s.RegisterAsync(), b = await s.RegisterAsync();
        await Assert.That(b).IsNotEqualTo(a);
        await Assert.That(a.Length >= 40).IsTrue();
        var catalog = ProtocolJson.ReadCatalog(await s.Client.GetStringAsync(new Uri(s.Http, "/catalog"), TestContext.Current!.Execution.CancellationToken));
        await Assert.That(catalog.Version).IsEqualTo(CatalogBuilder.Build().Version);
    }

    [Test]
    public async Task A_player_registers_connects_starts_a_sandbox_fight_and_gets_a_snapshot()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        await using var c = await Client.Open(s);
        long helloSeq = await c.Hello(token);

        var welcome = await c.Expect<Welcome>();
        await Assert.That(welcome.ReplyTo).IsEqualTo(helloSeq);
        await Assert.That(welcome.Seq).IsEqualTo(1);
        await Assert.That(welcome.Mode).IsEqualTo("menu");
        await Assert.That(welcome.ContentVersion).IsEqualTo(CatalogBuilder.Build().Version);

        long start = await c.Send(q => new StartSandboxEncounter(q, 5, "default", 42, "north"));
        var snap = await c.Expect<CombatSnapshot>();
        await Assert.That(snap.ReplyTo).IsEqualTo(start);
        await Assert.That(snap.Seq).IsEqualTo(2);
        await Assert.That(snap.Entry).IsEqualTo("north");
        await Assert.That(snap.Map.Size).IsEqualTo(16);
        await Assert.That(snap.Units.Count).IsEqualTo(4 + Sandbox.Foes);
        await Assert.That(snap.Actor ?? (snap.Pending is null ? null : snap.Pending.Reactor)).IsNotNull();

        // a query is answered from the fight
        if (snap.Actor is not null)
        {
            long q = await c.Send(x => new LegalActionsQuery(x));
            var legal = await c.Expect<LegalActionsReply>();
            await Assert.That(legal.ReplyTo).IsEqualTo(q);
            await Assert.That(legal.Actor).IsEqualTo(snap.Actor);
        }
    }

    [Test]
    public async Task The_welcome_says_when_the_clients_catalog_is_out_of_date()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync(), current = CatalogBuilder.Build().Version;
        foreach (var (known, stale) in new[] { ((string?)null, false), (current, false), ("an-older-catalog", true) })
        {
            await using var c = await Client.Open(s);
            await c.Send(q => new Hello(q, token, known));
            var welcome = await c.Expect<Welcome>();
            await Assert.That(welcome.CatalogStale).IsEqualTo(stale);
            await Assert.That(welcome.ContentVersion).IsEqualTo(current);
        }
    }

    [Test]
    public async Task A_bad_token_a_missing_hello_and_a_wrong_protocol_are_turned_away()
    {
        await using var s = await Start();

        await using (var c = await Client.Open(s))
        {
            await c.Hello("not-a-token");
            var r = await c.Expect<Refused>();
            await Assert.That(r.Reason).IsEqualTo("BadToken");
            await Assert.That(await c.Next()).IsNull();
        }
        await using (var c = await Client.Open(s))
        {
            await c.Send(q => new LegalActionsQuery(q));
            await Assert.That((await c.Expect<Refused>()).Reason).IsEqualTo("HelloExpected");
            await Assert.That(await c.Next()).IsNull();
        }
        await using (var c = await Client.Open(s))
        {
            string token = await s.RegisterAsync();
            await c.Send(q => new Hello(q, token, null, 999));
            await Assert.That((await c.Expect<Refused>()).Reason).IsEqualTo("ProtocolVersion");
            await Assert.That(await c.Next()).IsNull();
        }
        await using (var c = await Client.Open(s))       // says nothing at all
        {
            await Assert.That((await c.Expect<Refused>()).Reason).IsEqualTo("HelloTimeout");
            await Assert.That(await c.Next()).IsNull();
        }
    }

    [Test]
    public async Task Sandbox_commands_exist_only_in_development_and_bad_input_is_refused()
    {
        await using (var prod = await Start(development: false))
        {
            await using var c = await Client.Open(prod);
            await c.Hello(await prod.RegisterAsync());
            await c.Expect<Welcome>();
            await c.Send(q => new StartSandboxEncounter(q, 5, "default", 1));
            await Assert.That((await c.Expect<Refused>()).Reason).IsEqualTo("NotAvailable");
        }
        await using var dev = await Start();
        await using var d = await Client.Open(dev);
        await d.Hello(await dev.RegisterAsync());
        await d.Expect<Welcome>();
        await d.Send(q => new StartSandboxEncounter(q, 0, "default", 1));
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("BadLevel");
        await d.Send(q => new StartSandboxEncounter(q, 5, "nobody", 1));
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("UnknownPreset");
        await d.Send(q => new StartSandboxEncounter(q, 5, "default", 1, "up"));
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("BadEntry");
        await d.Send(q => new LegalActionsQuery(q));
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("NoFight");
        await d.Send(q => new Hello(q, "x"));
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("AlreadyHello");
        await d.SendRaw("{ not json");
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("BadMessage");
        await d.Send(q => new EndTurnCmd(q));                                  // the connection is still fine
        await Assert.That((await d.Expect<CommandResult>()).Refusal).IsEqualTo(Refusals.NoFight);
    }

    [Test]
    public async Task A_whole_fight_is_played_over_the_socket_with_sequence_numbers_that_never_skip()
    {
        await using var s = await Start(reactionSeconds: 0.2);
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxEncounter(q, 3, "default", 7));

        long last = 1;
        FightEndedEvent? ended = null;
        var snap = await c.Expect<CombatSnapshot>();
        await Assert.That(snap.Seq).IsEqualTo(last + 1); last = snap.Seq;
        bool myTurn = snap.Actor is not null && snap.Pending is null, waitingForReaction = false;

        for (int i = 0; i < 4000 && ended is null; i++)
        {
            if (myTurn) { await c.Send(q => new EndTurnCmd(q)); myTurn = false; }
            var m = await c.Next() ?? throw new InvalidOperationException("closed");
            await Assert.That(m.Seq).IsEqualTo(last + 1); last = m.Seq;
            switch (m)
            {
                case CommandResult { Ok: false, Refusal: "ReactionPending" }: waitingForReaction = true; break;   // a monster's attack offered a reaction: it times out to decline, then the turn can end
                case CommandResult r: await Assert.That(r.Ok).IsTrue().Because($"{r.Refusal} {r.Detail}"); break;
                case ReactionAnsweredEvent when waitingForReaction: waitingForReaction = false; myTurn = true; break;
                case TurnStartedEvent t when snap.Units[t.Unit].IsHero: myTurn = true; break;
                case FightEndedEvent f: ended = f; break;
            }
        }
        await Assert.That(ended).IsNotNull();
    }

    [Test]
    public async Task A_reaction_prompt_that_is_not_answered_times_out_to_decline()
    {
        await using var s = await Start(reactionSeconds: 0.3);
        string token = await s.RegisterAsync();
        await using var c = await Client.Open(s);
        await c.Hello(token);
        await c.Expect<Welcome>();

        // find a room where a monster's attack asks a hero for a reaction while the party only ends its turns
        for (int seed = 1; seed <= 60; seed++)
        {
            await c.Send(q => new StartSandboxEncounter(q, 8, "default", seed));
            var snap = await c.Until<CombatSnapshot>();
            long guard = 0;
            bool myTurn = snap.Actor is not null && snap.Pending is null;
            ReactionPromptDto? prompt = snap.Pending;
            while (prompt is null && guard++ < 500)
            {
                if (myTurn) { await c.Send(q => new EndTurnCmd(q)); myTurn = false; }
                var m = await c.Next() ?? throw new InvalidOperationException("closed");
                if (m is TurnStartedEvent t && snap.Units[t.Unit].IsHero) myTurn = true;
                if (m is ReactionOfferedEvent o) prompt = o.Prompt;
                if (m is FightEndedEvent) break;
            }
            if (prompt is null) continue;

            var answered = await c.Until<ReactionAnsweredEvent>();
            await Assert.That(answered.Taken).IsFalse();
            await Assert.That(answered.Reactor).IsEqualTo(prompt.Reactor);
            return;
        }
        Assert.Fail("No seed produced a reaction prompt.");
    }

    [Test]
    public async Task A_second_connection_takes_over_and_finds_the_fight_where_it_was()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();

        await using var first = await Client.Open(s);
        await first.Hello(token);
        await first.Expect<Welcome>();
        await first.Send(q => new StartSandboxEncounter(q, 5, "default", 11));
        var before = await first.Expect<CombatSnapshot>();

        await using var second = await Client.Open(s);
        long hello = await second.Hello(token);
        var welcome = await second.Expect<Welcome>();
        await Assert.That(welcome.ReplyTo).IsEqualTo(hello);
        await Assert.That(welcome.Mode).IsEqualTo("combat");
        await Assert.That(welcome.Seq).IsEqualTo(1);                       // the sequence starts again with the connection
        var after = await second.Expect<CombatSnapshot>();
        await Assert.That(after.Round).IsEqualTo(before.Round);
        await Assert.That(after.Units.Select(u => u.Pos)).IsEquivalentTo(before.Units.Select(u => u.Pos), CollectionOrdering.Matching);
        await Assert.That(after.Map.Rows).IsEquivalentTo(before.Map.Rows, CollectionOrdering.Matching);

        // the old socket is closed; the new one works
        await Assert.That(await first.Next()).IsNull();
        await second.Send(q => new AuraZonesQuery(q));
        await second.Expect<AuraZonesReply>();

        // another player is not affected
        await using var other = await Client.Open(s);
        await other.Hello(await s.RegisterAsync());
        await Assert.That((await other.Expect<Welcome>()).Mode).IsEqualTo("menu");
    }

    [Test]
    public async Task A_fight_survives_a_dropped_connection()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        CombatSnapshot before;
        await using (var first = await Client.Open(s))
        {
            await first.Hello(token);
            await first.Expect<Welcome>();
            await first.Send(q => new StartSandboxEncounter(q, 5, "duo", 3));
            before = await first.Expect<CombatSnapshot>();
        }
        await using var again = await Client.Open(s);
        await again.Hello(token);
        await Assert.That((await again.Expect<Welcome>()).Mode).IsEqualTo("combat");
        var after = await again.Expect<CombatSnapshot>();
        await Assert.That(after.Units.Count).IsEqualTo(before.Units.Count);
        await Assert.That(after.Actor).IsEqualTo(before.Actor);
    }
}