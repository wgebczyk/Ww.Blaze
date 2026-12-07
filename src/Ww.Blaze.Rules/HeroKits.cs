using System.Collections.Immutable;
using Ww.Blaze.Content;
using Attr = Ww.Blaze.Content.Attribute;

namespace Ww.Blaze.Rules;

/// <summary>
/// Where a hero's gear comes from until the game has a shop or loot for it (plan M4.5): every hero wears the best tier his level allows, of his class's armor family and weapon type, with a shield when the weapon
/// allows one. Runes and upgrade picks are the player's own and survive a level change; tiers and attributes follow the level (a balanced build stays balanced and a respecced one keeps its shape, each attribute rising as the balanced build does; the level-up screen, M5.3, will let the player spend them).
/// </summary>
public static class HeroKits
{
    /// <summary>The weapon type of a class (rules.md 5.4, powers-and-runes.md 2.2): implement classes an implement, the Berserker two-handed, Assassin and Bard finesse, the Marshal a spear, the Scout a bow, the rest one-handed.</summary>
    public static WeaponType WeaponTypeOf(HeroArchetype a) => a.ImplementWeapon ? WeaponType.Implement : a.Id switch
    {
        "berserker" => WeaponType.TwoHanded,
        "assassin" or "bard" => WeaponType.Finesse,
        "marshal" => WeaponType.Spear,
        "scout" => WeaponType.Bow,
        _ => WeaponType.OneHanded,
    };

    /// <summary>The balanced build of the class at a level: primary L + 3, second L + 2, third L + 1.</summary>
    public static HeroAttributes Balanced(HeroArchetype a, int level)
    {
        var (p, s, t) = Baseline.BalancedAttributes(level);
        int Of(Attr x) => x == a.Primary ? p : x == a.Second ? s : t;
        return new HeroAttributes(Of(Attr.Might), Of(Attr.Agility), Of(Attr.Mind));
    }

    /// <summary>The free points placed as suggested: one at a time on the attribute furthest below the balanced build. Points already placed stay.</summary>
    public static HeroAttributes Suggest(Loadout l, RulesConfig? config = null)
    {
        var a = HeroContext.For(l.ClassId, l.Level, config).Archetype;
        var want = Balanced(a, l.Level);
        int[] goal = [want.Might, want.Agility, want.Mind];
        int[] have = [l.Attributes.Might, l.Attributes.Agility, l.Attributes.Mind];
        int[] order = [.. Enumerable.Range(0, 3).OrderByDescending(i => goal[i])];   // ties go to the primary
        for (int free = Baseline.AttributePool(l.Level) - have.Sum(); free > 0; free--)
            have[order.MaxBy(i => goal[i] - have[i])]++;
        return new HeroAttributes(have[0], have[1], have[2]);
    }

    public static Loadout Default(HeroArchetype a, int level, RulesConfig? config = null)
    {
        var ctx = HeroContext.For(a, level, config);
        return Refit(Loadout.Start(a.Id, level, Balanced(a, level)), ctx);
    }

    public static Loadout Default(string classId, int level, RulesConfig? config = null) => Default(HeroContext.For(classId, level, config).Archetype, level, config);

    /// <summary>The loadout for a new level: the same runes and picks (picks beyond what the level has earned are dropped), the balanced attributes and the best gear tiers of the new level.</summary>
    public static Loadout ForLevel(Loadout l, int level, RulesConfig? config = null)
    {
        var ctx = HeroContext.For(l.ClassId, level, config);
        var oldBalanced = Balanced(ctx.Archetype, l.Level);
        var attributes = l.Attributes == oldBalanced ? Balanced(ctx.Archetype, level) : Respec.Carry(l.Attributes, oldBalanced, Balanced(ctx.Archetype, level), level);
        var moved = l with { Level = level, Attributes = attributes, Upgrades = l.Upgrades.Take(ctx.UpgradesEarned).ToImmutableList() };
        return Refit(moved, ctx);
    }

    /// <summary>The loadout of a hero who went up (M6.3): the attributes stay as placed, so the new points wait to be spent (only what the higher floor asks is placed for him), and the gear is the best those attributes can wear.</summary>
    public static Loadout Advance(Loadout l, int level, RulesConfig? config = null)
    {
        int floor = Baseline.AttributeFloor(level);
        var a = l.Attributes;
        var attributes = new HeroAttributes(Math.Max(floor, a.Might), Math.Max(floor, a.Agility), Math.Max(floor, a.Mind));
        return Fit(l with { Level = level, Attributes = attributes }, config);
    }

    /// <summary>Each piece at the highest tier the level allows and the attributes can wear; at the level's tier (listed as not worn) when none can.</summary>
    public static Loadout Fit(Loadout l, RulesConfig? config = null)
    {
        var ctx = HeroContext.For(l.ClassId, l.Level, config);
        var best = Refit(l, ctx);
        static int Highest(int cap, Func<int, bool> fits)
        {
            for (int t = cap; t >= 1; t--) if (fits(t)) return t;
            return cap;
        }
        return best with
        {
            Armor = [.. best.Armor.Select(p => p with { Tier = Highest(p.Tier, t => GearRules.WhyNotArmor(p with { Tier = t }, best, ctx) is null) })],
            Shield = best.Shield is { } s ? s with { Tier = Highest(s.Tier, t => GearRules.WhyNotShield(s with { Tier = t }, best, ctx) is null) } : null,
            Weapon = best.Weapon is { } w ? w with { Tier = Highest(w.Tier, t => GearRules.WhyNotWeapon(w with { Tier = t }, best, ctx) is null) } : null,
        };
    }

    private static Loadout Refit(Loadout l, HeroContext ctx)
    {
        var a = ctx.Archetype;
        int armorTier = Math.Max(1, GearRules.ArmorTierCap(ctx));
        var type = WeaponTypeOf(a);
        var weapon = new Weapon(type, GearRules.WeaponTierCap(ctx));
        return l with
        {
            Armor = [.. new[] { ArmorSlot.Body, ArmorSlot.Helmet, ArmorSlot.Belt }.Select(s => new ArmorPiece(s, a.Armor, armorTier))],
            Shield = a.Shield && weapon.AllowsShield ? new Shield(armorTier) : null,
            Weapon = weapon,
        };
    }
}
