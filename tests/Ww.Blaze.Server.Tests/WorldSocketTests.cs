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
