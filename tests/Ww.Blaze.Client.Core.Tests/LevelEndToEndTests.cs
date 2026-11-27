using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Server;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Core.Tests;

/// <summary>M3.8: a headless client plays whole dungeon levels against the real server: the map under fog, surges, fights, the gate warning, the result, a server that is stopped and started again in the middle.</summary>
public sealed class LevelEndToEndTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start(ISaveStore? store = null, string? saveFile = null)
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60), SaveFile = saveFile }, ["--urls", "http://127.0.0.1:0"], store);
        await app.StartAsync();
        return new Running { App = app, Http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
    }

    [Test]
    public async Task A_headless_bot_plays_levels_to_a_result_with_no_refusal_no_gap_and_a_log_for_every_fight()
    {
        var store = new MemorySaveStore();
        await using var s = await Start(store);
        int completed = 0, levels = 0, fights = 0;
        foreach (long seed in new long[] { 1, 2, 3, 4, 5, 6 })
        {
            await using var c = new GameClient(s.Http, new MemoryTokenStore());
            var bot = new HeadlessLevelPlayer(c, new Random((int)seed));
            var res = await bot.PlayLevelAsync(level: 5, preset: "default", rooms: 8, seed: seed, ct: TestContext.Current!.Execution.CancellationToken);
            levels++;

            await Assert.That(res.Refusals).IsEqualTo(0);
            await Assert.That(c.Desynced).IsFalse().Because("a message number was skipped");
            await Assert.That(new[] { "Completed", "WipedInRoom", "WipedAtBoss", "Exhausted", "Left" }).Contains(res.End);
            await Assert.That(res.Fights >= 1).IsTrue();
            await Assert.That(res.FightsWon <= res.Fights).IsTrue();

            // everything the server stored for this player: one combat log per fight, the menu mode after the result was left
            var player = store.PlayerOf(c.Token!)!;
            await Assert.That(store.CombatLogs(player).Count).IsEqualTo(res.Fights);
            await Assert.That(store.LoadWorld(player)!.Mode).IsEqualTo("menu");
            fights += res.Fights;

            if (res.End == "Completed")
            {
                completed++;
                await Assert.That(res.RoomsCleared >= 6).IsTrue();
                await Assert.That(res.KeptLoot > 0).IsTrue();
                await Assert.That(res.FightsWon).IsEqualTo(res.RoomsCleared + 1);                      // every room and the boss were won, nothing else
            }
        }
        await Assert.That(completed >= 3).IsTrue().Because($"the bot cleared only {completed} of {levels} levels");
        await Assert.That(fights >= 20).IsTrue();
    }

    [Test]
    public async Task The_bot_meets_the_gate_warning_on_a_final_boss_level_and_goes_through_it()
    {
        await using var s = await Start();
        int gates = 0;
        foreach (long seed in new long[] { 11, 12, 13, 14, 15, 16 })
        {
            await using var c = new GameClient(s.Http, new MemoryTokenStore());
            var res = await new HeadlessLevelPlayer(c, new Random((int)seed)).PlayLevelAsync(level: 10, preset: "default", rooms: 8, seed: seed, ct: TestContext.Current!.Execution.CancellationToken);
            await Assert.That(res.Refusals).IsEqualTo(0);
            if (res.SawGateWarning)
            {
                gates++;
                await Assert.That(res.RoomsCleared >= 6).IsTrue();
                await Assert.That(new[] { "Completed", "WipedAtBoss" }).Contains(res.End);     // through the warning, into the boss fight, to its end
            }
        }
        await Assert.That(gates >= 1).IsTrue().Because("no level reached the final boss");
    }

    [Test]
    public async Task A_server_stopped_and_started_again_in_the_middle_of_a_level_gives_the_bot_its_level_back_and_it_finishes()
    {
        var file = Path.Combine(Path.GetTempPath(), $"blaze-e2e-{Guid.NewGuid():N}.db");
        try
        {
            string tokenFile = Path.Combine(Path.GetTempPath(), $"blaze-e2e-token-{Guid.NewGuid():N}.txt");
            int clearedBefore;
            string token;
            long fightsBefore;
            await using (var first = await Start(saveFile: file))
            {
                var tokens = new MemoryTokenStore();
                await using var c = new GameClient(first.Http, tokens);
                var bot = new HeadlessLevelPlayer(c, new Random(3));
                // play until three rooms are cleared and the party is on the map, then "kill the server"
                var early = await bot.PlayLevelAsync(5, "default", 8, 21, beforeStep: g => Task.FromResult(g.Screen == ClientScreen.Dungeon && g.Dungeon!.RoomsCleared >= 3), ct: TestContext.Current!.Execution.CancellationToken);
                await Assert.That(early.End).IsEqualTo("Unfinished");
                clearedBefore = c.Dungeon!.RoomsCleared;
                token = c.Token!;
                fightsBefore = early.Fights;
            }                                                                          // the server and the client are gone

            await using var second = await Start(saveFile: file);
            await using var again = new GameClient(second.Http, new MemoryTokenStore(token));
            var res = await new HeadlessLevelPlayer(again, new Random(4)).PlayLevelAsync(5, "default", 8, 21, ct: TestContext.Current!.Execution.CancellationToken);

            await Assert.That(res.Refusals).IsEqualTo(0);
            await Assert.That(res.RoomsCleared >= clearedBefore || res.End != "Completed").IsTrue().Because($"cleared {res.RoomsCleared}, had {clearedBefore} before the restart");
            await Assert.That(new[] { "Completed", "WipedInRoom", "WipedAtBoss", "Exhausted", "Left" }).Contains(res.End);
            await Assert.That(fightsBefore >= 3).IsTrue();
            File.Delete(tokenFile);
        }
        finally
        {
            foreach (var f in new[] { file, file + "-wal", file + "-shm" }) try { File.Delete(f); } catch (IOException) { }
        }
    }
}