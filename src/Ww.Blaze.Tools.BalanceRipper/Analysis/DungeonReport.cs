using Ww.Blaze.Content;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>Plays the same random dungeon levels under several party policies and prints one row per policy.</summary>
public static class DungeonReport
{
    /// <summary>Deterministic seed for one run (string.GetHashCode and HashCode are randomized per process).</summary>
    private static int Seed(int seed, int run, int stream) => unchecked((seed * 1_000_003 + run) * 7919 + stream);

    public static List<DungeonPolicy> DefaultPolicies(DungeonConfig cfg)
    {
        var list = new List<DungeonPolicy>();
        for (int k = cfg.BossDoorAfter; k <= cfg.Rooms; k++)
            list.Add(new DungeonPolicy(k == cfg.BossDoorAfter ? $"rush (clear {k})" : $"clear {k}", k));
        list.Add(new DungeonPolicy("clear all, stop at pool<=50%", cfg.Rooms, StopPoolFraction: 0.5));
        list.Add(new DungeonPolicy("clear all, stop at pool<=25%", cfg.Rooms, StopPoolFraction: 0.25));
        list.Add(new DungeonPolicy("clear all, reserve 2", cfg.Rooms, Reserve: 2));
        return list;
    }

    /// <summary>Calibration ladder: the full-HP party against 1..max level-typical monsters (and the boss room), single fights.</summary>
    public static void Probe(DungeonConfig cfg, IReadOnlyList<HeroBuild> builds, int runs, int seed, int maxMonsters, int? threads, TextWriter w)
    {
        var party = builds.Select(b => b.Definition).ToArray();
        int partyHp = party.Sum(p => p.HitPoints), partyCost = party.Sum(p => p.Cost);
        w.WriteLine();
        w.WriteLine($"Probe: party of {party.Length} at level {cfg.Level} (party HP {partyHp}, cost {partyCost}) vs level-typical monsters, full HP, {runs} fights each");
        w.WriteLine($"{"enemies",-10} {"cost",5} {"x party",8} {"win",5} {"HP lost",8} {"downs",6} {"rounds",7}");

        foreach (var s in Ladder(cfg.Rules, party, LadderRooms(cfg, party.Length, seed, maxMonsters), runs, seed, threads))
            w.WriteLine($"{s.Name,-10} {s.Cost,5} {s.Cost / (double)partyCost,8:F2} {s.Win,5:P0} {s.HpLost,8:P0} {s.Downs,6:F1} {s.Rounds,7:F1}");
    }

    public sealed record RoomStat(string Name, int Cost, double Win, double HpLost, double Downs, double Rounds);

    /// <summary>The probe ladder rooms: 1..max level-typical monsters, then the boss room. The same for every party of a given seed.</summary>
    public static List<(string Name, Room Room)> LadderRooms(DungeonConfig cfg, int partySize, int seed, int maxMonsters)
    {
        var rooms = new List<(string Name, Room Room)>();
        var templates = DungeonFactory.Templates(cfg.Mix);
        for (int k = 1; k <= maxMonsters; k++)
        {
            var rng0 = new Rng(seed + k);
            rooms.Add(($"{k} monsters", new Room(Enumerable.Range(0, k).Select(_ => DungeonFactory.Monster(cfg.Rules, cfg.Level, templates[rng0.Next(templates.Length)])).ToArray())));
        }
        rooms.Add(("boss room", DungeonFactory.Level(cfg, partySize, new Rng(seed)).Boss));
        return rooms;
    }

    /// <summary>Plays the full-HP party <paramref name="runs"/> times against each room. Runs are independent (a seed per run) and play in
    /// parallel; per-run results are summed in run order, so the output does not depend on the thread count. The seeds do not depend on
    /// the party, so two parties meet the same dice (less noise when they are compared).</summary>
    public static List<RoomStat> Ladder(RulesConfig rules, CreatureDefinition[] party, IReadOnlyList<(string Name, Room Room)> rooms, int runs, int seed, int? threads)
    {
        int partyHp = party.Sum(p => p.HitPoints);
        var roomStats = new RoomStat[rooms.Count];
        var opts = new ParallelOptions { MaxDegreeOfParallelism = threads ?? Environment.ProcessorCount };
        // rooms play in parallel too (nested with the runs), so a small number of runs still keeps every core busy
        Parallel.For(0, rooms.Count, opts, ri =>
        {
            var (name, room) = rooms[ri];
            var win = new bool[runs];
            var lostPer = new int[runs];
            var downsPer = new int[runs];
            var roundsPer = new int[runs];
            Parallel.For(0, runs, opts, i =>
            {
                var fight = new Encounter(party, room.Enemies, new Rng(Seed(seed, i, name.Length * 31 + name[0])), rules).Run();
                win[i] = fight.Outcome == Outcome.HeroesWin;
                roundsPer[i] = fight.Rounds;
                for (int h = 0; h < party.Length; h++)
                {
                    lostPer[i] += party[h].HitPoints - fight.Combatants[h].Hp;
                    if (fight.Combatants[h].Hp == 0) downsPer[i]++;
                }
            });
            roomStats[ri] = new RoomStat(name, room.Cost, win.Count(x => x) / (double)runs, lostPer.Sum(x => (long)x) / (double)runs / partyHp,
                downsPer.Sum() / (double)runs, roundsPer.Sum(x => (long)x) / (double)runs);
        });
        return roomStats.ToList();
    }

    /// <summary>Several levels in a row with Wounds carried over; compares in-level policies and town-visit rules.</summary>
    public static void RunCampaign(DungeonConfig cfg, IReadOnlyList<HeroBuild> builds, int levels, int campaigns, int seed, int? threads, TextWriter w)
    {
        var party = builds.Select(b => b.Definition).ToArray();
        var policies = new[]
        {
            new DungeonPolicy($"rush (clear {cfg.BossDoorAfter})", cfg.BossDoorAfter),
            new DungeonPolicy($"clear {cfg.BossDoorAfter + 1}", cfg.BossDoorAfter + 1),
            new DungeonPolicy("clear all, stop at pool<=25%", cfg.Rooms, StopPoolFraction: 0.25),
            new DungeonPolicy("clear all", cfg.Rooms),
        };
        int[] thresholds = [1, 2, 3, 0];

        w.WriteLine();
        w.WriteLine($"Campaign: {levels} levels in a row at level {cfg.Level}, {campaigns} campaigns per row; HP restored between levels, Wounds are not.");
        w.WriteLine($"Town visit = all Wounds cured for {cfg.WoundCureFactor:F1} x creature cost ({cfg.WoundCureFactor * Baseline.Cost(cfg.Level):F0}) each; forced = after a failed level.");
        foreach (var b in builds) w.WriteLine($"  {b.Definition.Name} HP {b.Definition.HitPoints}");
        w.WriteLine();
        w.WriteLine($"{"in-level policy",-30} {"town at",8} {"done",5} {"lvls/visit",10} {"forced",6} {"wnd@start",9} {"cure/lvl",9} {"banked/lvl",10} {"net/lvl",8}  done by top wounds at start (0/1/2/3)");

        foreach (var policy in policies)
        foreach (int t in thresholds)
        {
            var results = new CampaignResult[campaigns];
            var opts = new ParallelOptions { MaxDegreeOfParallelism = threads ?? Environment.ProcessorCount };
            Parallel.For(0, campaigns, opts, i =>
                results[i] = Campaign.Play(party, cfg, policy, t, levels,
                    new Rng(unchecked(seed * 7919 + i)), new Rng(Seed(seed, i, t * 101 + Array.IndexOf(policies, policy)))));

            double total = (double)levels * campaigns;
            double done = results.Sum(r => r.Completed) / total;
            double visits = results.Sum(r => r.TownVisits);
            string perVisit = visits == 0 ? "-" : (total / visits).ToString("F1");
            double forced = results.Sum(r => r.ForcedVisits) / total;
            double wnd = results.Sum(r => r.StartWounds) / total / party.Length;
            double cure = (double)results.Sum(r => r.CureCost) / total;
            double banked = (double)results.Sum(r => r.Banked) / total;
            var buckets = Enumerable.Range(0, 4).Select(k =>
            {
                int tries = results.Sum(r => r.Tries[k]);
                return tries < 30 ? "-" : (100.0 * results.Sum(r => r.Successes[k]) / tries).ToString("F0");
            });
            w.WriteLine($"{policy.Name,-30} {(t == 0 ? "failure" : $"{t} wound"),8} {done,5:P0} {perVisit,10} {forced,6:P0} {wnd,9:F2} {cure,9:F0} {banked,10:F0} {banked - cure,8:F0}  {string.Join(" / ", buckets)}");
        }
        w.WriteLine();
        w.WriteLine("done = share of levels completed; lvls/visit = levels played per town visit; forced = levels that ended in a forced trip home;");
        w.WriteLine("wnd@start = average Wounds per hero when a level starts; cure/lvl, banked/lvl, net/lvl = per level played; net = banked - cure cost.");
    }

    public static void Run(DungeonConfig cfg, IReadOnlyList<HeroBuild> builds, IReadOnlyList<DungeonPolicy> policies,
        int runs, int seed, int? threads, TextWriter w)
    {
        var party = builds.Select(b => b.Definition).ToArray();
        int pool = DungeonRun.PoolSize(cfg, party.Length);

        w.WriteLine();
        w.WriteLine($"Dungeon: level {cfg.Level}, {cfg.Rooms} rooms, boss door after {cfg.BossDoorAfter}, " +
                    $"{cfg.FreeSurgesPerFight} free surge/fight + pool {pool}, surge = {cfg.SurgeFraction:P0} max HP, {runs} runs per policy");
        foreach (var b in builds)
        {
            var d = b.Definition;
            var basic = d.Attacks[0];
            w.WriteLine($"  {d.Name,-24} HP {d.HitPoints,3}  AC {d.Defenses.ArmorClass}  F/R/W {d.Defenses.Fortitude}/{d.Defenses.Reflex}/{d.Defenses.Will}" +
                        $"  basic +{basic.AttackHit.AttackModifier} for {basic.Results[0].Value}   ({b.Attributes})");
        }
        var sample = DungeonFactory.Level(cfg, party.Length, new Rng(seed));
        w.WriteLine($"  sample level: room costs {string.Join(" ", sample.Rooms.Select(r => r.Cost))}; " +
                    $"boss room cost {sample.Boss.Cost} ({sample.Boss.Enemies.Count} creatures, boss HP {sample.Boss.Enemies[0].HitPoints}), " +
                    $"party cost {party.Sum(p => p.Cost)}");

        var results = new RunResult[policies.Count][];
        for (int p = 0; p < policies.Count; p++) results[p] = new RunResult[runs];

        var opts = new ParallelOptions { MaxDegreeOfParallelism = threads ?? Environment.ProcessorCount };
        Parallel.For(0, runs, opts, i =>
        {
            // same dungeon for every policy (paired comparison); separate dice per policy
            var level = DungeonFactory.Level(cfg, party.Length, new Rng(unchecked(seed * 7919 + i)));
            for (int p = 0; p < policies.Count; p++)
                results[p][i] = DungeonRun.Play(party, cfg, level, policies[p], new Rng(Seed(seed, i, p)));
        });

        w.WriteLine();
        w.WriteLine($"{"policy",-30} {"done",5} {"boss",5} {"wipe:room",9} {"boss",5} {"exh",4} {"rooms",5} {"banked",7} {"if done",7} " +
                    $"{"pool used",9} {"HP@boss",7} {"alive",5} {"downs",5}");
        for (int p = 0; p < policies.Count; p++)
        {
            var rs = results[p];
            double done = rs.Count(r => r.Completed) / (double)runs;
            var atBoss = rs.Where(r => r.BossReached).ToArray();
            double banked = (double)rs.Where(r => r.Completed).Sum(r => r.Reward) / runs;
            var doneRs = rs.Where(r => r.Completed).ToArray();
            string ifDone = doneRs.Length == 0 ? "-" : (doneRs.Average(r => r.Reward)).ToString("F0");
            string hpBoss = atBoss.Length == 0 ? "-" : atBoss.Average(r => r.HpFractionAtBoss).ToString("P0");
            string alive = atBoss.Length == 0 ? "-" : atBoss.Average(r => r.AliveAtBoss).ToString("F1");
            w.WriteLine($"{policies[p].Name,-30} {done,5:P0} {atBoss.Length / (double)runs,5:P0} " +
                        $"{rs.Count(r => r.End == EndState.WipedInRoom) / (double)runs,9:P0} " +
                        $"{rs.Count(r => r.End == EndState.WipedAtBoss) / (double)runs,5:P0} " +
                        $"{rs.Count(r => r.End == EndState.Exhausted) / (double)runs,4:P0} " +
                        $"{rs.Average(r => r.RoomsCleared),5:F1} {banked,7:F0} {ifDone,7} " +
                        $"{(pool == 0 ? 0 : rs.Average(r => r.PoolUsed) / pool),9:P0} {hpBoss,7} {alive,5} {rs.Average(r => r.Downs),5:F1}");
        }
        if (cfg.WoundsEnabled)
        {
            double price = cfg.WoundCureFactor * Baseline.Cost(cfg.Level);
            w.WriteLine();
            w.WriteLine($"Wounds: -{cfg.WoundPenalty:P0} max HP each, cap {cfg.WoundCap} ({(cfg.OutAtCap ? "then out until cured" : "no further effect")}), cure price {price:F0} per wound ({cfg.WoundCureFactor:F1} x level creature cost)");
            w.WriteLine($"{"policy",-30} {"wounds",7} {"out",5} {"boss downs",10} {"boss wounds",11} {"cure cost",9} {"banked",7} {"net",7}");
            for (int p = 0; p < policies.Count; p++)
            {
                var rs = results[p];
                double banked = (double)rs.Where(r => r.Completed).Sum(r => r.Reward) / runs;
                double wounds = rs.Average(r => r.WoundsGained);
                double cost = wounds * price;
                var atBoss = rs.Where(r => r.BossReached).ToArray();
                string bossDowns = atBoss.Length == 0 ? "-" : atBoss.Average(r => r.BossDowns).ToString("F2");
                string bossWounds = atBoss.Length == 0 ? "-" : atBoss.Average(r => r.BossWounds).ToString("F2");
                w.WriteLine($"{policies[p].Name,-30} {wounds,7:F2} {rs.Average(r => r.HeroesOut),5:F2} {bossDowns,10} {bossWounds,11} {cost,9:F0} {banked,7:F0} {banked - cost,7:F0}");
            }
        }

        {
            double price0 = cfg.WoundsEnabled ? cfg.WoundCureFactor * Baseline.Cost(cfg.Level) : 0;
            w.WriteLine();
            w.WriteLine("Loot rule on failure (net per run = loot kept minus the cure price of the Wounds gained; keep = share of the loot of a failed level that the party keeps):");
            w.WriteLine($"{"policy",-30} {"done",5} {"keep 0",8} {"keep 50%",9} {"keep 100%",10} {"loot at stake",13}");
            for (int p = 0; p < policies.Count; p++)
            {
                var rs = results[p];
                double won = (double)rs.Where(r => r.Completed).Sum(r => r.Reward) / runs;
                double lost = (double)rs.Where(r => !r.Completed).Sum(r => r.Reward) / runs;
                double cure = rs.Average(r => r.WoundsGained) * price0;
                w.WriteLine($"{policies[p].Name,-30} {rs.Count(r => r.Completed) / (double)runs,5:P0} {won - cure,8:F0} {won + 0.5 * lost - cure,9:F0} {won + lost - cure,10:F0} {lost,13:F0}");
            }
        }
        w.WriteLine();
        w.WriteLine("done = level completed (boss killed); boss = boss fight reached; wipe/exh = how failed runs ended (exh = nobody could be revived);");
        w.WriteLine("banked = average reward over ALL runs, counted only if completed (loot lost on failure); if done = average reward of completed runs;");
        w.WriteLine("pool used = share of the level surge pool spent; HP@boss, alive = party state when the boss fight starts; downs = heroes dropped to 0 HP per run.");
    }
}
