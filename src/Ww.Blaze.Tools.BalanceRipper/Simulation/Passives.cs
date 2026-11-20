using Ww.Blaze.Tools.BalanceRipper.Model;

namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

/// <summary>Shared counters of one fight: the round, and a sequence number that grows with every turn (who hit whom since when).</summary>
public sealed class FightClock
{
    public int Round { get; set; }
    public int Seq { get; set; }
}

/// <summary>
/// Class passives (docs/blaze/classes/*.md section 4) that need no statuses, marks or buffs with a duration. Evaluated from the
/// combatants' passive ids and the fight state; all numbers are the class pages' values. Marks (Steady Stance, Duelist's Poise), Spell Mastery,
/// Evasive Roll and the shifts (Directing Strike, Skirmish Shot, Vanishing Strike) are played by <see cref="Encounter"/>; Iron Counter too.
/// Bot approximations are described there.
/// </summary>
public static class Passives
{
    /// <summary>Tool switch <c>--nopassives</c>: heroes are built without passives (the baseline for measuring them).</summary>
    public static bool Enabled { get; set; } = true;

    public const string BloodiedFury = "bloodied-fury", SavageResolve = "savage-resolve", AdrenalineRush = "adrenaline-rush", DeathDefiance = "death-defiance";
    public const string Opportunist = "opportunist", SlipAway = "slip-away", ShadowStep = "shadow-step", DeadlyPrecision = "deadly-precision";
    public const string ExploitOpening = "exploit-opening", CommandersCalm = "commanders-calm", InspireGreatness = "inspire-greatness", LeadersPresence = "leaders-presence";
    public const string Riposte = "riposte", PerfectParry = "perfect-parry", SteadyStance = "steady-stance", DuelistsPoise = "duelists-poise";
    public const string DuckAndWeave = "duck-and-weave", ClearShot = "clear-shot", EvasiveRoll = "evasive-roll";
    public const string SpellMastery = "spell-mastery";
    public const string Counterpoint = "counterpoint", ExploitSnare = "exploit-snare", ExploitWeakness = "exploit-weakness", EncouragingWord = "encouraging-word", LastingRefrain = "lasting-refrain";
    public const string SpellFocus = "spell-focus", ShimmeringBarrier = "shimmering-barrier", GreaterBarrier = "greater-barrier";
    public const string Kindling = "kindling", ArcaneWard = "arcane-ward", Overcharge = "overcharge", SmolderingCore = "smoldering-core";
    public const string Zeal = "zeal", WardingPrayer = "warding-prayer", LastRite = "last-rite", BeaconOfFaith = "beacon-of-faith";

    public const int AllyRange = 5;

    /// <summary>Tool switch <c>--combobot</c>: the bot knows the combo. An attack that creates the condition of the hero's own passive
    /// (Exploit Snare: slowed or immobilized; Kindling: ongoing damage) is valued for the bonus the next attacks will get, about 45% of the
    /// package (the chance the effect is still on after the target's save). Without it the greedy bot rarely chains the two, so it understates
    /// how often a player would trigger the passive on purpose.</summary>
    public static bool ComboBot { get; set; }

    /// <summary>Extra value of an attack that creates the condition of the attacker's own passive, for the bot.</summary>
    public static double ComboValue(in AttackContext c)
    {
        if (!ComboBot) return 0;
        var (a, t, atk) = (c.Attacker, c.Target, c.Attack);
        // under --gate a condition made by the hero's own at-will does not count, so it is worth nothing to the passive
        if (Gate && atk.Usage == AttackUsage.AtWill) return 0;
        double v = 0, future = Step(a.Def.Level) * 0.45;
        if (a.Has(ExploitSnare) && !t.HasSlowOrImmobilize(a, true)
            && atk.Results.Any(r => r.Kind == ResultKind.Status && r.DamageKind is nameof(Status.Slowed) or nameof(Status.Immobilized))) v += future;
        if (a.Has(Kindling) && !t.HasOngoingFrom(a) && atk.Results.Any(r => r.Kind == ResultKind.OngoingDamage)) v += future;
        return v;
    }

    /// <summary>Tool switch <c>--gate</c>: Kindling, Exploit Snare and Exploit Weakness do not count a condition that the hero's own at-will
    /// attack created (class-balance-review.md 1: "a condition the at-will cannot create itself"). Statuses from allies and from encounter powers count.</summary>
    public static bool Gate { get; set; }

    /// <summary>Tool switch <c>--opening</c>: the Marshal's Exploit Opening. Flat (default, the tuned rule): +5 at every level against a target an ally damaged
    /// since the Marshal's last turn. Step: the original +5, +10 from level 9, same condition. Bloodied: +5/+10 against a bloodied target (review option "narrow to a bloodied target"). BloodiedFlat: both. None: no bonus.</summary>
    public enum OpeningMode { Step, Flat, Bloodied, BloodiedFlat, None }
    public static OpeningMode Opening { get; set; } = OpeningMode.Flat;

    /// <summary>Tool switch <c>--inspire</c>: the Marshal's Inspire Greatness (level 15). Default: once per round, +5/+10 on an ally's hit.
    /// Flat: +5 at every level. Fight: once per fight. FlatFight: both.</summary>
    public enum InspireMode { Default, Flat, Fight, FlatFight }
    public static InspireMode Inspire { get; set; }

    /// <summary>Tool switch <c>--onceperturn</c>: conditional damage packages apply once per turn (class-balance-review.md 1, proposal).</summary>
    public static bool OncePerTurn { get; set; }

    /// <summary>Conditional damage package (rules.md 3.4): +5, +10 from level 9.</summary>
    public static int Step(int level) => level >= 9 ? 10 : 5;

    /// <summary>The heal amount (rules.md 3.4): 5 up to level 3, 10 up to level 12, 20 from level 13.</summary>
    public static int HealAmount(int level) => level <= 3 ? 5 : level < 13 ? 10 : 20;

    private static bool IsAoe(AttackKind k) => k is AttackKind.Close or AttackKind.Area;

    // ------------------------------------------------------------------ numbers on the attack roll

    public static int Attack(in AttackContext c)
    {
        var a = c.Attacker;
        if (a.Def.Passives is null) return 0;
        int b = 0;
        if (a.Has(SpellFocus) && IsAoe(c.Attack.Kind)) b += 2;
        if (a.Has(DeadlyPrecision) && c.Target.Bloodied) b += 2;
        if (a.Has(ClearShot) && c.Attack.Kind == AttackKind.Ranged && !a.Foes().Any(f => a.Pos.DistanceTo(f.Pos) <= 1)) b += 2;
        if (a.Has(ShadowStep) && c.Attack.Kind == AttackKind.Melee && a.Pos.DistanceTo(c.Target.Pos) <= 1
            && a.Foes().Count(f => a.Pos.DistanceTo(f.Pos) <= 1) == 1) b += 2;
        return b;
    }

    // ------------------------------------------------------------------ numbers on the defense

    public static int Defense(in AttackContext c)
    {
        var t = c.Target;
        var d = c.Attack.AttackHit.Defense;
        var k = c.Attack.Kind;
        int b = 0;
        if (t.Def.Passives is not null)
        {
            if (t.Has(DuckAndWeave) && d == Model.Defense.ArmorClass && k == AttackKind.Ranged) b += 2;
            if (t.Has(ShimmeringBarrier) && d == Model.Defense.Reflex && (IsAoe(k) || (k == AttackKind.Ranged && t.Has(GreaterBarrier))))
                b += t.Has(GreaterBarrier) ? 4 : 2;
            if (t.Has(SavageResolve) && d == Model.Defense.Will && t.Bloodied) b += 2;
            if (t.Has(CommandersCalm) && d == Model.Defense.Will && IsAoe(k)) b += 2;
            // Duelist: +2 Will against attacks from enemies it has marked (Steady Stance); +2 to every defense from level 29 (Duelist's Poise)
            if (c.Attacker.IsMarkedBy(t) && (t.Has(DuelistsPoise) || (t.Has(SteadyStance) && d == Model.Defense.Will))) b += 2;
        }
        if (d == Model.Defense.Will && t.Allies().Any(m => m.Has(LeadersPresence) && m.Pos.DistanceTo(t.Pos) <= AllyRange)) b += 2;
        return b;
    }

    /// <summary>Resist to all damage while bloodied (Death Defiance).</summary>
    public static int Resist(Combatant t) => t.Has(DeathDefiance) && t.Bloodied ? 10 : 0;

    // ------------------------------------------------------------------ extra damage on a hit

    /// <summary>
    /// Extra hit damage of the attack (per hit, times the attack's hits). <paramref name="consume"/> is false when the bot only values
    /// an attack: once-per-fight and once-per-round powers are then left out and nothing is spent.
    /// </summary>
    public static int Damage(in AttackContext c, bool consume)
    {
        var (a, t) = (c.Attacker, c.Target);
        int step = Step(a.Def.Level), b = 0, once = 0;
        if (a.Def.Passives is not null)
        {
            if (a.Has(BloodiedFury) && a.Bloodied) b += step;
            if (a.Has(Opportunist) && t.Bloodied) b += step;
            if (a.Has(ExploitOpening) && Opening != OpeningMode.None
                && (Opening is OpeningMode.Bloodied or OpeningMode.BloodiedFlat ? t.Bloodied : t.HitByAllySince(a)))
                b += Opening is OpeningMode.Flat or OpeningMode.BloodiedFlat ? 5 : step;
            if (a.Has(Kindling) && t.HasOngoingFrom(a, !Gate)) b += step;
            if (a.Has(ExploitSnare) && t.HasSlowOrImmobilize(a, !Gate)) b += step;
            if (a.Has(ExploitWeakness) && t.HasStatusFrom(a, !Gate)) b += step;
            if (a.Has(Zeal) && a.Allies().Any(x => x.Bloodied && a.Pos.DistanceTo(x.Pos) <= AllyRange)) b += step;
            if (consume && a.Has(Overcharge) && a.TryUseOncePerFight(Overcharge)) once = a.Def.Level >= 20 ? 20 : 10; // one hit, whatever the attack
        }
        // Optional rule (--onceperturn): the conditional packages above apply once per turn, to the first hit only (not every target
        // of a Close or Area attack, not both hits of a multi-attack). Focus Fire's mark is a power's effect, not a passive: not limited.
        int hits = c.Attack.Hits, focus = t.FocusDamageFor(a);
        if (OncePerTurn && consume)
        {
            if (a.ConditionalTurnSeq == a.Clock.Seq) b = 0;
            else if (b > 0) a.ConditionalTurnSeq = a.Clock.Seq;
        }
        int total = (OncePerTurn ? b + focus * hits : (b + focus) * hits) + once;
        if (consume)
            foreach (var m in a.Allies())
                if (m.Has(InspireGreatness) && m.Pos.DistanceTo(a.Pos) <= AllyRange
                    && (Inspire is not (InspireMode.Fight or InspireMode.FlatFight) || m.TryUseOncePerFight(InspireGreatness))
                    && m.TryUseReaction(InspireGreatness))
                { total += Inspire is InspireMode.Flat or InspireMode.FlatFight ? 5 : Step(m.Def.Level); break; }
        return total;
    }

    /// <summary>Ongoing damage the attacker's powers add per tick (Smoldering Core).</summary>
    public static int OngoingBonus(Combatant a) => a.Has(SmolderingCore) ? 5 : 0;

    /// <summary>Perfect Parry: once per fight, one hit against you is reduced by 20 (spent on the first hit of 10 or more).</summary>
    public static int ReduceHit(Combatant t, int damage) =>
        damage >= 10 && t.Has(PerfectParry) && t.TryUseOncePerFightReaction(PerfectParry) ? Math.Max(0, damage - 20) : damage;

    // ------------------------------------------------------------------ reactions

    /// <summary>
    /// A reaction that turns a hit into a miss: +2 AC against one attack (Slip Away, Arcane Ward +4 from level 10, a Cleric's Warding
    /// Prayer for an ally, +4 with Beacon of Faith), or -2 on an attack against an ally of a Bard (Counterpoint). Spent only when it
    /// decides the attack (the hit beat the defense by less than the bonus), once per round for each reacting hero.
    /// </summary>
    public static bool TryDeflect(in AttackContext c, int margin)
    {
        var t = c.Target;
        if (c.Attack.AttackHit.Defense == Model.Defense.ArmorClass)
        {
            if (t.Has(SlipAway) && margin < 2 && t.TryUseReaction(SlipAway)) return true;
            if (t.Has(ArcaneWard) && margin < (t.Def.Level >= 10 ? 4 : 2) && t.TryUseReaction(ArcaneWard)) return true;
            foreach (var m in t.Allies())
                if (m.Has(WardingPrayer) && m.Pos.DistanceTo(t.Pos) <= AllyRange && margin < (m.Has(BeaconOfFaith) ? 4 : 2) && m.TryUseReaction(WardingPrayer))
                {
                    if (Diagnostics.Tracks(m)) Diagnostics.Add("Warding Prayer: hits turned into misses");
                    return true;
                }
        }
        if (margin < 2)
            foreach (var m in t.Allies())
                if (m.Has(Counterpoint) && m.Pos.DistanceTo(t.Pos) <= AllyRange && m.TryUseReaction(Counterpoint)) return true;
        return false;
    }

    /// <summary>Riposte: a melee attack that misses you costs the attacker 5 (10 from level 9), once per round.</summary>
    public static void OnMiss(in AttackContext c)
    {
        var t = c.Target;
        if (c.Attack.Kind == AttackKind.Melee && t.Has(Riposte) && t.TryUseReaction(Riposte))
            c.Attacker.TakeDamage(Step(t.Def.Level), t);
    }
}
