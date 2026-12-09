namespace Ww.Blaze.Rules;

/// <summary>Whether a hero's XP is cut in a dungeon level, and from which side.</summary>
public enum XpRate { Full, TooStrong, TooWeak }

/// <summary>A hero's XP from one dungeon level: from kills, from the clear, and where it takes them.</summary>
public readonly record struct XpAward(int Kills, int Bonus, int FromLevel, HeroXp After);

/// <summary>A hero's level and the XP collected inside it.</summary>
public readonly record struct HeroXp(int Level, int Xp);

/// <summary>
/// Hero levels from combat XP (plan M6.1, decision D22). Pure numbers; nothing here knows the campaign. The tables and factors are placeholders until the balance pass (M6.9).
/// A hero has a level; a dungeon has its own level. <see cref="ExpectedLevel"/> links the two, and every XP penalty is measured against it.
/// </summary>
public static class Progression
{
    public const int MaxHeroLevel = 25;

    /// <summary>Levels of difference from the expected level that still pay in full.</summary>
    public const double Band = 1.0;
    /// <summary>XP share lost for every level outside the band, down to <see cref="Floor"/>.</summary>
    public const double FalloffPerLevel = 0.3;
    public const double Floor = 0.1;

    /// <summary>The part of a level's XP that the clear pays; the rest comes from kills.</summary>
    public const double ClearShare = 0.35;
    /// <summary>What a repeated clear pays of the first clear's bonus.</summary>
    public const double RepeatBonus = 0.25;
    /// <summary>The party the XP of a level is sized for.</summary>
    public const int ReferenceParty = 4;
    /// <summary>A boss in ordinary-creature weights.</summary>
    public const double BossWeight = 5;
    /// <summary>The creatures an on-schedule level holds, in ordinary-creature weights (6 rooms of 4 and the boss).</summary>
    public const double ReferenceKillWeight = 24 + BossWeight;

    /// <summary>Dungeon level to the hero level it expects; straight lines between the rows.</summary>
    private static readonly (int Dungeon, double Hero)[] Anchors = [(1, 1), (5, 5), (11, 10), (15, 13), (20, 17), (25, 21), (30, 25)];

    /// <summary>Highest dungeon level cleared to the level a recruit joins at. Level 1 before the first row.</summary>
    private static readonly (int Cleared, int Hero)[] Milestones = [(1, 1), (2, 2), (3, 3), (10, 6), (15, 8), (20, 11), (25, 13), (30, 15)];

    /// <summary>The hero level a dungeon level is made for. Goes on past the last row with its slope, for dungeons beyond level 30.</summary>
    public static double ExpectedLevel(int dungeonLevel)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dungeonLevel, 1);
        int i = 1;
        while (i < Anchors.Length - 1 && dungeonLevel > Anchors[i].Dungeon) i++;
        var (a, b) = (Anchors[i - 1], Anchors[i]);
        return a.Hero + (dungeonLevel - a.Dungeon) * (b.Hero - a.Hero) / (b.Dungeon - a.Dungeon);
    }

    /// <summary>XP needed to go from <paramref name="level"/> to the next one.</summary>
    public static int XpToNext(int level) => 100 * level;

    /// <summary>XP from level 1 to a level, a fraction of a level included.</summary>
    private static double TotalXp(double level)
    {
        int whole = (int)level;
        return 50.0 * whole * (whole - 1) + (level - whole) * XpToNext(whole);
    }

    /// <summary>What one hero of an on-schedule party earns in a dungeon level, kills and clear together.</summary>
    public static double LevelXp(int dungeonLevel) => TotalXp(ExpectedLevel(dungeonLevel + 1)) - TotalXp(ExpectedLevel(dungeonLevel));

    public static XpRate Rate(int heroLevel, int dungeonLevel)
    {
        if (heroLevel >= MaxHeroLevel) return XpRate.Full;   // a hero at the top earns nothing, so there is nothing to warn about
        double gap = heroLevel - ExpectedLevel(dungeonLevel);
        return gap > Band ? XpRate.TooStrong : gap < -Band ? XpRate.TooWeak : XpRate.Full;
    }

    /// <summary>The share of XP a hero keeps in a dungeon level: 1 inside the band, falling on both sides to <see cref="Floor"/>.</summary>
    public static double GapModifier(int heroLevel, int dungeonLevel)
    {
        double outside = Math.Abs(heroLevel - ExpectedLevel(dungeonLevel)) - Band;
        return outside <= 0 ? 1.0 : Math.Max(Floor, 1.0 - FalloffPerLevel * outside);
    }

    /// <summary>What a creature is worth before it is split. <paramref name="weight"/> is 1 for an ordinary creature.</summary>
    public static double CreatureXp(int dungeonLevel, double weight = 1) => weight * LevelXp(dungeonLevel) * (1 - ClearShare) * ReferenceParty / ReferenceKillWeight;

    /// <summary>One hero's part of a kill: an even split among the heroes alive at the kill, then the hero's own modifier.</summary>
    public static int KillShare(int dungeonLevel, double weight, int livingHeroes, int heroLevel)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(livingHeroes, 1);
        return Whole(CreatureXp(dungeonLevel, weight) / livingHeroes, heroLevel, dungeonLevel);
    }

    /// <summary>One hero's bonus for clearing a dungeon level.</summary>
    public static int ClearBonus(int dungeonLevel, int heroLevel, bool firstClear) =>
        Whole(LevelXp(dungeonLevel) * ClearShare * (firstClear ? 1 : RepeatBonus), heroLevel, dungeonLevel);

    private static int Whole(double xp, int heroLevel, int dungeonLevel) =>
        heroLevel >= MaxHeroLevel || xp <= 0 ? 0 : Math.Max(1, (int)Math.Round(xp * GapModifier(heroLevel, dungeonLevel), MidpointRounding.AwayFromZero));

    /// <summary>Adds XP, going up as many levels as it pays for. At the top level the XP is dropped.</summary>
    public static HeroXp Gain(HeroXp hero, int xp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(xp);
        var (level, have) = (hero.Level, hero.Xp + xp);
        while (level < MaxHeroLevel && have >= XpToNext(level)) have -= XpToNext(level++);
        return new(level, level >= MaxHeroLevel ? 0 : have);
    }

    /// <summary>The cleared dungeon level whose milestone sets the recruit level; 0 before the first.</summary>
    public static int RecruitMilestone(int highestCleared) => Milestones.LastOrDefault(m => highestCleared >= m.Cleared).Cleared;

    /// <summary>The level a new hero joins at: from how far the campaign has come, never from the heroes already there.</summary>
    public static int RecruitLevel(int highestCleared) => Milestones.LastOrDefault(m => highestCleared >= m.Cleared) is { Hero: > 0 } m ? m.Hero : 1;
}
