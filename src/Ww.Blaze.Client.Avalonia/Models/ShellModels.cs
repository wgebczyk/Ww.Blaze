using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>State of one hero tile in the party rail. A plain object, so a live view model can fill it in M2 (decision D1).</summary>
public sealed record HeroTileModel(
    string Name,
    string ClassName,
    int Level,
    int Hp,
    int MaxHp,
    int Wounds,
    IReadOnlyList<StatusKind> Statuses,
    string PortraitColour,
    bool IsActive = false)
{
    public bool IsDown => Hp <= 0;
    public double HpFraction => MaxHp <= 0 ? 0 : Math.Clamp((double)Hp / MaxHp, 0, 1);
}

/// <summary>What the rail footer shows; it changes with the mode (surge pool in the dungeon).</summary>
public sealed record RailFooterModel(string Label, string Value);

public sealed record PartyRailModel(int PartyLevel, IReadOnlyList<HeroTileModel> Heroes, RailFooterModel Footer);

/// <summary>Top bar state. The loot and essence counters are shown only on screens that have them (Dungeon, World); Combat has none.</summary>
public sealed record TopBarModel(
    string Breadcrumb,
    string? LootLabel = null,
    int Loot = 0,
    string? EssenceLabel = null,
    int Essence = 0,
    string? ActionLabel = null);   // the right-hand button reads this instead of "Menu" (the hero sheet: "Close sheet")
