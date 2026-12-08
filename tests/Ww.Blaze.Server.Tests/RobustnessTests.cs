using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using Ww.Blaze.Rules;
using static Ww.Blaze.Server.Tests.ServerTests;
using CommandResult = Ww.Blaze.Protocol.CommandResult;

namespace Ww.Blaze.Server.Tests;

/// <summary>Input that is wrong, a store that fails, a session that is left alone, a save that no longer fits.</summary>
public class RobustnessTests
{
    /// <summary>A memory store whose writes can be made to fail, like a full disk.</summary>
    private sealed class FailingStore : ISaveStore
    {
        private readonly MemorySaveStore _inner = new();
        public volatile bool Fail;
        public string Register() => _inner.Register();
        public string? PlayerOf(string token) => _inner.PlayerOf(token);
        public WorldSave? LoadWorld(string playerId) => _inner.LoadWorld(playerId);
        public void SaveWorld(string playerId, WorldSave save) { if (Fail) throw new IOException("disk full"); _inner.SaveWorld(playerId, save); }
        public void DeleteWorld(string playerId) => _inner.DeleteWorld(playerId);
        public long AddCombatLog(string playerId, CombatLogEntry log) => _inner.AddCombatLog(playerId, log);
        public IReadOnlyList<CombatLogEntry> CombatLogs(string playerId) => _inner.CombatLogs(playerId);
    }

    private static readonly string[] Malformed =
    [
        """{"seq":1}""", """{"type":"nonsense","seq":1}""", """{"type":"hello","seq":1}""", """{"type":"hello","seq":1,"token":null}""", "[1]", "null", "7",
    ];

    [Test]
    public async Task A_malformed_first_message_is_turned_away()
    {
        await using var s = await Start();
        foreach (var text in Malformed)
        {
            await using var c = await Client.Open(s);
            await c.SendRaw(text);
            await Assert.That((await c.Expect<Refused>()).Reason).IsEqualTo("HelloExpected").Because(text);
        }
    }

    [Test]
    public async Task A_malformed_message_is_refused_and_the_connection_stays()
    {
        await using var s = await Start();
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        foreach (var text in Malformed.Append("""{"type":"previewApproach","seq":9}"""))
        {
            await c.SendRaw(text);
            await Assert.That((await c.Expect<Refused>()).Reason).IsEqualTo("BadMessage").Because(text);
        }
    }

    [Test]
    public async Task A_change_that_cannot_be_stored_does_not_happen()
    {
        var store = new FailingStore();
        await using var s = await Start(store: store);
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "default"));
        await c.Until<WorldSnapshot>();

        store.Fail = true;
        await c.Send(q => new GoToTownCmd(q));
        await Assert.That((await c.Until<Refused>()).Reason).IsEqualTo("InternalError");

        store.Fail = false;
        await c.Send(q => new LeaveTownCmd(q));                       // the party never got to the town
        await Assert.That((await c.Until<CommandResult>()).Ok).IsFalse();
        await c.Send(q => new GoToTownCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
    }

    [Test]
    public async Task A_level_whose_checkpoint_cannot_be_stored_goes_back_to_the_stored_one()
    {
        var store = new FailingStore();
        await using var s = await Start(store: store);
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "default"));
        await c.Until<WorldSnapshot>();
        await c.Send(q => new EnterLevelCmd(q, 6));
        var map = await c.Until<DungeonSnapshot>();

        store.Fail = true;
        await c.Send(q => new LeaveLevelCmd(q));
        await Assert.That((await c.Until<Refused>()).Reason).IsEqualTo("InternalError");
        var back = await c.Until<DungeonSnapshot>();
        await Assert.That(back.Phase).IsEqualTo(WirePhases.Map);
        await Assert.That(back.Here).IsEqualTo(map.Here);
    }

    [Test]
    public async Task A_session_left_alone_is_unloaded_and_comes_back_from_the_store()
    {
        await using var s = await Start(idleSeconds: 0.2);
        var hub = s.App.Services.GetRequiredService<SessionHub>();
        string token = await s.RegisterAsync();
        await using (var c = await Client.Open(s))
        {
            await c.Hello(token);
            await c.Expect<Welcome>();
            await c.Send(q => new StartSandboxCampaign(q, "default"));
            await c.Until<WorldSnapshot>();
            await Assert.That(hub.Count).IsEqualTo(1);
        }
        for (int i = 0; i < 200 && hub.Count > 0; i++) await Task.Delay(50);
        await Assert.That(hub.Count).IsEqualTo(0);

        await using var again = await Client.Open(s);
        await again.Hello(token);
        await Assert.That((await again.Expect<Welcome>()).Mode).IsEqualTo(WireModes.World);
    }

    [Test]
    public async Task A_saved_level_whose_rooms_are_gone_starts_over()
    {
        var store = new MemorySaveStore();
        var player = store.PlayerOf(store.Register())!;
        var party = new PartySpec(["fighter", "mage"]);
        var level = new LevelSpec(8);
        var save = DungeonSaves.Capture(DungeonSaves.Start(party, level, 3), party, level);
        store.SaveWorld(player, save with { Dungeon = save.Dungeon! with { Here = "a-room-of-an-older-generator", Pool = 1 } });

        var state = DungeonSaves.Resume(store, player)!.Value.State;
        await Assert.That(state.Here).IsEqualTo(state.Map.Start.Id);
        await Assert.That(state.Pool).IsEqualTo(state.PoolMax);
    }

    [Test]
    [Arguments("fighter")]
    [Arguments("fighter:dwarf:Enemy")]
    [Arguments("wizard:elf:Ally:2-2-5:Ael")]
    [Arguments("cleric:human:Ally::Corwin")]
    public async Task A_party_entry_is_written_as_it_was_read(string text) => await Assert.That(HeroEntry.Parse(text).ToString()).IsEqualTo(text);
}
