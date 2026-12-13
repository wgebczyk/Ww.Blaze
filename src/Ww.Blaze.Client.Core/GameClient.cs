using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Core;

/// <summary>The server said no to a message that needed an answer (a refused Hello, for instance).</summary>
public sealed class ServerRefusedException(Refused refusal) : Exception($"{refusal.Reason}{(refusal.Detail is null ? "" : ": " + refusal.Detail)}")
{
    public Refused Refusal { get; } = refusal;
}

/// <summary>
/// The connection to the server (architecture 2: no UI types). It registers for a device token when it has none and keeps the token, opens the socket, says Hello,
/// and reads. Snapshots and events go into the <see cref="Player"/>'s queue in the order they arrived; replies (command results, query replies, refusals)
/// complete the <see cref="RequestAsync"/> that asked. Because the server numbers every message and the socket keeps order, when a reply arrives every event
/// sent before it is already queued: pump the player after a reply and the state is up to date.
/// </summary>
public enum ClientScreen { None, Dungeon, Combat, Result, World, Town, LevelUp, HeroJoins, Epilogue }

public sealed class GameClient : IAsyncDisposable
{
    private readonly Uri _http;
    private readonly ITokenStore _tokens;
    private readonly HttpClient _httpClient;
    private readonly ConcurrentDictionary<long, TaskCompletionSource<ServerMessage>> _waiting = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private ClientWebSocket? _socket;
    private Task? _reader;
    private long _seq, _lastServerSeq;
    private int _generation;

    /// <param name="server">The server's http address (for example <c>http://localhost:5080</c>); the socket is the same host with <c>/ws</c>.</param>
    public GameClient(Uri server, ITokenStore tokens, HttpClient? http = null)
    {
        _http = server;
        _tokens = tokens;
        _httpClient = http ?? new HttpClient();
    }

    public EventPlayer Player { get; } = new();
    public Welcome? Welcome { get; private set; }

    /// <summary>The latest dungeon snapshot (the map, surges, heroes between fights, the level result); null outside a level. M3.5 builds the Dungeon screen on it.</summary>
    public DungeonSnapshot? Dungeon { get; private set; }

    /// <summary>The latest world map snapshot (M4.2); null until the server has put the player on the world map. Kept after the player goes into a level: a client that has seen one is in a campaign.</summary>
    public WorldSnapshot? World { get; private set; }

    /// <summary>The latest town snapshot (M4.3): the square or the temple; null until the party has been to the town.</summary>
    public TownSnapshot? Town { get; private set; }

    /// <summary>The latest level-up snapshot (M5.3); null outside the level-up screen.</summary>
    public LevelUpSnapshot? LevelUp { get; private set; }

    /// <summary>The latest hero-joins snapshot (M5.4): the prologue's new party member; null outside that screen.</summary>
    public HeroJoinsSnapshot? HeroJoins { get; private set; }

    /// <summary>The latest epilogue snapshot (M5.5); null outside the epilogue.</summary>
    public EpilogueSnapshot? Epilogue { get; private set; }

    /// <summary>A hero-joins snapshot arrived.</summary>
    public event Action<HeroJoinsSnapshot>? HeroJoinsChanged;

    /// <summary>A level-up snapshot arrived (also after a reconnect and after every pick).</summary>
    public event Action<LevelUpSnapshot>? LevelUpChanged;

    /// <summary>A town snapshot arrived (also after a reconnect).</summary>
    public event Action<TownSnapshot>? TownChanged;

    /// <summary>A world snapshot arrived (also after a reconnect).</summary>
    public event Action<WorldSnapshot>? WorldChanged;

    /// <summary>A dungeon snapshot arrived (also after a reconnect).</summary>
    public event Action<DungeonSnapshot>? DungeonChanged;

    /// <summary>Which screen the server last put the player on: a combat snapshot means Combat, a dungeon snapshot Dungeon (or Result when the level is over). None before the first one,
    /// and after the result was left for the menu. Set when the message is read, before the event player has shown it.</summary>
    public ClientScreen Screen { get; private set; }

    /// <summary>The screen changed (raised on the reader's thread; a UI marshals it).</summary>
    public event Action<ClientScreen>? ScreenChanged;

    /// <summary>What the main menu shows about the player's world (M5.1).</summary>
    public async Task<WorldSummaryReply> GetWorldSummaryAsync(CancellationToken ct = default) =>
        await RequestAsync(q => new WorldSummaryQuery(q), ct) as WorldSummaryReply ?? throw new InvalidOperationException("The server did not send the world summary.");

    /// <summary>Waits until everything the server sent before this call has been read: the answer to a cheap query comes after it (messages arrive in order).</summary>
    public async Task FlushAsync(CancellationToken ct = default) => await RequestAsync(q => new LegalActionsQuery(q), ct);
    public bool Connected => _socket?.State == WebSocketState.Open;

    /// <summary>True when a message number was skipped: the mirror may be wrong and a reconnect (a fresh snapshot) fixes it.</summary>
    public bool Desynced { get; private set; }

    /// <summary>A refusal that answers nothing the client asked (a message the server could not read).</summary>
    public event Action<Refused>? Unsolicited;

    /// <summary>The socket ended (closed by the server, taken over, or lost). Not raised for a deliberate dispose.</summary>
    public event Action<string>? Disconnected;

    /// <summary>The token this device uses (null before the first connect).</summary>
    public string? Token => _tokens.Load();

    /// <summary>Registers if needed, opens the socket and says Hello. A snapshot follows in the queue when the server has a fight for this player.</summary>
    public async Task<Welcome> ConnectAsync(CancellationToken ct = default)
    {
        try { return await OpenAsync(_tokens.Load() ?? await RegisterAsync(ct), ct); }
        catch (ServerRefusedException e) when (ReregisterOnBadToken && e.Refusal.Reason == Refusals.BadToken)
        {
            // The server does not know the stored token (it was restarted with an in-memory store, or the world was reset): start a new player.
            return await OpenAsync(await RegisterAsync(ct), ct);
        }
    }

    /// <summary>When the server refuses the stored token, register again instead of failing. On by default; <see cref="FileTokenStore"/> keeps the old token in a backup file, so the old world can be reached again.</summary>
    public bool ReregisterOnBadToken { get; set; } = true;

    private async Task<Welcome> OpenAsync(string token, CancellationToken ct)
    {
        await CloseSocketAsync();
        var ws = new ClientWebSocket();
        await ws.ConnectAsync(new UriBuilder(_http) { Scheme = _http.Scheme == "https" ? "wss" : "ws", Path = "/ws" }.Uri, ct);
        _socket = ws;
        _seq = 0; _lastServerSeq = 0; Desynced = false;
        Player.Clear();
        int generation = ++_generation;
        _reader = Task.Run(() => ReadLoop(ws, generation));

        string? known = Catalog?.Version;
        var reply = await RequestAsync(s => new Hello(s, token, known), ct);
        if (reply is Refused r) { await CloseSocketAsync(); throw new ServerRefusedException(r); }
        var welcome = Welcome = (Welcome)reply;
        // the server's content changed since the catalog was fetched (a new build, another server): fetch it again (review P2)
        if (Catalog is not null && (welcome.CatalogStale || welcome.ContentVersion != Catalog.Version)) await FetchCatalogAsync(ct);
        return welcome;
    }

    /// <summary>The display catalog last fetched, or null. Its version goes into Hello; a Welcome that says it is stale fetches it again.</summary>
    public CatalogDto? Catalog { get; private set; }

    /// <summary>The display catalog (names and one-line descriptions) from the server; its <see cref="CatalogDto.Version"/> is the hash the Welcome also carries.
    /// Fetched once, then kept until the server's content version changes.</summary>
    public async Task<CatalogDto> GetCatalogAsync(CancellationToken ct = default) => Catalog ?? await FetchCatalogAsync(ct);

    private async Task<CatalogDto> FetchCatalogAsync(CancellationToken ct) =>
        Catalog = ProtocolJson.ReadCatalog(await _httpClient.GetStringAsync(new Uri(_http, "/catalog"), ct));

    /// <summary>Drops the socket and connects again with the same token: the server sends a fresh snapshot (nothing is replayed).</summary>
    public Task<Welcome> ReconnectAsync(CancellationToken ct = default) => ConnectAsync(ct);

    private async Task<string> RegisterAsync(CancellationToken ct)
    {
        var response = await _httpClient.PostAsync(new Uri(_http, "/register"), null, ct);
        response.EnsureSuccessStatusCode();
        string token = (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("token").GetString()!;
        _tokens.Save(token);
        return token;
    }

    /// <summary>Sends a message and waits for its reply (the server's answer carries the message's number). The make function gets the number.</summary>
    public async Task<ServerMessage> RequestAsync(Func<long, ClientMessage> make, CancellationToken ct = default, TimeSpan? timeout = null)
    {
        var ws = _socket ?? throw new InvalidOperationException("Not connected.");
        var tcs = new TaskCompletionSource<ServerMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        long seq = 0;
        try
        {
            // the lock covers the number and the send only: replies are matched by number, so requests can wait side by side
            await _sendLock.WaitAsync(ct);
            try
            {
                var msg = make(++_seq);
                _waiting[seq = msg.Seq] = tcs;
                await ws.SendAsync(Encoding.UTF8.GetBytes(ProtocolJson.Write(msg)), WebSocketMessageType.Text, true, ct);
            }
            finally { _sendLock.Release(); }
            return await tcs.Task.WaitAsync(timeout ?? TimeSpan.FromSeconds(30), ct);
        }
        finally { _waiting.TryRemove(new KeyValuePair<long, TaskCompletionSource<ServerMessage>>(seq, tcs)); }
    }

    /// <summary>Sends a combat command and returns the server's verdict (the events it caused follow in the queue).</summary>
    public async Task<CommandResult> CommandAsync(Func<long, ClientMessage> make, CancellationToken ct = default) =>
        await RequestAsync(make, ct) switch
        {
            CommandResult r => r,
            Refused f => new CommandResult(f.Seq, f.ReplyTo, false, f.Reason, f.Detail),
            var other => throw new InvalidOperationException("Unexpected reply " + other.GetType().Name)
        };

    // ---------------------------------------------------------------- reading

    private async Task ReadLoop(ClientWebSocket ws, int generation)
    {
        var buffer = new byte[16 * 1024];
        string why = "closed";
        try
        {
            using var all = new MemoryStream();
            while (true)
            {
                var r = await ws.ReceiveAsync(buffer, CancellationToken.None);
                if (r.MessageType == WebSocketMessageType.Close) { why = r.CloseStatusDescription ?? "closed"; break; }
                all.Write(buffer, 0, r.Count);
                if (!r.EndOfMessage) continue;
                string text = Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length);
                all.SetLength(0);
                Receive(text);
            }
        }
        catch (Exception e) { why = e.Message; }   // whatever ends the reading, the waiters and the UI hear of it

        foreach (var key in _waiting.Keys.ToArray())
            if (_waiting.TryRemove(key, out var t)) t.TrySetException(new IOException("The connection ended: " + why));
        if (generation == _generation && !_disposing) Disconnected?.Invoke(why);
    }

    /// <summary>A message of a type this build does not know was skipped (the argument is the type).</summary>
    public event Action<string>? UnknownMessage;

    internal void Receive(string text)
    {
        ServerMessage message;
        try { message = ProtocolJson.ReadServer(text); }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            if (ProtocolJson.UnknownServerMessage(text) is not { } unknown) throw;
            if (unknown.Seq > 0) _lastServerSeq = unknown.Seq;
            if (_waiting.TryRemove(unknown.ReplyTo, out var t)) t.TrySetException(new InvalidOperationException("The server answered with an unknown message: " + unknown.Type));
            UnknownMessage?.Invoke(unknown.Type);
            return;
        }
        Dispatch(message);
    }

    private void Dispatch(ServerMessage m)
    {
        if (m.Seq != _lastServerSeq + 1) Desynced = true;
        _lastServerSeq = m.Seq;
        switch (m)
        {
            case EventMessage: Player.Enqueue(m); break;
            case CombatSnapshot s:
                SetScreen(ClientScreen.Combat);
                Player.Enqueue(s);
                Complete(s.ReplyTo, s);
                break;
            case DungeonSnapshot d:
                Dungeon = d;
                SetScreen(d.Phase == WirePhases.Result ? ClientScreen.Result : ClientScreen.Dungeon);
                DungeonChanged?.Invoke(d);
                Complete(d.ReplyTo, d);
                break;
            case WorldSnapshot w:
                World = w;
                LevelUp = null;
                SetScreen(ClientScreen.World);
                WorldChanged?.Invoke(w);
                Complete(w.ReplyTo, w);
                break;
            case LevelUpSnapshot lu:
                LevelUp = lu;
                SetScreen(ClientScreen.LevelUp);
                LevelUpChanged?.Invoke(lu);
                Complete(lu.ReplyTo, lu);
                break;
            case HeroJoinsSnapshot hj:
                HeroJoins = hj;
                SetScreen(ClientScreen.HeroJoins);
                HeroJoinsChanged?.Invoke(hj);
                Complete(hj.ReplyTo, hj);
                break;
            case EpilogueSnapshot ep:
                Epilogue = ep;
                SetScreen(ClientScreen.Epilogue);
                Complete(ep.ReplyTo, ep);
                break;
            case TownSnapshot t:
                Town = t;
                SetScreen(ClientScreen.Town);
                TownChanged?.Invoke(t);
                Complete(t.ReplyTo, t);
                break;
            case Welcome w:
                if (w.Mode == WireModes.Menu)
                {
                    Dungeon = null; World = null; Town = null; LevelUp = null; HeroJoins = null; Epilogue = null;       // nothing of an earlier world is left (a new game, or a fresh player)
                    SetScreen(ClientScreen.None);
                }
                Complete(w.ReplyTo, w);
                break;
            case CommandResult c: Complete(c.ReplyTo, c); break;
            case Refused f:
                if (!Complete(f.ReplyTo, f)) Unsolicited?.Invoke(f);
                break;
            case MovePreviewReply x: Complete(x.ReplyTo, x); break;
            case EnemyMovePreviewReply x: Complete(x.ReplyTo, x); break;
            case ApproachPreviewReply x: Complete(x.ReplyTo, x); break;
            case PowerPreviewReply x: Complete(x.ReplyTo, x); break;
            case LegalActionsReply x: Complete(x.ReplyTo, x); break;
            case AuraZonesReply x: Complete(x.ReplyTo, x); break;
            case BossWarningReply x: Complete(x.ReplyTo, x); break;
            case HeroSheetReply x: Complete(x.ReplyTo, x); break;
            case RespecPreviewReply x: Complete(x.ReplyTo, x); break;
            case ForgeReply x: Complete(x.ReplyTo, x); break;
            case WorldSummaryReply x: Complete(x.ReplyTo, x); break;
            case HeroOptionsReply x: Complete(x.ReplyTo, x); break;
            case HeroPreviewReply x: Complete(x.ReplyTo, x); break;
        }
    }

    private void SetScreen(ClientScreen s)
    {
        Screen = s;
        ScreenChanged?.Invoke(s);
    }

    private bool Complete(long replyTo, ServerMessage m) => _waiting.TryRemove(replyTo, out var t) && t.TrySetResult(m);

    // ---------------------------------------------------------------- closing

    private bool _disposing;

    private async Task CloseSocketAsync()
    {
        var ws = _socket;
        _socket = null;
        if (ws is null) return;
        _generation++;                                  // the old reader's end is not a disconnect to report
        try { if (ws.State == WebSocketState.Open) await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Bye", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2)); }
        catch (Exception e) when (e is WebSocketException or TimeoutException or ObjectDisposedException) { }
        if (_reader is { } r) { try { await r.WaitAsync(TimeSpan.FromSeconds(2)); } catch (TimeoutException) { ws.Abort(); } }
        ws.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        _disposing = true;
        await CloseSocketAsync();
        _httpClient.Dispose();
    }
}
