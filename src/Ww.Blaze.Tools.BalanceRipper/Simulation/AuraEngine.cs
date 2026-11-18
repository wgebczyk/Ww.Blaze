using Ww.Blaze.Tools.BalanceRipper.Model;

namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

/// <summary>
/// Turns race auras (docs/blaze/races.md 3) into <see cref="Modifier"/>s. Before every turn every combatant's modifiers are
/// rebuilt from the current positions: each living aura bearer gives its effect to everyone on its side of the aura
/// (ally aura: the bearer and living heroes in range; enemy aura: living enemies in range). The same aura from two bearers
/// does not stack (the first bearer in list order counts). All values are first proposals, tunable here.
/// </summary>
public static class AuraEngine
{
    /// <summary>Switch for experiments: false = auras are carried but have no effect (race = speed only).</summary>
    public static bool Enabled { get; set; } = true;

    /// <summary>Experiment switch: false = auras give no modifiers, but the bot still keeps its formation (measures the cost of formation alone).</summary>
    public static bool EffectsEnabled { get; set; } = true;

    /// <summary>
    /// Formation: how much the bot dislikes standing outside an ally aura (score per square beyond the radius, same units as the
    /// expected damage of an attack). The same aura does not stack, so for each distinct ally aura among the living heroes a hero
    /// only needs to be inside the radius of the nearest bearer (a bearer is inside its own). 0 = the bot ignores auras when moving.
    /// </summary>
    public static double FormationWeight { get; set; } = 3;

    public static double FormationPenalty(Combatant self, Pos dest, IReadOnlyList<Combatant> all)
    {
        if (!Enabled || FormationWeight <= 0 || !self.IsHero) return 0;
        var outside = new Dictionary<string, int>(); // aura name -> squares beyond the radius of the nearest bearer
        foreach (var other in all)
        {
            if (!other.Alive || !other.IsHero || other.Def.Aura is not { Side: AuraSide.Ally } aura || Effect(aura.Name, other) is null) continue;
            int beyond = other == self ? 0 : Math.Max(0, dest.DistanceTo(other.Pos) - Radius(other.Def.Level));
            outside[aura.Name] = outside.TryGetValue(aura.Name, out var best) ? Math.Min(best, beyond) : beyond;
        }
        return FormationWeight * outside.Values.Sum();
    }

    /// <summary>Aura radius in squares by level. Tuned: one more than the first proposal of races.md 3.1 (2/3/4/5), which cut the formation cost of ally auras from about 7 to 2 win points.</summary>
    public static int Radius(int level) => RadiusBonus + level switch { <= 3 => 3, <= 9 => 4, <= 19 => 5, _ => 6 };

    /// <summary>Experiment: added to every aura radius.</summary>
    public static int RadiusBonus { get; set; }

    public static void Refresh(IReadOnlyList<Combatant> all)
    {
        foreach (var c in all) c.ClearModifiers();
        if (!Enabled || !EffectsEnabled) return;

        var given = new HashSet<(Combatant Target, string Aura)>();
        foreach (var bearer in all)
        {
            if (!bearer.Alive || bearer.Def.Aura is not { } aura) continue;
            int radius = Radius(bearer.Def.Level);
            foreach (var target in all)
            {
                if (!target.Alive) continue;
                bool onSide = aura.Side == AuraSide.Ally ? target.IsHero == bearer.IsHero : target.IsHero != bearer.IsHero;
                if (!onSide || bearer.Pos.DistanceTo(target.Pos) > radius) continue;
                if (Effect(aura.Name, bearer) is not { } modifier || !given.Add((target, aura.Name))) continue;
                target.AddModifier(modifier);
                if (EnemyRuneOnce && EnemyRune is { } rune && Statuses.Enabled && aura.Side == AuraSide.Enemy && target.TryUseAuraRune(bearer))
                    target.ApplyStatus(rune, bearer);
            }
        }
    }

    /// <summary>Experiment: aura value overrides by name without spaces (e.g. "thornbark" = 3), the magnitude of the effect at every level.
    /// Values: Rally, Provoke, Keen Aim, Moonlit Veil, Trickery 3; Befuddling Haze, Dread Presence, Scales 1; Stout 1; Grind 1; Verdant Calm 3 (levels 1-8), 5 (9+); Thornbark 2 (levels 1-3), 1 (4-15), 4 (16+).</summary>
    public static Dictionary<string, int> Values { get; } = new();

    /// <summary>Experiment (<c>--aurarune</c>): a status rune socketed into every enemy aura (races.md 4): enemies in range have the status for as long as they
    /// stay in range (no save). Null = no rune. Only statuses without a source make sense here (not Marked, not Dominated).</summary>
    public static Status? EnemyRune { get; set; }

    /// <summary>The rule (decided 2026-11-18, races.md 4): a status rune on an enemy aura is applied once per enemy per bearer per fight, the first time
    /// the enemy is in range, with the usual save (end of its turn, d20 &gt;= 10), like a power's status. <c>--aurarunemode while</c> restores the earlier
    /// experiment: the status lasts while the enemy is in range, no save (races.md 5.3).</summary>
    public static bool EnemyRuneOnce { get; set; } = true;

    public static string Key(string aura) => aura.Replace(" ", "").ToLowerInvariant();

    /// <summary>The effect of one aura on one target; null = unknown aura.</summary>
    public static Modifier? Effect(string aura, Combatant bearer)
    {
        int L = bearer.Def.Level;
        int thorn = L <= 3 ? 2 : L < 16 ? 1 : 4; // tuned for about +3 win points at every level (level 16 and level 1-3 values not yet checked)
        int V(int standard) => Values.TryGetValue(Key(aura), out var v) ? v : standard; // an override replaces the value at every level
        var modifier = Plain(aura, bearer, L, thorn, V);
        if (modifier is not null && EnemyRune is { } rune && Statuses.Enabled && !EnemyRuneOnce && IsEnemyAura(aura)) modifier = modifier with { Statuses = [rune] };
        return modifier;
    }

    private static bool IsEnemyAura(string aura) => Model.Race.All.Any(r => r.Enemy.Name == aura);

    private static Modifier? Plain(string aura, Combatant bearer, int L, int thorn, Func<int, int> V)
    {
        return aura switch
        {
            "Rally" => new Modifier(aura) { Attack = _ => V(2) },
            "Provoke" => new Modifier(aura) { Attack = c => c.Target == bearer ? 0 : -V(2) },
            "Verdant Calm" => new Modifier(aura) { Heal = V(L < 9 ? 3 : 5), HealOnlyBloodied = true }, // 3, 5 from level 9 (races.md 3; level-progression.md 4: the step moved from 7 to 9)
            "Thornbark" => new Modifier(aura) { StartDamage = V(thorn) },
            "Keen Aim" => new Modifier(aura) { Attack = c => c.Attack.Kind is AttackKind.Ranged or AttackKind.Area ? V(3) : 0 },
            "Moonlit Veil" => new Modifier(aura) { Attack = c => c.Attack.Kind is AttackKind.Ranged or AttackKind.Area ? -V(3) : 0 },
            "Trickery" => new Modifier(aura) { Defense = c => c.Attack.AttackHit.Defense != Defense.ArmorClass ? V(3) : 0 },
            "Befuddling Haze" => new Modifier(aura) { Attack = _ => -V(1) },
            "Stout" => new Modifier(aura) { DamageReduction = V(1), ResistOngoing = V(1) },
            "Grind" => new Modifier(aura) { Speed = -V(1) },
            "Dread Presence" => new Modifier(aura) { Defense = _ => -V(1) },
            "Scales" => new Modifier(aura) { Defense = c => c.Attack.AttackHit.Defense == Defense.ArmorClass ? V(1) : 0 },
            _ => null
        };
    }
}
