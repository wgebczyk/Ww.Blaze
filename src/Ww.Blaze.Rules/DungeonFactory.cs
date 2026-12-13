using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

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

    public static List<HeroBuild> Party(RulesConfig rules, int level, IEnumerable<string> classes, Distribution dist)
    {
        var party = new List<HeroBuild>();
        foreach (var entry in classes)
        {
            var parsed = HeroEntry.Parse(entry);
            var hero = GenericHero.AtLevel(level, rules).As(Archetype(parsed.Class));
            if (parsed.Race is { } race) hero = hero.Race(Race.Parse(race), parsed.Aura);
            // the attributes of a created hero (M5.2) while they fit the level, and its name
            var custom = parsed.Attributes is { } written ? TryAttributes(written, level) : null;
            if (parsed.Name is { } name) hero = hero.Named(name);
            hero = custom is not null ? hero.Attributes(custom.Might, custom.Agility, custom.Mind) : dist switch
            {
                Distribution.StackedPrimary => hero.StackedPrimary(),
                Distribution.StackedPair => hero.StackedPair(),
                _ => hero.Balanced()
            };
            party.Add(hero.DefaultPowers().Build());
        }
        return party;
    }

    /// <summary>Attributes written "5-2-2" when they add up to the pool of the level and keep the floor; otherwise null (a created hero at a later level is balanced until M5.3).</summary>
    public static HeroAttributes? TryAttributes(string text, int level)
    {
        var v = text.Split('-');
        if (v.Length != 3 || !v.All(x => int.TryParse(x, out _))) return null;
        var a = new HeroAttributes(int.Parse(v[0]), int.Parse(v[1]), int.Parse(v[2]));
        int floor = Baseline.AttributeFloor(level);
        return a.Sum == Baseline.AttributePool(level) && a.Might >= floor && a.Agility >= floor && a.Mind >= floor ? a : null;
    }

    public static DungeonLevel Level(DungeonConfig cfg, int partySize, Rng rng)
    {
        var rooms = new List<Room>();
        for (int r = 0; r < cfg.Rooms; r++)
        {
            int d = rng.Next(6);
            rooms.Add(FightRoom(cfg, partySize, d < 3 ? EasyFactor : d < 5 ? NormalFactor : HardFactor, rng, r));
        }
        return new DungeonLevel(rooms, Boss(cfg, partySize));
    }

    /// <summary>The monsters of one fight room of the given kind (easy, normal or hard share of the 3 : 2 : 1 mix).</summary>
    public static Room FightRoom(DungeonConfig cfg, int partySize, RoomKind kind, Rng rng, int room = -1) => FightRoom(cfg, partySize, kind switch
    {
        RoomKind.Easy => EasyFactor,
        RoomKind.Normal => NormalFactor,
        RoomKind.Hard => HardFactor,
        _ => throw new ArgumentException($"{kind} is not a fight room.", nameof(kind))
    }, rng, room);

    /// <summary>The boss room of a level (used by the level generator).</summary>
    public static Room BossRoom(DungeonConfig cfg, int partySize) => Boss(cfg, partySize);

    private static Room FightRoom(DungeonConfig cfg, int partySize, double factor, Rng rng, int room = -1)
    {
        double v = factor * partySize * cfg.RoomScale;
        int count = Math.Max(1, (int)v + (rng.NextDouble() < v - (int)v ? 1 : 0));
        var enemies = new List<CreatureDefinition>();
        for (int i = 0; i < count; i++) enemies.Add(Scaled(Monster(cfg.Rules, cfg.Level, Templates(cfg.Mix)[rng.Next(Templates(cfg.Mix).Length)]), cfg.MonsterHpFactor, cfg.MonsterDamageFactor));
        int extra = cfg.ExtraMinions is { } plan && room >= 0 && room < plan.Length ? plan[room] : 0;
        for (int i = 0; i < extra; i++) enemies.Add(ExtraMinion(cfg));
        return new Room(enemies);
    }

    /// <summary>A weak melee-only minion: a Brute with a small share of HP, lower damage and a worse attack modifier. It walks up to the party.</summary>
    private static CreatureDefinition ExtraMinion(DungeonConfig cfg)
    {
        var m = Scaled(Monster(cfg.Rules, cfg.Level, 0), cfg.ExtraMinionHp, cfg.MonsterDamageFactor);
        return m with
        {
            Name = m.Name.Replace("Brute", "Minion"),
            Attacks = m.Attacks.Select(a => a with { AttackHit = a.AttackHit with { AttackModifier = a.AttackHit.AttackModifier + cfg.ExtraMinionAttack } }).ToList()
        };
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

    /// <summary>A minion: the same attacks with a share of the HP and cost (1 = the typical monster).</summary>
    public static CreatureDefinition Scaled(CreatureDefinition m, double f, double damage = 1.0)
    {
        if (f == 1.0 && damage == 1.0) return m;
        var attacks = damage == 1.0 ? m.Attacks : m.Attacks.Select(a => a with
        {
            Results = a.Results.Select(r => r.Kind is ResultKind.Damage or ResultKind.OngoingDamage ? r with { Value = Math.Max(1, (int)Math.Round(r.Value * damage, MidpointRounding.AwayFromZero)) } : r).ToList()
        }).ToList();
        return m with { HitPoints = Math.Max(1, (int)Math.Round(m.HitPoints * f)), Cost = Math.Max(1, (int)Math.Round(m.Cost * f)), Attacks = attacks };
    }

    /// <summary>The creature's name (M5.7): the dungeon's name for the role from names.md plus " L{level}" (clients strip the level); the generic role word where the level has no dungeon name.</summary>
    private static string MonsterName(int level, int template, string generic)
    {
        try { if (ContentNames.Monsters.TryGetValue(ContentIds.MonsterId(level, template), out var n)) return $"{n} L{level}"; }
        catch (ArgumentOutOfRangeException) { }
        return $"{generic} L{level}";
    }

    /// <summary>The boss of the dungeon level (names.md); the last level of a dungeon has the final boss. Generic outside levels 1 to 30.</summary>
    private static string BossName(DungeonConfig cfg, int bossLevel)
    {
        try { if (ContentNames.Bosses.TryGetValue(ContentIds.BossId(cfg.Level, ContentIds.HasFinalBoss(cfg.Level)), out var b)) return $"{b.Name} L{bossLevel}"; }
        catch (ArgumentOutOfRangeException) { }
        return $"Boss L{bossLevel}";
    }

    private static string MonsterRace(int level)
    {
        try { return ContentIds.DungeonOfLevel(level).Id; }
        catch (ArgumentOutOfRangeException) { return "generic"; }
    }

    private static string MonsterClass(int template) =>
        template >= 0 && template < ContentIds.MonsterRoles.Count ? ContentIds.MonsterRoles[template] : "caster";

    public static CreatureDefinition Monster(RulesConfig rules, int level, int template) => (template switch
    {
        4 => GenericCreature.AtLevel(level, rules).Named(MonsterName(level, 4, "Fort-spitter")).Profile(Defense.Fortitude, Defense.Will).Basic()
                .Attack(AttackKind.Close, a => a.Blast(3).Versus(Defense.Fortitude).WithOngoing()).Build(),
        5 => GenericCreature.AtLevel(level, rules).Named(MonsterName(level, 5, "Will-caster")).Profile(Defense.Will, Defense.Reflex).Basic(AttackKind.Ranged)
                .Attack(AttackKind.Area, a => a.Area(radius: 1, within: 10).Versus(Defense.Will)).Build(),
        6 => GenericCreature.AtLevel(level, rules).Named(MonsterName(level, 6, "Fort-caster")).Profile(Defense.Fortitude, Defense.Reflex).Basic(AttackKind.Ranged)
                .Attack(AttackKind.Area, a => a.Area(radius: 1, within: 10).Versus(Defense.Fortitude)).Build(),
        7 => GenericCreature.AtLevel(level, rules).Named(MonsterName(level, 7, "Reflex-caster")).Profile(Defense.Reflex, Defense.Fortitude).Basic(AttackKind.Ranged)
                .Attack(AttackKind.Area, a => a.Area(radius: 1, within: 10).Versus(Defense.Reflex)).Build(),
        0 => GenericCreature.AtLevel(level, rules).Named(MonsterName(level, 0, "Brute")).Profile(Defense.ArmorClass, Defense.Reflex).Basic().Build(),
        1 => GenericCreature.AtLevel(level, rules).Named(MonsterName(level, 1, "Archer")).Profile(Defense.Reflex, Defense.ArmorClass).Basic(AttackKind.Ranged).Build(),
        2 => GenericCreature.AtLevel(level, rules).Named(MonsterName(level, 2, "Spitter")).Profile(Defense.Fortitude, Defense.Will).Basic()
                .Attack(AttackKind.Close, a => a.Blast(3).WithOngoing()).Build(),
        _ => GenericCreature.AtLevel(level, rules).Named(MonsterName(level, 3, "Caster")).Profile(Defense.Will, Defense.Fortitude).Basic(AttackKind.Ranged)
                .Attack(AttackKind.Area, a => a.Area(radius: 1, within: 10)).Build()
    }) with { ClassId = MonsterClass(template), RaceId = MonsterRace(level) };

    /// <summary>The boss keeps the attack bonus, defenses and HP of its level but hits for the damage tier (and the ongoing value) of the party level.</summary>
    public static CreatureDefinition PartyDamage(CreatureDefinition boss, int partyLevel)
    {
        double hit = Baseline.BasicDamage(partyLevel) / (double)Baseline.BasicDamage(boss.Level);
        int ongoing = Baseline.OngoingDamage(partyLevel);
        var attacks = boss.Attacks.Select(a => a with
        {
            Results = a.Results.Select(r => r.Kind switch
            {
                ResultKind.Damage => r with { Value = (int)Math.Round(r.Value * hit, MidpointRounding.AwayFromZero) },
                ResultKind.OngoingDamage => r with { Value = ongoing },
                _ => r
            }).ToList()
        }).ToList();
        return boss with { Attacks = attacks };
    }

    /// <summary>A champion three levels up with double HP (+3 cost), plus minions up to the boss budget.</summary>
    private static Room Boss(DungeonConfig cfg, int partySize)
    {
        int bossLevel = Math.Clamp(cfg.Level + (cfg.BossLevelOffset >= 0 ? cfg.BossLevelOffset : Baseline.BossLevelOffset(cfg.Level)), Baseline.MinLevel, Baseline.MaxCreatureLevel);
        var boss = GenericCreature.AtLevel(bossLevel, cfg.Rules).Named(BossName(cfg, bossLevel)).Basic()
            .Attack(AttackKind.Close, a => { if (cfg.BossBurstAtWill) a.Burst(2).AtWill().WithOngoing(); else a.Burst(2).WithOngoing(); }).Build();
        boss = boss with { HitPoints = Math.Max(1, (int)Math.Round(boss.HitPoints * cfg.BossHpFactor * cfg.BossRoomHpFactor * (cfg.BossLevelOffset < 0 ? Baseline.BossHpStep(cfg.Level) : 1.0))), Cost = boss.Cost + 3, Actions = cfg.BossActions, SaveAtStart = cfg.BossSaveAtStart, ImmuneDominated = cfg.BossImmuneDominated, ClassId = cfg.FinalBoss ? "final-boss" : "boss", RaceId = MonsterRace(cfg.Level) };

        if (cfg.FinalBoss)
        {
            var second = GenericCreature.AtLevel(bossLevel, cfg.Rules).Basic().Attack(AttackKind.Area, a => a.Area(radius: 2, within: 10)).Build().Attacks[1];
            boss = boss with { HitPoints = (int)Math.Round(boss.HitPoints * (cfg.FinalBossHpFactor > 0 ? cfg.FinalBossHpFactor : Baseline.FinalBossHpFactor(cfg.Level))), Cost = boss.Cost + 5, ImmuneStunned = true, Attacks = boss.Attacks.Append(second).ToList() };
        }
        if (cfg.BossPartyDamage) boss = PartyDamage(boss, cfg.Level);
        if (cfg.MonsterDamageFactor != 1.0) boss = Scaled(boss, 1.0, cfg.MonsterDamageFactor);

        double budget = cfg.BossBudgetFactor * partySize * Baseline.Cost(cfg.Level);
        int minions = Math.Max(0, (int)Math.Round((budget - boss.Cost) / Baseline.Cost(cfg.Level), MidpointRounding.AwayFromZero));
        var enemies = new List<CreatureDefinition> { boss };
        var templates = Templates(cfg.Mix);
        for (int i = 0; i < minions; i++) enemies.Add(Scaled(Monster(cfg.Rules, cfg.Level, templates[i % templates.Length]), cfg.MonsterHpFactor, cfg.MonsterDamageFactor));
        return new Room(enemies);
    }
}
