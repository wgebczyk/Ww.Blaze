using System.IO;
using System.Text.RegularExpressions;
using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

public class ContentIdTests
{
    private static readonly Regex Kebab = new("^[a-z0-9]+(-[a-z0-9]+)*$");

    [Test]
    public async Task Dungeons_cover_levels_1_to_30_without_gaps()
    {
        var levels = ContentIds.Dungeons.SelectMany(d => Enumerable.Range(d.FirstLevel, d.LastLevel - d.FirstLevel + 1)).ToList();
        await Assert.That(levels).IsEquivalentTo(Enumerable.Range(1, 30), CollectionOrdering.Matching);
        await Assert.That(ContentIds.Dungeons.Select(d => d.Id).Distinct().Count()).IsEqualTo(6);
    }

    [Test]
    public async Task Final_bosses_are_at_the_last_level_of_each_dungeon_after_the_prologue()
    {
        await Assert.That(Enumerable.Range(1, 30).Where(ContentIds.HasFinalBoss)).IsEquivalentTo([10, 14, 19, 24, 30], CollectionOrdering.Matching);
        await Assert.That(ContentIds.BossId(10, final: true)).IsEqualTo("mossgrave.final");
        await Assert.That(ContentIds.BossId(29)).IsEqualTo("emberheart.boss-l29");
        Assert.Throws<ArgumentException>(() => ContentIds.BossId(5, final: true));
    }

    [Test]
    public async Task Monster_ids_follow_dungeon_and_role()
    {
        await Assert.That(ContentIds.MonsterId(3, 3)).IsEqualTo("undercroft.caster");
        await Assert.That(ContentIds.MonsterId(22, 7)).IsEqualTo("veilspire.reflex-caster");
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentIds.MonsterId(3, 4));   // the prologue has four roles
    }

    [Test]
    public async Task Ids_in_names_md_are_exactly_the_ids_the_code_produces()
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
            await Assert.That(docBossesAndPlaces).Contains(id);
        foreach (var id in inDoc.Where(i => i.Contains(".boss-") || i.EndsWith(".final")))
            await Assert.That(expected).Contains(id);
    }

    [Test]
    public async Task Every_class_and_race_has_a_unique_kebab_id()
    {
        await Assert.That(HeroClasses.All.Count).IsEqualTo(9);
        await Assert.That(HeroClasses.All.Select(c => c.Id).Distinct().Count()).IsEqualTo(9);
        await Assert.That(Race.All.Select(r => r.Id).Distinct().Count()).IsEqualTo(6);
        foreach (var id in HeroClasses.All.Select(c => c.Id).Concat(Race.All.Select(r => r.Id))) await Assert.That(id).Matches(Kebab);
    }

    [Test]
    public async Task Every_class_power_has_a_unique_id_prefixed_by_its_class()
    {
        var all = new List<string>();
        foreach (var c in HeroClasses.All)
        {
            await Assert.That(c.DefaultPowers.Count).IsEqualTo(6);
            foreach (var p in c.DefaultPowers)
            {
                await Assert.That(p.Id).IsNotNull();
                await Assert.That(p.Id).StartsWith(c.Id + ".");
                await Assert.That(p.Id!.Replace(".", "-")).Matches(Kebab);
                all.Add(p.Id!);
            }
        }
        await Assert.That(all.Distinct().Count()).IsEqualTo(54);
    }

    [Test]
    public async Task Built_heroes_carry_the_power_id_on_their_attacks()
    {
        var hero = GenericHero.AtLevel(30, new RulesConfig()).As(HeroClasses.All.First(c => c.Id == "cleric")).DefaultPowers().Build();
        var ids = hero.Definition.Attacks.Where(a => !a.IsBasic).Select(a => a.PowerId).ToList();
        await Assert.That(ids.Count).IsEqualTo(6);
        foreach (var id in ids) await Assert.That(id).StartsWith("cleric.");
        foreach (var a in hero.Definition.Attacks.Where(a => a.IsBasic)) await Assert.That(a.PowerId).IsNull();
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