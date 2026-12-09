namespace Ww.Blaze.Rules;

// The classic level (dungeon-runs.md 2) as four stages. The order in which they draw from the Rng is the order of the single method they came from: the seeds of saved runs still build the same level.

/// <summary>
/// A spine of <c>BossDoorAfter</c> fight rooms runs from the start to the boss (a self-avoiding walk that mostly heads east), usually with a corridor tile between one room and the next.
/// <c>cfg.Rooms</c> is the number of fight rooms (8-12 by the rules, at least the boss door count); corridors are on top of that.
/// </summary>
public sealed class ClassicSpine : ILevelStage
{
    /// <summary>Chance that a gap on the spine gets a corridor tile: rooms mostly meet through corridors, a room opening straight onto another room is the exception.</summary>
    public const double CorridorChance = 0.7;

    public void Apply(LevelDraft d)
    {
        d.Fights = Math.Clamp(d.Cfg.Rooms, d.Cfg.BossDoorAfter, 12);
        d.Spine = d.Cfg.BossDoorAfter;

        // the spine, interior nodes in order: a corridor (maybe) before each spine room and before the boss
        var pattern = new List<bool>();     // true = corridor
        for (int i = 0; i <= d.Spine; i++)
        {
            if (d.Rng.NextDouble() < CorridorChance) pattern.Add(true);
            if (i < d.Spine) pattern.Add(false);
        }

        LevelLayout.PlaceSpine(d, pattern);
    }
}

/// <summary>The other fight rooms hang off the spine as side rooms, mostly at the end of a corridor of their own.</summary>
public sealed class ClassicSideRooms : ILevelStage
{
    public const double CorridorChance = 0.6;

    public void Apply(LevelDraft d)
    {
        var cells = d.Cells;
        while (d.Placed < d.Fights)
        {
            // any free tile next to a node other than the boss (and not touching the boss)
            var options = new List<(int From, (int, int) Cell)>();
            for (int i = 0; i < cells.Count; i++)
            {
                if (i == d.BossIdx) continue;
                foreach (var (dc, dr) in LevelLayout.Steps)
                {
                    var c = (cells[i].Col + dc, cells[i].Row + dr);
                    if (LevelLayout.InGrid(c) && !d.Occupied.Contains(c) && !LevelLayout.Touches(c, cells[d.BossIdx])) options.Add((i, c));
                }
            }
            if (options.Count == 0) break;
            var pick = options[d.Rng.Next(options.Count)];
            int from = pick.From;
            if (!d.Corridor[from] && d.Rng.NextDouble() < CorridorChance)
            {
                // a corridor tile first, with the room one step beyond it
                var beyond = new List<(int, int)>();
                foreach (var (dc, dr) in LevelLayout.Steps)
                {
                    var c = (pick.Cell.Item1 + dc, pick.Cell.Item2 + dr);
                    if (LevelLayout.InGrid(c) && c != cells[from] && !d.Occupied.Contains(c) && !LevelLayout.Touches(c, cells[d.BossIdx])) beyond.Add(c);
                }
                if (beyond.Count > 0)
                {
                    cells.Add(pick.Cell); d.Corridor.Add(true); d.Parent.Add(from); d.Occupied.Add(pick.Cell);
                    from = cells.Count - 1;
                    pick = (from, beyond[d.Rng.Next(beyond.Count)]);
                }
            }
            cells.Add(pick.Cell);
            d.Corridor.Add(false);
            d.Parent.Add(from);
            d.Occupied.Add(pick.Cell);
            d.Placed++;
        }
    }
}

/// <summary>Makes the rooms: easy, normal and hard fights mixed 3 : 2 : 1 over all fight rooms, their monsters, the boss, and the links along the way each tile hangs off its parent.</summary>
public sealed class ClassicFill : ILevelStage
{
    public void Apply(LevelDraft d)
    {
        var kinds = LevelLayout.Mix(d.Placed, d.Rng);
        var cells = d.Cells;
        var rooms = new List<LevelRoom>();
        for (int i = 0; i < cells.Count; i++)
            rooms.Add(i == 0 ? new LevelRoom("start", cells[0].Col, cells[0].Row, RoomKind.Start, null) : null!);
        rooms[d.BossIdx] = new LevelRoom("boss", cells[d.BossIdx].Col, cells[d.BossIdx].Row, RoomKind.Boss, DungeonFactory.BossRoom(d.Cfg, d.PartySize));
        // fight rooms and corridors get ids in layout order, kinds shuffled over the fights
        int fightIdx = 0, corridorIdx = 0;
        for (int i = 1; i < cells.Count; i++)
        {
            if (i == d.BossIdx) continue;
            if (d.Corridor[i]) { rooms[i] = new LevelRoom($"c{++corridorIdx}", cells[i].Col, cells[i].Row, RoomKind.Corridor, null); continue; }
            var kind = kinds[fightIdx];
            rooms[i] = new LevelRoom($"r{fightIdx + 1}", cells[i].Col, cells[i].Row, kind, DungeonFactory.FightRoom(d.Cfg, d.PartySize, kind, d.Rng, fightIdx));
            fightIdx++;
        }
        var links = new List<LevelLink>();
        for (int i = 1; i < cells.Count; i++) links.Add(new LevelLink(rooms[d.Parent[i]].Id, rooms[i].Id));
        d.Rooms = rooms;
        d.Links = links;
    }
}

/// <summary>A few extra passages between neighbouring tiles (loops), only where one end is a corridor and the way to the boss keeps its length.</summary>
public sealed class ClassicLoops : ILevelStage
{
    public void Apply(LevelDraft d)
    {
        var rooms = d.Rooms;
        var links = d.Links;
        var candidates = new List<(int, int)>();
        for (int i = 0; i < rooms.Count; i++)
            for (int j = i + 1; j < rooms.Count; j++)
                if ((d.Corridor[i] || d.Corridor[j]) && LevelLayout.Touches(d.Cells[i], d.Cells[j]) && !links.Any(l => LevelLayout.Joins(l, rooms[i].Id, rooms[j].Id))) candidates.Add((i, j));
        int extra = d.Rng.Next(0, 3);
        while (extra > 0 && candidates.Count > 0)
        {
            int k = d.Rng.Next(candidates.Count);
            var (a, b) = candidates[k];
            candidates.RemoveAt(k);
            var next = links.Append(new LevelLink(rooms[a].Id, rooms[b].Id)).ToList();
            if (LevelMap.FewestFights(next, rooms) >= d.Spine) { links = next; extra--; }
        }
        d.Links = links;
    }
}
