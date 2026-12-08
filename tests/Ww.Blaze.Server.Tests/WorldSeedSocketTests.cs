using System.Text.Json;
using Ww.Blaze.Protocol;
using static Ww.Blaze.Server.Tests.ServerTests;

namespace Ww.Blaze.Server.Tests;

/// <summary>A4: a world has a seed and every level's seed comes from it, so a campaign plays the same from its seed and its commands; a level entered again is new.</summary>
public sealed class WorldSeedSocketTests
{
    /// <summary>A sandbox campaign past the prologue, then the world seed put in the store and picked up by a new connection (on the world map).</summary>
    private static async Task<Client> World(Running s, MemorySaveStore store, long seed)
    {
        string token = store.Register();
        await using (var first = await Client.Open(s))
        {
            await first.Hello(token);
            await first.Expect<Welcome>();
            await first.Send(q => new StartSandboxCampaign(q, "solo", 5, 100));
            await first.Expect<WorldSnapshot>();
        }
        string player = store.PlayerOf(token)!;
        var save = store.LoadWorld(player)!;
        await Assert.That(save.Campaign!.Seed).IsNotEqualTo(0L);   // a new world gets its seed when it is first saved
        store.SaveWorld(player, save with { Campaign = save.Campaign with { Seed = seed } });

        var c = await Client.Open(s);
        await c.Hello(token);
        await c.Expect<Welcome>();
        await c.Expect<WorldSnapshot>();
        return c;
    }

    private static async Task<string> Enter(Client c, int level)
    {
        await c.Send(q => new EnterLevelCmd(q, level));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        return JsonSerializer.Serialize((await c.Until<DungeonSnapshot>()).Map);
    }

    [Test]
    public async Task Two_worlds_with_one_seed_get_the_same_level_and_entering_it_again_gives_a_new_one()
    {
        var store = new MemorySaveStore();
        await using var s = await Start(store: store);
        await using var a = await World(s, store, 4242);
        await using var b = await World(s, store, 4242);

        string first = await Enter(a, 6);
        await Assert.That(await Enter(b, 6)).IsEqualTo(first);

        await a.Send(q => new LeaveLevelCmd(q));
        await Assert.That((await a.Until<CommandResult>()).Ok).IsTrue();
        await a.Send(q => new ContinueCmd(q));
        await Assert.That((await a.Until<CommandResult>()).Ok).IsTrue();
        await a.Until<WorldSnapshot>();
        await Assert.That(await Enter(a, 6)).IsNotEqualTo(first);
    }

    [Test]
    public async Task Another_world_seed_gives_another_level()
    {
        var store = new MemorySaveStore();
        await using var s = await Start(store: store);
        await using var a = await World(s, store, 4242);
        await using var b = await World(s, store, 4243);
        await Assert.That(await Enter(b, 6)).IsNotEqualTo(await Enter(a, 6));
    }

    [Test]
    public async Task A_world_saved_without_a_seed_gets_one_when_it_is_picked_up()
    {
        var store = new MemorySaveStore();
        await using var s = await Start(store: store);
        // a save from before world seeds: the campaign has none
        var other = store.Register();
        await using (var first = await Client.Open(s))
        {
            await first.Hello(other);
            await first.Expect<Welcome>();
            await first.Send(q => new StartSandboxCampaign(q, "solo", 5, 100));
            await first.Expect<WorldSnapshot>();
        }
        string p = store.PlayerOf(other)!;
        var old = store.LoadWorld(p)!;
        store.SaveWorld(p, old with { Campaign = old.Campaign! with { Seed = 0 } });

        await using var c = await Client.Open(s);
        await c.Hello(other);
        await c.Expect<Welcome>();
        await c.Expect<WorldSnapshot>();
        await c.Send(q => new GoToTownCmd(q));   // the next commit stores the seed the load gave it
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await Assert.That(store.LoadWorld(p)!.Campaign!.Seed).IsNotEqualTo(0L);
    }
}
