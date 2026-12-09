namespace Ww.Blaze.Rules;

/// <summary>
/// A chain: the start, <c>cfg.Rooms</c> fight rooms in a row, the boss. No side rooms. Up to <paramref name="maxCorridors"/> of the gaps between two tiles (the start and the boss count) get a corridor tile, picked at random.
/// </summary>
public sealed class ChainSpine(int maxCorridors) : ILevelStage
{
    public void Apply(LevelDraft d)
    {
        d.Spine = d.Fights = d.Cfg.Rooms;
        int gaps = d.Spine + 1;
        int corridors = d.Rng.Next(0, maxCorridors + 1);
        var withCorridor = new HashSet<int>();
        while (withCorridor.Count < Math.Min(corridors, gaps)) withCorridor.Add(d.Rng.Next(gaps));

        var pattern = new List<bool>();       // true = corridor
        for (int gap = 0; gap < gaps; gap++)
        {
            if (withCorridor.Contains(gap)) pattern.Add(true);
            if (gap < d.Spine) pattern.Add(false);
        }
        LevelLayout.PlaceSpine(d, pattern);
    }
}

/// <summary>Gives every fight room and the boss room an authored look from a theme: different fight looks while the theme has enough of them, then repeats; one boss look at random.</summary>
public sealed class AssignLooks(string themeId) : ILevelStage
{
    public void Apply(LevelDraft d)
    {
        var theme = Themes.Get(themeId);
        var pool = new List<RoomLook>();
        var fights = d.Rooms.Where(r => r.IsFight).ToList();
        while (pool.Count < fights.Count) pool.AddRange(Shuffle(theme.FightLooks, d.Rng));
        int next = 0;
        for (int i = 0; i < d.Rooms.Count; i++)
        {
            var r = d.Rooms[i];
            if (r.IsFight) d.Rooms[i] = r with { Look = new RoomLookRef(theme.Id, pool[next++].Id) };
            else if (r.Kind == RoomKind.Boss) d.Rooms[i] = r with { Look = new RoomLookRef(theme.Id, theme.BossLooks[d.Rng.Next(theme.BossLooks.Count)].Id) };
        }
    }

    private static List<RoomLook> Shuffle(IReadOnlyList<RoomLook> looks, Rng rng)
    {
        var list = looks.ToList();
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }
}
