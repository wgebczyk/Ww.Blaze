using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Core.Tests;

/// <summary>M5.3: a completed level leads to the level-up screen, with the upgrade pick and the new points free to move, and then to the world map.</summary>
public sealed class LevelUpEndToEndTests
{
    [Test]
    public async Task A_completed_level_levels_the_party_up_with_an_upgrade_pick_and_three_free_points()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        try
        {
            var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
            var ct = TestContext.Current!.Execution.CancellationToken;
            await using var c = new GameClient(http, new MemoryTokenStore(null));
            await c.ConnectAsync(ct);

            // level 7's XP brings the party to level 8, the first upgrade level; try seeds until the level-up screen shows.
            // XP is per hero (M6): a lost floor pays XP too, so the party can level up without clearing level 7
            bool completed = false;
            for (int seed = 1; seed <= 12 && c.Screen != ClientScreen.LevelUp; seed++)
            {
                await c.RequestAsync(q => new StartSandboxCampaign(q, "default", 6, 300), ct);
                await c.FlushAsync(ct);
                await Assert.That((await c.CommandAsync(q => new EnterLevelCmd(q, 7), ct)).Ok).IsTrue();
                await c.FlushAsync(ct);
                completed = (await new HeadlessLevelPlayer(c, new Random(seed)).PlayLevelAsync(7, "default", 10, seed, ct: ct)).End == "Completed";
                await c.FlushAsync(ct);
            }
            await Assert.That(c.Screen).IsEqualTo(ClientScreen.LevelUp);
            var lu = c.LevelUp!;
            await Assert.That(lu.Level).IsEqualTo(8);
            await Assert.That(lu.Heroes.Count).IsEqualTo(4);
            foreach (var h in lu.Heroes) {
                await Assert.That(h.Level).IsEqualTo(8);
                await Assert.That(h.UpgradeOpen).IsTrue();
                await Assert.That(h.FreeUndo).IsEqualTo(3);
                await Assert.That(h.Path.Any(s => s.State == "now" && s.Text.StartsWith("Upgrade"))).IsTrue();
                await Assert.That(h.Powers.Any(p => p.CanUpgrade)).IsTrue();
            }

            // the upgrade pick: one more socket, once
            var hero = lu.Heroes[0];
            var power = hero.Powers.First(p => p.CanUpgrade);
            await Assert.That((await c.CommandAsync(q => new PickUpgradeCmd(q, 0, power.Id), ct)).Ok).IsTrue();
            await c.FlushAsync(ct);
            var after = c.LevelUp!.Heroes[0];
            await Assert.That(after.UpgradeOpen).IsFalse();
            await Assert.That(after.Powers.Single(p => p.Id == power.Id).Sockets).IsEqualTo(power.Sockets + 1);
            await Assert.That((await c.CommandAsync(q => new PickUpgradeCmd(q, 0, power.Id), ct)).Refusal).IsEqualTo("NoUpgradeToPick");
            await Assert.That((await c.CommandAsync(q => new PickUpgradeCmd(q, 1, "nope"), ct)).Refusal).IsEqualTo("UnknownPower");

            // the new points move free; a move that is not covered by them is refused here
            var look = ((RespecPreviewReply)await c.RequestAsync(q => new RespecPreviewQuery(q, 0), ct)).Preview;
            int[] now = [look.Might, look.Agility, look.Mind];
            int lo = Array.IndexOf(now, now.Min()), hi = Array.IndexOf(now, now.Max());
            int[] next = [.. now]; next[lo]--; next[hi]++;
            var asked = ((RespecPreviewReply)await c.RequestAsync(q => new RespecPreviewQuery(q, 0, next[0], next[1], next[2]), ct)).Preview;
            await Assert.That(asked.Valid).IsTrue();
            await Assert.That(asked.Free).IsTrue();
            await Assert.That(asked.Price).IsEqualTo(0);
            double loot = c.World!.Loot;
            await Assert.That((await c.CommandAsync(q => new RespecCmd(q, 0, next[0], next[1], next[2]), ct)).Ok).IsTrue();
            await c.FlushAsync(ct);
            await Assert.That(c.LevelUp!.Heroes[0].FreeUndo).IsEqualTo(0);
            await Assert.That(c.World!.Loot).IsEqualTo(loot);
            await Assert.That((await c.CommandAsync(q => new RespecCmd(q, 0, now[0], now[1], now[2]), ct)).Ok).IsFalse();   // moving back is a paid respec: not here

            // leaving goes to the world map, the next level is level 8 after a cleared level 7 (still 7 after a lost one), and a stranger cannot leave twice
            await Assert.That((await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Ok).IsTrue();
            await c.FlushAsync(ct);
            await Assert.That(c.Screen).IsEqualTo(ClientScreen.World);
            await Assert.That(c.World!.NextLevel).IsEqualTo(completed ? 8 : 7);
            await Assert.That((await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Refusal).IsEqualTo("WrongMode");
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }
}