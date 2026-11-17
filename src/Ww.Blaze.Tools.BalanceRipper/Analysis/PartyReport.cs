using Ww.Blaze.Tools.BalanceRipper.Model;
using Ww.Blaze.Tools.BalanceRipper.Simulation;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>
/// Plays every party of <c>size</c> different classes (126 parties of 4 from the 9 classes) on the probe ladder (win over 4-6 monsters, a harder
/// ladder than the class report's because full parties of 4 nearly always win 2-4) and ranks them, then shows
/// what each class adds on average (the mean win of the parties that contain it against the mean of all parties), and how the attack-bonus
/// stacking rule changes the parties with several buffers. All parties meet the same dice, so differences are paired.
/// </summary>
public static class PartyReport
{
    private sealed record Score(double Win, double HpLost);

    private static Score Measure(IReadOnlyList<DungeonReport.RoomStat> ladder) => new(
        ladder.Where(s => s.Name is "4 monsters" or "5 monsters" or "6 monsters").Average(s => s.Win),
        ladder.Where(s => s.Name is not "boss room" and not "1 monsters" and not "2 monsters").Average(s => s.HpLost));

    private static IEnumerable<int[]> Combinations(int n, int k)
    {
        var idx = Enumerable.Range(0, k).ToArray();
        while (true)
        {
            yield return (int[])idx.Clone();
            int i = k - 1;
            while (i >= 0 && idx[i] == n - k + i) i--;
            if (i < 0) yield break;
            idx[i]++;
            for (int j = i + 1; j < k; j++) idx[j] = idx[j - 1] + 1;
        }
    }

    private static Score[] PlayAll(DungeonConfig cfg, string[][] parties, Distribution dist, IReadOnlyList<(string Name, Room Room)> rooms, int runs, int seed, int? threads)
    {
        var scores = new Score[parties.Length];
        Parallel.For(0, parties.Length, new ParallelOptions { MaxDegreeOfParallelism = threads ?? Environment.ProcessorCount }, i =>
        {
            var defs = DungeonFactory.Party(cfg.Level, parties[i], dist).Select(b => b.Definition).ToArray();
            scores[i] = Measure(DungeonReport.Ladder(defs, rooms, runs, seed, threads));
        });
        return scores;
    }

    public static void Run(DungeonConfig cfg, int size, Distribution dist, int runs, int seed, int? threads, TextWriter w, int top = 10)
    {
        var classes = HeroClasses.All.Select(c => c.Name).ToArray();
        var parties = Combinations(classes.Length, size).Select(c => c.Select(i => classes[i]).ToArray()).ToArray();
        var rooms = DungeonReport.LadderRooms(cfg, size, seed, 6);

        var scores = PlayAll(cfg, parties, dist, rooms, runs, seed, threads);
        var order = Enumerable.Range(0, parties.Length).OrderByDescending(i => scores[i].Win).ThenBy(i => scores[i].HpLost).ToArray();
        double meanWin = scores.Average(s => s.Win), meanHp = scores.Average(s => s.HpLost);

        w.WriteLine();
        w.WriteLine($"Parties: all {parties.Length} parties of {size} different classes at level {cfg.Level}, mix {cfg.Mix}, {runs} fights per room, distribution {dist}.");
        w.WriteLine($"Mean over all parties: win {meanWin:P0} (4-6 monsters), HP lost {meanHp:P0} (3-6 monsters). Noise is about 1-2 points; a party of 4 is not a balanced pick,");
        w.WriteLine("so read the ranking as 'which classes team up', and the class table as 'what a class adds to a random party'.");

        void Rows(IEnumerable<int> ids)
        {
            foreach (var i in ids)
                w.WriteLine($"  {string.Join(" + ", parties[i]),-48}{scores[i].Win,8:P0}{scores[i].HpLost,9:P0}");
        }
        w.WriteLine();
        w.WriteLine($"Best {top}:{"",39}  win   HP lost");
        Rows(order.Take(top));
        w.WriteLine($"Worst {top}:");
        Rows(order.TakeLast(top).Reverse());

        w.WriteLine();
        w.WriteLine("What each class adds (mean over the parties that contain it, against the mean of all parties):");
        w.WriteLine($"  {"class",-10}{"parties",8}{"win",8}{"HP lost",9}   best partner(s)");
        foreach (var (cls, ci) in classes.Select((c, i) => (c, i)).OrderByDescending(x => Mean(x.c)))
        {
            var with = Enumerable.Range(0, parties.Length).Where(i => parties[i].Contains(cls)).ToArray();
            // partner synergy: mean win of the parties with the class and a given partner, against that class's mean
            var partners = classes.Where(p => p != cls)
                .Select(p => (Partner: p, Win: with.Where(i => parties[i].Contains(p)).Average(i => scores[i].Win)))
                .OrderByDescending(x => x.Win).Take(2).Select(x => x.Partner);
            w.WriteLine($"  {cls,-10}{with.Length,8}{(Mean(cls) - meanWin) * 100,+8:+0.0;-0.0}{(with.Average(i => scores[i].HpLost) - meanHp) * 100,+9:+0.0;-0.0}   {string.Join(", ", partners)}");
        }

        double Mean(string cls) => Enumerable.Range(0, parties.Length).Where(i => parties[i].Contains(cls)).Average(i => scores[i].Win);

        // stacking rule: parties with two or more buffers (Marshal, Bard, Cleric: ally bonuses and resist)
        var buffers = new[] { "marshal", "bard", "cleric" };
        var multi = Enumerable.Range(0, parties.Length).Where(i => parties[i].Count(c => buffers.Contains(c)) >= 2).ToArray();
        if (multi.Length > 0)
        {
            bool stack = AllyEffects.Stack;
            try
            {
                AllyEffects.Stack = !stack;
                var other = PlayAll(cfg, multi.Select(i => parties[i]).ToArray(), dist, rooms, runs, seed, threads);
                double dWin = multi.Select((i, k) => (other[k].Win - scores[i].Win) * 100).Average();
                double dHp = multi.Select((i, k) => (other[k].HpLost - scores[i].HpLost) * 100).Average();
                w.WriteLine();
                w.WriteLine($"Stacking: {multi.Length} parties with two or more of {string.Join(", ", buffers)}. Same-kind bonuses {(stack ? "stacking (this run)" : "capped at the highest (this run)")} against {(stack ? "capped" : "stacking")}:");
                w.WriteLine($"  switching to {(stack ? "the cap" : "stacking")} changes win by {dWin:+0.0;-0.0} points and HP lost by {dHp:+0.0;-0.0} points on average.");
                foreach (var i in multi.Select((i, k) => (i, k)).OrderByDescending(x => Math.Abs(other[x.k].Win - scores[x.i].Win)).Take(3))
                    w.WriteLine($"  largest: {string.Join(" + ", parties[i.i]),-40}{(other[i.k].Win - scores[i.i].Win) * 100,+7:+0.0;-0.0} win");
            }
            finally { AllyEffects.Stack = stack; }
        }
    }
}
