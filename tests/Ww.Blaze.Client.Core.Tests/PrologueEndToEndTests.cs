using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Client.Core.Tests;

/// <summary>M5.4: the prologue over the socket. One hero plays level 1; each completed level levels the party up and a hero joins, until four play level 4; a wipe is a free retry.</summary>
public sealed class PrologueEndToEndTests
{
    [Fact]
    public async Task The_party_grows_from_one_hero_to_four_over_levels_1_to_4_with_free_retries()
    {
        var app = ServerHost.Build(new ServerOptions { Development = false, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        try
        {
            var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
            var ct = TestContext.Current.CancellationToken;
            await using var c = new GameClient(http, new MemoryTokenStore(null));
            await c.ConnectAsync(ct);
            Assert.True((await c.CommandAsync(q => new CreateHeroCmd(q, new HeroPickDto("wizard", "elf", "Ally", "Mind", "Mind", "Isolde")), ct)).Ok);
            await c.FlushAsync(ct);
            Assert.Equal(ClientScreen.World, c.Screen);
            Assert.Equal(1, c.World!.NextLevel);
            Assert.Single(c.World.Heroes);

            var joined = new List<string>();
            // level 1 from the world map, levels 2 to 4 are quests taken from the town in any order (here: forge, temple, party hall)
            string[] places = ["forge", "temple", "partyHall"];
            for (int level = 1; level <= 4; level++)
            {
                int size = level == 4 ? 4 : level;
                bool temple = level >= 4;   // the temple was the second quest: Wounds and loot count from level 3 on
                if (level == 1) { Assert.Equal(1, c.World!.NextLevel); Assert.Equal(size, c.World.Heroes.Count); Assert.Equal(0, c.World.Loot); }
                else
                {
                    Assert.Equal(ClientScreen.Town, c.Screen);
                    Assert.Equal(level, c.Town!.PartyLevel);
                    Assert.Equal(size, c.Town.Heroes.Count);
                    Assert.False(c.Town.CanLeave);   // the road out opens with the third quest
                    Assert.Equal(level - 2, c.Town.Quest!.QuestsDone);
                    Assert.Equal(level - 2, System.Numerics.BitOperations.PopCount((uint)c.Town.Unlocked));
                }

                // a wipe is a free retry (before the temple is open): play the same level again until it is completed
                bool done = false;
                for (int attempt = 1; attempt <= 25 && !done; attempt++)
                {
                    if (level == 1) Assert.True((await c.CommandAsync(q => new EnterLevelCmd(q, 1), ct)).Ok);
                    else
                    {
                        // the quest of a place that is already open is refused
                        if (level == 4) Assert.False((await c.CommandAsync(q => new EnterQuestCmd(q, "forge"), ct)).Ok);
                        Assert.True((await c.CommandAsync(q => new EnterQuestCmd(q, places[level - 2]), ct)).Ok);
                    }
                    await c.FlushAsync(ct);
                    var res = await new HeadlessLevelPlayer(c, new Random(level * 100 + attempt)).PlayLevelAsync(level, "default", 10, level * 100 + attempt, ct: ct);
                    await c.FlushAsync(ct);
                    done = res.End == "Completed";
                    if (!done)
                    {
                        Assert.Equal(level == 1 ? ClientScreen.World : ClientScreen.Town, c.Screen);   // a quest is left from the town
                        if (level == 1) { Assert.Equal(level, c.World!.NextLevel); Assert.Equal(size, c.World.Heroes.Count); Assert.Equal(0, c.World.Loot); }
                        else { Assert.Equal(level, c.Town!.PartyLevel); Assert.Equal(size, c.Town.Heroes.Count); if (!temple) Assert.Equal(0, c.Town.Loot); }
                    }
                }
                Assert.True(done, $"level {level} was not completed in 25 tries");
                Assert.Equal(ClientScreen.LevelUp, c.Screen);
                Assert.Equal(size, c.LevelUp!.Heroes.Count);
                Assert.True((await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Ok);
                await c.FlushAsync(ct);

                if (level <= 3)
                {
                    Assert.Equal(ClientScreen.HeroJoins, c.Screen);
                    var hj = c.HeroJoins!;
                    Assert.Equal(level + 1, hj.NextLevel);
                    Assert.Equal(level + 1, hj.PartySize);
                    joined.Add(hj.ClassId);
                    Assert.NotEmpty(hj.Powers);
                    Assert.True(hj.Hero.Hp > 0);
                    Assert.True((await c.CommandAsync(q => new WelcomeHeroCmd(q), ct)).Ok);
                    await c.FlushAsync(ct);
                }
                Assert.Equal(ClientScreen.Town, c.Screen);   // every prologue level ends in the town
                if (level == 1)
                {
                    Assert.Equal(0, System.Numerics.BitOperations.PopCount((uint)c.Town!.Unlocked));
                    // the stash is open, the forge is not: nothing is made there
                    Assert.True((await c.CommandAsync(q => new OpenTownScreenCmd(q, "stash"), ct)).Ok);
                    await c.FlushAsync(ct);
                    var forged = await c.CommandAsync(q => new ForgeRuneCmd(q, "ongoing", 1), ct);
                    Assert.False(forged.Ok);
                    Assert.Equal("Locked", forged.Refusal);
                    Assert.True((await c.CommandAsync(q => new OpenTownScreenCmd(q, "town"), ct)).Ok);
                    await c.FlushAsync(ct);
                }
                if (level == 2)
                {
                    // the locked places are refused, the open one is not
                    Assert.False((await c.CommandAsync(q => new OpenTownScreenCmd(q, "temple"), ct)).Ok);
                    Assert.False((await c.CommandAsync(q => new LeaveTownCmd(q), ct)).Ok);
                    Assert.True((await c.CommandAsync(q => new OpenTownScreenCmd(q, "forge"), ct)).Ok);
                    await c.FlushAsync(ct);
                    Assert.True((await c.CommandAsync(q => new OpenTownScreenCmd(q, "town"), ct)).Ok);
                    await c.FlushAsync(ct);
                }
            }
            Assert.Equal(ClientScreen.Town, c.Screen);
            Assert.True(c.Town!.CanLeave);
            Assert.Null(c.Town.Quest);
            Assert.True((await c.CommandAsync(q => new LeaveTownCmd(q), ct)).Ok);
            await c.FlushAsync(ct);
            // the joiners fill what the party lacks: cloth first, so heavy, then light
            Assert.Equal(["duelist", "scout", "marshal"], joined);
            Assert.Equal(5, c.World!.NextLevel);
            Assert.Equal(4, c.World.Heroes.Count);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }
}
