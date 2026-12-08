using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// The fight on the player's screen (A1 step 2): a dungeon's, or a sandbox encounter. It stays after it ends, until the player continues.
/// Owns what only the fight needs: which of its events the client has seen, and the reaction timer. The timer does not act itself: it posts back to the session's
/// queue (<c>postTimeout</c>), and the session asks <see cref="IsDue"/> when that work comes up, so the engine is only touched from the session's loop.
/// The generation tells a timeout of an earlier fight from one of this fight: it moves on whenever the fight on screen changes.
/// </summary>
internal sealed class FightController(Outbox output, TimeSpan reactionTimeout, Action<int, int> postTimeout)
{
    private int _generation, _sentEvents;
    private int _timerPrompt = -1;
    private CancellationTokenSource? _timer;

    public R.Encounter? Current { get; private set; }

    /// <summary>A new fight goes on screen: its snapshot is sent (with the events that ran before it, for the log), and a reaction it waits on is timed.</summary>
    /// <param name="run">The level the fight belongs to, if any: a creature downed shares its XP there.</param>
    public void Start(R.Encounter fight, R.DungeonState? run, long replyTo)
    {
        Current = fight;
        _generation++;
        SendSnapshot(replyTo, run, opening: true);
        ArmTimeout();
    }

    /// <summary>A fight restored from a save goes on screen without a message: the caller sends the screen (its snapshot) and arms the timer.</summary>
    public void Resume(R.Encounter fight)
    {
        CancelTimer();
        Current = fight;
        _generation++;
        _sentEvents = fight.Events.Count;
    }

    /// <summary>The fight leaves the screen (continued past, replaced, or the session ends). Its timer stops; a timeout already queued will not match.</summary>
    public void Drop()
    {
        CancelTimer();
        Current = null;
        _generation++;
    }

    /// <summary>The snapshot is the whole state, so the events that made it need not be sent: only those after it.</summary>
    /// <param name="opening">A new fight: the events that ran before the first snapshot (the monsters who act before the first hero) go along for the client's log only; the snapshot already includes their effects.</param>
    public void SendSnapshot(long replyTo, R.DungeonState? run, bool opening = false)
    {
        var fight = Current!;
        var snap = Wire.Snapshot(fight, output.Next(), replyTo);
        _sentEvents = fight.Events.Count;
        if (opening && _sentEvents > 0) snap = snap with { Opening = fight.Events.SelectMany(e => e is R.UnitDowned down && run is not null && Wire.XpShared(run, fight, down.Unit, 0) is { } xp
            ? new ServerMessage[] { Wire.Event(e, 0), xp } : [Wire.Event(e, 0)]).ToArray() };
        output.Send(snap);
    }

    /// <summary>Runs a command in the fight (through the level when it is the level's fight, so the level settles it) and sends the result and the new events.
    /// The caller re-arms the timer (<see cref="ArmTimeout"/>) after its own follow-up.</summary>
    /// <returns>Whether the command was taken.</returns>
    public bool Apply(R.Command cmd, long? replyTo, R.DungeonState? run)
    {
        var fight = Current!;
        var result = run is { Phase: R.DungeonPhase.Fight } d && ReferenceEquals(d.Fight, fight) ? d.ApplyFight(cmd) : fight.Apply(cmd);
        if (replyTo is { } to) output.Send(Wire.Result(output.Next(), to, result));
        if (!result.Ok) return false;
        for (int i = _sentEvents; i < fight.Events.Count; i++)
        {
            output.Send(Wire.Event(fight.Events[i], output.Next()));
            if (fight.Events[i] is R.UnitDowned down && run is not null && Wire.XpShared(run, fight, down.Unit, 0) is { } xp) output.Send(xp with { Seq = output.Next() });
        }
        _sentEvents = fight.Events.Count;
        return true;
    }

    /// <summary>A queued timeout still stands: same fight, and the same reaction is still waiting. If so, the timer is spent.</summary>
    public bool IsDue(int generation, int promptId)
    {
        if (generation != _generation || Current?.PendingReaction is not { } p || p.Id != promptId) return false;
        _timerPrompt = -1;
        return true;
    }

    /// <summary>Times the reaction the fight waits on, if it waits on one it is not timing already; otherwise stops the timer.</summary>
    public void ArmTimeout()
    {
        var p = Current?.PendingReaction;
        if (p is null) { CancelTimer(); return; }
        if (_timerPrompt == p.Id) return;
        CancelTimer();
        _timerPrompt = p.Id;
        var cts = _timer = new CancellationTokenSource();
        int generation = _generation, id = p.Id;
        _ = Task.Delay(reactionTimeout, cts.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled) postTimeout(generation, id);
        }, TaskScheduler.Default);
    }

    public void CancelTimer()
    {
        _timer?.Cancel();
        _timer?.Dispose();
        _timer = null;
        _timerPrompt = -1;
    }
}
