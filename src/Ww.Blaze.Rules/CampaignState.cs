using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>The screens of the game as a server-side state machine (architecture 6.2). The hero sheet is an overlay in every mode, not a mode. LevelUp follows a completed level (M5.3).</summary>
public enum GameMode { Menu, World, Dungeon, Combat, LevelResult, Town, Temple, PartyHall, Forge, Stash, LevelUp, HeroJoins, Epilogue }

/// <summary>How a level ended, as the campaign needs it (from the dungeon state's figures).</summary>
/// <param name="Completed">The boss fell. A level the party left or fell in is not completed.</param>
/// <param name="KeptLoot">What the party keeps: all of it when completed, half otherwise (dungeon-runs.md 11.3).</param>
/// <param name="Wounds">Each hero's Wounds after the level (the starting Wounds plus the new ones).</param>
/// <param name="KeptEssence">The essence the party keeps, by the same rule as the loot (M4 follow-up: essence income).</param>
public sealed record LevelOutcome(int Level, bool Completed, double KeptLoot, int[] Wounds, double KeptEssence = 0, int Rooms = 0);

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
/// <param name="FreeUndo">Per hero, the points of the last level-up that can be re-spent free in the party hall until the next level is entered (rules.md 5.2). Null or 0 when there are none; the level-up screen (M5.3) sets it.</param>
public sealed record CampaignState(GameMode Mode, int HighestCleared, double Loot, double Essence, int[] Wounds, int Level = 0, bool VisitFeePaid = false,
    System.Collections.Immutable.ImmutableList<Loadout>? Loadouts = null, Stash? Stash = null, int[]? FreeUndo = null, int RoomsCleared = 0, int WoundsTaken = 0)
{
    public const int LastLevel = 30;
    public const int MaxWounds = 3;

    /// <summary>A new world: the party at level 1 in the prologue, standing in the world map.</summary>
    public static CampaignState New(int heroes) => new(GameMode.World, 0, 0, 0, new int[heroes]);

    public int NextLevel => HighestCleared + 1;
    public bool Finished => HighestCleared >= LastLevel;

    /// <summary>A dungeon opens when the final boss before it has fallen; the prologue is open from the start (dungeon-runs.md 11.1).</summary>
    public bool DungeonOpen(string dungeonId)
    {
        int i = ContentIds.Dungeons.ToList().FindIndex(d => d.Id == dungeonId);
        if (i < 0) return false;
        return i == 0 || HighestCleared >= ContentIds.Dungeons[i - 1].LastLevel;
    }

    /// <summary>The levels the party may enter now: only the next one, and only when its dungeon is open (it always is: the next level follows the last one cleared).</summary>
    public bool CanEnter(int level) => level == NextLevel && level <= LastLevel && DungeonOpen(ContentIds.DungeonOfLevel(level).Id);

    public int TotalWounds => Wounds.Sum();
}

/// <summary>What happened to a command: the new state, or why not.</summary>
public sealed record CampaignStep(CampaignState State, CampaignRefusal Refusal = CampaignRefusal.None, bool Checkpoint = false)
{
    public bool Ok => Refusal == CampaignRefusal.None;
}

public enum CampaignRefusal { None, WrongMode, LevelNotAvailable, BadOutcome, UnknownScreen, UnknownHero, NothingToCure, CannotAfford, NothingToChange, BadAttributes }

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
        [GameMode.LevelResult] = [GameMode.World, GameMode.LevelUp, GameMode.Epilogue],
        [GameMode.Epilogue] = [GameMode.World],
        [GameMode.LevelUp] = [GameMode.World, GameMode.HeroJoins],
        [GameMode.HeroJoins] = [GameMode.World],
        [GameMode.Town] = [GameMode.World, GameMode.Menu, GameMode.Temple, GameMode.PartyHall, GameMode.Forge, GameMode.Stash],
        [GameMode.Temple] = [GameMode.Town],
        [GameMode.PartyHall] = [GameMode.Town],
        [GameMode.Forge] = [GameMode.Town],
        [GameMode.Stash] = [GameMode.Town],
    };

    /// <summary>Is the move from one mode to another one of the legal edges?</summary>
    public static bool IsLegal(GameMode from, GameMode to) => Edges[from].Contains(to);

    /// <summary>The visit fee: the factor times the level-typical creature cost of the level the party is at (boss-and-town.md 3.2, factor 1.5 by default).</summary>
    public static double VisitFee(int level, double factor = 1.5) => factor * Baseline.Cost(Math.Max(1, level));

    private static CampaignStep Refuse(CampaignState s, CampaignRefusal why) => new(s, why);

    private static CampaignStep Go(CampaignState s, GameMode to, CampaignState next, bool checkpoint = false) =>
        IsLegal(s.Mode, to) ? new(next with { Mode = to }, CampaignRefusal.None, checkpoint) : Refuse(s, CampaignRefusal.WrongMode);

    /// <summary>The world map to the main menu (also from the town).</summary>
    public static CampaignStep OpenMenu(CampaignState s) => Go(s, GameMode.Menu, s with { VisitFeePaid = false });

    /// <summary>The main menu back to the world map (Continue or New game).</summary>
    public static CampaignStep CloseMenu(CampaignState s) => Go(s, GameMode.World, s);

    /// <summary>World map to a dungeon level. Only the next level of an open dungeon.</summary>
    public static CampaignStep EnterLevel(CampaignState s, int level)
    {
        if (s.Mode != GameMode.World) return Refuse(s, CampaignRefusal.WrongMode);
        if (!s.CanEnter(level)) return Refuse(s, CampaignRefusal.LevelNotAvailable);
        return Go(s, GameMode.Dungeon, s with { Level = level, FreeUndo = null });   // entering a level ends the free undo
    }

    /// <summary>Dungeon map to a fight (a room, or the boss).</summary>
    public static CampaignStep StartFight(CampaignState s) => Go(s, GameMode.Combat, s);

    /// <summary>A fight won with the level still going: back to the map.</summary>
    public static CampaignStep EndFight(CampaignState s) => Go(s, GameMode.Dungeon, s);

    /// <summary>The level ended (boss fell, party fell, party left, nobody can go on), from the map or from the last fight. The result screen follows; nothing is applied until Continue.</summary>
    public static CampaignStep EndLevel(CampaignState s) => Go(s, GameMode.LevelResult, s, checkpoint: true);

    /// <summary>Continue on the result screen: the outcome is applied (loot kept, Wounds carried, progress if completed) and the world map shows.</summary>
    public static CampaignStep Continue(CampaignState s, LevelOutcome outcome)
    {
        if (s.Mode != GameMode.LevelResult) return Refuse(s, CampaignRefusal.WrongMode);
        if (outcome.Level != s.Level || outcome.Wounds.Length != s.Wounds.Length || outcome.KeptLoot < 0 || outcome.KeptEssence < 0
            || outcome.Wounds.Any(w => w is < 0 or > CampaignState.MaxWounds)) return Refuse(s, CampaignRefusal.BadOutcome);
        var next = s with
        {
            Level = 0,
            Loot = s.Loot + outcome.KeptLoot,
            Essence = s.Essence + outcome.KeptEssence,
            Wounds = [.. outcome.Wounds],
            HighestCleared = outcome.Completed ? Math.Max(s.HighestCleared, outcome.Level) : s.HighestCleared,
            RoomsCleared = s.RoomsCleared + Math.Max(0, outcome.Rooms),
            WoundsTaken = s.WoundsTaken + outcome.Wounds.Zip(s.Wounds, (now, was) => Math.Max(0, now - was)).Sum(),   // Wounds gained in the level, whatever the temple cures later
        };
        // the last boss of the last dungeon ends the game: the epilogue, then the world map with every dungeon open
        if (outcome.Completed && next.Finished && !s.Finished) return Go(s, GameMode.Epilogue, next, checkpoint: true);
        // a completed level levels the party up (M5.3): its 3 points are placed as the build's shape carries them and can be moved free until the next level is entered
        if (outcome.Completed && !next.Finished)
            return Go(s, GameMode.LevelUp, next with { FreeUndo = [.. next.Wounds.Select(_ => 3)] }, checkpoint: true);
        return Go(s, GameMode.World, next, checkpoint: true);
    }

    /// <summary>Confirm or Decide later on the level-up screen: back to the world map. The free undo stays until the next level is entered; an upgrade pick left open is offered again after the next completed level.</summary>
    public static CampaignStep FinishLevelUp(CampaignState s, bool heroJoins = false) =>
        s.Mode == GameMode.LevelUp ? Go(s, heroJoins ? GameMode.HeroJoins : GameMode.World, s, checkpoint: true) : Refuse(s, CampaignRefusal.WrongMode);

    /// <summary>Leaving the epilogue (M5.5): the world map, where every dungeon is cleared. What comes after the ending is decision D14.</summary>
    public static CampaignStep FinishEpilogue(CampaignState s) => s.Mode == GameMode.Epilogue ? Go(s, GameMode.World, s, checkpoint: true) : Refuse(s, CampaignRefusal.WrongMode);

    /// <summary>The prologue's "a hero joins" screen is done (M5.4): on to the world map, where the next prologue level waits.</summary>
    public static CampaignStep FinishHeroJoins(CampaignState s) => s.Mode == GameMode.HeroJoins ? Go(s, GameMode.World, s, checkpoint: true) : Refuse(s, CampaignRefusal.WrongMode);

    /// <summary>A hero joins the party: his Wounds and free undo start at 0. The loadout is added by the caller (the party spec is not part of the campaign).</summary>
    public static CampaignState AddHero(CampaignState s) => s with { Wounds = [.. s.Wounds, 0], FreeUndo = s.FreeUndo is null ? null : [.. s.FreeUndo, 0] };

    /// <summary>World map to the town. The visit fee is paid on arrival, as far as the party's loot reaches (a broke party must still be able to come home: the fee never blocks the way).</summary>
    public static CampaignStep EnterTown(CampaignState s, double fee)
    {
        if (fee < 0) return Refuse(s, CampaignRefusal.BadOutcome);
        double paid = Math.Min(fee, s.Loot);
        return Go(s, GameMode.Town, s with { Loot = s.Loot - paid, VisitFeePaid = true }, checkpoint: true);
    }

    /// <summary>Town to the world map.</summary>
    public static CampaignStep LeaveTown(CampaignState s) => Go(s, GameMode.World, s with { VisitFeePaid = false }, checkpoint: true);

    /// <summary>The price of curing one Wound: the factor times the level-typical creature cost (boss-and-town.md 3, factor 0.5), rounded to whole loot.</summary>
    public static double CureFee(int level, double factor = 0.5) => Math.Max(1, Math.Round(factor * Baseline.Cost(Math.Max(1, level)), MidpointRounding.AwayFromZero));   // whole loot, so rows and totals add up on screen

    /// <summary>In the temple: cures every Wound of one hero for <paramref name="pricePerWound"/> each. Refused when the hero is healthy or the party cannot pay (nothing changes).</summary>
    public static CampaignStep Cure(CampaignState s, int hero, double pricePerWound)
    {
        if (s.Mode != GameMode.Temple) return Refuse(s, CampaignRefusal.WrongMode);
        if (hero < 0 || hero >= s.Wounds.Length) return Refuse(s, CampaignRefusal.UnknownHero);
        if (s.Wounds[hero] == 0) return Refuse(s, CampaignRefusal.NothingToCure);
        double cost = pricePerWound * s.Wounds[hero];
        if (cost > s.Loot) return Refuse(s, CampaignRefusal.CannotAfford);
        var wounds = (int[])s.Wounds.Clone();
        wounds[hero] = 0;
        return new(s with { Loot = s.Loot - cost, Wounds = wounds }, CampaignRefusal.None, Checkpoint: true);
    }

    /// <summary>In the temple: cures every Wound of the party at once (the price is the same as curing each hero).</summary>
    public static CampaignStep CureAll(CampaignState s, double pricePerWound)
    {
        if (s.Mode != GameMode.Temple) return Refuse(s, CampaignRefusal.WrongMode);
        if (s.TotalWounds == 0) return Refuse(s, CampaignRefusal.NothingToCure);
        double cost = pricePerWound * s.TotalWounds;
        if (cost > s.Loot) return Refuse(s, CampaignRefusal.CannotAfford);
        return new(s with { Loot = s.Loot - cost, Wounds = new int[s.Wounds.Length] }, CampaignRefusal.None, Checkpoint: true);
    }

    /// <summary>The respec price per hero (rules.md 5.2): 1.5 times the level-typical creature cost, whole loot.</summary>
    public static double RespecFee(int level, double factor = 1.5) => Respec.Price(level, factor);

    /// <summary>
    /// In the party hall: gives one hero new attributes. <paramref name="next"/> is his loadout with the new attributes, <paramref name="moved"/> the points that changed place. It is free when the hero's free undo
    /// covers every moved point, otherwise it costs <paramref name="price"/>; the free undo of the hero is spent either way. Refused for a bad distribution, no change, or a party that cannot pay (nothing changes).
    /// </summary>
    public static CampaignStep ApplyRespec(CampaignState s, int hero, Loadout next, int moved, double price)
    {
        if (s.Mode is not (GameMode.PartyHall or GameMode.LevelUp)) return Refuse(s, CampaignRefusal.WrongMode);
        if (s.Loadouts is null || hero < 0 || hero >= s.Wounds.Length || hero >= s.Loadouts.Count) return Refuse(s, CampaignRefusal.UnknownHero);
        if (moved <= 0) return Refuse(s, CampaignRefusal.NothingToChange);
        bool free = s.FreeUndo is { } f && hero < f.Length && f[hero] >= moved;
        double cost = free ? 0 : price;
        if (s.Mode == GameMode.LevelUp && !free) return Refuse(s, CampaignRefusal.CannotAfford);   // the level-up screen moves the new points only; anything more is the party hall's
        if (cost > s.Loot) return Refuse(s, CampaignRefusal.CannotAfford);
        int[]? undo = s.FreeUndo is null ? null : [.. s.FreeUndo];
        if (undo is not null && hero < undo.Length) undo[hero] = 0;
        return new(s with { Loot = s.Loot - cost, Loadouts = s.Loadouts.SetItem(hero, next), FreeUndo = undo }, CampaignRefusal.None, Checkpoint: true);
    }

    /// <summary>Town to one of its screens (temple, party hall, forge, stash), or back to the town from it.</summary>
    public static CampaignStep OpenTownScreen(CampaignState s, GameMode screen)
    {
        if (screen is not (GameMode.Temple or GameMode.PartyHall or GameMode.Forge or GameMode.Stash)) return Refuse(s, CampaignRefusal.UnknownScreen);
        return Go(s, screen, s);
    }

    public static CampaignStep CloseTownScreen(CampaignState s) => Go(s, GameMode.Town, s);
}
