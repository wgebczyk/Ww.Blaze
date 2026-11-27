using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

public class BattleMapPathTests
{
    [Test]
    public async Task Across_open_ground_the_path_keeps_to_the_straight_line_and_does_not_bend_late()
    {
        var path = BattleMap.OpenPath(new Pos(0, 0), new Pos(6, 2));
        await Assert.That(path.Count).IsEqualTo(6);                                                  // as short as any
        await Assert.That(path[^1]).IsEqualTo(new Pos(6, 2));
        // never further than a square from the line (a diagonal first and a long straight run would stray 2 squares)
        foreach (var p in path) await Assert.That(Math.Abs(2.0 * p.X - 6.0 * p.Y) / Math.Sqrt(40) <= 1.0).IsTrue().Because($"{p} strays from the line");
        // a diagonal target: straight along the diagonal
        await Assert.That(BattleMap.OpenPath(new Pos(0, 0), new Pos(3, 3))).IsEquivalentTo([new Pos(1, 1), new Pos(2, 2), new Pos(3, 3)], CollectionOrdering.Matching);
        // a straight target: straight
        await Assert.That(BattleMap.OpenPath(new Pos(0, 0), new Pos(0, 3))).IsEquivalentTo([new Pos(0, 1), new Pos(0, 2), new Pos(0, 3)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Every_step_of_an_open_path_is_one_square_and_one_step_further_from_the_start()
    {
        for (int tx = -9; tx <= 9; tx++)
        for (int ty = -9; ty <= 9; ty++)
        {
            var from = new Pos(10, 10); var to = new Pos(10 + tx, 10 + ty);
            var prev = from; int k = 0;
            foreach (var p in BattleMap.OpenPath(from, to))
            {
                k++;
                await Assert.That(Math.Max(Math.Abs(p.X - prev.X), Math.Abs(p.Y - prev.Y))).IsEqualTo(1);
                    await Assert.That(Math.Max(Math.Abs(p.X - from.X), Math.Abs(p.Y - from.Y))).IsEqualTo(k);
                    prev = p;
            }
            await Assert.That(prev).IsEqualTo(to);
            }
    }
}