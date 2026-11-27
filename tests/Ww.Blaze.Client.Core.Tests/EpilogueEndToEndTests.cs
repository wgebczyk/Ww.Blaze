using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Client.Core.Tests;

/// <summary>M5.5: the boss of level 30 ends the game: the epilogue with the journey numbers, then the world map with every dungeon cleared.</summary>
public sealed class EpilogueEndToEndTests
{
    [Fact]
    public async Task Completing_level_30_leads_to_the_epilogue_and_then_the_finished_world_map()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        try
        {
            var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
            var ct = TestContext.Current.CancellationToken;
            await using var c = new GameClient(http, new MemoryTokenStore(null));
            await c.ConnectAsync(ct);
            for (int seed = 1; seed <= 20 && c.Screen != ClientScreen.Epilogue; seed++)
            {
                await c.RequestAsync(q => new StartSandboxCampaign(q, "default", 29, 300), ct);
                await c.FlushAsync(ct);
                await c.CommandAsync(q => new EnterLevelCmd(q, 30), ct);
                await c.FlushAsync(ct);
                await new HeadlessLevelPlayer(c, new Random(seed)).PlayLevelAsync(30, "default", 10, seed, ct: ct);
                await c.FlushAsync(ct);
            }
            Assert.Equal(ClientScreen.Epilogue, c.Screen);
            var e = c.Epilogue!;
            Assert.Equal("Zhar-Molok, the Undying Blaze", e.Boss);
            Assert.Equal(5, e.DungeonsCleared);
            Assert.Equal(5, e.DungeonCount);
            Assert.Equal(30, e.PartyLevel);
            Assert.Equal(4, e.Party.Count);
            Assert.True(e.RoomsCleared >= 1);                                   // the rooms of this level count
            Assert.Equal("WrongMode", (await c.CommandAsync(q => new LeaveLevelUpCmd(q), ct)).Refusal);

            Assert.True((await c.CommandAsync(q => new LeaveEpilogueCmd(q), ct)).Ok);
            await c.FlushAsync(ct);
            Assert.Equal(ClientScreen.World, c.Screen);
            Assert.True(c.World!.Finished);
            Assert.Equal("WrongMode", (await c.CommandAsync(q => new LeaveEpilogueCmd(q), ct)).Refusal);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }
}
