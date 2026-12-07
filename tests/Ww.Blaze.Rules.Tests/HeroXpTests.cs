using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M6.2: XP collected in a dungeon run and banked by the campaign on Continue.</summary>
public class HeroXpTests
{
    private static int[] Xp(DungeonState s) => [.. Enumerable.Range(0, s.PartySize).Select(s.Xp)];

    private static async Task<DungeonState> AfterOneFight(long seed, int[]? levels = null)
    {
        var (party, cfg) = DungeonStateTests.Setup();
        var s = DungeonState.Start(party, cfg, seed, heroLevels: levels);
        s.Apply(new MoveToRoom(DungeonStateTests.FirstFightDoor(s)));
        await DungeonStateTests.FinishFight(s);
        return s;
    }

    private static CampaignState Result(int highest, params HeroProgress[] heroes) =>
        new(GameMode.LevelResult, highest, 0, 0, new int[heroes.Length], highest + 1, Heroes: heroes);

    [Test]
    public async Task A_won_fight_pays_the_heroes_standing_at_each_kill_and_not_before()
    {
        var (party, cfg) = DungeonStateTests.Setup();
        var s = DungeonState.Start(party, cfg, 4);
        string room = DungeonStateTests.FirstFightDoor(s);
        s.Apply(new MoveToRoom(room));
        await Assert.That(Xp(s).Sum()).IsEqualTo(0);
        var fight = s.Fight!;
        await DungeonStateTests.FinishFight(s);

        var expected = new int[s.PartySize];
        foreach (var monster in fight.Combatants.Skip(s.PartySize))
            foreach (int hero in monster.HeroesAliveAtDeath ?? [])
                expected[hero] += Progression.KillShare(cfg.Level, 1, monster.HeroesAliveAtDeath!.Length, (int)Progression.ExpectedLevel(cfg.Level));
        await Assert.That(expected.Sum()).IsGreaterThan(0);
        await Assert.That(Xp(s)).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_hero_far_above_the_level_earns_less_than_one_on_level()
    {
        var strong = await AfterOneFight(4, [20, 9, 9, 9]);
        var level = await AfterOneFight(4, [9, 9, 9, 9]);
        await Assert.That(strong.Xp(0)).IsLessThan(level.Xp(0));
        await Assert.That(strong.Xp(1)).IsEqualTo(level.Xp(1));
    }

    [Test]
    public async Task XP_survives_a_checkpoint_and_leaving_the_level()
    {
        var s = await AfterOneFight(4);
        var (party, cfg) = DungeonStateTests.Setup();
        var again = DungeonState.Restore(party, cfg, s.Checkpoint);
        await Assert.That(Xp(again)).IsEquivalentTo(Xp(s), CollectionOrdering.Matching);
        again.Apply(new LeaveLevel());
        await Assert.That(Xp(again)).IsEquivalentTo(Xp(s), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Continue_banks_kill_XP_of_a_failed_level_without_a_bonus()
    {
        var s = Result(9, new HeroProgress(9, 10), new HeroProgress(9));
        var after = CampaignMachine.Continue(s, new LevelOutcome(10, false, 0, [0, 0], Xp: [50, 0])).State;
        await Assert.That(after.Heroes!).IsEquivalentTo(new[] { new HeroProgress(9, 60), new HeroProgress(9) }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Continue_adds_the_clear_bonus_and_levels_up_the_heroes_who_pay_for_it()
    {
        var s = Result(9, new HeroProgress(9, Progression.XpToNext(9) - 1), new HeroProgress(9));
        var after = CampaignMachine.Continue(s, new LevelOutcome(10, true, 0, [0, 0], Xp: [0, 0])).State;
        await Assert.That(after.Heroes![0].Level).IsEqualTo(10);
        await Assert.That(after.Heroes![1]).IsEqualTo(new HeroProgress(9, Progression.ClearBonus(10, 9, true)));
    }

    [Test]
    public async Task Several_levels_at_once_give_three_points_each_and_nobody_up_means_no_level_up_screen()
    {
        var s = Result(9, new HeroProgress(6), new HeroProgress(9));
        var up = CampaignMachine.Continue(s, new LevelOutcome(10, false, 0, [0, 0], Xp: [Progression.XpToNext(6) + Progression.XpToNext(7), 0])).State;
        await Assert.That(up.Mode).IsEqualTo(GameMode.LevelUp);
        await Assert.That(up.LevelsGained!).IsEquivalentTo(new[] { 2, 0 }, CollectionOrdering.Matching);
        await Assert.That(up.FreeUndo!).IsEquivalentTo(new[] { 6, 0 }, CollectionOrdering.Matching);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(10, false, 0, [0, 0])).State.Mode).IsEqualTo(GameMode.World);
    }

    [Test]
    public async Task New_points_wait_to_be_spent_and_the_gear_follows_what_is_placed()
    {
        var before = HeroKits.Default("duelist", 6);
        var up = HeroKits.Advance(before, 10);
        await Assert.That(up.Level).IsEqualTo(10);
        await Assert.That(up.Attributes.Sum).IsLessThan(Content.Baseline.AttributePool(10));
        await Assert.That(HeroSheets.Compute(up, HeroContext.For("duelist", 10)).Problems).IsEmpty();   // nothing falls off while points wait

        // "later": a level is entered with the points unspent, and they are still there to place for free afterwards
        var hall = new CampaignState(GameMode.PartyHall, 9, 0, 0, new int[1], Loadouts: [up]);
        var full = HeroKits.Balanced(HeroContext.For("duelist", 10).Archetype, 10);
        await Assert.That(Respec.Moved(up.Attributes, full)).IsEqualTo(0);
        var spent = CampaignMachine.ApplyRespec(hall, 0, HeroKits.Fit(up with { Attributes = full }), 0, 99);
        await Assert.That(spent.Ok).IsTrue();
        await Assert.That(spent.State.Loadouts![0].Weapon).IsEqualTo(HeroKits.Default("duelist", 10).Weapon);
    }

    [Test]
    public async Task A_joiner_above_level_1_goes_to_the_level_up_screen_with_their_levels_to_spend()
    {
        var s = new CampaignState(GameMode.HeroJoins, 10, 0, 0, new int[3], FreeUndo: [3, 0], Heroes: [new(10), new(10), new(6)]);
        var up = CampaignMachine.FinishHeroJoins(s).State;
        await Assert.That(up.Mode).IsEqualTo(GameMode.LevelUp);
        await Assert.That(up.LevelsGained!).IsEquivalentTo(new[] { 0, 0, 5 }, CollectionOrdering.Matching);
        await Assert.That(up.FreeUndo!).IsEquivalentTo(new[] { 3, 0, 15 }, CollectionOrdering.Matching);
        await Assert.That(CampaignMachine.FinishLevelUp(up).State.Mode).IsEqualTo(GameMode.World);

        var joiner = HeroKits.Advance(HeroKits.Default("duelist", 1), 6);
        await Assert.That(joiner.Attributes.Sum).IsEqualTo(3 * Content.Baseline.AttributeFloor(6));
        await Assert.That(HeroSheets.Compute(joiner, HeroContext.For("duelist", 6)).Problems).IsEmpty();
    }

    [Test]
    public async Task Cleared_levels_after_the_prologue_can_be_entered_again_and_move_nothing_forward()
    {
        var s = new CampaignState(GameMode.World, 12, 0, 0, new int[4]);
        await Assert.That(new[] { 5, 6, 12, 13, 14 }.Select(s.CanEnter)).IsEquivalentTo(new[] { false, true, true, true, false }, CollectionOrdering.Matching);
        var done = s with { HighestCleared = 30 };
        await Assert.That(done.CanEnter(30)).IsTrue();
        await Assert.That(done.CanEnter(31)).IsFalse();

        var result = CampaignMachine.EnterLevel(s, 7).State with { Mode = GameMode.LevelResult };
        var after = CampaignMachine.Continue(result, new LevelOutcome(7, true, 0, new int[4])).State;
        await Assert.That(after.HighestCleared).IsEqualTo(12);
    }

    [Test]
    public async Task An_outcome_with_XP_for_another_party_is_refused()
    {
        var s = Result(9, new HeroProgress(9), new HeroProgress(9));
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(10, true, 0, [0, 0], Xp: [1])).Refusal).IsEqualTo(CampaignRefusal.BadOutcome);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(10, true, 0, [0, 0], Xp: [1, -1])).Refusal).IsEqualTo(CampaignRefusal.BadOutcome);
    }

    [Test]
    public async Task A_campaign_without_hero_levels_gets_the_expected_level_and_a_joiner_the_milestone_level()
    {
        var old = new CampaignState(GameMode.World, 15, 0, 0, new int[2]);
        int expected = (int)Progression.ExpectedLevel(16);   // the part of a level is carried as XP
        await Assert.That(old.HeroLevels()).IsEquivalentTo(new[] { expected, expected }, CollectionOrdering.Matching);
        var joined = CampaignMachine.AddHero(old);
        await Assert.That(joined.Heroes!.Length).IsEqualTo(3);
        await Assert.That(joined.Heroes![2]).IsEqualTo(new HeroProgress(Progression.RecruitLevel(15)));
        await Assert.That(CampaignState.New(1).HeroLevels()).IsEquivalentTo(new[] { 1 }, CollectionOrdering.Matching);
    }
}
