namespace Ww.Blaze.Client.Avalonia.Interaction;

/// <summary>
/// What the player can do on the combat screen (M2.10). The controls raise these and know nothing else; the live presenter implements them.
/// Squares are the room's own: column and row from the top left of the 16 × 16 field, without the wall ring (-1, -1 when the pointer is off the field).
/// </summary>
public interface ICombatActions
{
    void TileClicked(int col, int row);
    void TileHovered(int col, int row);
    void MoveClicked();
    void PowerClicked(int number);
    void SurgeClicked();
    void EndTurnClicked();
    void ConfirmClicked();
    void CancelClicked();
    void ReactClicked();
    void PassClicked();
    void NewFightClicked();
    void AurasToggled();
}
