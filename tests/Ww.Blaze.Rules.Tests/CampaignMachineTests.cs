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
                if (s.Quest == TownFacility.None) yield return CampaignMachine.Continue(s, outcome with { Completed = false });   // a quest is left from the town
                yield return CampaignMachine.LeaveTown(s);
                if (s.HighestCleared is 0 or >= Prologue.LastLevel) yield return CampaignMachine.FinishLevelUp(s);   // the prologue's levels lead to the town
                if (s.HighestCleared is 0 or >= Prologue.LastLevel) yield return CampaignMachine.FinishHeroJoins(s);
                yield return CampaignMachine.FinishEpilogue(s);
                break;
            case GameMode.Dungeon:
                yield return CampaignMachine.EnterLevel(s, s.NextLevel);
                yield return CampaignMachine.EnterQuest(s, TownFacility.Temple);
                yield return CampaignMachine.EndFight(s);
                break;
            case GameMode.Combat: yield return CampaignMachine.StartFight(s); break;
            case GameMode.LevelResult: yield return CampaignMachine.EndLevel(s); break;
            case GameMode.LevelUp: yield return CampaignMachine.Continue(s, outcome); break;
            case GameMode.Epilogue: yield return CampaignMachine.Continue(s.Mode == GameMode.LevelResult ? s with { HighestCleared = 29, Level = 30 } : s, new LevelOutcome(30, true, 0, new int[4])); break;   // the last boss
            case GameMode.HeroJoins: yield return CampaignMachine.FinishLevelUp(s, heroJoins: true); break;
            case GameMode.Town:
                yield return CampaignMachine.EnterTown(s, 5);
                yield return CampaignMachine.CloseTownScreen(s);
                if (s.HighestCleared is >= 1 and < Prologue.LastLevel)   // the prologue's levels end in the town
                {
                    yield return CampaignMachine.FinishLevelUp(s);
                    yield return CampaignMachine.FinishHeroJoins(s);
                    if (s.Quest != TownFacility.None) yield return CampaignMachine.Continue(s, outcome with { Completed = false });
                }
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
                int level = from is GameMode.Dungeon or GameMode.Combat or GameMode.LevelResult ? 1 : 0;
                // two worlds: the start (prologue level 1, levels from the world map) and the prologue's town time (a quest chosen, its place locked)
                var bases = new[] { In(from, level: level), In(from, highest: 1, level: level) with { Unlocked = TownFacility.None, Quest = TownFacility.Temple } };
                var results = bases.SelectMany(s => Commands(s, to).Select(r => (s, r))).ToList();
                bool anyOk = results.Any(x => x.r.Ok);
                Assert.True(CampaignMachine.IsLegal(from, to) == anyOk, $"{from} -> {to}: table says {CampaignMachine.IsLegal(from, to)}, commands say {anyOk}");
                foreach (var (s, r) in results)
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
        var s = In(GameMode.World, highest: 4);
        Assert.True(CampaignMachine.EnterLevel(s, 5).Ok);
        Assert.Equal(5, CampaignMachine.EnterLevel(s, 5).State.Level);
        foreach (var level in new[] { 1, 2, 3, 4, 10, 0, -1, 31 })
            Assert.Equal(CampaignRefusal.LevelNotAvailable, CampaignMachine.EnterLevel(s, level).Refusal);
        // the prologue quests (levels 2 to 4) are entered from the town, never from the world map
        Assert.Equal(CampaignRefusal.LevelNotAvailable, CampaignMachine.EnterLevel(In(GameMode.World, highest: 2), 3).Refusal);
        Assert.Equal(CampaignRefusal.LevelNotAvailable, CampaignMachine.EnterLevel(In(GameMode.World, highest: 30), 31).Refusal);
    }

    [Fact]
    public void Prologue_quests_unlock_their_place_in_any_order_and_the_road_out_opens_with_the_third()
    {
        var town = CampaignState.New(2) with { Mode = GameMode.Town, HighestCleared = 1 };
        Assert.Equal(TownFacility.None, town.Unlocked);
        // locked places do not open; leaving is blocked while quests are left
        foreach (var screen in new[] { GameMode.Temple, GameMode.Forge, GameMode.PartyHall }) Assert.Equal(CampaignRefusal.Locked, CampaignMachine.OpenTownScreen(town, screen).Refusal);
        Assert.True(CampaignMachine.OpenTownScreen(town, GameMode.Stash).Ok);
        Assert.Equal(CampaignRefusal.QuestsOpen, CampaignMachine.LeaveTown(town).Refusal);

        // any order: the party hall first, then the temple, then the forge
        var s = town;
        foreach (var quest in new[] { TownFacility.PartyHall, TownFacility.Temple, TownFacility.Forge })
        {
            var entered = CampaignMachine.EnterQuest(s, quest);
            Assert.True(entered.Ok);
            Assert.Equal(s.NextLevel, entered.State.Level);
            Assert.Equal(CampaignRefusal.LevelNotAvailable, CampaignMachine.EnterQuest(entered.State with { Mode = GameMode.Town }, quest | TownFacility.Forge | TownFacility.Temple).Refusal);   // one place at a time
            var over = CampaignMachine.EndLevel(entered.State).State;
            var wiped = CampaignMachine.Continue(over, new LevelOutcome(over.Level, false, 0, new int[2])).State;
            Assert.Equal(GameMode.Town, wiped.Mode);               // a wipe leaves the quest from the town, nothing unlocked
            Assert.Equal(s.Unlocked, wiped.Unlocked);
            var won = CampaignMachine.Continue(over, new LevelOutcome(over.Level, true, 0, new int[2])).State;
            Assert.Equal(s.Unlocked | quest, won.Unlocked);
            Assert.Equal(TownFacility.None, won.Quest);
            s = CampaignMachine.FinishLevelUp(won).State;           // the prologue's levels end in the town
            Assert.Equal(GameMode.Town, s.Mode);
            Assert.True(CampaignMachine.OpenTownScreen(s, quest switch { TownFacility.Temple => GameMode.Temple, TownFacility.Forge => GameMode.Forge, _ => GameMode.PartyHall }).Ok);
            Assert.Equal(CampaignRefusal.LevelNotAvailable, CampaignMachine.EnterQuest(s, quest).Refusal);   // a done quest is not played again
        }
        Assert.Equal(TownFacility.All, s.Unlocked);
        Assert.Equal(4, s.HighestCleared);
        Assert.True(CampaignMachine.LeaveTown(s).Ok);
        Assert.False(s.QuestsOpen);
    }

    [Fact]
    public void Wounds_count_once_the_temple_is_open_and_always_after_the_prologue()
    {
        var s = CampaignState.New(2) with { HighestCleared = 2 };
        Assert.False(s.WoundsCount);
        Assert.True((s with { Unlocked = TownFacility.Temple }).WoundsCount);
        Assert.False((s with { Unlocked = TownFacility.Forge | TownFacility.PartyHall }).WoundsCount);
        Assert.True((s with { HighestCleared = 5 }).WoundsCount);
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
        var quests = new[] { TownFacility.Temple, TownFacility.Forge, TownFacility.PartyHall };
        for (int level = 1; level <= 30; level++)
        {
            if (s.Mode == GameMode.Town && !CampaignState.IsQuestLevel(level)) s = CampaignMachine.LeaveTown(s).State;   // from the last quest the road out is open
            s = (CampaignState.IsQuestLevel(level) ? CampaignMachine.EnterQuest(s, quests[level - 2]) : CampaignMachine.EnterLevel(s, level)).State;
            Assert.Equal(GameMode.Dungeon, s.Mode);
            s = CampaignMachine.EndLevel(s).State;
            s = CampaignMachine.Continue(s, new LevelOutcome(level, true, 1, new int[4])).State;
            Assert.Equal(level, s.HighestCleared);
            Assert.Equal(level < 30 ? GameMode.LevelUp : GameMode.Epilogue, s.Mode);   // a completed level levels the party up; the last one ends the game (M5.5)
            Assert.Equal(level < 30, s.FreeUndo is { Length: 4 } u && u.All(x => x == 3));
            s = (s.Mode == GameMode.LevelUp ? CampaignMachine.FinishLevelUp(s) : CampaignMachine.FinishEpilogue(s)).State;
            Assert.Equal(level < Prologue.LastLevel ? GameMode.Town : GameMode.World, s.Mode);   // the prologue levels end in the town
        }
        Assert.True(s.Finished);
        Assert.Equal(30, s.Loot);
    }

    [Fact]
    public void The_journey_counts_rooms_cleared_and_Wounds_gained_and_the_last_boss_leads_to_the_epilogue()
    {
        var s = In(GameMode.LevelResult, highest: 6, level: 7) with { Wounds = [1, 0, 0, 0] };
        var next = CampaignMachine.Continue(s, new LevelOutcome(7, true, 0, [1, 2, 0, 3], Rooms: 7)).State;   // 0 + 2 + 0 + 3 new Wounds
        Assert.Equal(7, next.RoomsCleared);
        Assert.Equal(5, next.WoundsTaken);

        var last = In(GameMode.LevelResult, highest: 29, level: 30);
        var end = CampaignMachine.Continue(last, new LevelOutcome(30, true, 0, new int[4], Rooms: 9));
        Assert.Equal(GameMode.Epilogue, end.State.Mode);
        Assert.Equal(GameMode.World, CampaignMachine.FinishEpilogue(end.State).State.Mode);
        Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.FinishEpilogue(In(GameMode.World)).Refusal);
        // a replayed last level (the game is already won) does not play the ending again
        Assert.Equal(GameMode.World, CampaignMachine.Continue(In(GameMode.LevelResult, highest: 30, level: 30), new LevelOutcome(30, true, 0, new int[4])).State.Mode);
    }

    [Fact]
    public void The_level_up_screen_moves_only_the_free_points_and_only_from_its_own_mode()
    {
        var s = In(GameMode.LevelUp, highest: 7, level: 0) with { FreeUndo = [3, 3, 3, 3], Loadouts = [.. Enumerable.Range(0, 4).Select(_ => HeroKits.Default("wizard", 8))] };
        var l = s.Loadouts![0];
        var moved = l with { Attributes = new HeroAttributes(l.Attributes.Might + 1, l.Attributes.Agility, l.Attributes.Mind - 1) };
        var free = CampaignMachine.ApplyRespec(s, 0, moved, 1, 99);
        Assert.True(free.Ok);
        Assert.Equal(s.Loot, free.State.Loot);
        Assert.Equal(0, free.State.FreeUndo![0]);

        var more = CampaignMachine.ApplyRespec(s with { FreeUndo = [0, 0, 0, 0] }, 0, moved, 1, 99);   // no free points left: the party hall's price is not charged here
        Assert.Equal(CampaignRefusal.CannotAfford, more.Refusal);
        Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.FinishLevelUp(In(GameMode.World)).Refusal);
        Assert.Equal(GameMode.World, CampaignMachine.FinishLevelUp(s).State.Mode);
        Assert.Equal([3, 3, 3, 3], CampaignMachine.FinishLevelUp(s).State.FreeUndo);       // the undo stays until the next level is entered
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

public class TempleTests
{
    private static CampaignState Temple(double loot, params int[] wounds) => new(GameMode.Temple, 9, loot, 0, wounds);

    [Fact]
    public void Curing_a_hero_takes_all_his_Wounds_and_pays_per_Wound()
    {
        var s = Temple(100, 1, 0, 2, 0);
        var step = CampaignMachine.Cure(s, 2, 18);
        Assert.True(step.Ok);
        Assert.Equal([1, 0, 0, 0], step.State.Wounds);
        Assert.Equal(64, step.State.Loot);
        Assert.True(step.Checkpoint);
    }

    [Fact]
    public void Cure_all_costs_the_same_as_curing_each_hero()
    {
        var s = Temple(100, 1, 0, 2, 0);
        var all = CampaignMachine.CureAll(s, 18);
        Assert.Equal(46, all.State.Loot);
        Assert.Equal(new int[4], all.State.Wounds);
        var one = CampaignMachine.Cure(CampaignMachine.Cure(s, 0, 18).State, 2, 18).State;
        Assert.Equal(all.State.Loot, one.Loot);
    }

    [Fact]
    public void A_cure_the_party_cannot_pay_is_refused_and_changes_nothing()
    {
        var s = Temple(30, 1, 0, 2, 0);
        Assert.Equal(CampaignRefusal.CannotAfford, CampaignMachine.CureAll(s, 18).Refusal);
        Assert.Equal(CampaignRefusal.CannotAfford, CampaignMachine.Cure(s, 2, 18).Refusal);
        Assert.True(CampaignMachine.Cure(s, 0, 18).Ok);            // one Wound is 18
        Assert.Equal(s, CampaignMachine.CureAll(s, 18).State);
    }

    [Fact]
    public void Healthy_heroes_unknown_heroes_and_other_screens_are_refused()
    {
        var s = Temple(100, 1, 0);
        Assert.Equal(CampaignRefusal.NothingToCure, CampaignMachine.Cure(s, 1, 18).Refusal);
        Assert.Equal(CampaignRefusal.UnknownHero, CampaignMachine.Cure(s, 2, 18).Refusal);
        Assert.Equal(CampaignRefusal.UnknownHero, CampaignMachine.Cure(s, -1, 18).Refusal);
        Assert.Equal(CampaignRefusal.NothingToCure, CampaignMachine.CureAll(Temple(100, 0, 0), 18).Refusal);
        foreach (var mode in new[] { GameMode.Town, GameMode.World, GameMode.Forge })
        {
            Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.Cure(s with { Mode = mode }, 0, 18).Refusal);
            Assert.Equal(CampaignRefusal.WrongMode, CampaignMachine.CureAll(s with { Mode = mode }, 18).Refusal);
        }
    }

    [Fact]
    public void The_price_of_a_Wound_is_half_a_creature_of_the_level()
    {
        Assert.Equal(Math.Round(0.5 * Baseline.Cost(10), MidpointRounding.AwayFromZero), CampaignMachine.CureFee(10));
        Assert.True(CampaignMachine.CureFee(1) >= 1);
        Assert.Equal(CampaignMachine.CureFee(1), CampaignMachine.CureFee(0));
    }

    [Fact]
    public void Wounds_lower_max_HP_by_a_tenth_of_base_each()
    {
        var cfg = new DungeonConfig(10) { Rules = new RulesConfig() };
        Assert.Equal(100, DungeonRun.MaxHp(cfg, 100, 0));
        Assert.Equal(90, DungeonRun.MaxHp(cfg, 100, 1));
        Assert.Equal(70, DungeonRun.MaxHp(cfg, 100, 3));
    }
}
