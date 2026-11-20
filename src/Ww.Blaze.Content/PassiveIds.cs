namespace Ww.Blaze.Content;

/// <summary>Stable ids of the class passives (docs/blaze/classes/*.md section 4). The rules that evaluate them are in <c>Ww.Blaze.Rules.Passives</c>.</summary>
public static class PassiveIds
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
}
