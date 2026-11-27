using System.IO;
using System.Text.RegularExpressions;
using Ww.Blaze.Content;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

public class PowerNameTests
{
    [Test]
    public async Task A_class_power_is_named_from_its_id_not_from_the_attack_id()
    {
        await Assert.That(ContentIds.PowerName("wizard.binding-mist")).IsEqualTo("Binding Mist");
        await Assert.That(ContentIds.PowerName("marshal.banner-of-victory")).IsEqualTo("Banner of Victory");
        await Assert.That(ContentIds.PassiveName(PassiveIds.DuelistsPoise)).IsEqualTo("Duelist's Poise");
        await Assert.That(ContentIds.PassiveName(PassiveIds.DuckAndWeave)).IsEqualTo("Duck and Weave");

        foreach (var archetype in HeroClasses.All)
        {
            var def = GenericHero.AtLevel(30, new RulesConfig()).As(archetype).Balanced().DefaultPowers().Build().Definition;
            foreach (var attack in def.Attacks.Where(a => a.PowerId is not null))
            {
                await Assert.That(attack.Name).IsEqualTo(ContentIds.PowerName(attack.PowerId!));
                await Assert.That(attack.Name).DoesNotMatch(@"-\d+$");   // never "ranged-1"
            }
            await Assert.That(def.Attacks.Single(a => a.IsBasic).Name).IsEqualTo(ContentIds.BasicAttackName(archetype.Id));   // "Force Dart", not "basic-ranged-1"
        }
    }

    /// <summary>The class documents are the source of the names: every power, passive and basic attack shows as the doc writes it.</summary>
    [Test]
    public async Task Names_match_the_class_documents()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "blaze", "classes"))) dir = dir.Parent;
        await Assert.That(dir).IsNotNull();
        foreach (var archetype in HeroClasses.All)
        {
            var text = File.ReadAllText(Path.Combine(dir!.FullName, "docs", "blaze", "classes", archetype.Id + ".md"));
            var basic = Regex.Match(text, @"## 2\. Basic attack\s+\*\*([^*]+)\*\*").Groups[1].Value;
            await Assert.That(ContentIds.BasicAttackName(archetype.Id)).IsEqualTo(basic);

            var attacks = text[text.IndexOf("## 3. Attacks", StringComparison.Ordinal)..text.IndexOf("## 4. Passives", StringComparison.Ordinal)];
            var passives = text[text.IndexOf("## 4. Passives", StringComparison.Ordinal)..];
            var attackRows = Regex.Matches(attacks, @"^\|\s*(\d+)\s*\|\s*\*\*([^*]+)\*\*", RegexOptions.Multiline).Select(m => (Level: int.Parse(m.Groups[1].Value), Name: m.Groups[2].Value)).ToList();
            var passiveRows = Regex.Matches(passives, @"^\|\s*(\d+)\s*\|\s*\*\*([^*]+)\*\*", RegexOptions.Multiline).Select(m => (Level: int.Parse(m.Groups[1].Value), Name: m.Groups[2].Value)).ToList();

            foreach (var slot in archetype.DefaultPowers) await Assert.That(attackRows).Contains((slot.Level, ContentIds.PowerName(slot.Id!)));
            foreach (var passive in archetype.Passives!) await Assert.That(passiveRows).Contains((passive.Level, ContentIds.PassiveName(passive.Id)));
        }
    }
}