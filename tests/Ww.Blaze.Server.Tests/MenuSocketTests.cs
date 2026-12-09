using Ww.Blaze.Protocol;
using static Ww.Blaze.Server.Tests.ServerTests;
using System.Threading.Tasks;

namespace Ww.Blaze.Server.Tests;

/// <summary>M5.1: the world card of the main menu and a new game, over the socket.</summary>
public sealed class MenuSocketTests
{
    private static async Task<WorldSummaryReply> Summary(Client c)
    {
        long seq = await c.Send(q => new WorldSummaryQuery(q));
        return await c.Until<WorldSummaryReply>(r => r.ReplyTo == seq);
    }

    [Test]
    public async Task A_player_without_a_world_has_nothing_to_continue()
    {
        await using var s = await Start();
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await Assert.That((await c.Expect<Welcome>()).Mode).IsEqualTo("menu");

        var summary = await Summary(c);
        await Assert.That(summary.HasWorld).IsFalse();
    }

    [Test]
    public async Task The_world_card_names_the_dungeon_the_level_in_it_and_what_the_party_holds()
    {
        await using var s = await Start();
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "duo", 9, 500, [1, 0], 40));
        await c.Expect<WorldSnapshot>();

        var summary = await Summary(c);
        await Assert.That(summary.HasWorld).IsTrue();
        await Assert.That(summary.Title).IsEqualTo("Mossgrave Barrows, floor 5 of 5");
        await Assert.That(summary.Line).IsEqualTo("The final boss is next.");   // the title names the floor; the line does not repeat it (V2)
        await Assert.That(summary.Wounds).IsEqualTo(1);
        await Assert.That(summary.Loot).IsEqualTo(500);
        await Assert.That(summary.Essence).IsEqualTo(40);
    }

    [Test]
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
            await Assert.That((await Summary(c)).HasWorld).IsTrue();

            await c.Send(q => new NewGameCmd(q));
            await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
            await Assert.That((await Summary(c)).HasWorld).IsFalse();
            await Assert.That((await Summary(c)).HasWorld).IsFalse();
        }
        await using var again = await Client.Open(s);
        await again.Hello(token);
        await Assert.That((await again.Expect<Welcome>()).Mode).IsEqualTo("menu");
        await Assert.That((await Summary(again)).HasWorld).IsFalse();
    }

    private static HeroPickDto Wizard(string name = "Isolde") => new("wizard", "elf", "Ally", "Mind", "Mind", name);

    [Test]
    public async Task The_options_list_every_race_and_class_and_a_preview_adds_up_to_the_pool()
    {
        await using var s = await Start(development: false);
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();

        long seq = await c.Send(q => new HeroOptionsQuery(q));
        var options = await c.Until<HeroOptionsReply>(r => r.ReplyTo == seq);
        await Assert.That(options.Races.Count).IsEqualTo(6);
        await Assert.That(options.Classes.Count).IsEqualTo(9);
        await Assert.That(options.Points).IsEqualTo(9);
        foreach (var r in options.Races) await Assert.That(r.Ally.Text).IsNotEmpty();
        foreach (var k in options.Classes) await Assert.That(k.Powers).IsNotEmpty();

        seq = await c.Send(q => new HeroPreviewQuery(q, Wizard()));
        var n = (await c.Until<HeroPreviewReply>(r => r.ReplyTo == seq)).Numbers!;
        await Assert.That((n.Might, n.Agility, n.Mind)).IsEqualTo((2, 2, 5));
        await Assert.That(n.Will).IsEqualTo(15);
        await Assert.That(n.Speed).IsEqualTo(7);

        seq = await c.Send(q => new HeroPreviewQuery(q, Wizard() with { RacePoint = "Might" }));       // Might is not in the Elf's pair
        var bad = await c.Until<HeroPreviewReply>(r => r.ReplyTo == seq);
        await Assert.That(bad.Problem).IsEqualTo("BadRacePoint");
        await Assert.That(bad.Numbers).IsNull();
    }

    [Test]
    public async Task Recruiting_makes_a_one_hero_party_on_the_world_map_that_survives_a_reconnect_and_only_once()
    {
        await using var s = await Start(development: false);
        string token = await s.RegisterAsync();
        await using (var c = await Client.Open(s))
        {
            await c.Hello(token);
            await c.Expect<Welcome>();
            await c.Send(q => new CreateHeroCmd(q, Wizard("Bad:Name")));
            await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("NameCharacters");
            await c.Send(q => new CreateHeroCmd(q, Wizard(" ")));
            await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("NameEmpty");

            await c.Send(q => new CreateHeroCmd(q, Wizard()));
            await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
            var world = await c.Until<WorldSnapshot>();
            await Assert.That(world.Heroes.Single().Name).IsEqualTo("Isolde");
            await Assert.That(world.NextLevel).IsEqualTo(1);

            await c.Send(q => new CreateHeroCmd(q, Wizard("Second")));
            await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("HasParty");
            await Assert.That((await Summary(c)).HasWorld).IsTrue();
        }
        await using var again = await Client.Open(s);
        await again.Hello(token);
        await Assert.That((await again.Expect<Welcome>()).Mode).IsEqualTo("world");
        await Assert.That((await again.Until<WorldSnapshot>()).Heroes.Single().Name).IsEqualTo("Isolde");
    }
}