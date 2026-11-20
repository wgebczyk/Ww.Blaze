using System.Text.RegularExpressions;
using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

public class ContentIdTests
{
    private static readonly Regex Kebab = new("^[a-z0-9]+(-[a-z0-9]+)*$");

    [Fact]
    public void Dungeons_cover_levels_1_to_30_without_gaps()
    {
        var levels = ContentIds.Dungeons.SelectMany(d => Enumerable.Range(d.FirstLevel, d.LastLevel - d.FirstLevel + 1)).ToList();
        Assert.Equal(Enumerable.Range(1, 30), levels);
        Assert.Equal(6, ContentIds.Dungeons.Select(d => d.Id).Distinct().Count());
    }

    [Fact]
    public void Final_bosses_are_at_the_last_level_of_each_dungeon_after_the_prologue()
    {
        Assert.Equal([10, 14, 19, 24, 30], Enumerable.Range(1, 30).Where(ContentIds.HasFinalBoss));
        Assert.Equal("mossgrave.final", ContentIds.BossId(10, final: true));
        Assert.Equal("emberheart.boss-l29", ContentIds.BossId(29));
        Assert.Throws<ArgumentException>(() => ContentIds.BossId(5, final: true));
    }

    [Fact]
    public void Monster_ids_follow_dungeon_and_role()
    {
        Assert.Equal("undercroft.caster", ContentIds.MonsterId(3, 3));
        Assert.Equal("veilspire.reflex-caster", ContentIds.MonsterId(22, 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentIds.MonsterId(3, 4));   // the prologue has four roles
    }

    [Fact]
    public void Ids_in_names_md_are_exactly_the_ids_the_code_produces()
    {
        var doc = File.ReadAllText(FindNamesMd());
        var inDoc = Regex.Matches(doc, "`([a-z][a-z0-9.-]*)`").Select(m => m.Groups[1].Value).ToHashSet();

        var expected = new HashSet<string> { ContentIds.Town };
        foreach (var d in ContentIds.Dungeons)
        {
            expected.Add(d.Id);
            int roles = d.Id == "undercroft" ? ContentIds.PrologueRoleCount : ContentIds.MonsterRoles.Count;
            for (int t = 0; t < roles; t++) expected.Add(ContentIds.MonsterId(d.FirstLevel, t));
            for (int l = d.FirstLevel; l <= d.LastLevel; l++)
                expected.Add(ContentIds.BossId(l, final: ContentIds.HasFinalBoss(l)));
        }
        // creature rows in names.md are written as a role table, so the document lists dungeon ids, boss ids and the town only
        var docBossesAndPlaces = inDoc;
        foreach (var id in expected.Where(i => !i.Contains('.') || i.Contains(".boss-") || i.EndsWith(".final")))
            Assert.Contains(id, docBossesAndPlaces);
        foreach (var id in inDoc.Where(i => i.Contains(".boss-") || i.EndsWith(".final")))
            Assert.Contains(id, expected);
    }

    [Fact]
    public void Every_class_and_race_has_a_unique_kebab_id()
    {
        Assert.Equal(9, HeroClasses.All.Count);
        Assert.Equal(9, HeroClasses.All.Select(c => c.Id).Distinct().Count());
        Assert.Equal(6, Race.All.Select(r => r.Id).Distinct().Count());
        Assert.All(HeroClasses.All.Select(c => c.Id).Concat(Race.All.Select(r => r.Id)), id => Assert.Matches(Kebab, id));
    }

    [Fact]
    public void Every_class_power_has_a_unique_id_prefixed_by_its_class()
    {
        var all = new List<string>();
        foreach (var c in HeroClasses.All)
        {
            Assert.Equal(6, c.DefaultPowers.Count);
            foreach (var p in c.DefaultPowers)
            {
                Assert.NotNull(p.Id);
                Assert.StartsWith(c.Id + ".", p.Id);
                Assert.Matches(Kebab, p.Id!.Replace(".", "-"));
                all.Add(p.Id!);
            }
        }
        Assert.Equal(54, all.Distinct().Count());
    }

    [Fact]
    public void Built_heroes_carry_the_power_id_on_their_attacks()
    {
        var hero = GenericHero.AtLevel(30, new RulesConfig()).As(HeroClasses.All.First(c => c.Id == "cleric")).DefaultPowers().Build();
        var ids = hero.Definition.Attacks.Where(a => !a.IsBasic).Select(a => a.PowerId).ToList();
        Assert.Equal(6, ids.Count);
        Assert.All(ids, id => Assert.StartsWith("cleric.", id));
        Assert.All(hero.Definition.Attacks.Where(a => a.IsBasic), a => Assert.Null(a.PowerId));
    }

    private static string FindNamesMd()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "docs", "blaze", "names.md");
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("docs/blaze/names.md not found above " + AppContext.BaseDirectory);
    }
}
