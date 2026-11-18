using Ww.Blaze.Tools.BalanceRipper.Model;

namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

/// <summary>Builds parties (from <see cref="GenericHero"/>) and dungeon levels (from <see cref="GenericCreature"/>).</summary>
public static class DungeonFactory
{
    // room difficulty: share of rooms 3 : 2 : 1, enemy count = factor x party size level-typical creatures (randomly rounded).
    // Single fights (--probe) show that equal-cost fights are lost by the party and that cost is not additive
    // (L10, party of 4: 2 monsters cost 29% of party HP, 3 monsters 80%), so rooms stay at 1-2 monsters for 4 heroes.
    private const double EasyFactor = 0.25, NormalFactor = 0.4, HardFactor = 0.5;

    public static HeroArchetype Archetype(string name) => name.Trim().ToLowerInvariant() switch
    {
        "fighter" => HeroArchetype.Fighter,
        "mage" => HeroArchetype.Mage,
        "rogue" => HeroArchetype.Rogue,
        var n => HeroClasses.All.FirstOrDefault(c => c.Name == n)
                 ?? throw new ArgumentException($"Unknown class '{name}' (fighter, mage, rogue, {string.Join(", ", HeroClasses.All.Select(c => c.Name))}).")
    };

    public static List<HeroBuild> Party(int level, IEnumerable<string> classes, Distribution dist)
    {
        var party = new List<HeroBuild>();
        foreach (var entry in classes)
        {
            // "fighter" or "fighter:dwarf" or "fighter:dwarf:enemy" (class, race, aura side; default ally)
            var parts = entry.Split(':', StringSplitOptions.TrimEntries);
            var hero = GenericHero.AtLevel(level).As(Archetype(parts[0]));
            if (parts.Length > 1)
                hero = hero.Race(Race.Parse(parts[1]), parts.Length > 2 ? Enum.Parse<AuraSide>(parts[2], ignoreCase: true) : AuraSide.Ally);
            hero = dist switch
            {
                Distribution.StackedPrimary => hero.StackedPrimary(),
                Distribution.StackedPair => hero.StackedPair(),
                _ => hero.Balanced()
            };
            party.Add(hero.DefaultPowers().Build());
        }
        return party;
    }

    public static DungeonLevel Level(DungeonConfig cfg, int partySize, Random rng)
    {
        var rooms = new List<Room>();
        for (int r = 0; r < cfg.Rooms; r++)
        {
            int d = rng.Next(6);
            double v = (d < 3 ? EasyFactor : d < 5 ? NormalFactor : HardFactor) * partySize * cfg.RoomScale;
            int count = Math.Max(1, (int)v + (rng.NextDouble() < v - (int)v ? 1 : 0));
            var enemies = new List<CreatureDefinition>();
            for (int i = 0; i < count; i++) enemies.Add(Monster(cfg.Level, Templates(cfg.Mix)[rng.Next(Templates(cfg.Mix).Length)]));
            rooms.Add(new Room(enemies));
        }
        return new DungeonLevel(rooms, Boss(cfg, partySize));
    }

    /// <summary>Monster templates by mix: "all" (default, brute, archer, Reflex spitter and caster), "ac" (attacks against AC only),
    /// "save" (Close and Area attacks against Reflex, Fortitude and Will).</summary>
    public static int[] Templates(string mix) => mix.ToLowerInvariant() switch
    {
        "all" => [0, 1, 2, 3],
        "ac" => [0, 1],
        "save" => [2, 3, 4, 5],
        "fort" => [4],
        "will" => [5],
        "areafort" => [6],
        "areareflex" => [7],
        "areawill" => [5],
        _ => throw new ArgumentException($"Unknown mix '{mix}' (all, ac, save, fort, will, areafort, areareflex, areawill).")
    };

    public static CreatureDefinition Monster(int level, int template) => template switch
    {
        4 => GenericCreature.AtLevel(level).Named($"Fort-spitter L{level}").Basic()
                .Attack(AttackKind.Close, a => a.Blast(3).Versus(Defense.Fortitude).WithOngoing()).Build(),
        5 => GenericCreature.AtLevel(level).Named($"Will-caster L{level}").Basic(AttackKind.Ranged)
                .Attack(AttackKind.Area, a => a.Area(radius: 1, within: 10).Versus(Defense.Will)).Build(),
        6 => GenericCreature.AtLevel(level).Named($"Fort-caster L{level}").Basic(AttackKind.Ranged)
                .Attack(AttackKind.Area, a => a.Area(radius: 1, within: 10).Versus(Defense.Fortitude)).Build(),
        7 => GenericCreature.AtLevel(level).Named($"Reflex-caster L{level}").Basic(AttackKind.Ranged)
                .Attack(AttackKind.Area, a => a.Area(radius: 1, within: 10).Versus(Defense.Reflex)).Build(),
        0 => GenericCreature.AtLevel(level).Named($"Brute L{level}").Basic().Build(),
        1 => GenericCreature.AtLevel(level).Named($"Archer L{level}").Basic(AttackKind.Ranged).Build(),
        2 => GenericCreature.AtLevel(level).Named($"Spitter L{level}").Basic()
                .Attack(AttackKind.Close, a => a.Blast(3).WithOngoing()).Build(),
        _ => GenericCreature.AtLevel(level).Named($"Caster L{level}").Basic(AttackKind.Ranged)
                .Attack(AttackKind.Area, a => a.Area(radius: 1, within: 10)).Build()
    };

    /// <summary>A champion three levels up with double HP (+3 cost), plus minions up to the boss budget.</summary>
    private static Room Boss(DungeonConfig cfg, int partySize)
    {
        int bossLevel = Math.Min(Baseline.MaxLevel, cfg.Level + 3);
        var boss = GenericCreature.AtLevel(bossLevel).Named($"Boss L{bossLevel}").Basic()
            .Attack(AttackKind.Close, a => { if (cfg.BossBurstAtWill) a.Burst(2).AtWill().WithOngoing(); else a.Burst(2).WithOngoing(); }).Build();
        boss = boss with { HitPoints = (int)Math.Round(boss.HitPoints * cfg.BossHpFactor), Cost = boss.Cost + 3, Actions = cfg.BossActions, SaveAtStart = cfg.BossSaveAtStart, ImmuneDominated = cfg.BossImmuneDominated };

        double budget = cfg.BossBudgetFactor * partySize * Baseline.Cost(cfg.Level);
        int minions = Math.Max(0, (int)Math.Round((budget - boss.Cost) / Baseline.Cost(cfg.Level), MidpointRounding.AwayFromZero));
        var enemies = new List<CreatureDefinition> { boss };
        var templates = Templates(cfg.Mix);
        for (int i = 0; i < minions; i++) enemies.Add(Monster(cfg.Level, templates[i % templates.Length]));
        return new Room(enemies);
    }
}
