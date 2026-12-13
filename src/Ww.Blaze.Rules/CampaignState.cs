using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>The screens of the game as a server-side state machine (architecture 6.2). The hero sheet is an overlay in every mode, not a mode. LevelUp follows a completed level (M5.3).</summary>
public enum GameMode { Menu, World, Dungeon, Combat, LevelResult, Town, Temple, PartyHall, Forge, Stash, LevelUp, HeroJoins, Epilogue }

/// <summary>A hero's level and the XP inside it, as the campaign keeps them (plan M6.2).</summary>
public sealed record HeroProgress(int Level, int Xp = 0);

/// <summary>How a level ended, as the campaign needs it (from the dungeon state's figures).</summary>
/// <param name="Completed">The boss fell. A level the party left or fell in is not completed.</param>
/// <param name="KeptLoot">What the party keeps: all of it when completed, half otherwise (dungeon-runs.md 11.3).</param>
/// <param name="Wounds">Each hero's Wounds after the level (the starting Wounds plus the new ones).</param>
/// <param name="KeptEssence">The essence the party keeps, by the same rule as the loot (M4 follow-up: essence income).</param>
public sealed record LevelOutcome(int Level, bool Completed, decimal KeptLoot, int[] Wounds, decimal KeptEssence = 0, int Rooms = 0, int[]? Xp = null);

/// <summary>The town's places that are locked until their prologue quest is done (dungeon-runs.md 10). The stash is always open.</summary>
[Flags]
public enum TownFacility { None = 0, Temple = 1, Forge = 2, PartyHall = 4, All = 7 }

/// <summary>
/// What the campaign remembers between levels (plan M4.1): how far the party has come, the money, the Wounds and the screen it is on.
/// Immutable; <see cref="CampaignMachine"/> makes the next one. Hero HP is not here: it is restored between levels.
/// </summary>
/// <param name="HighestCleared">The highest level completed (0 at the start). The next level to play is one more.</param>
/// <param name="Wounds">One entry per hero, 0 to 3.</param>
/// <param name="Level">The level being played (Dungeon, Combat, LevelResult); 0 elsewhere.</param>
/// <param name="VisitFeePaid">The fee of the current town visit is paid (town and its screens).</param>
/// <param name="Loadouts">One per hero (M4.5): gear, runes, upgrade picks. Null until the session first needs them.</param>
/// <param name="Stash">The runes the player owns and has not socketed (M4.5). Null until needed.</param>
/// <param name="Unlocked">The town places that are open. A new world has none; a world past the prologue has all (also the default, so a save from before the quests keeps every place).</param>
/// <param name="Quest">The prologue quest being played (the place it unlocks); none outside a quest.</param>
/// <param name="Seed">The world's seed (A4): every level's seed comes from it (<see cref="LevelSeed"/>), so a campaign can be played again from its seed and its commands. 0 is no seed yet: the session gives one.</param>
/// <param name="Entries">How many times the party entered a level (a dungeon level or a quest): a level played again gets a new map and new rolls.</param>
public sealed record CampaignState(GameMode Mode, int HighestCleared, decimal Loot, decimal Essence, ValueArray<int> Wounds, int Level = 0, bool VisitFeePaid = false,
    ValueArray<Loadout>? Loadouts = null, Stash? Stash = null, ValueArray<int>? FreeUndo = null, int RoomsCleared = 0, int WoundsTaken = 0,
    TownFacility Unlocked = TownFacility.All, TownFacility Quest = TownFacility.None, ValueArray<HeroProgress>? Heroes = null, ValueArray<int>? LevelsGained = null, long Seed = 0, int Entries = 0,
    ValueMap<string, int>? BestiaryKills = null)
{
    public const int LastLevel = 30;
    public const int MaxWounds = 3;

    /// <summary>The prologue's levels 2 to 4 are quests played from the town, in any order (dungeon-runs.md 10).</summary>
    public static bool IsQuestLevel(int level) => level is >= 2 and <= Prologue.LastLevel - 1;

    /// <summary>A new world: the party at level 1 in the prologue, standing in the world map, the town's places still locked.</summary>
    public static CampaignState New(int heroes) => new(GameMode.World, 0, 0, 0, new int[heroes], Unlocked: TownFacility.None);

    public int NextLevel => HighestCleared + 1;

    /// <summary>The seed of the level being played: from the world's seed, the level and the entry that opened it (A4). The same for a run picked up again; new for each entry.</summary>
    public long LevelSeed => Rng.Derive(Seed, Level, Entries);

    /// <summary>One entry for every hero (a hero is a place in <see cref="Wounds"/>). A save from before hero levels gives each what the next dungeon level expects, the part of a level as XP.</summary>
    public HeroProgress[] HeroProgresses()
    {
        if (Heroes is { } h && h.Length == Wounds.Length) return h.ToArray();
        double expected = Math.Min(Progression.ExpectedLevel(Math.Min(NextLevel, LastLevel)), Progression.MaxHeroLevel);
        int level = (int)expected;
        var fresh = new HeroProgress(level, (int)((expected - level) * Progression.XpToNext(level)));
        return [.. Wounds.Select((_, i) => Heroes is { } had && i < had.Length ? had[i] : fresh)];
    }

    public int[] HeroLevels() => [.. HeroProgresses().Select(h => h.Level)];
    public bool Finished => HighestCleared >= LastLevel;

    /// <summary>The prologue is going on and a quest is left: the party cannot leave the town yet.</summary>
    public bool QuestsOpen => HighestCleared < Prologue.LastLevel && Unlocked != TownFacility.All;

    /// <summary>Wounds, loot and the visit fee count once the temple is open (in the prologue); after it they always do.</summary>
    public bool WoundsCount => HighestCleared >= Prologue.LastLevel || Unlocked.HasFlag(TownFacility.Temple);

    /// <summary>A dungeon opens when the final boss before it has fallen; the prologue is open from the start (dungeon-runs.md 11.1).</summary>
    public bool DungeonOpen(string dungeonId)
    {
        int i = ContentIds.Dungeons.ToList().FindIndex(d => d.Id == dungeonId);
        if (i < 0) return false;
        return i == 0 || HighestCleared >= ContentIds.Dungeons[i - 1].LastLevel;
    }

    /// <summary>A level cleared before that can be played again (M6.5): any one after the prologue.</summary>
    public bool IsReplay(int level) => level > Prologue.LastLevel && level <= HighestCleared;

    /// <summary>The levels the party may enter from the world map: the next one, or a cleared one again, in an open dungeon. The prologue quests are entered from the town.</summary>
    public bool CanEnter(int level) => level >= 1 && level <= LastLevel && (IsReplay(level) || level == NextLevel && !IsQuestLevel(level)) && DungeonOpen(ContentIds.DungeonOfLevel(level).Id);

    public int TotalWounds => Wounds.Sum();
}

/// <summary>What happened to a command: the new state, or why not.</summary>
public sealed record CampaignStep(CampaignState State, CampaignRefusal Refusal = CampaignRefusal.None, bool Checkpoint = false)
{
    public bool Ok => Refusal == CampaignRefusal.None;
}

public enum CampaignRefusal { None, WrongMode, LevelNotAvailable, BadOutcome, UnknownScreen, UnknownHero, NothingToCure, CannotAfford, NothingToChange, BadAttributes, Locked, QuestsOpen }

/// <summary>
/// Every legal move between modes, and nothing else (architecture 6.2: the client cannot skip a mode). A refused command returns the state unchanged.
/// Checkpoints (architecture 6.3) are asked for on entering the town and when a level ends; the dungeon's own checkpoints stay in <see cref="DungeonState"/>.
/// <code>
/// Menu ⇄ World ⇄ Town ⇄ { Temple, PartyHall, Forge, Stash }          (Menu from World or Town)
/// World → Dungeon ⇄ Combat → LevelResult → World
/// </code>
/// </summary>
public static class CampaignMachine
{
    private static readonly IReadOnlyDictionary<GameMode, GameMode[]> Edges = new Dictionary<GameMode, GameMode[]>
    {
        [GameMode.Menu] = [GameMode.World],
        [GameMode.World] = [GameMode.Menu, GameMode.Dungeon, GameMode.Town],
        [GameMode.Dungeon] = [GameMode.Combat, GameMode.LevelResult],
        [GameMode.Combat] = [GameMode.Dungeon, GameMode.LevelResult],
        [GameMode.LevelResult] = [GameMode.World, GameMode.LevelUp, GameMode.HeroJoins, GameMode.Epilogue, GameMode.Town],
        [GameMode.Epilogue] = [GameMode.World],
        [GameMode.LevelUp] = [GameMode.World, GameMode.HeroJoins, GameMode.Town],
        [GameMode.HeroJoins] = [GameMode.World, GameMode.LevelUp, GameMode.Town],
        [GameMode.Town] = [GameMode.World, GameMode.Menu, GameMode.Temple, GameMode.PartyHall, GameMode.Forge, GameMode.Stash, GameMode.Dungeon],
        [GameMode.Temple] = [GameMode.Town],
        [GameMode.PartyHall] = [GameMode.Town],
        [GameMode.Forge] = [GameMode.Town],
        [GameMode.Stash] = [GameMode.Town],
    };

    /// <summary>Is the move from one mode to another one of the legal edges?</summary>
    public static bool IsLegal(GameMode from, GameMode to) => Edges[from].Contains(to);

    /// <summary>The visit fee: the factor times the level-typical creature cost of the level the party is at (boss-and-town.md 3.2, factor 1.5 by default).</summary>
    public static decimal VisitFee(int level, double factor = 1.5) => Money.Of(factor * Baseline.Cost(Math.Max(1, level)));

    private static CampaignStep Refuse(CampaignState s, CampaignRefusal why) => new(s, why);

    private static CampaignStep Go(CampaignState s, GameMode to, CampaignState next, bool checkpoint = false) =>
        IsLegal(s.Mode, to) ? new(next with { Mode = to }, CampaignRefusal.None, checkpoint) : Refuse(s, CampaignRefusal.WrongMode);

    /// <summary>The world map to the main menu (also from the town).</summary>
    public static CampaignStep OpenMenu(CampaignState s) => Go(s, GameMode.Menu, s);

    /// <summary>The main menu back to the world map (Continue or New game).</summary>
    public static CampaignStep CloseMenu(CampaignState s) => Go(s, GameMode.World, s);

    /// <summary>World map to a dungeon level: the next one, or a cleared one again.</summary>
    public static CampaignStep EnterLevel(CampaignState s, int level)
    {
        if (s.Mode != GameMode.World) return Refuse(s, CampaignRefusal.WrongMode);
        if (!s.CanEnter(level)) return Refuse(s, CampaignRefusal.LevelNotAvailable);
        return Go(s, GameMode.Dungeon, s with { Level = level, FreeUndo = null, VisitFeePaid = false, Entries = s.Entries + 1 });   // entering a level ends the free undo; the next town visit pays its fee again
    }

    /// <summary>Town to a prologue quest (levels 2 to 4, in any order): the quest is the place it unlocks. Only a place still locked, only while the prologue goes on. The quest is played at the level the party has reached, so its size and strength follow the heroes, not the place.</summary>
    public static CampaignStep EnterQuest(CampaignState s, TownFacility quest)
    {
        if (s.Mode != GameMode.Town) return Refuse(s, CampaignRefusal.WrongMode);
        if (quest is not (TownFacility.Temple or TownFacility.Forge or TownFacility.PartyHall) || s.Unlocked.HasFlag(quest) || !CampaignState.IsQuestLevel(s.NextLevel))
            return Refuse(s, CampaignRefusal.LevelNotAvailable);
        return Go(s, GameMode.Dungeon, s with { Level = s.NextLevel, Quest = quest, FreeUndo = null, VisitFeePaid = false, Entries = s.Entries + 1 });
    }

    /// <summary>Dungeon map to a fight (a room, or the boss).</summary>
    public static CampaignStep StartFight(CampaignState s) => Go(s, GameMode.Combat, s);

    /// <summary>A fight won with the level still going: back to the map.</summary>
    public static CampaignStep EndFight(CampaignState s) => Go(s, GameMode.Dungeon, s);

    /// <summary>The level ended (boss fell, party fell, party left, nobody can go on), from the map or from the last fight. The result screen follows; nothing is applied until Continue.</summary>
    public static CampaignStep EndLevel(CampaignState s) => Go(s, GameMode.LevelResult, s, checkpoint: true);

    /// <summary>What each hero gets from a level that ended, before it is banked: the result screen shows this, <see cref="Continue"/> applies it.</summary>
    public static XpAward[] XpAwards(CampaignState s, int level, bool completed, int[]? kills) =>
        [.. s.HeroProgresses().Select((h, i) =>
        {
            int fromKills = kills?[i] ?? 0;
            int bonus = completed ? Progression.ClearBonus(level, h.Level, level > s.HighestCleared) : 0;
            return new XpAward(fromKills, bonus, h.Level, Progression.Gain(new HeroXp(h.Level, h.Xp), fromKills + bonus));
        })];

    /// <summary>Continue on the result screen: the outcome is applied (loot kept, Wounds carried, progress if completed) and the world map shows.</summary>
    public static CampaignStep Continue(CampaignState s, LevelOutcome outcome)
    {
        if (s.Mode != GameMode.LevelResult) return Refuse(s, CampaignRefusal.WrongMode);
        if (outcome.Level != s.Level || outcome.Wounds.Length != s.Wounds.Length || outcome.KeptLoot < 0 || outcome.KeptEssence < 0
            || outcome.Wounds.Any(w => w is < 0 or > CampaignState.MaxWounds)
            || (outcome.Xp is { } xp && (xp.Length != s.Wounds.Length || xp.Any(x => x < 0)))) return Refuse(s, CampaignRefusal.BadOutcome);
        // XP is banked here and nowhere else: kills however the level ended, the bonus only for a cleared one (smaller on a repeat)
        var heroes = XpAwards(s, outcome.Level, outcome.Completed, outcome.Xp).Select(a => new HeroProgress(a.After.Level, a.After.Xp)).ToArray();
        var next = s with
        {
            Heroes = heroes,
            Level = 0,
            Quest = TownFacility.None,
            Unlocked = outcome.Completed ? s.Unlocked | s.Quest : s.Unlocked,   // a finished quest opens its place
            Loot = s.Loot + outcome.KeptLoot,
            Essence = s.Essence + outcome.KeptEssence,
            Wounds = [.. outcome.Wounds],
            HighestCleared = outcome.Completed ? Math.Max(s.HighestCleared, outcome.Level) : s.HighestCleared,
            RoomsCleared = s.RoomsCleared + Math.Max(0, outcome.Rooms),
            WoundsTaken = s.WoundsTaken + outcome.Wounds.Zip(s.Wounds, (now, was) => Math.Max(0, now - was)).Sum(),   // Wounds gained in the level, whatever the temple cures later
        };
        // the last boss of the last dungeon ends the game: the epilogue, then the world map with every dungeon open
        if (outcome.Completed && next.Finished && !s.Finished) return Go(s, GameMode.Epilogue, next, checkpoint: true);
        // the level-up screen shows only when a hero went up (M6.3): 3 points a level to place, free to move until the next level is entered
        int[] gained = [.. heroes.Zip(s.HeroProgresses(), (now, was) => now.Level - was.Level)];
        if (gained.Any(g => g > 0))
            return Go(s, GameMode.LevelUp, next with { LevelsGained = gained, FreeUndo = [.. gained.Select(g => 3 * g)] }, checkpoint: true);
        next = next with { LevelsGained = null };
        if (outcome.Completed && HeroIsDue(next)) return Go(s, GameMode.HeroJoins, next, checkpoint: true);
        var to = outcome.Completed ? After(next) : s.Quest != TownFacility.None ? GameMode.Town : GameMode.World;   // a quest is left from the town, so it ends there
        return Go(s, to, outcome.Completed && to == GameMode.Town ? next with { VisitFeePaid = true } : next, checkpoint: true);
    }

    /// <summary>After prologue levels 1 to 3 a hero joins (M5.4): the party is still short of what the next level is played with.</summary>
    public static bool HeroIsDue(CampaignState s) => s.HighestCleared is >= 1 and < Prologue.LastLevel - 1 && s.Wounds.Length < Prologue.PartySize(s.HighestCleared + 1);

    /// <summary>Where the party stands after a prologue level: in the town (level 1 brings it there; a quest is taken from there, and the last one shows its place open), on the world map from level 5 on.</summary>
    private static GameMode After(CampaignState s) => s.HighestCleared is >= 1 and < Prologue.LastLevel ? GameMode.Town : GameMode.World;

    /// <summary>Confirm or Decide later on the level-up screen: on to the town while prologue quests are left, otherwise the world map. The free undo stays until the next level is entered; an upgrade pick left open is offered again at the next level-up. Points not placed stay with the hero.</summary>
    public static CampaignStep FinishLevelUp(CampaignState s, bool heroJoins = false) =>
        s.Mode == GameMode.LevelUp ? Go(s, heroJoins ? GameMode.HeroJoins : After(s), s with { VisitFeePaid = After(s) == GameMode.Town }, checkpoint: true) : Refuse(s, CampaignRefusal.WrongMode);

    /// <summary>Leaving the epilogue (M5.5): the world map, where every dungeon is cleared. What comes after the ending is decision D14.</summary>
    public static CampaignStep FinishEpilogue(CampaignState s) => s.Mode == GameMode.Epilogue ? Go(s, GameMode.World, s, checkpoint: true) : Refuse(s, CampaignRefusal.WrongMode);

    /// <summary>The "a hero joins" screen is done (M5.4). A joiner above level 1 goes to the level-up screen, where their points and upgrade picks wait (they can be left for later); one at level 1 goes straight on.</summary>
    public static CampaignStep FinishHeroJoins(CampaignState s)
    {
        if (s.Mode != GameMode.HeroJoins) return Refuse(s, CampaignRefusal.WrongMode);
        int[] levels = s.HeroLevels();
        int gain = levels[^1] - 1;      // the joiner is the last hero
        if (gain <= 0) return Go(s, After(s), s with { VisitFeePaid = After(s) == GameMode.Town }, checkpoint: true);
        var gained = new int[levels.Length];
        var undo = new int[levels.Length];
        if (s.FreeUndo is { } had) had.AsSpan(0, Math.Min(had.Length, undo.Length)).CopyTo(undo);   // the others keep what they could still move
        gained[^1] = gain;
        undo[^1] = 3 * gain;
        return Go(s, GameMode.LevelUp, s with { LevelsGained = gained, FreeUndo = undo }, checkpoint: true);
    }

    /// <summary>A hero joins the party at the level of the campaign's milestone: Wounds, XP and free undo start at 0. The loadout is added by the caller (the party spec is not part of the campaign).</summary>
    public static CampaignState AddHero(CampaignState s) => s with { Wounds = [.. s.Wounds, 0], Heroes = [.. s.HeroProgresses(), new HeroProgress(Progression.RecruitLevel(s.HighestCleared))], FreeUndo = s.FreeUndo is null ? null : [.. s.FreeUndo, 0], LevelsGained = s.LevelsGained is null ? null : [.. s.LevelsGained, 0] };

    /// <summary>World map to the town. The visit fee is paid on arrival, as far as the party's loot reaches (a broke party must still be able to come home: the fee never blocks the way).</summary>
    public static CampaignStep EnterTown(CampaignState s, decimal fee)
    {
        if (s.Mode != GameMode.World) return Refuse(s, CampaignRefusal.WrongMode);   // the town is also reached from the prologue's screens, but through their own moves
        if (fee < 0) return Refuse(s, CampaignRefusal.BadOutcome);
        decimal paid = s.VisitFeePaid ? 0 : Math.Min(fee, s.Loot);   // one fee between two dungeon runs: coming back to the town before the next run is free
        return Go(s, GameMode.Town, s with { Loot = s.Loot - paid, VisitFeePaid = true }, checkpoint: true);
    }

    /// <summary>Town to the world map. The fee stays paid until the next dungeon level starts. Only from the square: the level-up, hero-joins and epilogue screens
    /// also lead to the world map, but through their own moves, so they cannot be skipped this way.</summary>
    public static CampaignStep LeaveTown(CampaignState s) =>
        s.Mode != GameMode.Town ? Refuse(s, CampaignRefusal.WrongMode)
        : s.QuestsOpen ? Refuse(s, CampaignRefusal.QuestsOpen)
        : Go(s, GameMode.World, s, checkpoint: true);

    /// <summary>The price of curing one Wound: the factor times the level-typical creature cost (boss-and-town.md 3, factor 0.5), rounded to whole loot.</summary>
    public static decimal CureFee(int level, double factor = 0.5) => Money.Of(Math.Max(1, Math.Round(factor * Baseline.Cost(Math.Max(1, level)), MidpointRounding.AwayFromZero)));   // whole loot, so rows and totals add up on screen

    /// <summary>In the temple: cures every Wound of one hero for <paramref name="pricePerWound"/> each. Refused when the hero is healthy or the party cannot pay (nothing changes).</summary>
    public static CampaignStep Cure(CampaignState s, int hero, decimal pricePerWound)
    {
        if (s.Mode != GameMode.Temple) return Refuse(s, CampaignRefusal.WrongMode);
        if (hero < 0 || hero >= s.Wounds.Length) return Refuse(s, CampaignRefusal.UnknownHero);
        if (s.Wounds[hero] == 0) return Refuse(s, CampaignRefusal.NothingToCure);
        decimal cost = pricePerWound * s.Wounds[hero];
        if (cost > s.Loot) return Refuse(s, CampaignRefusal.CannotAfford);
        return new(s with { Loot = s.Loot - cost, Wounds = s.Wounds.SetItem(hero, 0) }, CampaignRefusal.None, Checkpoint: true);
    }

    /// <summary>In the temple: cures every Wound of the party at once (the price is the same as curing each hero).</summary>
    public static CampaignStep CureAll(CampaignState s, decimal pricePerWound)
    {
        if (s.Mode != GameMode.Temple) return Refuse(s, CampaignRefusal.WrongMode);
        if (s.TotalWounds == 0) return Refuse(s, CampaignRefusal.NothingToCure);
        decimal cost = pricePerWound * s.TotalWounds;
        if (cost > s.Loot) return Refuse(s, CampaignRefusal.CannotAfford);
        return new(s with { Loot = s.Loot - cost, Wounds = new int[s.Wounds.Length] }, CampaignRefusal.None, Checkpoint: true);
    }

    /// <summary>The respec price per hero (rules.md 5.2): 1.5 times the level-typical creature cost, whole loot.</summary>
    public static decimal RespecFee(int level, double factor = 1.5) => Respec.Price(level, factor);

    /// <summary>
    /// In the party hall: gives one hero new attributes. <paramref name="next"/> is his loadout with the new attributes, <paramref name="moved"/> the points that changed place. It is free when the hero's free undo
    /// covers every moved point, otherwise it costs <paramref name="price"/>; moving spends the hero's free undo. Placing points not placed yet costs nothing and leaves the undo. Refused for a bad distribution, no change, or a party that cannot pay (nothing changes).
    /// </summary>
    public static CampaignStep ApplyRespec(CampaignState s, int hero, Loadout next, int moved, decimal price)
    {
        if (s.Mode is not (GameMode.PartyHall or GameMode.LevelUp) && !(moved <= 0 && CanPlacePoints(s.Mode))) return Refuse(s, CampaignRefusal.WrongMode);   // moving points is the hall's; placing new ones (M6.6) is the hero sheet's too
        if (s.Loadouts is null || hero < 0 || hero >= s.Wounds.Length || hero >= s.Loadouts.Count) return Refuse(s, CampaignRefusal.UnknownHero);
        bool places = next.Attributes.Sum > s.Loadouts[hero].Attributes.Sum;
        if (moved <= 0 && !places) return Refuse(s, CampaignRefusal.NothingToChange);
        bool free = moved <= 0 || (s.FreeUndo is { } f && hero < f.Length && f[hero] >= moved);
        decimal cost = free ? 0 : price;
        if (s.Mode == GameMode.LevelUp && !free) return Refuse(s, CampaignRefusal.CannotAfford);   // the level-up screen moves the new points only; anything more is the party hall's
        if (cost > s.Loot) return Refuse(s, CampaignRefusal.CannotAfford);
        int[]? undo = s.FreeUndo is null ? null : [.. s.FreeUndo];
        if (undo is not null && hero < undo.Length && moved > 0) undo[hero] = 0;
        return new(s with { Loot = s.Loot - cost, Loadouts = s.Loadouts.SetItem(hero, next), FreeUndo = undo }, CampaignRefusal.None, Checkpoint: true);
    }

    /// <summary>The modes where unspent points can be placed from the hero sheet: anywhere between dungeon levels.</summary>
    public static bool CanPlacePoints(GameMode mode) => mode is GameMode.World or GameMode.Town or GameMode.Temple or GameMode.PartyHall or GameMode.Forge or GameMode.Stash or GameMode.LevelUp;

    /// <summary>Town to one of its screens (temple, party hall, forge, stash), or back to the town from it.</summary>
    public static CampaignStep OpenTownScreen(CampaignState s, GameMode screen)
    {
        if (screen is not (GameMode.Temple or GameMode.PartyHall or GameMode.Forge or GameMode.Stash)) return Refuse(s, CampaignRefusal.UnknownScreen);
        var place = screen switch { GameMode.Temple => TownFacility.Temple, GameMode.Forge => TownFacility.Forge, GameMode.PartyHall => TownFacility.PartyHall, _ => TownFacility.None };
        if (s.Mode == GameMode.Town && !s.Unlocked.HasFlag(place)) return Refuse(s, CampaignRefusal.Locked);
        return Go(s, screen, s);
    }

    public static CampaignStep CloseTownScreen(CampaignState s) => Go(s, GameMode.Town, s);
}
