using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Core.Tests;

/// <summary>M5.4: the prologue over the socket. One hero plays level 1; each completed level levels the party up and a hero joins, until four play level 4; a wipe is a free retry.</summary>
public sealed class PrologueEndToEndTests
{
    [Test]
    public async Task The_party_grows_from_one_hero_to_four_over_levels_1_to_4_with_free_retries()
    {
        var app = ServerHost.Build(new ServerOptions { Development = false, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        try
        {
            var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
            var ct = TestContext.Current!.Execution.CancellationToken;
            await using var c = new GameClient(http, new MemoryTokenStore(null));
            await c.ConnectAsync(ct);
            await Assert.That((await c.CommandAsync(q => new CreateHeroCmd(q, new HeroPickDto("wizard", "elf", "Ally", "Mind", "Mind", "Isolde")), ct)).Ok).IsTrue();
            await c.FlushAsync(ct);
            await Assert.That(c.Screen).IsEqualTo(ClientScreen.World);
            await Assert.That(c.World!.NextLevel).IsEqualTo(1);
            await Assert.That(c.World.Heroes).HasSingleItem();

            var joined = new List<string>();
            // level 1 from the world map, levels 2 to 4 are quests taken from the town in any order (here: forge, temple, party hall)
            string[] places = ["forge", "temple", "partyHall"];
            for (int level = 1; level <= 4; level++)
            {
                int size = level == 4 ? 4 : level;
                
                if (level == 1) { await Assert.That(c.World!.NextLevel).IsEqualTo(1); await Assert.That(c.World.Heroes.Count).IsEqualTo(size); await Assert.That(c.World.Loot).IsEqualTo(0); }
                else
                {
                    await Assert.That(c.Screen).IsEqualTo(ClientScreen.Town);
                    await Assert.That(c.Town!.PartyLevel).IsEqualTo(level);
                    await Assert.That(c.Town.Heroes.Count).IsEqualTo(size);
                    await Assert.That(c.Town.CanLeave).IsFalse();   // the road out opens with the third quest
                    await Assert.That(c.Town.Quest!.QuestsDone).IsEqualTo(level - 2);
                    await Assert.That(System.Numerics.BitOperations.PopCount((uint)c.Town.Unlocked)).IsEqualTo(level - 2);
                }

                // a wipe is a free retry (before the temple is open): play the same level again until it is completed
                bool done = false;
                for (int attempt = 1; attempt <= 25 && !done; attempt++)
                {
                    if (level == 1) await Assert.That((await c.CommandAsync(q => new EnterLevelCmd(q, 1), ct)).Ok).IsTrue();
                    else
                    {
                        // the quest of a place that is already open is refused
                        if (level == 4) await Assert.That((await c.CommandAsync(q => new EnterQuestCmd(q, "forge"), ct)).Ok).IsFalse();
                        await Assert.That((await c.CommandAsync(q => new EnterQuestCmd(q, places[level - 2]), ct)).Ok).IsTrue();
                    }
                    await c.FlushAsync(ct);
                    var res = await new HeadlessLevelPlayer(c, new Random(level * 100 + attempt)).PlayLevelAsync(level, "default", 10, level * 100 + attempt, ct: ct);
                    await c.FlushAsync(ct);
                    done = res.End == "Completed";
                    if (!done)
                    {
                        if (c.Screen == ClientScreen.LevelUp)   // the kills of a failed level can still take a hero up (M6.3)
                        {
                            await Assert.That((await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Ok).IsTrue();
                            await c.FlushAsync(ct);
                        }
                        await Assert.That(c.Screen).IsEqualTo(level == 1 ? ClientScreen.World : ClientScreen.Town);   // a quest is left from the town
                        if (level == 1) { await Assert.That(c.World!.NextLevel).IsEqualTo(level); await Assert.That(c.World.Heroes.Count).IsEqualTo(size); }
                        else { await Assert.That(c.Town!.PartyLevel).IsEqualTo(level); await Assert.That(c.Town.Heroes.Count).IsEqualTo(size); }
                    }
                }
                await Assert.That(done).IsTrue().Because($"level {level} was not completed in 25 tries");
                if (c.Screen == ClientScreen.LevelUp)   // only when a hero went up (M6.3)
                {
                    await Assert.That(c.LevelUp!.Heroes.Count).IsEqualTo(size);
                    await Assert.That((await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Ok).IsTrue();
                    await c.FlushAsync(ct);
                }

                if (level <= 3)
                {
                    await Assert.That(c.Screen).IsEqualTo(ClientScreen.HeroJoins);
                    var hj = c.HeroJoins!;
                    await Assert.That(hj.NextLevel).IsEqualTo(level + 1);
                    await Assert.That(hj.PartySize).IsEqualTo(level + 1);
                    joined.Add(hj.ClassId);
                    await Assert.That(hj.Powers).IsNotEmpty();
                    await Assert.That(hj.Hero.Hp > 0).IsTrue();
                    await Assert.That(hj.HeroLevel).IsEqualTo(level);   // the milestone level (M6.4): 1, 2, 3
                    await Assert.That((await c.CommandAsync(q => new WelcomeHeroCmd(q), ct)).Ok).IsTrue();
                    await c.FlushAsync(ct);
                    // a level 1 joiner has nothing to spend: straight to the town. Later joiners' points wait on the level-up screen; they can be left for later
                    if (level > 1)
                    {
                        await Assert.That(c.Screen).IsEqualTo(ClientScreen.LevelUp);
                        await Assert.That(c.LevelUp!.Focus).IsEqualTo(level);
                        var joiner = c.LevelUp.Heroes[level];
                        await Assert.That(joiner.Level).IsEqualTo(level);
                        var reply = (RespecPreviewReply)await c.RequestAsync(q => new RespecPreviewQuery(q, level, null, null, null), ct);
                        await Assert.That(reply.Preview.Might + reply.Preview.Agility + reply.Preview.Mind < reply.Preview.Pool).IsTrue();
                        await Assert.That((await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Ok).IsTrue();
                        await c.FlushAsync(ct);
                    }
                }
                await Assert.That(c.Screen).IsEqualTo(ClientScreen.Town);   // every prologue level ends in the town
                if (level == 1)
                {
                    await Assert.That(System.Numerics.BitOperations.PopCount((uint)c.Town!.Unlocked)).IsEqualTo(0);
                    await Assert.That(c.Town.Loot + c.Town.Essence > 0).IsTrue();   // what the result screen showed is in hand in the town
                    // the stash is open, the forge is not: nothing is made there
                    await Assert.That((await c.CommandAsync(q => new OpenTownScreenCmd(q, "stash"), ct)).Ok).IsTrue();
                    await c.FlushAsync(ct);
                    var forged = await c.CommandAsync(q => new ForgeRuneCmd(q, "ongoing", 1), ct);
                    await Assert.That(forged.Ok).IsFalse();
                    await Assert.That(forged.Refusal).IsEqualTo("Locked");
                    await Assert.That((await c.CommandAsync(q => new OpenTownScreenCmd(q, "town"), ct)).Ok).IsTrue();
                    await c.FlushAsync(ct);
                }
                if (level == 2)
                {
                    // the locked places are refused, the open one is not
                    await Assert.That((await c.CommandAsync(q => new OpenTownScreenCmd(q, "temple"), ct)).Ok).IsFalse();
                    await Assert.That((await c.CommandAsync(q => new LeaveTownCmd(q), ct)).Ok).IsFalse();
                    await Assert.That((await c.CommandAsync(q => new OpenTownScreenCmd(q, "forge"), ct)).Ok).IsTrue();
                    await c.FlushAsync(ct);
                    await Assert.That((await c.CommandAsync(q => new OpenTownScreenCmd(q, "town"), ct)).Ok).IsTrue();
                    await c.FlushAsync(ct);
                }
            }
            await Assert.That(c.Screen).IsEqualTo(ClientScreen.Town);
            await Assert.That(c.Town!.CanLeave).IsTrue();
            await Assert.That(c.Town.Quest).IsNull();
            await Assert.That((await c.CommandAsync(q => new LeaveTownCmd(q), ct)).Ok).IsTrue();
            await c.FlushAsync(ct);
            // the joiners fill what the party lacks: cloth first, so heavy, then light
            await Assert.That(joined).IsEquivalentTo(["duelist", "scout", "marshal"], CollectionOrdering.Matching);
            await Assert.That(c.World!.NextLevel).IsEqualTo(5);
            await Assert.That(c.World.Heroes.Count).IsEqualTo(4);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }
}