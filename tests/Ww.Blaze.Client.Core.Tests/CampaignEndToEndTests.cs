using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Core.Tests;

/// <summary>
/// M4.8: the whole loop over the socket with a client that has no screen: world map, a level, its result, the town (temple, party hall, forge, stash), the world map again and the next level, on a saved campaign
/// that survives the server being stopped and started in the middle of a town visit.
/// </summary>
public sealed class CampaignEndToEndTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start(string saveFile)
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60), SaveFile = saveFile }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        return new Running { App = app, Http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
    }

    private static async Task Ok(GameClient c, Func<long, ClientMessage> make, string what)
    {
        var r = await c.CommandAsync(make, TestContext.Current!.Execution.CancellationToken);
        await Assert.That(r.Ok).IsTrue().Because($"{what} was refused: {r.Refusal}");
        await c.FlushAsync(TestContext.Current!.Execution.CancellationToken);
    }

    /// <summary>Enters the next level from the world map and plays it to its result and back to the map.</summary>
    private static async Task<HeadlessLevelResult> PlayNext(GameClient c, int seed)
    {
        await Assert.That(c.Screen).IsEqualTo(ClientScreen.World);
        int level = c.World!.NextLevel;
        await Ok(c, q => new EnterLevelCmd(q, level), $"enter level {level}");
        await Assert.That(c.Screen).IsEqualTo(ClientScreen.Dungeon);
        var res = await new HeadlessLevelPlayer(c, new Random(seed)).PlayLevelAsync(level, "default", 10, seed, ct: TestContext.Current!.Execution.CancellationToken);
        await c.FlushAsync(TestContext.Current!.Execution.CancellationToken);
        await Assert.That(res.Refusals).IsEqualTo(0);
        if (res.End == "Completed")
        {
            await Assert.That(c.Screen).IsEqualTo(ClientScreen.LevelUp);                        // a completed level levels the party up first (M5.3)
            await Ok(c, q => new LeaveLevelUpCmd(q), "leave the level-up screen");
        }
        await Assert.That(c.Screen).IsEqualTo(ClientScreen.World);                              // the result leads back to the world map
        return res;
    }

    [Test]
    public async Task World_to_level_to_result_to_town_to_world_to_level_on_a_saved_campaign_through_a_server_restart()
    {
        var file = Path.Combine(Path.GetTempPath(), $"blaze-campaign-e2e-{Guid.NewGuid():N}.db");
        try
        {
            string token;
            int hero0Might, hero0Agility, hero0Mind, highest;
            double essenceAfterForge, lootInTown;
            await using (var first = await Start(file))
            {
                await using var c = new GameClient(first.Http, new MemoryTokenStore(null));
                await c.ConnectAsync(TestContext.Current!.Execution.CancellationToken);
                var started = await c.RequestAsync(q => new StartSandboxCampaign(q, "default", 5, 300, null, 100), TestContext.Current!.Execution.CancellationToken);
                await Assert.That(started).IsTypeOf<WorldSnapshot>();
                await c.FlushAsync(TestContext.Current!.Execution.CancellationToken);
                await Assert.That(c.Screen).IsEqualTo(ClientScreen.World);
                token = c.Token!;

                // a level, and its result brings the party back to the map with the loot and the progress
                var first1 = await PlayNext(c, 11);
                await Assert.That(c.World!.HighestCleared).IsEqualTo(first1.End == "Completed" ? 6 : 5);
                highest = c.World.HighestCleared;
                await Assert.That(c.World.Loot >= 300 - 1).IsTrue();                              // loot is kept (half at the least), never lost

                // the town: the fee is paid on arrival
                await Ok(c, q => new GoToTownCmd(q), "go to town");
                await Assert.That(c.Screen).IsEqualTo(ClientScreen.Town);
                await Assert.That(c.Town!.FeePaid > 0).IsTrue();

                // the temple cures what the level left, when the party can pay
                await Ok(c, q => new OpenTownScreenCmd(q, "temple"), "open the temple");
                if (c.Town!.PartyWounds > 0 && c.Town.CureAllCost <= c.Town.Loot)
                {
                    await Ok(c, q => new CureCmd(q), "cure all");
                    await Assert.That(c.Town!.PartyWounds).IsEqualTo(0);
                }

                // the party hall: move a point from the weakest to the strongest for the respec price
                await Ok(c, q => new OpenTownScreenCmd(q, "partyHall"), "open the party hall");
                var look = (RespecPreviewReply)await c.RequestAsync(q => new RespecPreviewQuery(q, 0), TestContext.Current!.Execution.CancellationToken);
                var p = look.Preview;
                int[] now = [p.Might, p.Agility, p.Mind];
                int lo = Array.IndexOf(now, now.Min()), hi = Array.IndexOf(now, now.Max());
                await Assert.That(hi).IsNotEqualTo(lo);
                int[] next = [.. now]; next[lo]--; next[hi]++;
                await Assert.That(now[lo] - 1 >= p.Floor).IsTrue();
                var asked = ((RespecPreviewReply)await c.RequestAsync(q => new RespecPreviewQuery(q, 0, next[0], next[1], next[2]), TestContext.Current!.Execution.CancellationToken)).Preview;
                await Assert.That(asked.Valid).IsTrue();
                if (asked.CanPay)
                {
                    await Ok(c, q => new RespecCmd(q, 0, next[0], next[1], next[2]), "respec");
                    (hero0Might, hero0Agility, hero0Mind) = (next[0], next[1], next[2]);
                }
                else (hero0Might, hero0Agility, hero0Mind) = (now[0], now[1], now[2]);

                // the forge: one rune from the essence, and it waits in the stash
                await Ok(c, q => new OpenTownScreenCmd(q, "forge"), "open the forge");
                double essenceBefore = c.Town!.Essence;
                await Assert.That(essenceBefore >= 100).IsTrue().Because("the level's essence is added to what the party had");
                if (first1.End == "Completed") await Assert.That(essenceBefore > 100).IsTrue();
                await Ok(c, q => new ForgeRuneCmd(q, "slowed", 1), "forge");
                essenceAfterForge = c.Town!.Essence;
                await Assert.That(essenceAfterForge).IsEqualTo(essenceBefore - 4);
                await Ok(c, q => new OpenTownScreenCmd(q, "stash"), "open the stash");
                lootInTown = c.Town!.Loot;
                await Assert.That(c.Town.Screen).IsEqualTo("stash");
            }                                                                          // the server and the client are gone, in the stash screen of the town

            await using var second = await Start(file);
            await using var again = new GameClient(second.Http, new MemoryTokenStore(token));
            await again.ConnectAsync(TestContext.Current!.Execution.CancellationToken);
            await again.FlushAsync(TestContext.Current!.Execution.CancellationToken);
            await Assert.That(again.Screen).IsEqualTo(ClientScreen.Town);
            await Assert.That(again.Town!.Screen).IsEqualTo("stash");
            await Assert.That(again.Town.Loot).IsEqualTo(lootInTown);
            await Assert.That(again.Town.Essence).IsEqualTo(essenceAfterForge);

            var forge = ((ForgeReply)await again.RequestAsync(q => new ForgeQuery(q), TestContext.Current!.Execution.CancellationToken)).Forge;
            var rune = await Assert.That(forge.Stash).HasSingleItem();
            await Assert.That(rune.Def).IsEqualTo("slowed");
            var sheet = ((HeroSheetReply)await again.RequestAsync(q => new HeroSheetQuery(q, 0), TestContext.Current!.Execution.CancellationToken)).Sheet;
            await Assert.That((sheet.Might, sheet.Agility, sheet.Mind)).IsEqualTo((hero0Might, hero0Agility, hero0Mind));
            await Assert.That(sheet.CanChangeRunes).IsTrue();

            // the rune goes into a socket from the sheet, then the party leaves town and plays the next level
            await Ok(again, q => new SocketRuneCmd(q, 0, rune.Serial, "weapon"), "socket the rune");
            await Ok(again, q => new LeaveTownCmd(q), "leave town");
            await Assert.That(again.Screen).IsEqualTo(ClientScreen.World);
            await Assert.That(again.World!.HighestCleared).IsEqualTo(highest);
            var second2 = await PlayNext(again, 12);
            await Assert.That(again.World!.HighestCleared >= highest).IsTrue();
            await Assert.That(new[] { "Completed", "WipedInRoom", "WipedAtBoss", "Exhausted", "Left" }).Contains(second2.End);

            // the sheet follows the party's level: a won level moves it up, the respecced build keeps its shape and still adds up to the pool
            var after = ((HeroSheetReply)await again.RequestAsync(q => new HeroSheetQuery(q, 0), TestContext.Current!.Execution.CancellationToken)).Sheet;
            await Assert.That(after.Might + after.Agility + after.Mind).IsEqualTo(after.Pool);
            await Assert.That(Math.Sign(after.Might - after.Agility)).IsEqualTo(Math.Sign(hero0Might - hero0Agility));
            await Assert.That(Math.Sign(after.Mind - after.Agility)).IsEqualTo(Math.Sign(hero0Mind - hero0Agility));
            await Assert.That(after.Weapon!.Rune!.Def).IsEqualTo("slowed");
        }
        finally
        {
            foreach (var f in new[] { file, file + "-wal", file + "-shm" }) try { File.Delete(f); } catch (IOException) { }
        }
    }
}