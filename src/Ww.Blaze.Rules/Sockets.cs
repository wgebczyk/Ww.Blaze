using System.Collections.Immutable;
using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

public enum SocketKind { Armor, Weapon, Power }

/// <summary>A socket: one on an armor piece (by slot), the weapon's one (it serves the basic attack), or the sockets of a power (by id).</summary>
public readonly record struct SocketTarget(SocketKind Kind, string? PowerId = null, ArmorSlot? Slot = null)
{
    public static SocketTarget OnArmor(ArmorSlot slot) => new(SocketKind.Armor, null, slot);
    public static SocketTarget OnWeapon() => new(SocketKind.Weapon);
    public static SocketTarget OnPower(string powerId) => new(SocketKind.Power, powerId);
}

public enum SocketRefusal
{
    None, NoSuchTarget, NeedsDefenseRune, NeedsShapeRune, NotOnWeaponList, EncounterOnly, NotOnArea, NeedsMovementKind, CategoryTaken, NoFreeSocket, ItemNotWorn, AlreadyOngoing,
}

/// <summary>The result of a socket command: the next loadout, or why not (the loadout is then the one given).</summary>
public sealed record SocketResult(Loadout Loadout, SocketRefusal Refusal = SocketRefusal.None)
{
    public bool Ok => Refusal == SocketRefusal.None;
}

/// <summary>
/// Socketing (powers-and-runes.md 2 and 4): where a rune may go and the rule that each category appears once. Armor takes defense runes, one per piece and one per category on the whole set;
/// the weapon's one socket takes the runes on its type's list, for the basic attack; a power holds as many runes as its tier plus its upgrades (at most 6), one per category, with the usage
/// and shape limits of section 4. Socketing and moving are free (5.3).
/// </summary>
public static class Sockets
{
    /// <summary>How many runes a power holds: its tier plus one for each upgrade pick on it, at most 6.</summary>
    public static int Capacity(Loadout l, PowerInfo p) => Math.Min(HeroContext.MaxSockets, p.Tier + l.Upgrades.Count(u => u == p.Id));

    /// <summary>The first reason the rune cannot go into the socket, or None. Used for the dim rows of the hero sheet and by <see cref="Put"/>.</summary>
    public static SocketRefusal WhyNot(Loadout l, HeroContext ctx, Rune rune, SocketTarget target)
    {
        var def = rune.Definition;
        switch (target.Kind)
        {
            case SocketKind.Armor:
            {
                if (target.Slot is not { } slot) return SocketRefusal.NoSuchTarget;
                if (!def.IsDefense) return SocketRefusal.NeedsDefenseRune;
                var worn = GearRules.Worn(l, ctx);
                var piece = l.Piece(slot);
                if (piece is null) return SocketRefusal.NoSuchTarget;
                if (!worn.Armor.Contains(piece)) return SocketRefusal.ItemNotWorn;
                if (l.ArmorRunes.ContainsKey(slot)) return SocketRefusal.NoFreeSocket;
                if (l.ArmorRunes.Any(kv => kv.Key != slot && kv.Value.Definition.Category == def.Category)) return SocketRefusal.CategoryTaken;   // one Guard, one Ward, one Resist on the whole set
                return SocketRefusal.None;
            }
            case SocketKind.Weapon:
            {
                if (l.Weapon is not { } w) return SocketRefusal.NoSuchTarget;
                if (def.IsDefense) return SocketRefusal.NeedsShapeRune;
                if (GearRules.Worn(l, ctx).Weapon is null) return SocketRefusal.ItemNotWorn;
                if (!w.RuneList.Contains(def.Id)) return SocketRefusal.NotOnWeaponList;
                if (def.EncounterOnly) return SocketRefusal.EncounterOnly;   // the basic attack is at-will
                if (l.WeaponRune is not null) return SocketRefusal.NoFreeSocket;
                return Shape(def, ctx.Archetype.BasicKind);
            }
            default:
            {
                if (target.PowerId is null || ctx.Power(target.PowerId) is not { } p) return SocketRefusal.NoSuchTarget;
                if (def.IsDefense) return SocketRefusal.NeedsShapeRune;
                if (def.EncounterOnly && p.Usage != AttackUsage.Encounter) return SocketRefusal.EncounterOnly;
                if (def.Id == "ongoing" && p.HasOngoing) return SocketRefusal.AlreadyOngoing;   // ongoing damage of one kind does not stack: the power has its own
                var shape = Shape(def, p.Kind);
                if (shape != SocketRefusal.None) return shape;
                var held = l.PowerRunesOf(p.Id).ToList();
                if (held.Any(r => r.Definition.Category == def.Category)) return SocketRefusal.CategoryTaken;
                if (held.Count >= Capacity(l, p)) return SocketRefusal.NoFreeSocket;
                return SocketRefusal.None;
            }
        }
    }

    /// <summary>The shape limits of section 4: no Multi-attack on an Area power; Slide, Pull and Shift need a kind that allows movement (not Area).</summary>
    private static SocketRefusal Shape(RuneDef def, AttackKind kind)
    {
        if (def.NotOnArea && kind == AttackKind.Area) return SocketRefusal.NotOnArea;
        if (def.NeedsMovement && kind == AttackKind.Area) return SocketRefusal.NeedsMovementKind;
        return SocketRefusal.None;
    }

    /// <summary>Puts the rune into the socket. The caller takes it out of the stash (or another socket) first; this only checks and changes the loadout.</summary>
    public static SocketResult Put(Loadout l, HeroContext ctx, Rune rune, SocketTarget target)
    {
        var why = WhyNot(l, ctx, rune, target);
        if (why != SocketRefusal.None) return new(l, why);
        if (l.AllRunes.Any(r => r.Serial == rune.Serial)) return new(l, SocketRefusal.NoFreeSocket);   // one rune cannot sit in two sockets
        var next = target.Kind switch
        {
            SocketKind.Armor => l with { ArmorRunes = l.ArmorRunes.Add(target.Slot!.Value, rune) },
            SocketKind.Weapon => l with { WeaponRune = rune },
            _ => l with { PowerRunes = l.PowerRunes.SetItem(target.PowerId!, l.PowerRunesOf(target.PowerId!).ToImmutableList().Add(rune)) },
        };
        return new(next);
    }

    /// <summary>Takes a rune out of a socket (to the stash, or on to another socket). Null when there is none to take.</summary>
    public static (Loadout Loadout, Rune? Rune) Take(Loadout l, SocketTarget target, int serial)
    {
        switch (target.Kind)
        {
            case SocketKind.Armor:
                if (target.Slot is { } slot && l.ArmorRunes.TryGetValue(slot, out var a) && a.Serial == serial) return (l with { ArmorRunes = l.ArmorRunes.Remove(slot) }, a);
                break;
            case SocketKind.Weapon:
                if (l.WeaponRune is { } w && w.Serial == serial) return (l with { WeaponRune = null }, w);
                break;
            default:
                if (target.PowerId is { } id && l.PowerRunesOf(id).FirstOrDefault(r => r.Serial == serial) is { } p)
                    return (l with { PowerRunes = l.PowerRunes.SetItem(id, l.PowerRunesOf(id).ToImmutableList().RemoveAll(r => r.Serial == serial)) }, p);
                break;
        }
        return (l, null);
    }

    /// <summary>Moves a socketed rune to another socket of the same hero. Free (5.3); refused (nothing changes) when the new socket does not take it.</summary>
    public static SocketResult Move(Loadout l, HeroContext ctx, SocketTarget from, int serial, SocketTarget to)
    {
        var (without, rune) = Take(l, from, serial);
        if (rune is null) return new(l, SocketRefusal.NoSuchTarget);
        var put = Put(without, ctx, rune, to);
        return put.Ok ? put : new(l, put.Refusal);
    }

    public static string Reason(SocketRefusal r) => r switch
    {
        SocketRefusal.NoSuchTarget => "There is nothing there to socket.",
        SocketRefusal.NeedsDefenseRune => "Armor takes only defense runes.",
        SocketRefusal.NeedsShapeRune => "Defense runes fit only armor.",
        SocketRefusal.NotOnWeaponList => "This weapon type does not take that rune.",
        SocketRefusal.EncounterOnly => "This rune fits only encounter powers.",
        SocketRefusal.NotOnArea => "Not on an area power.",
        SocketRefusal.NeedsMovementKind => "The power must allow movement (melee, ranged or close).",
        SocketRefusal.CategoryTaken => "Only one rune of each category.",
        SocketRefusal.NoFreeSocket => "No free socket.",
        SocketRefusal.ItemNotWorn => "The item does not fit the hero yet.",
        SocketRefusal.AlreadyOngoing => "This power already has ongoing damage.",
        _ => "",
    };
}

/// <summary>The runes the player owns and has not socketed, and the next serial for a new rune. Essence is the campaign's (<see cref="CampaignState.Essence"/>).</summary>
public sealed record Stash(ImmutableList<Rune> Runes, int NextSerial = 1)
{
    public static Stash Empty { get; } = new([], 1);
}

public enum ForgeRefusal { None, UnknownRune, BadTier, NotEnoughEssence, NotInStash }

public sealed record ForgeResult(Stash Stash, double Essence, ForgeRefusal Refusal = ForgeRefusal.None, Rune? Rune = null)
{
    public bool Ok => Refusal == ForgeRefusal.None;
}

/// <summary>Forging and breaking in town (powers-and-runes.md 5.3): a rune costs its forge price in essence and is frozen at its tier; breaking returns half of the price. The result of a refused action is the same stash and essence.</summary>
public static class Forge
{
    public static ForgeResult Make(Stash stash, double essence, string def, int tier)
    {
        if (!Runes.Exists(def)) return new(stash, essence, ForgeRefusal.UnknownRune);
        if (tier is < 1 or > 3) return new(stash, essence, ForgeRefusal.BadTier);
        int price = Runes.ForgePrice(def, tier);
        if (price > essence) return new(stash, essence, ForgeRefusal.NotEnoughEssence);
        var rune = new Rune(stash.NextSerial, def, tier);
        return new(new Stash(stash.Runes.Add(rune), stash.NextSerial + 1), essence - price, ForgeRefusal.None, rune);
    }

    /// <summary>Breaks a rune in the stash; a socketed rune is taken out first (free).</summary>
    public static ForgeResult Break(Stash stash, double essence, int serial)
    {
        if (stash.Runes.FirstOrDefault(r => r.Serial == serial) is not { } rune) return new(stash, essence, ForgeRefusal.NotInStash);
        return new(stash with { Runes = stash.Runes.Remove(rune) }, essence + Runes.BreakRefund(rune), ForgeRefusal.None, rune);
    }
}
