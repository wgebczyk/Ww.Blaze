using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M6.1: hero levels from combat XP (decision D22): the expected level, the gap penalty, the split, replays and the recruit table. The numbers in the tables are placeholders, so most tests check shape.</summary>
public class ProgressionTests
{
    /// <summary>One clear of a dungeon level by a hero in a full party: every creature, then the bonus.</summary>
    private static HeroXp Clear(HeroXp hero, int dungeon, bool firstClear = true)
    {
        int xp = Progression.ClearBonus(dungeon, hero.Level, firstClear);
        for (int i = 0; i < (int)Progression.ReferenceKillWeight; i++) xp += Progression.KillShare(dungeon, 1, Progression.ReferenceParty, hero.Level);
        return Progression.Gain(hero, xp);
    }

    [Test]
    public async Task Expected_level_rises_from_1_to_25_at_dungeon_level_30_and_goes_on_beyond()
    {
        await Assert.That(Progression.ExpectedLevel(1)).IsEqualTo(1);
        await Assert.That(Progression.ExpectedLevel(30)).IsEqualTo(Progression.MaxHeroLevel);
        for (int d = 1; d < 40; d++)
            await Assert.That(Progression.ExpectedLevel(d + 1) - Progression.ExpectedLevel(d)).IsBetween(0.01, 1.0);   // never more than a level per dungeon level
    }

    [Test]
    public async Task A_party_on_schedule_stays_in_the_full_band_and_reaches_the_top_at_the_last_level()
    {
        var hero = new HeroXp(1, 0);
        for (int d = 1; d < 30; d++)
        {
            await Assert.That(Progression.Rate(hero.Level, d)).IsEqualTo(XpRate.Full);
            hero = Clear(hero, d);
        }
        await Assert.That(hero.Level).IsBetween(Progression.MaxHeroLevel - 1, Progression.MaxHeroLevel);
    }

    [Test]
    public async Task The_modifier_is_full_inside_the_band_and_falls_on_both_sides_to_the_floor()
    {
        const int d = 11;   // expects hero level 10
        foreach (int level in new[] { 9, 10, 11 })
            await Assert.That(Progression.GapModifier(level, d)).IsEqualTo(1.0);
        await Assert.That(Progression.GapModifier(12, d)).IsEqualTo(0.7).Within(1e-9);
        await Assert.That(Progression.GapModifier(8, d)).IsEqualTo(0.7).Within(1e-9);
        await Assert.That(Progression.GapModifier(20, d)).IsEqualTo(Progression.Floor);
        await Assert.That(Progression.GapModifier(1, d)).IsEqualTo(Progression.Floor);
        await Assert.That(Progression.Rate(12, d)).IsEqualTo(XpRate.TooStrong);
        await Assert.That(Progression.Rate(8, d)).IsEqualTo(XpRate.TooWeak);
    }

    [Test]
    public async Task A_kill_is_split_evenly_and_then_each_share_takes_its_own_penalty()
    {
        const int d = 11;
        double whole = Progression.CreatureXp(d);
        await Assert.That(Progression.KillShare(d, 1, 4, 10)).IsEqualTo((int)Math.Round(whole / 4, MidpointRounding.AwayFromZero));
        await Assert.That(Progression.KillShare(d, 1, 2, 10)).IsEqualTo((int)Math.Round(whole / 2, MidpointRounding.AwayFromZero));
        await Assert.That(Progression.KillShare(d, 1, 4, 13)).IsEqualTo((int)Math.Round(whole / 4 * 0.4, MidpointRounding.AwayFromZero));
        await Assert.That(Progression.KillShare(1, 0.01, 4, 1)).IsEqualTo(1);   // a share is never rounded away
    }

    [Test]
    public async Task Replaying_an_early_level_stops_being_worth_it()
    {
        const int d = 6;
        var hero = new HeroXp(6, 0);
        int replays = 0;
        while (Progression.GapModifier(hero.Level, d) > Progression.Floor && replays < 100) { hero = Clear(hero, d, firstClear: false); replays++; }
        await Assert.That(replays).IsBetween(1, 30);
        await Assert.That(Clear(hero, d, firstClear: false).Level).IsEqualTo(hero.Level);   // one more run no longer pays for a level
        await Assert.That(Progression.ClearBonus(d, 6, false)).IsLessThan(Progression.ClearBonus(d, 6, true));
    }

    [Test]
    public async Task A_big_gain_goes_up_several_levels_and_stops_at_the_top()
    {
        await Assert.That(Progression.Gain(new(6, 0), Progression.XpToNext(6) + Progression.XpToNext(7) + 5)).IsEqualTo(new HeroXp(8, 5));
        await Assert.That(Progression.Gain(new(24, 0), 1_000_000)).IsEqualTo(new HeroXp(Progression.MaxHeroLevel, 0));
    }

    [Test]
    public async Task A_hero_at_the_top_earns_nothing_and_shows_no_penalty()
    {
        await Assert.That(Progression.KillShare(6, 1, 4, Progression.MaxHeroLevel)).IsEqualTo(0);
        await Assert.That(Progression.ClearBonus(6, Progression.MaxHeroLevel, true)).IsEqualTo(0);
        await Assert.That(Progression.Rate(Progression.MaxHeroLevel, 6)).IsEqualTo(XpRate.Full);
    }

    [Test]
    public async Task Recruits_follow_the_campaign_milestones_and_stay_at_or_below_the_expected_level()
    {
        await Assert.That(Progression.RecruitLevel(0)).IsEqualTo(1);
        await Assert.That(Progression.RecruitLevel(9)).IsEqualTo(4);
        await Assert.That(Progression.RecruitLevel(10)).IsEqualTo(6);
        for (int cleared = 0; cleared < 30; cleared++)
        {
            await Assert.That(Progression.RecruitLevel(cleared + 1)).IsGreaterThanOrEqualTo(Progression.RecruitLevel(cleared));
            await Assert.That((double)Progression.RecruitLevel(cleared)).IsLessThanOrEqualTo(Progression.ExpectedLevel(cleared + 1));
        }
    }
}
