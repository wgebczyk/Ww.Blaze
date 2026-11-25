using Ww.Blaze.Protocol;
using Xunit;
using static Ww.Blaze.Server.Tests.ServerTests;

namespace Ww.Blaze.Server.Tests;

/// <summary>Runes and gear count in fights: what a hero wears and what he has socketed or respecced in the town is what he fights with in the next level.</summary>
public sealed class GearInFightsSocketTests
{
    private static async Task<Client> Open(Running s, string[] runes, string? token = null)
    {
        var c = await Client.Open(s);
        await c.Hello(token ?? await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "duo", 9, 500, null, 100, runes));
        await c.Expect<WorldSnapshot>();
        return c;
    }

    private static async Task<HeroSheetDto> Sheet(Client c, int hero)
    {
        long seq = await c.Send(q => new HeroSheetQuery(q, hero));
        return (await c.Until<HeroSheetReply>(r => r.ReplyTo == seq)).Sheet;
    }

    private static async Task OkCommand(Client c, Func<long, ClientMessage> make)
    {
        await c.Send(make);
        Assert.True((await c.Until<CommandResult>()).Ok);
    }

    /// <summary>From the town to the first fight of the next level; the units of the fight.</summary>
    private static async Task<IReadOnlyList<UnitDto>> FirstFight(Client c)
    {
        await c.Send(q => new LeaveTownCmd(q));
        await c.Until<WorldSnapshot>();
        await c.Send(q => new EnterLevelCmd(q, 10));
        var map = await c.Until<DungeonSnapshot>();
        await c.Send(q => new MoveToRoomCmd(q, map.Map.Rooms.First(r => r.CanEnter && r.Kind != "boss").Id));
        return (await c.Until<CombatSnapshot>()).Units;
    }

    [Fact]
    public async Task A_guard_rune_and_a_respec_made_in_the_town_are_in_the_defenses_of_the_hero_in_the_next_fight()
    {
        await using var s = await Start();
        await using var c = await Open(s, ["guard:1"]);
        await c.Send(q => new GoToTownCmd(q));
        await c.Until<TownSnapshot>();

        var plain = await Sheet(c, 0);
        await c.Send(q => new SocketRuneCmd(q, 0, plain.Stash.Single().Rune.Serial, "armor:body"));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var guarded = await Sheet(c, 0);
        Assert.Equal(plain.ArmorClass.Total + 1, guarded.ArmorClass.Total);

        // a respec that drops the heavy armor
        await c.Send(q => new OpenTownScreenCmd(q, "partyHall"));
        await c.Until<TownSnapshot>();
        await c.Send(q => new RespecCmd(q, 0, 7, 7, plain.Pool - 14));
        Assert.True((await c.Until<CommandResult>()).Ok);
        await c.Until<TownSnapshot>();
        var stacked = await Sheet(c, 0);
        Assert.True(stacked.ArmorClass.Total < guarded.ArmorClass.Total);

        await c.Send(q => new OpenTownScreenCmd(q, "town"));
        await c.Until<TownSnapshot>();
        var units = await FirstFight(c);
        var hero0 = units.First(u => u.IsHero && u.Id == 0);
        var hero1 = units.Single(u => u.IsHero && u.Id == 1);
        var sheet1 = await Sheet(c, 1);

        Assert.Equal((stacked.ArmorClass.Total, stacked.Fortitude.Total, stacked.Reflex.Total, stacked.Will.Total), (hero0.Defenses.ArmorClass, hero0.Defenses.Fortitude, hero0.Defenses.Reflex, hero0.Defenses.Will));
        Assert.Equal((sheet1.ArmorClass.Total, sheet1.Fortitude.Total, sheet1.Reflex.Total, sheet1.Will.Total), (hero1.Defenses.ArmorClass, hero1.Defenses.Fortitude, hero1.Defenses.Reflex, hero1.Defenses.Will));
    }

    [Fact]
    public async Task A_level_in_progress_comes_back_after_a_restart_with_the_same_gear()
    {
        string file = Path.Combine(Path.GetTempPath(), $"blaze-gear-{Guid.NewGuid():N}.db");
        try
        {
            string token;
            int ac;
            await using (var first = await Start(saveFile: file))
            {
                token = await first.RegisterAsync();
                await using var c = await Open(first, ["guard:1"], token);
                await c.Send(q => new GoToTownCmd(q));
                await c.Until<TownSnapshot>();
                var sheet = await Sheet(c, 0);
                await c.Send(q => new SocketRuneCmd(q, 0, sheet.Stash.Single().Rune.Serial, "armor:body"));
                Assert.True((await c.Until<CommandResult>()).Ok);
                ac = (await Sheet(c, 0)).ArmorClass.Total;
                var units = await FirstFight(c);
                Assert.Equal(ac, units.First(u => u.IsHero && u.Id == 0).Defenses.ArmorClass);
            }

            await using var second = await Start(saveFile: file);
            var again = await Client.Open(second);
            await using var _ = again;
            await again.Hello(token);
            await again.Expect<Welcome>();
            var map = await again.Until<DungeonSnapshot>();                              // the level comes back on its map
            await again.Send(q => new MoveToRoomCmd(q, map.Map.Rooms.First(r => r.CanEnter && r.Kind != "boss").Id));
            var resumed = (await again.Until<CombatSnapshot>()).Units;
            Assert.Equal(ac, resumed.First(u => u.IsHero && u.Id == 0).Defenses.ArmorClass);
        }
        finally
        {
            foreach (var f in new[] { file, file + "-wal", file + "-shm" }) try { File.Delete(f); } catch (IOException) { }
        }
    }
}
