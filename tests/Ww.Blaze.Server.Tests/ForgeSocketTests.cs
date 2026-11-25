using Ww.Blaze.Protocol;
using Xunit;
using static Ww.Blaze.Server.Tests.ServerTests;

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
        Assert.True((await c.Until<CommandResult>()).Ok);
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

    [Fact]
    public async Task The_forge_and_the_stash_open_from_the_town_and_list_every_rune_with_three_prices()
    {
        await using var s = await Start();
        await using var c = await Open(s, 100, ["slowed:1", "heal:2"]);
        Assert.Equal("forge", (await ForgeScreen(c)).Screen);
        var f = await Forge(c);

        Assert.Equal(100, f.Essence);
        Assert.Equal(2, f.Stash.Count);
        Assert.Equal(17, f.Catalog.Count);
        var ongoing = f.Catalog.Single(i => i.Def == "ongoing");
        Assert.Equal([3 * 4, 3 * 12, 3 * 41], ongoing.Tiers.Select(t => t.Price));
        Assert.Equal([6, 18, 61], ongoing.Tiers.Select(t => t.Refund));
        Assert.Equal("damage", ongoing.Category);
        Assert.False(ongoing.Defense);
        Assert.True(f.Catalog.Single(i => i.Def == "guard").Defense);
        Assert.All(f.Catalog, i => Assert.All(i.Tiers, t => Assert.NotEmpty(t.Text)));

        Assert.Equal("stash", (await Screen(c, "stash")).Screen);               // from one screen to the next
        Assert.Equal(2, (await Forge(c)).Stash.Count);
    }

    [Fact]
    public async Task Forging_spends_essence_and_puts_a_frozen_rune_in_the_stash()
    {
        await using var s = await Start();
        await using var c = await Open(s, 50);
        var town = await ForgeScreen(c);
        Assert.Equal(50, town.Essence);

        await c.Send(q => new ForgeRuneCmd(q, "slowed", 2));                       // weight 1, tier II: 12
        Assert.True((await c.Until<CommandResult>()).Ok);
        Assert.Equal(38, (await c.Until<TownSnapshot>()).Essence);
        var f = await Forge(c);
        var rune = Assert.Single(f.Stash);
        Assert.Equal(("slowed", 2), (rune.Def, rune.Tier));
        Assert.Equal(12, rune.Price);
        Assert.Equal(6, rune.Refund);

        await c.Send(q => new ForgeRuneCmd(q, "ongoing", 3));                      // 123 essence: more than there is
        Assert.Equal("NotEnoughEssence", (await c.Until<CommandResult>()).Refusal);
        await c.Send(q => new ForgeRuneCmd(q, "nonsense", 1));
        Assert.Equal("UnknownRune", (await c.Until<CommandResult>()).Refusal);
        await c.Send(q => new ForgeRuneCmd(q, "slowed", 4));
        Assert.Equal("BadTier", (await c.Until<CommandResult>()).Refusal);
        Assert.Equal(38, (await Forge(c)).Essence);

        await c.Send(q => new BreakRuneCmd(q, rune.Serial));                        // half comes back
        Assert.True((await c.Until<CommandResult>()).Ok);
        Assert.Equal(44, (await c.Until<TownSnapshot>()).Essence);
        Assert.Empty((await Forge(c)).Stash);
    }

    [Fact]
    public async Task A_forged_rune_can_be_socketed_from_the_hero_sheet()
    {
        await using var s = await Start();
        await using var c = await Open(s, 50);
        await ForgeScreen(c);
        await c.Send(q => new ForgeRuneCmd(q, "guard", 1));
        Assert.True((await c.Until<CommandResult>()).Ok);
        await c.Until<TownSnapshot>();
        var rune = (await Forge(c)).Stash.Single();

        long seq = await c.Send(q => new HeroSheetQuery(q, 0));
        var before = (await c.Until<HeroSheetReply>(r => r.ReplyTo == seq)).Sheet;
        await c.Send(q => new SocketRuneCmd(q, 0, rune.Serial, "armor:body"));
        Assert.True((await c.Until<CommandResult>()).Ok);
        seq = await c.Send(q => new HeroSheetQuery(q, 0));
        var after = (await c.Until<HeroSheetReply>(r => r.ReplyTo == seq)).Sheet;
        Assert.Equal(before.ArmorClass.Total + 1, after.ArmorClass.Total);
        Assert.Empty((await Forge(c)).Stash);
    }

    [Fact]
    public async Task The_forge_works_on_its_screens_only_and_leaving_town_goes_through_the_square()
    {
        await using var s = await Start();
        await using var c = await Open(s);
        await c.Send(q => new GoToTownCmd(q));
        await c.Until<TownSnapshot>();

        await c.Send(q => new ForgeQuery(q));
        Assert.Equal("WrongMode", (await c.Until<Refused>()).Reason);
        await c.Send(q => new ForgeRuneCmd(q, "slowed", 1));
        Assert.Equal("WrongMode", (await c.Until<CommandResult>()).Refusal);
        await c.Send(q => new OpenTownScreenCmd(q, "market"));
        Assert.Equal("UnknownScreen", (await c.Until<CommandResult>()).Refusal);

        await Screen(c, "forge");
        await c.Send(q => new LeaveTownCmd(q));
        Assert.True((await c.Until<CommandResult>()).Ok);
        await c.Until<WorldSnapshot>();
    }

    [Fact]
    public async Task A_forged_rune_survives_a_reconnect_and_the_party_is_found_in_the_stash()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        var c = await Open(s, 50, token: token);
        await ForgeScreen(c, "stash");
        await c.Send(q => new ForgeRuneCmd(q, "slowed", 1));
        Assert.True((await c.Until<CommandResult>()).Ok);
        await c.Until<TownSnapshot>();
        await c.DisposeAsync();

        var again = await Client.Open(s);
        await using var _ = again;
        await again.Hello(token);
        Assert.Equal("stash", (await again.Expect<Welcome>()).Mode);
        Assert.Equal("stash", (await again.Expect<TownSnapshot>()).Screen);
        var f = await Forge(again);
        Assert.Equal(46, f.Essence);
        Assert.Single(f.Stash);
    }
}
