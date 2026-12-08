namespace Ww.Blaze.Rules;

/// <summary>Who decides a hero's reactions (decision D7).</summary>
public enum HeroReactionMode
{
    /// <summary>The engine takes every legal reaction itself (the simulator, and the fights played by <see cref="Encounter.Run"/> without a player).</summary>
    Automatic,
    /// <summary>Each time a hero's reaction can happen the fight stops with a <see cref="ReactionPrompt"/> and waits for <see cref="ReactCommand"/> or <see cref="DeclineCommand"/>.</summary>
    Ask
}

/// <summary>
/// A reaction that is legal right now and waits for the player. <paramref name="Trigger"/> is what set it off: "attack" (an attack roll, the d20 is
/// in <paramref name="D20"/>), "move" (a creature ended a move), or "damage" (a hit point change such as a downed ally). Creatures are indexes in <see cref="Encounter.Combatants"/>.
/// </summary>
public sealed record ReactionPrompt(int Id, int Reactor, string ReactionId, string Trigger, int? Attacker, int? Target, string? AttackId, int? D20);

/// <summary>Take the pending reaction. Names the hero and the reaction so that a late or doubled answer cannot be taken for another prompt.</summary>
public sealed record ReactCommand(int Reactor, string ReactionId) : Command;

/// <summary>Do not take the pending reaction. Nothing is spent; the same reaction can be offered again for a later trigger.</summary>
public sealed record DeclineCommand : Command;

/// <summary>The fight stopped and asks a hero's player (the prompt as it appears in the event list and in snapshots).</summary>
public sealed record ReactionOffered(ReactionPrompt Prompt) : GameEvent;

/// <summary>The answer to a prompt.</summary>
public sealed record ReactionAnswered(int Reactor, string ReactionId, bool Taken) : GameEvent;

public sealed partial class Encounter : IDisposable
{
    private const string IronCounterId = "iron-counter";

    private HeroReactionMode _reactionMode;
    private ReactionPrompt? _pending;
    private int _promptSeq;
    private ReactionPrompt? _trigger;   // what is happening now; becomes the context of the next prompt

    /// <summary>Set before the fight starts. Automatic by default.</summary>
    public HeroReactionMode HeroReactions
    {
        get => _reactionMode;
        set
        {
            if (_started) throw new InvalidOperationException("The reaction mode is set before the fight starts.");
            _reactionMode = value;
        }
    }

    /// <summary>The reaction that waits for an answer (null when none). While it is set only <see cref="ReactCommand"/> and <see cref="DeclineCommand"/> are accepted.</summary>
    public ReactionPrompt? PendingReaction { get { EnsureStarted(); return _pending; } }

    private void Note(string trigger, int? attacker, int? target, string? attackId = null, int? d20 = null) =>
        _trigger = new ReactionPrompt(0, -1, "", trigger, attacker, target, attackId, d20);

    /// <summary>The creatures' reaction gate: a hero's reaction is put to the player in ask mode, everything else is taken.</summary>
    private bool OfferReaction(Combatant reactor, string reactionId)
    {
        if (_reactionMode != HeroReactionMode.Ask || !reactor.IsHero) return true;
        var t = _trigger;
        var prompt = new ReactionPrompt(++_promptSeq, reactor.Index, reactionId, t?.Trigger ?? "damage", t?.Attacker, t?.Target, t?.AttackId, t?.D20);
        Emit(new ReactionOffered(prompt));
        bool taken = WaitForAnswer(prompt);
        Emit(new ReactionAnswered(reactor.Index, reactionId, taken));
        return taken;
    }

    // ---------------------------------------------------------------- the pause: the engine runs on its own thread while a player is asked
    //
    // The engine is plain nested calls (a monster's action resolves an attack, which may ask a hero, which ...), so "stop in the middle and continue"
    // is done by parking the thread that runs it. Only one of the two threads runs at a time (hand-over with two semaphores), so the fight needs no locks.
    // In automatic mode no thread exists and everything runs on the caller's thread as before.

    private Thread? _worker;
    private readonly SemaphoreSlim _toWorker = new(0), _toCaller = new(0);
    private Action? _job;
    private Exception? _failure;
    private bool? _answer;
    private volatile bool _disposed;

    /// <summary>How long the caller waits for the engine thread to finish or to ask. Past it the fight counts as broken (an engine bug must not hang the caller).</summary>
    public TimeSpan HandOverTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The engine threw or never came back: the fight is half applied and must be thrown away.</summary>
    public bool Failed { get; private set; }

    /// <summary>Runs engine code until it is done or until it asks the player something.</summary>
    private void RunEngine(Action job)
    {
        if (Failed) throw new InvalidOperationException("The fight failed earlier.");
        if (_reactionMode != HeroReactionMode.Ask) { job(); return; }
        if (_worker is null)
        {
            _worker = new Thread(WorkerLoop) { IsBackground = true, Name = "Encounter" };
            _worker.Start();
        }
        _job = job;
        HandOver();
    }

    private void HandOver()
    {
        _toWorker.Release();
        if (!_toCaller.Wait(HandOverTimeout))
        {
            Failed = true;
            Dispose();   // a worker that does come back finds the fight gone and leaves
            throw new InvalidOperationException("The fight failed: the engine did not answer in time.");
        }
        if (_failure is { } f) { _failure = null; Failed = true; throw new InvalidOperationException("The fight failed: " + f.Message, f); }
    }

    private void WorkerLoop()
    {
        while (true)
        {
            _toWorker.Wait();
            if (_disposed) return;
            try { _job!(); }
            catch (OperationCanceledException) when (_disposed) { return; }
            catch (Exception ex) { _failure = ex; }
            _job = null;
            _toCaller.Release();
        }
    }

    /// <summary>Called on the engine thread: parks it until the player answers.</summary>
    private bool WaitForAnswer(ReactionPrompt prompt)
    {
        _pending = prompt;
        _answer = null;
        _toCaller.Release();
        _toWorker.Wait();
        if (_disposed) throw new OperationCanceledException();
        _pending = null;
        return _answer == true;
    }

    private CommandResult Answer(Command command, ReactionPrompt p)
    {
        if (Failed) throw new InvalidOperationException("The fight failed earlier.");
        bool taken;
        switch (command)
        {
            case ReactCommand r when r.Reactor == p.Reactor && r.ReactionId == p.ReactionId: taken = true; break;
            case ReactCommand: return new CommandResult(Refusal.BadTarget, [], "the pending reaction is " + p.ReactionId + " of " + p.Reactor);
            case DeclineCommand: taken = false; break;
            default: return new CommandResult(Refusal.ReactionPending, [], "answer " + p.ReactionId + " of " + p.Reactor + " first");
        }
        _pendingFrom = _events.Count;
        _answer = taken;
        HandOver();
        return new CommandResult(Refusal.None, _recording ? _events.Skip(_pendingFrom).ToArray() : []);
    }

    /// <summary>Ends a fight that is abandoned while a prompt waits (the parked thread leaves).</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _toWorker.Release();
    }
}
