using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Mock;

/// <summary>Hard-coded mock view models for the M1 screens (decision D1). The names, numbers and texts are the canvas's sample
/// (made up) so the screens can be compared side by side; they never move into rules, content or tests of rules.</summary>
public static class MockShell
{
    public static TopBarModel TopBar { get; } =
        new("Cinder Vault / Level 5 of 5, final boss", "Loot this level", 85, "Essence this level", 6);

    public static PartyRailModel Rail(int activeIndex = -1) => new(
        10,
        [
            new HeroTileModel("Brann", "Duelist", 10, 49, 68, 1, [StatusKind.Weakened], Palette.Hex.GiltBright, activeIndex == 0),
            new HeroTileModel("Isolde", "Wizard", 10, 41, 55, 0, [], Palette.Hex.BrightLapis, activeIndex == 1),
            new HeroTileModel("Kess", "Scout", 10, 38, 52, 2, [StatusKind.Slowed, StatusKind.Marked], Palette.Hex.BrightVerdigris, activeIndex == 2),
            new HeroTileModel("Orm", "Marshal", 10, 55, 75, 0, [], Palette.Hex.GiltBright, activeIndex == 3),
        ],
        new RailFooterModel("Surge pool", "14 / 20"));
}
