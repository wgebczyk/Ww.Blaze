using Ww.Blaze.Rules;

namespace Ww.Blaze.Rules.Tests;

/// <summary>A4: a level's seed comes from the world's seed, the level and the entry, and from nothing else.</summary>
public class WorldSeedTests
{
    [Test]
    public async Task A_derived_seed_depends_on_every_part_and_on_their_order()
    {
        await Assert.That(Rng.Derive(7, 1, 2)).IsEqualTo(Rng.Derive(7, 1, 2));
        long[] others = [Rng.Derive(8, 1, 2), Rng.Derive(7, 2, 2), Rng.Derive(7, 1, 3), Rng.Derive(7, 2, 1), Rng.Derive(7, 1), Rng.Derive(7)];
        await Assert.That(others.Distinct().Count()).IsEqualTo(others.Length);
        await Assert.That(others).DoesNotContain(Rng.Derive(7, 1, 2));
    }

    [Test]
    public async Task A_derived_seed_does_not_change_between_versions()
    {
        // pinned to splitmix64's first output for 0: a change here changes every saved world's levels
        await Assert.That(Rng.Derive(0)).IsEqualTo(unchecked((long)0xE220A8397B1DCDAFUL));
    }

    [Test]
    public async Task Each_entry_into_a_level_counts_and_gives_the_level_a_new_seed()
    {
        var world = CampaignState.New(1) with { Seed = 4242, HighestCleared = 6, Unlocked = TownFacility.All };
        var first = CampaignMachine.EnterLevel(world, 7).State;
        await Assert.That(first.Entries).IsEqualTo(1);

        var back = CampaignMachine.Continue(CampaignMachine.EndLevel(first).State, new LevelOutcome(7, false, 0, [0])).State;
        await Assert.That(back.Entries).IsEqualTo(1);
        await Assert.That(back.Seed).IsEqualTo(4242L);
        var again = CampaignMachine.EnterLevel(back, 7).State;
        await Assert.That(again.Entries).IsEqualTo(2);
        await Assert.That(again.LevelSeed).IsNotEqualTo(first.LevelSeed);

        await Assert.That(CampaignMachine.EnterLevel(world with { Seed = 4243 }, 7).State.LevelSeed).IsNotEqualTo(first.LevelSeed);
        await Assert.That(CampaignMachine.EnterLevel(world, 7).State.LevelSeed).IsEqualTo(first.LevelSeed);
    }

    [Test]
    public async Task A_prologue_quest_is_an_entry_too()
    {
        var town = CampaignState.New(2) with { Mode = GameMode.Town, HighestCleared = 1, Seed = 9 };
        var quest = CampaignMachine.EnterQuest(town, TownFacility.Temple).State;
        await Assert.That(quest.Entries).IsEqualTo(1);
        await Assert.That(quest.LevelSeed).IsEqualTo(Rng.Derive(9, 2, 1));
    }
}
