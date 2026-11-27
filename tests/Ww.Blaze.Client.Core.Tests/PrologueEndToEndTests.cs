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
            for (int level = 1; level <= 4; level++)
            {
                int size = level == 4 ? 4 : level;
                Assert.Equal(level, c.World!.NextLevel);
                Assert.Equal(size, c.World.Heroes.Count);
                Assert.Equal(0, c.World.Loot);

                // a wipe is a free retry: play the same level again until it is completed
                bool done = false;
                for (int attempt = 1; attempt <= 25 && !done; attempt++)
                {
                    Assert.True((await c.CommandAsync(q => new EnterLevelCmd(q, level), ct)).Ok);
                    await c.FlushAsync(ct);
                    var res = await new HeadlessLevelPlayer(c, new Random(level * 100 + attempt)).PlayLevelAsync(level, "default", 10, level * 100 + attempt, ct: ct);
                    await c.FlushAsync(ct);
                    done = res.End == "Completed";
                    if (!done) { Assert.Equal(ClientScreen.World, c.Screen); Assert.Equal(level, c.World!.NextLevel); Assert.Equal(size, c.World.Heroes.Count); Assert.Equal(0, c.World.Loot); }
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
                Assert.Equal(ClientScreen.World, c.Screen);
            }
            // the joiners fill what the party lacks: cloth first, so heavy, then light
            Assert.Equal(["duelist", "scout", "marshal"], joined);
            Assert.Equal(5, c.World!.NextLevel);
            Assert.Equal(4, c.World.Heroes.Count);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }
}
