using Ww.Blaze.Content;
using Attr = Ww.Blaze.Content.Attribute;

namespace Ww.Blaze.Rules;

/// <summary>A computed number with where it comes from (explain data, architecture 7.4): the parts add up to the total.</summary>
public sealed record SheetNumber(string Name, int Total, IReadOnlyList<Part> Parts);

/// <summary>One class power as the sheet shows it: its sockets, its runes, and the numbers with them.</summary>
public sealed record SheetPower(string Id, string Name, AttackKind Kind, AttackUsage Usage, int Sockets, IReadOnlyList<Rune> Runes, int PlainHit, int AttackBonus, int HitDamage);

/// <summary>The hero's computed numbers (plan M4.4, the data of <c>GetHeroSheet</c> in M4.5): defenses with their breakdown, damage reduction, the basic attack, every power with its runes, and what does not fit.</summary>
public sealed record HeroSheet(SheetNumber ArmorClass, SheetNumber Fortitude, SheetNumber Reflex, SheetNumber Will, SheetNumber Resist, SheetNumber BasicBonus, SheetNumber BasicHit,
    IReadOnlyList<SheetPower> Powers, IReadOnlyList<GearProblem> Problems);

public static class HeroSheets
{
    private static SheetNumber Sum(string name, params Part[] parts) => new(name, parts.Sum(p => p.Value), parts.Where(p => p.Value != 0 || parts.Length == 1).ToArray());

    /// <summary>
    /// Computes the sheet. Armor, shield and weapon count only when they fit (<see cref="GearRules.Worn"/>); the rest is listed in <see cref="HeroSheet.Problems"/>. Armor class is 10 + armor pieces + shield
    /// (+1 for a Guard rune); a save is 10 + its attribute (+1 for a Ward rune); Resist is the Resist rune's reduction. The basic attack is the weapon's accuracy and damage with the weapon's rune; a power's plain hit
    /// is the weapon damage plus its kind and usage adjustments (3.3), and its runes then change hit and bonus as in powers-and-runes.md 3. Race and class extras to a defense are not modelled yet.
    /// </summary>
    public static HeroSheet Compute(Loadout l, HeroContext ctx)
    {
        var (armor, shield, weapon) = GearRules.Worn(l, ctx);
        var parts = new List<Part> { new("Base", 10) };
        foreach (var p in armor.OrderBy(p => p.Slot)) parts.Add(new($"{p.Slot} armor", p.ArmorClass));
        if (shield is { } s) parts.Add(new("Shield", s.ArmorClass));
        if (WornRune(l, armor, RuneCategory.Guard) is not null) parts.Add(new("Guard rune", 1));
        var ac = new SheetNumber("Armor class", parts.Sum(p => p.Value), parts);

        bool ward = WornRune(l, armor, RuneCategory.Ward) is not null;
        SheetNumber Save(string name, Attr a) => new(name, 10 + l.Attributes.Get(a) + (ward ? 1 : 0), ward
            ? [new("Base", 10), new(a.ToString(), l.Attributes.Get(a)), new("Ward rune", 1)]
            : [new("Base", 10), new(a.ToString(), l.Attributes.Get(a))]);

        var resistRune = WornRune(l, armor, RuneCategory.Resist);
        var resist = resistRune is null ? new SheetNumber("Damage reduction", 0, []) : new("Damage reduction", Runes.ResistValue(resistRune), [new("Resist rune", Runes.ResistValue(resistRune))]);

        int tier = weapon?.Tier ?? 0;
        int accuracy = weapon?.Accuracy ?? Baseline.WeaponAccuracy(0);
        int damage = weapon?.Damage ?? Baseline.WeaponDamage(0);
        var weaponRune = weapon is null ? null : l.WeaponRune;
        var basicEffects = weaponRune is null ? [] : new[] { Runes.Effect(weaponRune, AttackUsage.AtWill, tier) };
        var basicAttr = ctx.Archetype.AttackAttribute[ctx.Archetype.BasicKind];
        int basicBonusRune = Runes.BonusAdjust(basicEffects);
        var bonusParts = new List<Part> { new(basicAttr.ToString(), l.Attributes.Get(basicAttr)), new("Weapon accuracy", accuracy) };
        if (basicBonusRune != 0) bonusParts.Add(new($"{weaponRune!.Definition.Name} rune", basicBonusRune));
        var hitParts = new List<Part> { new("Weapon damage", damage) };
        int kindAdjust = Baseline.KindDamageAdjustment(ctx.Archetype.BasicKind) + Baseline.UsageDamageAdjustment(AttackUsage.AtWill);   // the same adjustments the powers get (3.3): a ranged basic attack hits for less
        if (kindAdjust != 0) hitParts.Add(new($"{ctx.Archetype.BasicKind} attack", kindAdjust));
        int plainBasic = damage + kindAdjust;
        int basicHit = Runes.HitDamage(plainBasic, basicEffects);
        if (basicHit != plainBasic) hitParts.Add(new($"{weaponRune!.Definition.Name} rune", basicHit - plainBasic));

        var powers = new List<SheetPower>();
        foreach (var p in ctx.Powers)
        {
            var runes = l.PowerRunesOf(p.Id).ToList();
            var effects = runes.Select(r => Runes.Effect(r, p.Usage, tier)).ToList();
            int plain = damage + Baseline.KindDamageAdjustment(p.Kind) + Baseline.UsageDamageAdjustment(p.Usage);
            int bonus = l.Attributes.Get(ctx.Archetype.AttackAttribute[p.Kind]) + accuracy + Runes.BonusAdjust(effects);
            powers.Add(new SheetPower(p.Id, p.Name, p.Kind, p.Usage, Sockets.Capacity(l, p), runes, plain, bonus, Runes.HitDamage(plain, effects)));
        }

        return new HeroSheet(ac, Save("Fortitude", Attr.Might), Save("Reflex", Attr.Agility), Save("Will", Attr.Mind), resist,
            new SheetNumber("Attack bonus", bonusParts.Sum(p => p.Value), bonusParts), new SheetNumber("Hit damage", basicHit, hitParts), powers, GearRules.Check(l, ctx));
    }

    /// <summary>The defense rune of a category, if it sits on a piece that is worn.</summary>
    private static Rune? WornRune(Loadout l, IReadOnlyList<ArmorPiece> worn, RuneCategory category) =>
        l.ArmorRunes.Where(kv => worn.Any(p => p.Slot == kv.Key) && kv.Value.Definition.Category == category).Select(kv => kv.Value).FirstOrDefault();
}
