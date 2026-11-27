using Ww.Blaze.Content;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Tools.BalanceRipper.Analysis;

/// <summary>
/// Measures the shape runes of docs/blaze/powers-and-runes.md 3.1: Ongoing I-III, Heal I-III, Multi-attack, the status runes and the movement runes (push, pull, slide, shift).
///
/// Method: every hero of the party (generic fighter, mage, rogue, fighter, powers off) carries the same test power. The plain version is
/// the power priced by rules.md 3.3. The socketed version pays the rune's price (hit damage, attack bonus) and adds its effect. Both play
/// the probe ladder (1-4 level-typical monsters, full HP), many times, on the same dice seeds. The result is the party HP lost.
///
/// To turn "HP lost" into a number of the same kind as the price, the plain power is also played with its hit damage changed by d
/// (a calibration grid); a straight line through those points gives the plain damage change d* that costs the party the same HP as the
/// rune. d* = 0 means the rune is priced exactly; d* above 0 means the rune's effect is worth more than its price (underpriced,
/// always picked), below 0 means overpriced. d* divided by the power's hit damage is the relative error of the value per use
/// (the target of powers-and-runes.md 8 is within about 15 %).
///
/// The test power is either the basic attack made at-will (the rules give the basic attack no sockets: this is only a measuring trick)
/// or an encounter power that each hero has next to its plain basic attack.
/// </summary>
public static class RuneReport
{
    private sealed record RuneDef(string Group, string Name, Func<bool, int, int> Hit, Func<bool, int, Action<AttackSpec>> Make, int[] Levels);

    private static readonly int[] OngoingValues = [5, 10, 20];
    private static readonly int[][] TierLevels = [[5, 9], [12, 15], [20, 25]];

    /// <summary>Tool switch <c>--runeprices old|new</c>: the first price list (2026-11-18: Ongoing 5/6/9, Heal 2, Multi-attack 4) or the repriced one
    /// (2026-11-19: Ongoing 5/7/15 and 25 for III on encounter powers, Heal 2/8/20 on encounter powers, Multi-attack = (weapon damage - 2) / 2). Default new.</summary>
    public static bool OldPrices { get; set; }

    private static int OngoingHit(int t, bool atWill) => OldPrices ? new[] { 5, 6, 9 }[t] : t == 2 && !atWill ? 25 : new[] { 5, 7, 15 }[t];
    private static int HealHit(int t) => (OldPrices ? new[] { 2, 2, 2 } : new[] { 2, 8, 20 })[t];
    private static int MultiHit(int level) => OldPrices ? 4 : (Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) - 2) / 2;

    private static IEnumerable<RuneDef> Defs()
    {
        for (int t = 0; t < 3; t++)
        {
            int v = OngoingValues[t], tier = t;
            yield return new RuneDef("damage", $"Ongoing {"I II III".Split(' ')[t]} ({v})", (atWill, _) => OngoingHit(tier, atWill), (atWill, _) => s => s.RuneOngoing(v, OngoingHit(tier, atWill), atWill ? 1 : 2), TierLevels[t]);
        }
        for (int t = 0; t < 3; t++)
        {
            int v = OngoingValues[t], hit = HealHit(t);
            yield return new RuneDef("healing", $"Heal {"I II III".Split(' ')[t]} ({v})", (_, _) => hit, (_, _) => s => s.RuneHeal(v, hit, 1), TierLevels[t]);
        }
        yield return new RuneDef("multi", "Multi-attack", (_, level) => MultiHit(level), (_, level) => s => s.RuneMulti(MultiHit(level), -1), [5, 10, 15, 20, 25]);

        // status runes (3.1): the price in hit damage and the bonus adjustment (rounded: Immobilized -0.5 -> 0); the effects are the sim proposals of Statuses.cs
        int[] all = [5, 10, 15, 20, 25];
        foreach (var (name, status, hit, bonus, levels) in new (string, Status, int, int, int[])[]
        {
            ("Immobilized", Status.Immobilized, 1, 0, all), ("Slowed", Status.Slowed, 1, 0, all), ("Dazed", Status.Dazed, 2, 0, all),
            ("Weakened", Status.Weakened, 2, -2, all), ("Stunned", Status.Stunned, 3, 0, all), ("Blinded", Status.Blinded, 3, 0, all),
            ("Dominated", Status.Dominated, 7, 1, [20, 25])
        })
        {
            var (st, h, b) = (status, hit, bonus);
            yield return new RuneDef("status", name, (_, _) => h, (_, _) => s => s.Status(st).Pay(h, b), levels);
        }

        // tiered Immobilized, Slowed, Dazed (roadmap step 8): tier I until the end of the target's next turn, II save ends, III save ends at -2; priced by Runes.Effect, measured at the levels of the tier
        foreach (var def in new[] { "immobilized", "slowed", "dazed" })
            for (int t = 1; t <= 3; t++)
            {
                var (d, tier) = (def, t);
                var rune = new Rune(0, d, tier);
                int Cost(bool atWill, int level) => (int)Math.Round(Runes.Effect(rune, atWill ? AttackUsage.AtWill : AttackUsage.Encounter, Baseline.WeaponTierForLevel(level)).HitCost, MidpointRounding.ToEven);
                yield return new RuneDef("status", $"{rune.Definition.Name} {"I II III".Split(' ')[t - 1]} (tiered)", Cost,
                    (atWill, level) => s => LoadoutHero.Apply(s, rune, atWill ? AttackUsage.AtWill : AttackUsage.Encounter, Baseline.WeaponTierForLevel(level)), TierLevels[t - 1]);
            }

        // candidate rule for Stunned (powers-and-runes.md 8.4): encounter power only, hit damage down to the floor of 5, attack bonus -2
        yield return new RuneDef("status", "Stunned floor", (atWill, level) => Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + (atWill ? 0 : 2) - 5,
            (atWill, level) => s => s.Status(Status.Stunned).Pay(Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + (atWill ? 0 : 2) - 5, -2), all);

        // the same, but a one-turn Stun (ends at the end of the target's next turn, no save)
        yield return new RuneDef("status", "Stun 1 turn floor", (atWill, level) => Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + (atWill ? 0 : 2) - 5,
            (atWill, level) => s => s.StatusBrief(Status.Stunned).Pay(Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + (atWill ? 0 : 2) - 5, -2), all);
        // a one-turn Stun that keeps more hit damage: pays half of the floor price (to find the fair price)
        yield return new RuneDef("status", "Stun 1 turn half", (atWill, level) => (Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + (atWill ? 0 : 2) - 5) / 2,
            (atWill, level) => s => s.StatusBrief(Status.Stunned).Pay((Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + (atWill ? 0 : 2) - 5) / 2, -2), all);

        // usage rune (3.1): Minor action, encounter powers only: the power is used in addition to the turn's standard action, without moving
        yield return new RuneDef("usage", "Minor action -7", (_, _) => 7, (_, _) => s => s.Minor().Pay(7), all);
        yield return new RuneDef("usage", "Minor action -10", (_, _) => 10, (_, _) => s => s.Minor().Pay(10), all);
        yield return new RuneDef("usage", "Minor floor", (atWill, level) => Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + 2 - 5,
            (atWill, level) => s => s.Minor().Pay(Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + 2 - 5), all);
        yield return new RuneDef("usage", "Minor 2/3 hit", (atWill, level) => (Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + 2) * 2 / 3,
            (atWill, level) => s => s.Minor().Pay((Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + 2) * 2 / 3), all);
        yield return new RuneDef("usage", "Minor action -14", (_, _) => 14, (_, _) => s => s.Minor().Pay(14), all);

        // movement runes (3.1). Push and Slide move the target (forced movement, Encounter.ForceMove), Shift moves the hero. Shift costs 2.5 in the doc; 2 is paid (class pages: 2).
        int[] mv = [5, 10, 20];
        for (int d = 1; d <= 3; d++)
        {
            int dist = d;
            yield return new RuneDef("movement", $"Push {dist}", (_, _) => 0, (_, _) => s => s.Forced(ForcedKind.Push, dist), mv);
        }
        yield return new RuneDef("movement", "Pull 2", (_, _) => 1, (_, _) => s => s.Forced(ForcedKind.Pull, 2).Pay(1), mv);
        yield return new RuneDef("movement", "Slide 2", (_, _) => 0, (_, _) => s => s.Forced(ForcedKind.Slide, 2).Pay(0, -4), mv);
        yield return new RuneDef("movement", "Shift 2 after", (_, _) => 2, (_, _) => s => s.ShiftAfter(2).Pay(2), mv);
        yield return new RuneDef("movement", "Shift 2 before", (_, _) => 2, (_, _) => s => s.ShiftBefore(2).Pay(2), mv);
    }

    private static int[] GridAtWill = [-4, 0, 4, 8, 12, 16];
    private static int[] GridEncounter = [-4, 0, 10, 20, 30, 40];

    /// <summary>Tool switch <c>--runegrid a,b,c</c>: replaces the calibration grid (plain hit-damage changes) of both usages.</summary>
    public static void SetGrid(int[] grid) { GridAtWill = grid; GridEncounter = grid; }

    /// <summary>Tool switch <c>--runeone</c>: only the first hero of the party carries the test power (default: all four, so the same effect on a target comes from several heroes and
    /// effects that do not stack, such as ongoing damage, are partly wasted).</summary>
    public static bool OnlyFirst { get; set; }

    /// <summary>Which test powers to play: both (default), at-will or encounter. Tool switch <c>--runeusage</c>.</summary>
    public static string Usage { get; set; } = "both";

    public static void Run(DungeonConfig cfg, string[] party, int runs, int seed, int? threads, TextWriter w, string[]? only)
    {
        var classes = party.Select(p => p.Split(':')[0].Trim().ToLowerInvariant()).ToArray();
        w.WriteLine();
        w.WriteLine($"Runes: party {string.Join(",", classes)} (powers off, every hero has the test power), mix {cfg.Mix}, {runs} fights per room, 1-4 monsters, full HP.");
        w.WriteLine("d* = the plain hit-damage change that costs the party the same HP as the rune: 0 = priced right, + = rune worth more than its price, - = overpriced.");
        w.WriteLine("'rel' = d* / hit damage of the plain power. 'worth' = the rune's effect in hit-damage points (price + d*). Noise on d* is roughly 5-10 % of the hit damage.");

        var rules = cfg.Rules.With(c => c.AllyEffectsEnabled = true);
        {
            foreach (bool atWill in new[] { true, false })
            {
                if (Usage == "atwill" && !atWill || Usage == "encounter" && atWill) continue;
                w.WriteLine();
                w.WriteLine(atWill ? "== At-will: the basic attack carries the rune ==" : "== Encounter: an encounter power next to the plain basic attack ==");
                w.WriteLine($"{"rune",-16}{"lvl",4}{"hit",5}{"price",6}{"lost plain",11}{"lost rune",10}{"win Δ",7}{"d*",7}{"rel",7}{"worth",7}{"worth/price",12}");

                var calibCache = new Dictionary<int, (double A, double B, (double Lost, double Win) Plain)>();
                foreach (var def in Defs().Where(d => only is null || only.Any(o => d.Name.StartsWith(o, StringComparison.OrdinalIgnoreCase) || d.Group.Equals(o, StringComparison.OrdinalIgnoreCase))))
                    foreach (int level in def.Levels)
                    {
                        var lcfg = cfg with { Level = level };
                        var rooms = DungeonReport.LadderRooms(lcfg, classes.Length, seed, 4);
                        (double Lost, double Win) Play(Action<AttackSpec> variant)
                        {
                            var defs = classes.Select((c, i) => Build(rules, level, c, atWill, OnlyFirst && i > 0 ? (_ => { }) : variant)).ToArray();
                            var ladder = DungeonReport.Ladder(rules, defs, rooms, runs, seed, threads);
                            return (ladder.Where(s => s.Name != "boss room").Average(s => s.HpLost) * 100,
                                    ladder.Where(s => s.Name is "2 monsters" or "3 monsters" or "4 monsters").Average(s => s.Win) * 100);
                        }

                        if (!calibCache.TryGetValue(level, out var cal)) // the calibration is the same for every rune at a level
                        {
                            var calib = (atWill ? GridAtWill : GridEncounter).Select(d => (D: d, R: Play(s => s.Pay(-d)))).ToArray();
                            var (fa, fb) = Fit(calib.Select(c => ((double)c.D, c.R.Lost)).ToArray());
                            calibCache[level] = cal = (fa, fb, calib.First(c => c.D == 0).R);
                        }
                        var (a, b, plain) = cal;
                        var rune = Play(def.Make(atWill, level));
                        double dStar = Math.Abs(b) < 1e-9 ? 0 : (rune.Lost - plain.Lost) / b; // anchored to the plain power on the same dice (the fitted intercept would add a bias)
                        double hitDamage = Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)) + (atWill ? 0 : 2);
                        int price = def.Hit(atWill, level);
                        w.WriteLine($"{def.Name,-16}{level,4}{hitDamage,5:0}{price,6}{plain.Lost,11:F1}{rune.Lost,10:F1}{rune.Win - plain.Win,7:+0.0;-0.0;0.0}{dStar,7:+0.0;-0.0;0.0}{dStar / hitDamage,7:+0%;-0%;0%}{price + dStar,7:0.0}{(price == 0 ? "n/a" : ((price + dStar) / price).ToString("F2")),12}");
                    }
            }
        }
    }

    /// <summary>The party member as a level-<paramref name="level"/> generic hero without default powers, carrying the test power.</summary>
    private static CreatureDefinition Build(RulesConfig rules, int level, string cls, bool atWill, Action<AttackSpec> variant)
    {
        var arch = DungeonFactory.Archetype(cls);
        var hero = GenericHero.AtLevel(level, rules).As(arch).Balanced();
        hero = atWill ? hero.Basic(variant) : hero.Attack(arch.BasicKind, s => { s.Encounter(); variant(s); });
        return hero.Build().Definition;
    }

    /// <summary>Least-squares line y = a + b x.</summary>
    private static (double A, double B) Fit((double X, double Y)[] pts)
    {
        double mx = pts.Average(p => p.X), my = pts.Average(p => p.Y);
        double b = pts.Sum(p => (p.X - mx) * (p.Y - my)) / pts.Sum(p => (p.X - mx) * (p.X - mx));
        return (my - b * mx, b);
    }
}
