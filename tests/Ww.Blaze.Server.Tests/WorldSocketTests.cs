using System.IO;
using Ww.Blaze.Protocol;
using static Ww.Blaze.Server.Tests.ServerTests;
using System.Threading.Tasks;

namespace Ww.Blaze.Server.Tests;

/// <summary>M4.2: the world map over the socket: the campaign starts on it, only the next level opens, a level leads back to it, and a reconnect finds it.</summary>
public sealed class WorldSocketTests
{
    private static async Task<(Client C, WorldSnapshot World)> Open(Running s, string token, int cleared = 5, double loot = 100, string preset = "solo")
    {
        var c = await Client.Open(s);
        await c.Hello(token);
        await Assert.That((await c.Expect<Welcome>()).Mode).IsEqualTo("menu");
        long start = await c.Send(q => new StartSandboxCampaign(q, preset, cleared, loot));
        var world = await c.Expect<WorldSnapshot>();
        await Assert.That(world.ReplyTo).IsEqualTo(start);
        return (c, world);
    }

    [Test]
    public async Task The_campaign_starts_on_the_world_map_with_five_dungeons_and_the_next_level_open()
    {
        await using var s = await Start();
        var (c, w) = await Open(s, await s.RegisterAsync());
        await using var _ = c;

        await Assert.That(w.HighestCleared).IsEqualTo(5);
        await Assert.That(w.NextLevel).IsEqualTo(6);
        await Assert.That(w.Finished).IsFalse();
        await Assert.That(w.Loot).IsEqualTo(100);
        await Assert.That(w.Dungeons.Select(d => d.Id)).IsEquivalentTo(["mossgrave", "foundry", "glasswood", "veilspire", "emberheart"], CollectionOrdering.Matching);
        await Assert.That(w.Dungeons.Select(d => d.State)).IsEquivalentTo(["current", "locked", "locked", "locked", "locked"], CollectionOrdering.Matching);
        await Assert.That(w.Dungeons[0].Cleared).IsEqualTo(0);
        await Assert.That(w.Rooms).IsEqualTo(10);
        await Assert.That(w.BossDoorNeeded).IsEqualTo(6);
        await Assert.That(w.PoolOnEntry).IsEqualTo(5);          // 5 per hero, one hero
        await Assert.That(w.VisitFee > 0).IsTrue();
        await Assert.That(w.NextIsFinalBoss).IsFalse();
        foreach (var h in w.Heroes) await Assert.That(h.Wounds).IsEqualTo(0);
    }

    [Test]
    public async Task Only_the_next_level_can_be_entered_and_leaving_it_brings_the_party_back_with_half_the_loot()
    {
        await using var s = await Start();
        var (c, w) = await Open(s, await s.RegisterAsync());
        await using var _ = c;

        long wrong = await c.Send(q => new EnterLevelCmd(q, 8));
        var refused = await c.Expect<CommandResult>();
        await Assert.That(refused.ReplyTo).IsEqualTo(wrong);
        await Assert.That(refused.Ok).IsFalse();
        await Assert.That(refused.Refusal).IsEqualTo("LevelNotAvailable");

        await c.Send(q => new EnterLevelCmd(q, 6));
        await Assert.That((await c.Expect<CommandResult>()).Ok).IsTrue();
        var map = await c.Expect<DungeonSnapshot>();
        await Assert.That(map.Level).IsEqualTo(6);
        await Assert.That(map.Phase).IsEqualTo("map");

        // the world commands are not accepted in a level
        await c.Send(q => new EnterLevelCmd(q, 6));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo(Refusals.WrongMode);

        await c.Send(q => new LeaveLevelCmd(q));
        await Assert.That((await c.Expect<CommandResult>()).Ok).IsTrue();
        var over = await c.Expect<DungeonSnapshot>();
        await Assert.That(over.Phase).IsEqualTo("result");
        await Assert.That(over.Result!.End).IsEqualTo("Left");

        await c.Send(q => new ContinueCmd(q));
        await Assert.That((await c.Expect<CommandResult>()).Ok).IsTrue();
        var back = await c.Expect<WorldSnapshot>();
        await Assert.That(back.HighestCleared).IsEqualTo(5);                       // a level that was left is not cleared
        await Assert.That(back.NextLevel).IsEqualTo(6);
        await Assert.That(back.Loot).IsEqualTo(100 + over.Result.KeptLoot);
    }

    [Test]
    public async Task A_reconnect_finds_the_party_on_the_world_map_and_a_restart_too()
    {
        string file = Path.Combine(Path.GetTempPath(), $"blaze-world-{Guid.NewGuid():N}.db");
        string token;
        try
        {
            await using (var s = await Start(saveFile: file))
            {
                token = await s.RegisterAsync();
                var (c, _) = await Open(s, token, cleared: 9, loot: 50);
                await c.DisposeAsync();

                var again = await Client.Open(s);
                await again.Hello(token);
                await Assert.That((await again.Expect<Welcome>()).Mode).IsEqualTo("world");
                var w = await again.Expect<WorldSnapshot>();
                await Assert.That(w.Dungeons.Select(d => d.State)).IsEquivalentTo(["current", "locked", "locked", "locked", "locked"], CollectionOrdering.Matching);
                await Assert.That(w.Dungeons[0].Cleared).IsEqualTo(4);
                await again.DisposeAsync();
            }

            await using (var s = await Start(saveFile: file))
            {
                var c = await Client.Open(s);
                await using var _ = c;
                await c.Hello(token);
                await Assert.That((await c.Expect<Welcome>()).Mode).IsEqualTo("world");
                var w = await c.Expect<WorldSnapshot>();
                await Assert.That(w.HighestCleared).IsEqualTo(9);
                await Assert.That(w.NextLevel).IsEqualTo(10);
                await Assert.That(w.NextIsFinalBoss).IsTrue();           // level 10 ends the first dungeon
                await Assert.That(w.Loot).IsEqualTo(50);
            }
        }
        finally { try { File.Delete(file); } catch (IOException) { } }
    }

    [Test]
    public async Task The_campaign_command_exists_only_in_development()
    {
        await using var s = await Start(development: false);
        var c = await Client.Open(s);
        await using var _ = c;
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "solo"));
        await Assert.That((await c.Expect<Refused>()).Reason).IsEqualTo("NotAvailable");
    }
}

/// <summary>M4.3: the town and the temple over the socket.</summary>
public sealed class TownSocketTests
{
    private static async Task<(Client C, WorldSnapshot World)> Open(Running s, double loot, int[] wounds, string preset = "duo", string? token = null)
    {
        var c = await Client.Open(s);
        await c.Hello(token ?? await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, preset, 9, loot, wounds));
        return (c, await c.Expect<WorldSnapshot>());
    }

    [Test]
    public async Task The_visit_fee_is_paid_on_arrival_and_leaving_goes_back_to_the_world_map()
    {
        await using var s = await Start();
        var (c, w) = await Open(s, 500, [1, 0]);
        await using var _ = c;

        await c.Send(q => new GoToTownCmd(q));
        await Assert.That((await c.Expect<CommandResult>()).Ok).IsTrue();
        var town = await c.Expect<TownSnapshot>();
        await Assert.That(town.Screen).IsEqualTo("town");
        await Assert.That(town.VisitFee).IsEqualTo(w.VisitFee);
        await Assert.That(town.FeePaid).IsEqualTo(town.VisitFee);
        await Assert.That(town.Loot).IsEqualTo(500 - town.VisitFee);
        await Assert.That(town.PartyWounds).IsEqualTo(1);

        await c.Send(q => new LeaveTownCmd(q));
        await Assert.That((await c.Expect<CommandResult>()).Ok).IsTrue();
        var back = await c.Expect<WorldSnapshot>();
        await Assert.That(back.Loot).IsEqualTo(town.Loot);                      // no second fee, no refund
        await Assert.That(back.Heroes.Sum(h => h.Wounds)).IsEqualTo(1);
    }

    [Test]
    public async Task Curing_in_the_temple_takes_the_Wounds_pays_the_price_and_raises_max_HP()
    {
        await using var s = await Start();
        var (c, _) = await Open(s, 1000, [2, 1]);
        await using var _ = c;

        await c.Send(q => new GoToTownCmd(q));
        await c.Expect<CommandResult>();
        var town = await c.Expect<TownSnapshot>();

        await c.Send(q => new OpenTownScreenCmd(q, "temple"));
        await Assert.That((await c.Expect<CommandResult>()).Ok).IsTrue();
        var temple = await c.Expect<TownSnapshot>();
        await Assert.That(temple.Screen).IsEqualTo("temple");
        await Assert.That(temple.PartyWounds).IsEqualTo(3);
        await Assert.That(temple.CureAllCost).IsEqualTo(3 * temple.CurePrice);
        await Assert.That(temple.Heroes[0].CureCost).IsEqualTo(2 * temple.CurePrice);
        await Assert.That(temple.Heroes[0].MaxHp < temple.Heroes[0].CuredMaxHp).IsTrue();
        await Assert.That(temple.WoundPercent).IsEqualTo(10);

        await c.Send(q => new CureCmd(q, 0));
        await Assert.That((await c.Expect<CommandResult>()).Ok).IsTrue();
        var one = await c.Expect<TownSnapshot>();
        await Assert.That(one.Heroes[0].Wounds).IsEqualTo(0);
        await Assert.That(one.Heroes[0].MaxHp).IsEqualTo(one.Heroes[0].CuredMaxHp);
        await Assert.That(one.Loot).IsEqualTo(temple.Loot - 2 * temple.CurePrice);

        await c.Send(q => new CureCmd(q, 0));
        await Assert.That((await c.Expect<CommandResult>()).Refusal).IsEqualTo("NothingToCure");

        await c.Send(q => new CureCmd(q));
        await Assert.That((await c.Expect<CommandResult>()).Ok).IsTrue();
        await Assert.That((await c.Expect<TownSnapshot>()).PartyWounds).IsEqualTo(0);
    }

    [Test]
    public async Task A_cure_the_party_cannot_pay_is_refused_and_unbuilt_screens_say_so()
    {
        await using var s = await Start();
        var (c, _) = await Open(s, 0, [3, 3]);
        await using var _ = c;

        await c.Send(q => new GoToTownCmd(q));
        await c.Expect<CommandResult>();
        await c.Expect<TownSnapshot>();
        await c.Send(q => new CureCmd(q));
        await Assert.That((await c.Expect<CommandResult>()).Refusal).IsEqualTo("WrongMode");   // cures are done in the temple only

        await c.Send(q => new OpenTownScreenCmd(q, "market"));
        await Assert.That((await c.Expect<CommandResult>()).Refusal).IsEqualTo("UnknownScreen");

        await c.Send(q => new OpenTownScreenCmd(q, "temple"));
        await c.Expect<CommandResult>();
        await c.Expect<TownSnapshot>();
        await c.Send(q => new CureCmd(q));
        await Assert.That((await c.Expect<CommandResult>()).Refusal).IsEqualTo("CannotAfford");
    }

    [Test]
    public async Task A_party_standing_in_the_temple_is_found_there_after_a_reconnect()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        var (c, _) = await Open(s, 500, [1, 0], token: token);
        await c.Send(q => new GoToTownCmd(q));
        await c.Expect<CommandResult>();
        await c.Expect<TownSnapshot>();
        await c.Send(q => new OpenTownScreenCmd(q, "temple"));
        await c.Expect<CommandResult>();
        await c.Expect<TownSnapshot>();
        await c.DisposeAsync();

        var again = await Client.Open(s);
        await using var _ = again;
        await again.Hello(token);
        await Assert.That((await again.Expect<Welcome>()).Mode).IsEqualTo("temple");
        await Assert.That((await again.Expect<TownSnapshot>()).Screen).IsEqualTo("temple");
    }

    [Test]
    public async Task Town_commands_are_refused_on_the_wrong_screen()
    {
        await using var s = await Start();
        var (c, _) = await Open(s, 100, [0, 0]);
        await using var _ = c;
        await c.Send(q => new LeaveTownCmd(q));
        await Assert.That((await c.Expect<CommandResult>()).Refusal).IsEqualTo("WrongMode");
        await c.Send(q => new OpenTownScreenCmd(q, "temple"));
        await Assert.That((await c.Expect<CommandResult>()).Refusal).IsEqualTo("WrongMode");
    }
}