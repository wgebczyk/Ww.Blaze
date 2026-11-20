
namespace Ww.Blaze.Content;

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

    private static PowerSlot Melee(string id, int level, Action<AttackSpec> c) => new(id, level, AttackKind.Melee, c);
    private static PowerSlot Ranged(string id, int level, Action<AttackSpec> c) => new(id, level, AttackKind.Ranged, c);
    private static PowerSlot Close(string id, int level, Action<AttackSpec> c) => new(id, level, AttackKind.Close, c);
    private static PowerSlot Area(string id, int level, Action<AttackSpec> c) => new(id, level, AttackKind.Area, c);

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
        Melee("duelist.marking-strike", 1, a => a.AtWill().HitDamage(-1).Status(Status.Marked)),  // Marking Strike (marked)
        Melee("duelist.pommel-bash", 1, a => a.Versus(Defense.Fortitude).HitDamage(0).Status(Status.Dazed)),        // Pommel Bash (dazed)
        Melee("duelist.shield-bash", 5, a => a.Versus(Defense.Fortitude).HitDamage(+2)),       // Shield Bash (push)
        Melee("duelist.pinning-thrust", 10, a => a.HitDamage(0).Status(Status.Immobilized).Status(Status.Marked)),        // Pinning Thrust (immobilized, marked)
        Melee("duelist.crippling-blow", 20, a => a.Versus(Defense.Fortitude).HitDamage(0).Bonus(-2).Status(Status.Weakened)), // Crippling Blow (weakened)
        Melee("duelist.iron-counter", 26, a => a.HitDamage(-3).CounterAttack()),               // Iron Counter (reaction attack)
    ],
    Passives: [(1, PassiveIds.Riposte), (3, PassiveIds.SteadyStance), (15, PassiveIds.PerfectParry), (29, PassiveIds.DuelistsPoise)]);

    public static HeroArchetype Berserker { get; } = new("berserker", M, A, I, ArmorFamily.Heavy, 0, AttackKind.Melee, Same(M), false,
    [
        Melee("berserker.reckless-swing", 1, a => a.AtWill().HitDamage(+2)),                        // Reckless Swing (self -2 AC not modelled)
        Close("berserker.whirlwind", 1, a => a.Burst(1).Versus(Defense.Fortitude).HitDamage(-1)), // Whirlwind
        Melee("berserker.bloodthirst", 5, a => a.HitDamage(0).Bonus(+1).Ally(AllyEffectKind.Heal, 0, AllyScope.Self)),                        // Bloodthirst (heal not modelled)
        Melee("berserker.hammering-blow", 10, a => a.HitDamage(0).Bonus(-2).Status(Status.Weakened)),                       // Hammering Blow (weakened)
        Melee("berserker.annihilating-blow", 20, a => a.Versus(Defense.Fortitude).HitDamage(+2)),      // Annihilating Blow (push)
        Close("berserker.bloody-cleave", 26, a => a.Burst(1).Versus(Defense.Fortitude).HitDamage(-3).Ally(AllyEffectKind.Heal, 0, AllyScope.Self)), // Bloody Cleave (heal)
    ],
    // two-handed weapon, but a shield is allowed (decided 2026-11-18, class-balance-review.md 8.4; revisit with weapon types)
    Passives: [(1, PassiveIds.BloodiedFury), (3, PassiveIds.SavageResolve), (15, PassiveIds.AdrenalineRush), (29, PassiveIds.DeathDefiance)]);

    public static HeroArchetype Marshal { get; } = new("marshal", M, A, I, ArmorFamily.Heavy, 0, AttackKind.Melee, Same(M), false,
    [
        Melee("marshal.directing-strike", 1, a => a.AtWill().HitDamage(-2).Ally(AllyEffectKind.Shift, 2, AllyScope.OneAlly)),  // Directing Strike (ally shift)
        Close("marshal.battle-cry", 1, a => a.Burst(2).Versus(Defense.Will).HitDamage(-3).Ally(AllyEffectKind.AttackBonus, 2, AllyScope.Burst, 2)),   // Battle Cry (ally attack buff)
        Melee("marshal.coordinated-strike", 5, a => a.HitDamage(-2).Bonus(-1).Ally(AllyEffectKind.BasicAttack, 0, AllyScope.OneAlly)),                       // Coordinated Strike (ally attack)
        Melee("marshal.focus-fire", 10, a => a.HitDamage(0).Ally(AllyEffectKind.DamageOnTarget, 0, AllyScope.AllAllies, 0)),                                 // Focus Fire (ally damage buff)
        Close("marshal.banner-of-victory", 20, a => a.Burst(4).Versus(Defense.Will).HitDamage(-5).Ally(AllyEffectKind.AttackBonus, 2, AllyScope.Burst, 4).Ally(AllyEffectKind.ArmorClassBonus, 2, AllyScope.Burst, 4)),  // Banner of Victory (ally buffs)
        Melee("marshal.decisive-command", 26, a => a.HitDamage(-5).Bonus(-1).Ally(AllyEffectKind.BasicAttack, 0, AllyScope.TwoAllies)),                      // Decisive Command (two ally attacks)
    ],
    Passives: [(1, PassiveIds.ExploitOpening), (3, PassiveIds.CommandersCalm), (15, PassiveIds.InspireGreatness), (29, PassiveIds.LeadersPresence)]);

    // ------------------------------------------------------------------ Rogue

    public static HeroArchetype Assassin { get; } = new("assassin", A, I, M, ArmorFamily.Light, 0, AttackKind.Melee, Same(A), false,
    [
        Melee("assassin.hamstring-cut", 1, a => a.AtWill().HitDamage(-1).Status(Status.Slowed)),                        // Hamstring Cut (slowed)
        Melee("assassin.bleeding-strike", 1, a => a.WithOngoing()),                                 // Bleeding Strike
        Melee("assassin.vanishing-strike", 5, a => a.HitDamage(0).ShiftAfter(2)),                   // Vanishing Strike (shift 2 after)
        Melee("assassin.twin-fangs", 10, a => a.HitDamage(-2).Bonus(-1).Multi(2)),             // Twin Fangs
        Melee("assassin.silent-kill", 20, a => Stunning(a, Stun, -1, +2)),                                // Silent Kill (stunned)
        Melee("assassin.lethal-garrote", 26, a => a.WithOngoing()),                                // Lethal Garrote
    ],
    Passives: [(1, PassiveIds.Opportunist), (3, PassiveIds.SlipAway), (15, PassiveIds.ShadowStep), (29, PassiveIds.DeadlyPrecision)]);

    public static HeroArchetype Scout { get; } = new("scout", A, I, M, ArmorFamily.Light, 0, AttackKind.Ranged, Same(A), false,
    [
        Ranged("scout.snaring-shot", 1, a => a.AtWill().HitDamage(-3).Status(Status.Immobilized)),                       // Snaring Shot (immobilized)
        Area("scout.scatter-shot", 1, a => a.Area(radius: 1, within: 6).HitDamage(-2).Status(Status.Slowed)),       // Scatter Shot (slowed)
        Ranged("scout.skirmish-shot", 5, a => a.HitDamage(-2).ShiftBefore(2)),                // Skirmish Shot (shift 2 before)
        Ranged("scout.blinding-shot", 10, a => a.HitDamage(-3).Status(Status.Blinded)),                               // Blinding Shot (blinded)
        Area("scout.storm-of-arrows", 20, a => a.Area(radius: 2, within: 10).HitDamage(-2).Status(Status.Immobilized)),     // Storm of Arrows (immobilized)
        Ranged("scout.crippling-volley", 26, a => a.HitDamage(-3).Status(Status.Slowed).Status(Status.Weakened)),                               // Crippling Volley (slowed, weakened)
    ],
    Passives: [(1, PassiveIds.ExploitSnare), (3, PassiveIds.DuckAndWeave), (15, PassiveIds.ClearShot), (29, PassiveIds.EvasiveRoll)]);

    public static HeroArchetype Bard { get; } = new("bard", A, I, M, ArmorFamily.Light, 0, AttackKind.Melee, Attrs(A, I, I, I), false,
    [
        Melee("bard.inspiring-strike", 1, a => a.AtWill().HitDamage(-2).Ally(AllyEffectKind.AttackBonus, 2, AllyScope.OneAlly, 1)),                        // Inspiring Strike (ally attack buff)
        Close("bard.dissonant-chord", 1, a => a.Burst(2).Versus(Defense.Will).HitDamage(-3).Status(Status.Dazed)),   // Dissonant Chord (dazed)
        Ranged("bard.mocking-verse", 5, a => a.Range(6).Versus(Defense.Will).HitDamage(-2).Bonus(-2).Status(Status.Weakened)), // Mocking Verse (weakened)
        Area("bard.crescendo", 10, a => a.Area(radius: 2, within: 8).Versus(Defense.Will).HitDamage(-3).Status(Status.Dazed)), // Crescendo (dazed)
        Ranged("bard.dominating-aria", 20, a => a.Range(10).Versus(Defense.Will).HitDamage(-7).Bonus(+1).Status(Status.Dominated)), // Dominating Aria (dominated)
        Area("bard.finale", 26, a => a.Area(radius: 3, within: 10).Versus(Defense.Will).HitDamage(-5).Status(Status.Dazed).Status(Status.Weakened)), // Finale (dazed, weakened)
    ],
    Passives: [(1, PassiveIds.ExploitWeakness), (3, PassiveIds.EncouragingWord), (15, PassiveIds.Counterpoint), (29, PassiveIds.LastingRefrain)]);

    // ------------------------------------------------------------------ Mage

    public static HeroArchetype Wizard { get; } = new("wizard", I, M, A, ArmorFamily.Cloth, -10, AttackKind.Ranged, Same(I), true,
    [
        Close("wizard.thunderclap", 1, a => a.AtWill().Blast(3).Versus(Defense.Fortitude).HitDamage(-3)), // Thunderclap (push)
        Area("wizard.binding-mist", 1, a => a.Area(radius: 1, within: 8).HitDamage(-2).Status(Status.Immobilized)),       // Binding Mist (immobilized)
        Area("wizard.gravity-well", 5, a => a.Area(radius: 2, within: 8).Versus(Defense.Fortitude).HitDamage(-2)), // Gravity Well (pull)
        Close("wizard.withering-wave", 10, a => a.Blast(4).Versus(Defense.Fortitude).HitDamage(-3).Bonus(-2).Status(Status.Weakened)), // Withering Wave (weakened)
        Area("wizard.reality-warp", 20, a => Stunning(a.Area(radius: 3, within: 10).Versus(Defense.Will), Warp, -4, -1)), // Reality Warp (stunned)
        Area("wizard.singularity", 26, a => a.Area(radius: 3, within: 10).HitDamage(-3).Status(Status.Immobilized)),     // Singularity (pull, immobilized)
    ],
    Passives: [(1, PassiveIds.SpellFocus), (3, PassiveIds.ShimmeringBarrier), (15, PassiveIds.SpellMastery), (29, PassiveIds.GreaterBarrier)]);

    public static HeroArchetype Sorcerer { get; } = new("sorcerer", I, M, A, ArmorFamily.Cloth, -10, AttackKind.Ranged, Same(I), true,
    [
        Ranged("sorcerer.searing-bolt", 1, a =>
        {
            if (Ablate is "boltplain" or "noongoing" or "surgeongoing") a.AtWill().Versus(Defense.Reflex);
            else if (Ablate == "boltac") a.AtWill().WithOngoing();
            else if (Ablate == "boltbrief") a.AtWill().Versus(Defense.Reflex).WithOngoing().BriefOngoing();   // one tick of ongoing, no save, same price
            else if (Ablate == "boltpay3") a.AtWill().Versus(Defense.Reflex).WithOngoing().Pay(3, -1);   // priced as if alone: 3 more hit damage, the +1 bonus of the ongoing rune cancelled
            else if (Ablate == "boltpay5") a.AtWill().Versus(Defense.Reflex).WithOngoing().Pay(5, -2);
            else a.AtWill().Versus(Defense.Reflex).WithOngoing();
        }), // Searing Bolt (at-will, plain, versus Reflex); the earlier Smoldering Bolt with ongoing is --ablate none
        Ranged("sorcerer.smoldering-bolt", 1, a => { if (Ablate == "surgeongoing") a.WithOngoing(); else if (Ablate != "onlybolt") a.HitDamage(0); else a.HitDamage(-99); }),                                 // Smoldering Bolt (encounter, ongoing); the earlier plain Arcane Surge is --ablate none
        Ranged("sorcerer.frost-lance", 5, a => { if (Ablate != "onlybolt") a.Versus(Defense.Fortitude).HitDamage(-1).Status(Status.Slowed); else a.HitDamage(-99); }),      // Frost Lance (slowed)
        Ranged("sorcerer.immolate", 10, a => { if (Ablate == "noongoing") a.Versus(Defense.Reflex); else if (Ablate == "onlybolt") a.HitDamage(-99); else a.Versus(Defense.Reflex).WithOngoing(); }),        // Immolate
        Ranged("sorcerer.twin-bolts", 20, a => a.HitDamage(-4).Bonus(-1).Multi(2)),            // Twin Bolts
        Ranged("sorcerer.disintegrate", 26, a => a.HitDamage(0)),                                // Disintegrate
    ],
    Passives: [(1, PassiveIds.Kindling), (3, PassiveIds.ArcaneWard), (15, PassiveIds.Overcharge), (29, PassiveIds.SmolderingCore)]);

    public static HeroArchetype Cleric { get; } = new("cleric", I, M, A, ArmorFamily.Cloth, 0, AttackKind.Melee, Same(I), false,
    [
        Ranged("cleric.radiant-rebuke", 1, a => a.AtWill().Range(6).Versus(Defense.Will).HitDamage(-2)), // Radiant Rebuke
        Ranged("cleric.healing-smite", 1, a => a.Range(6).Versus(Defense.Will).HitDamage(-2).Bonus(+1).Ally(AllyEffectKind.Heal, 0, AllyScope.OneAlly, scale: 2)), // Healing Smite (heals twice the heal amount)
        Close("cleric.radiant-burst", 5, a => a.Burst(2).Versus(Defense.Will).HitDamage(-1)),   // Radiant Burst
        Ranged("cleric.shielding-prayer", 10, a => a.Range(6).Versus(Defense.Will).HitDamage(-2).Ally(AllyEffectKind.Resist, 10, AllyScope.OneAlly)), // Shielding Prayer (ward)
        Close("cleric.mass-renewal", 20, a => a.Burst(MassRenewalBurst).Versus(Defense.Will).HitDamage(-3).Bonus(+1).Ally(AllyEffectKind.Heal, 0, AllyScope.Burst, MassRenewalBurst, scale: MassRenewalScale)), // Mass Renewal (heals twice the heal amount)
        Close("cleric.sanctuary", 26, a => a.Burst(4).Versus(Defense.Will).HitDamage(-4).Ally(AllyEffectKind.Resist, 15, AllyScope.Burst, 4)),  // Sanctuary (ward)
    ],
    Passives: [(1, PassiveIds.Zeal), (3, PassiveIds.WardingPrayer), (15, PassiveIds.LastRite), (29, PassiveIds.BeaconOfFaith)]);

    /// <summary>All classes by archetype: fighter, rogue, mage.</summary>
    public static IReadOnlyList<HeroArchetype> All { get; } =
        [Duelist, Berserker, Marshal, Assassin, Scout, Bard, Wizard, Sorcerer, Cleric];
}
