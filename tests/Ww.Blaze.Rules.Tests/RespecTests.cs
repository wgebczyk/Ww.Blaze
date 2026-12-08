using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M4.6: respec in the party hall (rules.md 5.2): the price, the pool and the floor, the free undo, and what happens to a respecced build at the next level.</summary>
public class RespecTests
{
    private static CampaignState Hall(decimal loot = 500, int[]? undo = null, int level = 10)
    {
        var s = new CampaignState(GameMode.PartyHall, level - 1, loot, 0, new int[2], 0, true, [HeroKits.Default("duelist", level), HeroKits.Default("cleric", level)], null, undo);
        return s;
    }

    private static Loadout With(CampaignState s, int hero, int might, int agility, int mind) => s.Loadouts![hero] with { Attributes = new HeroAttributes(might, agility, mind) };

    [Test]
    public async Task The_price_is_one_and_a_half_creature_costs_in_whole_loot_and_a_party_of_four_pays_six()
    {
        foreach (int level in new[] { 5, 10, 20, 30 })
        {
            decimal price = Respec.Price(level);
            await Assert.That(price).IsEqualTo(Money.Of(Math.Round(1.5 * Baseline.Cost(level), MidpointRounding.AwayFromZero)));
            await Assert.That(4 * price).IsBetween(Money.Of(6 * Baseline.Cost(level) - 2), Money.Of(6 * Baseline.Cost(level) + 2));   // a party of four: six creature costs
            await Assert.That(Math.Floor(price)).IsEqualTo(price);
            await Assert.That(price).IsEqualTo(CampaignMachine.RespecFee(level));
        }
    }

    [Test]
    public async Task The_pool_and_the_floor_are_the_only_limits()
    {
        int level = 10, pool = Baseline.AttributePool(level), floor = Baseline.AttributeFloor(level);
        await Assert.That(Respec.WhyNot(level, new HeroAttributes(13, 12, 11))).IsNull();
        await Assert.That(Respec.WhyNot(level, new HeroAttributes(floor, floor, pool - 2 * floor))).IsNull();            // fully stacked
        await Assert.That(Respec.WhyNot(level, new HeroAttributes(floor - 1, 12, pool - 12 - floor + 1))).Contains("below");
        await Assert.That(Respec.WhyNot(level, new HeroAttributes(12, 12, 11))).Contains("still to place");
        await Assert.That(Respec.WhyNot(level, new HeroAttributes(14, 12, 11))).Contains("too many");
    }

    [Test]
    public async Task Moved_counts_the_points_that_changed_place()
    {
        await Assert.That(Respec.Moved(new(13, 12, 11), new(13, 12, 11))).IsEqualTo(0);
        await Assert.That(Respec.Moved(new(13, 12, 11), new(11, 12, 13))).IsEqualTo(2);
        await Assert.That(Respec.Moved(new(13, 12, 11), new(16, 10, 10))).IsEqualTo(3);
    }

    [Test]
    public async Task A_respec_is_only_made_in_the_party_hall_for_a_known_hero_and_a_real_change()
    {
        var s = Hall();
        var next = With(s, 0, 11, 12, 13);
        await Assert.That(CampaignMachine.ApplyRespec(s with { Mode = GameMode.Town }, 0, next, 2, 50).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        await Assert.That(CampaignMachine.ApplyRespec(s, 5, next, 2, 50).Refusal).IsEqualTo(CampaignRefusal.UnknownHero);
        await Assert.That(CampaignMachine.ApplyRespec(s, 0, s.Loadouts![0], 0, 50).Refusal).IsEqualTo(CampaignRefusal.NothingToChange);
        var done = CampaignMachine.ApplyRespec(s, 0, next, 2, 50);
        await Assert.That(done.Ok).IsTrue();
        await Assert.That(done.Checkpoint).IsTrue();
        await Assert.That(done.State.Loot).IsEqualTo(450);
        await Assert.That(done.State.Loadouts![0].Attributes).IsEqualTo(new HeroAttributes(11, 12, 13));
        await Assert.That(done.State.Loadouts[1]).IsEqualTo(s.Loadouts[1]);
    }

    [Test]
    public async Task A_party_that_cannot_pay_changes_nothing()
    {
        var s = Hall(loot: 10);
        var step = CampaignMachine.ApplyRespec(s, 0, With(s, 0, 11, 12, 13), 2, 50);
        await Assert.That(step.Refusal).IsEqualTo(CampaignRefusal.CannotAfford);
        await Assert.That(step.State).IsSameReferenceAs(s);
    }

    [Test]
    public async Task The_free_undo_pays_for_the_moved_points_once_for_that_hero_and_a_bigger_change_costs_loot()
    {
        var s = Hall(loot: 100, undo: [3, 3]);
        var bigger = CampaignMachine.ApplyRespec(s, 0, With(s, 0, 9, 12, 15), 4, 50);
        await Assert.That(bigger.State.Loot).IsEqualTo(50);                                                // 4 points: more than the undo
        await Assert.That(bigger.State.FreeUndo![0]).IsEqualTo(0);

        var free = CampaignMachine.ApplyRespec(s, 0, With(s, 0, 12, 12, 12), 1, 50);
        await Assert.That(free.State.Loot).IsEqualTo(100);
        await Assert.That(free.State.FreeUndo!).IsEquivalentTo(new[] { 0, 3 }, CollectionOrdering.Matching);
        await Assert.That(CampaignMachine.ApplyRespec(free.State, 0, With(s, 0, 13, 12, 11), 1, 50).State.Loot).IsEqualTo(50);   // spent
        await Assert.That(CampaignMachine.ApplyRespec(free.State, 1, With(s, 1, 12, 12, 12), 1, 50).State.Loot).IsEqualTo(100);  // the other hero still has his
    }

    [Test]
    public async Task Entering_a_level_ends_the_free_undo()
    {
        var world = Hall(undo: [3, 3]) with { Mode = GameMode.World, Level = 0 };
        var step = CampaignMachine.EnterLevel(world, world.NextLevel);
        await Assert.That(step.Ok).IsTrue();
        await Assert.That(step.State.FreeUndo).IsNull();
    }

    [Test]
    public async Task A_balanced_build_stays_balanced_and_a_respecced_one_keeps_its_shape_at_the_next_level()
    {
        var cls = HeroClasses.All.First(c => c.Id == "duelist");
        var balanced = HeroKits.Default("duelist", 10);
        var up = HeroKits.ForLevel(balanced, 11);
        await Assert.That(up.Attributes).IsEqualTo(HeroKits.Balanced(cls, 11));

        var stacked = balanced with { Attributes = new HeroAttributes(7, 7, Baseline.AttributePool(10) - 14) };
        foreach (int level in new[] { 11, 12, 15, 30 })
        {
            var next = HeroKits.ForLevel(stacked, level);
            await Assert.That(next.Attributes.Sum).IsEqualTo(Baseline.AttributePool(level));
            await Assert.That(Respec.WhyNot(level, next.Attributes)).IsNull();
            await Assert.That(next.Level).IsEqualTo(level);
        }
        await Assert.That(HeroKits.ForLevel(stacked, 11).Attributes.Mind > HeroKits.ForLevel(stacked, 11).Attributes.Might).IsTrue();   // still the same shape
    }

    [Test]
    public async Task A_level_outcome_adds_its_essence_to_the_campaign()
    {
        var s = new CampaignState(GameMode.LevelResult, 5, 100, 20, new int[2], 6);
        var done = CampaignMachine.Continue(s, new LevelOutcome(6, true, 40, new int[2], 33));
        await Assert.That(done.Ok).IsTrue();
        await Assert.That(done.State.Essence).IsEqualTo(53);
        await Assert.That(done.State.Loot).IsEqualTo(140);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(6, true, 40, new int[2], -1)).Refusal).IsEqualTo(CampaignRefusal.BadOutcome);
    }
}