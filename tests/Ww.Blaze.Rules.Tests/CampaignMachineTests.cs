using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

public class CampaignMachineTests
{
    private static CampaignState In(GameMode mode, int highest = 0, decimal loot = 100, int level = 0) =>
        new(mode, highest, loot, 0, new int[4], level);

    private static CampaignState Joiner(CampaignState s, int level) => s.Mode != GameMode.HeroJoins ? s : s with { Heroes = [.. s.Wounds.Select(_ => new HeroProgress(level))] };   // a refusal must leave s as it was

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
                if (s.HighestCleared is 0 or >= Prologue.LastLevel) yield return CampaignMachine.FinishHeroJoins(Joiner(s, 1));
                yield return CampaignMachine.FinishEpilogue(s);
                break;
            case GameMode.Dungeon:
                yield return CampaignMachine.EnterLevel(s, s.NextLevel);
                yield return CampaignMachine.EnterQuest(s, TownFacility.Temple);
                yield return CampaignMachine.EndFight(s);
                break;
            case GameMode.Combat: yield return CampaignMachine.StartFight(s); break;
            case GameMode.LevelResult: yield return CampaignMachine.EndLevel(s); break;
            case GameMode.LevelUp:
                yield return CampaignMachine.Continue(s, outcome with { Xp = [1000, 1000, 1000, 1000] });
                yield return CampaignMachine.FinishHeroJoins(Joiner(s, 6));
                break;
            case GameMode.Epilogue: yield return CampaignMachine.Continue(s.Mode == GameMode.LevelResult ? s with { HighestCleared = 29, Level = 30 } : s, new LevelOutcome(30, true, 0, new int[4])); break;   // the last boss
            case GameMode.HeroJoins:
                yield return CampaignMachine.FinishLevelUp(s, heroJoins: true);
                yield return CampaignMachine.Continue(s.Mode == GameMode.LevelResult ? s with { HighestCleared = 0, Level = 1, Wounds = new int[1] } : s, new LevelOutcome(1, true, 0, new int[1]));   // nobody went up: straight to the joiner
                break;
            case GameMode.Town:
                yield return CampaignMachine.EnterTown(s, 5);
                yield return CampaignMachine.CloseTownScreen(s);
                if (s.HighestCleared is >= 1 and < Prologue.LastLevel)   // the prologue's levels end in the town
                {
                    yield return CampaignMachine.FinishLevelUp(s);
                    yield return CampaignMachine.FinishHeroJoins(Joiner(s, 1));
                    if (s.Quest != TownFacility.None) yield return CampaignMachine.Continue(s, outcome with { Completed = false });
                }
                break;
            default: yield return CampaignMachine.OpenTownScreen(s, to); break;
        }
    }

    [Test]
    public async Task Every_pair_of_modes_is_legal_exactly_when_the_table_says_so()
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
                await Assert.That(CampaignMachine.IsLegal(from, to) == anyOk).IsTrue().Because($"{from} -> {to}: table says {CampaignMachine.IsLegal(from, to)}, commands say {anyOk}");
                foreach (var (s, r) in results)
                {
                    if (r.Ok) { await Assert.That(r.State.Mode).IsEqualTo(to); legal++; }
                    else await Assert.That(r.State).IsEqualTo(s);   // a refused command changes nothing
                }
            }
        await Assert.That(legal >= 20).IsTrue();
    }

    [Test]
    public async Task A_command_run_from_the_wrong_mode_is_refused_as_WrongMode()
    {
        await Assert.That(CampaignMachine.StartFight(In(GameMode.World)).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        await Assert.That(CampaignMachine.EnterLevel(In(GameMode.Town), 1).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        await Assert.That(CampaignMachine.EnterTown(In(GameMode.Dungeon, level: 1), 5).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        await Assert.That(CampaignMachine.Continue(In(GameMode.World), new LevelOutcome(1, true, 0, new int[4])).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        await Assert.That(CampaignMachine.OpenTownScreen(In(GameMode.World), GameMode.Temple).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
    }

    /// <summary>The screens after a level lead to the world map through their own moves: leaving the town must not skip them (found by SessionRouteTests).</summary>
    [Test]
    [Arguments(GameMode.LevelUp)]
    [Arguments(GameMode.HeroJoins)]
    [Arguments(GameMode.Epilogue)]
    [Arguments(GameMode.Temple)]
    [Arguments(GameMode.World)]
    public async Task Leaving_the_town_works_only_from_the_square(GameMode mode)
    {
        var s = In(mode, highest: 7);
        var step = CampaignMachine.LeaveTown(s);
        await Assert.That(step.Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        await Assert.That(step.State).IsEqualTo(s);
        await Assert.That(CampaignMachine.LeaveTown(s with { Mode = GameMode.Town }).Ok).IsTrue();
    }

    [Test]
    public async Task Town_screens_open_from_the_town_only_and_only_the_four_of_them()
    {
        foreach (var screen in new[] { GameMode.Temple, GameMode.PartyHall, GameMode.Forge, GameMode.Stash })
        {
            await Assert.That(CampaignMachine.OpenTownScreen(In(GameMode.Town), screen).Ok).IsTrue();
            await Assert.That(CampaignMachine.OpenTownScreen(In(GameMode.Temple), screen).Ok).IsFalse();   // no hopping from screen to screen
        }
        await Assert.That(CampaignMachine.OpenTownScreen(In(GameMode.Town), GameMode.Dungeon).Refusal).IsEqualTo(CampaignRefusal.UnknownScreen);
    }

    [Test]
    public async Task Only_the_next_level_can_be_entered()
    {
        var s = In(GameMode.World, highest: 4);
        await Assert.That(CampaignMachine.EnterLevel(s, 5).Ok).IsTrue();
        await Assert.That(CampaignMachine.EnterLevel(s, 5).State.Level).IsEqualTo(5);
        foreach (var level in new[] { 1, 2, 3, 4, 10, 0, -1, 31 })
            await Assert.That(CampaignMachine.EnterLevel(s, level).Refusal).IsEqualTo(CampaignRefusal.LevelNotAvailable);
        // the prologue quests (levels 2 to 4) are entered from the town, never from the world map
        await Assert.That(CampaignMachine.EnterLevel(In(GameMode.World, highest: 2), 3).Refusal).IsEqualTo(CampaignRefusal.LevelNotAvailable);
        await Assert.That(CampaignMachine.EnterLevel(In(GameMode.World, highest: 30), 31).Refusal).IsEqualTo(CampaignRefusal.LevelNotAvailable);
    }

    [Test]
    public async Task Prologue_quests_unlock_their_place_in_any_order_and_the_road_out_opens_with_the_third()
    {
        var town = CampaignState.New(2) with { Mode = GameMode.Town, HighestCleared = 1 };
        await Assert.That(town.Unlocked).IsEqualTo(TownFacility.None);
        // locked places do not open; leaving is blocked while quests are left
        foreach (var screen in new[] { GameMode.Temple, GameMode.Forge, GameMode.PartyHall }) await Assert.That(CampaignMachine.OpenTownScreen(town, screen).Refusal).IsEqualTo(CampaignRefusal.Locked);
        await Assert.That(CampaignMachine.OpenTownScreen(town, GameMode.Stash).Ok).IsTrue();
        await Assert.That(CampaignMachine.LeaveTown(town).Refusal).IsEqualTo(CampaignRefusal.QuestsOpen);

        // any order: the party hall first, then the temple, then the forge
        var s = town;
        foreach (var quest in new[] { TownFacility.PartyHall, TownFacility.Temple, TownFacility.Forge })
        {
            var entered = CampaignMachine.EnterQuest(s, quest);
            await Assert.That(entered.Ok).IsTrue();
            await Assert.That(entered.State.Level).IsEqualTo(s.NextLevel);
            await Assert.That(CampaignMachine.EnterQuest(entered.State with { Mode = GameMode.Town }, quest | TownFacility.Forge | TownFacility.Temple).Refusal).IsEqualTo(CampaignRefusal.LevelNotAvailable);   // one place at a time
            var over = CampaignMachine.EndLevel(entered.State).State;
            var wiped = CampaignMachine.Continue(over, new LevelOutcome(over.Level, false, 0, new int[2])).State;
            await Assert.That(wiped.Mode).IsEqualTo(GameMode.Town);               // a wipe leaves the quest from the town, nothing unlocked
            await Assert.That(wiped.Unlocked).IsEqualTo(s.Unlocked);
            var won = CampaignMachine.Continue(over, new LevelOutcome(over.Level, true, 0, new int[2], Xp: [1000, 1000])).State;
            await Assert.That(won.Unlocked).IsEqualTo(s.Unlocked | quest);
            await Assert.That(won.Quest).IsEqualTo(TownFacility.None);
            s = CampaignMachine.FinishLevelUp(won).State;           // the prologue's levels end in the town
            await Assert.That(s.Mode).IsEqualTo(GameMode.Town);
            await Assert.That(CampaignMachine.OpenTownScreen(s, quest switch { TownFacility.Temple => GameMode.Temple, TownFacility.Forge => GameMode.Forge, _ => GameMode.PartyHall }).Ok).IsTrue();
            await Assert.That(CampaignMachine.EnterQuest(s, quest).Refusal).IsEqualTo(CampaignRefusal.LevelNotAvailable);   // a done quest is not played again
        }
        await Assert.That(s.Unlocked).IsEqualTo(TownFacility.All);
        await Assert.That(s.HighestCleared).IsEqualTo(4);
        await Assert.That(CampaignMachine.LeaveTown(s).Ok).IsTrue();
        await Assert.That(s.QuestsOpen).IsFalse();
    }

    [Test]
    public async Task Wounds_count_once_the_temple_is_open_and_always_after_the_prologue()
    {
        var s = CampaignState.New(2) with { HighestCleared = 2 };
        await Assert.That(s.WoundsCount).IsFalse();
        await Assert.That((s with { Unlocked = TownFacility.Temple }).WoundsCount).IsTrue();
        await Assert.That((s with { Unlocked = TownFacility.Forge | TownFacility.PartyHall }).WoundsCount).IsFalse();
        await Assert.That((s with { HighestCleared = 5 }).WoundsCount).IsTrue();
    }

    [Test]
    public async Task A_dungeon_opens_when_the_final_boss_before_it_has_fallen()
    {
        await Assert.That(In(GameMode.World).DungeonOpen("undercroft")).IsTrue();
        await Assert.That(In(GameMode.World, highest: 4).DungeonOpen("mossgrave")).IsFalse();
        await Assert.That(In(GameMode.World, highest: 5).DungeonOpen("mossgrave")).IsTrue();
        await Assert.That(In(GameMode.World, highest: 9).DungeonOpen("foundry")).IsFalse();
        await Assert.That(In(GameMode.World, highest: 10).DungeonOpen("foundry")).IsTrue();
        await Assert.That(In(GameMode.World, highest: 23).DungeonOpen("emberheart")).IsFalse();
        await Assert.That(In(GameMode.World, highest: 24).DungeonOpen("emberheart")).IsTrue();   // veilspire's final boss (level 24) has fallen
        await Assert.That(In(GameMode.World).DungeonOpen("nowhere")).IsFalse();
    }

    [Test]
    public async Task Levels_1_to_30_follow_each_other_through_the_six_dungeons()
    {
        var s = CampaignState.New(4);
        var quests = new[] { TownFacility.Temple, TownFacility.Forge, TownFacility.PartyHall };
        for (int level = 1; level <= 30; level++)
        {
            if (s.Mode == GameMode.Town && !CampaignState.IsQuestLevel(level)) s = CampaignMachine.LeaveTown(s).State;   // from the last quest the road out is open
            s = (CampaignState.IsQuestLevel(level) ? CampaignMachine.EnterQuest(s, quests[level - 2]) : CampaignMachine.EnterLevel(s, level)).State;
            await Assert.That(s.Mode).IsEqualTo(GameMode.Dungeon);
            s = CampaignMachine.EndLevel(s).State;
            // kill XP that takes every hero up exactly one level, until the top
            int[] xp = [.. s.HeroProgresses().Select(h => Progression.XpToNext(h.Level) - h.Xp)];
            bool goesUp = s.HeroProgresses()[0].Level < Progression.MaxHeroLevel;
            s = CampaignMachine.Continue(s, new LevelOutcome(level, true, 1, new int[4], Xp: xp)).State;
            await Assert.That(s.HighestCleared).IsEqualTo(level);
            var after = level == 30 ? GameMode.Epilogue : goesUp ? GameMode.LevelUp : level < Prologue.LastLevel ? GameMode.Town : GameMode.World;   // the level-up screen only for a hero who went up; the last level ends the game (M5.5)
            await Assert.That(s.Mode).IsEqualTo(after);
            if (s.Mode == GameMode.LevelUp) await Assert.That(s.FreeUndo!).IsEquivalentTo(new[] { 3, 3, 3, 3 }, CollectionOrdering.Matching);
            if (s.Mode == GameMode.LevelUp) s = CampaignMachine.FinishLevelUp(s).State;
            else if (s.Mode == GameMode.Epilogue) s = CampaignMachine.FinishEpilogue(s).State;
            await Assert.That(s.Mode).IsEqualTo(level < Prologue.LastLevel ? GameMode.Town : GameMode.World);   // the prologue levels end in the town
        }
        await Assert.That(s.Finished).IsTrue();
        await Assert.That(s.Loot).IsEqualTo(30);
    }

    [Test]
    public async Task The_journey_counts_rooms_cleared_and_Wounds_gained_and_the_last_boss_leads_to_the_epilogue()
    {
        var s = In(GameMode.LevelResult, highest: 6, level: 7) with { Wounds = [1, 0, 0, 0] };
        var next = CampaignMachine.Continue(s, new LevelOutcome(7, true, 0, [1, 2, 0, 3], Rooms: 7)).State;   // 0 + 2 + 0 + 3 new Wounds
        await Assert.That(next.RoomsCleared).IsEqualTo(7);
        await Assert.That(next.WoundsTaken).IsEqualTo(5);

        var last = In(GameMode.LevelResult, highest: 29, level: 30);
        var end = CampaignMachine.Continue(last, new LevelOutcome(30, true, 0, new int[4], Rooms: 9));
        await Assert.That(end.State.Mode).IsEqualTo(GameMode.Epilogue);
        await Assert.That(CampaignMachine.FinishEpilogue(end.State).State.Mode).IsEqualTo(GameMode.World);
        await Assert.That(CampaignMachine.FinishEpilogue(In(GameMode.World)).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        // a replayed last level (the game is already won) does not play the ending again
        await Assert.That(CampaignMachine.Continue(In(GameMode.LevelResult, highest: 30, level: 30), new LevelOutcome(30, true, 0, new int[4])).State.Mode).IsEqualTo(GameMode.World);
    }

    [Test]
    public async Task The_level_up_screen_moves_only_the_free_points_and_only_from_its_own_mode()
    {
        var s = In(GameMode.LevelUp, highest: 7, level: 0) with { FreeUndo = [3, 3, 3, 3], Loadouts = [.. Enumerable.Range(0, 4).Select(_ => HeroKits.Default("wizard", 8))] };
        var l = s.Loadouts![0];
        var moved = l with { Attributes = new HeroAttributes(l.Attributes.Might + 1, l.Attributes.Agility, l.Attributes.Mind - 1) };
        var free = CampaignMachine.ApplyRespec(s, 0, moved, 1, 99);
        await Assert.That(free.Ok).IsTrue();
        await Assert.That(free.State.Loot).IsEqualTo(s.Loot);
        await Assert.That(free.State.FreeUndo![0]).IsEqualTo(0);

        var more = CampaignMachine.ApplyRespec(s with { FreeUndo = [0, 0, 0, 0] }, 0, moved, 1, 99);   // no free points left: the party hall's price is not charged here
        await Assert.That(more.Refusal).IsEqualTo(CampaignRefusal.CannotAfford);
        await Assert.That(CampaignMachine.FinishLevelUp(In(GameMode.World)).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        await Assert.That(CampaignMachine.FinishLevelUp(s).State.Mode).IsEqualTo(GameMode.World);
        await Assert.That(CampaignMachine.FinishLevelUp(s).State.FreeUndo).IsEquivalentTo([3, 3, 3, 3], CollectionOrdering.Matching);       // the undo stays until the next level is entered
    }

    [Test]
    public async Task A_failed_or_left_level_keeps_progress_banks_its_loot_and_carries_wounds()
    {
        var s = In(GameMode.LevelResult, highest: 6, loot: 50, level: 7);
        var next = CampaignMachine.Continue(s, new LevelOutcome(7, false, 20, [1, 0, 2, 3])).State;
        await Assert.That(next.HighestCleared).IsEqualTo(6);
        await Assert.That(next.Loot).IsEqualTo(70);
        await Assert.That(next.Wounds).IsEquivalentTo([1, 0, 2, 3], CollectionOrdering.Matching);
        await Assert.That(next.Level).IsEqualTo(0);
        await Assert.That(CampaignMachine.EnterLevel(next, 7).State.Level).IsEqualTo(7);   // the same level can be tried again
    }

    [Test]
    public async Task A_replayed_level_never_lowers_progress()
    {
        var s = In(GameMode.LevelResult, highest: 8, level: 8);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(8, true, 0, new int[4])).State.HighestCleared).IsEqualTo(8);
    }

    [Test]
    public async Task An_outcome_that_does_not_fit_the_level_is_refused()
    {
        var s = In(GameMode.LevelResult, level: 3);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(4, true, 0, new int[4])).Refusal).IsEqualTo(CampaignRefusal.BadOutcome);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(3, true, 0, new int[3])).Refusal).IsEqualTo(CampaignRefusal.BadOutcome);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(3, true, -1, new int[4])).Refusal).IsEqualTo(CampaignRefusal.BadOutcome);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(3, true, 0, [0, 0, 4, 0])).Refusal).IsEqualTo(CampaignRefusal.BadOutcome);
        await Assert.That(CampaignMachine.Continue(s, new LevelOutcome(4, true, 0, new int[4])).State.Mode).IsEqualTo(GameMode.LevelResult);
    }

    [Test]
    public async Task The_visit_fee_is_paid_on_arrival_and_never_blocks_the_way_home()
    {
        var s = In(GameMode.World, highest: 9, loot: 100);
        await Assert.That(CampaignMachine.VisitFee(9)).IsEqualTo(Money.Of(1.5 * Baseline.Cost(9)));

        var town = CampaignMachine.EnterTown(s, 30);
        await Assert.That(town.State.Loot).IsEqualTo(70);
        await Assert.That(town.State.VisitFeePaid).IsTrue();
        await Assert.That(town.Checkpoint).IsTrue();

        var broke = CampaignMachine.EnterTown(In(GameMode.World, loot: 10), 30);
        await Assert.That(broke.Ok).IsTrue();
        await Assert.That(broke.State.Loot).IsEqualTo(0);

        var back = CampaignMachine.LeaveTown(town.State);
        await Assert.That(back.State.VisitFeePaid).IsTrue();   // paid once between two dungeon runs
        await Assert.That(back.State.Loot).IsEqualTo(70);   // no second charge, no refund

        var again = CampaignMachine.EnterTown(back.State, 30);   // back before the next run: free
        await Assert.That(again.Ok).IsTrue();
        await Assert.That(again.State.Loot).IsEqualTo(70);

        var next = CampaignMachine.EnterLevel(back.State, 10);   // a dungeon run makes the next visit cost again
        await Assert.That(next.Ok).IsTrue();
        await Assert.That(next.State.VisitFeePaid).IsFalse();
        await Assert.That(CampaignMachine.EnterTown(s, -1).Refusal).IsEqualTo(CampaignRefusal.BadOutcome);
    }

    [Test]
    public async Task Town_screens_keep_the_paid_fee_until_the_party_leaves()
    {
        var s = CampaignMachine.EnterTown(In(GameMode.World), 10).State;
        s = CampaignMachine.OpenTownScreen(s, GameMode.Forge).State;
        s = CampaignMachine.CloseTownScreen(s).State;
        await Assert.That(s.VisitFeePaid).IsTrue();
        await Assert.That(s.Loot).IsEqualTo(90);
    }

    [Test]
    public async Task Checkpoints_are_asked_for_on_entering_the_town_and_when_a_level_ends()
    {
        await Assert.That(CampaignMachine.EnterTown(In(GameMode.World), 0).Checkpoint).IsTrue();
        await Assert.That(CampaignMachine.EndLevel(In(GameMode.Dungeon, level: 1)).Checkpoint).IsTrue();
        await Assert.That(CampaignMachine.EndLevel(In(GameMode.Combat, level: 1)).Checkpoint).IsTrue();
        await Assert.That(CampaignMachine.StartFight(In(GameMode.Dungeon, level: 1)).Checkpoint).IsFalse();
        await Assert.That(CampaignMachine.OpenTownScreen(In(GameMode.Town), GameMode.Temple).Checkpoint).IsFalse();
    }

    [Test]
    public async Task The_menu_is_reached_from_the_world_and_the_town_only()
    {
        await Assert.That(CampaignMachine.OpenMenu(In(GameMode.World)).Ok).IsTrue();
        await Assert.That(CampaignMachine.OpenMenu(In(GameMode.Town)).Ok).IsTrue();
        foreach (var m in new[] { GameMode.Dungeon, GameMode.Combat, GameMode.LevelResult, GameMode.Temple, GameMode.PartyHall, GameMode.Forge, GameMode.Stash })
            await Assert.That(CampaignMachine.OpenMenu(In(m, level: 1)).Ok).IsFalse();
    }
}

public class TempleTests
{
    private static CampaignState Temple(decimal loot, params int[] wounds) => new(GameMode.Temple, 9, loot, 0, wounds);

    [Test]
    public async Task Curing_a_hero_takes_all_his_Wounds_and_pays_per_Wound()
    {
        var s = Temple(100, 1, 0, 2, 0);
        var step = CampaignMachine.Cure(s, 2, 18);
        await Assert.That(step.Ok).IsTrue();
        await Assert.That(step.State.Wounds).IsEquivalentTo([1, 0, 0, 0], CollectionOrdering.Matching);
        await Assert.That(step.State.Loot).IsEqualTo(64);
        await Assert.That(step.Checkpoint).IsTrue();
    }

    [Test]
    public async Task Cure_all_costs_the_same_as_curing_each_hero()
    {
        var s = Temple(100, 1, 0, 2, 0);
        var all = CampaignMachine.CureAll(s, 18);
        await Assert.That(all.State.Loot).IsEqualTo(46);
        await Assert.That(all.State.Wounds).IsEquivalentTo(new int[4], CollectionOrdering.Matching);
        var one = CampaignMachine.Cure(CampaignMachine.Cure(s, 0, 18).State, 2, 18).State;
        await Assert.That(one.Loot).IsEqualTo(all.State.Loot);
    }

    [Test]
    public async Task A_cure_the_party_cannot_pay_is_refused_and_changes_nothing()
    {
        var s = Temple(30, 1, 0, 2, 0);
        await Assert.That(CampaignMachine.CureAll(s, 18).Refusal).IsEqualTo(CampaignRefusal.CannotAfford);
        await Assert.That(CampaignMachine.Cure(s, 2, 18).Refusal).IsEqualTo(CampaignRefusal.CannotAfford);
        await Assert.That(CampaignMachine.Cure(s, 0, 18).Ok).IsTrue();            // one Wound is 18
        await Assert.That(CampaignMachine.CureAll(s, 18).State).IsEqualTo(s);
    }

    [Test]
    public async Task Healthy_heroes_unknown_heroes_and_other_screens_are_refused()
    {
        var s = Temple(100, 1, 0);
        await Assert.That(CampaignMachine.Cure(s, 1, 18).Refusal).IsEqualTo(CampaignRefusal.NothingToCure);
        await Assert.That(CampaignMachine.Cure(s, 2, 18).Refusal).IsEqualTo(CampaignRefusal.UnknownHero);
        await Assert.That(CampaignMachine.Cure(s, -1, 18).Refusal).IsEqualTo(CampaignRefusal.UnknownHero);
        await Assert.That(CampaignMachine.CureAll(Temple(100, 0, 0), 18).Refusal).IsEqualTo(CampaignRefusal.NothingToCure);
        foreach (var mode in new[] { GameMode.Town, GameMode.World, GameMode.Forge })
        {
            await Assert.That(CampaignMachine.Cure(s with { Mode = mode }, 0, 18).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
            await Assert.That(CampaignMachine.CureAll(s with { Mode = mode }, 18).Refusal).IsEqualTo(CampaignRefusal.WrongMode);
        }
    }

    [Test]
    public async Task The_price_of_a_Wound_is_half_a_creature_of_the_level()
    {
        await Assert.That(CampaignMachine.CureFee(10)).IsEqualTo(Money.Of(Math.Round(0.5 * Baseline.Cost(10), MidpointRounding.AwayFromZero)));
        await Assert.That(CampaignMachine.CureFee(1) >= 1).IsTrue();
        await Assert.That(CampaignMachine.CureFee(0)).IsEqualTo(CampaignMachine.CureFee(1));
    }

    [Test]
    public async Task Wounds_lower_max_HP_by_a_tenth_of_base_each()
    {
        var cfg = new DungeonConfig(10) { Rules = new RulesConfig() };
        await Assert.That(DungeonRun.MaxHp(cfg, 100, 0)).IsEqualTo(100);
        await Assert.That(DungeonRun.MaxHp(cfg, 100, 1)).IsEqualTo(90);
        await Assert.That(DungeonRun.MaxHp(cfg, 100, 3)).IsEqualTo(70);
    }
}