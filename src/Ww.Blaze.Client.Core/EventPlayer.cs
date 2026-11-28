using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Core;

/// <summary>
/// The queue between the socket and the screen. The socket fills it (any thread); the screen takes one event at a time with <see cref="Step"/>, plays its animation
/// for it, and the state moves on only then, so what is drawn always matches the event being shown. A snapshot replaces the state and drops what was queued before it.
/// Use from one thread (the UI thread, or the test): <see cref="Enqueue"/> is the only member safe to call from the socket's thread.
/// </summary>
public sealed class EventPlayer
{
    private readonly object _gate = new();
    private readonly Queue<ServerMessage> _queue = new();

    /// <summary>The fight, or null until the first snapshot has been applied.</summary>
    public CombatState? State { get; private set; }

    /// <summary>Called with an event before the state applies it (start the animation here; the state still shows the moment before).</summary>
    public event Action<EventMessage, CombatState>? Playing;

    /// <summary>Called after the state applied an event.</summary>
    public event Action<EventMessage, CombatState>? Played;

    /// <summary>Called when a snapshot replaced the state (a new fight, a reconnect).</summary>
    public event Action<CombatState>? Reset;

    /// <summary>Called after <see cref="Reset"/> for each event that happened before a new fight's first snapshot (the monsters' opening turns). The state already includes them: only a log should read them.</summary>
    public event Action<EventMessage, CombatState>? History;

    public int Waiting { get { lock (_gate) return _queue.Count; } }

    public void Enqueue(ServerMessage m)
    {
        lock (_gate)
        {
            if (m is CombatSnapshot) _queue.Clear();       // it is the whole state: everything before it is superseded
            _queue.Enqueue(m);
        }
    }

    /// <summary>Forgets everything queued (a new connection starts from its own snapshot).</summary>
    public void Clear() { lock (_gate) _queue.Clear(); }

    /// <summary>Applies the next queued item. Returns it, or null when the queue is empty.</summary>
    public ServerMessage? Step()
    {
        ServerMessage? m;
        lock (_gate) m = _queue.Count > 0 ? _queue.Dequeue() : null;
        switch (m)
        {
            case CombatSnapshot s:
                State = CombatState.From(s);
                Reset?.Invoke(State);
                if (s.Opening is { } opening)
                    foreach (var o in opening.OfType<EventMessage>()) History?.Invoke(o, State);
                break;
            case EventMessage e when State is { } st:
                Playing?.Invoke(e, st);
                st.Apply(e);
                Played?.Invoke(e, st);
                break;
        }
        return m;
    }

    /// <summary>Applies everything queued, without waiting for animations (headless clients, tests, a fast-forward).</summary>
    public int Pump()
    {
        int n = 0;
        while (Step() is not null) n++;
        return n;
    }
}
