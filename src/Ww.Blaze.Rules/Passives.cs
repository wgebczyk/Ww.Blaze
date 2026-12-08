using Ww.Blaze.Content;
using static Ww.Blaze.Content.PassiveIds;

namespace Ww.Blaze.Rules;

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


    public const int AllyRange = 5;

    /// <summary>Extra value of an attack that creates the condition of the attacker's own passive, for the bot.</summary>
    public static double ComboValue(in AttackContext c)
    {
        var (a, t, atk) = (c.Attacker, c.Target, c.Attack);
        var cfg = a.Config;
        if (!cfg.ComboBot) return 0;
        // under --gate a condition made by the hero's own at-will does not count, so it is worth nothing to the passive
        if (cfg.Gate && atk.Usage == AttackUsage.AtWill) return 0;
        double v = 0, future = Step(a.Def.Level) * 0.45;
        if (a.Has(ExploitSnare) && !t.HasSlowOrImmobilize(a, true)
            && atk.Results.Any(r => r.Kind == ResultKind.Status && r.DamageKind is nameof(Status.Slowed) or nameof(Status.Immobilized))) v += future;
        if (a.Has(Kindling) && !t.HasOngoingFrom(a) && atk.Results.Any(r => r.Kind == ResultKind.OngoingDamage)) v += future;
        return v;
    }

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
            if (t.Has(DuckAndWeave) && d == Content.Defense.ArmorClass && k == AttackKind.Ranged) b += 2;
            if (t.Has(ShimmeringBarrier) && d == Content.Defense.Reflex && (IsAoe(k) || (k == AttackKind.Ranged && t.Has(GreaterBarrier))))
                b += t.Has(GreaterBarrier) ? 4 : 2;
            if (t.Has(SavageResolve) && d == Content.Defense.Will && t.Bloodied) b += 2;
            if (t.Has(CommandersCalm) && d == Content.Defense.Will && IsAoe(k)) b += 2;
            // Duelist: +2 Will against attacks from enemies it has marked (Steady Stance); +2 to every defense from level 29 (Duelist's Poise)
            if (c.Attacker.IsMarkedBy(t) && (t.Has(DuelistsPoise) || (t.Has(SteadyStance) && d == Content.Defense.Will))) b += 2;
        }
        if (d == Content.Defense.Will && t.Allies().Any(m => m.Has(LeadersPresence) && m.Pos.DistanceTo(t.Pos) <= AllyRange)) b += 2;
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
        var cfg = a.Config;
        int step = Step(a.Def.Level), b = 0, once = 0;
        if (a.Def.Passives is not null)
        {
            if (a.Has(BloodiedFury) && a.Bloodied) b += step;
            if (a.Has(Opportunist) && t.Bloodied) b += step;
            if (a.Has(ExploitOpening) && cfg.Opening != OpeningMode.None
                && (cfg.Opening is OpeningMode.Bloodied or OpeningMode.BloodiedFlat ? t.Bloodied : t.HitByAllySince(a)))
                b += cfg.Opening is OpeningMode.Flat or OpeningMode.BloodiedFlat ? 5 : step;
            if (a.Has(Kindling) && t.HasOngoingFrom(a, !cfg.Gate)) b += step;
            if (a.Has(ExploitSnare) && t.HasSlowOrImmobilize(a, !cfg.Gate)) b += step;
            if (a.Has(ExploitWeakness) && t.HasStatusFrom(a, !cfg.Gate)) b += step;
            if (a.Has(Zeal) && a.Allies().Any(x => x.Bloodied && a.Pos.DistanceTo(x.Pos) <= AllyRange)) b += step;
            if (consume && a.Has(Overcharge) && a.TryUseOncePerFight(Overcharge)) once = a.Def.Level >= 20 ? 20 : 10; // one hit, whatever the attack
        }
        // Optional rule (--onceperturn): the conditional packages above apply once per turn, to the first hit only (not every target
        // of a Close or Area attack, not both hits of a multi-attack). Focus Fire's mark is a power's effect, not a passive: not limited.
        int hits = c.Attack.Hits, focus = t.FocusDamageFor(a);
        if (cfg.OncePerTurn && consume)
        {
            if (a.ConditionalTurnSeq == a.Clock.Seq) b = 0;
            else if (b > 0) a.ConditionalTurnSeq = a.Clock.Seq;
        }
        return (cfg.OncePerTurn ? b + focus * hits : (b + focus) * hits) + once;
    }

    /// <summary>Inspire Greatness: the allies who could add their bonus to a hit now, in the order they are asked (the first one who takes it adds it, see <see cref="InspireBonus"/>).</summary>
    public static List<Reaction>? InspireReactions(in AttackContext c)
    {
        var (a, cfg) = (c.Attacker, c.Attacker.Config);
        List<Reaction>? list = null;
        foreach (var m in a.Allies())
            if (m.Has(InspireGreatness) && m.Pos.DistanceTo(a.Pos) <= AllyRange
                && (cfg.Inspire is not (InspireMode.Fight or InspireMode.FlatFight) || !m.UsedInFight(InspireGreatness))
                && m.CanReact(InspireGreatness))
                (list ??= []).Add(new Reaction(m, InspireGreatness, ReactionUse.Round));
        return list;
    }

    /// <summary>The bonus of an Inspire Greatness that was taken (in the once-per-fight modes it is also spent for the fight).</summary>
    public static int InspireBonus(Combatant m)
    {
        var cfg = m.Config;
        if (cfg.Inspire is InspireMode.Fight or InspireMode.FlatFight) m.TryUseOncePerFight(InspireGreatness);
        return cfg.Inspire is InspireMode.Flat or InspireMode.FlatFight ? 5 : Step(m.Def.Level);
    }

    /// <summary>Ongoing damage the attacker's powers add per tick (Smoldering Core).</summary>
    public static int OngoingBonus(Combatant a) => a.Has(SmolderingCore) ? 5 : 0;

    /// <summary>Perfect Parry: once per fight, one hit against you is reduced by 20 (offered on a hit of 10 or more).</summary>
    public static Reaction? ParryReaction(Combatant t, int damage) =>
        damage >= 10 && t.Has(PerfectParry) && t.CanReactOncePerFight(PerfectParry) ? new Reaction(t, PerfectParry, ReactionUse.OncePerFight) : null;

    public static int Parried(int damage) => Math.Max(0, damage - 20);

    // ------------------------------------------------------------------ reactions

    /// <summary>
    /// A reaction that turns a hit into a miss: +2 AC against one attack (Slip Away, Arcane Ward +4 from level 10, a Cleric's Warding
    /// Prayer for an ally, +4 with Beacon of Faith), or -2 on an attack against an ally of a Bard (Counterpoint). Spent only when it
    /// decides the attack (the hit beat the defense by less than the bonus), once per round for each reacting hero.
    /// </summary>
    /// <summary>The reactions that could turn this hit into a miss, in the order they are offered (the first one taken does it; null = none).</summary>
    public static List<Reaction>? DeflectReactions(in AttackContext c, int margin)
    {
        var t = c.Target;
        List<Reaction>? list = null;
        if (c.Attack.AttackHit.Defense == Content.Defense.ArmorClass)
        {
            if (t.Has(SlipAway) && margin < 2 && t.CanReact(SlipAway)) (list ??= []).Add(new Reaction(t, SlipAway, ReactionUse.Round));
            if (t.Has(ArcaneWard) && margin < (t.Def.Level >= 10 ? 4 : 2) && t.CanReact(ArcaneWard)) (list ??= []).Add(new Reaction(t, ArcaneWard, ReactionUse.Round));
            foreach (var m in t.Allies())
                if (m.Has(WardingPrayer) && m.Pos.DistanceTo(t.Pos) <= AllyRange && margin < (m.Has(BeaconOfFaith) ? 4 : 2) && m.CanReact(WardingPrayer))
                    (list ??= []).Add(new Reaction(m, WardingPrayer, ReactionUse.Round));
        }
        if (margin < 2)
            foreach (var m in t.Allies())
                if (m.Has(Counterpoint) && m.Pos.DistanceTo(t.Pos) <= AllyRange && m.CanReact(Counterpoint)) (list ??= []).Add(new Reaction(m, Counterpoint, ReactionUse.Round));
        return list;
    }

    /// <summary>A deflecting reaction was taken.</summary>
    public static void Deflected(Reaction r)
    {
        if (r.Id == WardingPrayer && Diagnostics.Tracks(r.Reactor)) Diagnostics.Add("Warding Prayer: hits turned into misses");
    }

    /// <summary>Riposte: a melee attack that misses you costs the attacker 5 (10 from level 9), once per round.</summary>
    public static Reaction? RiposteReaction(in AttackContext c) =>
        c.Attack.Kind == AttackKind.Melee && c.Target.Has(Riposte) && c.Target.CanReact(Riposte) ? new Reaction(c.Target, Riposte, ReactionUse.Round) : null;

    public static int RiposteDamage(Combatant t) => Step(t.Def.Level);
}
