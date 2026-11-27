using Ww.Blaze.Protocol;
using static Ww.Blaze.Server.Tests.ServerTests;
using System.Threading.Tasks;

namespace Ww.Blaze.Server.Tests;

/// <summary>M4.7: the forge and the stash over the socket.</summary>
public sealed class ForgeSocketTests
{
    private static async Task<Client> Open(Running s, double essence = 100, string[]? runes = null, string? token = null)
    {
        var c = await Client.Open(s);
        await c.Hello(token ?? await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "duo", 9, 500, null, essence, runes));
        await c.Expect<WorldSnapshot>();
        return c;
    }

    private static async Task<TownSnapshot> Screen(Client c, string screen)
    {
        if (screen != "town") { }
        await c.Send(q => new OpenTownScreenCmd(q, screen));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        return await c.Until<TownSnapshot>();
    }

    private static async Task<TownSnapshot> ForgeScreen(Client c, string screen = "forge")
    {
        await c.Send(q => new GoToTownCmd(q));
        await c.Until<TownSnapshot>();
        return await Screen(c, screen);
    }

    private static async Task<ForgeDto> Forge(Client c)
    {
        long seq = await c.Send(q => new ForgeQuery(q));
        return (await c.Until<ForgeReply>(r => r.ReplyTo == seq)).Forge;
    }

    [Test]
    public async Task The_forge_and_the_stash_open_from_the_town_and_list_every_rune_with_three_prices()
    {
        await using var s = await Start();
        await using var c = await Open(s, 100, ["slowed:1", "heal:2"]);
        await Assert.That((await ForgeScreen(c)).Screen).IsEqualTo("forge");
        var f = await Forge(c);

        await Assert.That(f.Essence).IsEqualTo(100);
        await Assert.That(f.Stash.Count).IsEqualTo(2);
        await Assert.That(f.Catalog.Count).IsEqualTo(17);
        var ongoing = f.Catalog.Single(i => i.Def == "ongoing");
        await Assert.That(ongoing.Tiers.Select(t => t.Price)).IsEquivalentTo([3 * 4, 3 * 12, 3 * 41], CollectionOrdering.Matching);
        await Assert.That(ongoing.Tiers.Select(t => t.Refund)).IsEquivalentTo([6, 18, 61], CollectionOrdering.Matching);
        await Assert.That(ongoing.Category).IsEqualTo("damage");
        await Assert.That(ongoing.Defense).IsFalse();
        await Assert.That(f.Catalog.Single(i => i.Def == "guard").Defense).IsTrue();
        foreach (var i in f.Catalog) foreach (var t in i.Tiers) await Assert.That(t.Text).IsNotEmpty();

        await Assert.That((await Screen(c, "stash")).Screen).IsEqualTo("stash");               // from one screen to the next
        await Assert.That((await Forge(c)).Stash.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Forging_spends_essence_and_puts_a_frozen_rune_in_the_stash()
    {
        await using var s = await Start();
        await using var c = await Open(s, 50);
        var town = await ForgeScreen(c);
        await Assert.That(town.Essence).IsEqualTo(50);

        await c.Send(q => new ForgeRuneCmd(q, "slowed", 2));                       // weight 1, tier II: 12
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await Assert.That((await c.Until<TownSnapshot>()).Essence).IsEqualTo(38);
        var f = await Forge(c);
        var rune = await Assert.That(f.Stash).HasSingleItem();
        await Assert.That((rune.Def, rune.Tier)).IsEqualTo(("slowed", 2));
        await Assert.That(rune.Price).IsEqualTo(12);
        await Assert.That(rune.Refund).IsEqualTo(6);

        await c.Send(q => new ForgeRuneCmd(q, "ongoing", 3));                      // 123 essence: more than there is
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("NotEnoughEssence");
        await c.Send(q => new ForgeRuneCmd(q, "nonsense", 1));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("UnknownRune");
        await c.Send(q => new ForgeRuneCmd(q, "slowed", 4));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("BadTier");
        await Assert.That((await Forge(c)).Essence).IsEqualTo(38);

        await c.Send(q => new BreakRuneCmd(q, rune.Serial));                        // half comes back
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await Assert.That((await c.Until<TownSnapshot>()).Essence).IsEqualTo(44);
        await Assert.That((await Forge(c)).Stash).IsEmpty();
    }

    [Test]
    public async Task A_forged_rune_can_be_socketed_from_the_hero_sheet()
    {
        await using var s = await Start();
        await using var c = await Open(s, 50);
        await ForgeScreen(c);
        await c.Send(q => new ForgeRuneCmd(q, "guard", 1));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await c.Until<TownSnapshot>();
        var rune = (await Forge(c)).Stash.Single();

        long seq = await c.Send(q => new HeroSheetQuery(q, 0));
        var before = (await c.Until<HeroSheetReply>(r => r.ReplyTo == seq)).Sheet;
        await c.Send(q => new SocketRuneCmd(q, 0, rune.Serial, "armor:body"));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        seq = await c.Send(q => new HeroSheetQuery(q, 0));
        var after = (await c.Until<HeroSheetReply>(r => r.ReplyTo == seq)).Sheet;
        await Assert.That(after.ArmorClass.Total).IsEqualTo(before.ArmorClass.Total + 1);
        await Assert.That((await Forge(c)).Stash).IsEmpty();
    }

    [Test]
    public async Task The_forge_works_on_its_screens_only_and_leaving_town_goes_through_the_square()
    {
        await using var s = await Start();
        await using var c = await Open(s);
        await c.Send(q => new GoToTownCmd(q));
        await c.Until<TownSnapshot>();

        await c.Send(q => new ForgeQuery(q));
        await Assert.That((await c.Until<Refused>()).Reason).IsEqualTo("WrongMode");
        await c.Send(q => new ForgeRuneCmd(q, "slowed", 1));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("WrongMode");
        await c.Send(q => new OpenTownScreenCmd(q, "market"));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("UnknownScreen");

        await Screen(c, "forge");
        await c.Send(q => new LeaveTownCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await c.Until<WorldSnapshot>();
    }

    [Test]
    public async Task A_forged_rune_survives_a_reconnect_and_the_party_is_found_in_the_stash()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        var c = await Open(s, 50, token: token);
        await ForgeScreen(c, "stash");
        await c.Send(q => new ForgeRuneCmd(q, "slowed", 1));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await c.Until<TownSnapshot>();
        await c.DisposeAsync();

        var again = await Client.Open(s);
        await using var _ = again;
        await again.Hello(token);
        await Assert.That((await again.Expect<Welcome>()).Mode).IsEqualTo("stash");
        await Assert.That((await again.Expect<TownSnapshot>()).Screen).IsEqualTo("stash");
        var f = await Forge(again);
        await Assert.That(f.Essence).IsEqualTo(46);
        await Assert.That(f.Stash).HasSingleItem();
    }
}