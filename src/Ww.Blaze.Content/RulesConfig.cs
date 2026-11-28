namespace Ww.Blaze.Content;

/// <summary>How a Stun power is built (the two level-20 powers with a Stun, powers-and-runes.md 8.4). AsWritten: a save-ends Stun at the written hit damage; Rune: the one-turn Stunned rune price; Plain: no Stun.</summary>
public enum StunMode { AsWritten, Rune, Plain }

/// <summary>The Marshal's Exploit Opening. Flat (the tuned rule): +5 at every level against a target an ally damaged since the Marshal's last turn. Step: +5, +10 from level 9. Bloodied / BloodiedFlat: against a bloodied target. None: no bonus.</summary>
public enum OpeningMode { Step, Flat, Bloodied, BloodiedFlat, None }

/// <summary>The Marshal's Inspire Greatness (level 15). Default: once per round, +5/+10 on an ally's hit. Flat: +5 at every level. Fight: once per fight. FlatFight: both.</summary>
public enum InspireMode { Default, Flat, Fight, FlatFight }

/// <summary>
/// Every tunable of the rules in one object, passed into the builders and the engine (it replaces the static tool switches of the simulator; plan M2.2, problem P12).
/// A session owns one instance and never changes it while a fight runs; a server can hold many sessions with different configs in one process.
/// The defaults are the decided rules; the simulator's command line sets the experiment values (see its usage text for what each flag means).
/// </summary>
public sealed class RulesConfig
{
    // ---- hit points and gear (rules.md 5.3, 5.4)
    /// <summary>Frail and sturdy HP: flat | pct | floor | hybrid (<c>--hpmode</c>).</summary>
    public string HpMode { get; set; } = "pct";
    public double HpPercent { get; set; } = 0.15;
    public int HpFloor { get; set; } = 10;
    /// <summary>A hero cannot use gear above the tier typical for its level (<c>--nogate</c> turns it off).</summary>
    public bool LevelGateGear { get; set; } = true;
    /// <summary>Added to every armor and weapon attribute requirement (<c>--reqshift</c>).</summary>
    public int GearRequirementShift { get; set; }
    /// <summary>Weapon type per class (<c>--wprofile</c>): damage and accuracy steps and whether a shield may be carried.</summary>
    public Dictionary<string, (int Damage, int Accuracy, bool Shield)> WeaponProfiles { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    // ---- powers, statuses, passives, ally effects
    /// <summary>False: powers apply no statuses (<c>--nostatuses</c>).</summary>
    public bool StatusesEnabled { get; set; } = true;
    /// <summary>What the bot counts for a status, instead of its design price (<c>--statusvalue</c>).</summary>
    public Dictionary<Status, double> StatusOverrides { get; private set; } = new();
    /// <summary>False: heroes are built without class passives (<c>--nopassives</c>).</summary>
    public bool PassivesEnabled { get; set; } = true;
    /// <summary>False: powers give their side no buffs, heals or ally attacks (<c>--nobuffs</c>).</summary>
    public bool AllyEffectsEnabled { get; set; } = true;
    /// <summary>Bonuses of one kind from different sources add up (<c>--stackbuffs</c>); default: the highest counts.</summary>
    public bool StackBuffs { get; set; }
    /// <summary>Cap on the attack bonus from other creatures (<c>--attackcap</c>); null = no cap.</summary>
    public int? AttackCap { get; set; }
    public double HealMultiplier { get; set; } = 1;
    public double ResistMultiplier { get; set; } = 1;
    public int MassRenewalBurst { get; set; } = 4;
    public double MassRenewalScale { get; set; } = 2;
    public StunMode Stun { get; set; } = StunMode.AsWritten;
    public StunMode Warp { get; set; } = StunMode.Rune;
    /// <summary>The Sorcerer's power list experiment (<c>--ablate</c>); default = the class page.</summary>
    public string Ablate { get; set; } = "surgeongoing";

    // passive tuning experiments
    public bool ComboBot { get; set; }
    public bool Gate { get; set; }
    public OpeningMode Opening { get; set; } = OpeningMode.Flat;
    public InspireMode Inspire { get; set; }
    public bool OncePerTurn { get; set; }

    // ---- race auras (races.md)
    /// <summary>False: auras are carried but have no effect and no formation (<c>--noauras</c>).</summary>
    public bool AurasEnabled { get; set; } = true;
    /// <summary>False: auras give no modifiers but the bot keeps its formation.</summary>
    public bool AuraEffectsEnabled { get; set; } = true;
    public double FormationWeight { get; set; } = 3;
    public int AuraRadiusBonus { get; set; }
    /// <summary>Aura value overrides by name (<c>--auraval</c>).</summary>
    public Dictionary<string, int> AuraValues { get; private set; } = new();
    public Status? EnemyRune { get; set; }
    public bool EnemyRuneOnce { get; set; } = true;

    // ---- the field
    /// <summary>Side of the square field in squares (<c>--mapsize</c>); decision D6: 16.</summary>
    public int MapSize { get; set; } = 16;
    public double MapDensity { get; set; } = 1;
    /// <summary>False: the empty field without obstacles and line of sight (<c>--map empty</c>).</summary>
    public bool Obstacles { get; set; } = true;

    // ---- engagement (decided 2026-11-22, rules.md 2.0): a creature next to an enemy can only move 1 square, and a move onto a square next to an enemy ends there; power shifts are free
    /// <summary>Who holds enemies in place: none (the rule today) | all (every creature) | melee (creatures whose basic attack is melee) | a list of class ids (<c>--engage</c>); decided: all.</summary>
    public string Engage { get; set; } = "all";
    /// <summary>True: monsters hold heroes too (decided); false: only heroes hold monsters (<c>--engageheroes</c>).</summary>
    public bool EngageHeroes { get; set; } = true;
    /// <summary>True: walking onto a square next to a holding enemy ends the move (<c>--engagestop</c>; rooms map only).</summary>
    public bool EngageStop { get; set; } = true;
    /// <summary>Attack roll penalty for a Ranged or Area attack made next to an enemy that holds (<c>--engagepenalty</c>); 0 = none. With <c>Engage</c> none every adjacent enemy counts.</summary>
    public int EngagePenalty { get; set; } = 4;   // decided 2026-11-27 (roadmap step 9): -4; a -2 test showed no effect, -4 is not measured yet

    // ---- critical hits and flanking (decided 2026-11-28); not measured yet
    /// <summary>What a natural 20 does to the hit's damage (<c>--crit</c>): 2 = doubled (decided); 1 = nothing (the earlier rule). Ongoing damage and statuses are not changed.</summary>
    public int CritMultiplier { get; set; } = 2;
    /// <summary>Attack roll bonus of a Melee attack made next to its target while an ally of the attacker stands on the opposite side of the target (<c>--flank</c>); 0 = none.</summary>
    public int FlankBonus { get; set; } = 2;

    // ---- scaled movement and range (roadmap step 10); the defaults are decided (2026-11-28) but not measured yet
    /// <summary>Added to every creature's speed (<c>--speedshift</c>, for example -1 for 5 squares); a creature keeps its speed adjustments and is never below 0.</summary>
    public int SpeedShift { get; set; } = -1;   // decided 2026-11-28: one square slower; not measured yet (roadmap step 10b)
    /// <summary>Multiplier on the range of Ranged attacks and the placing distance of Area attacks (<c>--rangescale</c>, for example 0.7 turns 10 into 7); at least 1 square. Close attacks and reach are unchanged.</summary>
    public double RangeScale { get; set; } = 0.7;   // decided 2026-11-28: ranges x0.7 (10 becomes 7); not measured yet (roadmap step 10b)
    /// <summary>What a diagonal step costs more than a straight one (<c>--diagonalextra</c>; 0 = the same, 1 = a diagonal costs 2, the default). Whole numbers only, so 1.5 is not possible. Applies to walking, shifts and the bot's walking distances; ranges and reach stay Chebyshev.</summary>
    public int DiagonalExtra { get; set; } = 1;   // decided 2026-11-28: a diagonal step costs 2; not measured yet (roadmap step 10b)
    /// <summary>How often the surcharge is paid: every <c>DiagonalEvery</c>-th diagonal step of a turn (<c>--diagonalevery</c>; 1 = every diagonal, 2 = every second one, the default).</summary>
    public int DiagonalEvery { get; set; } = 2;

    // ---- targeting
    /// <summary>True: an enemy of the attacker standing on the line to a single target (or to the centre of an Area attack) blocks it; allies never do. False: only walls block (<c>--noscreen</c>).</summary>
    public bool EnemiesScreen { get; set; } = true;

    // ---- the fight
    /// <summary>A creature has one reaction per round in all (decided 2026-11-20).</summary>
    public bool OneReactionPerRound { get; set; } = true;
    public bool PreferPowers { get; set; }
    public bool SmartHeals { get; set; }
    /// <summary>A hero spends a pool surge during a fight: off | minor | standard (decided 2026-11-20: standard).</summary>
    public string WindMode { get; set; } = "standard";
    public double WindThreshold { get; set; } = 0.35;
    public double WindFraction { get; set; } = 0.25;
    public bool WindRevive { get; set; }
    public int WindReviveRange { get; set; } = 1;

    /// <summary>A copy that can be changed without touching this one (the dictionaries are copied too).</summary>
    public RulesConfig Clone()
    {
        var c = (RulesConfig)MemberwiseClone();
        c.WeaponProfiles = new(WeaponProfiles, StringComparer.OrdinalIgnoreCase);
        c.StatusOverrides = new(StatusOverrides);
        c.AuraValues = new(AuraValues);
        return c;
    }

    /// <summary>A changed copy: <c>rules.With(c => c.AurasEnabled = false)</c>.</summary>
    public RulesConfig With(Action<RulesConfig> change)
    {
        var c = Clone();
        change(c);
        return c;
    }
}
