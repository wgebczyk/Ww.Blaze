using Ww.Blaze.Tools.BalanceRipper.Simulation;

namespace Ww.Blaze.Tools.BalanceRipper.Model;

/// <summary>
/// The nine classes of docs/blaze/classes.md as sim archetypes. Each carries the class's attribute order, attack attributes, HP adjustment,
/// armor family, basic attack and the power list of its class page (levels 1, 1, 5, 10, 20, 26).
///
/// Only hit damage, attack bonus, attack kind and defense are simulated. Hit damage is always the class page's figure, which already
/// includes the price of the effect, so a power whose effect is not modelled is paid for and gives nothing back:
/// control and support classes are underrated until statuses, ally buffs, healing and reactions exist (class-balance-review.md 6).
/// Multi-attacks are one attack with the damage added up; "ongoing" powers use the automatic pricing, which matches the class pages.
/// </summary>
public static class HeroClasses
{
    private static IReadOnlyDictionary<AttackKind, Attribute> Attrs(Attribute melee, Attribute ranged, Attribute close, Attribute area) =>
        new Dictionary<AttackKind, Attribute>
        {
            [AttackKind.Melee] = melee, [AttackKind.Ranged] = ranged, [AttackKind.Close] = close, [AttackKind.Area] = area
        };

    private static IReadOnlyDictionary<AttackKind, Attribute> Same(Attribute a) => Attrs(a, a, a, a);

    private static PowerSlot Melee(int level, Action<AttackSpec> c) => new(level, AttackKind.Melee, c);
    private static PowerSlot Ranged(int level, Action<AttackSpec> c) => new(level, AttackKind.Ranged, c);
    private static PowerSlot Close(int level, Action<AttackSpec> c) => new(level, AttackKind.Close, c);
    private static PowerSlot Area(int level, Action<AttackSpec> c) => new(level, AttackKind.Area, c);

    private const Attribute M = Attribute.Might, A = Attribute.Agility, I = Attribute.Mind;

    /// <summary>Tool switch <c>--massrenewal burst,scale</c>: Mass Renewal's burst radius (rule: 4) and heal scale (rule: 2, twice the heal amount), to price the power on its own.</summary>
    public static int MassRenewalBurst { get; set; } = 4;
    public static double MassRenewalScale { get; set; } = 2;

    /// <summary>Tool switches <c>--stunmode</c> (Silent Kill) and <c>--warpmode</c> (Reality Warp): the two level-20 powers with a Stun. aswritten: a save-ends Stun for hit -1 / -4 (the class pages
    /// before 2026-11-19); rune: the Stunned rune price of powers-and-runes.md 8.4 (a one-turn Stun, hit damage 5, -2 attack); plain: a plain encounter power without the Stun.
    /// Reality Warp is repriced to the rune rule since 2026-11-19 (default rune); Silent Kill stays as written.</summary>
    public enum StunMode { AsWritten, Rune, Plain }
    public static StunMode Stun { get; set; } = StunMode.AsWritten;
    public static StunMode Warp { get; set; } = StunMode.Rune;

    private static AttackSpec Stunning(AttackSpec a, StunMode mode, int writtenHit, int plainHit) => mode switch
    {
        StunMode.AsWritten => a.HitDamage(writtenHit).Status(Status.Stunned),
        StunMode.Rune => a.FloorHit().Bonus(-2).StatusBrief(Status.Stunned),
        _ => a.HitDamage(plainHit)
    };

    /// <summary>Tool switch <c>--ablate</c>: the Sorcerer's power list. Default <c>surgeongoing</c> = the class page since 2026-11-19 (class-balance-review.md 8.9: no ongoing damage on the at-will;
    /// the at-will is a plain ranged attack versus Reflex and the level-1 encounter power carries the ongoing). <c>none</c> = the page before (at-will Smoldering Bolt with ongoing) and experiments: none; boltplain (Smoldering Bolt without its ongoing damage, a plain ranged at-will versus Reflex);
    /// boltac (Smoldering Bolt versus AC instead of Reflex); surgeongoing (the Bolt is a plain at-will, Arcane Surge carries the ongoing); boltbrief (the Bolt's ongoing lasts until the end of the target's next turn, one tick); boltpay3 / boltpay5 (the Bolt pays 3 / 5 more hit damage and 1 / 2 attack bonus); noongoing (no ongoing damage on Smoldering Bolt and Immolate); onlybolt (only the at-will Smoldering Bolt, no other power).</summary>
    public static string Ablate { get; set; } = "surgeongoing";

    // ------------------------------------------------------------------ Fighter

    public static HeroArchetype Duelist { get; } = new("duelist", A, M, I, ArmorFamily.Heavy, +10, AttackKind.Melee, Same(A), false,
    [
        Melee(1, a => a.AtWill().HitDamage(-1).Status(Status.Marked)),  // Marking Strike (marked)
        Melee(1, a => a.Versus(Defense.Fortitude).HitDamage(0).Status(Status.Dazed)),        // Pommel Bash (dazed)
        Melee(5, a => a.Versus(Defense.Fortitude).HitDamage(+2)),       // Shield Bash (push)
        Melee(10, a => a.HitDamage(0).Status(Status.Immobilized).Status(Status.Marked)),        // Pinning Thrust (immobilized, marked)
        Melee(20, a => a.Versus(Defense.Fortitude).HitDamage(0).Bonus(-2).Status(Status.Weakened)), // Crippling Blow (weakened)
        Melee(26, a => a.HitDamage(-3).CounterAttack()),               // Iron Counter (reaction attack)
    ],
    Passives: [(1, Passives.Riposte), (3, Passives.SteadyStance), (15, Passives.PerfectParry), (29, Passives.DuelistsPoise)]);

    public static HeroArchetype Berserker { get; } = new("berserker", M, A, I, ArmorFamily.Heavy, 0, AttackKind.Melee, Same(M), false,
    [
        Melee(1, a => a.AtWill().HitDamage(+2)),                        // Reckless Swing (self -2 AC not modelled)
        Close(1, a => a.Burst(1).Versus(Defense.Fortitude).HitDamage(-1)), // Whirlwind
        Melee(5, a => a.HitDamage(0).Bonus(+1).Ally(AllyEffectKind.Heal, 0, AllyScope.Self)),                        // Bloodthirst (heal not modelled)
        Melee(10, a => a.HitDamage(0).Bonus(-2).Status(Status.Weakened)),                       // Hammering Blow (weakened)
        Melee(20, a => a.Versus(Defense.Fortitude).HitDamage(+2)),      // Annihilating Blow (push)
        Close(26, a => a.Burst(1).Versus(Defense.Fortitude).HitDamage(-3).Ally(AllyEffectKind.Heal, 0, AllyScope.Self)), // Bloody Cleave (heal)
    ],
    // two-handed weapon, but a shield is allowed (decided 2026-11-18, class-balance-review.md 8.4; revisit with weapon types)
    Passives: [(1, Passives.BloodiedFury), (3, Passives.SavageResolve), (15, Passives.AdrenalineRush), (29, Passives.DeathDefiance)]);

    public static HeroArchetype Marshal { get; } = new("marshal", M, A, I, ArmorFamily.Heavy, 0, AttackKind.Melee, Same(M), false,
    [
        Melee(1, a => a.AtWill().HitDamage(-2).Ally(AllyEffectKind.Shift, 2, AllyScope.OneAlly)),  // Directing Strike (ally shift)
        Close(1, a => a.Burst(2).Versus(Defense.Will).HitDamage(-3).Ally(AllyEffectKind.AttackBonus, 2, AllyScope.Burst, 2)),   // Battle Cry (ally attack buff)
        Melee(5, a => a.HitDamage(-2).Bonus(-1).Ally(AllyEffectKind.BasicAttack, 0, AllyScope.OneAlly)),                       // Coordinated Strike (ally attack)
        Melee(10, a => a.HitDamage(0).Ally(AllyEffectKind.DamageOnTarget, 0, AllyScope.AllAllies, 0)),                                 // Focus Fire (ally damage buff)
        Close(20, a => a.Burst(4).Versus(Defense.Will).HitDamage(-5).Ally(AllyEffectKind.AttackBonus, 2, AllyScope.Burst, 4).Ally(AllyEffectKind.ArmorClassBonus, 2, AllyScope.Burst, 4)),  // Banner of Victory (ally buffs)
        Melee(26, a => a.HitDamage(-5).Bonus(-1).Ally(AllyEffectKind.BasicAttack, 0, AllyScope.TwoAllies)),                      // Decisive Command (two ally attacks)
    ],
    Passives: [(1, Passives.ExploitOpening), (3, Passives.CommandersCalm), (15, Passives.InspireGreatness), (29, Passives.LeadersPresence)]);

    // ------------------------------------------------------------------ Rogue

    public static HeroArchetype Assassin { get; } = new("assassin", A, I, M, ArmorFamily.Light, 0, AttackKind.Melee, Same(A), false,
    [
        Melee(1, a => a.AtWill().HitDamage(-1).Status(Status.Slowed)),                        // Hamstring Cut (slowed)
        Melee(1, a => a.WithOngoing()),                                 // Bleeding Strike
        Melee(5, a => a.HitDamage(0).ShiftAfter(2)),                   // Vanishing Strike (shift 2 after)
        Melee(10, a => a.HitDamage(-2).Bonus(-1).Multi(2)),             // Twin Fangs
        Melee(20, a => Stunning(a, Stun, -1, +2)),                                // Silent Kill (stunned)
        Melee(26, a => a.WithOngoing()),                                // Lethal Garrote
    ],
    Passives: [(1, Passives.Opportunist), (3, Passives.SlipAway), (15, Passives.ShadowStep), (29, Passives.DeadlyPrecision)]);

    public static HeroArchetype Scout { get; } = new("scout", A, I, M, ArmorFamily.Light, 0, AttackKind.Ranged, Same(A), false,
    [
        Ranged(1, a => a.AtWill().HitDamage(-3).Status(Status.Immobilized)),                       // Snaring Shot (immobilized)
        Area(1, a => a.Area(radius: 1, within: 6).HitDamage(-2).Status(Status.Slowed)),       // Scatter Shot (slowed)
        Ranged(5, a => a.HitDamage(-2).ShiftBefore(2)),                // Skirmish Shot (shift 2 before)
        Ranged(10, a => a.HitDamage(-3).Status(Status.Blinded)),                               // Blinding Shot (blinded)
        Area(20, a => a.Area(radius: 2, within: 10).HitDamage(-2).Status(Status.Immobilized)),     // Storm of Arrows (immobilized)
        Ranged(26, a => a.HitDamage(-3).Status(Status.Slowed).Status(Status.Weakened)),                               // Crippling Volley (slowed, weakened)
    ],
    Passives: [(1, Passives.ExploitSnare), (3, Passives.DuckAndWeave), (15, Passives.ClearShot), (29, Passives.EvasiveRoll)]);

    public static HeroArchetype Bard { get; } = new("bard", A, I, M, ArmorFamily.Light, 0, AttackKind.Melee, Attrs(A, I, I, I), false,
    [
        Melee(1, a => a.AtWill().HitDamage(-2).Ally(AllyEffectKind.AttackBonus, 2, AllyScope.OneAlly, 1)),                        // Inspiring Strike (ally attack buff)
        Close(1, a => a.Burst(2).Versus(Defense.Will).HitDamage(-3).Status(Status.Dazed)),   // Dissonant Chord (dazed)
        Ranged(5, a => a.Range(6).Versus(Defense.Will).HitDamage(-2).Bonus(-2).Status(Status.Weakened)), // Mocking Verse (weakened)
        Area(10, a => a.Area(radius: 2, within: 8).Versus(Defense.Will).HitDamage(-3).Status(Status.Dazed)), // Crescendo (dazed)
        Ranged(20, a => a.Range(10).Versus(Defense.Will).HitDamage(-7).Bonus(+1).Status(Status.Dominated)), // Dominating Aria (dominated)
        Area(26, a => a.Area(radius: 3, within: 10).Versus(Defense.Will).HitDamage(-5).Status(Status.Dazed).Status(Status.Weakened)), // Finale (dazed, weakened)
    ],
    Passives: [(1, Passives.ExploitWeakness), (3, Passives.EncouragingWord), (15, Passives.Counterpoint), (29, Passives.LastingRefrain)]);

    // ------------------------------------------------------------------ Mage

    public static HeroArchetype Wizard { get; } = new("wizard", I, M, A, ArmorFamily.Cloth, -10, AttackKind.Ranged, Same(I), true,
    [
        Close(1, a => a.AtWill().Blast(3).Versus(Defense.Fortitude).HitDamage(-3)), // Thunderclap (push)
        Area(1, a => a.Area(radius: 1, within: 8).HitDamage(-2).Status(Status.Immobilized)),       // Binding Mist (immobilized)
        Area(5, a => a.Area(radius: 2, within: 8).Versus(Defense.Fortitude).HitDamage(-2)), // Gravity Well (pull)
        Close(10, a => a.Blast(4).Versus(Defense.Fortitude).HitDamage(-3).Bonus(-2).Status(Status.Weakened)), // Withering Wave (weakened)
        Area(20, a => Stunning(a.Area(radius: 3, within: 10).Versus(Defense.Will), Warp, -4, -1)), // Reality Warp (stunned)
        Area(26, a => a.Area(radius: 3, within: 10).HitDamage(-3).Status(Status.Immobilized)),     // Singularity (pull, immobilized)
    ],
    Passives: [(1, Passives.SpellFocus), (3, Passives.ShimmeringBarrier), (15, Passives.SpellMastery), (29, Passives.GreaterBarrier)]);

    public static HeroArchetype Sorcerer { get; } = new("sorcerer", I, M, A, ArmorFamily.Cloth, -10, AttackKind.Ranged, Same(I), true,
    [
        Ranged(1, a =>
        {
            if (Ablate is "boltplain" or "noongoing" or "surgeongoing") a.AtWill().Versus(Defense.Reflex);
            else if (Ablate == "boltac") a.AtWill().WithOngoing();
            else if (Ablate == "boltbrief") a.AtWill().Versus(Defense.Reflex).WithOngoing().BriefOngoing();   // one tick of ongoing, no save, same price
            else if (Ablate == "boltpay3") a.AtWill().Versus(Defense.Reflex).WithOngoing().Pay(3, -1);   // priced as if alone: 3 more hit damage, the +1 bonus of the ongoing rune cancelled
            else if (Ablate == "boltpay5") a.AtWill().Versus(Defense.Reflex).WithOngoing().Pay(5, -2);
            else a.AtWill().Versus(Defense.Reflex).WithOngoing();
        }), // Searing Bolt (at-will, plain, versus Reflex); the earlier Smoldering Bolt with ongoing is --ablate none
        Ranged(1, a => { if (Ablate == "surgeongoing") a.WithOngoing(); else if (Ablate != "onlybolt") a.HitDamage(0); else a.HitDamage(-99); }),                                 // Smoldering Bolt (encounter, ongoing); the earlier plain Arcane Surge is --ablate none
        Ranged(5, a => { if (Ablate != "onlybolt") a.Versus(Defense.Fortitude).HitDamage(-1).Status(Status.Slowed); else a.HitDamage(-99); }),      // Frost Lance (slowed)
        Ranged(10, a => { if (Ablate == "noongoing") a.Versus(Defense.Reflex); else if (Ablate == "onlybolt") a.HitDamage(-99); else a.Versus(Defense.Reflex).WithOngoing(); }),        // Immolate
        Ranged(20, a => a.HitDamage(-4).Bonus(-1).Multi(2)),            // Twin Bolts
        Ranged(26, a => a.HitDamage(0)),                                // Disintegrate
    ],
    Passives: [(1, Passives.Kindling), (3, Passives.ArcaneWard), (15, Passives.Overcharge), (29, Passives.SmolderingCore)]);

    public static HeroArchetype Cleric { get; } = new("cleric", I, M, A, ArmorFamily.Cloth, 0, AttackKind.Melee, Same(I), false,
    [
        Ranged(1, a => a.AtWill().Range(6).Versus(Defense.Will).HitDamage(-2)), // Radiant Rebuke
        Ranged(1, a => a.Range(6).Versus(Defense.Will).HitDamage(-2).Bonus(+1).Ally(AllyEffectKind.Heal, 0, AllyScope.OneAlly, scale: 2)), // Healing Smite (heals twice the heal amount)
        Close(5, a => a.Burst(2).Versus(Defense.Will).HitDamage(-1)),   // Radiant Burst
        Ranged(10, a => a.Range(6).Versus(Defense.Will).HitDamage(-2).Ally(AllyEffectKind.Resist, 10, AllyScope.OneAlly)), // Shielding Prayer (ward)
        Close(20, a => a.Burst(MassRenewalBurst).Versus(Defense.Will).HitDamage(-3).Bonus(+1).Ally(AllyEffectKind.Heal, 0, AllyScope.Burst, MassRenewalBurst, scale: MassRenewalScale)), // Mass Renewal (heals twice the heal amount)
        Close(26, a => a.Burst(4).Versus(Defense.Will).HitDamage(-4).Ally(AllyEffectKind.Resist, 15, AllyScope.Burst, 4)),  // Sanctuary (ward)
    ],
    Passives: [(1, Passives.Zeal), (3, Passives.WardingPrayer), (15, Passives.LastRite), (29, Passives.BeaconOfFaith)]);

    /// <summary>All classes by archetype: fighter, rogue, mage.</summary>
    public static IReadOnlyList<HeroArchetype> All { get; } =
        [Duelist, Berserker, Marshal, Assassin, Scout, Bard, Wizard, Sorcerer, Cleric];
}
