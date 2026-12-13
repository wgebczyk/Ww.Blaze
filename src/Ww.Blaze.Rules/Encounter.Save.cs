using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>
/// A fight in the middle (review E1): everything that changed since <see cref="Encounter.Create"/>. The map, the creatures' definitions and their places at the start
/// come back from the seed and the setup; this holds the rest, down to the frames of a monster's action that waits on a reaction prompt.
/// Creatures are named by their index, attacks by their index in the owner's list, so the record holds no references.
/// </summary>
/// <param name="Events">How many events the fight had made; the events themselves are not kept (a restored fight numbers its new ones from here).</param>
/// <param name="Frames">The step machine's stack, bottom first (empty unless a reaction prompt waits).</param>
/// <param name="BotQueue">Commands the hero bot has planned and not given yet.</param>
public sealed record FightState(RngState Rng, int[] Order, int Idx, int Round, int ClockRound, int ClockSeq, Outcome? Outcome, int? Current, TurnRecord Turn,
    int[] WindUsed, int SurgesLeft, int SurgesUsed, int Events, int PromptSeq, ReactionPrompt? Pending, ReactionPrompt? Trigger,
    UnitState[] Units, Packed[] Frames, Packed[] BotQueue, int[]? RevealedEnemies = null, int[]? RevealedEnemyAttacks = null);

/// <summary>What the hero whose turn it is has spent.</summary>
public sealed record TurnRecord(int Walked, bool Moved, bool Attacked, bool StandardUsed, bool MinorUsed, bool Dashed, string? PendingShift, int BotStage, int DiagK);

/// <summary>One frame of the step machine, or one planned command: its kind, where it stands, and its values as numbers and strings in a fixed order.</summary>
public sealed record Packed(string Kind, int State, int[] I, double[] D, string?[] S);

public sealed partial class Encounter
{
    /// <summary>The fight as it stands, between two commands (starts it if it has not started).</summary>
    public FightState Save()
    {
        EnsureStarted();
        if (Failed) throw new InvalidOperationException("A failed fight cannot be saved.");
        var t = _turn;
        return new FightState(_rng.State, [.. _order.Select(c => c.Index)], _idx, _round, _clock.Round, _clock.Seq, _outcome, _current?.Index,
            new TurnRecord(t.Walked, t.Moved, t.Attacked, t.StandardUsed, t.MinorUsed, t.Dashed, t.PendingShift, t.BotStage, t.DiagK),
            [.. _windUsed.Select(c => c.Index).Order()], Surges?.Left ?? 0, Surges?.Used ?? 0, _eventBase + _events.Count, _promptSeq, _pending, _trigger,
            [.. _all.Select(c => c.Save())], [.. _frames.Select(f => f.Pack())], [.. _botQueue.Select(PackCommand)],
            _revealedEnemies.Count == 0 ? null : [.. _revealedEnemies.Order()],
            _revealedEnemyAttacks.Count == 0 ? null : [.. _revealedEnemyAttacks.Order()]);
    }

    /// <summary>
    /// The fight <paramref name="state"/> was saved from, ready to take the next command. <paramref name="seed"/> and <paramref name="setup"/> must be the ones the fight was
    /// created with (the setup's surge budget is set to the saved one). Events are recorded and reactions asked as given (they are set before a fight starts).
    /// </summary>
    public static Encounter Restore(long seed, FightSetup setup, FightState state, bool recordEvents = false, HeroReactionMode reactions = HeroReactionMode.Automatic)
    {
        var e = Create(seed, setup);
        if (state.Units.Length != e._all.Count) throw new ArgumentException($"The saved fight has {state.Units.Length} creatures, the setup {e._all.Count}.", nameof(state));
        e._recording = recordEvents;
        e._reactionMode = reactions;
        e._started = true;
        if (recordEvents) foreach (var c in e._all) c.Sink = e.Emit;
        e._rng.Load(state.Rng);
        for (int i = 0; i < e._all.Count; i++) e._all[i].Load(state.Units[i]);
        e._order = [.. state.Order.Select(i => e._all[i])];
        (e._idx, e._round, e._clock.Round, e._clock.Seq, e._outcome) = (state.Idx, state.Round, state.ClockRound, state.ClockSeq, state.Outcome);
        e._current = state.Current is { } cur ? e._all[cur] : null;
        var t = state.Turn;
        e._turn = new TurnState { Walked = t.Walked, Moved = t.Moved, Attacked = t.Attacked, StandardUsed = t.StandardUsed, MinorUsed = t.MinorUsed, Dashed = t.Dashed, PendingShift = t.PendingShift, BotStage = t.BotStage, DiagK = t.DiagK };
        foreach (var i in state.WindUsed) e._windUsed.Add(e._all[i]);
        if (state.RevealedEnemies is { } rev) foreach (var id in rev) e._revealedEnemies.Add(id);
        if (state.RevealedEnemyAttacks is { } revAtk) foreach (var id in revAtk) e._revealedEnemyAttacks.Add(id);
        if (e.Surges is { } budget) (budget.Left, budget.Used) = (state.SurgesLeft, state.SurgesUsed);
        (e._eventBase, e._promptSeq, e._pending, e._trigger) = (state.Events, state.PromptSeq, state.Pending, state.Trigger);
        foreach (var p in state.Frames) e._frames.Add(Frame.Unpack(p, e));
        for (int i = 0; i < e._frames.Count; i++) e._frames[i].Link(i + 1 < e._frames.Count ? e._frames[i + 1] : null);
        foreach (var p in state.BotQueue) e._botQueue.Enqueue(e.UnpackCommand(p));
        if (e._pending is null && e._frames.Count > 0) throw new ArgumentException("A saved fight with frames must wait on a reaction.", nameof(state));
        return e;
    }

    /// <summary>The fight's random stream (for tests that compare a restored fight with one played through).</summary>
    public RngState RngState => _rng.State;

    // ---------------------------------------------------------------- packing

    /// <summary>Writes a frame's values in a fixed order; <see cref="Reader"/> reads them back in the same order.</summary>
    private sealed class Writer
    {
        public readonly List<int> I = [];
        public readonly List<double> D = [];
        public readonly List<string?> S = [];
        public void Int(int v) => I.Add(v);
        public void Bool(bool v) => I.Add(v ? 1 : 0);
        public void Unit(Combatant? c) => I.Add(c?.Index ?? -1);
        public void Pos(Pos p) { I.Add(p.X); I.Add(p.Y); }
        public void Pos(Pos? p) { Bool(p.HasValue); Pos(p ?? default); }
        public void Str(string? s) => S.Add(s);
        public void Dbl(double d) => D.Add(d);
        public void Attack(Combatant owner, AttackDefinition a) => I.Add(IndexOf(owner, a));
        public void Units(IReadOnlyList<Combatant> cs) { Int(cs.Count); foreach (var c in cs) Unit(c); }
        public void Reactions(IReadOnlyList<Reaction> rs) { Int(rs.Count); foreach (var r in rs) { Unit(r.Reactor); Str(r.Id); Int((int)r.Use); } }
        public void Path(IReadOnlyList<Pos> path) { Int(path.Count); foreach (var p in path) Pos(p); }

        private static int IndexOf(Combatant owner, AttackDefinition a)
        {
            var list = owner.Def.Attacks;
            for (int i = 0; i < list.Count; i++) if (ReferenceEquals(list[i], a)) return i;
            for (int i = 0; i < list.Count; i++) if (list[i] == a) return i;
            throw new InvalidOperationException($"Attack {a.Id} is not one of {owner.Def.Id}'s.");
        }

        public Packed Done(string kind, int state) => new(kind, state, [.. I], [.. D], [.. S]);
    }

    private sealed class Reader(Packed p, Encounter e)
    {
        private int _i, _d, _s;
        public int Int() => p.I[_i++];
        public bool Bool() => p.I[_i++] != 0;
        public Combatant? UnitOrNull() { int i = Int(); return i < 0 ? null : e._all[i]; }
        public Combatant Unit() => UnitOrNull() ?? throw new InvalidOperationException("A creature is missing in a saved frame.");
        public Pos Pos() => new(Int(), Int());
        public Pos? PosOrNull() { bool has = Bool(); var pos = Pos(); return has ? pos : null; }
        public string? Str() => p.S[_s++];
        public double Dbl() => p.D[_d++];
        public AttackDefinition Attack(Combatant owner) => owner.Def.Attacks[Int()];
        public Combatant[] Units() { int n = Int(); var cs = new Combatant[n]; for (int i = 0; i < n; i++) cs[i] = Unit(); return cs; }
        public List<Reaction> Reactions() { int n = Int(); var rs = new List<Reaction>(n); for (int i = 0; i < n; i++) rs.Add(new Reaction(Unit(), Str()!, (ReactionUse)Int())); return rs; }
        public Pos[] Path() { int n = Int(); var ps = new Pos[n]; for (int i = 0; i < n; i++) ps[i] = Pos(); return ps; }
    }

    private static Packed PackCommand(Command c)
    {
        var w = new Writer();
        switch (c)
        {
            case MoveCommand m: w.Path(m.Path); w.Str(m.ShiftForPower); w.Bool(m.Dash); return w.Done("move", 0);
            case UsePowerCommand u: w.Str(u.AttackId); w.Bool(u.Target.HasValue); w.Int(u.Target ?? 0); w.Pos(u.Origin); w.Bool(u.Mastery); return w.Done("power", 0);
            case UseSurgeCommand s: w.Bool(s.Revive.HasValue); w.Int(s.Revive ?? 0); return w.Done("surge", 0);
            case EndTurnCommand: return w.Done("end", 0);
            default: throw new InvalidOperationException("The bot does not plan " + c.GetType().Name);
        }
    }

    private Command UnpackCommand(Packed p)
    {
        var r = new Reader(p, this);
        switch (p.Kind)
        {
            case "move": return new MoveCommand(r.Path(), r.Str(), r.Bool());
            case "power": { var id = r.Str()!; bool has = r.Bool(); int t = r.Int(); return new UsePowerCommand(id, has ? t : null, r.PosOrNull(), r.Bool()); }
            case "surge": { bool has = r.Bool(); int t = r.Int(); return new UseSurgeCommand(has ? t : null); }
            case "end": return new EndTurnCommand();
            default: throw new ArgumentException("Unknown planned command " + p.Kind);
        }
    }
}
