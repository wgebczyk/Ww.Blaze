using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M4.5: the gear a hero wears until the game has a shop, for every class at every level.</summary>
public class HeroKitTests
{
    [Test]
    public async Task Every_class_wears_a_complete_loadout_that_fits_at_every_level()
    {
        foreach (var cls in HeroClasses.All)
            foreach (int level in new[] { 1, 5, 6, 10, 14, 19, 24, 30 })
            {
                var ctx = HeroContext.For(cls, level);
                var l = HeroKits.Default(cls, level);
                await Assert.That(GearRules.Check(l, ctx)).IsEmpty();
                await Assert.That(l.Armor.Count).IsEqualTo(3);
                foreach (var p in l.Armor) await Assert.That(p.Family).IsEqualTo(cls.Armor);
                var sheet = HeroSheets.Compute(l, ctx);
                await Assert.That(sheet.ArmorClass.Parts.Sum(p => p.Value)).IsEqualTo(sheet.ArmorClass.Total);
                await Assert.That(l.Weapon!.Damage - (l.Weapon.Type == WeaponType.TwoHanded ? 4 : l.Weapon.Type == WeaponType.Finesse ? -2 : 0)).IsEqualTo(Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)));
            }
    }

    [Test]
    public async Task The_weapon_type_follows_the_class_and_a_two_handed_weapon_carries_no_shield()
    {
        await Assert.That(HeroKits.WeaponTypeOf(HeroClasses.Berserker)).IsEqualTo(WeaponType.TwoHanded);
        await Assert.That(HeroKits.WeaponTypeOf(HeroClasses.Assassin)).IsEqualTo(WeaponType.Finesse);
        await Assert.That(HeroKits.WeaponTypeOf(HeroClasses.Bard)).IsEqualTo(WeaponType.Finesse);
        await Assert.That(HeroKits.WeaponTypeOf(HeroClasses.Marshal)).IsEqualTo(WeaponType.Spear);
        await Assert.That(HeroKits.WeaponTypeOf(HeroClasses.Scout)).IsEqualTo(WeaponType.Bow);
        await Assert.That(HeroKits.WeaponTypeOf(HeroClasses.Wizard)).IsEqualTo(WeaponType.Implement);
        await Assert.That(HeroKits.WeaponTypeOf(HeroClasses.Duelist)).IsEqualTo(WeaponType.OneHanded);
        await Assert.That(HeroKits.Default(HeroClasses.Berserker, 10).Shield).IsNull();
        await Assert.That(HeroKits.Default(HeroClasses.Duelist, 10).Shield).IsNotNull();
    }

    [Test]
    public async Task A_new_level_keeps_the_runes_and_picks_and_moves_the_gear_up_a_tier()
    {
        var ctx = HeroContext.For("duelist", 10);
        var l = HeroKits.Default("duelist", 10);
        var power = ctx.Powers.First(p => p.Kind != AttackKind.Area).Id;
        l = Sockets.Put(l, ctx, new Rune(1, "slowed", 1), SocketTarget.OnPower(power)).Loadout;
        l = Sockets.Put(l, ctx, new Rune(2, "guard", 1), SocketTarget.OnArmor(ArmorSlot.Body)).Loadout with { Upgrades = [power] };

        var up = HeroKits.ForLevel(l, 13);
        await Assert.That(up.Level).IsEqualTo(13);
        await Assert.That(up.Armor[0].Tier).IsEqualTo(5);
        await Assert.That(up.Weapon!.Tier).IsEqualTo(3);
        await Assert.That(up.PowerRunesOf(power)).HasSingleItem();
        await Assert.That(up.ArmorRunes).HasSingleItem();
        await Assert.That(up.Upgrades).IsEquivalentTo([power], CollectionOrdering.Matching);
        await Assert.That(GearRules.Check(up, HeroContext.For("duelist", 13))).IsEmpty();

        var down = HeroKits.ForLevel(l with { Upgrades = [power, power] }, 9);        // an unearned pick is dropped
        await Assert.That(down.Upgrades.Count <= HeroContext.For("duelist", 9).UpgradesEarned).IsTrue();
    }

    [Test]
    public async Task The_balanced_build_gives_the_primary_attribute_the_most()
    {
        var a = HeroKits.Balanced(HeroClasses.Duelist, 10);            // Agility primary, Might second, Mind third
        await Assert.That(a).IsEqualTo(new HeroAttributes(12, 13, 11));
        await Assert.That(a.Sum).IsEqualTo(Baseline.AttributePool(10));
        var w = HeroKits.Balanced(HeroClasses.Wizard, 10);             // Mind, Might, Agility
        await Assert.That(w).IsEqualTo(new HeroAttributes(12, 11, 13));
    }

    [Test]
    public async Task Suggest_places_every_free_point_towards_the_balanced_build()
    {
        var joiner = HeroKits.Advance(HeroKits.Default("cleric", 1), 6);
        await Assert.That(HeroKits.Suggest(joiner)).IsEqualTo(HeroKits.Balanced(HeroContext.For("cleric", 6).Archetype, 6));

        // points already placed stay, even past the balanced value
        var lopsided = joiner with { Attributes = joiner.Attributes with { Might = joiner.Attributes.Might + 8 } };
        var s = HeroKits.Suggest(lopsided);
        await Assert.That(s.Sum).IsEqualTo(Baseline.AttributePool(6));
        await Assert.That(s.Might >= lopsided.Attributes.Might && s.Agility >= lopsided.Attributes.Agility && s.Mind >= lopsided.Attributes.Mind).IsTrue();
    }
}
