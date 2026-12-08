using Ww.Blaze.Rules;

namespace Ww.Blaze.Server.Tests;

/// <summary>
/// Saves written by released schema versions, kept as they were (<c>saves/</c>). They are never regenerated: when a test here fails, add a migration step.
/// A new schema version adds its own files.
/// </summary>
public class SaveFixtureTests
{
    private static WorldSave Load(string name) => SaveMigrations.Default.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "saves", name)));

    [Test]
    [Arguments("v1-world.json")]
    [Arguments("v1-dungeon.json")]
    public async Task A_frozen_save_loads_with_its_campaign(string name)
    {
        var save = Load(name);
        await Assert.That(save.SchemaVersion).IsEqualTo(SaveMigrations.CurrentVersion);
        await Assert.That(save.Party.Classes[0]).IsEqualTo("fighter:human:Ally:4-3-2:Bram");

        var c = save.Campaign!;
        await Assert.That(c.HighestCleared).IsEqualTo(7);
        await Assert.That(c.Loot).IsEqualTo(120.5m);
        await Assert.That(c.Essence).IsEqualTo(33);
        await Assert.That(c.TotalWounds).IsEqualTo(3);
        await Assert.That(c.Unlocked).IsEqualTo(TownFacility.Temple | TownFacility.Forge);
        await Assert.That(c.Heroes![0]).IsEqualTo(new HeroProgress(7, 30));
        await Assert.That(c.Stash!.NextSerial).IsEqualTo(5);
        await Assert.That(c.Stash.Runes[0]).IsEqualTo(new Rune(4, "pull", 1));

        var hero = c.Loadouts![0];
        await Assert.That(hero.Attributes.Might).IsEqualTo(11);
        await Assert.That(hero.Armor.Count).IsEqualTo(3);
        await Assert.That(hero.Shield).IsEqualTo(new Shield(2));
        await Assert.That(hero.ArmorRunes[ArmorSlot.Body]).IsEqualTo(new Rune(1, "ongoing", 1));
        await Assert.That(hero.WeaponRune).IsEqualTo(new Rune(2, "push", 2));
        await Assert.That(hero.PowerRunes["some-power"][0]).IsEqualTo(new Rune(3, "slowed", 3));
        await Assert.That(hero.Upgrades[0]).IsEqualTo("some-power");
    }

    [Test]
    public async Task A_frozen_level_in_progress_keeps_its_checkpoint()
    {
        var d = Load("v1-dungeon.json").Dungeon!;
        await Assert.That(d.Seed).IsEqualTo(5);
        await Assert.That(d.Here).IsEqualTo("start");
        await Assert.That(d.Pool).IsEqualTo(15);
        await Assert.That(d.Hp).IsEquivalentTo([57, 47, 44], CollectionOrdering.Matching);
        await Assert.That(d.Rng.S0).IsEqualTo(12537943041200424324UL);
    }

    [Test]
    public async Task What_is_written_is_read_back_the_same_and_a_property_nobody_knows_is_an_error()
    {
        string json = SaveMigrations.Write(Load("v1-dungeon.json"));
        await Assert.That(SaveMigrations.Write(SaveMigrations.Default.Read(json))).IsEqualTo(json);
        string renamed = json.Replace("\"HighestCleared\"", "\"Highest\"");
        Assert.Throws<System.Text.Json.JsonException>(() => SaveMigrations.Default.Read(renamed));
    }
}
