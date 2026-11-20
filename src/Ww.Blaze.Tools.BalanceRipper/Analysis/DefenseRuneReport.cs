using Ww.Blaze.Tools.BalanceRipper.Model;
using Ww.Blaze.Tools.BalanceRipper.Simulation;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>
/// Measures candidate defense runes for the armor pieces (rules.md 5.4, powers-and-runes.md 2.1): +AC, +a save, +all saves, and flat damage Resist.
/// Every hero of the party (class powers on) carries the rune (or three of them: three armor pieces), and plays the probe ladder (2 to 4 level-typical monsters, full HP).
/// The value is expressed in the currency of the attack runes: the plain basic attack of every hero is also played with its hit damage changed by d (a calibration grid),
/// and a line through those points gives the hit damage that costs the party the same HP. "worth" = the hit-damage points the rune is worth (positive = the rune helps).
/// </summary>
public static class DefenseRuneReport
{
    private sealed record Rune(string Name, Func<CreatureDefinition, int, CreatureDefinition> Apply);

    private static int WeakSave(HeroBuild b) => b.Archetype.Armor switch { ArmorFamily.Heavy => 3, ArmorFamily.Light => 1, _ => 2 }; // 1 Fortitude, 2 Reflex, 3 Will

    private static CreatureDefinition AddSave(CreatureDefinition d, int which, int v) => d with
    {
        Defenses = d.Defenses with
        {
            Fortitude = d.Defenses.Fortitude + (which == 1 ? v : 0),
            Reflex = d.Defenses.Reflex + (which == 2 ? v : 0),
            Will = d.Defenses.Will + (which == 3 ? v : 0)
        }
    };

    public static void Run(DungeonConfig cfg, string[] party, int[] levels, int runs, int seed, int? threads, TextWriter w)
    {
        var classes = party.Select(p => p.Split(':')[0].Trim().ToLowerInvariant()).ToArray();
        w.WriteLine();
        w.WriteLine($"Defense runes: party {string.Join(",", classes)} (class powers on, every hero carries the rune), {runs} fights per room, 2-4 monsters, full HP.");
        w.WriteLine("lost = party HP lost (% of party HP, mean over 1-4 monsters); worth = hit-damage points per hero attack that cost the party the same HP (positive = helps). x3 = three armor pieces carry the same rune.");

        foreach (int level in levels)
        {
            var archs = classes.Select(DungeonFactory.Archetype).ToArray();
            CreatureDefinition[] Heroes(Action<AttackSpec>? basic, Func<CreatureDefinition, int, CreatureDefinition>? mod)
                => archs.Select((a, i) =>
                {
                    var h = GenericHero.AtLevel(level).As(a).Balanced();
                    if (basic is not null) h = h.Basic(basic);
                    var b = h.DefaultPowers().Build();
                    return mod is null ? b.Definition : mod(b.Definition, WeakSaveOf(b));
                }).ToArray();
            int WeakSaveOf(HeroBuild b) => WeakSave(b);

            var lcfg = cfg with { Level = level };
            var rooms = DungeonReport.LadderRooms(lcfg, classes.Length, seed, 4);
            (double Lost, double Win) Play(CreatureDefinition[] heroes)
            {
                var ladder = DungeonReport.Ladder(heroes, rooms, runs, seed, threads);
                return (ladder.Where(s => s.Name != "boss room").Average(s => s.HpLost) * 100,
                        ladder.Where(s => s.Name is "2 monsters" or "3 monsters" or "4 monsters").Average(s => s.Win) * 100);
            }

            var plain = Play(Heroes(null, null));
            int[] grid = [-6, -3, 3, 6, 9];
            var pts = grid.Select(d => ((double)d, Play(Heroes(s => s.Pay(-d), null)).Lost)).Append((0.0, plain.Lost)).ToArray();
            double mx = pts.Average(p => p.Item1), my = pts.Average(p => p.Item2);
            double slope = pts.Sum(p => (p.Item1 - mx) * (p.Item2 - my)) / pts.Sum(p => (p.Item1 - mx) * (p.Item1 - mx)); // HP lost per hit-damage point (negative: more damage, less lost)
            double hit = Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level));

            w.WriteLine();
            w.WriteLine($"== Level {level}: plain party loses {plain.Lost:F1} % HP, wins {plain.Win:F0} %; 1 hit damage point = {-slope:F2} points of HP lost; basic hit {hit:0} ==");
            w.WriteLine($"{"rune",-26}{"lost",7}{"win Δ",7}{"worth",8}{"worth/hit",10}");
            var runes = new List<Rune>
            {
                new("AC +1", (d, _) => d with { Defenses = d.Defenses with { ArmorClass = d.Defenses.ArmorClass + 1 } }),
                new("AC +1 x3", (d, _) => d with { Defenses = d.Defenses with { ArmorClass = d.Defenses.ArmorClass + 3 } }),
                new("weak save +2", (d, ws) => AddSave(d, ws, 2)),
                new("weak save +2 x3", (d, ws) => AddSave(d, ws, 6)),
                new("all saves +1", (d, _) => AddSave(AddSave(AddSave(d, 1, 1), 2, 1), 3, 1)),
                new("all saves +1 x3", (d, _) => AddSave(AddSave(AddSave(d, 1, 3), 2, 3), 3, 3)),
                new("Resist 1", (d, _) => d with { Resist = d.Resist + 1 }),
                new("Resist 2", (d, _) => d with { Resist = d.Resist + 2 }),
                new("Resist 3 x1 (level 20+: 5)", (d, _) => d with { Resist = d.Resist + (level >= 20 ? 5 : 3) }),
                new("Resist 1 x3", (d, _) => d with { Resist = d.Resist + 3 }),
            };
            foreach (var r in runes)
            {
                var res = Play(Heroes(null, r.Apply));
                double worth = Math.Abs(slope) < 1e-9 ? 0 : (res.Lost - plain.Lost) / slope;
                w.WriteLine($"{r.Name,-26}{res.Lost,7:F1}{res.Win - plain.Win,7:+0.0;-0.0;0.0}{worth,8:+0.0;-0.0;0.0}{worth / hit,10:+0%;-0%;0%}");
            }
        }
    }
}
