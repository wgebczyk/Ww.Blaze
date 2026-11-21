using System.Net.WebSockets;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// The session actor of one player (architecture 6.1): one loop reads one queue, so the engine needs no locks. Everything that touches the fight goes through
/// the queue: client messages, a new socket taking over, a socket that went away, and the reaction timeout. The fight belongs to the player, not to the socket,
/// so a takeover or a reconnect finds it where it was.
/// Modes (architecture 6.2): menu, dungeon (the map), combat (a fight, in a level or a sandbox encounter), result (a level that ended). A dungeon run is saved at its checkpoints
/// (<see cref="DungeonSaves"/>) and picked up again on connect, so a server restart loses at most the fight in progress.
/// </summary>
public sealed class PlayerSession
{
    private abstract record Work;
    private sealed record Attach(Connection Conn, Hello Hello) : Work;
    private sealed record Detach(Connection Conn) : Work;
    private sealed record Message(Connection Conn, ClientMessage Msg) : Work;
    private sealed record Rejected(Connection Conn, string Reason) : Work;
    private sealed record Timeout(int Generation, int PromptId) : Work;

    private readonly Channel<Work> _inbox = Channel.CreateUnbounded<Work>(new UnboundedChannelOptions { SingleReader = true });
    private readonly ServerOptions _options;
    private readonly ISaveStore _store;
    private readonly ILogger _log;
    private readonly Task _loop;

    // owned by the loop
    private Connection? _conn;
    private long _seq;
    private R.Encounter? _fight;          // the fight on screen (a dungeon's, or a sandbox encounter); stays after it ends until the player continues
    private R.DungeonState? _dungeon;
    private PartySpec? _party;
    private LevelSpec? _level;
    private long _savedVersion;
    private long _loggedSeed = long.MinValue;
    private int _generation, _sentEvents;
    private int _timerPrompt = -1;
    private CancellationTokenSource? _timer;

    public PlayerSession(string playerId, ServerOptions options, ISaveStore store, ILogger log)
    {
        PlayerId = playerId;
        _options = options;
        _store = store;
        _log = log;
        _loop = Task.Run(Loop);
    }

    public string PlayerId { get; }

    /// <summary>A socket that has said Hello with a good token. It becomes the session's connection; an older one is closed (takeover).</summary>
    public void Connect(Connection conn, Hello hello) => _inbox.Writer.TryWrite(new Attach(conn, hello));
    public void Disconnect(Connection conn) => _inbox.Writer.TryWrite(new Detach(conn));
    public void Post(Connection conn, ClientMessage msg) => _inbox.Writer.TryWrite(new Message(conn, msg));

    /// <summary>A message that could not be read: the client is told, nothing else happens.</summary>
    public void Reject(Connection conn, string reason) => _inbox.Writer.TryWrite(new Rejected(conn, reason));

    public async Task StopAsync()
    {
        _inbox.Writer.TryComplete();
        await _loop.ConfigureAwait(false);
    }

    private async Task Loop()
    {
        await foreach (var work in _inbox.Reader.ReadAllAsync())
        {
            try { Handle(work); }
            catch (Exception e)
            {
                _log.LogError(e, "Session {Player}: {Work} failed", PlayerId, work.GetType().Name);
                if (work is Message m && m.Conn == _conn) Send(new Refused(Next(), m.Msg.Seq, "InternalError"));
            }
        }
        CancelTimer();
        _fight?.Dispose();
        _dungeon?.Fight?.Dispose();
        if (_conn is { } c) await c.CloseAsync(WebSocketCloseStatus.EndpointUnavailable, "Server stopping");
    }

    private long Next() => ++_seq;

    private void Send(ServerMessage m) => _conn?.Send(ProtocolJson.Write(m));

    private void Handle(Work work)
    {
        switch (work)
        {
            case Attach a:
                if (_conn is { } old) _ = old.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Another connection took over");
                _conn = a.Conn;
                _seq = 0;
                if (_dungeon is null && _fight is null) ResumeLevel();
                Send(new Welcome(Next(), a.Hello.Seq, ProtocolInfo.Version, CatalogBuilder.Build().Version, Mode()));
                SendCurrent(a.Hello.Seq);
                ArmTimeout();
                break;

            case Detach d:
                if (_conn == d.Conn) _conn = null;
                break;

            case Message m when m.Conn == _conn:
                OnMessage(m.Msg);
                break;

            case Rejected r when r.Conn == _conn:
                Send(new Refused(Next(), 0, r.Reason));
                break;

            case Timeout t when t.Generation == _generation && _fight?.PendingReaction is { } p && p.Id == t.PromptId:
                _timerPrompt = -1;
                _log.LogInformation("Session {Player}: reaction prompt {Prompt} timed out, declined", PlayerId, p.Id);
                Apply(new R.DeclineCommand(), replyTo: null);
                break;
        }
    }

    private void OnMessage(ClientMessage msg)
    {
        switch (msg)
        {
            case Hello:
                Send(new Refused(Next(), msg.Seq, "AlreadyHello"));
                return;

            case StartSandboxEncounter s:
                StartSandbox(s);
                return;

            case StartSandboxLevel s:
                StartLevel(s);
                return;

            case MoveToRoomCmd or EnterBossCmd or SpendSurgesCmd or LeaveLevelCmd:
                OnDungeonCommand(msg);
                return;

            case ContinueCmd:
                OnContinue(msg.Seq);
                return;

            case BossWarningQuery:
                OnBossWarning(msg.Seq);
                return;
        }

        if (_fight is null)
        {
            Send(new Refused(Next(), msg.Seq, "NoFight"));
            return;
        }

        if (Wire.ToEngine(msg) is { } cmd) Apply(cmd, msg.Seq);
        else if (Wire.Answer(_fight, msg, Next()) is { } reply) Send(reply);
        else Send(new Refused(Next(), msg.Seq, "UnknownMessage", msg.GetType().Name));
    }

    private void StartSandbox(StartSandboxEncounter s)
    {
        if (!_options.Development)
        {
            Send(new Refused(Next(), s.Seq, "NotAvailable", "Sandbox commands exist only in development."));
            return;
        }
        R.DoorSide entry;
        try { entry = Wire.ParseEntry(s.Entry); }
        catch (ArgumentException) { Send(new Refused(Next(), s.Seq, "BadEntry", s.Entry)); return; }

        var (fight, why) = Sandbox.Create(s.Level, s.PartyPreset, s.RoomSeed, entry);
        if (fight is null) { Send(new Refused(Next(), s.Seq, why!, s.PartyPreset)); return; }

        DropEverything();
        _fight = fight;
        _generation++;
        SendSnapshot(s.Seq);
        ArmTimeout();
    }

    /// <summary>Development only: a whole level for a preset party. Replaces whatever the player was doing (it is a test tool, D12).</summary>
    private void StartLevel(StartSandboxLevel s)
    {
        if (!_options.Development)
        {
            Send(new Refused(Next(), s.Seq, "NotAvailable", "Sandbox commands exist only in development."));
            return;
        }
        if (s.Level is < 1 or > 30) { Send(new Refused(Next(), s.Seq, "BadLevel")); return; }
        if (s.Rooms is < 6 or > 12) { Send(new Refused(Next(), s.Seq, "BadRooms", s.Rooms.ToString())); return; }
        if (!Sandbox.Presets.TryGetValue(s.PartyPreset, out var classes)) { Send(new Refused(Next(), s.Seq, "UnknownPreset", s.PartyPreset)); return; }

        DropEverything();
        _party = new PartySpec(classes);
        _level = new LevelSpec(s.Level, s.Rooms, s.FinalBoss || Ww.Blaze.Content.ContentIds.HasFinalBoss(s.Level));   // levels 10, 14, 19, 24 and 30 always end in their final boss
        _dungeon = DungeonSaves.Start(_party, _level, s.Seed);
        Prepare(_dungeon);
        _savedVersion = 0;
        Checkpoint();
        _generation++;
        SendCurrent(s.Seq);
    }

    private static void Prepare(R.DungeonState d)
    {
        d.RecordFightEvents = true;
        d.HeroReactions = R.HeroReactionMode.Ask;
    }

    private string Mode() => _fight is not null ? "combat" : _dungeon is null ? "menu" : _dungeon.Phase == R.DungeonPhase.Over ? "result" : "dungeon";

    /// <summary>Picks up the level the player left (a restart, a crash): back on the map at the last checkpoint.</summary>
    private void ResumeLevel()
    {
        try
        {
            if (DungeonSaves.Resume(_store, PlayerId) is not { } r) return;
            (_dungeon, _party, _level) = r;
            Prepare(_dungeon);
            _savedVersion = _dungeon.Checkpoint.Version;
            _log.LogInformation("Session {Player}: level resumed at checkpoint {Version}", PlayerId, _savedVersion);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException or ArgumentException)
        {
            _log.LogError(e, "Session {Player}: the saved level could not be read", PlayerId);
        }
    }

    private void DropEverything()
    {
        CancelTimer();
        _fight?.Dispose();
        _dungeon?.Fight?.Dispose();
        _fight = null;
        _dungeon = null;
    }

    /// <summary>Writes the run's last checkpoint when it is newer than the one stored.</summary>
    private void Checkpoint()
    {
        if (_dungeon is null || _party is null || _level is null || _dungeon.Checkpoint.Version <= _savedVersion) return;
        _store.SaveWorld(PlayerId, DungeonSaves.Capture(_dungeon, _party, _level));
        _savedVersion = _dungeon.Checkpoint.Version;
    }

    /// <summary>The state the player's screen needs now: the fight, or the dungeon map or result. Nothing in the menu.</summary>
    private void SendCurrent(long replyTo)
    {
        if (_fight is not null) SendSnapshot(replyTo);
        else if (_dungeon is not null) Send(Wire.Dungeon(_dungeon, Next(), replyTo));
    }

    private void OnDungeonCommand(ClientMessage msg)
    {
        if (_dungeon is null || _fight is not null || _dungeon.Phase != R.DungeonPhase.Map)
        {
            Send(new Refused(Next(), msg.Seq, _dungeon is null ? "NoLevel" : "WrongMode", Mode()));
            return;
        }
        var d = _dungeon;
        R.DungeonResult result;
        int done = 0;
        switch (msg)
        {
            case MoveToRoomCmd m when d.Map.Rooms.FirstOrDefault(r => r.Id == m.RoomId)?.Kind == R.RoomKind.Boss:
                result = new R.DungeonResult(R.DungeonRefusal.NotNextDoor, "UseEnterBoss");
                break;
            case MoveToRoomCmd or LeaveLevelCmd:
                result = d.Apply(Wire.ToDungeon(msg)!);
                break;
            case EnterBossCmd enter:
                if (d.Map.Neighbours(d.Here).FirstOrDefault(r => r.Kind == R.RoomKind.Boss) is not { } boss) result = new R.DungeonResult(R.DungeonRefusal.NotNextDoor, "NoBossHere");
                else if (d.Config.FinalBoss && d.BossDoorOpen && !enter.Confirmed) result = new R.DungeonResult(R.DungeonRefusal.BossWarning);   // the gate warning stands in between (M3.6)
                else result = d.Apply(new R.MoveToRoom(boss.Id));
                break;
            case SpendSurgesCmd sp:
                result = new R.DungeonResult(R.DungeonRefusal.None);
                foreach (var hero in sp.Heroes is { Count: > 0 } list ? list.Select(h => (int?)h) : [null])
                {
                    result = d.Apply(new R.SpendSurge(hero));
                    if (!result.Ok) break;
                    done++;
                }
                break;
            default:
                result = new R.DungeonResult(R.DungeonRefusal.WrongPhase);
                break;
        }

        Send(new CommandResult(Next(), msg.Seq, result.Ok, result.Ok ? null : result.Refusal.ToString(), result.Ok ? null : result.Detail ?? (done > 0 ? $"done {done}" : null)));
        if (!result.Ok && done == 0) return;

        Checkpoint();
        if (d.Phase == R.DungeonPhase.Fight)
        {
            _fight = d.Fight;
            _generation++;
            SendSnapshot(0);
            ArmTimeout();
        }
        else Send(Wire.Dungeon(d, Next(), 0));
    }

    /// <summary>The facts of the gate warning: only on the map, with an open boss door next to the party, on a final-boss level.</summary>
    private void OnBossWarning(long seq)
    {
        if (_dungeon is not { Phase: R.DungeonPhase.Map } d || _fight is not null || !d.Config.FinalBoss || !d.BossDoorOpen || !d.Map.Neighbours(d.Here).Any(r => r.Kind == R.RoomKind.Boss))
        {
            Send(new Refused(Next(), seq, "NoBossWarning", Mode()));
            return;
        }
        Send(Wire.BossWarning(d, Next(), seq));
    }

    /// <summary>Leaves the finished fight for the map or the level result; leaves the result for the menu.</summary>
    private void OnContinue(long seq)
    {
        if (_fight is { IsOver: true })
        {
            CancelTimer();
            _fight.Dispose();
            _fight = null;
            Send(new CommandResult(Next(), seq, true));
            if (_dungeon is not null) Send(Wire.Dungeon(_dungeon, Next(), 0));
            return;
        }
        if (_fight is null && _dungeon is { Phase: R.DungeonPhase.Over })
        {
            _store.SaveWorld(PlayerId, new WorldSave(SaveMigrations.CurrentVersion, CatalogBuilder.Build().Version, "menu", _party!, _level!, null));
            _dungeon = null;
            _savedVersion = 0;
            Send(new CommandResult(Next(), seq, true));
            return;
        }
        Send(new Refused(Next(), seq, "NothingToContinue", Mode()));
    }

    /// <summary>A fight of the level ended (the dungeon state has settled it): save the checkpoint and the combat log. The fight view stays until the player continues.</summary>
    private void AfterDungeonFight()
    {
        if (_dungeon is not { } d) return;
        Checkpoint();
        if (d.LastFight is { } done && done.Seed != _loggedSeed)
        {
            _loggedSeed = done.Seed;
            if (DungeonSaves.LogOf(PlayerId, d) is { } log) _store.AddCombatLog(PlayerId, log);
        }
    }

    /// <summary>The snapshot is the whole state, so the events that made it need not be sent: only those after it.</summary>
    private void SendSnapshot(long replyTo)
    {
        var snap = Wire.Snapshot(_fight!, Next(), replyTo);
        _sentEvents = _fight!.Events.Count;
        Send(snap);
    }

    private void Apply(R.Command cmd, long? replyTo)
    {
        var fight = _fight!;
        var result = _dungeon is { Phase: R.DungeonPhase.Fight } d && ReferenceEquals(d.Fight, fight) ? d.ApplyFight(cmd) : fight.Apply(cmd);
        if (replyTo is { } to) Send(Wire.Result(Next(), to, result));
        if (result.Ok)
        {
            for (int i = _sentEvents; i < fight.Events.Count; i++) Send(Wire.Event(fight.Events[i], Next()));
            _sentEvents = fight.Events.Count;
            if (_dungeon is { Phase: not R.DungeonPhase.Fight }) AfterDungeonFight();
        }
        ArmTimeout();
    }

    // ---------------------------------------------------------------- the reaction timeout

    private void ArmTimeout()
    {
        var p = _fight?.PendingReaction;
        if (p is null) { CancelTimer(); return; }
        if (_timerPrompt == p.Id) return;
        CancelTimer();
        _timerPrompt = p.Id;
        var cts = _timer = new CancellationTokenSource();
        int generation = _generation, id = p.Id;
        _ = Task.Delay(_options.ReactionTimeout, cts.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled) _inbox.Writer.TryWrite(new Timeout(generation, id));
        }, TaskScheduler.Default);
    }

    private void CancelTimer()
    {
        _timer?.Cancel();
        _timer?.Dispose();
        _timer = null;
        _timerPrompt = -1;
    }
}
