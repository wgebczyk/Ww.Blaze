using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>Where the player is, as the session works it out from its state (A1 steps 4 and 5). One derivation: the wire name and the campaign's mode both come from it.</summary>
internal enum SessionMode { Menu, World, Town, Temple, PartyHall, Forge, Stash, LevelUp, HeroJoins, Epilogue, Dungeon, Result, Combat }

/// <summary>
/// What the session holds in memory for the player (A1 step 5). Which of these are set says where the player is (<see cref="Mode"/>):
/// a fight on screen, a level in progress (campaign or sandbox), or a campaign between levels; none of them is the menu.
/// The fight lives in <see cref="FightController"/>, which owns its timer; it is read here.
/// </summary>
internal sealed class SessionState(FightController combat)
{
    public R.Encounter? Fight => combat.Current;

    /// <summary>The level in progress; it stays after it ended, on the result screen, until the player continues.</summary>
    public R.DungeonState? Dungeon { get; set; }

    public PartySpec? Party { get; set; }

    public LevelSpec? Level { get; set; }

    /// <summary>Set when the player is in a campaign (M4); null in a sandbox level or fight.</summary>
    public R.CampaignState? Campaign { get; set; }

    /// <summary>The campaign and its party, which a campaign route's guard has checked are there (A1 5.1). Ends the <c>!</c>s in the handlers: a broken invariant
    /// fails here, with a clear message, and the session answers InternalError and reloads (<see cref="PlayerSession"/>).</summary>
    public (R.CampaignState Campaign, PartySpec Party) RequireCampaign() =>
        Campaign is { } c && Party is { } p ? (c, p) : throw new InvalidOperationException($"No campaign in memory ({Mode}): a route let a campaign message through without one.");

    /// <summary>What the arrival in the current town visit cost (shown in the temple).</summary>
    public decimal FeePaid { get; set; }

    public SessionMode Mode => Fight is not null ? SessionMode.Combat
        : Dungeon is not null ? (Dungeon.Phase == R.DungeonPhase.Over ? SessionMode.Result : SessionMode.Dungeon)
        : Campaign?.Mode switch
        {
            R.GameMode.World => SessionMode.World,
            R.GameMode.Town => SessionMode.Town,
            R.GameMode.Temple => SessionMode.Temple,
            R.GameMode.PartyHall => SessionMode.PartyHall,
            R.GameMode.Forge => SessionMode.Forge,
            R.GameMode.Stash => SessionMode.Stash,
            R.GameMode.LevelUp => SessionMode.LevelUp,
            R.GameMode.HeroJoins => SessionMode.HeroJoins,
            R.GameMode.Epilogue => SessionMode.Epilogue,
            _ => SessionMode.Menu,
        };

    /// <summary>The campaign's mode for a level in progress (map, fight, result); null outside a level.</summary>
    public R.GameMode? RunMode => Mode switch
    {
        SessionMode.Combat when Dungeon is not null => R.GameMode.Combat,
        SessionMode.Result => R.GameMode.LevelResult,
        SessionMode.Dungeon => R.GameMode.Dungeon,
        _ => null,
    };
}
