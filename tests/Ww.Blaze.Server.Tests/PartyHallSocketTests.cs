using Ww.Blaze.Protocol;
using static Ww.Blaze.Server.Tests.ServerTests;
using System.Threading.Tasks;

namespace Ww.Blaze.Server.Tests;

/// <summary>M4.6: the party hall and the respec over the socket.</summary>
public sealed class PartyHallSocketTests
{
    private static async Task<Client> Open(Running s, double loot = 1000, int freeUndo = 0, string? token = null)
    {
        var c = await Client.Open(s);
        await c.Hello(token ?? await s.RegisterAsync());
        await c.Expect<Welcome>();
        await c.Send(q => new StartSandboxCampaign(q, "duo", 9, loot, null, 0, null, freeUndo));
        await c.Expect<WorldSnapshot>();
        return c;
    }

    private static async Task<TownSnapshot> Hall(Client c)
    {
        await c.Send(q => new GoToTownCmd(q));
        await c.Until<TownSnapshot>();
        await c.Send(q => new OpenTownScreenCmd(q, "partyHall"));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        return await c.Until<TownSnapshot>();
    }

    private static async Task<RespecPreviewDto> Preview(Client c, int hero = 0, int? might = null, int? agility = null, int? mind = null)
    {
        long seq = await c.Send(q => new RespecPreviewQuery(q, hero, might, agility, mind));
        return (await c.Until<RespecPreviewReply>(r => r.ReplyTo == seq)).Preview;
    }

    private static async Task<HeroSheetDto> Sheet(Client c, int hero = 0)
    {
        long seq = await c.Send(q => new HeroSheetQuery(q, hero));
        return (await c.Until<HeroSheetReply>(r => r.ReplyTo == seq)).Sheet;
    }

    [Test]
    public async Task The_party_hall_opens_from_the_town_and_asks_about_a_hero_as_he_is()
    {
        await using var s = await Start();
        await using var c = await Open(s);
        var hall = await Hall(c);
        await Assert.That(hall.Screen).IsEqualTo("partyHall");
        await Assert.That(hall.RespecPrice > 0).IsTrue();
        await Assert.That(hall.RespecPrice).IsEqualTo(Math.Round(1.5 * Ww.Blaze.Content.Baseline.Cost(10), MidpointRounding.AwayFromZero));

        var sheet = await Sheet(c);
        var p = await Preview(c);
        await Assert.That((p.Might, p.Agility, p.Mind)).IsEqualTo((sheet.Might, sheet.Agility, sheet.Mind));
        await Assert.That((p.NewMight, p.NewAgility, p.NewMind)).IsEqualTo((p.Might, p.Agility, p.Mind));
        await Assert.That(p.Valid).IsTrue();
        await Assert.That(p.Moved).IsEqualTo(0);
        await Assert.That(p.Price).IsEqualTo(0);
        await Assert.That(p.Pool).IsEqualTo(sheet.Pool);
        await Assert.That(p.Floor).IsEqualTo(7);
        await Assert.That(p.Roles.Count).IsEqualTo(3);
        await Assert.That(p.Changes.Count).IsEqualTo(6);
        foreach (var ch in p.Changes) await Assert.That(ch.Now).IsEqualTo(ch.Was);
        await Assert.That(p.NewProblems).IsEmpty();
    }

    [Test]
    public async Task A_distribution_that_breaks_the_pool_or_the_floor_is_called_invalid_and_cannot_be_confirmed()
    {
        await using var s = await Start();
        await using var c = await Open(s);
        await Hall(c);
        var p = await Preview(c);

        var tooFew = await Preview(c, 0, p.Might - 1, p.Agility, p.Mind);
        await Assert.That(tooFew.Valid).IsFalse();
        await Assert.That(tooFew.WhyNot).Contains("1 points are still to place");
        var belowFloor = await Preview(c, 0, 6, p.Agility, p.Mind + p.Might - 6);
        await Assert.That(belowFloor.Valid).IsFalse();
        await Assert.That(belowFloor.WhyNot).Contains("below 7");

        await c.Send(q => new RespecCmd(q, 0, p.Might - 1, p.Agility, p.Mind));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("BadAttributes");
        await c.Send(q => new RespecCmd(q, 0, p.Might, p.Agility, p.Mind));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("NothingToChange");
        await c.Send(q => new RespecCmd(q, 9, 10, 10, 16));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("UnknownHero");
    }

    [Test]
    public async Task A_stacked_build_shows_the_gear_that_would_stop_fitting_and_costs_the_respec_price()
    {
        await using var s = await Start();
        await using var c = await Open(s, 500);
        var hall = await Hall(c);
        var p = await Preview(c, 0, 7, 7, (await Preview(c)).Pool - 14);

        await Assert.That(p.Valid).IsTrue();
        await Assert.That(p.NewProblems).IsNotEmpty();
        await Assert.That(p.NewProblems.Any(x => x.Item.StartsWith("armor"))).IsTrue();
        await Assert.That(p.Changes.Any(ch => ch.Name == "Armor Class" && ch.Now < ch.Was)).IsTrue();
        await Assert.That(p.Price).IsEqualTo(hall.RespecPrice);
        await Assert.That(p.Free).IsFalse();
        await Assert.That(p.CanPay).IsTrue();
        await Assert.That(p.Loot).IsEqualTo(500 - hall.FeePaid);
    }

    [Test]
    public async Task Confirming_spends_the_loot_changes_the_attributes_and_the_sheet_lists_the_gear_that_no_longer_fits()
    {
        await using var s = await Start();
        await using var c = await Open(s, 500);
        var hall = await Hall(c);
        var before = await Sheet(c);
        int might = 7, agility = 7, mind = before.Pool - 14;

        await c.Send(q => new RespecCmd(q, 0, might, agility, mind));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var after = await c.Until<TownSnapshot>();
        await Assert.That(after.Screen).IsEqualTo("partyHall");
        await Assert.That(after.Loot).IsEqualTo(hall.Loot - hall.RespecPrice);

        var sheet = await Sheet(c);
        await Assert.That((sheet.Might, sheet.Agility, sheet.Mind)).IsEqualTo((might, agility, mind));
        await Assert.That(sheet.Problems).IsNotEmpty();
        await Assert.That(sheet.ArmorClass.Total < before.ArmorClass.Total).IsTrue();
        await Assert.That(sheet.Armor.Any(a => !a.Worn)).IsTrue();

        // the second hero is untouched
        var other = await Sheet(c, 1);
        await Assert.That(other.Problems).IsEmpty();

        // and he can go back for the same price
        await c.Send(q => new RespecCmd(q, 0, before.Might, before.Agility, before.Mind));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await Assert.That((await c.Until<TownSnapshot>()).Loot).IsEqualTo(hall.Loot - 2 * hall.RespecPrice);
        await Assert.That((await Sheet(c)).Problems).IsEmpty();
    }

    [Test]
    public async Task A_party_that_cannot_pay_is_refused_and_nothing_changes()
    {
        await using var s = await Start();
        await using var c = await Open(s, 5);
        var hall = await Hall(c);
        await Assert.That(hall.Loot < hall.RespecPrice).IsTrue();
        var p = await Preview(c);
        var asked = await Preview(c, 0, p.Might + 1, p.Agility - 1, p.Mind);
        await Assert.That(asked.CanPay).IsFalse();

        await c.Send(q => new RespecCmd(q, 0, p.Might + 1, p.Agility - 1, p.Mind));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("CannotAfford");
        await Assert.That((await Sheet(c)).Might).IsEqualTo(p.Might);
    }

    [Test]
    public async Task The_free_undo_covers_the_points_of_the_last_level_up_once()
    {
        await using var s = await Start();
        await using var c = await Open(s, 0, freeUndo: 3);
        var hall = await Hall(c);
        double loot = hall.Loot;
        var p = await Preview(c);
        await Assert.That(p.FreeUndo).IsEqualTo(3);

        var small = await Preview(c, 0, p.Might + 2, p.Agility - 2, p.Mind);
        await Assert.That(small.Free).IsTrue();
        await Assert.That(small.Price).IsEqualTo(0);
        var big = await Preview(c, 0, p.Might + 4, p.Agility - 4, p.Mind);
        await Assert.That(big.Free).IsFalse();                                                  // more than 3 points moved
        await Assert.That(big.Price).IsEqualTo(hall.RespecPrice);

        await c.Send(q => new RespecCmd(q, 0, p.Might + 2, p.Agility - 2, p.Mind));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await Assert.That((await c.Until<TownSnapshot>()).Loot).IsEqualTo(loot);                 // free
        await Assert.That((await Preview(c)).FreeUndo).IsEqualTo(0);                             // and used

        await c.Send(q => new RespecCmd(q, 0, p.Might, p.Agility, p.Mind));      // the way back costs now
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("CannotAfford");
        await Assert.That((await Preview(c, 1)).FreeUndo).IsEqualTo(3);                          // the other hero still has his
    }

    [Test]
    public async Task The_preview_and_the_respec_work_in_the_party_hall_only_and_leaving_town_goes_through_the_square()
    {
        await using var s = await Start();
        await using var c = await Open(s);
        await c.Send(q => new GoToTownCmd(q));
        await c.Until<TownSnapshot>();

        await c.Send(q => new RespecPreviewQuery(q, 0));
        await Assert.That((await c.Until<Refused>()).Reason).IsEqualTo("WrongMode");
        await c.Send(q => new RespecCmd(q, 0, 10, 10, 16));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo("WrongMode");

        await c.Send(q => new OpenTownScreenCmd(q, "partyHall"));
        await c.Until<TownSnapshot>();
        await c.Send(q => new OpenTownScreenCmd(q, "temple"));                   // from one screen to the next
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await Assert.That((await c.Until<TownSnapshot>()).Screen).IsEqualTo("temple");
        await c.Send(q => new OpenTownScreenCmd(q, "partyHall"));
        await c.Until<TownSnapshot>();
        await c.Send(q => new LeaveTownCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await c.Until<WorldSnapshot>();
    }

    [Test]
    public async Task A_respec_survives_a_reconnect_and_the_party_is_found_in_the_party_hall()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        var c = await Open(s, 500, token: token);
        await Hall(c);
        var p = await Preview(c);
        await c.Send(q => new RespecCmd(q, 0, p.Might + 1, p.Agility - 1, p.Mind));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await c.Until<TownSnapshot>();
        await c.DisposeAsync();

        var again = await Client.Open(s);
        await using var _ = again;
        await again.Hello(token);
        await Assert.That((await again.Expect<Welcome>()).Mode).IsEqualTo("partyHall");
        await Assert.That((await again.Expect<TownSnapshot>()).Screen).IsEqualTo("partyHall");
        await Assert.That((await Sheet(again)).Might).IsEqualTo(p.Might + 1);
    }
}