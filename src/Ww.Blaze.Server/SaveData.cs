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

internal sealed record FiguresData(R.EndState End, int RoomsCleared, decimal Reward, bool BossReached, int PoolUsed, int FreeUsed, int WindUsed, int Downs, int BossDowns, int WoundsGained, int BossWounds, int HeroesOut, long HpLost);

internal sealed record DungeonData(long Seed, RngData Rng, string Here, int Pool, int FreeSurges, int[] Hp, int[] Wounds, bool[] Out, string[] Cleared, bool Over, FiguresData Figures, long Version,
    string[]? Visited = null, int[]? StartWounds = null, decimal BossLoot = 0, string? LastFightRoom = null, decimal Essence = 0, decimal BossEssence = 0, int[]? Xp = null, FightData? Fight = null)
{
    public static DungeonData From(R.DungeonCheckpoint d)
    {
        var f = d.Figures;
        return new(d.Seed, new RngData(d.Rng.S0, d.Rng.S1, d.Rng.S2, d.Rng.S3), d.Here, d.Pool, d.FreeSurges, d.Hp, d.Wounds, d.Out, d.Cleared, d.Over,
            new FiguresData(f.End, f.RoomsCleared, f.Reward, f.BossReached, f.PoolUsed, f.FreeUsed, f.WindUsed, f.Downs, f.BossDowns, f.WoundsGained, f.BossWounds, f.HeroesOut, f.HpLost),
            d.Version, d.Visited, d.StartWounds, d.BossLoot, d.LastFightRoom, d.Essence, d.BossEssence, d.Xp, d.Fight is { } fight ? FightData.From(fight) : null);
    }

    public R.DungeonCheckpoint ToState()
    {
        var f = Figures;
        return new(Seed, new R.RngState(Rng.S0, Rng.S1, Rng.S2, Rng.S3), Here, Pool, FreeSurges, Hp, Wounds, Out, Cleared, Over,
            new R.RunFigures(f.End, f.RoomsCleared, f.Reward, f.BossReached, f.PoolUsed, f.FreeUsed, f.WindUsed, f.Downs, f.BossDowns, f.WoundsGained, f.BossWounds, f.HeroesOut, f.HpLost),
            Version, Visited, StartWounds, BossLoot, LastFightRoom, Essence, BossEssence, Xp, Fight?.ToState());
    }
}

// ---- a fight in progress (review E1, mid-fight saves): the engine's FightState, field by field. Creatures are indexes in the fight, attacks indexes in their owner's list.

internal sealed record FightData(long Seed, string? CameFrom, FightStateData? State)
{
    public static FightData From(R.FightCheckpoint f) => new(f.Seed, f.CameFrom, f.State is { } s ? FightStateData.From(s) : null);
    public R.FightCheckpoint ToState() => new(Seed, CameFrom, State?.ToState());
}

internal sealed record PosData(int X, int Y)
{
    public static PosData From(R.Pos p) => new(p.X, p.Y);
    public R.Pos ToState() => new(X, Y);
}

internal sealed record TurnData(int Walked, bool Moved, bool Attacked, bool StandardUsed, bool MinorUsed, bool Dashed, string? PendingShift, int BotStage, int DiagK);

internal sealed record PromptData(int Id, int Reactor, string ReactionId, string Trigger, int? Attacker, int? Target, string? AttackId, int? D20)
{
    public static PromptData? From(R.ReactionPrompt? p) => p is null ? null : new(p.Id, p.Reactor, p.ReactionId, p.Trigger, p.Attacker, p.Target, p.AttackId, p.D20);
    public R.ReactionPrompt ToState() => new(Id, Reactor, ReactionId, Trigger, Attacker, Target, AttackId, D20);
}

/// <summary>A step-machine frame or a planned command: its kind, where it stands, and its values in the order the engine wrote them.</summary>
internal sealed record PackedData(string Kind, int State, int[] I, double[] D, string?[] S)
{
    public static PackedData From(R.Packed p) => new(p.Kind, p.State, p.I, p.D, p.S);
    public R.Packed ToState() => new(Kind, State, I, D, S);
}

internal sealed record FightStateData(RngData Rng, int[] Order, int Idx, int Round, int ClockRound, int ClockSeq, R.Outcome? Outcome, int? Current, TurnData Turn,
    int[] WindUsed, int SurgesLeft, int SurgesUsed, int Events, int PromptSeq, PromptData? Pending, PromptData? Trigger, UnitData[] Units, PackedData[] Frames, PackedData[] BotQueue,
    int[]? RevealedEnemies = null)
{
    public static FightStateData From(R.FightState s)
    {
        var t = s.Turn;
        return new(new RngData(s.Rng.S0, s.Rng.S1, s.Rng.S2, s.Rng.S3), s.Order, s.Idx, s.Round, s.ClockRound, s.ClockSeq, s.Outcome, s.Current,
            new TurnData(t.Walked, t.Moved, t.Attacked, t.StandardUsed, t.MinorUsed, t.Dashed, t.PendingShift, t.BotStage, t.DiagK), s.WindUsed, s.SurgesLeft, s.SurgesUsed,
            s.Events, s.PromptSeq, PromptData.From(s.Pending), PromptData.From(s.Trigger), [.. s.Units.Select(UnitData.From)], [.. s.Frames.Select(PackedData.From)], [.. s.BotQueue.Select(PackedData.From)],
            s.RevealedEnemies);
    }

    public R.FightState ToState() => new(new R.RngState(Rng.S0, Rng.S1, Rng.S2, Rng.S3), Order, Idx, Round, ClockRound, ClockSeq, Outcome, Current,
        new R.TurnRecord(Turn.Walked, Turn.Moved, Turn.Attacked, Turn.StandardUsed, Turn.MinorUsed, Turn.Dashed, Turn.PendingShift, Turn.BotStage, Turn.DiagK), WindUsed, SurgesLeft, SurgesUsed,
        Events, PromptSeq, Pending?.ToState(), Trigger?.ToState(), [.. Units.Select(u => u.ToState())], [.. Frames.Select(f => f.ToState())], [.. BotQueue.Select(f => f.ToState())],
        RevealedEnemies);
}

internal sealed record HitMarkData(int Unit, int Seq);
internal sealed record RoundUseData(string Id, int Round);
internal sealed record StatusSlotData(Status Status, int Source, bool AtWill);
internal sealed record StatusPenaltyData(Status Status, int Penalty);
internal sealed record OngoingSlotData(string Kind, int Value, int Source, bool AtWill);
internal sealed record BuffData(AllyEffectKind Kind, int Value, int Turns, int Source);
internal sealed record FocusData(int Value, int Owner, int ExpireAtOwnTurns);
internal sealed record ModifierData(int Bearer, string Aura);

/// <summary>A creature in the middle of a fight. The slot lists keep their free slots (null), which decide the order of saving throws and ongoing ticks.</summary>
internal sealed record UnitData(PosData Pos, int Hp, int Initiative, int DamageDealt, int DamageTaken, int LastTurnSeq, int ConditionalTurnSeq, int AnyReactionRound,
    bool CounterArmed, int TurnsTaken, bool DownedInFight, int[]? HeroesAliveAtDeath,
    string[] UsedEncounter, HitMarkData[] HitBy, RoundUseData[] ReactionRound, string[] UsedInFight, int[] AuraRuneFrom,
    StatusSlotData?[] Status, int[] StatusFree, Status[] Brief, StatusPenaltyData[] SavePenalty,
    OngoingSlotData?[] Ongoing, int[] OngoingFree, string[] OngoingBrief, BuffData[] Buffs, FocusData[] Focus, ModifierData[] Modifiers)
{
    public static UnitData From(R.UnitState u) => new(PosData.From(u.Pos), u.Hp, u.Initiative, u.DamageDealt, u.DamageTaken, u.LastTurnSeq, u.ConditionalTurnSeq, u.AnyReactionRound,
        u.CounterArmed, u.TurnsTaken, u.DownedInFight, u.HeroesAliveAtDeath,
        u.UsedEncounter, [.. u.HitBy.Select(h => new HitMarkData(h.Unit, h.Seq))], [.. u.ReactionRound.Select(r => new RoundUseData(r.Id, r.Round))], u.UsedInFight, u.AuraRuneFrom,
        [.. u.Status.Select(x => x is null ? null : new StatusSlotData(x.Status, x.Source, x.AtWill))], u.StatusFree, u.Brief, [.. u.SavePenalty.Select(p => new StatusPenaltyData(p.Status, p.Penalty))],
        [.. u.Ongoing.Select(x => x is null ? null : new OngoingSlotData(x.Kind, x.Value, x.Source, x.AtWill))], u.OngoingFree, u.OngoingBrief,
        [.. u.Buffs.Select(b => new BuffData(b.Kind, b.Value, b.Turns, b.Source))], [.. u.Focus.Select(f => new FocusData(f.Value, f.Owner, f.ExpireAtOwnTurns))],
        [.. u.Modifiers.Select(m => new ModifierData(m.Bearer, m.Aura))]);

    public R.UnitState ToState() => new(Pos.ToState(), Hp, Initiative, DamageDealt, DamageTaken, LastTurnSeq, ConditionalTurnSeq, AnyReactionRound,
        CounterArmed, TurnsTaken, DownedInFight, HeroesAliveAtDeath,
        UsedEncounter, [.. HitBy.Select(h => new R.HitMark(h.Unit, h.Seq))], [.. ReactionRound.Select(r => new R.RoundUse(r.Id, r.Round))], UsedInFight, AuraRuneFrom,
        [.. Status.Select(x => x is null ? null : new R.StatusSlot(x.Status, x.Source, x.AtWill))], StatusFree, Brief, [.. SavePenalty.Select(p => new R.StatusPenalty(p.Status, p.Penalty))],
        [.. Ongoing.Select(x => x is null ? null : new R.OngoingSlot(x.Kind, x.Value, x.Source, x.AtWill))], OngoingFree, OngoingBrief,
        [.. Buffs.Select(b => new R.BuffState(b.Kind, b.Value, b.Turns, b.Source))], [.. Focus.Select(f => new R.FocusState(f.Value, f.Owner, f.ExpireAtOwnTurns))],
        [.. Modifiers.Select(m => new R.ModifierRef(m.Bearer, m.Aura))]);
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
        new(ArmorRunes.ToImmutableDictionary(kv => kv.Key, kv => kv.Value.ToState())), WeaponRune?.ToState(),
        new(PowerRunes.ToImmutableDictionary(kv => kv.Key, kv => new R.ValueArray<R.Rune>(kv.Value.Select(r => r.ToState())))), [.. Upgrades]);
}

internal sealed record CampaignData(R.GameMode Mode, int HighestCleared, decimal Loot, decimal Essence, int[] Wounds, int Level = 0, bool VisitFeePaid = false,
    LoadoutData[]? Loadouts = null, StashData? Stash = null, int[]? FreeUndo = null, int RoomsCleared = 0, int WoundsTaken = 0,
    R.TownFacility Unlocked = R.TownFacility.All, R.TownFacility Quest = R.TownFacility.None, HeroData[]? Heroes = null, int[]? LevelsGained = null, long Seed = 0, int Entries = 0,
    Dictionary<string, int>? BestiaryKills = null)
{
    public static CampaignData From(R.CampaignState c) => new(c.Mode, c.HighestCleared, c.Loot, c.Essence, c.Wounds.ToArray(), c.Level, c.VisitFeePaid,
        c.Loadouts?.Select(LoadoutData.From).ToArray(), c.Stash is { } s ? new StashData([.. s.Runes.Select(RuneData.From)], s.NextSerial) : null,
        c.FreeUndo?.ToArray(), c.RoomsCleared, c.WoundsTaken, c.Unlocked, c.Quest, c.Heroes?.Select(h => new HeroData(h.Level, h.Xp)).ToArray(), c.LevelsGained?.ToArray(), c.Seed, c.Entries,
        c.BestiaryKills is null ? null : new Dictionary<string, int>(c.BestiaryKills));

    public R.CampaignState ToState() => new(Mode, HighestCleared, Loot, Essence, Wounds, Level, VisitFeePaid,
        Loadouts is null ? null : new R.ValueArray<R.Loadout>(Loadouts.Select(l => l.ToState())), Stash is { } s ? new R.Stash([.. s.Runes.Select(r => r.ToState())], s.NextSerial) : null,
        FreeUndo, RoomsCleared, WoundsTaken, Unlocked, Quest, Heroes?.Select(h => new R.HeroProgress(h.Level, h.Xp)).ToArray(), LevelsGained, Seed, Entries,
        BestiaryKills is null ? null : new R.ValueMap<string, int>(BestiaryKills));
}
