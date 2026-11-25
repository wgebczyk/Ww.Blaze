using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M4.6: respec in the party hall (rules.md 5.2): the price, the pool and the floor, the free undo, and what happens to a respecced build at the next level.</summary>
public class RespecTests
{
    private static CampaignState Hall(double loot = 500, int[]? undo = null, int level = 10)
    {
        var s = new CampaignState(GameMode.PartyHall, level - 1, loot, 0, new int[2], 0, true, [HeroKits.Default("duelist", level), HeroKits.Default("cleric", level)], null, undo);
        return s;
    }

    private static Loadout With(CampaignState s, int hero, int might, int agility, int mind) => s.Loadouts![hero] with { Attributes = new HeroAttributes(might, agility, mind) };

    [Fact]
    public void The_price_is_one_and_a_half_creature_costs_in_whole_loot_and_a_party_of_four_pays_six()
    {
        foreach (int level in new[] { 5, 10, 20, 30 })
        {
            double price = Respec.Price(level);
            Assert.Equal(Math.Round(1.5 * Baseline.Cost(level), MidpointRounding.AwayFromZero), price);
            Assert.InRange(4 * price, 6 * Baseline.Cost(level) - 2, 6 * Baseline.Cost(level) + 2);   // a party of four: six creature costs
            Assert.Equal(price, Math.Floor(price));
            Assert.Equal(CampaignMachine.RespecFee(level), price);
        }
    }

    [Fact]
    public void The_pool_and_the_floor_are_the_only_limits()
    {
        int level = 10, pool = Baseline.AttributePool(level), floor = Baseline.AttributeFloor(level);
        Assert.Null(Respec.WhyNot(level, new HeroAttributes(13, 12, 11)));
        Assert.Null(Respec.WhyNot(level, new HeroAttributes(floor, floor, pool - 2 * floor)));            // fully stacked
        Assert.Contains("below", Respec.WhyNot(level, new HeroAttributes(floor - 1, 12, pool - 12 - floor + 1)));
        Assert.Contains("still to place", Respec.WhyNot(level, new HeroAttributes(12, 12, 11)));
        Assert.Contains("too many", Respec.WhyNot(level, new HeroAttributes(14, 12, 11)));
    }

    [Fact]
    public void Moved_counts_the_points_that_changed_place()
    {
        Assert.Equal(0, Respec.Moved(new(13, 12, 11), new(13, 12, 11)));
        Assert.Equal(2, Respec.Moved(new(13, 12, 11), new(11, 12, 13)));
        Assert.Equal(3, Respec.Moved(new(13, 12, 11), new(16, 10, 10)));
    }

    [Fact]
    public void A_respec_is_only_made_in_the_party_hall_for_a_known_hero_and_a_real_change()
    {
        var s = Hall();
        var next = With(s, 0, 11, 12, 13);
        Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.ApplyRespec(s with { Mode = GameMode.Town }, 0, next, 2, 50).Refusal);
        Assert.Equal(CampaignRefusal.UnknownHero, CampaignMachine.ApplyRespec(s, 5, next, 2, 50).Refusal);
        Assert.Equal(CampaignRefusal.NothingToChange, CampaignMachine.ApplyRespec(s, 0, s.Loadouts![0], 0, 50).Refusal);
        var done = CampaignMachine.ApplyRespec(s, 0, next, 2, 50);
        Assert.True(done.Ok);
        Assert.True(done.Checkpoint);
        Assert.Equal(450, done.State.Loot);
        Assert.Equal(new HeroAttributes(11, 12, 13), done.State.Loadouts![0].Attributes);
        Assert.Equal(s.Loadouts[1], done.State.Loadouts[1]);
    }

    [Fact]
    public void A_party_that_cannot_pay_changes_nothing()
    {
        var s = Hall(loot: 10);
        var step = CampaignMachine.ApplyRespec(s, 0, With(s, 0, 11, 12, 13), 2, 50);
        Assert.Equal(CampaignRefusal.CannotAfford, step.Refusal);
        Assert.Same(s, step.State);
    }

    [Fact]
    public void The_free_undo_pays_for_the_moved_points_once_for_that_hero_and_a_bigger_change_costs_loot()
    {
        var s = Hall(loot: 100, undo: [3, 3]);
        var bigger = CampaignMachine.ApplyRespec(s, 0, With(s, 0, 9, 12, 15), 4, 50);
        Assert.Equal(50, bigger.State.Loot);                                                // 4 points: more than the undo
        Assert.Equal(0, bigger.State.FreeUndo![0]);

        var free = CampaignMachine.ApplyRespec(s, 0, With(s, 0, 12, 12, 12), 1, 50);
        Assert.Equal(100, free.State.Loot);
        Assert.Equal(new[] { 0, 3 }, free.State.FreeUndo!);
        Assert.Equal(50, CampaignMachine.ApplyRespec(free.State, 0, With(s, 0, 13, 12, 11), 1, 50).State.Loot);   // spent
        Assert.Equal(100, CampaignMachine.ApplyRespec(free.State, 1, With(s, 1, 12, 12, 12), 1, 50).State.Loot);  // the other hero still has his
    }

    [Fact]
    public void Entering_a_level_ends_the_free_undo()
    {
        var world = Hall(undo: [3, 3]) with { Mode = GameMode.World, Level = 0 };
        var step = CampaignMachine.EnterLevel(world, world.NextLevel);
        Assert.True(step.Ok);
        Assert.Null(step.State.FreeUndo);
    }

    [Fact]
    public void A_balanced_build_stays_balanced_and_a_respecced_one_keeps_its_shape_at_the_next_level()
    {
        var cls = HeroClasses.All.First(c => c.Id == "duelist");
        var balanced = HeroKits.Default("duelist", 10);
        var up = HeroKits.ForLevel(balanced, 11);
        Assert.Equal(HeroKits.Balanced(cls, 11), up.Attributes);

        var stacked = balanced with { Attributes = new HeroAttributes(7, 7, Baseline.AttributePool(10) - 14) };
        foreach (int level in new[] { 11, 12, 15, 30 })
        {
            var next = HeroKits.ForLevel(stacked, level);
            Assert.Equal(Baseline.AttributePool(level), next.Attributes.Sum);
            Assert.Null(Respec.WhyNot(level, next.Attributes));
            Assert.Equal(level, next.Level);
        }
        Assert.True(HeroKits.ForLevel(stacked, 11).Attributes.Mind > HeroKits.ForLevel(stacked, 11).Attributes.Might);   // still the same shape
    }

    [Fact]
    public void A_level_outcome_adds_its_essence_to_the_campaign()
    {
        var s = new CampaignState(GameMode.LevelResult, 5, 100, 20, new int[2], 6);
        var done = CampaignMachine.Continue(s, new LevelOutcome(6, true, 40, new int[2], 33));
        Assert.True(done.Ok);
        Assert.Equal(53, done.State.Essence);
        Assert.Equal(140, done.State.Loot);
        Assert.Equal(CampaignRefusal.BadOutcome, CampaignMachine.Continue(s, new LevelOutcome(6, true, 40, new int[2], -1)).Refusal);
    }
}
