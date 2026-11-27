using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Client.Core.Tests;

/// <summary>M5.3: a completed level leads to the level-up screen, with the upgrade pick and the new points free to move, and then to the world map.</summary>
public sealed class LevelUpEndToEndTests
{
    [Fact]
    public async Task A_completed_level_levels_the_party_up_with_an_upgrade_pick_and_three_free_points()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        try
        {
            var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
            var ct = TestContext.Current.CancellationToken;
            await using var c = new GameClient(http, new MemoryTokenStore(null));
            await c.ConnectAsync(ct);

            // completing level 7 brings the party to level 8, the first upgrade level; try seeds until the party wins one
            for (int seed = 1; seed <= 12 && c.Screen != ClientScreen.LevelUp; seed++)
            {
                await c.RequestAsync(q => new StartSandboxCampaign(q, "default", 6, 300), ct);
                await c.FlushAsync(ct);
                Assert.True((await c.CommandAsync(q => new EnterLevelCmd(q, 7), ct)).Ok);
                await c.FlushAsync(ct);
                await new HeadlessLevelPlayer(c, new Random(seed)).PlayLevelAsync(7, "default", 10, seed, ct: ct);
                await c.FlushAsync(ct);
            }
            Assert.Equal(ClientScreen.LevelUp, c.Screen);
            var lu = c.LevelUp!;
            Assert.Equal(8, lu.Level);
            Assert.Equal(4, lu.Heroes.Count);
            Assert.All(lu.Heroes, h =>
            {
                Assert.Equal(8, h.Level);
                Assert.True(h.UpgradeOpen);
                Assert.Equal(3, h.FreeUndo);
                Assert.Contains(h.Path, s => s.State == "now" && s.Text.StartsWith("Upgrade"));
                Assert.Contains(h.Powers, p => p.CanUpgrade);
            });

            // the upgrade pick: one more socket, once
            var hero = lu.Heroes[0];
            var power = hero.Powers.First(p => p.CanUpgrade);
            Assert.True((await c.CommandAsync(q => new PickUpgradeCmd(q, 0, power.Id), ct)).Ok);
            await c.FlushAsync(ct);
            var after = c.LevelUp!.Heroes[0];
            Assert.False(after.UpgradeOpen);
            Assert.Equal(power.Sockets + 1, after.Powers.Single(p => p.Id == power.Id).Sockets);
            Assert.Equal("NoUpgradeToPick", (await c.CommandAsync(q => new PickUpgradeCmd(q, 0, power.Id), ct)).Refusal);
            Assert.Equal("UnknownPower", (await c.CommandAsync(q => new PickUpgradeCmd(q, 1, "nope"), ct)).Refusal);

            // the new points move free; a move that is not covered by them is refused here
            var look = ((RespecPreviewReply)await c.RequestAsync(q => new RespecPreviewQuery(q, 0), ct)).Preview;
            int[] now = [look.Might, look.Agility, look.Mind];
            int lo = Array.IndexOf(now, now.Min()), hi = Array.IndexOf(now, now.Max());
            int[] next = [.. now]; next[lo]--; next[hi]++;
            var asked = ((RespecPreviewReply)await c.RequestAsync(q => new RespecPreviewQuery(q, 0, next[0], next[1], next[2]), ct)).Preview;
            Assert.True(asked.Valid);
            Assert.True(asked.Free);
            Assert.Equal(0, asked.Price);
            double loot = c.World!.Loot;
            Assert.True((await c.CommandAsync(q => new RespecCmd(q, 0, next[0], next[1], next[2]), ct)).Ok);
            await c.FlushAsync(ct);
            Assert.Equal(0, c.LevelUp!.Heroes[0].FreeUndo);
            Assert.Equal(loot, c.World!.Loot);
            Assert.False((await c.CommandAsync(q => new RespecCmd(q, 0, now[0], now[1], now[2]), ct)).Ok);   // moving back is a paid respec: not here

            // leaving goes to the world map, the next level is level 8, and a stranger cannot leave twice
            Assert.True((await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Ok);
            await c.FlushAsync(ct);
            Assert.Equal(ClientScreen.World, c.Screen);
            Assert.Equal(8, c.World!.NextLevel);
            Assert.Equal("WrongMode", (await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Refusal);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }
}
