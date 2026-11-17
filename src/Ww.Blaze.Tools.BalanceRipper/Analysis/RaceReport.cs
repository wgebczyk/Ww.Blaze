using Ww.Blaze.Tools.BalanceRipper.Model;
using Ww.Blaze.Tools.BalanceRipper.Simulation;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>
/// Values every race and aura option against the same party without a race. One hero of the party (the "bearer", each distinct
/// class in turn) gets the race; everyone else stays raceless, so auras are valued the way a mixed party would use them. Every option is
/// played three ways on the same dice: the plain party, the bearer with the race but no aura effect (speed only) and with the aura.
/// Measures, over the ladder of 2, 3 and 4 level-typical monsters: win rate points, and over 1-4 monsters: party HP lost points.
/// </summary>
public static class RaceReport
{
    private sealed record Score(double Win, double HpLost);

    private static Score Measure(IReadOnlyList<DungeonReport.RoomStat> ladder) => new(
        ladder.Where(s => s.Name is "2 monsters" or "3 monsters" or "4 monsters").Average(s => s.Win),
        ladder.Where(s => s.Name != "boss room").Average(s => s.HpLost));

    private static string Num(double v, int width) => v.ToString("+0.0;-0.0;0.0").PadLeft(width);

    public static void Run(DungeonConfig cfg, string[] classes, Distribution dist, int runs, int seed, int? threads, TextWriter w, string[]? only = null)
    {
        var plainClasses = classes.Select(c => c.Split(':')[0].Trim().ToLowerInvariant()).ToArray();
        // bearer slots: the first hero of each distinct class
        var slots = plainClasses.Select((c, i) => (Class: c, Index: i)).GroupBy(x => x.Class).Select(g => g.First()).ToArray();
        var plainBuilds = DungeonFactory.Party(cfg.Level, plainClasses, dist);
        var rooms = DungeonReport.LadderRooms(cfg, classes.Length, seed, 4);

        bool auras = AuraEngine.Enabled;
        try
        {
            AuraEngine.Enabled = true;
            var plain = Measure(DungeonReport.Ladder(plainBuilds.Select(b => b.Definition).ToArray(), rooms, runs, seed, threads));
            w.WriteLine();
            w.WriteLine($"Races: party {string.Join(",", plainClasses)} at level {cfg.Level}, mix {cfg.Mix}, {runs} fights per room, formation weight {AuraEngine.FormationWeight}.");
            w.WriteLine($"Plain party (no race): win {plain.Win:P0} (mean over 2-4 monsters), HP lost {plain.HpLost:P0} (mean over 1-4 monsters).");
            w.WriteLine("Each row: one hero gets the race. Numbers are points of win rate / points of party HP lost against the plain party.");
            w.WriteLine("'speed' is the race with no aura at all, 'formation' the cost of the bot keeping within the aura (aura without effect),");
            w.WriteLine("'aura' what the aura effect adds on top of that; a good aura raises win and lowers HP lost. total = speed + formation + aura.");
            w.WriteLine("Bearer columns are the total win change by the class that gets the race. Noise is about 1-2 points.");
            w.WriteLine();
            w.WriteLine($"{"race",-9}{"aura",-16}{"side",-6}{"speed win",10}{"formation",10}{"aura win",9}{"aura HP",8}  | total win by bearer: " +
                        string.Join(" ", slots.Select(s => s.Class.PadLeft(8))) + "     mean");

            foreach (var race in Race.All)
            foreach (var side in Enum.GetValues<AuraSide>())
            {
                if (only is not null && !only.Any(o => o.Equals(race.Name, StringComparison.OrdinalIgnoreCase) ||
                    o.Equals($"{race.Name}:{side}", StringComparison.OrdinalIgnoreCase))) continue;
                var speed = new List<double>(); var form = new List<double>(); var aura = new List<double>(); var auraHp = new List<double>(); var total = new List<double>();
                foreach (var slot in slots)
                {
                    var withRace = plainClasses.Select((c, i) => i == slot.Index ? $"{c}:{race.Name}:{side}" : c).ToArray();
                    var defs = DungeonFactory.Party(cfg.Level, withRace, dist).Select(b => b.Definition).ToArray();
                    AuraEngine.Enabled = false;                                   // race speed only
                    var s0 = Measure(DungeonReport.Ladder(defs, rooms, runs, seed, threads));
                    AuraEngine.Enabled = true; AuraEngine.EffectsEnabled = false; // + the bot's formation, aura without effect
                    var sf = Measure(DungeonReport.Ladder(defs, rooms, runs, seed, threads));
                    AuraEngine.EffectsEnabled = true;                             // full aura
                    var s1 = Measure(DungeonReport.Ladder(defs, rooms, runs, seed, threads));
                    speed.Add((s0.Win - plain.Win) * 100);
                    form.Add((sf.Win - s0.Win) * 100);
                    aura.Add((s1.Win - sf.Win) * 100);
                    auraHp.Add((s1.HpLost - sf.HpLost) * 100);
                    total.Add((s1.Win - plain.Win) * 100);
                }
                w.WriteLine($"{race.Name,-9}{race.Aura(side).Name,-16}{side.ToString().ToLowerInvariant(),-6}{Num(speed.Average(), 10)}{Num(form.Average(), 10)}{Num(aura.Average(), 9)}{Num(auraHp.Average(), 8)}  |{"",22}" +
                            string.Join(" ", total.Select(t => Num(t, 8))) + $"  {Num(total.Average(), 7)}");
            }
            w.WriteLine();
            w.WriteLine("Scales (Drakin ally) has no effect: damage elements are not simulated.");
        }
        finally { AuraEngine.Enabled = auras; AuraEngine.EffectsEnabled = true; }
    }
}
