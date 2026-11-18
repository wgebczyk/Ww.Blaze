using Ww.Blaze.Tools.BalanceRipper.Model;

namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

/// <summary>Result of one campaign: a party playing several dungeon levels in a row with Wounds carried over.</summary>
public sealed class CampaignResult
{
    public int Levels { get; set; }
    public int Completed { get; set; }
    public int TownVisits { get; set; }
    public int ForcedVisits { get; set; }            // visits after a failed level (nobody could go on)
    public double Banked { get; set; }               // reward of completed levels
    public double CureCost { get; set; }
    public long StartWounds { get; set; }            // wounds on the party at the start of each level, summed
    public int[] Tries { get; } = new int[4];        // levels started, by the highest Wound count on any hero (0..3)
    public int[] Successes { get; } = new int[4];
}

public static class Campaign
{
    /// <param name="townThreshold">Go to town (cure all Wounds, pay the price) before a level when any hero has this many Wounds; 0 = only after a failed level.</param>
    public static CampaignResult Play(IReadOnlyList<CreatureDefinition> party, DungeonConfig cfg, DungeonPolicy policy,
        int townThreshold, int levels, Random layoutRng, Random fightRng)
    {
        var res = new CampaignResult { Levels = levels };
        var wounds = new int[party.Count];

        void Town(bool forced)
        {
            res.TownVisits++;
            if (forced) res.ForcedVisits++;
            res.CureCost += DungeonRun.CureCost(cfg, wounds.Sum()) + cfg.VisitFeeFactor * Baseline.Cost(cfg.Level);
            Array.Clear(wounds);
        }

        for (int l = 0; l < levels; l++)
        {
            if (townThreshold > 0 && wounds.Max() >= townThreshold) Town(forced: false);

            int top = Math.Min(3, wounds.Max());
            res.Tries[top]++;
            res.StartWounds += wounds.Sum();

            var level = DungeonFactory.Level(cfg, party.Count, layoutRng);
            var run = DungeonRun.Play(party, cfg, level, policy, fightRng, wounds);
            wounds = run.Wounds;   // HP is restored between levels, Wounds are not

            if (run.Completed)
            {
                res.Completed++;
                res.Successes[top]++;
                res.Banked += run.Reward;
            }
            else Town(forced: true);   // wiped or exhausted: the party drags itself home
        }
        return res;
    }
}
