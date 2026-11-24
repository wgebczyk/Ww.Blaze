using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

public class CampaignMachineTests
{
    private static CampaignState In(GameMode mode, int highest = 0, double loot = 100, int level = 0) =>
        new(mode, highest, loot, 0, new int[4], level);

    /// <summary>Every command that aims at the mode <paramref name="to"/>, run from <paramref name="s"/>.</summary>
    private static IEnumerable<CampaignStep> Commands(CampaignState s, GameMode to)
    {
        var outcome = new LevelOutcome(s.Level, true, 10, new int[4]);
        switch (to)
        {
            case GameMode.Menu: yield return CampaignMachine.OpenMenu(s); break;
            case GameMode.World:
                yield return CampaignMachine.CloseMenu(s);
                yield return CampaignMachine.Continue(s, outcome);
                yield return CampaignMachine.LeaveTown(s);
                break;
            case GameMode.Dungeon:
                yield return CampaignMachine.EnterLevel(s, s.NextLevel);
                yield return CampaignMachine.EndFight(s);
                break;
            case GameMode.Combat: yield return CampaignMachine.StartFight(s); break;
            case GameMode.LevelResult: yield return CampaignMachine.EndLevel(s); break;
            case GameMode.Town:
                yield return CampaignMachine.EnterTown(s, 5);
                yield return CampaignMachine.CloseTownScreen(s);
                break;
            default: yield return CampaignMachine.OpenTownScreen(s, to); break;
        }
    }

    [Fact]
    public void Every_pair_of_modes_is_legal_exactly_when_the_table_says_so()
    {
        var modes = Enum.GetValues<GameMode>();
        int legal = 0;
        foreach (var from in modes)
            foreach (var to in modes)
            {
                var s = In(from, level: from is GameMode.Dungeon or GameMode.Combat or GameMode.LevelResult ? 1 : 0);
                var results = Commands(s, to).ToList();
                bool anyOk = results.Any(r => r.Ok);
                Assert.True(CampaignMachine.IsLegal(from, to) == anyOk, $"{from} -> {to}: table says {CampaignMachine.IsLegal(from, to)}, commands say {anyOk}");
                foreach (var r in results)
                {
                    if (r.Ok) { Assert.Equal(to, r.State.Mode); legal++; }
                    else Assert.Equal(s, r.State);   // a refused command changes nothing
                }
            }
        Assert.True(legal >= 20);
    }

    [Fact]
    public void A_command_run_from_the_wrong_mode_is_refused_as_WrongMode()
    {
        Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.StartFight(In(GameMode.World)).Refusal);
        Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.EnterLevel(In(GameMode.Town), 1).Refusal);
        Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.EnterTown(In(GameMode.Dungeon, level: 1), 5).Refusal);
        Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.Continue(In(GameMode.World), new LevelOutcome(1, true, 0, new int[4])).Refusal);
        Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.OpenTownScreen(In(GameMode.World), GameMode.Temple).Refusal);
    }

    [Fact]
    public void Town_screens_open_from_the_town_only_and_only_the_four_of_them()
    {
        foreach (var screen in new[] { GameMode.Temple, GameMode.PartyHall, GameMode.Forge, GameMode.Stash })
        {
            Assert.True(CampaignMachine.OpenTownScreen(In(GameMode.Town), screen).Ok);
            Assert.False(CampaignMachine.OpenTownScreen(In(GameMode.Temple), screen).Ok);   // no hopping from screen to screen
        }
        Assert.Equal(CampaignRefusal.UnknownScreen, CampaignMachine.OpenTownScreen(In(GameMode.Town), GameMode.Dungeon).Refusal);
    }

    [Fact]
    public void Only_the_next_level_can_be_entered()
    {
        var s = In(GameMode.World, highest: 2);
        Assert.True(CampaignMachine.EnterLevel(s, 3).Ok);
        Assert.Equal(3, CampaignMachine.EnterLevel(s, 3).State.Level);
        foreach (var level in new[] { 1, 2, 4, 10, 0, -1, 31 })
            Assert.Equal(CampaignRefusal.LevelNotAvailable, CampaignMachine.EnterLevel(s, level).Refusal);
        Assert.Equal(CampaignRefusal.LevelNotAvailable, CampaignMachine.EnterLevel(In(GameMode.World, highest: 30), 31).Refusal);
    }

    [Fact]
    public void A_dungeon_opens_when_the_final_boss_before_it_has_fallen()
    {
        Assert.True(In(GameMode.World).DungeonOpen("undercroft"));
        Assert.False(In(GameMode.World, highest: 4).DungeonOpen("mossgrave"));
        Assert.True(In(GameMode.World, highest: 5).DungeonOpen("mossgrave"));
        Assert.False(In(GameMode.World, highest: 9).DungeonOpen("foundry"));
        Assert.True(In(GameMode.World, highest: 10).DungeonOpen("foundry"));
        Assert.False(In(GameMode.World, highest: 23).DungeonOpen("emberheart"));
        Assert.True(In(GameMode.World, highest: 24).DungeonOpen("emberheart"));   // veilspire's final boss (level 24) has fallen
        Assert.False(In(GameMode.World).DungeonOpen("nowhere"));
    }

    [Fact]
    public void Levels_1_to_30_follow_each_other_through_the_six_dungeons()
    {
        var s = CampaignState.New(4);
        for (int level = 1; level <= 30; level++)
        {
            s = CampaignMachine.EnterLevel(s, level).State;
            Assert.Equal(GameMode.Dungeon, s.Mode);
            s = CampaignMachine.EndLevel(s).State;
            s = CampaignMachine.Continue(s, new LevelOutcome(level, true, 1, new int[4])).State;
            Assert.Equal(level, s.HighestCleared);
            Assert.Equal(GameMode.World, s.Mode);
        }
        Assert.True(s.Finished);
        Assert.Equal(30, s.Loot);
    }

    [Fact]
    public void A_failed_or_left_level_keeps_progress_banks_its_loot_and_carries_wounds()
    {
        var s = In(GameMode.LevelResult, highest: 6, loot: 50, level: 7);
        var next = CampaignMachine.Continue(s, new LevelOutcome(7, false, 20, [1, 0, 2, 3])).State;
        Assert.Equal(6, next.HighestCleared);
        Assert.Equal(70, next.Loot);
        Assert.Equal([1, 0, 2, 3], next.Wounds);
        Assert.Equal(0, next.Level);
        Assert.Equal(7, CampaignMachine.EnterLevel(next, 7).State.Level);   // the same level can be tried again
    }

    [Fact]
    public void A_replayed_level_never_lowers_progress()
    {
        var s = In(GameMode.LevelResult, highest: 8, level: 8);
        Assert.Equal(8, CampaignMachine.Continue(s, new LevelOutcome(8, true, 0, new int[4])).State.HighestCleared);
    }

    [Fact]
    public void An_outcome_that_does_not_fit_the_level_is_refused()
    {
        var s = In(GameMode.LevelResult, level: 3);
        Assert.Equal(CampaignRefusal.BadOutcome, CampaignMachine.Continue(s, new LevelOutcome(4, true, 0, new int[4])).Refusal);
        Assert.Equal(CampaignRefusal.BadOutcome, CampaignMachine.Continue(s, new LevelOutcome(3, true, 0, new int[3])).Refusal);
        Assert.Equal(CampaignRefusal.BadOutcome, CampaignMachine.Continue(s, new LevelOutcome(3, true, -1, new int[4])).Refusal);
        Assert.Equal(CampaignRefusal.BadOutcome, CampaignMachine.Continue(s, new LevelOutcome(3, true, 0, [0, 0, 4, 0])).Refusal);
        Assert.Equal(GameMode.LevelResult, CampaignMachine.Continue(s, new LevelOutcome(4, true, 0, new int[4])).State.Mode);
    }

    [Fact]
    public void The_visit_fee_is_paid_on_arrival_and_never_blocks_the_way_home()
    {
        var s = In(GameMode.World, highest: 9, loot: 100);
        Assert.Equal(1.5 * Baseline.Cost(9), CampaignMachine.VisitFee(9));

        var town = CampaignMachine.EnterTown(s, 30);
        Assert.Equal(70, town.State.Loot);
        Assert.True(town.State.VisitFeePaid);
        Assert.True(town.Checkpoint);

        var broke = CampaignMachine.EnterTown(In(GameMode.World, loot: 10), 30);
        Assert.True(broke.Ok);
        Assert.Equal(0, broke.State.Loot);

        var back = CampaignMachine.LeaveTown(town.State);
        Assert.False(back.State.VisitFeePaid);
        Assert.Equal(70, back.State.Loot);   // no second charge, no refund
        Assert.Equal(CampaignRefusal.BadOutcome, CampaignMachine.EnterTown(s, -1).Refusal);
    }

    [Fact]
    public void Town_screens_keep_the_paid_fee_until_the_party_leaves()
    {
        var s = CampaignMachine.EnterTown(In(GameMode.World), 10).State;
        s = CampaignMachine.OpenTownScreen(s, GameMode.Forge).State;
        s = CampaignMachine.CloseTownScreen(s).State;
        Assert.True(s.VisitFeePaid);
        Assert.Equal(90, s.Loot);
    }

    [Fact]
    public void Checkpoints_are_asked_for_on_entering_the_town_and_when_a_level_ends()
    {
        Assert.True(CampaignMachine.EnterTown(In(GameMode.World), 0).Checkpoint);
        Assert.True(CampaignMachine.EndLevel(In(GameMode.Dungeon, level: 1)).Checkpoint);
        Assert.True(CampaignMachine.EndLevel(In(GameMode.Combat, level: 1)).Checkpoint);
        Assert.False(CampaignMachine.StartFight(In(GameMode.Dungeon, level: 1)).Checkpoint);
        Assert.False(CampaignMachine.OpenTownScreen(In(GameMode.Town), GameMode.Temple).Checkpoint);
    }

    [Fact]
    public void The_menu_is_reached_from_the_world_and_the_town_only()
    {
        Assert.True(CampaignMachine.OpenMenu(In(GameMode.World)).Ok);
        Assert.True(CampaignMachine.OpenMenu(In(GameMode.Town)).Ok);
        foreach (var m in new[] { GameMode.Dungeon, GameMode.Combat, GameMode.LevelResult, GameMode.Temple, GameMode.PartyHall, GameMode.Forge, GameMode.Stash })
            Assert.False(CampaignMachine.OpenMenu(In(m, level: 1)).Ok);
    }
}
