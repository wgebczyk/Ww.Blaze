using Ww.Blaze.Tools.BalanceRipper.Model;
using Ww.Blaze.Tools.BalanceRipper.Simulation;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>
/// Fixed hero team vs every group of 1/2/3 different opponents (never reusing a hero type).
/// Shows how much of the heroes' total HP is left after the battle (0 = party wiped).
/// </summary>
public static class HpHistogram
{
    private const int Bins = 10;                 // (0,10%], (10,20%] ... (90,100%]; plus a separate "wiped" bin
    private sealed class Combo
    {
        public required int[] Enemies;
        public int[] Hist = new int[Bins + 1];   // [0] = party wiped, [1..10] = remaining HP bins
        public double HpSum, HpSumOnWin, FoeHpSum;
        public int Wins, Draws;
        public double Rounds;
    }

    public static void Run(IReadOnlyList<CreatureDefinition> cs, string[] heroIds, int runs, int seed, int? threads, TextWriter w)
    {
        var heroIdx = heroIds.Select(id => cs.ToList().FindIndex(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase))).ToArray();
        if (heroIdx.Any(i => i < 0)) throw new ArgumentException($"Unknown hero id in '{string.Join(',', heroIds)}'. Known: {string.Join(", ", cs.Select(c => c.Id))}");
        var heroDefs = heroIdx.Select(i => cs[i]).ToArray();
        int heroMaxHp = heroDefs.Sum(c => c.HitPoints);
        var others = Enumerable.Range(0, cs.Count).Except(heroIdx).ToArray();

        var combos = new List<Combo>();
        for (int n = 1; n <= 3; n++)
            foreach (var g in Subsets(others, n)) combos.Add(new Combo { Enemies = g });

        Parallel.For(0, combos.Count, new ParallelOptions { MaxDegreeOfParallelism = threads ?? Environment.ProcessorCount }, ci =>
        {
            var c = combos[ci];
            var rng = new Random(unchecked(seed * 1_000_003 + ci));
            var foeDefs = c.Enemies.Select(i => cs[i]).ToArray();
            int foeMaxHp = foeDefs.Sum(d => d.HitPoints);
            for (int r = 0; r < runs; r++)
            {
                var f = new Encounter(heroDefs, foeDefs, rng).Run();
                int hp = f.Combatants.Where(x => x.IsHero).Sum(x => x.Hp);
                int foeHp = f.Combatants.Where(x => !x.IsHero).Sum(x => x.Hp);
                c.Hist[hp == 0 ? 0 : Math.Min(Bins, 1 + (hp - 1) * Bins / heroMaxHp)]++;
                c.HpSum += hp; c.FoeHpSum += foeHp; c.Rounds += f.Rounds;
                if (f.Outcome == Outcome.HeroesWin) { c.Wins++; c.HpSumOnWin += hp; }
                else if (f.Outcome == Outcome.Draw) c.Draws++;
            }
        });

        w.WriteLine();
        w.WriteLine($"Heroes: {string.Join(" + ", heroDefs.Select(d => $"{d.Name} ({d.HitPoints} HP)"))}  = {heroMaxHp} HP total, {runs} runs per opponent group");
        w.WriteLine("Metric: heroes' combined HP left when the battle ends (% of their max). 'wiped' = both heroes dead.");

        for (int n = 1; n <= 3; n++)
        {
            var group = combos.Where(c => c.Enemies.Length == n).ToList();
            var hist = new long[Bins + 1];
            foreach (var c in group) for (int b = 0; b <= Bins; b++) hist[b] += c.Hist[b];
            long total = hist.Sum();

            w.WriteLine();
            w.WriteLine($"=== 2 heroes vs {n} opponent{(n > 1 ? "s" : "")}  ({group.Count} group{(group.Count > 1 ? "s" : "")}, {total:N0} fights) ===");
            Chart(w, hist, total);
            w.WriteLine($"{"opponents",-52}{"cost",5}{"hero win%",10}{"avg HP left",12}{"HP left|win",12}{"foe HP left",12}{"rounds",8}");
            foreach (var c in group.OrderByDescending(c => c.Wins))
            {
                string name = string.Join(" + ", c.Enemies.Select(i => cs[i].Name));
                int foeMax = c.Enemies.Sum(i => cs[i].HitPoints);
                double winHp = c.Wins == 0 ? double.NaN : 100 * c.HpSumOnWin / c.Wins / heroMaxHp;
                w.WriteLine($"{name,-52}{c.Enemies.Sum(i => cs[i].Cost),5}{100.0 * c.Wins / runs,9:F1}%{100 * c.HpSum / runs / heroMaxHp,11:F1}%{winHp,11:F1}%{100 * c.FoeHpSum / runs / foeMax,11:F1}%{c.Rounds / runs,8:F1}");
            }
        }
    }

    private static void Chart(TextWriter w, long[] hist, long total)
    {
        const int width = 50;
        long max = hist.Max();
        for (int b = 0; b <= Bins; b++)
        {
            string label = b == 0 ? "wiped" : $"{(b - 1) * 10 + 1,3}-{b * 10,3}%";
            int bar = max == 0 ? 0 : (int)Math.Round((double)hist[b] / max * width);
            w.WriteLine($"{label,9} | {new string(b == 0 ? '#' : '█', bar),-width} {100.0 * hist[b] / total,5:F1}%");
        }
    }

    private static IEnumerable<int[]> Subsets(int[] items, int k)
    {
        IEnumerable<int[]> Rec(int start, List<int> cur)
        {
            if (cur.Count == k) { yield return cur.ToArray(); yield break; }
            for (int i = start; i < items.Length; i++)
            {
                cur.Add(items[i]);
                foreach (var s in Rec(i + 1, cur)) yield return s;
                cur.RemoveAt(cur.Count - 1);
            }
        }
        return Rec(0, new List<int>());
    }
}
