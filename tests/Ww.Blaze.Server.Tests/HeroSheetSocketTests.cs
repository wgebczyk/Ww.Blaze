using Ww.Blaze.Protocol;
using Xunit;
using static Ww.Blaze.Server.Tests.ServerTests;

namespace Ww.Blaze.Server.Tests;

/// <summary>M4.5: the hero sheet and the rune commands over the socket.</summary>
public sealed class HeroSheetSocketTests
{
    private static async Task<Client> Open(Running s, params string[] runes)
    {
        var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "duo", 9, 500, null, 100, runes));
        await c.Expect<WorldSnapshot>();
        return c;
    }

    private static async Task<HeroSheetDto> Sheet(Client c, int hero = 0, string? target = null)
    {
        long seq = await c.Send(q => new HeroSheetQuery(q, hero, target));
        var reply = await c.Until<HeroSheetReply>(r => r.ReplyTo == seq);
        return reply.Sheet;
    }

    private static async Task GoToTown(Client c)
    {
        await c.Send(q => new GoToTownCmd(q));
        await c.Until<TownSnapshot>();
    }

    [Fact]
    public async Task The_sheet_is_there_outside_the_town_with_numbers_that_add_up_and_runes_locked()
    {
        await using var s = await Start();
        await using var c = await Open(s, "slowed:1", "guard:1");
        var sheet = await Sheet(c);

        Assert.Equal("duelist", sheet.ClassId);
        Assert.Equal("dwarf", sheet.Race);
        Assert.Equal(10, sheet.Level);
        Assert.False(sheet.CanChangeRunes);
        Assert.Equal(sheet.ArmorClass.Total, sheet.ArmorClass.Parts.Sum(p => p.Value));
        Assert.Equal(10 + 4 * 3 + 2, sheet.ArmorClass.Total);                      // heavy tier 4 pieces and the shield
        Assert.Equal(sheet.Might + sheet.Agility + sheet.Mind, sheet.Pool);
        Assert.Equal(3, sheet.Armor.Count);
        Assert.NotEmpty(sheet.Powers);
        Assert.Equal(2, sheet.Stash.Count);
        Assert.Equal(100, sheet.Essence);
        Assert.Empty(sheet.Problems);

        await c.Send(q => new SocketRuneCmd(q, 0, sheet.Stash[0].Rune.Serial, "weapon"));
        Assert.Equal("WrongMode", (await c.Until<CommandResult>()).Refusal);

        await c.Send(q => new HeroSheetQuery(q, 9));
        Assert.Equal("UnknownHero", (await c.Until<Refused>()).Reason);
    }

    [Fact]
    public async Task In_the_town_runes_go_into_sockets_move_and_come_back_and_the_numbers_follow()
    {
        await using var s = await Start();
        await using var c = await Open(s, "slowed:1", "guard:1", "ongoing:2");
        var before = await Sheet(c);
        await GoToTown(c);
        Assert.True((await Sheet(c)).CanChangeRunes);

        int guard = before.Stash.Single(r => r.Rune.Def == "guard").Rune.Serial;
        int slowed = before.Stash.Single(r => r.Rune.Def == "slowed").Rune.Serial;
        int ongoing = before.Stash.Single(r => r.Rune.Def == "ongoing").Rune.Serial;

        await c.Send(q => new SocketRuneCmd(q, 0, guard, "armor:body"));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var s1 = await Sheet(c);
        Assert.Equal(before.ArmorClass.Total + 1, s1.ArmorClass.Total);
        Assert.Equal("guard", s1.Armor.Single(a => a.Slot == "body").Rune!.Def);
        Assert.DoesNotContain(s1.Stash, r => r.Rune.Serial == guard);

        await c.Send(q => new SocketRuneCmd(q, 0, slowed, "armor:helmet"));
        Assert.Equal("NeedsDefenseRune", (await c.Until<CommandResult>()).Refusal);
        await c.Send(q => new SocketRuneCmd(q, 0, guard, "weapon"));
        Assert.Equal("NotInStash", (await c.Until<CommandResult>()).Refusal);

        await c.Send(q => new SocketRuneCmd(q, 0, slowed, "weapon"));                // one-handed: slowed or push
        Assert.True((await c.Until<CommandResult>()).Ok);
        string power = (await Sheet(c)).Powers.First(p => p.Sockets > 0).Id;
        await c.Send(q => new MoveRuneCmd(q, 0, slowed, "power:" + power));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var s2 = await Sheet(c);
        Assert.Null(s2.Weapon!.Rune);
        var moved = s2.Powers.Single(p => p.Id == power);
        Assert.Equal([slowed], moved.Runes.Select(r => r.Serial));
        Assert.Equal(moved.PlainHit - 1, moved.Hit);                                  // Slowed costs 1

        await c.Send(q => new UnsocketRuneCmd(q, 0, guard));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var s3 = await Sheet(c);
        Assert.Equal(before.ArmorClass.Total, s3.ArmorClass.Total);
        Assert.Contains(s3.Stash, r => r.Rune.Serial == guard);

        await c.Send(q => new BreakRuneCmd(q, ongoing));                              // 3 x 12 / 2 = 18
        Assert.True((await c.Until<CommandResult>()).Ok);
        var s4 = await Sheet(c);
        Assert.Equal(118, s4.Essence);
        Assert.DoesNotContain(s4.Stash, r => r.Rune.Serial == ongoing);

        await c.Send(q => new BreakRuneCmd(q, slowed));                               // socketed in a power: taken out, then broken (4 / 2)
        Assert.True((await c.Until<CommandResult>()).Ok);
        var s5 = await Sheet(c);
        Assert.Equal(120, s5.Essence);
        Assert.Empty(s5.Powers.Single(p => p.Id == power).Runes);
    }

    [Fact]
    public async Task Stash_runes_say_whether_they_fit_the_socket_asked_about_and_why_not()
    {
        await using var s = await Start();
        await using var c = await Open(s, "ongoing:1", "guard:1", "dazed:1", "slowed:1");
        await GoToTown(c);
        var first = (await Sheet(c)).Powers.First(p => p.Sockets >= 2).Id;
        var fit = await Sheet(c, 0, "power:" + first);
        Assert.Equal("power:" + first, fit.Target);
        Assert.True(fit.Stash.Single(r => r.Rune.Def == "ongoing").Fits);
        Assert.False(fit.Stash.Single(r => r.Rune.Def == "guard").Fits);
        Assert.NotNull(fit.Stash.Single(r => r.Rune.Def == "guard").WhyNot);

        int slowed = fit.Stash.Single(r => r.Rune.Def == "slowed").Rune.Serial;
        await c.Send(q => new SocketRuneCmd(q, 0, slowed, "power:" + first));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var after = await Sheet(c, 0, "power:" + first);
        var dazed = after.Stash.Single(r => r.Rune.Def == "dazed");
        Assert.False(dazed.Fits);
        Assert.Contains("already fills", dazed.WhyNot);                                // Slowed holds the Status category
    }

    [Fact]
    public async Task Runes_and_gear_survive_a_restart()
    {
        string file = Path.Combine(Path.GetTempPath(), $"blaze-gear-{Guid.NewGuid():N}.db");
        try
        {
            string token;
            await using (var s = await Start(saveFile: file))
            {
                token = await s.RegisterAsync();
                var c = await Client.Open(s);
                await c.Hello(token);
                await c.Expect<Welcome>();
                await c.Send(q => new StartSandboxCampaign(q, "duo", 9, 500, null, 7, ["guard:2"]));
                await c.Expect<WorldSnapshot>();
                await GoToTown(c);
                int guard = (await Sheet(c)).Stash.Single().Rune.Serial;
                await c.Send(q => new SocketRuneCmd(q, 1, guard, "armor:belt"));
                Assert.True((await c.Until<CommandResult>()).Ok);
                await c.DisposeAsync();
            }
            await using (var s = await Start(saveFile: file))
            {
                var c = await Client.Open(s);
                await using var _ = c;
                await c.Hello(token);
                await c.Expect<Welcome>();
                await c.Until<TownSnapshot>();
                var sheet = await Sheet(c, 1);
                Assert.Equal("guard", sheet.Armor.Single(a => a.Slot == "belt").Rune!.Def);
                Assert.Equal(2, sheet.Armor.Single(a => a.Slot == "belt").Rune!.Tier);
                Assert.Empty(sheet.Stash);
                Assert.Equal(7, sheet.Essence);
            }
        }
        finally { try { File.Delete(file); } catch (IOException) { } }
    }
}
