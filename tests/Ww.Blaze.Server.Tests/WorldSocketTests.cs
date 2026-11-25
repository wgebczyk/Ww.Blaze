using Ww.Blaze.Protocol;
using Xunit;
using static Ww.Blaze.Server.Tests.ServerTests;

namespace Ww.Blaze.Server.Tests;

/// <summary>M4.2: the world map over the socket: the campaign starts on it, only the next level opens, a level leads back to it, and a reconnect finds it.</summary>
public sealed class WorldSocketTests
{
    private static async Task<(Client C, WorldSnapshot World)> Open(Running s, string token, int cleared = 5, double loot = 100, string preset = "solo")
    {
        var c = await Client.Open(s);
        await c.Hello(token);
        Assert.Equal("menu", (await c.Expect<Welcome>()).Mode);
        long start = await c.Send(q => new StartSandboxCampaign(q, preset, cleared, loot));
        var world = await c.Expect<WorldSnapshot>();
        Assert.Equal(start, world.ReplyTo);
        return (c, world);
    }

    [Fact]
    public async Task The_campaign_starts_on_the_world_map_with_five_dungeons_and_the_next_level_open()
    {
        await using var s = await Start();
        var (c, w) = await Open(s, await s.RegisterAsync());
        await using var _ = c;

        Assert.Equal(5, w.HighestCleared);
        Assert.Equal(6, w.NextLevel);
        Assert.False(w.Finished);
        Assert.Equal(100, w.Loot);
        Assert.Equal(["mossgrave", "foundry", "glasswood", "veilspire", "emberheart"], w.Dungeons.Select(d => d.Id));
        Assert.Equal(["current", "locked", "locked", "locked", "locked"], w.Dungeons.Select(d => d.State));
        Assert.Equal(0, w.Dungeons[0].Cleared);
        Assert.Equal(10, w.Rooms);
        Assert.Equal(6, w.BossDoorNeeded);
        Assert.Equal(5, w.PoolOnEntry);          // 5 per hero, one hero
        Assert.True(w.VisitFee > 0);
        Assert.False(w.NextIsFinalBoss);
        Assert.All(w.Heroes, h => Assert.Equal(0, h.Wounds));
    }

    [Fact]
    public async Task Only_the_next_level_can_be_entered_and_leaving_it_brings_the_party_back_with_half_the_loot()
    {
        await using var s = await Start();
        var (c, w) = await Open(s, await s.RegisterAsync());
        await using var _ = c;

        long wrong = await c.Send(q => new EnterLevelCmd(q, 8));
        var refused = await c.Expect<CommandResult>();
        Assert.Equal(wrong, refused.ReplyTo);
        Assert.False(refused.Ok);
        Assert.Equal("LevelNotAvailable", refused.Refusal);

        await c.Send(q => new EnterLevelCmd(q, 6));
        Assert.True((await c.Expect<CommandResult>()).Ok);
        var map = await c.Expect<DungeonSnapshot>();
        Assert.Equal(6, map.Level);
        Assert.Equal("map", map.Phase);

        // the world commands are not accepted in a level
        await c.Send(q => new EnterLevelCmd(q, 6));
        Assert.Equal("WrongMode", (await c.Until<Refused>()).Reason);

        await c.Send(q => new LeaveLevelCmd(q));
        Assert.True((await c.Expect<CommandResult>()).Ok);
        var over = await c.Expect<DungeonSnapshot>();
        Assert.Equal("result", over.Phase);
        Assert.Equal("Left", over.Result!.End);

        await c.Send(q => new ContinueCmd(q));
        Assert.True((await c.Expect<CommandResult>()).Ok);
        var back = await c.Expect<WorldSnapshot>();
        Assert.Equal(5, back.HighestCleared);                       // a level that was left is not cleared
        Assert.Equal(6, back.NextLevel);
        Assert.Equal(100 + over.Result.KeptLoot, back.Loot);
    }

    [Fact]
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
                Assert.Equal("world", (await again.Expect<Welcome>()).Mode);
                var w = await again.Expect<WorldSnapshot>();
                Assert.Equal(["current", "locked", "locked", "locked", "locked"], w.Dungeons.Select(d => d.State));
                Assert.Equal(4, w.Dungeons[0].Cleared);
                await again.DisposeAsync();
            }

            await using (var s = await Start(saveFile: file))
            {
                var c = await Client.Open(s);
                await using var _ = c;
                await c.Hello(token);
                Assert.Equal("world", (await c.Expect<Welcome>()).Mode);
                var w = await c.Expect<WorldSnapshot>();
                Assert.Equal(9, w.HighestCleared);
                Assert.Equal(10, w.NextLevel);
                Assert.True(w.NextIsFinalBoss);           // level 10 ends the first dungeon
                Assert.Equal(50, w.Loot);
            }
        }
        finally { try { File.Delete(file); } catch (IOException) { } }
    }

    [Fact]
    public async Task The_campaign_command_exists_only_in_development()
    {
        await using var s = await Start(development: false);
        var c = await Client.Open(s);
        await using var _ = c;
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "solo"));
        Assert.Equal("NotAvailable", (await c.Expect<Refused>()).Reason);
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

    [Fact]
    public async Task The_visit_fee_is_paid_on_arrival_and_leaving_goes_back_to_the_world_map()
    {
        await using var s = await Start();
        var (c, w) = await Open(s, 500, [1, 0]);
        await using var _ = c;

        await c.Send(q => new GoToTownCmd(q));
        Assert.True((await c.Expect<CommandResult>()).Ok);
        var town = await c.Expect<TownSnapshot>();
        Assert.Equal("town", town.Screen);
        Assert.Equal(w.VisitFee, town.VisitFee);
        Assert.Equal(town.VisitFee, town.FeePaid);
        Assert.Equal(500 - town.VisitFee, town.Loot);
        Assert.Equal(1, town.PartyWounds);

        await c.Send(q => new LeaveTownCmd(q));
        Assert.True((await c.Expect<CommandResult>()).Ok);
        var back = await c.Expect<WorldSnapshot>();
        Assert.Equal(town.Loot, back.Loot);                      // no second fee, no refund
        Assert.Equal(1, back.Heroes.Sum(h => h.Wounds));
    }

    [Fact]
    public async Task Curing_in_the_temple_takes_the_Wounds_pays_the_price_and_raises_max_HP()
    {
        await using var s = await Start();
        var (c, _) = await Open(s, 1000, [2, 1]);
        await using var _ = c;

        await c.Send(q => new GoToTownCmd(q));
        await c.Expect<CommandResult>();
        var town = await c.Expect<TownSnapshot>();

        await c.Send(q => new OpenTownScreenCmd(q, "temple"));
        Assert.True((await c.Expect<CommandResult>()).Ok);
        var temple = await c.Expect<TownSnapshot>();
        Assert.Equal("temple", temple.Screen);
        Assert.Equal(3, temple.PartyWounds);
        Assert.Equal(3 * temple.CurePrice, temple.CureAllCost);
        Assert.Equal(2 * temple.CurePrice, temple.Heroes[0].CureCost);
        Assert.True(temple.Heroes[0].MaxHp < temple.Heroes[0].CuredMaxHp);
        Assert.Equal(10, temple.WoundPercent);

        await c.Send(q => new CureCmd(q, 0));
        Assert.True((await c.Expect<CommandResult>()).Ok);
        var one = await c.Expect<TownSnapshot>();
        Assert.Equal(0, one.Heroes[0].Wounds);
        Assert.Equal(one.Heroes[0].CuredMaxHp, one.Heroes[0].MaxHp);
        Assert.Equal(temple.Loot - 2 * temple.CurePrice, one.Loot);

        await c.Send(q => new CureCmd(q, 0));
        Assert.Equal("NothingToCure", (await c.Expect<CommandResult>()).Refusal);

        await c.Send(q => new CureCmd(q));
        Assert.True((await c.Expect<CommandResult>()).Ok);
        Assert.Equal(0, (await c.Expect<TownSnapshot>()).PartyWounds);
    }

    [Fact]
    public async Task A_cure_the_party_cannot_pay_is_refused_and_unbuilt_screens_say_so()
    {
        await using var s = await Start();
        var (c, _) = await Open(s, 0, [3, 3]);
        await using var _ = c;

        await c.Send(q => new GoToTownCmd(q));
        await c.Expect<CommandResult>();
        await c.Expect<TownSnapshot>();
        await c.Send(q => new CureCmd(q));
        Assert.Equal("WrongMode", (await c.Expect<CommandResult>()).Refusal);   // cures are done in the temple only

        await c.Send(q => new OpenTownScreenCmd(q, "market"));
        Assert.Equal("UnknownScreen", (await c.Expect<CommandResult>()).Refusal);

        await c.Send(q => new OpenTownScreenCmd(q, "temple"));
        await c.Expect<CommandResult>();
        await c.Expect<TownSnapshot>();
        await c.Send(q => new CureCmd(q));
        Assert.Equal("CannotAfford", (await c.Expect<CommandResult>()).Refusal);
    }

    [Fact]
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
        Assert.Equal("temple", (await again.Expect<Welcome>()).Mode);
        Assert.Equal("temple", (await again.Expect<TownSnapshot>()).Screen);
    }

    [Fact]
    public async Task Town_commands_are_refused_on_the_wrong_screen()
    {
        await using var s = await Start();
        var (c, _) = await Open(s, 100, [0, 0]);
        await using var _ = c;
        await c.Send(q => new LeaveTownCmd(q));
        Assert.Equal("WrongMode", (await c.Expect<CommandResult>()).Refusal);
        await c.Send(q => new OpenTownScreenCmd(q, "temple"));
        Assert.Equal("WrongMode", (await c.Expect<CommandResult>()).Refusal);
    }
}
