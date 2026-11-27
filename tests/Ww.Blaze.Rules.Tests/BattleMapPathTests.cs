using Xunit;

namespace Ww.Blaze.Rules.Tests;

public class BattleMapPathTests
{
    [Fact]
    public void Across_open_ground_the_path_keeps_to_the_straight_line_and_does_not_bend_late()
    {
        var path = BattleMap.OpenPath(new Pos(0, 0), new Pos(6, 2));
        Assert.Equal(6, path.Count);                                                  // as short as any
        Assert.Equal(new Pos(6, 2), path[^1]);
        // never further than a square from the line (a diagonal first and a long straight run would stray 2 squares)
        foreach (var p in path) Assert.True(Math.Abs(2.0 * p.X - 6.0 * p.Y) / Math.Sqrt(40) <= 1.0, $"{p} strays from the line");
        // a diagonal target: straight along the diagonal
        Assert.Equal([new Pos(1, 1), new Pos(2, 2), new Pos(3, 3)], BattleMap.OpenPath(new Pos(0, 0), new Pos(3, 3)));
        // a straight target: straight
        Assert.Equal([new Pos(0, 1), new Pos(0, 2), new Pos(0, 3)], BattleMap.OpenPath(new Pos(0, 0), new Pos(0, 3)));
    }

    [Fact]
    public void Every_step_of_an_open_path_is_one_square_and_one_step_further_from_the_start()
    {
        for (int tx = -9; tx <= 9; tx++)
        for (int ty = -9; ty <= 9; ty++)
        {
            var from = new Pos(10, 10); var to = new Pos(10 + tx, 10 + ty);
            var prev = from; int k = 0;
            foreach (var p in BattleMap.OpenPath(from, to))
            {
                k++;
                Assert.Equal(1, Math.Max(Math.Abs(p.X - prev.X), Math.Abs(p.Y - prev.Y)));
                Assert.Equal(k, Math.Max(Math.Abs(p.X - from.X), Math.Abs(p.Y - from.Y)));
                prev = p;
            }
            Assert.Equal(to, prev);
        }
    }
}
