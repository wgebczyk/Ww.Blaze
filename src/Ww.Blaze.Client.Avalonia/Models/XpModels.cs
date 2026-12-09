namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>Whether a hero's XP is cut in a dungeon level: not at all, or because the hero is stronger or weaker than the level expects.</summary>
public enum XpRateKind { Full, Strong, Weak }

/// <summary>The XP bar's three sizes: hero sheet, result row, level-up header.</summary>
public enum XpBarSize { L, M, S }

/// <summary>
/// What the XP bar draws. <paramref name="Xp"/> is the XP inside <paramref name="Level"/>, <paramref name="Gain"/> the part of it earned in this dungeon level (hatched). <paramref name="ToNext"/> 0 is the top level.
/// <paramref name="FromLevel"/> is the level before, when several were gained at once (0: none). <paramref name="Note"/> is the line on the right.
/// </summary>
public sealed record XpBarModel(int Level, int Xp, int ToNext, string Note, int Gain = 0, int FromLevel = 0)
{
    public bool Max => ToNext == 0;
    public bool Ready => !Max && Xp >= ToNext;
}

/// <summary>One attribute while new points are being placed: its value with the points added so far, and the points still free.</summary>
public sealed record XpSpendRowModel(string Label, int Value, int Added, int Left);

/// <summary>
/// The XP block of the hero sheet. <paramref name="Rows"/> is set while the player is placing points; otherwise <paramref name="Unspent"/> (when not null) offers the spend button,
/// disabled with <paramref name="WhyNotSpend"/>.
/// </summary>
public sealed record SheetXpModel(XpBarModel Bar, XpRateKind Rate, int Percent, string? Waiting, string? Unspent, string? WhyNotSpend, IReadOnlyList<XpSpendRowModel>? Rows);

/// <summary>A hero whose XP is cut, as the warnings list it.</summary>
public sealed record XpCutModel(string Name, int Level, XpRateKind Rate, int Percent);

/// <summary>The XP warning of a dungeon level (world map, dungeon and combat headers): only made when someone's XP is cut. It never blocks anything.</summary>
public sealed record XpWarningModel(int Expected, IReadOnlyList<XpCutModel> Cuts)
{
    public XpRateKind Icon => Cuts[0].Rate;
}

/// <summary>The XP line under a kill in the combat log ("+12 XP · Brann +5"), or the summary row that ends a fight (<paramref name="Summary"/> is its title,
/// <paramref name="CutLine"/> says why shares were cut).</summary>
public sealed record XpLogModel(string Each, XpRateKind Cut = XpRateKind.Full, string? CutLine = null, string? Summary = null);
