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
    private readonly ILogger _log;
    private readonly Task _loop;

    // owned by the loop
    private Connection? _conn;
    private long _seq;
    private R.Encounter? _fight;
    private int _generation, _sentEvents;
    private int _timerPrompt = -1;
    private CancellationTokenSource? _timer;

    public PlayerSession(string playerId, ServerOptions options, ILogger log)
    {
        PlayerId = playerId;
        _options = options;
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
                Send(new Welcome(Next(), a.Hello.Seq, ProtocolInfo.Version, CatalogBuilder.Build().Version, _fight is null ? "menu" : "combat"));
                if (_fight is not null) SendSnapshot(a.Hello.Seq);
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

        CancelTimer();
        _fight?.Dispose();
        _fight = fight;
        _generation++;
        SendSnapshot(s.Seq);
        ArmTimeout();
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
        var result = fight.Apply(cmd);
        if (replyTo is { } to) Send(Wire.Result(Next(), to, result));
        if (result.Ok)
        {
            for (int i = _sentEvents; i < fight.Events.Count; i++) Send(Wire.Event(fight.Events[i], Next()));
            _sentEvents = fight.Events.Count;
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
