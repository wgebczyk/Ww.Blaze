using Ww.Blaze.Tools.BalanceRipper.Model;

namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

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

public sealed class Combatant
{
    private readonly Dictionary<string, (int Value, Combatant Source)> _ongoing = new();
    private readonly HashSet<string> _usedEncounter = new();

    /// <param name="startHp">Hit points at the start of the fight (default: full). 0 = already down, takes no part.</param>
    public Combatant(CreatureDefinition def, bool isHero, Pos pos, int? startHp = null)
    {
        Def = def;
        IsHero = isHero;
        Pos = pos;
        Hp = Math.Clamp(startHp ?? def.HitPoints, 0, def.HitPoints);
    }

    public CreatureDefinition Def { get; }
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
    public int Speed => Math.Max(0, Def.Movement.Speed + _modifiers.Sum(m => m.Speed));
    public int AttackBonus(AttackContext c) => _modifiers.Sum(m => m.Attack?.Invoke(c) ?? 0);
    public int DefenseBonus(AttackContext c) => _modifiers.Sum(m => m.Defense?.Invoke(c) ?? 0);
    public int ResistOngoing => _modifiers.Sum(m => m.ResistOngoing);
    public int DamageReduction => _modifiers.Sum(m => m.DamageReduction);

    /// <summary>Total attack roll bonus of an attack: the attack's own modifier plus the attacker's modifiers.</summary>
    public static int AttackRoll(in AttackContext c) => c.Attack.AttackHit.AttackModifier + c.Attacker.AttackBonus(c);
    /// <summary>Defense the attack is rolled against: the target's defense plus the target's modifiers.</summary>
    public static int DefenseValue(in AttackContext c) => c.Target.Def.Defenses.Get(c.Attack.AttackHit.Defense) + c.Target.DefenseBonus(c);

    /// <summary>Start of turn: regeneration, then damage from start-of-turn effects.</summary>
    public void ApplyStartOfTurnEffects()
    {
        foreach (var m in _modifiers)
            if (m.Heal > 0 && (!m.HealOnlyBloodied || Bloodied)) Hp = Math.Min(MaxHp, Hp + m.Heal);
        foreach (var m in _modifiers)
        {
            if (!Alive) break;
            if (m.StartDamage > 0) TakeDamage(m.StartDamage, null);
        }
    }

    public bool CanUse(AttackDefinition a) => a.Usage == AttackUsage.AtWill || !_usedEncounter.Contains(a.Id);
    public void MarkUsed(AttackDefinition a)
    {
        if (a.Usage == AttackUsage.Encounter) _usedEncounter.Add(a.Id);
    }

    public int OngoingValue(string kind) => _ongoing.TryGetValue(kind, out var o) ? o.Value : 0;

    public void ApplyOngoing(string kind, int value, Combatant source)
    {
        if (OngoingValue(kind) < value) _ongoing[kind] = (value, source); // same-kind effects don't stack
    }

    public void TakeDamage(int amount, Combatant? source)
    {
        int real = Math.Min(amount, Hp);
        Hp -= real;
        DamageTaken += real;
        if (source is not null) source.DamageDealt += real;
        if (!Alive) _ongoing.Clear();
    }

    /// <summary>Start of turn: all ongoing effects deal damage.</summary>
    public void TickOngoing()
    {
        if (_ongoing.Count == 0) return;
        foreach (var (_, (value, source)) in _ongoing.ToArray())
        {
            if (!Alive) break;
            TakeDamage(Math.Max(0, value - ResistOngoing), source);
        }
    }

    /// <summary>End of turn: saving throw against each ongoing effect.</summary>
    public void SaveAgainstOngoing(Random rng)
    {
        if (_ongoing.Count == 0) return;
        foreach (var key in _ongoing.Keys.ToArray())
            if (rng.Next(1, 21) >= Rules.SaveThreshold) _ongoing.Remove(key);
    }
}
