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
}

public enum UnitSide { Hero, Monster }

/// <summary>A creature on the grid: a lettered token for a hero, a skull token for a monster.</summary>
public sealed record GridUnit(int Col, int Row, UnitSide Side, string Letter, string Tint, double HpFraction, bool IsActive = false, string Name = "");

/// <summary>A planned move: the squares walked (without the start), the destination chip and the start square.</summary>
public sealed record GridPath(int StartCol, int StartRow, IReadOnlyList<(int Col, int Row)> Steps, string Chip);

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

    public int Columns { get; }
    public int Rows { get; }
    public Terrain[,] Terrain { get; }
    public CellOverlay[,] Overlays { get; }

    /// <summary>Small bold text at the bottom right of a square, for example the "x2" cost of rubble.</summary>
    public string?[,] Labels { get; }

    /// <summary>Step number badge at the top left of a square on a planned path; 0 for none.</summary>
    public int[,] StepNumbers { get; }

    public HashSet<(int Col, int Row)> EntryDoors { get; } = [];
    public List<GridUnit> Units { get; } = [];
    public GridPath? Path { get; set; }
    public AttackPreview? Attack { get; set; }

    /// <summary>True for squares that block movement and line of sight.</summary>
    public bool Blocks(int col, int row) =>
        col < 0 || row < 0 || col >= Columns || row >= Rows || Terrain[col, row] is Models.Terrain.Wall or Models.Terrain.Pillar;

    /// <summary>The playable squares: everything but the ring (walls and doors).</summary>
    public bool IsPlayable(int col, int row) => col > 0 && row > 0 && col < Columns - 1 && row < Rows - 1;
}
