using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>What a click on a square of the fight's grid did.</summary>
public enum TileClick
{
    /// <summary>Nothing to do here.</summary>
    None,
    /// <summary>Walk the <c>path</c> (the plain reach).</summary>
    Walk,
    /// <summary>Walk the <c>path</c>, paid for with the standard action (a dash).</summary>
    Dash,
    /// <summary>A target or a place for the area was chosen: the panel and the grid change.</summary>
    Aimed,
    /// <summary>Something out of reach was picked: Confirm walks there and uses the power.</summary>
    FarPicked,
    /// <summary>Another square to stand on for the out-of-reach target was chosen: only the panel and the grid's marks change.</summary>
    StandChosen,
}

/// <summary>
/// The hero's turn while the player chooses (review 2026-12-07, C6): which mode the screen is in, the previews the server gave for it, what the pointer rests on,
/// and what a click or Cancel does. It sends nothing: <see cref="CombatPresenter"/> asks the server and stores the answers here, and draws the grid from
/// <see cref="Draw"/>. Every decision here can be tested without a server.
/// </summary>
public sealed class CombatTargeting
{
    public CombatMode Mode { get; set; }

    /// <summary>The plain reach, and the reach when the standard action is spent on a second move (null when not allowed).</summary>
    public MovePreviewReply? Move { get; set; }
    public MovePreviewReply? Dash { get; set; }

    public PowerPreviewReply? Power { get; private set; }
    public PowerStateDto? PowerSlot { get; private set; }

    /// <summary>The target or area chosen (Confirm uses it).</summary>
    public PowerOptionDto? Aimed { get; set; }

    /// <summary>Where the hero can walk to reach the aimed-at square, asked when the pointer rests on something out of range or out of sight.</summary>
    public ApproachPreviewReply? Approach { get; set; }

    /// <summary>The out-of-reach target the player clicked: Confirm then walks to <see cref="FarStand"/> and uses the power.</summary>
    public ApproachPreviewReply? FarSel { get; private set; }
    public Square? FarStand { get; private set; }

    /// <summary>The plain reach, to draw the walk to a green square of the approach.</summary>
    public MovePreviewReply? ApproachMove { get; set; }

    /// <summary>The square the pointer rests on (map coordinates), or null.</summary>
    public (int X, int Y)? Hover { get; private set; }

    /// <summary>The living unit whose movement contour is selected (click) or temporarily previewed (hover).</summary>
    public (int Id, bool IsHero, IReadOnlyList<Square> Tiles)? InspectedUnit { get; set; }
    public (int Id, bool IsHero, IReadOnlyList<Square> Tiles)? HoveredUnit { get; set; }

    /// <summary>Back to nothing chosen.</summary>
    public void Clear()
    {
        FarSel = null; FarStand = null; Approach = null; Aimed = null; Move = null; Dash = null; Power = null; PowerSlot = null;
        InspectedUnit = null; HoveredUnit = null;
        Mode = CombatMode.Idle;
    }

    /// <summary>The Move button was pressed and the server sent the reach.</summary>
    public void StartMove(MovePreviewReply move, MovePreviewReply? dash)
    {
        Move = move; Dash = dash; Mode = CombatMode.Move; Aimed = null; Power = null; PowerSlot = null;
        InspectedUnit = null; HoveredUnit = null;
    }

    /// <summary>A power was picked and the server sent what it can be aimed at. False when there is nothing to aim at from here (a power that cannot be walked up to).</summary>
    public bool StartPower(PowerStateDto slot, PowerPreviewReply preview)
    {
        var options = preview.Options.Where(o => o.Valid).ToList();
        // a single, area, burst or blast power with nothing in reach is still aimed: the pointer then shows where to walk to use it
        if (options.Count == 0 && preview.Shape is not ("single" or "area" or "burst" or "blast")) return false;
        Power = preview; PowerSlot = slot; Move = null; Approach = null; FarSel = null; FarStand = null;
        InspectedUnit = null; HoveredUnit = null;
        Aimed = options.Count == 1 && options[0] is { Target: null, Origin: null } ? options[0] : null;      // a burst has nothing to aim: go straight to the panel
        Mode = options.Any(o => o.Origin is not null) ? CombatMode.PlaceArea : CombatMode.Target;
        return true;
    }

    /// <summary>The pointer moved. False when it stayed on the same square.</summary>
    public bool HoverAt(int col, int row)
    {
        var h = col < 0 || row < 0 ? ((int, int)?)null : (col, row);
        if (Hover == h) return false;
        Hover = h;
        return true;
    }

    /// <summary>Drops an approach answer that is not for the square under the pointer. True when one was dropped.</summary>
    public bool DropStaleApproach()
    {
        if (Approach is null || (Hover is { } hv && Approach.At == new Square(hv.X, hv.Y))) return false;
        Approach = null;
        return true;
    }

    /// <summary>
    /// The square under the pointer when the server should be asked where the hero could walk to use the power on it: a creature a single power cannot be aimed
    /// at from here, a creature no burst or blast takes in, or a floor square an area cannot be placed on. Null when there is nothing to ask.
    /// </summary>
    public Square? ApproachWanted(CombatState st)
    {
        if (Hover is not { } h || Power is null || PowerSlot is null || Mode is not (CombatMode.Target or CombatMode.PlaceArea)) return null;
        var sq = new Square(h.X, h.Y);
        if (Approach?.At == sq) return null;
        if (Power.Shape == "single")
        {
            var unit = st.Units.FirstOrDefault(u => u.Alive && u.Pos == sq && !u.IsHero);   // only heroes act here, so a foe is a creature
            if (unit is null || Power.Options.Any(o => o.Valid && o.Target == unit.Id)) return null;
        }
        else if (Power.Shape is "burst" or "blast")
        {
            // a close power: a creature that no valid burst or blast already takes in can be walked up to
            var unit = st.Units.FirstOrDefault(u => u.Alive && u.Pos == sq && !u.IsHero);
            if (unit is null || Power.Options.Any(o => o.Valid && o.Affected.Any(a => a.Unit == unit.Id && a.LineOfSight))) return null;
        }
        else if (Power.Shape != "area" || Power.Options.Any(o => o.Valid && o.Origin == sq) || !IsFloor(st.Map, sq)) return null;
        return sq;
    }

    /// <summary>An approach answer arrived. False when the pointer or the power moved on meanwhile.</summary>
    public bool ApproachArrived(string attackId, Square sq, ApproachPreviewReply reply)
    {
        if (Hover is not { } h || new Square(h.X, h.Y) != sq || PowerSlot?.AttackId != attackId) return false;
        Approach = reply;
        return true;
    }

    private static bool IsFloor(MapDto map, Square sq) => sq.X >= 0 && sq.Y >= 0 && sq.X < map.Size && sq.Y < map.Size && map.Rows[sq.Y][sq.X] is not '#';

    /// <summary>The approach to show: the clicked one, else the one for the square under the pointer.</summary>
    public ApproachPreviewReply? ShownApproach() => FarSel ?? (Approach is { InRange: false } a && Hover is { } h && a.At == new Square(h.X, h.Y) ? a : null);

    /// <summary>Where to stand by default: the cheapest square to walk to, the one nearest the target among equals.</summary>
    public static Square? BestTile(ApproachPreviewReply ap) =>
        ap.Tiles.Where(t => t.Cost > 0).OrderBy(t => t.Cost).ThenBy(t => Math.Max(Math.Abs(t.Pos.X - ap.At.X), Math.Abs(t.Pos.Y - ap.At.Y))).Select(t => (Square?)t.Pos).FirstOrDefault();

    /// <summary>The steps from the hero to a square of a move preview (the hero's own square left out), or null when the hero cannot stop there.</summary>
    public static List<Square>? PathIn(MovePreviewReply? move, Square to)
    {
        if (move is null) return null;
        var tiles = move.Tiles.ToDictionary(t => t.Pos);
        if (!tiles.TryGetValue(to, out var tile) || !tile.CanStop || tile.From is null) return null;
        var path = new List<Square>();
        for (var t = tile; t.From is not null; t = tiles[t.From.Value]) path.Add(t.Pos);
        path.Reverse();
        return path;
    }

    /// <summary>A click on a square of the map. <paramref name="path"/> is set for <see cref="TileClick.Walk"/> and <see cref="TileClick.Dash"/>.</summary>
    public TileClick Click(IReadOnlyCollection<UnitState> units, Square sq, out List<Square>? path)
    {
        path = null;
        switch (Mode)
        {
            case CombatMode.Move when Move is not null:
                if ((path = PathIn(Move, sq)) is not null) return TileClick.Walk;
                if ((path = PathIn(Dash, sq)) is not null) return TileClick.Dash;       // past the plain reach: the standard action pays for it
                return TileClick.None;
            case CombatMode.Target when Power is not null:
                if (ClickedFar(sq) is { } far) return far;
                var unit = units.FirstOrDefault(u => u.Alive && u.Pos == sq);
                if (unit is not null && Power.Options.FirstOrDefault(o => o.Valid && o.Target == unit.Id) is { } t) { Aimed = t; FarSel = null; return TileClick.Aimed; }
                return TileClick.None;
            case CombatMode.PlaceArea when Power is not null:
                if (ClickedFar(sq) is { } farArea) return farArea;
                if (Power.Options.FirstOrDefault(o => o.Valid && o.Origin == sq) is { } a) { Aimed = a; FarSel = null; return TileClick.Aimed; }
                return TileClick.None;
        }
        return TileClick.None;
    }

    /// <summary>A click on something out of reach picks it (Confirm then walks and uses the power); a click on a green square of the picked one chooses where to stand.</summary>
    private TileClick? ClickedFar(Square sq)
    {
        if (FarSel is { } sel && sel.Tiles.Any(t => t.Cost > 0 && t.Pos == sq)) { FarStand = sq; return TileClick.StandChosen; }
        if (Approach is { InRange: false, Tiles.Count: > 0 } ap && ap.At == sq && BestTile(ap) is { } best)
        {
            FarSel = ap; FarStand = best; Aimed = null;
            return TileClick.FarPicked;
        }
        return null;
    }

    /// <summary>Cancel steps back once: from the picked far target to choosing, from a chosen target to choosing, else to nothing chosen.</summary>
    public void Cancel()
    {
        if (FarSel is not null) { FarSel = null; FarStand = null; return; }       // back to choosing, power still selected
        if (Aimed is not null && Power?.Options.Any(x => x.Target is not null || x.Origin is not null) == true) Aimed = null;     // back to choosing, power still selected
        else { Mode = CombatMode.Idle; Aimed = null; Move = null; Power = null; PowerSlot = null; InspectedUnit = null; HoveredUnit = null; }
    }

    /// <summary>What Confirm on an out-of-reach target does: the power, where to stand, and the creature (single) or the square (area) to use it on.</summary>
    public (string AttackId, Square Stand, int? Unit, Square? Origin, Square At)? FarPlan(CombatState st)
    {
        if (PowerSlot is null || Power is null || FarSel is not { } ap || FarStand is not { } stand) return null;
        int? unit = Power.Shape == "single" ? st.Units.FirstOrDefault(u => u.Alive && u.Pos == ap.At)?.Id : null;
        Square? origin = Power.Shape == "area" ? ap.At : null;
        return (PowerSlot.AttackId, stand, unit, origin, ap.At);
    }

    /// <summary>The blast to use once the hero has walked up: the one that takes in the creature walked up to and the most creatures besides; null when none does.</summary>
    public static PowerOptionDto? BestBlast(PowerPreviewReply now, int target) =>
        now.Options.Where(o => o.Valid && o.Affected.Any(a => a.Unit == target && a.LineOfSight))
            .OrderByDescending(o => o.Affected.Count(a => a.LineOfSight)).FirstOrDefault();

    // ------------------------------------------------------------------------------------------------ the grid

    private static (int Col, int Row) Drawn(Square s) => (s.X + 1, s.Y + 1);

    /// <summary>Marks on the grid what the player is choosing: the reach of a move and the path to the square under the pointer, or what a power can be aimed at.</summary>
    public void Draw(CombatGridState g, CombatState st, UnitState? actor)
    {
        if (actor is null) return;
        if (Mode == CombatMode.Idle && (HoveredUnit ?? InspectedUnit) is { Id: var uid, IsHero: var isHero, Tiles: { Count: > 0 } tiles } && st.Units.Any(u => u.Id == uid && u.Alive))
        {
            var contour = isHero ? g.AllyMoveContour : g.EnemyMoveContour;
            foreach (var sq in tiles)
            {
                var (c, r) = Drawn(sq);
                if (g.IsPlayable(c, r)) contour.Add((c, r));
            }
        }
        if (Mode == CombatMode.Move && Move is not null) MoveOverlays(g);
        if (Mode is CombatMode.Target or CombatMode.PlaceArea && Power is not null) AimOverlays(g, st, actor);
    }

    private void MoveOverlays(CombatGridState g)
    {
        // The squares past the plain reach (gold) are the dash: the standard action pays for them.
        var plain = Move!.Tiles.Where(t => t.From is not null && t.CanStop).Select(t => t.Pos).ToHashSet();
        foreach (var (preview, flag) in new[] { (Dash, CellOverlay.Dash), (Move, CellOverlay.Reach) })
        {
            if (preview is null) continue;
            var tiles = preview.Tiles.ToDictionary(t => t.Pos);
            foreach (var t in preview.Tiles)
            {
                if (t.From is null || !t.CanStop || (flag == CellOverlay.Dash && plain.Contains(t.Pos))) continue;
                var (c, r) = Drawn(t.Pos);
                g.Overlays[c, r] |= flag;
                if (tiles.TryGetValue(t.From.Value, out var from) && t.Cost - from.Cost >= 2) g.Labels[c, r] = "x" + (t.Cost - from.Cost);
            }
        }
        if (Hover is { } h)
        {
            var sq = new Square(h.X, h.Y);
            bool dash = PathIn(Move, sq) is null && PathIn(Dash, sq) is not null;
            var preview = dash ? Dash : Move;
            if (PathIn(preview, sq) is { } path)
            {
                var tiles = preview!.Tiles.ToDictionary(t => t.Pos);
                var start = Drawn(tiles.Values.First(t => t.From is null).Pos);
                var steps = new List<(int, int)>();
                foreach (var p in path) { var (c, r) = Drawn(p); steps.Add((c, r)); g.StepNumbers[c, r] = tiles[p].Cost; }
                int cost = tiles[path[^1]].Cost;
                g.Path = new GridPath(start.Item1, start.Item2, steps, dash ? $"{cost} squares, uses Standard" : $"Move {cost} / {Move.Budget}");
            }
        }
    }

    /// <summary>The line to a square the power cannot reach from here: red when no walk helps, otherwise green along the straight line up to the first square the hero may stop on to use it (the cheapest one when the line crosses none), black after it.</summary>
    private AimLine ApproachLine(ApproachPreviewReply ap, Square hero, Square? stand)
    {
        var (fc, fr) = Drawn(hero); var (tc, tr) = Drawn(ap.At);
        var arc = PowerSlot is { Kind: "Ranged" or "Area" };
        if (stand is null) return new AimLine(fc, fr, tc, tr, AimLineKind.Red, Arc: arc);
        var (sc, sr) = Drawn(stand.Value);
        return new AimLine(fc, fr, tc, tr, AimLineKind.GreenThenBlack, sc, sr, arc);
    }

    private void AimOverlays(CombatGridState g, CombatState st, UnitState actor)
    {
        var p = Power!;
        var shownApproach = ShownApproach();
        if (shownApproach is { Tiles.Count: > 0 } ap)
        {
            var stand = FarSel is not null ? FarStand : BestTile(ap);   // the nearest square stands out, or the one the player chose
            foreach (var t in ap.Tiles)
            {
                if (t.Cost == 0) continue;
                var (c, r) = Drawn(t.Pos);
                g.Overlays[c, r] |= CellOverlay.Approach;
                if (t.Pos == stand) g.Overlays[c, r] |= CellOverlay.ApproachBest;
                g.Labels[c, r] = t.Cost.ToString();
            }
        }
        var shown = Aimed ?? (Hover is { } h ? p.Options.FirstOrDefault(o => o.Valid && (o.Origin == new Square(h.X, h.Y) || (o.Target is { } t && st.Unit(t).Pos == new Square(h.X, h.Y)))) : null);

        // what can be aimed at: targets get the area colour, origins the reach colour
        foreach (var o in p.Options.Where(o => o.Valid))
        {
            if (o.Target is { } t) { var (c, r) = Drawn(st.Unit(t).Pos); g.Overlays[c, r] |= CellOverlay.Reach; }
            else if (o.Origin is { } og) { var (c, r) = Drawn(og); g.Overlays[c, r] |= CellOverlay.Reach; }
        }
        if (shown is null)
        {
            if (shownApproach is { } ap2)
            {
                var standSq = FarSel is not null ? FarStand : BestTile(ap2);
                if (standSq is { } ss && ApproachMove is { } mv && PathIn(mv, ss) is { } way)
                {
                    // the walk as the move preview draws it, then a straight line from where the hero stops to the target
                    var tiles = mv.Tiles.ToDictionary(t => t.Pos);
                    var start = Drawn(actor.Pos);
                    var steps = new List<(int, int)>();
                    foreach (var p2 in way) { var (c, r) = Drawn(p2); steps.Add((c, r)); g.StepNumbers[c, r] = tiles[p2].Cost; }
                    g.Path = new GridPath(start.Item1, start.Item2, steps, $"Move {tiles[ss].Cost} / {mv.Budget}");
                    var (sc, sr) = Drawn(ss); var (tc, tr) = Drawn(ap2.At);
                    g.Aim = new AimLine(sc, sr, tc, tr, AimLineKind.Black, Arc: PowerSlot is { Kind: "Ranged" or "Area" });
                }
                else g.Aim = ApproachLine(ap2, actor.Pos, standSq);
            }
            return;
        }

        var center = shown.Origin ?? (shown.Target is { } tg ? st.Unit(tg).Pos : actor.Pos);
        int radius = p.Shape is "burst" or "area" ? p.Radius ?? p.Range : 0;
        if (radius > 0)
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    var (c, r) = Drawn(new Square(center.X + dx, center.Y + dy));
                    if (g.IsPlayable(c, r) && g.Terrain[c, r] is Terrain.Floor or Terrain.Rubble) g.Overlays[c, r] |= CellOverlay.Area;
                }
        string hit = ""; string noLos = ""; (int, int) noLosAt = (0, 0);
        foreach (var a in shown.Affected)
        {
            var (c, r) = Drawn(st.Unit(a.Unit).Pos);
            if (a.LineOfSight) { g.Overlays[c, r] |= CellOverlay.Area; if (hit == "") hit = $"{(int)Math.Round(a.HitChance * 100)}%"; }
            else { g.Overlays[c, r] |= CellOverlay.NoLos; if (noLos == "") { noLos = "no LOS"; noLosAt = (c, r); } }
        }
        var from = Drawn(actor.Pos); var to = Drawn(center);
        g.Aim = new AimLine(from.Item1, from.Item2, to.Item1, to.Item2, AimLineKind.Black, Arc: PowerSlot is { Kind: "Ranged" or "Area" });   // usable from where the hero stands
        g.Attack = new AttackPreview(from.Item1, from.Item2, to.Item1, to.Item2, to.Item1, to.Item2, radius > 0 ? radius * 2 + 1 : p.Shape == "single" ? 1 : 0, hit, noLosAt.Item1, noLosAt.Item2, noLos);
    }
}
