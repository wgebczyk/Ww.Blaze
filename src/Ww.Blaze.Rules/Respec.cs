using Ww.Blaze.Content;
using Attr = Ww.Blaze.Content.Attribute;

namespace Ww.Blaze.Rules;

/// <summary>
/// Respec (rules.md 5.2, plan M4.6): a hero's attribute points can be moved in town for a price. The pool and the floor are the only limits (the soft cap is a guideline); gear that no longer fits is simply not worn
/// (<see cref="GearRules.Worn"/>) and the preview says so before the player confirms.
/// </summary>
public static class Respec
{
    public const double DefaultFactor = 1.5;

    /// <summary>The price per hero: the factor times the level-typical creature cost, rounded to whole loot (a whole party costs four times that).</summary>
    public static decimal Price(int level, double factor = DefaultFactor) => Money.Of(Math.Max(1, Math.Round(factor * Baseline.Cost(Math.Max(1, level)), MidpointRounding.AwayFromZero)));

    /// <summary>Why these attributes are not allowed at the level, or null: none may be below the floor, no more than the pool, and no fewer than <paramref name="placed"/> points (the pool when left out), so a placed point is never taken back.</summary>
    public static string? WhyNot(int level, HeroAttributes a, int? placed = null)
    {
        int pool = Baseline.AttributePool(level), floor = Baseline.AttributeFloor(level);
        foreach (var x in Enum.GetValues<Attr>())
            if (a.Get(x) < floor) return $"{x} cannot go below {floor} at level {level}.";
        int least = Math.Min(placed ?? pool, pool);
        if (a.Sum < least) return $"{least - a.Sum} points are still to place.";
        if (a.Sum > pool) return $"{a.Sum - pool} points too many.";
        return null;
    }

    /// <summary>How many placed points changed place: the sum of the decreases. Points placed for the first time are not counted.</summary>
    public static int Moved(HeroAttributes from, HeroAttributes to) => Enum.GetValues<Attr>().Sum(x => Math.Max(0, from.Get(x) - to.Get(x)));

    /// <summary>
    /// A respecced build at a new level: every attribute rises by what the balanced build rises, and anything that falls under the new floor is topped up from the highest attribute, so the sum is the new pool.
    /// </summary>
    public static HeroAttributes Carry(HeroAttributes current, HeroAttributes oldBalanced, HeroAttributes newBalanced, int level)
    {
        int floor = Baseline.AttributeFloor(level);
        var v = new Dictionary<Attr, int>();
        foreach (var x in Enum.GetValues<Attr>()) v[x] = current.Get(x) + newBalanced.Get(x) - oldBalanced.Get(x);
        foreach (var x in Enum.GetValues<Attr>())
            while (v[x] < floor)
            {
                var from = v.Where(kv => kv.Key != x && kv.Value > floor).OrderByDescending(kv => kv.Value).Select(kv => (Attr?)kv.Key).FirstOrDefault();
                if (from is null) break;
                v[from.Value]--; v[x]++;
            }
        return new HeroAttributes(v[Attr.Might], v[Attr.Agility], v[Attr.Mind]);
    }
}
