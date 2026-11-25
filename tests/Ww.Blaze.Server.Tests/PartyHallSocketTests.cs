using Ww.Blaze.Protocol;
using Xunit;
using static Ww.Blaze.Server.Tests.ServerTests;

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
        Assert.True((await c.Until<CommandResult>()).Ok);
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

    [Fact]
    public async Task The_party_hall_opens_from_the_town_and_asks_about_a_hero_as_he_is()
    {
        await using var s = await Start();
        await using var c = await Open(s);
        var hall = await Hall(c);
        Assert.Equal("partyHall", hall.Screen);
        Assert.True(hall.RespecPrice > 0);
        Assert.Equal(Math.Round(1.5 * Ww.Blaze.Content.Baseline.Cost(10), MidpointRounding.AwayFromZero), hall.RespecPrice);

        var sheet = await Sheet(c);
        var p = await Preview(c);
        Assert.Equal((sheet.Might, sheet.Agility, sheet.Mind), (p.Might, p.Agility, p.Mind));
        Assert.Equal((p.Might, p.Agility, p.Mind), (p.NewMight, p.NewAgility, p.NewMind));
        Assert.True(p.Valid);
        Assert.Equal(0, p.Moved);
        Assert.Equal(0, p.Price);
        Assert.Equal(sheet.Pool, p.Pool);
        Assert.Equal(7, p.Floor);
        Assert.Equal(3, p.Roles.Count);
        Assert.Equal(6, p.Changes.Count);
        Assert.All(p.Changes, ch => Assert.Equal(ch.Was, ch.Now));
        Assert.Empty(p.NewProblems);
    }

    [Fact]
    public async Task A_distribution_that_breaks_the_pool_or_the_floor_is_called_invalid_and_cannot_be_confirmed()
    {
        await using var s = await Start();
        await using var c = await Open(s);
        await Hall(c);
        var p = await Preview(c);

        var tooFew = await Preview(c, 0, p.Might - 1, p.Agility, p.Mind);
        Assert.False(tooFew.Valid);
        Assert.Contains("1 points are still to place", tooFew.WhyNot);
        var belowFloor = await Preview(c, 0, 6, p.Agility, p.Mind + p.Might - 6);
        Assert.False(belowFloor.Valid);
        Assert.Contains("below 7", belowFloor.WhyNot);

        await c.Send(q => new RespecCmd(q, 0, p.Might - 1, p.Agility, p.Mind));
        Assert.Equal("BadAttributes", (await c.Until<CommandResult>()).Refusal);
        await c.Send(q => new RespecCmd(q, 0, p.Might, p.Agility, p.Mind));
        Assert.Equal("NothingToChange", (await c.Until<CommandResult>()).Refusal);
        await c.Send(q => new RespecCmd(q, 9, 10, 10, 16));
        Assert.Equal("UnknownHero", (await c.Until<CommandResult>()).Refusal);
    }

    [Fact]
    public async Task A_stacked_build_shows_the_gear_that_would_stop_fitting_and_costs_the_respec_price()
    {
        await using var s = await Start();
        await using var c = await Open(s, 500);
        var hall = await Hall(c);
        var p = await Preview(c, 0, 7, 7, (await Preview(c)).Pool - 14);

        Assert.True(p.Valid);
        Assert.NotEmpty(p.NewProblems);
        Assert.Contains(p.NewProblems, x => x.Item.StartsWith("armor"));
        Assert.Contains(p.Changes, ch => ch.Name == "Armor Class" && ch.Now < ch.Was);
        Assert.Equal(hall.RespecPrice, p.Price);
        Assert.False(p.Free);
        Assert.True(p.CanPay);
        Assert.Equal(500 - hall.FeePaid, p.Loot);
    }

    [Fact]
    public async Task Confirming_spends_the_loot_changes_the_attributes_and_the_sheet_lists_the_gear_that_no_longer_fits()
    {
        await using var s = await Start();
        await using var c = await Open(s, 500);
        var hall = await Hall(c);
        var before = await Sheet(c);
        int might = 7, agility = 7, mind = before.Pool - 14;

        await c.Send(q => new RespecCmd(q, 0, might, agility, mind));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var after = await c.Until<TownSnapshot>();
        Assert.Equal("partyHall", after.Screen);
        Assert.Equal(hall.Loot - hall.RespecPrice, after.Loot);

        var sheet = await Sheet(c);
        Assert.Equal((might, agility, mind), (sheet.Might, sheet.Agility, sheet.Mind));
        Assert.NotEmpty(sheet.Problems);
        Assert.True(sheet.ArmorClass.Total < before.ArmorClass.Total);
        Assert.Contains(sheet.Armor, a => !a.Worn);

        // the second hero is untouched
        var other = await Sheet(c, 1);
        Assert.Empty(other.Problems);

        // and he can go back for the same price
        await c.Send(q => new RespecCmd(q, 0, before.Might, before.Agility, before.Mind));
        Assert.True((await c.Until<CommandResult>()).Ok);
        Assert.Equal(hall.Loot - 2 * hall.RespecPrice, (await c.Until<TownSnapshot>()).Loot);
        Assert.Empty((await Sheet(c)).Problems);
    }

    [Fact]
    public async Task A_party_that_cannot_pay_is_refused_and_nothing_changes()
    {
        await using var s = await Start();
        await using var c = await Open(s, 5);
        var hall = await Hall(c);
        Assert.True(hall.Loot < hall.RespecPrice);
        var p = await Preview(c);
        var asked = await Preview(c, 0, p.Might + 1, p.Agility - 1, p.Mind);
        Assert.False(asked.CanPay);

        await c.Send(q => new RespecCmd(q, 0, p.Might + 1, p.Agility - 1, p.Mind));
        Assert.Equal("CannotAfford", (await c.Until<CommandResult>()).Refusal);
        Assert.Equal(p.Might, (await Sheet(c)).Might);
    }

    [Fact]
    public async Task The_free_undo_covers_the_points_of_the_last_level_up_once()
    {
        await using var s = await Start();
        await using var c = await Open(s, 0, freeUndo: 3);
        var hall = await Hall(c);
        double loot = hall.Loot;
        var p = await Preview(c);
        Assert.Equal(3, p.FreeUndo);

        var small = await Preview(c, 0, p.Might + 2, p.Agility - 2, p.Mind);
        Assert.True(small.Free);
        Assert.Equal(0, small.Price);
        var big = await Preview(c, 0, p.Might + 4, p.Agility - 4, p.Mind);
        Assert.False(big.Free);                                                  // more than 3 points moved
        Assert.Equal(hall.RespecPrice, big.Price);

        await c.Send(q => new RespecCmd(q, 0, p.Might + 2, p.Agility - 2, p.Mind));
        Assert.True((await c.Until<CommandResult>()).Ok);
        Assert.Equal(loot, (await c.Until<TownSnapshot>()).Loot);                 // free
        Assert.Equal(0, (await Preview(c)).FreeUndo);                             // and used

        await c.Send(q => new RespecCmd(q, 0, p.Might, p.Agility, p.Mind));      // the way back costs now
        Assert.Equal("CannotAfford", (await c.Until<CommandResult>()).Refusal);
        Assert.Equal(3, (await Preview(c, 1)).FreeUndo);                          // the other hero still has his
    }

    [Fact]
    public async Task The_preview_and_the_respec_work_in_the_party_hall_only_and_leaving_town_goes_through_the_square()
    {
        await using var s = await Start();
        await using var c = await Open(s);
        await c.Send(q => new GoToTownCmd(q));
        await c.Until<TownSnapshot>();

        await c.Send(q => new RespecPreviewQuery(q, 0));
        Assert.Equal("WrongMode", (await c.Until<Refused>()).Reason);
        await c.Send(q => new RespecCmd(q, 0, 10, 10, 16));
        Assert.Equal("WrongMode", (await c.Until<CommandResult>()).Refusal);

        await c.Send(q => new OpenTownScreenCmd(q, "partyHall"));
        await c.Until<TownSnapshot>();
        await c.Send(q => new OpenTownScreenCmd(q, "temple"));                   // from one screen to the next
        Assert.True((await c.Until<CommandResult>()).Ok);
        Assert.Equal("temple", (await c.Until<TownSnapshot>()).Screen);
        await c.Send(q => new OpenTownScreenCmd(q, "partyHall"));
        await c.Until<TownSnapshot>();
        await c.Send(q => new LeaveTownCmd(q));
        Assert.True((await c.Until<CommandResult>()).Ok);
        await c.Until<WorldSnapshot>();
    }

    [Fact]
    public async Task A_respec_survives_a_reconnect_and_the_party_is_found_in_the_party_hall()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        var c = await Open(s, 500, token: token);
        await Hall(c);
        var p = await Preview(c);
        await c.Send(q => new RespecCmd(q, 0, p.Might + 1, p.Agility - 1, p.Mind));
        Assert.True((await c.Until<CommandResult>()).Ok);
        await c.Until<TownSnapshot>();
        await c.DisposeAsync();

        var again = await Client.Open(s);
        await using var _ = again;
        await again.Hello(token);
        Assert.Equal("partyHall", (await again.Expect<Welcome>()).Mode);
        Assert.Equal("partyHall", (await again.Expect<TownSnapshot>()).Screen);
        Assert.Equal(p.Might + 1, (await Sheet(again)).Might);
    }
}
