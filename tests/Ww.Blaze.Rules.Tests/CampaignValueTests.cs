using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>Review E3, E4, E5: the map pool is built once, money does not drift, and a campaign state compares by its contents and cannot be changed through its lists.</summary>
public class CampaignValueTests
{
    [Test]
    public async Task Money_adds_and_halves_without_drift()
    {
        decimal loot = 0;
        for (int i = 0; i < 10; i++) loot += Money.Of(0.1);
        await Assert.That(loot).IsEqualTo(1m);                          // ten times 0.1 in double is 0.9999999999999999
        await Assert.That(Money.Of(0.1 + 0.2)).IsEqualTo(0.3m);
        await Assert.That(Money.Of(120.5) * 0.5m).IsEqualTo(60.25m);
    }

    [Test]
    public async Task Two_campaign_states_with_the_same_lists_are_equal()
    {
        var a = CampaignState.New(3) with { FreeUndo = new[] { 1, 2, 3 }, Heroes = new[] { new HeroProgress(2), new HeroProgress(2), new HeroProgress(3, 40) } };
        var b = CampaignState.New(3) with { FreeUndo = new[] { 1, 2, 3 }, Heroes = new[] { new HeroProgress(2), new HeroProgress(2), new HeroProgress(3, 40) } };
        await Assert.That(a).IsEqualTo(b);
        await Assert.That(a.GetHashCode()).IsEqualTo(b.GetHashCode());
        await Assert.That(a with { Wounds = a.Wounds.SetItem(1, 2) }).IsNotEqualTo(b);
        await Assert.That(a with { FreeUndo = null }).IsNotEqualTo(b);
    }

    private static Loadout Kitted(bool helmetFirst)
    {
        var l = HeroKits.Default("duelist", 10);
        var armor = helmetFirst
            ? l.ArmorRunes.Add(ArmorSlot.Helmet, new Rune(2, "slowed", 1)).Add(ArmorSlot.Body, new Rune(1, "ongoing", 2))
            : l.ArmorRunes.Add(ArmorSlot.Body, new Rune(1, "ongoing", 2)).Add(ArmorSlot.Helmet, new Rune(2, "slowed", 1));
        return l with { ArmorRunes = armor, PowerRunes = l.PowerRunes.SetItem("p1", [new Rune(3, "slowed", 1)]), Upgrades = l.Upgrades.Add("p1") };
    }

    [Test]
    public async Task Loadouts_and_stashes_compare_by_what_they_hold()
    {
        await Assert.That(Kitted(helmetFirst: true)).IsEqualTo(Kitted(helmetFirst: false));   // the order the runes went in does not count
        await Assert.That(Kitted(true).GetHashCode()).IsEqualTo(Kitted(false).GetHashCode());
        await Assert.That(Kitted(true) with { Upgrades = [] }).IsNotEqualTo(Kitted(false));
        await Assert.That(Kitted(true) with { PowerRunes = Kitted(true).PowerRunes.SetItem("p1", [new Rune(4, "slowed", 1)]) }).IsNotEqualTo(Kitted(false));

        var stash = Stash.Empty with { Runes = Stash.Empty.Runes.Add(new Rune(5, "slowed", 1)) };
        await Assert.That(stash).IsEqualTo(new Stash([new Rune(5, "slowed", 1)]));

        var a = CampaignState.New(2) with { Loadouts = [Kitted(true), HeroKits.Default("cleric", 10)], Stash = stash };
        var b = CampaignState.New(2) with { Loadouts = [Kitted(false), HeroKits.Default("cleric", 10)], Stash = new Stash([new Rune(5, "slowed", 1)]) };
        await Assert.That(a).IsEqualTo(b);
        await Assert.That(a with { Loadouts = a.Loadouts!.SetItem(1, HeroKits.Default("cleric", 11)) }).IsNotEqualTo(b);
    }

    [Test]
    public async Task A_copy_of_the_lists_does_not_change_the_state()
    {
        var s = CampaignState.New(2) with { Wounds = new[] { 1, 0 } };
        var wounds = s.Wounds.ToArray();
        wounds[0] = 3;
        await Assert.That(s.Wounds[0]).IsEqualTo(1);
        await Assert.That(s.TotalWounds).IsEqualTo(1);
    }

    [Test]
    public async Task Concurrent_first_use_builds_one_pool()
    {
        var cfg = new RulesConfig { MapSize = 16, MapDensity = 0.77 };   // a density no other test uses, so this is the first use
        var pools = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => BattleMap.Pool(cfg.MapSize, cfg.MapDensity))));
        foreach (var pool in pools) await Assert.That(pool).IsSameReferenceAs(pools[0]);
        BattleMap.Warm(cfg);
        await Assert.That(BattleMap.Pool(cfg.MapSize, cfg.MapDensity)).IsSameReferenceAs(pools[0]);
    }
}
