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
/// Modes (architecture 6.2, <see cref="SessionMode"/>): the menu, the campaign's screens, a level's map and result, a fight. A dungeon run is saved at its checkpoints
/// (<see cref="DungeonSaves"/>) and picked up again on connect, so a server restart loses at most the fight in progress.
/// This class is the actor and the dispatch (A1); the handlers are in <c>Handlers/</c>, what they share in <see cref="SessionContext"/>.
/// </summary>
public sealed class PlayerSession
{
    private abstract record Work;
    private sealed record Attach(Connection Conn, Hello Hello) : Work;
    private sealed record Detach(Connection Conn) : Work;
    private sealed record Message(Connection Conn, ClientMessage Msg) : Work;
    private sealed record Rejected(Connection Conn, string Reason) : Work;
    private sealed record Timeout(int Generation, int PromptId) : Work;
    private sealed record Idle(int Generation) : Work;

    private readonly Channel<Work> _inbox = Channel.CreateUnbounded<Work>();   // not SingleReader: eviction counts what waits
    private readonly Lock _gate = new();                                       // a connect and the eviction must not cross
    private readonly Action<PlayerSession>? _evicted;
    private CancellationTokenSource? _idle;
    private int _idleGeneration;
    private readonly ServerOptions _options;
    private readonly ILogger _log;
    private readonly Task _loop;

    // owned by the loop
    private readonly SessionContext _ctx;
    private readonly MenuHandlers _menu;
    private readonly SandboxHandlers _sandbox;
    private readonly TownHandlers _town;
    private readonly ProgressHandlers _progress;
    private readonly DungeonHandlers _dungeon;
    private readonly FightHandlers _fight;
    private readonly OverlayHandlers _overlay;

    public PlayerSession(string playerId, ServerOptions options, ISaveStore store, ILogger log, Action<PlayerSession>? evicted = null)
    {
        _evicted = evicted;
        PlayerId = playerId;
        _options = options;
        _log = log;
        _ctx = new SessionContext(playerId, options, store, log, (generation, prompt) => _inbox.Writer.TryWrite(new Timeout(generation, prompt)));
        (_menu, _sandbox, _town, _progress) = (new(_ctx), new(_ctx), new(_ctx), new(_ctx));
        (_dungeon, _fight, _overlay) = (new(_ctx), new(_ctx), new(_ctx));
        _loop = Task.Run(Loop);
    }

    public string PlayerId { get; }

    private Outbox Out => _ctx.Out;

    /// <summary>A socket that has said Hello with a good token. It becomes the session's connection; an older one is closed (takeover).</summary>
    /// <returns>False when the session has ended (idle too long): the caller makes a new one.</returns>
    public bool Connect(Connection conn, Hello hello)
    {
        lock (_gate) return _inbox.Writer.TryWrite(new Attach(conn, hello));
    }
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
                if (work is Message m && m.Conn == Out.Conn) Out.Refuse(m.Msg.Seq, "InternalError");
                Recover();
            }
        }
        _idle?.Cancel();
        _ctx.Fight.Drop();
        _ctx.State.Dungeon?.Fight?.Dispose();
        if (Out.Conn is { } c) await c.CloseAsync(WebSocketCloseStatus.EndpointUnavailable, "Server stopping");
    }

    /// <summary>After a failure: if memory cannot be trusted, go back to what is stored and show it. A store that is still failing leaves the session stale, and the next work tries again.</summary>
    private void Recover()
    {
        if (!_ctx.Saves.Stale && _ctx.Fight.Current?.Failed != true) return;
        _ctx.Saves.MarkStale();
        try { _ctx.Reload(); _ctx.Screen.SendCurrent(0); }
        catch (Exception e) { _log.LogError(e, "Session {Player}: could not reload", PlayerId); }
    }

    private void ArmIdle()
    {
        _idle?.Cancel();
        var cts = _idle = new CancellationTokenSource();
        int generation = ++_idleGeneration;
        _ = Task.Delay(_options.SessionIdleTimeout, cts.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled) _inbox.Writer.TryWrite(new Idle(generation));
        }, TaskScheduler.Default);
    }

    private void Evict()
    {
        lock (_gate)
        {
            if (_inbox.Reader.Count > 0) { ArmIdle(); return; }   // something arrived meanwhile
            _inbox.Writer.TryComplete();                          // the loop ends and disposes the fight
        }
        _log.LogInformation("Session {Player}: idle, unloaded", PlayerId);
        _evicted?.Invoke(this);
    }

    private void Handle(Work work)
    {
        if (_ctx.Saves.Stale && work is Attach or Message) _ctx.Reload();
        switch (work)
        {
            case Attach a:
                _idle?.Cancel();
                _idleGeneration++;
                if (Out.Attach(a.Conn) is { } old) _ = old.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Another connection took over");
                if (_ctx.State.Dungeon is null && _ctx.Fight.Current is null) _ctx.ResumeLevel();
                Out.Send(new Welcome(Out.Next(), a.Hello.Seq, ProtocolInfo.Version, CatalogBuilder.Build().Version, _ctx.Screen.ModeName()));
                _ctx.Screen.SendCurrent(a.Hello.Seq);
                _ctx.Fight.ArmTimeout();
                break;

            case Detach d:
                if (Out.Conn == d.Conn) { Out.Detach(); ArmIdle(); }
                break;

            case Idle i when i.Generation == _idleGeneration && Out.Conn is null:
                Evict();
                break;

            case Message m when m.Conn == Out.Conn:
                OnMessage(m.Msg);
                break;

            case Rejected r when r.Conn == Out.Conn:
                Out.Refuse(0, r.Reason);
                break;

            case Timeout t when _ctx.Fight.IsDue(t.Generation, t.PromptId):
                _log.LogInformation("Session {Player}: reaction prompt {Prompt} timed out, declined", PlayerId, t.PromptId);
                _ctx.Apply(new R.DeclineCommand(), replyTo: null);
                break;
        }
    }

    private void OnMessage(ClientMessage msg)
    {
        switch (msg)
        {
            case Hello: Out.Refuse(msg.Seq, "AlreadyHello"); break;

            // development only
            case StartSandboxEncounter s: _sandbox.StartSandbox(s); break;
            case StartSandboxLevel s: _sandbox.StartLevel(s); break;
            case StartSandboxCampaign s: _sandbox.StartCampaign(s); break;

            // the main menu
            case WorldSummaryQuery: _menu.OnWorldSummary(msg.Seq); break;
            case NewGameCmd: _menu.OnNewGame(msg.Seq); break;
            case HeroOptionsQuery: _menu.OnHeroOptions(msg.Seq); break;
            case HeroPreviewQuery q: _menu.OnHeroPreview(q); break;
            case CreateHeroCmd c: _menu.OnCreateHero(c); break;

            // the world map and the town
            case GoToTownCmd or LeaveTownCmd or OpenTownScreenCmd or CureCmd or RespecCmd or ForgeRuneCmd: _town.OnTownCommand(msg); break;
            case SocketRuneCmd or UnsocketRuneCmd or MoveRuneCmd or BreakRuneCmd: _town.OnRuneCommand(msg); break;
            case ForgeQuery q: _town.OnForgeQuery(q); break;
            case RespecPreviewQuery q: _town.OnRespecPreview(q); break;

            // between levels
            case EnterLevelCmd e: _progress.OnEnterLevel(e); break;
            case EnterQuestCmd q: _progress.OnEnterQuest(q); break;
            case PickUpgradeCmd or LeaveLevelUpCmd or WelcomeHeroCmd: _progress.OnLevelUpCommand(msg); break;
            case LeaveEpilogueCmd: _progress.OnLeaveEpilogue(msg.Seq); break;

            // over every campaign screen
            case HeroSheetQuery q: _overlay.OnHeroSheet(q); break;

            // a level
            case MoveToRoomCmd or EnterBossCmd or SpendSurgesCmd or LeaveLevelCmd: _dungeon.OnDungeonCommand(msg); break;
            case BossWarningQuery: _dungeon.OnBossWarning(msg.Seq); break;
            case ContinueCmd: if (!_fight.TryContinue(msg.Seq)) _dungeon.OnContinue(msg.Seq); break;

            // a fight: everything else
            default: _fight.OnFightMessage(msg); break;
        }
    }
}
