using System.Collections.Immutable;
using Ww.Blaze.Content;
using P = Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;
using Attribute = Ww.Blaze.Content.Attribute;

namespace Ww.Blaze.Server;

/// <summary>
/// The hero sheet and the rune commands (plan M4.5) for a campaign: it fills in the heroes' loadouts and the stash when they are first needed, turns the rules' sheet into the wire form, and runs the socket,
/// unsocket, move and break commands. Pure functions over <see cref="R.CampaignState"/>; the session saves what they return.
/// </summary>
public static class Armory
{
    /// <summary>The level the party is at for prices and places: the next level to play (30 at the end).</summary>
    public static int PartyLevel(R.CampaignState c) => Math.Min(R.CampaignState.LastLevel, Math.Max(1, c.NextLevel));

    public static string ClassOf(PartySpec party, int hero) => party.Classes[hero].Split(':')[0];

    private static (Race? Race, AuraSide Side) RaceOf(PartySpec party, int hero)
    {
        var parts = party.Classes[hero].Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return (null, AuraSide.Ally);
        return (Race.Parse(parts[1]), parts.Length > 2 ? Enum.Parse<AuraSide>(parts[2], ignoreCase: true) : AuraSide.Ally);
    }

    /// <summary>The campaign with a loadout for each hero at his own level, and a stash. Runes and upgrade picks of an existing loadout are kept.</summary>
    public static R.CampaignState Ensure(R.CampaignState c, PartySpec party)
    {
        int[] levels = c.HeroLevels();
        var loadouts = c.Loadouts;
        bool fresh = loadouts is null || loadouts.Count != party.Classes.Length;
        var list = new List<R.Loadout>();
        for (int i = 0; i < party.Classes.Length; i++)
        {
            string cls = ClassOf(party, i);
            // a hero who joined later (M5.4) gets a fresh loadout; the others keep theirs
            bool has = loadouts is not null && i < loadouts.Count;
            int level = i < levels.Length ? levels[i] : PartyLevel(c);
            list.Add(!has ? Fresh(party, i, cls, level)
                : loadouts![i].Level == level ? loadouts[i]
                : loadouts[i].Level < level ? R.HeroKits.Advance(loadouts[i], level)
                : R.HeroKits.ForLevel(loadouts[i], level));   // only a save from before hero levels is above its hero
        }
        if (!fresh && list.Zip(loadouts!, (a, b) => ReferenceEquals(a, b)).All(x => x) && c.Stash is not null) return c;
        return c with { Loadouts = [.. list], Stash = c.Stash ?? R.Stash.Empty };
    }

    /// <summary>A hero's first loadout: the default gear, and the attributes the hero was created with when the party entry carries them for this level (M5.2).</summary>
    private static R.Loadout Fresh(PartySpec party, int hero, string cls, int level)
    {
        var l = R.HeroKits.Default(cls, level);
        var parts = party.Classes[hero].Split(':', StringSplitOptions.TrimEntries);
        return parts.Length > 3 && R.DungeonFactory.TryAttributes(parts[3], level) is { } a ? l with { Attributes = a } : l;
    }

    // ------------------------------------------------------------------ socket ids

    public static string TargetId(R.SocketTarget t) => t.Kind switch
    {
        R.SocketKind.Armor => "armor:" + t.Slot.ToString()!.ToLowerInvariant(),
        R.SocketKind.Weapon => "weapon",
        _ => "power:" + t.PowerId,
    };

    public static bool TryTarget(string? id, out R.SocketTarget target)
    {
        target = default;
        if (id is null) return false;
        if (id == "weapon") { target = R.SocketTarget.OnWeapon(); return true; }
        if (id.StartsWith("power:", StringComparison.Ordinal) && id.Length > 6) { target = R.SocketTarget.OnPower(id[6..]); return true; }
        if (id.StartsWith("armor:", StringComparison.Ordinal) && Enum.TryParse<R.ArmorSlot>(id[6..], ignoreCase: true, out var slot)) { target = R.SocketTarget.OnArmor(slot); return true; }
        return false;
    }

    // ------------------------------------------------------------------ the sheet

    /// <summary>A campaign hero's legal actions carry what each power holds: its sockets and the runes in them (the fight shows them; the numbers already include them).</summary>
    public static P.ServerMessage WithRunes(P.ServerMessage reply, R.CampaignState? c, PartySpec? party)
    {
        if (reply is not P.LegalActionsReply legal || c?.Loadouts is not { } loads || party is null || legal.Actor < 0 || legal.Actor >= loads.Count || legal.Actor >= party.Classes.Length) return reply;
        var l = loads[legal.Actor];
        var ctx = R.HeroContext.For(ClassOf(party, legal.Actor), l.Level);
        var powers = legal.Powers.Select(p =>
        {
            if (p.PowerId is not { } id || ctx.Power(id) is not { } info) return p;
            return p with { Sockets = R.Sockets.Capacity(l, info), Runes = l.PowerRunesOf(id).Select(Rune).ToArray() };
        }).ToArray();
        return legal with { Powers = powers };
    }

    /// <summary>Everything a power does, in words (runes included: the hero is built with them).</summary>
    private static string EffectOf(CreatureDefinition hero, string powerId) =>
        hero.Attacks.FirstOrDefault(a => a.PowerId == powerId) is { } a ? AttackText.Effect(a) : "";

    private static P.RuneDto Rune(R.Rune r) => new(r.Serial, r.Def, r.Definition.Name, r.Definition.Category.ToString().ToLowerInvariant(), r.Tier, R.Runes.Describe(r), R.Runes.ForgePrice(r), R.Runes.BreakRefund(r));

    private static P.SheetNumberDto Number(R.SheetNumber n) => new(n.Name, n.Total, n.Parts.Select(p => new P.PartDto(p.Source, p.Value)).ToArray());

    /// <summary>Why the rune does not go into the socket, in words; a taken category names the rune that fills it.</summary>
    private static string Why(R.Loadout l, R.Rune rune, R.SocketTarget target, R.SocketRefusal why)
    {
        if (why == R.SocketRefusal.CategoryTaken)
        {
            var held = target.Kind == R.SocketKind.Power ? l.PowerRunesOf(target.PowerId!) : l.ArmorRunes.Values;
            if (held.FirstOrDefault(h => h.Definition.Category == rune.Definition.Category) is { } other)
                return $"{other.Definition.Name} already fills {rune.Definition.Category}";
        }
        return R.Sockets.Reason(why);
    }

    public static P.HeroSheetDto Sheet(R.CampaignState c, PartySpec party, int hero, string? targetId, bool canChange, (int Hp, int MaxHp)? live, (int Level, int Gain)? run = null)
    {
        var l = c.Loadouts![hero];
        int level = l.Level;
        string cls = ClassOf(party, hero);
        var ctx = R.HeroContext.For(cls, level);
        var (race, side) = RaceOf(party, hero);
        var (defs, cfg) = DungeonSaves.Build(party, new LevelSpec(level), c.Loadouts);
        var sheet = R.HeroSheets.Compute(l, ctx);
        var worn = R.GearRules.Worn(l, ctx);

        // the socket the player is looking at: the asked one, else the first power
        R.SocketTarget target = TryTarget(targetId, out var t) ? t : ctx.Powers.Count > 0 ? R.SocketTarget.OnPower(ctx.Powers[0].Id) : R.SocketTarget.OnWeapon();
        var stash = (c.Stash ?? R.Stash.Empty).Runes.Select(r =>
        {
            var why = R.Sockets.WhyNot(l, ctx, r, target);
            return new P.StashRuneDto(Rune(r), why == R.SocketRefusal.None, why == R.SocketRefusal.None ? null : Why(l, r, target, why));
        }).ToArray();

        string Problem(string item) => string.Join(" ", sheet.Problems.Where(p => p.Item == item).Select(p => p.Detail));
        var armor = l.Armor.Select(p =>
        {
            string item = "armor " + p.Slot.ToString().ToLowerInvariant();
            bool ok = worn.Armor.Contains(p);
            return new P.ArmorPieceDto(p.Slot.ToString().ToLowerInvariant(), p.Family.ToString().ToLowerInvariant(), p.Tier, p.ArmorClass, ok, ok ? null : Problem(item), l.ArmorRunes.TryGetValue(p.Slot, out var r) ? Rune(r) : null);
        }).ToArray();
        var shield = l.Shield is { } s ? new P.ShieldDto(s.Tier, s.ArmorClass, worn.Shield is not null, worn.Shield is null ? Problem("shield") : null) : null;
        var weapon = l.Weapon is { } w ? new P.WeaponDto(w.Type.ToString(), w.Tier, w.Damage, w.Accuracy, worn.Weapon is not null, worn.Weapon is null ? Problem("weapon") : null, l.WeaponRune is { } wr ? Rune(wr) : null, w.RuneList) : null;

        var powers = sheet.Powers.Select(sp =>
        {
            var info = ctx.Power(sp.Id)!;
            var plain = sp with { };    // the numbers without runes
            int plainBonus = sp.AttackBonus - R.Runes.BonusAdjust(sp.Runes.Select(r => R.Runes.Effect(r, sp.Usage, worn.Weapon?.Tier ?? 0)));
            return new P.PowerSheetDto(sp.Id, sp.Name, sp.Kind.ToString().ToLowerInvariant(), sp.Usage.ToString().ToLowerInvariant(), info.GainedLevel, info.Tier, l.Upgrades.Count(u => u == sp.Id), sp.Sockets,
                sp.Runes.Select(Rune).ToArray(), sp.PlainHit, plainBonus, sp.HitDamage, sp.AttackBonus, EffectOf(defs[hero], sp.Id));
        }).ToArray();

        int wounds = c.Wounds[hero];
        int maxHp = R.DungeonRun.MaxHp(cfg, defs[hero].HitPoints, wounds);
        var (hp, max) = live is { } lv ? (lv.Hp, lv.MaxHp) : (maxHp, maxHp);
        var pair = Baseline_Pair(ctx.Archetype.Armor);
        int req = Baseline.ArmorRequirement(ctx.Config, Math.Max(1, R.GearRules.ArmorTierCap(ctx)));
        int? nextUpgrade = R.HeroContext.UpgradeLevels.Where(x => x > level).Select(x => (int?)x).FirstOrDefault();

        return new P.HeroSheetDto(hero, defs[hero].Name, cls, race?.Name, race?.Aura(side).Name, side == AuraSide.Ally, Math.Max(0, (race?.Speed ?? Baseline.DefaultSpeed) + ctx.Config.SpeedShift), level, hp, max, wounds,
            l.Attributes.Might, l.Attributes.Agility, l.Attributes.Mind, Baseline.AttributePool(level), pair, req,
            Number(sheet.ArmorClass), Number(sheet.Fortitude), Number(sheet.Reflex), Number(sheet.Will), Number(sheet.Resist), Number(sheet.BasicBonus), Number(sheet.BasicHit),
            armor, shield, weapon, stash, powers, TargetId(target), ctx.UpgradesEarned, l.Upgrades.Count, nextUpgrade,
            (ctx.Archetype.Passives ?? []).Where(p => p.Level <= level).Select(p => p.Id).ToArray(),
            sheet.Problems.Select(p => new P.GearProblemDto(p.Item, p.Code, p.Detail)).ToArray(), canChange, c.Essence, Progress(c, hero, l, run));
    }

    private static P.HeroXpDto Progress(R.CampaignState c, int hero, R.Loadout l, (int Level, int Gain)? run)
    {
        var h = c.HeroProgresses()[hero];
        bool top = h.Level >= R.Progression.MaxHeroLevel;
        int gain = top ? 0 : run?.Gain ?? 0;
        int dungeon = run?.Level ?? PartyLevel(c);
        var rate = R.Progression.Rate(h.Level, dungeon);
        return new P.HeroXpDto(h.Level, top ? 0 : h.Xp, top ? 0 : R.Progression.XpToNext(h.Level), gain, R.Progression.Gain(new R.HeroXp(h.Level, h.Xp), gain).Level,
            rate switch { R.XpRate.TooStrong => "strong", R.XpRate.TooWeak => "weak", _ => "full" }, rate == R.XpRate.Full ? 100 : (int)Math.Round(100 * R.Progression.GapModifier(h.Level, dungeon)),
            Math.Max(0, Baseline.AttributePool(l.Level) - l.Attributes.Sum), run is null && R.CampaignMachine.CanPlacePoints(c.Mode), Baseline.AttributeFloor(l.Level));
    }

    // ------------------------------------------------------------------ forge (M4.7)

    /// <summary>The forge's list: every rune kind with the price, refund and text of its three tiers, and what the player holds.</summary>
    public static P.ForgeDto Forge(R.CampaignState c)
    {
        var catalog = R.Runes.Catalog.Select(def => new P.ForgeItemDto(def.Id, def.Name, def.Category.ToString().ToLowerInvariant(), def.IsDefense, def.Weight, def.EncounterOnly, def.NotOnArea, def.NeedsMovement,
            Enumerable.Range(1, 3).Select(t =>
            {
                var rune = new R.Rune(0, def.Id, t);
                return new P.ForgeTierDto(t, R.Runes.ForgePrice(rune), R.Runes.BreakRefund(rune), R.Runes.Describe(rune));
            }).ToArray())).ToArray();
        return new P.ForgeDto(c.Essence, (c.Stash ?? R.Stash.Empty).Runes.Select(Rune).ToArray(), catalog);
    }

    /// <summary>Forges a rune: the price comes out of the essence, the rune goes to the stash.</summary>
    public static Change Make(R.CampaignState c, string def, int tier)
    {
        var made = R.Forge.Make(c.Stash ?? R.Stash.Empty, c.Essence, def, tier);
        return made.Ok ? new(c with { Stash = made.Stash, Essence = made.Essence }) : No(c, made.Refusal.ToString());
    }

    // ------------------------------------------------------------------ respec (M4.6)

    private static string Title(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string SaveOf(Attribute a) => a switch { Attribute.Might => "Fortitude", Attribute.Agility => "Reflex", _ => "Will" };

    /// <summary>What an attribute does for this class: its save, whether it sets an attack, and whether it belongs to the class's armor pair.</summary>
    private static string Role(R.HeroContext ctx, Attribute a)
    {
        var pair = HeroArchetype.ArmorPair(ctx.Archetype.Armor);
        string family = pair.Item1 == a || pair.Item2 == a ? $"{Title(ctx.Archetype.Armor.ToString())} pair" : "Off pair";
        bool attack = ctx.Archetype.AttackAttribute.Values.Contains(a);
        return $"{family} · {(attack ? "attack and " : "")}{SaveOf(a)}";
    }

    /// <summary>The respec of one hero asked about, nothing changed: the numbers before and after, what stops fitting, and what it costs (free when his free undo covers the moved points).</summary>
    public static P.RespecPreviewDto RespecPreview(R.CampaignState c, PartySpec party, int hero, HeroAttributes proposed)
    {
        var l = c.Loadouts![hero];
        int level = l.Level;
        var ctx = R.HeroContext.For(ClassOf(party, hero), level);
        var (heroes, _) = DungeonSaves.Build(party, new LevelSpec(level));
        var after = With(l, proposed);
        var was = R.HeroSheets.Compute(l, ctx);
        var now = R.HeroSheets.Compute(after, ctx);

        string? why = R.Respec.WhyNot(level, proposed, l.Attributes.Sum);
        int moved = R.Respec.Moved(l.Attributes, proposed);
        int undo = c.FreeUndo is { } f && hero < f.Length ? f[hero] : 0;
        bool free = moved > 0 ? undo >= moved : proposed.Sum > l.Attributes.Sum;
        double price = moved == 0 || free ? 0 : R.CampaignMachine.RespecFee(PartyLevel(c));

        P.RespecChangeDto Change(string name, int a, int b) => new(name, a, b);
        var changes = new[]
        {
            Change("Fortitude", was.Fortitude.Total, now.Fortitude.Total), Change("Reflex", was.Reflex.Total, now.Reflex.Total), Change("Will", was.Will.Total, now.Will.Total),
            Change("Armor Class", was.ArmorClass.Total, now.ArmorClass.Total), Change("Attack", was.BasicBonus.Total, now.BasicBonus.Total), Change("Damage", was.BasicHit.Total, now.BasicHit.Total),
        };
        // the pool and the floor are the respec's own check (shown as WhyNot); the sheet's list is about gear
        var problems = now.Problems.Where(p => p.Item != "attributes").Select(p => new P.GearProblemDto(p.Item, p.Code, p.Detail)).ToArray();
        var before = was.Problems.Select(p => p.Item).ToHashSet();
        var fresh = problems.Where(p => !before.Contains(p.Item)).ToArray();

        var suggested = R.HeroKits.Suggest(l);
        return new P.RespecPreviewDto(hero, heroes[hero].Name, ClassOf(party, hero), level, Baseline.AttributePool(level), Baseline.AttributeFloor(level),
            l.Attributes.Might, l.Attributes.Agility, l.Attributes.Mind, proposed.Might, proposed.Agility, proposed.Mind,
            [Role(ctx, Attribute.Might), Role(ctx, Attribute.Agility), Role(ctx, Attribute.Mind)], why is null, why, moved, undo, free, price, c.Loot, price <= c.Loot,
            changes, problems, fresh, suggested.Might, suggested.Agility, suggested.Mind);
    }

    /// <summary>The ending (M5.5): the final boss, the party and the numbers of the journey kept in the campaign.</summary>
    public static P.EpilogueSnapshot Epilogue(R.CampaignState c, PartySpec party, long seq, long replyTo)
    {
        var (defs, _) = DungeonSaves.Build(party, new LevelSpec(R.CampaignState.LastLevel));
        var last = ContentIds.Dungeons[^1];
        string boss = ContentNames.Bosses.TryGetValue(last.Id + ".final", out var b) ? b.Name : "The last boss";
        var heroes = party.Classes.Select((_, i) => new P.EpilogueHeroDto(defs[i].Name, CatalogBuilder.Title(ClassOf(party, i)), CatalogBuilder.Title(RaceOf(party, i).Race?.Id ?? ""))).ToArray();
        int dungeons = ContentIds.Dungeons.Count(d => d.Id != "undercroft");
        int cleared = ContentIds.Dungeons.Count(d => d.Id != "undercroft" && c.HighestCleared >= d.LastLevel);
        return new P.EpilogueSnapshot(seq, replyTo, boss, cleared, dungeons, PartyLevel(c), c.WoundsTaken, c.RoomsCleared, c.Loot, c.Essence, heroes);
    }

    /// <summary>The hero who joins after a prologue level (M5.4): the next party entry, Wounds, and a loadout at the milestone level (M6.4) with only the attribute floor placed; the other points wait for the player.</summary>
    public static (PartySpec Party, R.CampaignState State) Join(PartySpec party, R.CampaignState c)
    {
        var (cls, race, name) = R.Prologue.Joiner(party.Classes, party.Classes.Length - 1);
        var entry = $"{cls}:{race}:Ally::{name}";
        var next = party with { Classes = [.. party.Classes, entry] };
        var state = R.CampaignMachine.AddHero(Ensure(c, party));   // the others first, while the party is still the old one
        var joiner = R.HeroKits.Advance(R.HeroKits.Default(cls, 1), state.HeroLevels()[^1]);
        return (next, Ensure(state with { Loadouts = state.Loadouts!.Add(joiner) }, next));
    }

    /// <summary>Why a recruit joins at their level, in words: the cleared level of the milestone. Null before the first one.</summary>
    private static string? Milestone(R.CampaignState c)
    {
        int cleared = R.Progression.RecruitMilestone(c.HighestCleared);
        return cleared == 0 ? null : $"{ContentNames.Dungeons[ContentIds.DungeonOfLevel(cleared).Id].Name}, level {cleared} cleared";
    }

    public static P.HeroJoinsSnapshot HeroJoins(R.CampaignState c, PartySpec party, long seq, long replyTo)
    {
        int i = party.Classes.Length - 1;
        var (defs, _) = DungeonSaves.Build(party, new LevelSpec(PartyLevel(c)), c.Loadouts);
        var d = defs[i];
        var l = c.Loadouts![i];
        var (race, side) = RaceOf(party, i);
        var basic = d.Attacks.FirstOrDefault(x => x.IsBasic) ?? d.Attacks[0];
        var numbers = new P.HeroNumbersDto(d.Name, l.Attributes.Might, l.Attributes.Agility, l.Attributes.Mind, d.HitPoints, d.Defenses.ArmorClass, d.Defenses.Fortitude, d.Defenses.Reflex, d.Defenses.Will,
            basic.AttackHit.AttackModifier, $"{basic.Kind} basic attack", Math.Max(0, d.Movement.Speed + new RulesConfig().SpeedShift));
        string cls = ClassOf(party, i);
        var powers = d.Attacks.Select(CatalogBuilder.Attack).Select(x => new P.ClassPowerDto(x.Name, x.Description)).ToArray();
        return new P.HeroJoinsSnapshot(seq, replyTo, PartyLevel(c), party.Classes.Length, cls, CatalogBuilder.Title(cls), CatalogBuilder.Title(race?.Id ?? ""), race?.Aura(side).Name ?? "", numbers, powers, defs.Select(x => x.Name).ToArray(), l.Level,
            Math.Max(0, Baseline.AttributePool(l.Level) - l.Attributes.Sum), l.Level >= R.Progression.MaxHeroLevel ? 0 : R.Progression.XpToNext(l.Level), Milestone(c));
    }

    /// <summary>The level-up screen (M5.3): every hero at the level he has reached, with the class path and the upgrade pick.</summary>
    public static P.LevelUpSnapshot LevelUp(R.CampaignState c, PartySpec party, long seq, long replyTo)
    {
        var (defs, _) = DungeonSaves.Build(party, new LevelSpec(PartyLevel(c)), c.Loadouts);
        var heroes = new List<P.LevelUpHeroDto>();
        int focus = c.LevelsGained is { } all ? Math.Max(0, Array.FindIndex(all, x => x > 0)) : 0;
        for (int i = 0; i < party.Classes.Length; i++)
        {
            var l = c.Loadouts![i];
            int level = l.Level;
            int gained = c.LevelsGained is { } g && i < g.Length ? g[i] : 0;
            int from = level - gained;
            string cls = ClassOf(party, i);
            var ctx = R.HeroContext.For(cls, level);
            var arch = ctx.Archetype;
            static string Nice(string id) => ContentIds.DisplayName(id);
            var events = new List<(int Level, string Text)>();
            foreach (var p in arch.DefaultPowers.Where(p => p.Id is not null && p.Level > 1)) events.Add((p.Level, Nice(p.Id!) + ", attack"));
            events.Add((1, string.Join(", ", arch.DefaultPowers.Where(p => p.Id is not null && p.Level <= 1).Select(p => Nice(p.Id!)).Concat((arch.Passives ?? []).Where(p => p.Level <= 1).Select(p => Nice(p.Id))))));
            foreach (var p in (arch.Passives ?? []).Where(p => p.Level > 1)) events.Add((p.Level, Nice(p.Id) + ", passive"));
            foreach (var u in R.HeroContext.UpgradeLevels) events.Add((u, "Upgrade: +1 socket on a power"));
            var path = events.OrderBy(e => e.Level).Select(e => new P.LevelUpStepDto(e.Level, e.Text, e.Level <= from ? "done" : e.Level <= level ? "now" : "later")).ToArray();

            var sheet = R.HeroSheets.Compute(l, ctx);
            bool open = l.Upgrades.Count < ctx.UpgradesEarned;
            var powers = sheet.Powers.Select(sp =>
            {
                var info = ctx.Power(sp.Id)!;
                bool full = R.Sockets.Capacity(l, info) >= R.HeroContext.MaxSockets;
                return new P.LevelUpPowerDto(sp.Id, sp.Name, $"{sp.Usage}, {sp.Kind}. {Title(EffectOf(defs[i], sp.Id))}", sp.Sockets, open && !full, !open ? null : full ? "Already has 6 sockets." : null);
            }).ToArray();

            var now = path.Where(s => s.State == "now").Select(s => s.Text).ToList();
            string brings = gained > 1 ? $"Levels {from + 1} to {level} bring" : "This level brings";
            string gains = gained == 0 ? "No new level."
                : now.Count > 0 ? $"{brings} {string.Join(" and ", now.Select(t => t.StartsWith("Upgrade") ? "an upgrade" : t))} and {3 * gained} attribute points."
                : $"{brings} {3 * gained} attribute points.";
            int undo = c.FreeUndo is { } f && i < f.Length ? f[i] : 0;
            var progress = c.HeroProgresses()[i];
            // a recruit on their first level-up screen (M6.4): only the last hero went up, from level 1 to the milestone level, with no XP
            bool joined = i == party.Classes.Length - 1 && gained > 0 && from == 1 && progress.Xp == 0 && level == R.Progression.RecruitLevel(c.HighestCleared)
                && c.LevelsGained!.Count(x => x > 0) == 1;
            heroes.Add(new P.LevelUpHeroDto(i, defs[i].Name, cls, CatalogBuilder.Title(cls), level, gains, path, ctx.UpgradesEarned, l.Upgrades.Count, open, powers, undo,
                from, progress.Xp, level >= R.Progression.MaxHeroLevel ? 0 : R.Progression.XpToNext(level), joined, joined ? Milestone(c) : null));
        }
        return new P.LevelUpSnapshot(seq, replyTo, heroes.Max(h => h.Level), heroes, focus);
    }

    /// <summary>The level-up screen's upgrade pick (M5.3): one more socket on a class power. Only when an upgrade is earned and not yet picked, on a power that can still take a socket.</summary>
    public static Change PickUpgrade(R.CampaignState c, PartySpec party, int hero, string powerId)
    {
        if (c.Mode != R.GameMode.LevelUp) return No(c, "WrongMode");
        if (Hero(c, party, hero) is not { } h) return No(c, "UnknownHero");
        if (h.L.Upgrades.Count >= h.Ctx.UpgradesEarned) return No(c, "NoUpgradeToPick");
        if (h.Ctx.Power(powerId) is not { } info) return No(c, "UnknownPower");
        if (R.Sockets.Capacity(h.L, info) >= R.HeroContext.MaxSockets) return No(c, "PowerFull");
        return new(c with { Loadouts = c.Loadouts!.SetItem(hero, h.L with { Upgrades = h.L.Upgrades.Add(powerId) }) });
    }

    /// <summary>Confirms a respec: the machine checks the screen, the price and the free undo; the rules check the pool and the floor.</summary>
    public static Change Respec(R.CampaignState c, PartySpec party, int hero, HeroAttributes proposed)
    {
        if (hero < 0 || hero >= party.Classes.Length || c.Loadouts is null) return No(c, "UnknownHero");
        var l = c.Loadouts[hero];
        if (R.Respec.WhyNot(l.Level, proposed, l.Attributes.Sum) is not null) return No(c, "BadAttributes");
        var step = R.CampaignMachine.ApplyRespec(c, hero, With(l, proposed), R.Respec.Moved(l.Attributes, proposed), R.CampaignMachine.RespecFee(PartyLevel(c)));
        return step.Ok ? new(step.State) : No(c, step.Refusal.ToString());
    }

    /// <summary>The loadout with new attributes. Placing new points puts on the better gear they allow; a plain respec leaves the gear as it is (D21).</summary>
    private static R.Loadout With(R.Loadout l, HeroAttributes proposed)
    {
        var next = l with { Attributes = proposed };
        return proposed.Sum > l.Attributes.Sum ? R.HeroKits.Fit(next) : next;
    }

    private static string Baseline_Pair(ArmorFamily family)
    {
        var (a, b) = HeroArchetype.ArmorPair(family);
        return $"{a} and {b}";
    }

    // ------------------------------------------------------------------ rune commands

    public sealed record Change(R.CampaignState State, string? Refusal = null)
    {
        public bool Ok => Refusal is null;
    }

    private static Change No(R.CampaignState c, string why) => new(c, why);

    private static (R.Loadout L, R.HeroContext Ctx, string Class)? Hero(R.CampaignState c, PartySpec party, int hero)
    {
        if (hero < 0 || hero >= party.Classes.Length || c.Loadouts is null) return null;
        string cls = ClassOf(party, hero);
        return (c.Loadouts[hero], R.HeroContext.For(cls, c.Loadouts[hero].Level), cls);
    }

    private static R.CampaignState With(R.CampaignState c, int hero, R.Loadout l, R.Stash stash, double? essence = null) =>
        c with { Loadouts = c.Loadouts!.SetItem(hero, l), Stash = stash, Essence = essence ?? c.Essence };

    /// <summary>Stash to socket.</summary>
    public static Change Socket(R.CampaignState c, PartySpec party, int hero, int serial, string targetId)
    {
        if (Hero(c, party, hero) is not { } h) return No(c, "UnknownHero");
        if (!TryTarget(targetId, out var target)) return No(c, "UnknownTarget");
        var stash = c.Stash ?? R.Stash.Empty;
        if (stash.Runes.FirstOrDefault(r => r.Serial == serial) is not { } rune) return No(c, "NotInStash");
        var put = R.Sockets.Put(h.L, h.Ctx, rune, target);
        if (!put.Ok) return No(c, put.Refusal.ToString());
        return new(With(c, hero, put.Loadout, stash with { Runes = stash.Runes.Remove(rune) }));
    }

    /// <summary>Socket to stash (wherever the rune sits on this hero).</summary>
    public static Change Unsocket(R.CampaignState c, PartySpec party, int hero, int serial)
    {
        if (Hero(c, party, hero) is not { } h) return No(c, "UnknownHero");
        var (loadout, rune) = TakeAnywhere(h.L, serial);
        if (rune is null) return No(c, "NotSocketed");
        var stash = c.Stash ?? R.Stash.Empty;
        return new(With(c, hero, loadout, stash with { Runes = stash.Runes.Add(rune) }));
    }

    /// <summary>Socket to another socket of the same hero.</summary>
    public static Change Move(R.CampaignState c, PartySpec party, int hero, int serial, string targetId)
    {
        if (Hero(c, party, hero) is not { } h) return No(c, "UnknownHero");
        if (!TryTarget(targetId, out var to)) return No(c, "UnknownTarget");
        foreach (var from in Sockets(h.L))
        {
            var (_, found) = R.Sockets.Take(h.L, from, serial);
            if (found is null) continue;
            var moved = R.Sockets.Move(h.L, h.Ctx, from, serial, to);
            return moved.Ok ? new(With(c, hero, moved.Loadout, c.Stash ?? R.Stash.Empty)) : No(c, moved.Refusal.ToString());
        }
        return No(c, "NotSocketed");
    }

    /// <summary>Break a rune for half its price in essence. A socketed rune of any hero is taken out first.</summary>
    public static Change Break(R.CampaignState c, PartySpec party, int serial)
    {
        var stash = c.Stash ?? R.Stash.Empty;
        if (stash.Runes.All(r => r.Serial != serial))
        {
            for (int i = 0; i < party.Classes.Length && c.Loadouts is not null; i++)
            {
                var (loadout, rune) = TakeAnywhere(c.Loadouts[i], serial);
                if (rune is null) continue;
                c = With(c, i, loadout, stash with { Runes = stash.Runes.Add(rune) });
                stash = c.Stash!;
                break;
            }
        }
        var broken = R.Forge.Break(stash, c.Essence, serial);
        return broken.Ok ? new(c with { Stash = broken.Stash, Essence = broken.Essence }) : No(c, broken.Refusal.ToString());
    }

    private static IEnumerable<R.SocketTarget> Sockets(R.Loadout l) =>
        l.ArmorRunes.Keys.Select(R.SocketTarget.OnArmor)
            .Concat(l.WeaponRune is null ? [] : [R.SocketTarget.OnWeapon()])
            .Concat(l.PowerRunes.Where(kv => kv.Value.Count > 0).Select(kv => R.SocketTarget.OnPower(kv.Key)));

    private static (R.Loadout, R.Rune?) TakeAnywhere(R.Loadout l, int serial)
    {
        foreach (var s in Sockets(l))
        {
            var (next, rune) = R.Sockets.Take(l, s, serial);
            if (rune is not null) return (next, rune);
        }
        return (l, null);
    }

    /// <summary>The runes of a sandbox start: "ongoing:2" is Ongoing, tier II. Anything unknown is skipped.</summary>
    public static R.Stash StashOf(IEnumerable<string>? specs)
    {
        var stash = R.Stash.Empty;
        foreach (var spec in specs ?? [])
        {
            var parts = spec.Split(':');
            if (!R.Runes.Exists(parts[0])) continue;
            int tier = parts.Length > 1 && int.TryParse(parts[1], out var t) && t is >= 1 and <= 3 ? t : 1;
            stash = new R.Stash(stash.Runes.Add(new R.Rune(stash.NextSerial, parts[0], tier)), stash.NextSerial + 1);
        }
        return stash;
    }
}
