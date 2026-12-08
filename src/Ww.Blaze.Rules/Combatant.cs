using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

public static class Rules
{
    public const int GridSize = 16;
    public const int SaveThreshold = 10;          // d20 >= 10 ends an ongoing effect
    public const int MaxRounds = 50;              // safety valve -> draw
    public const double KillBonus = 15;           // bot heuristic: extra value for a likely kill
    // ongoing dmg at start of turn, save at end of turn (55% success) => expected ticks = 1 / 0.55
    public const double OngoingTicks = 1.0 / ((21 - SaveThreshold) / 20.0);

    public static double HitChance(int modifier, int defense)
    {
        int need = defense - modifier;                       // d20 must roll >= need
        return Math.Clamp((21 - need) / 20.0, 0.05, 0.95);   // nat 20 always hits, nat 1 always misses
    }
}

public readonly record struct Pos(int X, int Y)
{
    public int DistanceTo(Pos o) => Math.Max(Math.Abs(X - o.X), Math.Abs(Y - o.Y)); // Chebyshev
}

/// <summary>How a reaction is spent: once per round, once per fight, or not at all (Iron Counter is spent by arming it).</summary>
public enum ReactionUse { Round, OncePerFight, Free }

/// <summary>A reaction that is legal now and waits to be offered to whoever decides for <paramref name="Reactor"/>.</summary>
public readonly record struct Reaction(Combatant Reactor, string Id, ReactionUse Use);

public sealed class Combatant
{
    private readonly SlotMap<string, (int Value, Combatant Source, bool AtWill)> _ongoing = new();
    private readonly HashSet<string> _usedEncounter = new();

    /// <param name="startHp">Hit points at the start of the fight (default: full). 0 = already down, takes no part.</param>
    public required RulesConfig Config { get; init; }

    public Combatant(CreatureDefinition def, bool isHero, Pos pos, int? startHp = null)
    {
        Def = def;
        IsHero = isHero;
        Pos = pos;
        Hp = Math.Clamp(startHp ?? def.HitPoints, 0, def.HitPoints);
    }

    public CreatureDefinition Def { get; }

    /// <summary>Position in the fight's list of creatures (heroes first); the name events and commands use.</summary>
    public int Index { get; set; }

    /// <summary>Where this creature's events go (null = the fight does not record events).</summary>
    public Action<GameEvent>? Sink { get; set; }
    private void Emit(GameEvent e) => Sink?.Invoke(e);

    // ---------------------------------------------------------------- passives (see Passives)

    /// <summary>All combatants of the fight (set by the encounter) and the fight's counters.</summary>
    public IReadOnlyList<Combatant> Field { get; set; } = [];
    public FightClock Clock { get; set; } = new();
    /// <summary>Clock sequence at the end of this combatant's previous turn.</summary>
    public int LastTurnSeq { get; set; }
    /// <summary>Clock sequence of the turn in which this combatant last used a conditional damage package (<see cref="Passives.OncePerTurn"/>).</summary>
    public int ConditionalTurnSeq { get; set; } = -1;

    private readonly Dictionary<Combatant, int> _hitBy = new();
    private readonly Dictionary<string, int> _reactionRound = new();
    private readonly HashSet<string> _usedInFight = new();

    public bool Has(string passive) => Def.Passives is not null && Def.Passives.Contains(passive);
    public IEnumerable<Combatant> Foes() => Field.Where(f => f.Alive && f.IsHero != IsHero);
    /// <summary>Living side-mates other than this combatant.</summary>
    public IEnumerable<Combatant> Allies() => Field.Where(f => f != this && f.Alive && f.IsHero == IsHero);

    public void NoteHit(Combatant by) => _hitBy[by] = Clock.Seq;
    /// <summary>True when a side-mate of <paramref name="viewer"/> (not the viewer) damaged this combatant since the viewer's previous turn.</summary>
    public bool HitByAllySince(Combatant viewer) => _hitBy.Any(kv => kv.Key != viewer && kv.Key.IsHero == viewer.IsHero && kv.Value > viewer.LastTurnSeq);
    /// <summary>Ongoing damage from <paramref name="source"/>; with <paramref name="countAtWill"/> false (--gate) ongoing applied by the source's own at-will attack does not count.</summary>
    public bool HasOngoingFrom(Combatant source, bool countAtWill = true) => _ongoing.Entries().Any(o => o.Value.Source == source && (countAtWill || !o.Value.AtWill));

    // A reaction is found legal (CanReact), offered (the encounter asks a player's hero in ask mode, see Encounter.Offer), and spent only when taken (Commit):
    // a decline spends nothing.

    /// <summary>A once-per-round reaction is still free this round.</summary>
    public bool CanReact(string id) =>
        !(Config.OneReactionPerRound && _anyReactionRound == Clock.Round) && !(_reactionRound.TryGetValue(id, out var r) && r == Clock.Round);

    /// <summary>A once-per-fight reaction (Perfect Parry, Last Rite, Encouraging Word) is unused; it also needs the round's reaction under <see cref="RulesConfig.OneReactionPerRound"/>.</summary>
    public bool CanReactOncePerFight(string id) => !(Config.OneReactionPerRound && _anyReactionRound == Clock.Round) && !_usedInFight.Contains(id);

    /// <summary>Spends a reaction that was taken.</summary>
    public void Commit(Reaction r)
    {
        switch (r.Use)
        {
            case ReactionUse.Round: _reactionRound[r.Id] = Clock.Round; _anyReactionRound = Clock.Round; break;
            case ReactionUse.OncePerFight: _usedInFight.Add(r.Id); _anyReactionRound = Clock.Round; break;
        }
    }

    private int _anyReactionRound = -1;

    public bool TryUseOncePerFight(string id) => _usedInFight.Add(id);
    public bool UsedInFight(string id) => _usedInFight.Contains(id);

    /// <summary>Iron Counter: armed until the start of this combatant's next turn; fires once, on the first enemy attack against it.</summary>
    public bool CounterArmed { get; private set; }
    public void ArmCounter() => CounterArmed = true;
    public void DisarmCounter() => CounterArmed = false;

    /// <summary>True when <paramref name="source"/> is the creature that marked this one (Marked status, rules.md 2.1).</summary>
    public bool IsMarkedBy(Combatant source) => _status.TryGetValue(Status.Marked, out var m) && m.Source == source;

    private readonly HashSet<Combatant> _auraRuneFrom = new();
    /// <summary>Once per bearer per fight: true the first time (an aura's status rune in <see cref="RulesConfig.EnemyRuneOnce"/> mode).</summary>
    public bool TryUseAuraRune(Combatant bearer) => _auraRuneFrom.Add(bearer);

    // ---------------------------------------------------------------- statuses (see Statuses)

    private readonly SlotMap<Status, (Combatant Source, bool AtWill)> _status = new();
    public bool HasStatus(Status s) => _status.ContainsKey(s) || (_modifiers.Count > 0 && _modifiers.Any(m => m.Statuses is not null && m.Statuses.Contains(s)));
    public bool HasStatusFrom(Combatant source, bool countAtWill = true) => _status.Entries().Any(v => v.Value.Source == source && (countAtWill || !v.Value.AtWill));
    /// <summary>Slowed or immobilized from any source; with <paramref name="countAtWill"/> false, not when applied by <paramref name="viewer"/>'s own at-will attack.</summary>
    public bool HasSlowOrImmobilize(Combatant viewer, bool countAtWill) =>
        _status.Entries().Any(kv => kv.Key is Status.Slowed or Status.Immobilized && (countAtWill || kv.Value.Source != viewer || !kv.Value.AtWill));
    public bool LosesTurn => HasStatus(Status.Stunned) || HasStatus(Status.Dominated);
    /// <summary>The statuses on this creature (from creatures and from aura modifiers), with the creature that applied each (null for an aura) and whether it ends without a save.</summary>
    public IReadOnlyList<(Status Status, int? Source, bool Brief)> StatusList() =>
        _status.Entries().Select(kv => (kv.Key, (int?)kv.Value.Source.Index, _brief.Contains(kv.Key)))
            .Concat(_modifiers.Where(m => m.Statuses is not null).SelectMany(m => m.Statuses!).Where(x => !_status.ContainsKey(x)).Distinct().Select(x => (x, (int?)null, false))).ToList();
    /// <summary>The ongoing damage on this creature: kind, damage per turn, who applied it.</summary>
    public IReadOnlyList<(string Kind, int Value, int Source)> OngoingList() => _ongoing.Entries().Select(kv => (kv.Key, kv.Value.Value, kv.Value.Source.Index)).ToList();
    /// <summary>The bonuses and resist given by allies: kind, value, turns left, who gave it.</summary>
    public IReadOnlyList<(AllyEffectKind Kind, int Value, int Turns, int Source)> BuffList() => _buffs.Select(b => (b.Kind, b.Value, b.Turns, b.Source.Index)).ToList();
    /// <summary>True when this creature has used its reaction this round (one per round in all, rules.md 2.0).</summary>
    public bool ReactionSpent => Config.OneReactionPerRound && _anyReactionRound == Clock.Round;

    private readonly HashSet<Status> _brief = new(); // statuses that end at the end of the creature's next turn with no save (Marked; rune test: a one-turn Stun)

    private readonly Dictionary<Status, int> _savePenalty = new(); // tier III status runes: the penalty on the save against that status

    public void ApplyStatus(Status s, Combatant source, bool atWill = false, bool brief = false, int savePenalty = 0)
    {
        if (s == Status.Dominated && Def.ImmuneDominated) return; // bosses cannot be Dominated
        if (s == Status.Stunned && Def.ImmuneStunned) return;     // the final boss of a dungeon cannot be Stunned either
        // a creature is marked by one source at a time: a new mark from another creature replaces the old one
        if (s == Status.Marked)
        {
            if (!_status.TryGetValue(s, out var old) || old.Source != source) { _status[s] = (source, atWill); Emit(new StatusApplied(Index, s.ToString(), source.Index, false)); }
            return;
        }
        if (!_status.ContainsKey(s)) { _status[s] = (source, atWill); if (brief) _brief.Add(s); if (savePenalty > 0) _savePenalty[s] = savePenalty; Emit(new StatusApplied(Index, s.ToString(), source.Index, brief)); }
    }

    /// <summary>Penalty on this creature's attack roll against <paramref name="target"/> from being Marked: -2 against anyone but the marker.</summary>
    public int MarkPenaltyAgainst(Combatant target) => _status.TryGetValue(Status.Marked, out var m) && m.Source != target ? Statuses.MarkedPenalty : 0;

    /// <summary>Start of turn (bosses with <see cref="CreatureDefinition.SaveAtStart"/>): a saving throw against each status except Marked, so Stunned and Dominated cost the boss less than a whole turn.</summary>
    public void SaveAgainstStatusesAtStart(Rng rng)
    {
        foreach (var key in _status.KeysArray())
        {
            if (key == Status.Marked || _brief.Contains(key)) continue;
            int roll = rng.Next(1, 21);
            if (roll - SavePenaltyOf(key) >= Rules.SaveThreshold) { _status.Remove(key); _savePenalty.Remove(key); Emit(new StatusEnded(Index, key.ToString(), roll)); }
        }
    }

    /// <summary>End of turn: a saving throw against each status. Marked ends now without a save (until the end of its next turn).</summary>
    public void SaveAgainstStatuses(Rng rng)
    {
        if (_status.Count == 0) return;
        if (_status.Remove(Status.Marked)) Emit(new StatusEnded(Index, nameof(Status.Marked), null));
        foreach (var b in _brief) if (_status.Remove(b)) Emit(new StatusEnded(Index, b.ToString(), null));
        _brief.Clear();
        foreach (var key in _status.KeysArray())
        {
            int roll = rng.Next(1, 21);
            if (roll - SavePenaltyOf(key) >= Rules.SaveThreshold) { _status.Remove(key); _savePenalty.Remove(key); Emit(new StatusEnded(Index, key.ToString(), roll)); }
        }
    }

    private int SavePenaltyOf(Status s) => _savePenalty.TryGetValue(s, out var p) ? p : 0;

    // ---------------------------------------------------------------- ally buffs (see AllyEffects)

    private readonly List<(AllyEffectKind Kind, int Value, int Turns, Combatant Source)> _buffs = new();
    private readonly List<(int Value, Combatant Owner, int ExpireAtOwnTurns)> _focus = new();
    public int TurnsTaken { get; private set; }

    /// <summary>A bonus or resist until the end of this combatant's next <paramref name="turns"/> turn(s). The same source refreshes its own buff.</summary>
    public void AddBuff(AllyEffectKind kind, int value, int turns, Combatant source)
    {
        _buffs.RemoveAll(b => b.Kind == kind && b.Source == source);
        _buffs.Add((kind, value, turns, source));
    }

    /// <summary>The bonus of a kind: the highest one, or the sum with <see cref="RulesConfig.StackBuffs"/>.</summary>
    public int BuffValue(AllyEffectKind kind)
    {
        int best = 0, sum = 0;
        foreach (var b in _buffs)
            if (b.Kind == kind) { sum += b.Value; best = Math.Max(best, b.Value); }
        return Config.StackBuffs ? sum : best;
    }

    /// <summary>Allies of <paramref name="owner"/> deal extra damage to this combatant until the end of the owner's next turn.</summary>
    public void AddFocus(Combatant owner, int value)
    {
        _focus.RemoveAll(f => f.Owner == owner);
        _focus.Add((value, owner, owner.TurnsTaken + 2)); // set during the owner's turn n (TurnsTaken = n-1): ends with turn n+1
    }

    public int FocusDamageFor(Combatant attacker)
    {
        int best = 0, sum = 0;
        foreach (var f in _focus)
            if (f.Owner.Alive && f.Owner != attacker && f.Owner.IsHero == attacker.IsHero && f.Owner.TurnsTaken < f.ExpireAtOwnTurns)
            { sum += f.Value; best = Math.Max(best, f.Value); }
        return Config.StackBuffs ? sum : best;
    }

    /// <summary>The end of this combatant's turn: buffs with this turn used up expire.</summary>
    public void EndTurn()
    {
        TurnsTaken++;
        for (int i = _buffs.Count - 1; i >= 0; i--)
        {
            var b = _buffs[i];
            if (b.Turns <= 1) _buffs.RemoveAt(i); else _buffs[i] = b with { Turns = b.Turns - 1 };
        }
    }

    /// <summary>Restores hit points (up to the maximum). <paramref name="cause"/> names the source in the event; null = no event (the caller reports it).</summary>
    public void Heal(int amount, string? cause = "heal")
    {
        int before = Hp;
        Hp = Math.Min(MaxHp, Hp + amount);
        if (cause is not null) Emit(new Healed(Index, Hp - before, cause, Hp));
    }
    public bool IsHero { get; }
    public Pos Pos { get; set; }
    public int Hp { get; private set; }
    public bool Alive => Hp > 0;
    public int Initiative { get; set; }
    public int DamageDealt { get; private set; }
    public int DamageTaken { get; private set; }

    // ---------------------------------------------------------------- modifiers (auras, later statuses)

    private readonly List<Modifier> _modifiers = new();
    public IReadOnlyList<Modifier> Modifiers => _modifiers;
    public void ClearModifiers() => _modifiers.Clear();
    public void AddModifier(Modifier m) => _modifiers.Add(m);

    public int MaxHp => Def.HitPoints;
    public bool Bloodied => Hp * 2 <= MaxHp;
    public int Speed => HasStatus(Status.Immobilized) ? 0 : Math.Max(0, Def.Movement.Speed + Config.SpeedShift + _modifiers.Sum(m => m.Speed)) / (HasStatus(Status.Slowed) ? 2 : 1);
    public int AttackBonus(AttackContext c) => _modifiers.Sum(m => m.Attack?.Invoke(c) ?? 0);
    public int DefenseBonus(AttackContext c) => _modifiers.Sum(m => m.Defense?.Invoke(c) ?? 0);
    public int ResistOngoing => _modifiers.Sum(m => m.ResistOngoing);
    public int DamageReduction => Def.Resist + _modifiers.Sum(m => m.DamageReduction) + Passives.Resist(this) + BuffValue(AllyEffectKind.Resist);

    /// <summary>Total attack roll bonus of an attack: the attack's own modifier plus the attacker's modifiers.</summary>
    public static int AttackRoll(in AttackContext c, bool engage = true)
    {
        int aura = c.Attacker.AttackBonus(c), buff = c.Attacker.BuffValue(AllyEffectKind.AttackBonus);
        int fromOthers = c.Attacker.Config.AttackCap is { } cap ? Math.Min(aura, 0) + Math.Min(cap, Math.Max(aura, 0) + buff) : aura + buff;
        return c.Attack.AttackHit.AttackModifier + fromOthers + Passives.Attack(c) - (c.Attacker.HasStatus(Status.Blinded) ? Statuses.BlindedPenalty : 0) - c.Attacker.MarkPenaltyAgainst(c.Target) - (engage ? c.Attacker.EngagedPenalty(c.Attack) : 0) + c.Attacker.FlankBonus(c.Target, c.Attack);
    }

    /// <summary>Flanking: the bonus of a Melee attack made next to <paramref name="target"/> while an ally of this creature stands on the exact opposite side of it.</summary>
    public int FlankBonus(Combatant target, AttackDefinition a)
    {
        if (Config.FlankBonus == 0 || a.Kind != AttackKind.Melee || Pos.DistanceTo(target.Pos) != 1) return 0;
        var opposite = new Pos(2 * target.Pos.X - Pos.X, 2 * target.Pos.Y - Pos.Y);
        foreach (var f in Field)
            if (f != this && f.Alive && f.IsHero == IsHero && !f.LosesTurn && f.Pos == opposite) return Config.FlankBonus;
        return 0;
    }

    /// <summary>Engagement experiment: does this creature hold its adjacent enemies in place? (all | melee basic attack | listed classes)</summary>
    public bool HoldsInPlace()
    {
        string mode = Config.Engage;
        if (mode == "all") return true;
        if (mode == "melee") return Def.Attacks.FirstOrDefault(a => a.IsBasic) is { Kind: AttackKind.Melee } || Def.Attacks.Count > 0 && Def.Attacks[0].Kind == AttackKind.Melee;
        foreach (var cls in mode.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            if (Def.Attacks.Any(a => a.PowerId is { } pid && pid.StartsWith(cls + ".", StringComparison.OrdinalIgnoreCase))) return true;
        return false;
    }

    /// <summary>Engagement experiment: the attack roll penalty of a Ranged or Area attack made from <paramref name="at"/> (default: where this creature stands) next to an enemy that holds.</summary>
    public int EngagedPenalty(AttackDefinition a, Pos? at = null)
    {
        if (Config.EngagePenalty == 0 || a.Kind is not (AttackKind.Ranged or AttackKind.Area)) return 0;
        var p = at ?? Pos;
        foreach (var f in Field)
            if (f.Alive && f.IsHero != IsHero && !f.LosesTurn && p.DistanceTo(f.Pos) <= 1 && (Config.Engage == "none" || f.HoldsInPlace())) return Config.EngagePenalty;
        return 0;
    }
    /// <summary>Defense the attack is rolled against: the target's defense plus the target's modifiers.</summary>
    public static int DefenseValue(in AttackContext c) => c.Target.Def.Defenses.Get(c.Attack.AttackHit.Defense) + c.Target.DefenseBonus(c) + Passives.Defense(c) + c.Target.BuffValue(AllyEffectKind.AllDefensesBonus)
        + (c.Attack.AttackHit.Defense == Defense.ArmorClass ? c.Target.BuffValue(AllyEffectKind.ArmorClassBonus) : 0);

    /// <summary>Start of turn: regeneration. The damage of start-of-turn effects follows (the encounter deals it, see <see cref="Modifier.StartDamage"/>).</summary>
    public void StartOfTurnHeals()
    {
        foreach (var m in _modifiers)
            if (m.Heal > 0 && (!m.HealOnlyBloodied || Bloodied)) Heal(m.Heal, m.Source);
    }

    public bool CanUse(AttackDefinition a) => a.Usage == AttackUsage.AtWill || !_usedEncounter.Contains(a.Id);
    public void MarkUsed(AttackDefinition a)
    {
        if (a.Usage == AttackUsage.Encounter) _usedEncounter.Add(a.Id);
    }

    public int OngoingValue(string kind) => _ongoing.TryGetValue(kind, out var o) ? o.Value : 0;

    private readonly HashSet<string> _ongoingBrief = new(); // ongoing damage that ends at the end of the creature's next turn with no save (--ablate boltbrief): exactly one tick

    public void ApplyOngoing(string kind, int value, Combatant source, bool atWill = false, bool brief = false)
    {
        if (OngoingValue(kind) < value)
        {
            _ongoing[kind] = (value, source, atWill); if (brief) _ongoingBrief.Add(kind); else _ongoingBrief.Remove(kind); // same-kind effects do not stack
            Emit(new OngoingApplied(Index, kind, value, source.Index));
        }
    }

    /// <summary>Damage with every reaction it sets off taken (outside a fight's step machine: tests, tools).</summary>
    public void TakeDamage(int amount, Combatant? source)
    {
        if (BeginDamage(amount, source) is not { } r) return;
        r.Reactor.Commit(r);
        EndDamage(r, taken: true, source);
    }

    /// <summary>
    /// Takes the hit points. When the damage sets off a reaction (Last Rite on a downed hero, Encouraging Word on a first bloodied one) it returns that
    /// reaction and stops: the encounter offers it, then calls <see cref="EndDamage"/> with the answer. Otherwise the damage is complete and the result is null.
    /// </summary>
    public Reaction? BeginDamage(int amount, Combatant? source)
    {
        bool wasBloodied = Bloodied;
        int real = Math.Min(amount, Hp);
        Hp -= real;
        DamageTaken += real;
        if (source is not null) source.DamageDealt += real;
        if (!Alive && IsHero)
        {
            // Last Rite: once per fight a Cleric within 5 squares brings a downed ally back (the heal amount, 20 from level 13)
            var cleric = Field.FirstOrDefault(m => m != this && m.IsHero == IsHero && m.Alive && m.Has(PassiveIds.LastRite) && m.Pos.DistanceTo(Pos) <= Passives.AllyRange);
            if (cleric is not null && cleric.CanReactOncePerFight(PassiveIds.LastRite)) return new Reaction(cleric, PassiveIds.LastRite, ReactionUse.OncePerFight);
        }
        else if (Alive && !wasBloodied && Bloodied)
        {
            if (Has(PassiveIds.AdrenalineRush) && TryUseOncePerFight(PassiveIds.AdrenalineRush)) { Emit(new Triggered(Index, PassiveIds.AdrenalineRush, "first bloodied")); Heal(Passives.HealAmount(Def.Level), PassiveIds.AdrenalineRush); }
            // Encouraging Word: once per fight a Bard within 5 squares gives an ally that is first bloodied +2 to all defenses
            var bard = Allies().FirstOrDefault(m => m.Has(PassiveIds.EncouragingWord) && m.Pos.DistanceTo(Pos) <= Passives.AllyRange);
            if (bard is not null && bard.CanReactOncePerFight(PassiveIds.EncouragingWord)) return new Reaction(bard, PassiveIds.EncouragingWord, ReactionUse.OncePerFight);
        }
        FinishDamage(source);
        return null;
    }

    /// <summary>The rest of the damage after the answer to the reaction <see cref="BeginDamage"/> returned (the reaction is already spent when taken).</summary>
    public void EndDamage(Reaction r, bool taken, Combatant? source)
    {
        if (taken && r.Id == PassiveIds.LastRite)
        {
            var cleric = r.Reactor;
            Hp = Math.Min(MaxHp, Passives.HealAmount(cleric.Def.Level));
            Emit(new Triggered(cleric.Index, PassiveIds.LastRite, "brings " + Index + " back"));
            Emit(new Healed(Index, Hp, PassiveIds.LastRite, Hp));
            if (Diagnostics.Tracks(cleric)) Diagnostics.Add("Last Rite: allies brought back");
            return;
        }
        if (taken && r.Id == PassiveIds.EncouragingWord) { AddBuff(AllyEffectKind.AllDefensesBonus, 2, 1, r.Reactor); Emit(new Triggered(r.Reactor.Index, PassiveIds.EncouragingWord, "+2 defenses to " + Index)); }
        FinishDamage(source);
    }

    private void FinishDamage(Combatant? source)
    {
        if (!Alive && !IsHero) HeroesAliveAtDeath ??= Field.Where(m => m.IsHero && m.Alive).Select(m => m.Index).ToArray();
        if (!Alive) { _ongoing.Clear(); _status.Clear(); DownedInFight = true; Emit(new UnitDowned(Index, source?.Index)); }
    }

    /// <summary>The creature dropped to 0 HP at some point of the fight, even if it was revived later (a Wound is gained for it, dungeon-runs.md 5).</summary>
    public bool DownedInFight { get; private set; }

    /// <summary>For a monster that fell: the heroes standing at that moment, who share its XP (plan M6.2). Null while it lives.</summary>
    public int[]? HeroesAliveAtDeath { get; private set; }

    /// <summary>The ongoing effects as they are now, in order (the encounter ticks them at the start of the turn).</summary>
    public (string Kind, int Value, Combatant Source)[] OngoingSnapshot() =>
        _ongoing.Count == 0 ? [] : _ongoing.Entries().Select(kv => (kv.Key, kv.Value.Value, kv.Value.Source)).ToArray();

    /// <summary>End of turn: saving throw against each ongoing effect.</summary>
    public void SaveAgainstOngoing(Rng rng)
    {
        if (_ongoing.Count == 0) return;
        foreach (var key in _ongoing.KeysArray())
        {
            if (_ongoingBrief.Remove(key)) { _ongoing.Remove(key); Emit(new OngoingEnded(Index, key, null)); continue; }
            int roll = rng.Next(1, 21);
            if (roll >= Rules.SaveThreshold) { _ongoing.Remove(key); Emit(new OngoingEnded(Index, key, roll)); }
        }
    }

    // ---------------------------------------------------------------- saving in the middle of a fight

    /// <summary>Everything about this creature that changes during a fight (what the definition and the setup give is rebuilt, not saved).</summary>
    public UnitState Save()
    {
        var (status, statusFree) = _status.Layout();
        var (ongoing, ongoingFree) = _ongoing.Layout();
        return new UnitState(Pos, Hp, Initiative, DamageDealt, DamageTaken, LastTurnSeq, ConditionalTurnSeq, _anyReactionRound, CounterArmed, TurnsTaken, DownedInFight, HeroesAliveAtDeath,
            [.. _usedEncounter], [.. _hitBy.Select(kv => new HitMark(kv.Key.Index, kv.Value))], [.. _reactionRound.Select(kv => new RoundUse(kv.Key, kv.Value))], [.. _usedInFight],
            [.. _auraRuneFrom.Select(c => c.Index)],
            [.. status.Select(x => x is { } e ? new StatusSlot(e.Key, e.Value.Source.Index, e.Value.AtWill) : null)], [.. statusFree], [.. _brief],
            [.. _savePenalty.Select(kv => new StatusPenalty(kv.Key, kv.Value))],
            [.. ongoing.Select(x => x is { } e ? new OngoingSlot(e.Key, e.Value.Value, e.Value.Source.Index, e.Value.AtWill) : null)], [.. ongoingFree], [.. _ongoingBrief],
            [.. _buffs.Select(b => new BuffState(b.Kind, b.Value, b.Turns, b.Source.Index))], [.. _focus.Select(f => new FocusState(f.Value, f.Owner.Index, f.ExpireAtOwnTurns))],
            [.. _modifiers.Select(m => m.Bearer >= 0 && m.Aura is { } aura ? new ModifierRef(m.Bearer, aura) : throw new InvalidOperationException("A modifier that is not an aura's cannot be saved."))]);
    }

    /// <summary>Puts a saved state back; <see cref="Field"/> must already hold every creature of the fight (sources and owners are found there by index).</summary>
    public void Load(UnitState u)
    {
        var all = Field;
        Pos = u.Pos; Hp = u.Hp; Initiative = u.Initiative; DamageDealt = u.DamageDealt; DamageTaken = u.DamageTaken; LastTurnSeq = u.LastTurnSeq;
        ConditionalTurnSeq = u.ConditionalTurnSeq; _anyReactionRound = u.AnyReactionRound; CounterArmed = u.CounterArmed; TurnsTaken = u.TurnsTaken;
        DownedInFight = u.DownedInFight; HeroesAliveAtDeath = u.HeroesAliveAtDeath;
        _usedEncounter.Clear(); _usedEncounter.UnionWith(u.UsedEncounter);
        _hitBy.Clear(); foreach (var h in u.HitBy) _hitBy[all[h.Unit]] = h.Seq;
        _reactionRound.Clear(); foreach (var r in u.ReactionRound) _reactionRound[r.Id] = r.Round;
        _usedInFight.Clear(); _usedInFight.UnionWith(u.UsedInFight);
        _auraRuneFrom.Clear(); foreach (var i in u.AuraRuneFrom) _auraRuneFrom.Add(all[i]);
        _status.Load(u.Status.Select(x => x is null ? ((Status, (Combatant, bool))?)null : (x.Status, (all[x.Source], x.AtWill))), u.StatusFree);
        _brief.Clear(); foreach (var b in u.Brief) _brief.Add(b);
        _savePenalty.Clear(); foreach (var p in u.SavePenalty) _savePenalty[p.Status] = p.Penalty;
        _ongoing.Load(u.Ongoing.Select(x => x is null ? ((string, (int, Combatant, bool))?)null : (x.Kind, (x.Value, all[x.Source], x.AtWill))), u.OngoingFree);
        _ongoingBrief.Clear(); _ongoingBrief.UnionWith(u.OngoingBrief);
        _buffs.Clear(); foreach (var b in u.Buffs) _buffs.Add((b.Kind, b.Value, b.Turns, all[b.Source]));
        _focus.Clear(); foreach (var f in u.Focus) _focus.Add((f.Value, all[f.Owner], f.ExpireAtOwnTurns));
        _modifiers.Clear();
        foreach (var m in u.Modifiers)
            _modifiers.Add((AuraEngine.Effect(m.Aura, all[m.Bearer]) ?? throw new InvalidOperationException("Unknown aura " + m.Aura)) with { Bearer = m.Bearer, Aura = m.Aura });
    }
}

/// <summary>A creature in the middle of a fight (<see cref="Combatant.Save"/>). Creatures are named by their index in the fight. The two slot lists keep the layout of
/// <see cref="SlotMap{TKey,TValue}"/> (null = a free slot), which decides the order of saving throws and ongoing ticks.</summary>
public sealed record UnitState(Pos Pos, int Hp, int Initiative, int DamageDealt, int DamageTaken, int LastTurnSeq, int ConditionalTurnSeq, int AnyReactionRound,
    bool CounterArmed, int TurnsTaken, bool DownedInFight, int[]? HeroesAliveAtDeath,
    string[] UsedEncounter, HitMark[] HitBy, RoundUse[] ReactionRound, string[] UsedInFight, int[] AuraRuneFrom,
    StatusSlot?[] Status, int[] StatusFree, Status[] Brief, StatusPenalty[] SavePenalty,
    OngoingSlot?[] Ongoing, int[] OngoingFree, string[] OngoingBrief,
    BuffState[] Buffs, FocusState[] Focus, ModifierRef[] Modifiers);

public sealed record HitMark(int Unit, int Seq);
public sealed record RoundUse(string Id, int Round);
public sealed record StatusSlot(Status Status, int Source, bool AtWill);
public sealed record StatusPenalty(Status Status, int Penalty);
public sealed record OngoingSlot(string Kind, int Value, int Source, bool AtWill);
public sealed record BuffState(AllyEffectKind Kind, int Value, int Turns, int Source);
public sealed record FocusState(int Value, int Owner, int ExpireAtOwnTurns);
/// <summary>An aura's effect on a creature: rebuilt from the aura and its bearer.</summary>
public sealed record ModifierRef(int Bearer, string Aura);
