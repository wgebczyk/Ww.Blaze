using Ww.Blaze.Content;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>Per-creature accumulators, indexed [side][creature]; side 0 = hero, 1 = enemy.</summary>
public sealed class CreatureTotals
{
    public long[][] Fights { get; }
    public long[][] Wins { get; }
    public long[][] Survived { get; }
    public long[][] DamageDealt { get; }
    public long[][] DamageTaken { get; }

    public CreatureTotals(int creatures)
    {
        long[][] Make() => [new long[creatures], new long[creatures]];
        Fights = Make(); Wins = Make(); Survived = Make(); DamageDealt = Make(); DamageTaken = Make();
    }

    public void Add(CreatureTotals o)
    {
        for (int s = 0; s < 2; s++)
            for (int i = 0; i < Fights[s].Length; i++)
            {
                Fights[s][i] += o.Fights[s][i]; Wins[s][i] += o.Wins[s][i]; Survived[s][i] += o.Survived[s][i];
                DamageDealt[s][i] += o.DamageDealt[s][i]; DamageTaken[s][i] += o.DamageTaken[s][i];
            }
    }
}

public sealed class MatchupResult
{
    public required int[] Heroes { get; init; }
    public required int[] Enemies { get; init; }
    public int HeroCost { get; init; }
    public int EnemyCost { get; init; }
    public int Runs { get; set; }
    public int HeroWins { get; set; }
    public int EnemyWins { get; set; }
    public int Draws { get; set; }
    public long TotalRounds { get; set; }
    public required CreatureTotals Totals { get; init; }

    public double HeroWinRate => (double)HeroWins / Runs;
    public double AvgRounds => (double)TotalRounds / Runs;
}

public static class MatchupRunner
{
    /// <summary>Every pair of heroes vs every group of 1..3 enemies; each creature type appears at most once in the whole battle.</summary>
    public static List<(int[] Heroes, int[] Enemies)> BuildMatchups(int creatureCount, int heroCount = 2, int maxEnemies = 3)
    {
        var heroGroups = Combinations(creatureCount, heroCount);
        var list = new List<(int[], int[])>();
        for (int e = 1; e <= maxEnemies; e++)
            foreach (var enemies in Combinations(creatureCount, e))
                foreach (var heroes in heroGroups)
                    if (!heroes.Intersect(enemies).Any())
                        list.Add((heroes, enemies));
        return list;
    }

    private static List<int[]> Combinations(int n, int k)
    {
        var result = new List<int[]>();
        void Rec(int start, List<int> cur)
        {
            if (cur.Count == k) { result.Add(cur.ToArray()); return; }
            for (int i = start; i < n; i++) { cur.Add(i); Rec(i + 1, cur); cur.RemoveAt(cur.Count - 1); }
        }
        Rec(0, new List<int>());
        return result;
    }

    public static MatchupResult[] RunAll(RulesConfig rules, IReadOnlyList<CreatureDefinition> creatures, int runs, int seed, int? maxParallelism = null)
    {
        var matchups = BuildMatchups(creatures.Count);
        var results = new MatchupResult[matchups.Count];
        var opts = new ParallelOptions { MaxDegreeOfParallelism = maxParallelism ?? Environment.ProcessorCount };

        Parallel.For(0, matchups.Count, opts, i =>
        {
            var (h, e) = matchups[i];
            results[i] = RunMatchup(rules, creatures, h, e, runs, new Rng(unchecked(seed * 1_000_003 + i)));
        });
        return results;
    }

    private static MatchupResult RunMatchup(RulesConfig rules, IReadOnlyList<CreatureDefinition> creatures, int[] heroes, int[] enemies, int runs, Rng rng)
    {
        var heroDefs = heroes.Select(i => creatures[i]).ToArray();
        var enemyDefs = enemies.Select(i => creatures[i]).ToArray();
        var res = new MatchupResult
        {
            Heroes = heroes,
            Enemies = enemies,
            HeroCost = heroDefs.Sum(c => c.Cost),
            EnemyCost = enemyDefs.Sum(c => c.Cost),
            Runs = runs,
            Totals = new CreatureTotals(creatures.Count)
        };

        for (int r = 0; r < runs; r++)
        {
            var fight = new Encounter(heroDefs, enemyDefs, rng, rules).Run();
            res.TotalRounds += fight.Rounds;
            switch (fight.Outcome)
            {
                case Outcome.HeroesWin: res.HeroWins++; break;
                case Outcome.EnemiesWin: res.EnemyWins++; break;
                default: res.Draws++; break;
            }

            int h = 0, e = 0;
            foreach (var c in fight.Combatants) // combatants are listed heroes first, then enemies
            {
                int side = c.IsHero ? 0 : 1;
                int idx = c.IsHero ? heroes[h++] : enemies[e++];
                bool won = (fight.Outcome == Outcome.HeroesWin) == c.IsHero && fight.Outcome != Outcome.Draw;
                var t = res.Totals;
                t.Fights[side][idx]++;
                if (won) t.Wins[side][idx]++;
                if (c.Alive) t.Survived[side][idx]++;
                t.DamageDealt[side][idx] += c.DamageDealt;
                t.DamageTaken[side][idx] += c.DamageTaken;
            }
        }
        return res;
    }
}
