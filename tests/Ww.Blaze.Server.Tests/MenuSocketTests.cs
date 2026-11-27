using Ww.Blaze.Protocol;
using Xunit;
using static Ww.Blaze.Server.Tests.ServerTests;

namespace Ww.Blaze.Server.Tests;

/// <summary>M5.1: the world card of the main menu and a new game, over the socket.</summary>
public sealed class MenuSocketTests
{
    private static async Task<WorldSummaryReply> Summary(Client c)
    {
        long seq = await c.Send(q => new WorldSummaryQuery(q));
        return await c.Until<WorldSummaryReply>(r => r.ReplyTo == seq);
    }

    [Fact]
    public async Task A_player_without_a_world_has_nothing_to_continue()
    {
        await using var s = await Start();
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        Assert.Equal("menu", (await c.Expect<Welcome>()).Mode);

        var summary = await Summary(c);
        Assert.False(summary.HasWorld);
    }

    [Fact]
    public async Task The_world_card_names_the_dungeon_the_level_in_it_and_what_the_party_holds()
    {
        await using var s = await Start();
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "duo", 9, 500, [1, 0], 40));
        await c.Expect<WorldSnapshot>();

        var summary = await Summary(c);
        Assert.True(summary.HasWorld);
        Assert.Equal("Mossgrave Barrows, level 5 of 5", summary.Title);
        Assert.StartsWith("Level 10 is next", summary.Line);
        Assert.Equal(1, summary.Wounds);
        Assert.Equal(500, summary.Loot);
        Assert.Equal(40, summary.Essence);
    }

    [Fact]
    public async Task A_new_game_deletes_the_world_for_good_and_a_reconnect_finds_the_menu()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        await using (var c = await Client.Open(s))
        {
            await c.Hello(token);
            await c.Expect<Welcome>();
            await c.Send(q => new StartSandboxCampaign(q, "duo", 9, 500));
            await c.Expect<WorldSnapshot>();
            Assert.True((await Summary(c)).HasWorld);

            await c.Send(q => new NewGameCmd(q));
            Assert.True((await c.Until<CommandResult>()).Ok);
            Assert.False((await Summary(c)).HasWorld);
            Assert.False((await Summary(c)).HasWorld);
        }
        await using var again = await Client.Open(s);
        await again.Hello(token);
        Assert.Equal("menu", (await again.Expect<Welcome>()).Mode);
        Assert.False((await Summary(again)).HasWorld);
    }

    private static HeroPickDto Wizard(string name = "Isolde") => new("wizard", "elf", "Ally", "Mind", "Mind", name);

    [Fact]
    public async Task The_options_list_every_race_and_class_and_a_preview_adds_up_to_the_pool()
    {
        await using var s = await Start(development: false);
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();

        long seq = await c.Send(q => new HeroOptionsQuery(q));
        var options = await c.Until<HeroOptionsReply>(r => r.ReplyTo == seq);
        Assert.Equal(6, options.Races.Count);
        Assert.Equal(9, options.Classes.Count);
        Assert.Equal(9, options.Points);
        Assert.All(options.Races, r => Assert.NotEmpty(r.Ally.Text));
        Assert.All(options.Classes, k => Assert.NotEmpty(k.Powers));

        seq = await c.Send(q => new HeroPreviewQuery(q, Wizard()));
        var n = (await c.Until<HeroPreviewReply>(r => r.ReplyTo == seq)).Numbers!;
        Assert.Equal((2, 2, 5), (n.Might, n.Agility, n.Mind));
        Assert.Equal(15, n.Will);
        Assert.Equal(7, n.Speed);

        seq = await c.Send(q => new HeroPreviewQuery(q, Wizard() with { RacePoint = "Might" }));       // Might is not in the Elf's pair
        var bad = await c.Until<HeroPreviewReply>(r => r.ReplyTo == seq);
        Assert.Equal("BadRacePoint", bad.Problem);
        Assert.Null(bad.Numbers);
    }

    [Fact]
    public async Task Recruiting_makes_a_one_hero_party_on_the_world_map_that_survives_a_reconnect_and_only_once()
    {
        await using var s = await Start(development: false);
        string token = await s.RegisterAsync();
        await using (var c = await Client.Open(s))
        {
            await c.Hello(token);
            await c.Expect<Welcome>();
            await c.Send(q => new CreateHeroCmd(q, Wizard("Bad:Name")));
            Assert.Equal("NameCharacters", (await c.Until<CommandResult>()).Refusal);
            await c.Send(q => new CreateHeroCmd(q, Wizard(" ")));
            Assert.Equal("NameEmpty", (await c.Until<CommandResult>()).Refusal);

            await c.Send(q => new CreateHeroCmd(q, Wizard()));
            Assert.True((await c.Until<CommandResult>()).Ok);
            var world = await c.Until<WorldSnapshot>();
            Assert.Equal("Isolde", world.Heroes.Single().Name);
            Assert.Equal(1, world.NextLevel);

            await c.Send(q => new CreateHeroCmd(q, Wizard("Second")));
            Assert.Equal("HasParty", (await c.Until<CommandResult>()).Refusal);
            Assert.True((await Summary(c)).HasWorld);
        }
        await using var again = await Client.Open(s);
        await again.Hello(token);
        Assert.Equal("world", (await again.Expect<Welcome>()).Mode);
        Assert.Equal("Isolde", (await again.Until<WorldSnapshot>()).Heroes.Single().Name);
    }
}
