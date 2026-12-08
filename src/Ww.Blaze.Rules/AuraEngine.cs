using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>
/// Turns race auras (docs/blaze/races.md 3) into <see cref="Modifier"/>s. Before every turn every combatant's modifiers are
/// rebuilt from the current positions: each living aura bearer gives its effect to everyone on its side of the aura
/// (ally aura: the bearer and living heroes in range; enemy aura: living enemies in range). The same aura from two bearers
/// does not stack (the first bearer in list order counts). All values are first proposals, tunable here.
/// </summary>
public static class AuraEngine
{

    public static double FormationPenalty(Combatant self, Pos dest, IReadOnlyList<Combatant> all)
    {
        var cfg = self.Config;
        if (!cfg.AurasEnabled || cfg.FormationWeight <= 0 || !self.IsHero) return 0;
        var outside = new Dictionary<string, int>(); // aura name -> squares beyond the radius of the nearest bearer
        foreach (var other in all)
        {
            if (!other.Alive || !other.IsHero || other.Def.Aura is not { Side: AuraSide.Ally } aura || Effect(aura.Name, other) is null) continue;
            int beyond = other == self ? 0 : Math.Max(0, dest.DistanceTo(other.Pos) - Radius(cfg, other.Def.Level));
            outside[aura.Name] = outside.TryGetValue(aura.Name, out var best) ? Math.Min(best, beyond) : beyond;
        }
        return cfg.FormationWeight * outside.Values.Sum();
    }

    /// <summary>Aura radius in squares by level. Tuned: one more than the first proposal of races.md 3.1 (2/3/4/5), which cut the formation cost of ally auras from about 7 to 2 win points.</summary>
    public static int Radius(RulesConfig cfg, int level) => cfg.AuraRadiusBonus + level switch { <= 3 => 3, <= 9 => 4, <= 19 => 5, _ => 6 };

    public static void Refresh(IReadOnlyList<Combatant> all)
    {
        foreach (var c in all) c.ClearModifiers();
        if (all.Count == 0) return;
        var cfg = all[0].Config;
        if (!cfg.AurasEnabled || !cfg.AuraEffectsEnabled) return;

        var given = new HashSet<(Combatant Target, string Aura)>();
        foreach (var bearer in all)
        {
            if (!bearer.Alive || bearer.Def.Aura is not { } aura) continue;
            int radius = Radius(cfg, bearer.Def.Level);
            foreach (var target in all)
            {
                if (!target.Alive) continue;
                bool onSide = aura.Side == AuraSide.Ally ? target.IsHero == bearer.IsHero : target.IsHero != bearer.IsHero;
                if (!onSide || bearer.Pos.DistanceTo(target.Pos) > radius) continue;
                if (Effect(aura.Name, bearer) is not { } modifier || !given.Add((target, aura.Name))) continue;
                target.AddModifier(modifier with { Bearer = bearer.Index, Aura = aura.Name });
                if (cfg.EnemyRuneOnce && cfg.EnemyRune is { } rune && cfg.StatusesEnabled && aura.Side == AuraSide.Enemy && target.TryUseAuraRune(bearer))
                    target.ApplyStatus(rune, bearer);
            }
        }
    }

    public static string Key(string aura) => aura.Replace(" ", "").ToLowerInvariant();

    /// <summary>The effect of one aura on one target; null = unknown aura.</summary>
    public static Modifier? Effect(string aura, Combatant bearer)
    {
        int L = bearer.Def.Level;
        int thorn = L <= 3 ? 2 : L < 16 ? 1 : 4; // tuned for about +3 win points at every level (level 16 and level 1-3 values not yet checked)
        var cfg = bearer.Config;
        int V(int standard) => cfg.AuraValues.TryGetValue(Key(aura), out var v) ? v : standard; // an override replaces the value at every level
        var modifier = Plain(aura, bearer, L, thorn, V);
        if (modifier is not null && cfg.EnemyRune is { } rune && cfg.StatusesEnabled && !cfg.EnemyRuneOnce && IsEnemyAura(aura)) modifier = modifier with { Statuses = [rune] };
        return modifier;
    }

    private static bool IsEnemyAura(string aura) => Race.All.Any(r => r.Enemy.Name == aura);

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
