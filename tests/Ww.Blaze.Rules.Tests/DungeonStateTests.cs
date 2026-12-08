using Ww.Blaze.Content;
using System.Threading.Tasks;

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
    internal static async Task FinishFight(DungeonState s)
    {
        while (s.Phase == DungeonPhase.Fight) await Assert.That(s.ApplyFight(s.Fight!.BotCommand()!).Ok).IsTrue();
    }

    /// <summary>The first fight room on the way from here, walking through any corridors (they hold no fight).</summary>
    internal static string FirstFightDoor(DungeonState s)
    {
        while (true)
        {
            if (s.Map.Neighbours(s.Here).FirstOrDefault(r => r.IsFight) is { } fight) return fight.Id;
            var corridor = s.Map.Neighbours(s.Here).First(r => r.Kind == RoomKind.Corridor && !s.IsVisited(r.Id));
            if (!s.Apply(new MoveToRoom(corridor.Id)).Ok) throw new InvalidOperationException("the corridor could not be walked");
        }
    }

    [Test]
    public async Task A_new_run_starts_on_the_map_in_the_start_room_with_a_full_pool()
    {
        var s = Start(1);
        await Assert.That(s.Phase).IsEqualTo(DungeonPhase.Map);
        await Assert.That(s.Here).IsEqualTo(s.Map.Start.Id);
        await Assert.That(s.Pool).IsEqualTo(20);   // 5 per hero, 4 heroes
        await Assert.That(s.FreeSurges).IsEqualTo(0);
        await Assert.That(s.RoomsCleared).IsEqualTo(0);
        await Assert.That(s.BossDoorOpen).IsFalse();
        foreach (var i in Enumerable.Range(0, s.PartySize)) await Assert.That(s.Hp(i)).IsEqualTo(s.MaxHp(i));
    }

    [Test]
    public async Task Moves_are_refused_to_unknown_and_far_rooms_and_the_boss_is_not_next_to_the_start()
    {
        var s = Start(2);
        await Assert.That(s.Apply(new MoveToRoom("nope")).Refusal).IsEqualTo(DungeonRefusal.UnknownRoom);
        var far = s.Map.Rooms.First(r => r.IsFight && !s.Map.Neighbours(s.Here).Contains(r));
        await Assert.That(s.Apply(new MoveToRoom(far.Id)).Refusal).IsEqualTo(DungeonRefusal.NotNextDoor);
        await Assert.That(s.Apply(new MoveToRoom(s.Map.Boss.Id)).Refusal).IsEqualTo(DungeonRefusal.NotNextDoor);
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

    [Test]
    public async Task Walking_into_a_fight_room_starts_the_fight_through_the_door_it_faces()
    {
        var s = Start(4);
        var room = FirstFightDoor(s);
        var from = s.Here;
        await Assert.That(s.Apply(new MoveToRoom(room)).Ok).IsTrue();
        await Assert.That(s.Phase).IsEqualTo(DungeonPhase.Fight);
        await Assert.That(s.Fight).IsNotNull();
        await Assert.That(s.Fight!.Entry).IsEqualTo(s.Map.DoorTowards(room, from));
        await Assert.That(s.Apply(new MoveToRoom(from)).Refusal).IsEqualTo(DungeonRefusal.WrongPhase);
        await Assert.That(s.Apply(new SpendSurge()).Refusal).IsEqualTo(DungeonRefusal.WrongPhase);
        await Assert.That(s.Apply(new LeaveLevel()).Refusal).IsEqualTo(DungeonRefusal.WrongPhase);
    }

    [Test]
    public async Task A_won_fight_clears_the_room_pays_the_loot_and_gives_one_free_surge()
    {
        for (long seed = 10; seed < 40; seed++)
        {
            var s = Start(seed);
            var room = FirstFightDoor(s);
            s.Apply(new MoveToRoom(room));
            await FinishFight(s);
            if (s.Phase != DungeonPhase.Map) continue;   // lost the first room: try another seed
            await Assert.That(s.IsCleared(room)).IsTrue();
            await Assert.That(s.RoomsCleared).IsEqualTo(1);
            await Assert.That(s.Loot).IsEqualTo(s.Map.Room(room).Content!.Cost);
            await Assert.That(s.FreeSurges).IsEqualTo(1);
            await Assert.That(s.LootAtStake).IsEqualTo(s.Loot / 2);
            // walking back to a cleared room or the start costs nothing and keeps the free surge
            await Assert.That(s.Apply(new MoveToRoom(s.Map.Start.Id)).Ok).IsTrue();
            await Assert.That(s.Phase).IsEqualTo(DungeonPhase.Map);
            await Assert.That(s.FreeSurges).IsEqualTo(1);
            return;
        }
        Assert.Fail("no seed won its first room");
    }

    [Test]
    public async Task Surge_heals_a_quarter_of_max_hp_free_one_first_and_refuses_a_full_hero()
    {
        for (long seed = 100; seed < 200; seed++)
        {
            var s = Start(seed);
            s.Apply(new MoveToRoom(FirstFightDoor(s)));
            await FinishFight(s);
            if (s.Phase != DungeonPhase.Map || s.LowestHero() is not { } hero) continue;
            int before = s.Hp(hero), pool = s.Pool;
            await Assert.That(s.Apply(new SpendSurge(hero)).Ok).IsTrue();
            await Assert.That(s.Hp(hero)).IsEqualTo(Math.Min(s.MaxHp(hero), before + (int)Math.Ceiling(0.25 * s.MaxHp(hero))));
            await Assert.That(s.FreeSurges).IsEqualTo(0);   // the free one was used first
            await Assert.That(s.Pool).IsEqualTo(pool);
            var full = Enumerable.Range(0, s.PartySize).Where(i => s.Hp(i) == s.MaxHp(i) && i != hero).ToList();
            if (full.Count > 0) await Assert.That(s.Apply(new SpendSurge(full[0])).Refusal).IsEqualTo(DungeonRefusal.FullHp);
            await Assert.That(s.Apply(new SpendSurge(9)).Refusal).IsEqualTo(DungeonRefusal.UnknownHero);
            if (s.Hp(hero) < s.MaxHp(hero))
            {
                await Assert.That(s.Apply(new SpendSurge(hero)).Ok).IsTrue();
                await Assert.That(s.Pool).IsEqualTo(pool - 1);   // now the pool pays
            }
            return;
        }
        Assert.Fail("no seed left a hurt hero");
    }

    [Test]
    public async Task Leaving_the_level_ends_it_and_keeps_half_the_loot()
    {
        for (long seed = 200; seed < 260; seed++)
        {
            var s = Start(seed);
            s.Apply(new MoveToRoom(FirstFightDoor(s)));
            await FinishFight(s);
            if (s.Phase != DungeonPhase.Map) continue;
            decimal loot = s.Loot;
            await Assert.That(s.Apply(new LeaveLevel()).Ok).IsTrue();
            await Assert.That(s.Phase).IsEqualTo(DungeonPhase.Over);
            await Assert.That(s.Result.End).IsEqualTo(EndState.Left);
            await Assert.That(s.KeptLoot).IsEqualTo(loot / 2);
            await Assert.That(s.Essence).IsEqualTo(loot / 4);                                       // a creature gives its cost divided by 4 (powers-and-runes.md 5.1)
            await Assert.That(s.KeptEssence).IsEqualTo(Math.Round(loot / 8, MidpointRounding.AwayFromZero));   // and the loot's keep rule applies
            await Assert.That(s.Apply(new MoveToRoom(s.Map.Start.Id)).Refusal).IsEqualTo(DungeonRefusal.WrongPhase);
            return;
        }
        Assert.Fail("no seed won its first room");
    }

    [Test]
    public async Task A_final_boss_pays_five_times_and_a_level_boss_three_times()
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
                decimal rooms = s.Map.FightRooms.Where(r => s.IsCleared(r.Id)).Sum(r => Money.Of(r.Content!.Cost));
                await Assert.That(res.Reward - rooms).IsEqualTo(Money.Of(s.Map.Boss.Content!.Cost * (finalBoss ? 5.0 : 3.0)));
                seen = true;
            }
            await Assert.That(seen).IsTrue();
        }
    }

}