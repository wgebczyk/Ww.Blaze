using System.IO;
using Ww.Blaze.Protocol;
using static Ww.Blaze.Server.Tests.ServerTests;
using System.Threading.Tasks;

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

    [Test]
    public async Task The_sheet_is_there_outside_the_town_with_numbers_that_add_up_and_runes_locked()
    {
        await using var s = await Start();
        await using var c = await Open(s, "slowed:1", "guard:1");
        var sheet = await Sheet(c);

        await Assert.That(sheet.ClassId).IsEqualTo("duelist");
        await Assert.That(sheet.Race).IsEqualTo("dwarf");
        await Assert.That(sheet.Level).IsEqualTo(10);
        await Assert.That(sheet.CanChangeRunes).IsFalse();
        await Assert.That(sheet.ArmorClass.Parts.Sum(p => p.Value)).IsEqualTo(sheet.ArmorClass.Total);
        await Assert.That(sheet.ArmorClass.Total).IsEqualTo(10 + 4 * 3 + 2);                      // heavy tier 4 pieces and the shield
        await Assert.That(sheet.Pool).IsEqualTo(sheet.Might + sheet.Agility + sheet.Mind);
        await Assert.That(sheet.Armor.Count).IsEqualTo(3);
        await Assert.That(sheet.Powers).IsNotEmpty();
        await Assert.That(sheet.Stash.Count).IsEqualTo(2);
        await Assert.That(sheet.Essence).IsEqualTo(100);
        await Assert.That(sheet.Problems).IsEmpty();

        await c.Send(q => new SocketRuneCmd(q, 0, sheet.Stash[0].Rune.Serial, "weapon"));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("WrongMode");

        await c.Send(q => new HeroSheetQuery(q, 9));
        await Assert.That((await c.Until<Refused>()).Reason).IsEqualTo("UnknownHero");
    }

    [Test]
    public async Task In_the_town_runes_go_into_sockets_move_and_come_back_and_the_numbers_follow()
    {
        await using var s = await Start();
        await using var c = await Open(s, "slowed:1", "guard:1", "ongoing:2");
        var before = await Sheet(c);
        await GoToTown(c);
        await Assert.That((await Sheet(c)).CanChangeRunes).IsTrue();

        int guard = before.Stash.Single(r => r.Rune.Def == "guard").Rune.Serial;
        int slowed = before.Stash.Single(r => r.Rune.Def == "slowed").Rune.Serial;
        int ongoing = before.Stash.Single(r => r.Rune.Def == "ongoing").Rune.Serial;

        await c.Send(q => new SocketRuneCmd(q, 0, guard, "armor:body"));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var s1 = await Sheet(c);
        await Assert.That(s1.ArmorClass.Total).IsEqualTo(before.ArmorClass.Total + 1);
        await Assert.That(s1.Armor.Single(a => a.Slot == "body").Rune!.Def).IsEqualTo("guard");
        await Assert.That(s1.Stash.Any(r => r.Rune.Serial == guard)).IsFalse();

        await c.Send(q => new SocketRuneCmd(q, 0, slowed, "armor:helmet"));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("NeedsDefenseRune");
        await c.Send(q => new SocketRuneCmd(q, 0, guard, "weapon"));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("NotInStash");

        await c.Send(q => new SocketRuneCmd(q, 0, slowed, "weapon"));                // one-handed: slowed or push
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        string power = (await Sheet(c)).Powers.First(p => p.Sockets > 0).Id;
        await c.Send(q => new MoveRuneCmd(q, 0, slowed, "power:" + power));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var s2 = await Sheet(c);
        await Assert.That(s2.Weapon!.Rune).IsNull();
        var moved = s2.Powers.Single(p => p.Id == power);
        await Assert.That(moved.Runes.Select(r => r.Serial)).IsEquivalentTo([slowed], CollectionOrdering.Matching);
        await Assert.That(moved.Hit).IsEqualTo(moved.PlainHit - 1);                                  // Slowed costs 1

        await c.Send(q => new UnsocketRuneCmd(q, 0, guard));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var s3 = await Sheet(c);
        await Assert.That(s3.ArmorClass.Total).IsEqualTo(before.ArmorClass.Total);
        await Assert.That(s3.Stash.Any(r => r.Rune.Serial == guard)).IsTrue();

        await c.Send(q => new BreakRuneCmd(q, ongoing));                              // 3 x 12 / 2 = 18
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var s4 = await Sheet(c);
        await Assert.That(s4.Essence).IsEqualTo(118);
        await Assert.That(s4.Stash.Any(r => r.Rune.Serial == ongoing)).IsFalse();

        await c.Send(q => new BreakRuneCmd(q, slowed));                               // socketed in a power: taken out, then broken (4 / 2)
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var s5 = await Sheet(c);
        await Assert.That(s5.Essence).IsEqualTo(120);
        await Assert.That(s5.Powers.Single(p => p.Id == power).Runes).IsEmpty();
    }

    [Test]
    public async Task Stash_runes_say_whether_they_fit_the_socket_asked_about_and_why_not()
    {
        await using var s = await Start();
        await using var c = await Open(s, "ongoing:1", "guard:1", "dazed:1", "slowed:1");
        await GoToTown(c);
        var first = (await Sheet(c)).Powers.First(p => p.Sockets >= 2).Id;
        var fit = await Sheet(c, 0, "power:" + first);
        await Assert.That(fit.Target).IsEqualTo("power:" + first);
        await Assert.That(fit.Stash.Single(r => r.Rune.Def == "ongoing").Fits).IsTrue();
        await Assert.That(fit.Stash.Single(r => r.Rune.Def == "guard").Fits).IsFalse();
        await Assert.That(fit.Stash.Single(r => r.Rune.Def == "guard").WhyNot).IsNotNull();

        int slowed = fit.Stash.Single(r => r.Rune.Def == "slowed").Rune.Serial;
        await c.Send(q => new SocketRuneCmd(q, 0, slowed, "power:" + first));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var after = await Sheet(c, 0, "power:" + first);
        var dazed = after.Stash.Single(r => r.Rune.Def == "dazed");
        await Assert.That(dazed.Fits).IsFalse();
        await Assert.That(dazed.WhyNot).Contains("already fills");                                // Slowed holds the Status category
    }

    [Test]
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
                await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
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
                await Assert.That(sheet.Armor.Single(a => a.Slot == "belt").Rune!.Def).IsEqualTo("guard");
                await Assert.That(sheet.Armor.Single(a => a.Slot == "belt").Rune!.Tier).IsEqualTo(2);
                await Assert.That(sheet.Stash).IsEmpty();
                await Assert.That(sheet.Essence).IsEqualTo(7);
            }
        }
        finally { try { File.Delete(file); } catch (IOException) { } }
    }
}