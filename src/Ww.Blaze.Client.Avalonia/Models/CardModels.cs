namespace Ww.Blaze.Client.Avalonia.Models;

public enum CreatureTier { Regular, Elite, LevelBoss, FinalBoss }

public enum CardView { Compact, Expanded }

/// <summary>Kind of a small tag or chip: decides its colour (encounter power, boss ability, ally or enemy aura, plain).</summary>
public enum TagKind { Plain, Encounter, Boss, AllyAura, EnemyAura }

public sealed record CardTag(string Text, TagKind Kind = TagKind.Plain);

/// <summary>An attack or power row on a creature card: icon path (24 px grid), name, tags and text.</summary>
public sealed record CreatureAbility(string Name, IReadOnlyList<CardTag> Tags, string Text, string IconPath, bool Accent, Controls.PowerIconEntry? Icon = null);

public sealed record CreatureTrait(string Name, string Value);

/// <summary>A creature card (CreatureCard board). <see cref="Wait"/> is the fill of the "hold to expand" line on a compact card, 0 to 1.</summary>
public sealed record CreatureCardModel(
    CreatureTier Tier,
    string Name,
    string Subtitle,
    int Hp,
    int HpMax,
    int Ac,
    int Fort,
    int Ref,
    int Will,
    int Speed,
    IReadOnlyList<CreatureTrait> Traits,
    IReadOnlyList<CreatureAbility> Attacks,
    IReadOnlyList<CreatureAbility> Powers,
    IReadOnlyList<int> Threat,
    CardView View = CardView.Expanded,
    bool Pinned = false,
    double Wait = 0.6,
    string Effects = "none",
    IReadOnlyList<string>? ThreatLetters = null,
    IReadOnlyList<Controls.StatusKind>? Statuses = null,
    bool Known = false);

public sealed record CardStat(string Label, string Value);

public sealed record SocketModel(bool Filled, string Name, string Note);

/// <summary>A power card (PowerCard board): archetype tint on the top edge, green or red for race auras.</summary>
public sealed record PowerCardModel(
    string Name,
    string Subtitle,
    string Tint,
    string IconPath,
    IReadOnlyList<CardTag> Chips,
    IReadOnlyList<CardStat> Stats,
    string Effect,
    IReadOnlyList<SocketModel> Sockets,
    string SocketNote,
    string Pricing,
    string Gained,
    CardView View = CardView.Expanded,
    bool Pinned = false,
    double Wait = 0.6,
    Controls.PowerIconEntry? Icon = null);

/// <summary>A pinned card folded to a strip in the tray beside the grid.</summary>
public sealed record CardStripModel(string Name, string Level, int Hp, double HpFraction, string Edge, string Background);
