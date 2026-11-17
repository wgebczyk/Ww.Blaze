using Ww.Blaze.Tools.BalanceRipper.Model;
using Ww.Blaze.Tools.BalanceRipper.Simulation;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>
/// Values every class against a base party of generic archetypes (fighter, mage, rogue by default). One slot of the party at a time is
/// replaced by the class, on the same dice, on the probe ladder: change in win rate (2-4 monsters) and in party HP lost (1-4 monsters)
/// against the unchanged base party. The "own" column swaps the class for the generic hero of its own archetype, the others put it into
/// the other slots, so a class is also seen as a stand-in for a role it does not belong to. Effects the sim does not model (statuses,
/// ally buffs, heals, reactions, passives) are missing: see <see cref="HeroClasses"/>.
/// </summary>
public static class ClassReport
{
    private sealed record Score(double Win, double HpLost);

    private static Score Measure(IReadOnlyList<DungeonReport.RoomStat> ladder) => new(
        ladder.Where(s => s.Name is "2 monsters" or "3 monsters" or "4 monsters").Average(s => s.Win),
        ladder.Where(s => s.Name != "boss room").Average(s => s.HpLost));

    private static string Num(double v, int width) => v.ToString("+0.0;-0.0;0.0").PadLeft(width);

    private static string Family(HeroArchetype c) => c.Armor switch { ArmorFamily.Heavy => "fighter", ArmorFamily.Light => "rogue", _ => "mage" };

    public static void Run(DungeonConfig cfg, string[] baseParty, Distribution dist, int runs, int seed, int? threads, TextWriter w, string[]? only = null)
    {
        var basePlain = baseParty.Select(c => c.Split(':')[0].Trim().ToLowerInvariant()).ToArray();
        var slots = basePlain.Select((c, i) => (Class: c, Index: i)).GroupBy(x => x.Class).Select(g => g.First()).ToArray();
        var rooms = DungeonReport.LadderRooms(cfg, baseParty.Length, seed, 4);

        bool auras = AuraEngine.Enabled;
        try
        {
            AuraEngine.Enabled = true;
            var plainBuilds = DungeonFactory.Party(cfg.Level, basePlain, dist);
            var plain = Measure(DungeonReport.Ladder(plainBuilds.Select(b => b.Definition).ToArray(), rooms, runs, seed, threads));
            w.WriteLine();
            w.WriteLine($"Classes: base party {string.Join(",", basePlain)} at level {cfg.Level}, mix {cfg.Mix}, {runs} fights per room, distribution {dist}.");
            w.WriteLine($"Base party: win {plain.Win:P0} (mean over 2-4 monsters), HP lost {plain.HpLost:P0} (mean over 1-4 monsters).");
            w.WriteLine("Each row: one hero of the base party is replaced by the class. Numbers are points of win rate / points of party HP lost against the base party.");
            w.WriteLine("'own' = replaces the generic hero of its own archetype; the other columns = win change when it takes that slot. Noise is about 1-2 points.");
            w.WriteLine("Only damage, attack bonus, HP, armor and the shape of attacks are simulated: statuses, ally buffs, heals, reactions and passives are not (underrates control and support).");
            w.WriteLine();
            w.WriteLine($"{"class",-10}{"family",-8}{"hp",5}{"own win",9}{"own HP",8}  | win when replacing: " + string.Join(" ", slots.Select(s => s.Class.PadLeft(8))) + "     mean");

            // every (class, slot) party is its own job; all jobs play in parallel inside this process
            var chosen = HeroClasses.All.Where(cls => only is null || only.Any(o => o.Equals(cls.Name, StringComparison.OrdinalIgnoreCase) || o.Equals(Family(cls), StringComparison.OrdinalIgnoreCase))).ToArray();
            var scores = new Score[chosen.Length, slots.Length];
            var opts = new ParallelOptions { MaxDegreeOfParallelism = threads ?? Environment.ProcessorCount };
            Parallel.For(0, chosen.Length * slots.Length, opts, j =>
            {
                int ci = j / slots.Length, si = j % slots.Length;
                var party = basePlain.Select((c, i) => i == slots[si].Index ? chosen[ci].Name : c).ToArray();
                var defs = DungeonFactory.Party(cfg.Level, party, dist).Select(b => b.Definition).ToArray();
                scores[ci, si] = Measure(DungeonReport.Ladder(defs, rooms, runs, seed, threads));
            });

            for (int ci = 0; ci < chosen.Length; ci++)
            {
                var cls = chosen[ci];
                var wins = new List<double>(); var hps = new List<double>();
                for (int si = 0; si < slots.Length; si++)
                {
                    wins.Add((scores[ci, si].Win - plain.Win) * 100);
                    hps.Add((scores[ci, si].HpLost - plain.HpLost) * 100);
                }
                int own = Array.FindIndex(slots, s => s.Class == Family(cls));
                string ownWin = own < 0 ? "".PadLeft(9) : Num(wins[own], 9), ownHp = own < 0 ? "".PadLeft(8) : Num(hps[own], 8);
                int hpAdj = cls.HitPointAdjustment;
                w.WriteLine($"{cls.Name,-10}{Family(cls),-8}{hpAdj,5:+0;-0;0}{ownWin}{ownHp}  |{"",19}" + string.Join(" ", wins.Select(x => Num(x, 8))) + $"  {Num(wins.Average(), 7)}");
            }
        }
        finally { AuraEngine.Enabled = auras; }
    }
}
