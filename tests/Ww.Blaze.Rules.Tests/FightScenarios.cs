using System.Text;
using Ww.Blaze.Content;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Rules.Tests;

/// <summary>
/// A fixed set of fights (party, room, rules switches, surge pool, start HP all derived from the scenario number) played by <see cref="Encounter.Run"/>
/// and summarised in one line each: outcome, rounds, final HP and squares of every creature, the surge pool left and the RNG state after the fight.
/// <c>golden/fights.txt</c> holds the lines the engine produced before the step engine of M2.3 replaced the single loop; the same lines from the
/// stepped engine prove it plays the same fights with the same random numbers (set <c>BLAZE_WRITE_GOLDEN=path</c> to rewrite the file on purpose).
/// </summary>
public static class FightScenarios
{
    private static readonly string[] Classes = ["fighter", "mage", "rogue", "duelist", "berserker", "marshal", "assassin", "scout", "bard", "wizard", "sorcerer", "cleric"];
    private static readonly int[] Levels = [2, 5, 8, 10, 13, 17, 20, 24, 29, 30];

    /// <summary>The lines of the first <paramref name="count"/> scenarios, in order. Every scenario has its own seeds and state, so they are played on all cores.</summary>
    public static IEnumerable<string> Lines(int count) => ParallelEnumerable.Range(0, count).AsOrdered().Select(n => Play(n)).ToList();

    public static string Play(int n, bool recordEvents = false)
    {
        var (encounter, rng, surges, _) = Build(n, recordEvents);
        var fight = encounter.Run();

        var sb = new StringBuilder();
        sb.Append(n).Append('|').Append(fight.Outcome).Append('|').Append(fight.Rounds).Append('|');
        sb.Append(string.Join(",", fight.Combatants.Select(c => c.Hp))).Append('|');
        sb.Append(string.Join(",", fight.Combatants.Select(c => $"{c.Pos.X}:{c.Pos.Y}"))).Append('|');
        sb.Append(surges is null ? "-" : $"{surges.Left}/{surges.Used}").Append('|');
        sb.Append(RngText(rng));
        return sb.ToString();
    }

    public static string RngText(Rng rng)
    {
        var s = rng.State;
        return $"{s.S0:x16}{s.S1:x16}{s.S2:x16}{s.S3:x16}";
    }

    /// <summary>The fight of scenario <paramref name="n"/>, not yet started. <paramref name="currentRules"/>: today's default rules (engagement, screening, criticals) instead of the ones the golden file was recorded with.</summary>
    /// <returns>The fight, its random stream, its surge pool, and the setup that <see cref="Encounter.Create"/> with seed <paramref name="n"/> builds the same fight from.</returns>
    public static (Encounter Fight, Rng Rng, SurgeBudget? Surges, FightSetup Setup) Build(int n, bool recordEvents = false, bool currentRules = false)
    {
        var pick = new Rng(unchecked(n * 7919L + 17));
        int level = Levels[pick.Next(Levels.Length)];
        var rules = currentRules ? new RulesConfig() : new RulesConfig { Engage = "none", EnemiesScreen = false, EngagePenalty = 0, DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1, CritMultiplier = 1, FlankBonus = 0 };   // the golden file was recorded before engagement (rules.md 2.0); the engine's other rules are what it proves
        switch (n % 7)
        {
            case 1: rules.WindMode = "minor"; break;
            case 2: rules.WindMode = "off"; break;
            case 3: rules.WindRevive = true; rules.StackBuffs = true; break;
            case 4: rules.OneReactionPerRound = false; rules.PreferPowers = true; break;
            case 5: rules.SmartHeals = true; rules.AurasEnabled = n % 2 == 0; break;
            case 6: rules.Obstacles = false; break;
        }

        var entries = new List<string>();
        for (int i = 0; i < 4; i++)
        {
            string entry = Classes[pick.Next(Classes.Length)];
            if (n % 3 == 1) entry += $":{Race.All[pick.Next(Race.All.Count)].Name}:{(pick.Next(2) == 0 ? "ally" : "enemy")}";
            entries.Add(entry);
        }
        var party = DungeonFactory.Party(rules, level, entries, (Distribution)pick.Next(3)).Select(b => b.Definition).ToArray();

        var cfg = new DungeonConfig(level, FinalBoss: n % 8 == 0, Mix: n % 5 == 0 ? "save" : "all") { Rules = rules };
        var dungeon = DungeonFactory.Level(cfg, party.Length, new Rng(n));
        var room = n % 4 == 0 ? dungeon.Boss : dungeon.Rooms[pick.Next(dungeon.Rooms.Count)];

        int[]? heroHp = n % 3 == 2 ? party.Select(h => (int)(h.HitPoints * (0.3 + 0.7 * pick.NextDouble()))).ToArray() : null;
        var surges = n % 3 == 0 ? new SurgeBudget { Left = 2 + pick.Next(5) } : null;

        var rng = new Rng(n);
        return (new Encounter(party, room.Enemies, rng, rules, heroHp) { Surges = surges, RecordEvents = recordEvents }, rng, surges, new FightSetup(party, room.Enemies, rules, heroHp, surges));
    }
}
