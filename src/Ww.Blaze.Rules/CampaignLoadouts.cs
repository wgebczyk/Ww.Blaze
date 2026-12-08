using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>What happened to a change of the heroes' builds or of the runes: the new state, or the word for why not (the state is then unchanged).</summary>
public sealed record CampaignChange(CampaignState State, string? Refusal = null)
{
    public bool Ok => Refusal is null;
}

/// <summary>The words <see cref="CampaignLoadouts"/> refuses with (<see cref="CampaignChange.Refusal"/>); the protocol lists each of them (a server test checks it).</summary>
public static class LoadoutCodes
{
    public const string BadAttributes = "BadAttributes", NoUpgradeToPick = "NoUpgradeToPick", NotInStash = "NotInStash", NotSocketed = "NotSocketed", PowerFull = "PowerFull", UnknownHero = "UnknownHero", UnknownPower = "UnknownPower", UnknownTarget = "UnknownTarget", WrongMode = "WrongMode";
}

/// <summary>
/// The campaign's rules about what the heroes wear and carry (plan M4.5 to M5.4): loadouts that keep up with the heroes, the upgrade pick, the respec, a hero who joins,
/// and the runes between stash and sockets. Pure functions over <see cref="CampaignState"/>. <c>party</c> is the party's entries (<see cref="HeroEntry"/>).
/// </summary>
public static class CampaignLoadouts
{
    /// <summary>The level the party is at for prices and places: the next level to play (30 at the end).</summary>
    public static int PartyLevel(CampaignState c) => Math.Min(CampaignState.LastLevel, Math.Max(1, c.NextLevel));

    private static string ClassOf(IReadOnlyList<string> party, int hero) => HeroEntry.Parse(party[hero]).Class;

    private static CampaignChange No(CampaignState c, string why) => new(c, why);

    /// <summary>The campaign with a loadout for each hero at his own level, and a stash. Runes and upgrade picks of an existing loadout are kept.</summary>
    public static CampaignState Ensure(CampaignState c, IReadOnlyList<string> party)
    {
        int[] levels = c.HeroLevels();
        var loadouts = c.Loadouts;
        bool fresh = loadouts is null || loadouts.Count != party.Count;
        var list = new List<Loadout>();
        for (int i = 0; i < party.Count; i++)
        {
            // a hero who joined later (M5.4) gets a fresh loadout; the others keep theirs
            bool has = loadouts is not null && i < loadouts.Count;
            int level = i < levels.Length ? levels[i] : PartyLevel(c);
            list.Add(!has ? Fresh(party[i], level)
                : loadouts![i].Level == level ? loadouts[i]
                : loadouts[i].Level < level ? HeroKits.Advance(loadouts[i], level)
                : HeroKits.ForLevel(loadouts[i], level));   // only a save from before hero levels is above its hero
        }
        if (!fresh && list.Zip(loadouts!, (a, b) => ReferenceEquals(a, b)).All(x => x) && c.Stash is not null) return c;
        return c with { Loadouts = [.. list], Stash = c.Stash ?? Stash.Empty };
    }

    /// <summary>A hero's first loadout: the default gear, and the attributes the hero was created with when the party entry carries them for this level (M5.2).</summary>
    private static Loadout Fresh(string text, int level)
    {
        var entry = HeroEntry.Parse(text);
        var l = HeroKits.Default(entry.Class, level);
        return entry.Attributes is { } written && DungeonFactory.TryAttributes(written, level) is { } a ? l with { Attributes = a } : l;
    }

    /// <summary>The hero who joins after a prologue level (M5.4): the next party entry, Wounds, and a loadout at the milestone level (M6.4) with only the attribute floor placed; the other points wait for the player.</summary>
    public static (string[] Party, CampaignState State) Join(IReadOnlyList<string> party, CampaignState c)
    {
        var (cls, race, name) = Prologue.Joiner(party, party.Count - 1);
        string[] next = [.. party, new HeroEntry(cls, race, Name: name).ToString()];
        var state = CampaignMachine.AddHero(Ensure(c, party));   // the others first, while the party is still the old one
        var joiner = HeroKits.Advance(HeroKits.Default(cls, 1), state.HeroLevels()[^1]);
        return (next, Ensure(state with { Loadouts = state.Loadouts!.Add(joiner) }, next));
    }

    private static (Loadout L, HeroContext Ctx)? Hero(CampaignState c, IReadOnlyList<string> party, int hero)
    {
        if (hero < 0 || hero >= party.Count || c.Loadouts is null) return null;
        return (c.Loadouts[hero], HeroContext.For(ClassOf(party, hero), c.Loadouts[hero].Level));
    }

    /// <summary>The level-up screen's upgrade pick (M5.3): one more socket on a class power. Only when an upgrade is earned and not yet picked, on a power that can still take a socket.</summary>
    public static CampaignChange PickUpgrade(CampaignState c, IReadOnlyList<string> party, int hero, string powerId)
    {
        if (c.Mode != GameMode.LevelUp) return No(c, LoadoutCodes.WrongMode);
        if (Hero(c, party, hero) is not { } h) return No(c, LoadoutCodes.UnknownHero);
        if (h.L.Upgrades.Count >= h.Ctx.UpgradesEarned) return No(c, LoadoutCodes.NoUpgradeToPick);
        if (h.Ctx.Power(powerId) is not { } info) return No(c, LoadoutCodes.UnknownPower);
        if (Sockets.Capacity(h.L, info) >= HeroContext.MaxSockets) return No(c, LoadoutCodes.PowerFull);
        return new(c with { Loadouts = c.Loadouts!.SetItem(hero, h.L with { Upgrades = h.L.Upgrades.Add(powerId) }) });
    }

    /// <summary>Confirms a respec: the machine checks the screen, the price and the free undo; the pool and the floor are checked first.</summary>
    public static CampaignChange ApplyRespec(CampaignState c, IReadOnlyList<string> party, int hero, HeroAttributes proposed)
    {
        if (hero < 0 || hero >= party.Count || c.Loadouts is null) return No(c, LoadoutCodes.UnknownHero);
        var l = c.Loadouts[hero];
        if (Respec.WhyNot(l.Level, proposed, l.Attributes.Sum) is not null) return No(c, LoadoutCodes.BadAttributes);
        var step = CampaignMachine.ApplyRespec(c, hero, WithAttributes(l, proposed), Respec.Moved(l.Attributes, proposed), CampaignMachine.RespecFee(PartyLevel(c)));
        return step.Ok ? new(step.State) : No(c, step.Refusal.ToString());
    }

    /// <summary>The loadout with new attributes. Placing new points puts on the better gear they allow; a plain respec leaves the gear as it is (D21).</summary>
    public static Loadout WithAttributes(Loadout l, HeroAttributes proposed)
    {
        var next = l with { Attributes = proposed };
        return proposed.Sum > l.Attributes.Sum ? HeroKits.Fit(next) : next;
    }

    // ------------------------------------------------------------------ runes

    /// <summary>Forges a rune: the price comes out of the essence, the rune goes to the stash.</summary>
    public static CampaignChange Make(CampaignState c, string def, int tier)
    {
        var made = Forge.Make(c.Stash ?? Stash.Empty, c.Essence, def, tier);
        return made.Ok ? new(c with { Stash = made.Stash, Essence = made.Essence }) : No(c, made.Refusal.ToString());
    }

    private static CampaignState Put(CampaignState c, int hero, Loadout l, Stash stash) => c with { Loadouts = c.Loadouts!.SetItem(hero, l), Stash = stash };

    /// <summary>Stash to socket. A null target is one the caller could not read.</summary>
    public static CampaignChange Socket(CampaignState c, IReadOnlyList<string> party, int hero, int serial, SocketTarget? target)
    {
        if (Hero(c, party, hero) is not { } h) return No(c, LoadoutCodes.UnknownHero);
        if (target is not { } to) return No(c, LoadoutCodes.UnknownTarget);
        var stash = c.Stash ?? Stash.Empty;
        if (stash.Runes.FirstOrDefault(r => r.Serial == serial) is not { } rune) return No(c, LoadoutCodes.NotInStash);
        var put = Sockets.Put(h.L, h.Ctx, rune, to);
        if (!put.Ok) return No(c, put.Refusal.ToString());
        return new(Put(c, hero, put.Loadout, stash with { Runes = stash.Runes.Remove(rune) }));
    }

    /// <summary>Socket to stash (wherever the rune sits on this hero).</summary>
    public static CampaignChange Unsocket(CampaignState c, IReadOnlyList<string> party, int hero, int serial)
    {
        if (Hero(c, party, hero) is not { } h) return No(c, LoadoutCodes.UnknownHero);
        var (loadout, rune) = TakeAnywhere(h.L, serial);
        if (rune is null) return No(c, LoadoutCodes.NotSocketed);
        var stash = c.Stash ?? Stash.Empty;
        return new(Put(c, hero, loadout, stash with { Runes = stash.Runes.Add(rune) }));
    }

    /// <summary>Socket to another socket of the same hero.</summary>
    public static CampaignChange Move(CampaignState c, IReadOnlyList<string> party, int hero, int serial, SocketTarget? target)
    {
        if (Hero(c, party, hero) is not { } h) return No(c, LoadoutCodes.UnknownHero);
        if (target is not { } to) return No(c, LoadoutCodes.UnknownTarget);
        foreach (var from in Filled(h.L))
        {
            var (_, found) = Sockets.Take(h.L, from, serial);
            if (found is null) continue;
            var moved = Sockets.Move(h.L, h.Ctx, from, serial, to);
            return moved.Ok ? new(Put(c, hero, moved.Loadout, c.Stash ?? Stash.Empty)) : No(c, moved.Refusal.ToString());
        }
        return No(c, LoadoutCodes.NotSocketed);
    }

    /// <summary>Break a rune for half its price in essence. A socketed rune of any hero is taken out first.</summary>
    public static CampaignChange Break(CampaignState c, IReadOnlyList<string> party, int serial)
    {
        var stash = c.Stash ?? Stash.Empty;
        if (stash.Runes.All(r => r.Serial != serial))
        {
            for (int i = 0; i < party.Count && c.Loadouts is not null; i++)
            {
                var (loadout, rune) = TakeAnywhere(c.Loadouts[i], serial);
                if (rune is null) continue;
                c = Put(c, i, loadout, stash with { Runes = stash.Runes.Add(rune) });
                stash = c.Stash!;
                break;
            }
        }
        var broken = Forge.Break(stash, c.Essence, serial);
        return broken.Ok ? new(c with { Stash = broken.Stash, Essence = broken.Essence }) : No(c, broken.Refusal.ToString());
    }

    private static IEnumerable<SocketTarget> Filled(Loadout l) =>
        l.ArmorRunes.Keys.Select(SocketTarget.OnArmor)
            .Concat(l.WeaponRune is null ? [] : [SocketTarget.OnWeapon()])
            .Concat(l.PowerRunes.Where(kv => kv.Value.Count > 0).Select(kv => SocketTarget.OnPower(kv.Key)));

    private static (Loadout, Rune?) TakeAnywhere(Loadout l, int serial)
    {
        foreach (var s in Filled(l))
        {
            var (next, rune) = Sockets.Take(l, s, serial);
            if (rune is not null) return (next, rune);
        }
        return (l, null);
    }
}
