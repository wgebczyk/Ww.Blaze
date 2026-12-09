namespace Ww.Blaze.Client.Avalonia.Text;

/// <summary>
/// The rule texts that left the screens in M7.8 (UI review V1–V20): each now sits in a tooltip on the label it explains. Fixed text only; a tip with numbers in it
/// is built by its presenter. Ids are <c>&lt;screen&gt;.&lt;label&gt;.tip</c>.
/// </summary>
internal static class ScreenTips
{
    public static void Register()
    {
        // main menu (V1)
        UiStrings.Set("menu.continue.tip", "Opens your world where you left it. If it is open on another device, that one is closed and this one takes over.");
        UiStrings.Set("menu.new.tip", "Start a new world.");
        UiStrings.Set("menu.new.replace.tip", "Start a new world. You keep one world, so a new game replaces it. You will be asked to confirm.");
        // floor result (V17)
        UiStrings.Set("result.wounds.tip", "A hero who drops to 0 HP gains one Wound per fight, up to 3.");
        // level up (V16)
        UiStrings.Set("levelup.path.tip", "Powers are fixed by your class, so you can see the whole path.");
        UiStrings.Set("levelup.socket.tip", "More sockets only matter if you have runes and essence for them.");
        // hero sheet (V15)
        UiStrings.Set("sheet.powers.tip", "A diamond is a socket; a filled one holds a rune.");
        // combat (V9)
        UiStrings.Set("combat.log.tip", "Newest at the bottom; scroll up for earlier rounds. Hover a row for what happened, hold it for the dice.");
        // world map (V6)
        UiStrings.Set("world.bossdoor.tip", "Clear this many rooms to open the way to the boss. You may clear more rooms for loot, but every fight costs surges and risks Wounds.");
        UiStrings.Set("world.lootfails.tip", "If the floor fails you keep half the loot of the rooms you cleared. The boss reward is paid only for a boss you defeat. Essence follows the same rule.");
        UiStrings.Set("menu.saved.tip", "Your world is saved on the server: when a room is cleared, when a floor ends, and when you enter town or level up. If the game closes mid-fight you resume from the last save.");
    }
}
