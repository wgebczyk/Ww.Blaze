using System.Collections.Immutable;
using Ww.Blaze.Content;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

// The save file's own shape, apart from the engine's records (review P3). A rename or a new field in the engine does not change what is on disk:
// the mapping below stops compiling, or is where the choice is made. Changing a name here changes the file format and needs a step in SaveMigrations
// and a new frozen fixture under tests/Ww.Blaze.Server.Tests/saves. Only chosen and stored values are here, nothing that can be derived.
// Defaults are the ones older saves of the same version rely on.

internal sealed record WorldData(int SchemaVersion, string ContentVersion, string Mode, PartyData Party, LevelData Level, DungeonData? Dungeon, CampaignData? Campaign = null)
{
    public static WorldData From(WorldSave s) => new(s.SchemaVersion, s.ContentVersion, s.Mode, new PartyData(s.Party.Classes, s.Party.Distribution),
        new LevelData(s.Level.Level, s.Level.Rooms, s.Level.FinalBoss, s.Level.Prologue, s.Level.PrologueWounds, s.Level.Replay),
        s.Dungeon is { } d ? DungeonData.From(d) : null, s.Campaign is { } c ? CampaignData.From(c) : null);

    public WorldSave ToSave() => new(SchemaVersion, ContentVersion, Mode, new PartySpec(Party.Classes, Party.Distribution),
        new LevelSpec(Level.Level, Level.Rooms, Level.FinalBoss, Level.Prologue, Level.PrologueWounds, Level.Replay), Dungeon?.ToState(), Campaign?.ToState());
}

internal sealed record PartyData(string[] Classes, string Distribution = "Balanced");

internal sealed record LevelData(int Level, int Rooms = 10, bool FinalBoss = false, bool Prologue = false, bool PrologueWounds = false, bool Replay = false);

internal sealed record RngData(ulong S0, ulong S1, ulong S2, ulong S3);

internal sealed record FiguresData(R.EndState End, int RoomsCleared, double Reward, bool BossReached, int PoolUsed, int FreeUsed, int WindUsed, int Downs, int BossDowns, int WoundsGained, int BossWounds, int HeroesOut, long HpLost);

internal sealed record DungeonData(long Seed, RngData Rng, string Here, int Pool, int FreeSurges, int[] Hp, int[] Wounds, bool[] Out, string[] Cleared, bool Over, FiguresData Figures, long Version,
    string[]? Visited = null, int[]? StartWounds = null, double BossLoot = 0, string? LastFightRoom = null, double Essence = 0, double BossEssence = 0, int[]? Xp = null)
{
    public static DungeonData From(R.DungeonCheckpoint d)
    {
        var f = d.Figures;
        return new(d.Seed, new RngData(d.Rng.S0, d.Rng.S1, d.Rng.S2, d.Rng.S3), d.Here, d.Pool, d.FreeSurges, d.Hp, d.Wounds, d.Out, d.Cleared, d.Over,
            new FiguresData(f.End, f.RoomsCleared, f.Reward, f.BossReached, f.PoolUsed, f.FreeUsed, f.WindUsed, f.Downs, f.BossDowns, f.WoundsGained, f.BossWounds, f.HeroesOut, f.HpLost),
            d.Version, d.Visited, d.StartWounds, d.BossLoot, d.LastFightRoom, d.Essence, d.BossEssence, d.Xp);
    }

    public R.DungeonCheckpoint ToState()
    {
        var f = Figures;
        return new(Seed, new R.RngState(Rng.S0, Rng.S1, Rng.S2, Rng.S3), Here, Pool, FreeSurges, Hp, Wounds, Out, Cleared, Over,
            new R.RunFigures(f.End, f.RoomsCleared, f.Reward, f.BossReached, f.PoolUsed, f.FreeUsed, f.WindUsed, f.Downs, f.BossDowns, f.WoundsGained, f.BossWounds, f.HeroesOut, f.HpLost),
            Version, Visited, StartWounds, BossLoot, LastFightRoom, Essence, BossEssence, Xp);
    }
}

internal sealed record RuneData(int Serial, string Def, int Tier)
{
    public static RuneData From(R.Rune r) => new(r.Serial, r.Def, r.Tier);
    public R.Rune ToState() => new(Serial, Def, Tier);
}

internal sealed record AttributesData(int Might, int Agility, int Mind);
internal sealed record ArmorData(R.ArmorSlot Slot, ArmorFamily Family, int Tier);
internal sealed record ShieldData(int Tier);
internal sealed record WeaponData(R.WeaponType Type, int Tier);
internal sealed record StashData(RuneData[] Runes, int NextSerial = 1);
internal sealed record HeroData(int Level, int Xp = 0);

internal sealed record LoadoutData(string ClassId, int Level, AttributesData Attributes, ArmorData[] Armor, ShieldData? Shield, WeaponData? Weapon,
    Dictionary<R.ArmorSlot, RuneData> ArmorRunes, RuneData? WeaponRune, Dictionary<string, RuneData[]> PowerRunes, string[] Upgrades)
{
    public static LoadoutData From(R.Loadout l) => new(l.ClassId, l.Level, new AttributesData(l.Attributes.Might, l.Attributes.Agility, l.Attributes.Mind),
        [.. l.Armor.Select(a => new ArmorData(a.Slot, a.Family, a.Tier))], l.Shield is { } s ? new ShieldData(s.Tier) : null, l.Weapon is { } w ? new WeaponData(w.Type, w.Tier) : null,
        l.ArmorRunes.ToDictionary(kv => kv.Key, kv => RuneData.From(kv.Value)), l.WeaponRune is { } r ? RuneData.From(r) : null,
        l.PowerRunes.ToDictionary(kv => kv.Key, kv => kv.Value.Select(RuneData.From).ToArray()), [.. l.Upgrades]);

    public R.Loadout ToState() => new(ClassId, Level, new HeroAttributes(Attributes.Might, Attributes.Agility, Attributes.Mind),
        [.. Armor.Select(a => new R.ArmorPiece(a.Slot, a.Family, a.Tier))], Shield is { } s ? new R.Shield(s.Tier) : null, Weapon is { } w ? new R.Weapon(w.Type, w.Tier) : null,
        ArmorRunes.ToImmutableDictionary(kv => kv.Key, kv => kv.Value.ToState()), WeaponRune?.ToState(),
        PowerRunes.ToImmutableDictionary(kv => kv.Key, kv => kv.Value.Select(r => r.ToState()).ToImmutableList()), [.. Upgrades]);
}

internal sealed record CampaignData(R.GameMode Mode, int HighestCleared, double Loot, double Essence, int[] Wounds, int Level = 0, bool VisitFeePaid = false,
    LoadoutData[]? Loadouts = null, StashData? Stash = null, int[]? FreeUndo = null, int RoomsCleared = 0, int WoundsTaken = 0,
    R.TownFacility Unlocked = R.TownFacility.All, R.TownFacility Quest = R.TownFacility.None, HeroData[]? Heroes = null, int[]? LevelsGained = null, long Seed = 0, int Entries = 0)
{
    public static CampaignData From(R.CampaignState c) => new(c.Mode, c.HighestCleared, c.Loot, c.Essence, c.Wounds, c.Level, c.VisitFeePaid,
        c.Loadouts?.Select(LoadoutData.From).ToArray(), c.Stash is { } s ? new StashData([.. s.Runes.Select(RuneData.From)], s.NextSerial) : null,
        c.FreeUndo, c.RoomsCleared, c.WoundsTaken, c.Unlocked, c.Quest, c.Heroes?.Select(h => new HeroData(h.Level, h.Xp)).ToArray(), c.LevelsGained, c.Seed, c.Entries);

    public R.CampaignState ToState() => new(Mode, HighestCleared, Loot, Essence, Wounds, Level, VisitFeePaid,
        Loadouts?.Select(l => l.ToState()).ToImmutableList(), Stash is { } s ? new R.Stash([.. s.Runes.Select(r => r.ToState())], s.NextSerial) : null,
        FreeUndo, RoomsCleared, WoundsTaken, Unlocked, Quest, Heroes?.Select(h => new R.HeroProgress(h.Level, h.Xp)).ToArray(), LevelsGained, Seed, Entries);
}
