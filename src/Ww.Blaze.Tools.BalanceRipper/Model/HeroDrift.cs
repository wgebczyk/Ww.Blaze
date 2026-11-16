using System.Text;

namespace Ww.Blaze.Tools.BalanceRipper.Model;

/// <summary>One measure of a hero compared with the baseline of its level.</summary>
public sealed record DriftItem(string Name, double Actual, double Baseline, double Tolerance)
{
    public double Delta => Actual - Baseline;
    public bool IsOut => Math.Abs(Delta) > Tolerance;
}

/// <summary>
/// Compares a hero (or the average of a party) with the baseline of its level. Outside the tolerance is reported, not forbidden.
/// Tolerances: ±2 on defenses and attack bonus, ±5 on damage, ±10 on HP (±30 above level 16).
/// </summary>
public sealed class HeroDrift
{
    public const double DefenseTolerance = 2;
    public const double DamageTolerance = 5;

    public HeroDrift(string title, IReadOnlyList<DriftItem> items)
    {
        Title = title;
        Items = items;
    }

    public string Title { get; }
    public IReadOnlyList<DriftItem> Items { get; }
    public bool AnyOut => Items.Any(i => i.IsOut);
    public DriftItem this[string name] => Items.First(i => i.Name == name);

    public static HeroDrift For(HeroBuild hero)
    {
        var d = hero.Definition;
        int L = d.Level;
        var basic = d.Attacks.First(a => a.IsBasic);
        double hpTolerance = L <= 16 ? 10 : 30;
        var items = new List<DriftItem>
        {
            new("AC", d.Defenses.ArmorClass, Baseline.ArmorClass(L), DefenseTolerance),
            new("Fortitude", d.Defenses.Fortitude, Baseline.Save(L), DefenseTolerance),
            new("Reflex", d.Defenses.Reflex, Baseline.Save(L), DefenseTolerance),
            new("Will", d.Defenses.Will, Baseline.Save(L), DefenseTolerance),
            new("Saves sum", d.Defenses.Fortitude + d.Defenses.Reflex + d.Defenses.Will, 3 * Baseline.Save(L), DefenseTolerance),
            new("Basic attack", basic.AttackHit.AttackModifier, Baseline.AttackBonus(L, AttackKind.Melee, Defense.ArmorClass), DefenseTolerance),
            new("Basic damage", basic.Results[0].Value, Baseline.BasicDamage(L), DamageTolerance),
            new("HP", d.HitPoints, Baseline.HitPoints(L), hpTolerance)
        };
        return new HeroDrift($"{d.Name}: {hero.Attributes}; armor {hero.ArmorFamily} tier {hero.ArmorTier}, weapon tier {hero.WeaponTier}", items);
    }

    /// <summary>Average AC and saves of a party against the average baseline of its members' levels.</summary>
    public static HeroDrift ForParty(IReadOnlyList<HeroBuild> party)
    {
        if (party.Count == 0) throw new ArgumentException("Empty party.", nameof(party));
        double Avg(Func<CreatureDefinition, double> f) => party.Average(h => f(h.Definition));
        var items = new List<DriftItem>
        {
            new("AC", Avg(d => d.Defenses.ArmorClass), Avg(d => Baseline.ArmorClass(d.Level)), DefenseTolerance),
            new("Fortitude", Avg(d => d.Defenses.Fortitude), Avg(d => Baseline.Save(d.Level)), DefenseTolerance),
            new("Reflex", Avg(d => d.Defenses.Reflex), Avg(d => Baseline.Save(d.Level)), DefenseTolerance),
            new("Will", Avg(d => d.Defenses.Will), Avg(d => Baseline.Save(d.Level)), DefenseTolerance)
        };
        return new HeroDrift($"Party of {party.Count} (average)", items);
    }

    public override string ToString()
    {
        var sb = new StringBuilder(Title).AppendLine();
        foreach (var i in Items)
            sb.AppendLine($"  {i.Name,-13} {i.Actual,6:0.#}  baseline {i.Baseline,6:0.#}  drift {i.Delta,+6:0.#;-0.#;0}  {(i.IsOut ? "OUT (±" + i.Tolerance + ")" : "ok")}");
        return sb.ToString();
    }
}
