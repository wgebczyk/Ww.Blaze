namespace Ww.Blaze.Client.Avalonia.Interaction;

/// <summary>The buttons of the level result (M3.7): the secondary one (when there is one) and the primary next step.</summary>
public interface ILevelResultActions
{
    void SecondaryClicked();
    void PrimaryClicked();
}

/// <summary>What the player can do on the Dungeon screen (M3.5). The controls raise these and know nothing else; the live presenter implements them.</summary>
public interface IDungeonActions
{
    /// <summary>A room on the map was clicked (or reached with W, A, S, D).</summary>
    void RoomClicked(string roomId);

    /// <summary>The Spend surges button: opens or closes the hero picker.</summary>
    void SpendSurgesToggled();

    /// <summary>A hero was chosen in the picker.</summary>
    void SurgeHeroClicked(int hero);

    /// <summary>Leave level: the first click asks to confirm (the loot at stake is shown), the second leaves.</summary>
    void LeaveClicked();

    /// <summary>The result screen: back to the sandbox (a new sandbox level, same level and party).</summary>
    void ContinueClicked();

    /// <summary>The result screen: the next level (the level after the one just played), same party.</summary>
    void NextLevelClicked();

    /// <summary>Gate warning: Enter the boss room (the one primary).</summary>
    void GateEnterClicked();

    /// <summary>Gate warning: Spend surges first (closes the warning and opens the picker).</summary>
    void GateSurgesClicked();

    /// <summary>Gate warning: Leave the level (the first click asks to confirm, the second leaves).</summary>
    void GateLeaveClicked();

    /// <summary>Gate warning: close it without doing anything (Esc, or a click outside).</summary>
    void GateClosed();
}
