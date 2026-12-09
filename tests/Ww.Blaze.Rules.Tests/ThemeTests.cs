namespace Ww.Blaze.Rules.Tests;

public class ThemeTests
{
    [Test]
    public async Task The_cellar_has_six_fight_looks_and_two_boss_looks()
    {
        var cellar = Themes.Get("cellar");
        await Assert.That(cellar.FightLooks.Count).IsEqualTo(6);
        await Assert.That(cellar.BossLooks.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Every_theme_passes_the_look_rules()
    {
        foreach (var theme in Themes.All)
            await Assert.That(LookValidator.Check(theme)).IsEmpty();
    }

    [Test]
    public async Task A_look_turned_to_each_door_keeps_its_party_door_clear_and_every_square_reachable()
    {
        foreach (var theme in Themes.All)
        foreach (var look in theme.Looks)
        foreach (var side in Enum.GetValues<DoorSide>())
        {
            var o = look.Oriented(side);
            var spawns = o.Map.HeroSpawns(4, side);
            await Assert.That(spawns.Count).IsEqualTo(4).Because($"{look.Id} from {side}");
            foreach (var p in spawns) await Assert.That(o.Map.Walkable(p)).IsTrue();
            foreach (var p in o.EnemyStarts) await Assert.That(o.Map.Walkable(p)).IsTrue().Because($"{look.Id} from {side}: start {p}");
            var far = o.Map.EnemySpawns(side);
            foreach (var p in o.EnemyStarts) await Assert.That(far.Contains(p)).IsTrue().Because($"{look.Id} from {side}: start {p} is in the far half");
        }
    }

    [Test]
    public async Task Turning_a_quarter_four_times_gives_the_drawing_back()
    {
        var look = Themes.Get("cellar").Look("vault");
        var west = look.Oriented(DoorSide.West);
        await Assert.That(west.Rows).IsEquivalentTo(look.Rows);
        // North is one turn clockwise: the west edge becomes the north edge
        var north = look.Oriented(DoorSide.North);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                await Assert.That(north.Rows[x][15 - y]).IsEqualTo(look.Rows[y][x]);
    }

    [Test]
    public async Task The_cistern_boss_stands_on_its_island_whichever_door_the_party_uses()
    {
        var cistern = Themes.Get("cellar").Look("cistern");
        foreach (var side in Enum.GetValues<DoorSide>())
        {
            var o = cistern.Oriented(side);
            var b = o.BossStart!.Value;
            await Assert.That(o.Map.TileAt(b.X, b.Y)).IsEqualTo(Tile.Floor);
            await Assert.That(o.Map.Walkable(b)).IsTrue();
        }
    }

    [Test]
    public async Task Every_character_in_the_cellar_is_in_its_legend_and_named()
    {
        var cellar = Themes.Get("cellar");
        foreach (var look in cellar.Looks)
            foreach (var c in look.Rows.SelectMany(r => r).Distinct())
                await Assert.That(cellar.Legend.ContainsKey(c)).IsTrue().Because($"{look.Id}: '{c}'");
        foreach (var e in cellar.Legend.Values) await Assert.That(e.Name.Length).IsGreaterThan(0);
    }

    [Test]
    public async Task The_validator_names_a_wall_in_the_party_columns_and_an_unreachable_pocket()
    {
        var legend = Themes.Get("cellar").Legend;
        var rows = Enumerable.Repeat(new string('.', 16), 16).ToArray();
        rows[3] = "#...............";
        var bad = new RoomLook("bad", "Bad", "", "", false, rows, [new Pos(12, 8), new Pos(12, 9), new Pos(12, 10)], null, legend);
        await Assert.That(LookValidator.Check(bad).Any(e => e.Contains("party's columns"))).IsTrue();

        rows = Enumerable.Repeat(new string('.', 16), 16).ToArray();
        rows[2] = "..........#.....";  // a closed pocket needs a ring of walls
        rows[3] = "..........#.....";
        var ring = Enumerable.Repeat(new string('.', 16), 16).Select(r => r.ToCharArray()).ToArray();
        foreach (var (x, y) in new[] { (11, 10), (12, 10), (13, 10), (11, 11), (13, 11), (11, 12), (12, 12), (13, 12) }) ring[y][x] = '#';
        var pocket = new RoomLook("pocket", "Pocket", "", "", false, ring.Select(r => new string(r)).ToArray(), [new Pos(12, 8), new Pos(12, 9), new Pos(13, 8)], null, legend);
        await Assert.That(LookValidator.Check(pocket).Any(e => e.Contains("cannot be reached"))).IsTrue();
    }

    [Test]
    public async Task A_theme_written_and_read_again_is_the_same_theme()
    {
        var cellar = Themes.Get("cellar");
        var again = ThemeCodec.Read(ThemeCodec.Write(cellar));
        await Assert.That(ThemeCodec.Write(again)).IsEqualTo(ThemeCodec.Write(cellar));
        await Assert.That(again.Looks.Count).IsEqualTo(cellar.Looks.Count);
        await Assert.That(again.Look("cistern").BossStart).IsEqualTo(cellar.Look("cistern").BossStart);
    }

    [Test]
    public async Task A_bad_file_is_a_format_error_and_a_legend_without_floor_is_caught_by_the_validator()
    {
        await Assert.That(() => ThemeCodec.Read("{not json")).Throws<FormatException>();
        await Assert.That(() => ThemeCodec.Read("{\"id\":\"t\",\"name\":\"T\",\"about\":\"\",\"legend\":{},\"looks\":[{\"id\":\"a\",\"kind\":\"room\"}]}")).Throws<FormatException>();
        var noFloor = ThemeCodec.Read("{\"id\":\"t\",\"name\":\"T\",\"about\":\"\",\"legend\":{\"#\":{\"name\":\"Wall\",\"tile\":\"wall\"}},\"looks\":[]}");
        await Assert.That(LookValidator.Check(noFloor).Any(e => e.Contains("legend must define"))).IsTrue();
    }
}
