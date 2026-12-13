namespace Ww.Blaze.Client.Avalonia.Models;

public enum Terrain { Floor, Wall, Pillar, Rubble, Door }

[Flags]
public enum CellOverlay
{
    None = 0,
    /// <summary>Squares the active hero can reach this turn (blue).</summary>
    Reach = 1,
    /// <summary>Squares an attack's area covers with a line of sight (ember).</summary>
    Area = 2,
    /// <summary>Squares inside the area without a line of sight (red hatched).</summary>
    NoLos = 4,
    /// <summary>Ally aura (green, solid).</summary>
    AllyAura = 8,
    /// <summary>Enemy aura (red, hatched).</summary>
    EnemyAura = 16,
    /// <summary>Squares only a dash reaches: the standard action is spent on a second move (gold).</summary>
    Dash = 32,
    /// <summary>Squares the hero can walk to and use the aimed power on what the pointer rests on (green; the number is the walking cost).</summary>
    Approach = 64,
    /// <summary>The square the hero would walk to by default, or the one chosen: it stands out among the green squares.</summary>
    ApproachBest = 128,
}

public enum UnitSide { Hero, Monster }

/// <summary>Attack-type icon flags shown around a monster token's skull once revealed.</summary>
public sealed record TokenAttackIcons(bool Support, bool Magic, bool Melee, bool Ranged);

/// <summary>A creature on the grid: a lettered token for a hero, a skull token for a monster.</summary>
public sealed record GridUnit(int Col, int Row, UnitSide Side, string Letter, string Tint, double HpFraction, bool IsActive = false, string Name = "", TokenAttackIcons? AttackIcons = null);

/// <summary>A planned move: the squares walked (without the start), the destination chip and the start square.</summary>
public sealed record GridPath(int StartCol, int StartRow, IReadOnlyList<(int Col, int Row)> Steps, string Chip);

/// <summary>How the aim line reads: black, the power can be used from where the hero stands; red, it cannot be used this turn; green then black, walk along the green part to the split square, then use it.</summary>
public enum AimLineKind { Black, Red, GreenThenBlack }

/// <summary>The line from the hero to the aimed-at square. <paramref name="SplitCol"/> and <paramref name="SplitRow"/> are where green turns black (GreenThenBlack only).</summary>
public sealed record AimLine(int FromCol, int FromRow, int ToCol, int ToRow, AimLineKind Kind, int SplitCol = 0, int SplitRow = 0, bool Arc = false);

/// <summary>An attack being aimed: the attacker and target squares, the area (burst) square and the chips (hit chance, no line of sight).</summary>
public sealed record AttackPreview(int FromCol, int FromRow, int ToCol, int ToRow, int BurstCol, int BurstRow, int BurstSize, string HitChance, int NoLosCol, int NoLosRow, string NoLosText);

/// <summary>
/// Everything the combat grid draws (architecture 8.1: the control takes a plain state object). The grid is the drawn field:
/// the playable squares plus a wall ring around them, with doors in the ring (decision D17). In M2 the server's snapshot and
/// previews fill this; in M1 <c>MockCombatGrid</c> does.
/// </summary>
public sealed class CombatGridState
{
    public CombatGridState(int columns, int rows)
    {
        Columns = columns;
        Rows = rows;
        Terrain = new Terrain[columns, rows];
        Overlays = new CellOverlay[columns, rows];
        Labels = new string?[columns, rows];
        StepNumbers = new int[columns, rows];
    }

    /// <summary>Identifies the room for the look of its floor: the same seed always draws the same tiles.</summary>
    public int Seed { get; set; }

    public int Columns { get; }
    public int Rows { get; }
    public Terrain[,] Terrain { get; }
    public CellOverlay[,] Overlays { get; }

    /// <summary>Small bold text at the bottom right of a square, for example the "x2" cost of rubble.</summary>
    public string?[,] Labels { get; }

    /// <summary>Step number badge at the top left of a square on a planned path; 0 for none.</summary>
    public int[,] StepNumbers { get; }

    public HashSet<(int Col, int Row)> EntryDoors { get; } = [];
    /// <summary>Drawn squares (Col, Row) of a selected/hovered enemy's reachable movement range; drawn as a colored outer contour.</summary>
    public HashSet<(int Col, int Row)> EnemyMoveContour { get; } = [];
    /// <summary>Drawn squares (Col, Row) of a selected/hovered party member's reachable movement range; drawn as a gentle outer contour.</summary>
    public HashSet<(int Col, int Row)> AllyMoveContour { get; } = [];
    public List<GridUnit> Units { get; } = [];
    public GridPath? Path { get; set; }
    public AttackPreview? Attack { get; set; }
    /// <summary>The line from the acting hero to what the pointer rests on while a power is aimed.</summary>
    public AimLine? Aim { get; set; }

    /// <summary>True for squares that block movement and line of sight.</summary>
    public bool Blocks(int col, int row) =>
        col < 0 || row < 0 || col >= Columns || row >= Rows || Terrain[col, row] is Models.Terrain.Wall or Models.Terrain.Pillar;

    /// <summary>The playable squares: everything but the ring (walls and doors).</summary>
    public bool IsPlayable(int col, int row) => col > 0 && row > 0 && col < Columns - 1 && row < Rows - 1;
}
