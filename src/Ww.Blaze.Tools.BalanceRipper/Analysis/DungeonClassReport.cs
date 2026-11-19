using Ww.Blaze.Tools.BalanceRipper.Model;
using Ww.Blaze.Tools.BalanceRipper.Simulation;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>
/// Values every class in a whole dungeon level instead of one fight (the single-fight <see cref="ClassReport"/> cannot show healing, wards or anything that pays over several rooms).
/// One slot of the base party (generic fighter, mage, rogue, fighter) is replaced by the class; the party plays the same generated dungeons as the unchanged base party
/// (paired comparison, same dice streams), with HP, healing surges and Wounds carried from room to room. Two in-level policies: rush (clear the rooms up to the boss door,
/// then the boss) and clear all rooms. Numbers are changes against the base party: points of completed levels (boss killed), Wounds per run, share of the surge pool spent,
/// and net reward per run (loot of completed levels minus the cure price of the Wounds gained, both in creature-cost units).
/// </summary>
public static class DungeonClassReport
{
    private sealed record Score(double Done, double Wounds, double Pool, double Net, double Downs);

    private static int Seed(int seed, int run, int stream) => unchecked((seed * 1_000_003 + run) * 7919 + stream);

    private static string Family(HeroArchetype c) => c.Armor switch { ArmorFamily.Heavy => "fighter", ArmorFamily.Light => "rogue", _ => "mage" };
    private static string Num(double v, int width, string fmt = "+0.0;-0.0;0.0") => v.ToString(fmt).PadLeft(width);

    public static void Run(DungeonConfig cfg, string[] baseParty, Distribution dist, int runs, int seed, int? threads, TextWriter w, string[]? only = null)
    {
        var basePlain = baseParty.Select(c => c.Split(':')[0].Trim().ToLowerInvariant()).ToArray();
        var slots = basePlain.Select((c, i) => (Class: c, Index: i)).GroupBy(x => x.Class).Select(g => g.First()).ToArray();
        var chosen = HeroClasses.All.Where(cls => only is null || only.Any(o => o.Equals(cls.Name, StringComparison.OrdinalIgnoreCase) || o.Equals(Family(cls), StringComparison.OrdinalIgnoreCase))).ToArray();
        var policies = new[] { new DungeonPolicy($"rush (clear {cfg.BossDoorAfter})", cfg.BossDoorAfter), new DungeonPolicy("clear all", cfg.Rooms) };
        double price = cfg.WoundCureFactor * Baseline.Cost(cfg.Level);
        int pool = DungeonRun.PoolSize(cfg, basePlain.Length);

        // parties: 0 = base, then every (class, slot)
        var parties = new List<(string Name, CreatureDefinition[] Party)> { ("base", DungeonFactory.Party(cfg.Level, basePlain, dist).Select(b => b.Definition).ToArray()) };
        foreach (var cls in chosen)
            foreach (var slot in slots)
                parties.Add(($"{cls.Name}@{slot.Class}", DungeonFactory.Party(cfg.Level, basePlain.Select((c, i) => i == slot.Index ? cls.Name : c), dist).Select(b => b.Definition).ToArray()));

        var results = new RunResult[policies.Length][][]; // [policy][party][run]
        for (int p = 0; p < policies.Length; p++) { results[p] = new RunResult[parties.Count][]; for (int q = 0; q < parties.Count; q++) results[p][q] = new RunResult[runs]; }
        var opts = new ParallelOptions { MaxDegreeOfParallelism = threads ?? Environment.ProcessorCount };
        Parallel.For(0, runs, opts, i =>
        {
            var level = DungeonFactory.Level(cfg, basePlain.Length, new Random(unchecked(seed * 7919 + i)));   // the same dungeon for every party and policy
            for (int p = 0; p < policies.Length; p++)
                for (int q = 0; q < parties.Count; q++)
                    results[p][q][i] = DungeonRun.Play(parties[q].Party, cfg, level, policies[p], new Random(Seed(seed, i, p)));
        });

        Score Of(int p, int q)
        {
            var rs = results[p][q];
            double banked = rs.Where(r => r.Completed).Sum(r => r.Reward) / runs;
            double wounds = rs.Average(r => r.WoundsGained);
            return new Score(rs.Count(r => r.Completed) * 100.0 / runs, wounds, pool == 0 ? 0 : rs.Average(r => r.PoolUsed) * 100.0 / pool, banked - wounds * price, rs.Average(r => r.Downs));
        }

        w.WriteLine();
        w.WriteLine($"Dungeon classes: base party {string.Join(",", basePlain)} at level {cfg.Level}, {cfg.Rooms} rooms, boss door after {cfg.BossDoorAfter}, free surges {cfg.FreeSurgesPerFight} per fight, pool {pool}, " +
                    $"mix {cfg.Mix}, distribution {dist}, {runs} dungeons per party (the same dungeons for every party).");
        w.WriteLine("Each row: one hero of the base party is replaced by the class. 'own' = replaces the generic hero of its own archetype; 'mean' = mean over the three slots.");
        w.WriteLine("done = points of completed levels (boss killed); wounds = Wounds per run; pool = points of the surge pool spent; net = reward kept minus cure price per run (creature-cost units);");
        w.WriteLine("all as changes against the base party. Noise on done is about 1 to 2 points at 600 dungeons.");

        for (int p = 0; p < policies.Length; p++)
        {
            var b = Of(p, 0);
            w.WriteLine();
            w.WriteLine($"== Policy: {policies[p].Name}. Base party: done {b.Done:F0} %, wounds {b.Wounds:F2}, pool used {b.Pool:F0} %, net {b.Net:F0}, downs {b.Downs:F1} ==");
            w.WriteLine($"{"class",-10}{"own: done",10}{"wounds",8}{"pool",7}{"net",7}  |{"mean: done",11}{"wounds",8}{"pool",7}{"net",7}  | done in the slot of: " + string.Join(" ", slots.Select(s => s.Class.PadLeft(7))));
            foreach (var cls in chosen)
            {
                var sc = slots.Select(s => Of(p, parties.FindIndex(x => x.Name == $"{cls.Name}@{s.Class}"))).ToArray();
                int own = Array.FindIndex(slots, s => s.Class == Family(cls));
                string ownCols = own < 0 ? new string(' ', 32) : Num(sc[own].Done - b.Done, 10) + Num(sc[own].Wounds - b.Wounds, 8, "+0.00;-0.00;0.00") + Num(sc[own].Pool - b.Pool, 7) + Num(sc[own].Net - b.Net, 7, "+0;-0;0");
                w.WriteLine($"{cls.Name,-10}{ownCols}  |{Num(sc.Average(s => s.Done) - b.Done, 11)}{Num(sc.Average(s => s.Wounds) - b.Wounds, 8, "+0.00;-0.00;0.00")}{Num(sc.Average(s => s.Pool) - b.Pool, 7)}{Num(sc.Average(s => s.Net) - b.Net, 7, "+0;-0;0")}  |{"",22}" +
                            string.Join(" ", sc.Select(s => Num(s.Done - b.Done, 7))));
            }
        }
    }
}
