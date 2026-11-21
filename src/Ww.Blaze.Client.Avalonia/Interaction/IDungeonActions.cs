namespace Ww.Blaze.Client.Avalonia.Interaction;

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

    /// <summary>The button of the level-over panel.</summary>
    void ContinueClicked();
}
