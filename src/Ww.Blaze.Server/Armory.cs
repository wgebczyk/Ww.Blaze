using System.Collections.Immutable;
using Ww.Blaze.Content;
using P = Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// The hero sheet and the rune commands (plan M4.5) for a campaign: it fills in the heroes' loadouts and the stash when they are first needed, turns the rules' sheet into the wire form, and runs the socket,
/// unsocket, move and break commands. Pure functions over <see cref="R.CampaignState"/>; the session saves what they return.
/// </summary>
public static class Armory
{
    /// <summary>The level the party is at for gear and prices: the next level to play (30 at the end).</summary>
    public static int PartyLevel(R.CampaignState c) => Math.Min(R.CampaignState.LastLevel, Math.Max(1, c.NextLevel));

    public static string ClassOf(PartySpec party, int hero) => party.Classes[hero].Split(':')[0];

    private static (Race? Race, AuraSide Side) RaceOf(PartySpec party, int hero)
    {
        var parts = party.Classes[hero].Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return (null, AuraSide.Ally);
        return (Race.Parse(parts[1]), parts.Length > 2 ? Enum.Parse<AuraSide>(parts[2], ignoreCase: true) : AuraSide.Ally);
    }

    /// <summary>The campaign with a loadout for each hero at the party's level, and a stash. Runes and upgrade picks of an existing loadout are kept.</summary>
    public static R.CampaignState Ensure(R.CampaignState c, PartySpec party)
    {
        int level = PartyLevel(c);
        var loadouts = c.Loadouts;
        bool fresh = loadouts is null || loadouts.Count != party.Classes.Length;
        var list = new List<R.Loadout>();
        for (int i = 0; i < party.Classes.Length; i++)
        {
            string cls = ClassOf(party, i);
            list.Add(fresh ? R.HeroKits.Default(cls, level) : loadouts![i].Level == level ? loadouts[i] : R.HeroKits.ForLevel(loadouts[i], level));
        }
        if (!fresh && list.Zip(loadouts!, (a, b) => ReferenceEquals(a, b)).All(x => x) && c.Stash is not null) return c;
        return c with { Loadouts = [.. list], Stash = c.Stash ?? R.Stash.Empty };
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

    public static P.HeroSheetDto Sheet(R.CampaignState c, PartySpec party, int hero, string? targetId, bool canChange, (int Hp, int MaxHp)? live)
    {
        int level = PartyLevel(c);
        var l = c.Loadouts![hero];
        string cls = ClassOf(party, hero);
        var ctx = R.HeroContext.For(cls, level);
        var (race, side) = RaceOf(party, hero);
        var (defs, cfg) = DungeonSaves.Build(party, new LevelSpec(level));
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
                sp.Runes.Select(Rune).ToArray(), sp.PlainHit, plainBonus, sp.HitDamage, sp.AttackBonus);
        }).ToArray();

        int wounds = c.Wounds[hero];
        int maxHp = R.DungeonRun.MaxHp(cfg, defs[hero].HitPoints, wounds);
        var (hp, max) = live is { } lv ? (lv.Hp, lv.MaxHp) : (maxHp, maxHp);
        var pair = Baseline_Pair(ctx.Archetype.Armor);
        int req = Baseline.ArmorRequirement(ctx.Config, Math.Max(1, R.GearRules.ArmorTierCap(ctx)));
        int? nextUpgrade = R.HeroContext.UpgradeLevels.Where(x => x > level).Select(x => (int?)x).FirstOrDefault();

        return new P.HeroSheetDto(hero, defs[hero].Name, cls, race?.Name, race?.Aura(side).Name, side == AuraSide.Ally, race?.Speed ?? Baseline.DefaultSpeed, level, hp, max, wounds,
            l.Attributes.Might, l.Attributes.Agility, l.Attributes.Mind, Baseline.AttributePool(level), pair, req,
            Number(sheet.ArmorClass), Number(sheet.Fortitude), Number(sheet.Reflex), Number(sheet.Will), Number(sheet.Resist), Number(sheet.BasicBonus), Number(sheet.BasicHit),
            armor, shield, weapon, stash, powers, TargetId(target), ctx.UpgradesEarned, l.Upgrades.Count, nextUpgrade,
            (ctx.Archetype.Passives ?? []).Where(p => p.Level <= level).Select(p => p.Id).ToArray(),
            sheet.Problems.Select(p => new P.GearProblemDto(p.Item, p.Code, p.Detail)).ToArray(), canChange, c.Essence);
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
        return (c.Loadouts[hero], R.HeroContext.For(cls, PartyLevel(c)), cls);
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
