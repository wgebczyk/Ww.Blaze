using Ww.Blaze.Content;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

public class DungeonStateTests
{
    internal static readonly string[] Classes = ["fighter", "mage", "rogue", "fighter"];

    internal static (CreatureDefinition[] Party, DungeonConfig Cfg) Setup(int level = 10, int rooms = 10)
    {
        var rules = new RulesConfig();
        var party = DungeonFactory.Party(rules, level, Classes, Distribution.Balanced).Select(b => b.Definition).ToArray();
        return (party, new DungeonConfig(level, rooms) { Rules = rules });
    }

    internal static DungeonState Start(long seed, int level = 10, int rooms = 10)
    {
        var (party, cfg) = Setup(level, rooms);
        return DungeonState.Start(party, cfg, seed);
    }

    /// <summary>Plays the running fight to its end with the hero bot.</summary>
    internal static void FinishFight(DungeonState s)
    {
        while (s.Phase == DungeonPhase.Fight) Assert.True(s.ApplyFight(s.Fight!.BotCommand()!).Ok);
    }

    /// <summary>The first fight room on the way from here, walking through any corridors (they hold no fight).</summary>
    internal static string FirstFightDoor(DungeonState s)
    {
        while (true)
        {
            if (s.Map.Neighbours(s.Here).FirstOrDefault(r => r.IsFight) is { } fight) return fight.Id;
            var corridor = s.Map.Neighbours(s.Here).First(r => r.Kind == RoomKind.Corridor && !s.IsVisited(r.Id));
            Assert.True(s.Apply(new MoveToRoom(corridor.Id)).Ok);
        }
    }

    [Fact]
    public void A_new_run_starts_on_the_map_in_the_start_room_with_a_full_pool()
    {
        var s = Start(1);
        Assert.Equal(DungeonPhase.Map, s.Phase);
        Assert.Equal(s.Map.Start.Id, s.Here);
        Assert.Equal(20, s.Pool);   // 5 per hero, 4 heroes
        Assert.Equal(0, s.FreeSurges);
        Assert.Equal(0, s.RoomsCleared);
        Assert.False(s.BossDoorOpen);
        Assert.All(Enumerable.Range(0, s.PartySize), i => Assert.Equal(s.MaxHp(i), s.Hp(i)));
    }

    [Fact]
    public void Moves_are_refused_to_unknown_and_far_rooms_and_the_boss_is_not_next_to_the_start()
    {
        var s = Start(2);
        Assert.Equal(DungeonRefusal.UnknownRoom, s.Apply(new MoveToRoom("nope")).Refusal);
        var far = s.Map.Rooms.First(r => r.IsFight && !s.Map.Neighbours(s.Here).Contains(r));
        Assert.Equal(DungeonRefusal.NotNextDoor, s.Apply(new MoveToRoom(far.Id)).Refusal);
        Assert.Equal(DungeonRefusal.NotNextDoor, s.Apply(new MoveToRoom(s.Map.Boss.Id)).Refusal);
    }

    internal static string StepToBoss(DungeonState s)
    {
        var first = new Dictionary<string, string> { [s.Here] = "" };
        var queue = new Queue<string>([s.Here]);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            foreach (var n in s.Map.Neighbours(id))
            {
                if (first.ContainsKey(n.Id)) continue;
                first[n.Id] = id == s.Here ? n.Id : first[id];
                if (n.Kind == RoomKind.Boss) return first[n.Id];
                queue.Enqueue(n.Id);
            }
        }
        throw new InvalidOperationException("No way to the boss.");
    }

    [Fact]
    public void Walking_into_a_fight_room_starts_the_fight_through_the_door_it_faces()
    {
        var s = Start(4);
        var room = FirstFightDoor(s);
        var from = s.Here;
        Assert.True(s.Apply(new MoveToRoom(room)).Ok);
        Assert.Equal(DungeonPhase.Fight, s.Phase);
        Assert.NotNull(s.Fight);
        Assert.Equal(s.Map.DoorTowards(room, from), s.Fight!.Entry);
        Assert.Equal(DungeonRefusal.WrongPhase, s.Apply(new MoveToRoom(from)).Refusal);
        Assert.Equal(DungeonRefusal.WrongPhase, s.Apply(new SpendSurge()).Refusal);
        Assert.Equal(DungeonRefusal.WrongPhase, s.Apply(new LeaveLevel()).Refusal);
    }

    [Fact]
    public void A_won_fight_clears_the_room_pays_the_loot_and_gives_one_free_surge()
    {
        for (long seed = 10; seed < 40; seed++)
        {
            var s = Start(seed);
            var room = FirstFightDoor(s);
            s.Apply(new MoveToRoom(room));
            FinishFight(s);
            if (s.Phase != DungeonPhase.Map) continue;   // lost the first room: try another seed
            Assert.True(s.IsCleared(room));
            Assert.Equal(1, s.RoomsCleared);
            Assert.Equal(s.Map.Room(room).Content!.Cost, s.Loot);
            Assert.Equal(1, s.FreeSurges);
            Assert.Equal(s.Loot / 2, s.LootAtStake);
            // walking back to a cleared room or the start costs nothing and keeps the free surge
            Assert.True(s.Apply(new MoveToRoom(s.Map.Start.Id)).Ok);
            Assert.Equal(DungeonPhase.Map, s.Phase);
            Assert.Equal(1, s.FreeSurges);
            return;
        }
        Assert.Fail("no seed won its first room");
    }

    [Fact]
    public void Surge_heals_a_quarter_of_max_hp_free_one_first_and_refuses_a_full_hero()
    {
        for (long seed = 100; seed < 200; seed++)
        {
            var s = Start(seed);
            s.Apply(new MoveToRoom(FirstFightDoor(s)));
            FinishFight(s);
            if (s.Phase != DungeonPhase.Map || s.LowestHero() is not { } hero) continue;
            int before = s.Hp(hero), pool = s.Pool;
            Assert.True(s.Apply(new SpendSurge(hero)).Ok);
            Assert.Equal(Math.Min(s.MaxHp(hero), before + (int)Math.Ceiling(0.25 * s.MaxHp(hero))), s.Hp(hero));
            Assert.Equal(0, s.FreeSurges);   // the free one was used first
            Assert.Equal(pool, s.Pool);
            var full = Enumerable.Range(0, s.PartySize).Where(i => s.Hp(i) == s.MaxHp(i) && i != hero).ToList();
            if (full.Count > 0) Assert.Equal(DungeonRefusal.FullHp, s.Apply(new SpendSurge(full[0])).Refusal);
            Assert.Equal(DungeonRefusal.UnknownHero, s.Apply(new SpendSurge(9)).Refusal);
            if (s.Hp(hero) < s.MaxHp(hero))
            {
                Assert.True(s.Apply(new SpendSurge(hero)).Ok);
                Assert.Equal(pool - 1, s.Pool);   // now the pool pays
            }
            return;
        }
        Assert.Fail("no seed left a hurt hero");
    }

    [Fact]
    public void Leaving_the_level_ends_it_and_keeps_half_the_loot()
    {
        for (long seed = 200; seed < 260; seed++)
        {
            var s = Start(seed);
            s.Apply(new MoveToRoom(FirstFightDoor(s)));
            FinishFight(s);
            if (s.Phase != DungeonPhase.Map) continue;
            double loot = s.Loot;
            Assert.True(s.Apply(new LeaveLevel()).Ok);
            Assert.Equal(DungeonPhase.Over, s.Phase);
            Assert.Equal(EndState.Left, s.Result.End);
            Assert.Equal(loot / 2, s.KeptLoot);
            Assert.Equal(loot / 4, s.Essence, 6);                                       // a creature gives its cost divided by 4 (powers-and-runes.md 5.1)
            Assert.Equal(Math.Round(loot / 8, MidpointRounding.AwayFromZero), s.KeptEssence);   // and the loot's keep rule applies
            Assert.Equal(DungeonRefusal.WrongPhase, s.Apply(new MoveToRoom(s.Map.Start.Id)).Refusal);
            return;
        }
        Assert.Fail("no seed won its first room");
    }

    [Fact]
    public void A_final_boss_pays_five_times_and_a_level_boss_three_times()
    {
        var (party, cfg) = Setup();
        foreach (var finalBoss in new[] { false, true })
        {
            var c = cfg with { FinalBoss = finalBoss };
            bool seen = false;
            for (long seed = 0; seed < 60 && !seen; seed++)
            {
                var s = DungeonState.Start(party, c, seed);
                var res = DungeonBot.Play(s, new DungeonPolicy("rush", 6));
                if (res.End != EndState.Completed) continue;
                double rooms = s.Map.FightRooms.Where(r => s.IsCleared(r.Id)).Sum(r => r.Content!.Cost);
                Assert.Equal(s.Map.Boss.Content!.Cost * (finalBoss ? 5.0 : 3.0), res.Reward - rooms, 6);
                seen = true;
            }
            Assert.True(seen);
        }
    }

}
