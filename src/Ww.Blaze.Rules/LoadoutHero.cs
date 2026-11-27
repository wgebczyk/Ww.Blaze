using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>
/// A hero as a fight sees him (plan M4, "runes and gear count in fights"): the creature definition built from a <see cref="Loadout"/> instead of from the generic rules. The attributes, the armor class, the saves and the damage
/// reduction are what the <see cref="HeroSheets">sheet</see> says (gear that does not fit counts for nothing there, so it does here); the weapon's damage and accuracy are the worn weapon's; every rune adds its effect to the
/// power it sits in (the hit-damage cost and attack bonus of powers-and-runes.md 3.1, and what it does: ongoing damage, a status, forced movement, healing, a second attack, a minor action). With no runes and the kit of
/// <see cref="HeroKits"/> the result has the numbers of the generic hero.
/// </summary>
public static class LoadoutHero
{
    /// <summary>The hero of a loadout. <paramref name="generic"/> is the hero the generic rules build for the same class and race: it lends its id and name (the catalog and the screens know the hero by them).</summary>
    public static CreatureDefinition Build(Loadout l, CreatureDefinition generic, Race? race, AuraSide side, RulesConfig config)
    {
        var ctx = HeroContext.For(l.ClassId, l.Level, config);
        var sheet = HeroSheets.Compute(l, ctx);
        var (_, _, weapon) = GearRules.Worn(l, ctx);
        int tier = weapon?.Tier ?? 0;

        var hero = GenericHero.AtLevel(l.Level, config).As(ctx.Archetype);
        if (race is not null) hero = hero.Race(race, side);
        hero = hero.Attributes(l.Attributes.Might, l.Attributes.Agility, l.Attributes.Mind)
            .WeaponOverride(weapon?.Damage ?? Baseline.WeaponDamage(0), weapon?.Accuracy ?? Baseline.WeaponAccuracy(0))
            .DefaultPowers();

        if (weapon is not null && l.WeaponRune is { } wr) hero = hero.Basic(s => Apply(s, wr, AttackUsage.AtWill, tier));
        foreach (var p in ctx.Powers)
            foreach (var rune in l.PowerRunesOf(p.Id).ToList())
            {
                var r = rune;
                hero = hero.Tune(p.Id, s => Apply(s, r, p.Usage, tier));
            }

        var def = hero.Build().Definition;
        return def with
        {
            Id = generic.Id,
            Name = generic.Name,
            Defenses = new Defenses(sheet.ArmorClass.Total, sheet.Fortitude.Total, sheet.Reflex.Total, sheet.Will.Total),
            Resist = sheet.Resist.Total,
        };
    }

    /// <summary>Immobilized, Slowed, Dazed by tier: I until the end of the target's next turn, II save ends, III save ends at a penalty to the save.</summary>
    private static AttackSpec TieredStatus(AttackSpec s, Status status, Rune r) =>
        Runes.IsBrief(r) ? s.StatusBrief(status) : s.Status(status, Runes.SavePenalty(r));

    /// <summary>What a shape rune does to the attack of a power of the given usage, with a weapon of the given tier (powers-and-runes.md 3.1).</summary>
    public static void Apply(AttackSpec s, Rune r, AttackUsage usage, int weaponTier)
    {
        var e = Runes.Effect(r, usage, weaponTier);
        int hit = (int)Math.Round(e.HitCost, MidpointRounding.ToEven), bonus = (int)Math.Round(e.BonusAdjust, MidpointRounding.ToEven);
        switch (r.Def)
        {
            case "ongoing": s.RuneOngoing(Runes.Amount(r), hit, bonus); break;
            case "heal": s.RuneHeal(Runes.Amount(r), hit, bonus); break;
            case "multi-attack": s.RuneMulti(hit, bonus); break;
            case "immobilized": TieredStatus(s, Status.Immobilized, r).Pay(hit, bonus); break;
            case "slowed": TieredStatus(s, Status.Slowed, r).Pay(hit, bonus); break;
            case "dazed": TieredStatus(s, Status.Dazed, r).Pay(hit, bonus); break;
            case "weakened": s.Status(Status.Weakened).Pay(hit, bonus); break;
            case "blinded": s.Status(Status.Blinded).Pay(hit, bonus); break;
            case "stunned": s.StatusBrief(Status.Stunned).FloorHit().Pay(0, bonus); break;
            case "minor-action": s.Minor().FloorHit(); break;
            case "push": s.Forced(ForcedKind.Push, Runes.PushDistance(r)); break;
            case "pull": s.Forced(ForcedKind.Pull, 2).Pay(hit, bonus); break;
            case "slide": s.Forced(ForcedKind.Slide, 2).Pay(hit, bonus); break;
            case "shift": s.ShiftAfter(2).Pay(hit, bonus); break;
        }
    }
}
