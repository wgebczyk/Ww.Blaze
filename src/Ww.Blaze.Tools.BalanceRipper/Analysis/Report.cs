using System.Globalization;
using System.Text;
using Ww.Blaze.Tools.BalanceRipper.Model;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

public static class Report
{
    private static string Names(IReadOnlyList<CreatureDefinition> cs, int[] idx) =>
        string.Join(" + ", idx.Select(i => cs[i].Name));

    public static void Print(IReadOnlyList<CreatureDefinition> cs, MatchupResult[] results, int runs, TextWriter w)
    {
        var total = new CreatureTotals(cs.Count);
        foreach (var r in results) total.Add(r.Totals);

        w.WriteLine();
        w.WriteLine("== Creatures: how they perform (all matchups, equal weight) ==");
        w.WriteLine($"{"creature",-20}{"lvl",4}{"cost",5}{"HP",5} | {"win% as hero",13}{"win% as foe",12}{"survive%",10}{"dmg/fight",11}{"dmg taken",11}{"dmg/cost",10}");
        for (int i = 0; i < cs.Count; i++)
        {
            double Rate(long[][] a, long[][] f, int s) => f[s][i] == 0 ? double.NaN : 100.0 * a[s][i] / f[s][i];
            long fights = total.Fights[0][i] + total.Fights[1][i];
            double dealt = (double)(total.DamageDealt[0][i] + total.DamageDealt[1][i]) / fights;
            double taken = (double)(total.DamageTaken[0][i] + total.DamageTaken[1][i]) / fights;
            double surv = 100.0 * (total.Survived[0][i] + total.Survived[1][i]) / fights;
            w.WriteLine($"{cs[i].Name,-20}{cs[i].Level,4}{cs[i].Cost,5}{cs[i].HitPoints,5} | " +
                        $"{Rate(total.Wins, total.Fights, 0),12:F1}%{Rate(total.Wins, total.Fights, 1),11:F1}%{surv,9:F1}%{dealt,11:F1}{taken,11:F1}{dealt / cs[i].Cost,10:F2}");
        }

        w.WriteLine();
        w.WriteLine("== Does cost predict the outcome? (hero cost / enemy cost) ==");
        w.WriteLine($"{"ratio",-14}{"matchups",9}{"hero win%",11}");
        double[] edges = [0, 0.5, 0.75, 1.0, 1.5, 2.0, 3.0, double.MaxValue];
        for (int b = 0; b < edges.Length - 1; b++)
        {
            var group = results.Where(r => (double)r.HeroCost / r.EnemyCost >= edges[b] && (double)r.HeroCost / r.EnemyCost < edges[b + 1]).ToArray();
            if (group.Length == 0) continue;
            string label = edges[b + 1] == double.MaxValue ? $">= {edges[b]:0.##}" : $"{edges[b]:0.##} - {edges[b + 1]:0.##}";
            w.WriteLine($"{label,-14}{group.Length,9}{100.0 * group.Average(r => r.HeroWinRate),10:F1}%");
        }

        w.WriteLine();
        w.WriteLine("== Hero win% by enemy count (2 heroes vs N) ==");
        foreach (var g in results.GroupBy(r => r.Enemies.Length).OrderBy(g => g.Key))
            w.WriteLine($"2 vs {g.Key}: {100.0 * g.Average(r => r.HeroWinRate),5:F1}%   avg rounds {g.Average(r => r.AvgRounds):F1}   ({g.Count()} matchups x {runs} runs)");

        w.WriteLine();
        w.WriteLine("== Most lopsided matchups (cost-adjusted outliers help spot broken creatures) ==");
        void Top(string title, IEnumerable<MatchupResult> src)
        {
            w.WriteLine(title);
            foreach (var r in src.Take(8))
                w.WriteLine($"  {100 * r.HeroWinRate,5:F1}%  cost {r.HeroCost,3} vs {r.EnemyCost,3}  {Names(cs, r.Heroes)}  vs  {Names(cs, r.Enemies)}");
        }
        Top("Heroes win most while being LESS costly (good value / possibly overpowered):",
            results.Where(r => r.HeroCost < r.EnemyCost).OrderByDescending(r => r.HeroWinRate));
        Top("Heroes lose most while being MORE costly (bad value / possibly underpowered):",
            results.Where(r => r.HeroCost > r.EnemyCost).OrderBy(r => r.HeroWinRate));
    }

    public static void WriteCsv(IReadOnlyList<CreatureDefinition> cs, MatchupResult[] results, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("heroes,enemies,enemyCount,heroCost,enemyCost,runs,heroWinRate,enemyWinRate,drawRate,avgRounds");
        var inv = CultureInfo.InvariantCulture;
        foreach (var r in results)
            sb.AppendLine(string.Join(',',
                $"\"{Names(cs, r.Heroes)}\"", $"\"{Names(cs, r.Enemies)}\"", r.Enemies.Length, r.HeroCost, r.EnemyCost, r.Runs,
                r.HeroWinRate.ToString("F4", inv), ((double)r.EnemyWins / r.Runs).ToString("F4", inv),
                ((double)r.Draws / r.Runs).ToString("F4", inv), r.AvgRounds.ToString("F2", inv)));
        File.WriteAllText(path, sb.ToString());
    }
}
