using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M4.5: the gear a hero wears until the game has a shop, for every class at every level.</summary>
public class HeroKitTests
{
    [Fact]
    public void Every_class_wears_a_complete_loadout_that_fits_at_every_level()
    {
        foreach (var cls in HeroClasses.All)
            foreach (int level in new[] { 1, 5, 6, 10, 14, 19, 24, 30 })
            {
                var ctx = HeroContext.For(cls, level);
                var l = HeroKits.Default(cls, level);
                Assert.Empty(GearRules.Check(l, ctx));
                Assert.Equal(3, l.Armor.Count);
                Assert.All(l.Armor, p => Assert.Equal(cls.Armor, p.Family));
                var sheet = HeroSheets.Compute(l, ctx);
                Assert.Equal(sheet.ArmorClass.Total, sheet.ArmorClass.Parts.Sum(p => p.Value));
                Assert.Equal(Baseline.WeaponDamage(Baseline.WeaponTierForLevel(level)), l.Weapon!.Damage - (l.Weapon.Type == WeaponType.TwoHanded ? 4 : l.Weapon.Type == WeaponType.Finesse ? -2 : 0));
            }
    }

    [Fact]
    public void The_weapon_type_follows_the_class_and_a_two_handed_weapon_carries_no_shield()
    {
        Assert.Equal(WeaponType.TwoHanded, HeroKits.WeaponTypeOf(HeroClasses.Berserker));
        Assert.Equal(WeaponType.Finesse, HeroKits.WeaponTypeOf(HeroClasses.Assassin));
        Assert.Equal(WeaponType.Finesse, HeroKits.WeaponTypeOf(HeroClasses.Bard));
        Assert.Equal(WeaponType.Spear, HeroKits.WeaponTypeOf(HeroClasses.Marshal));
        Assert.Equal(WeaponType.Bow, HeroKits.WeaponTypeOf(HeroClasses.Scout));
        Assert.Equal(WeaponType.Implement, HeroKits.WeaponTypeOf(HeroClasses.Wizard));
        Assert.Equal(WeaponType.OneHanded, HeroKits.WeaponTypeOf(HeroClasses.Duelist));
        Assert.Null(HeroKits.Default(HeroClasses.Berserker, 10).Shield);
        Assert.NotNull(HeroKits.Default(HeroClasses.Duelist, 10).Shield);
    }

    [Fact]
    public void A_new_level_keeps_the_runes_and_picks_and_moves_the_gear_up_a_tier()
    {
        var ctx = HeroContext.For("duelist", 10);
        var l = HeroKits.Default("duelist", 10);
        var power = ctx.Powers.First(p => p.Kind != AttackKind.Area).Id;
        l = Sockets.Put(l, ctx, new Rune(1, "slowed", 1), SocketTarget.OnPower(power)).Loadout;
        l = Sockets.Put(l, ctx, new Rune(2, "guard", 1), SocketTarget.OnArmor(ArmorSlot.Body)).Loadout with { Upgrades = [power] };

        var up = HeroKits.ForLevel(l, 13);
        Assert.Equal(13, up.Level);
        Assert.Equal(5, up.Armor[0].Tier);
        Assert.Equal(3, up.Weapon!.Tier);
        Assert.Single(up.PowerRunesOf(power));
        Assert.Single(up.ArmorRunes);
        Assert.Equal([power], up.Upgrades);
        Assert.Empty(GearRules.Check(up, HeroContext.For("duelist", 13)));

        var down = HeroKits.ForLevel(l with { Upgrades = [power, power] }, 9);        // an unearned pick is dropped
        Assert.True(down.Upgrades.Count <= HeroContext.For("duelist", 9).UpgradesEarned);
    }

    [Fact]
    public void The_balanced_build_gives_the_primary_attribute_the_most()
    {
        var a = HeroKits.Balanced(HeroClasses.Duelist, 10);            // Agility primary, Might second, Mind third
        Assert.Equal(new HeroAttributes(12, 13, 11), a);
        Assert.Equal(Baseline.AttributePool(10), a.Sum);
        var w = HeroKits.Balanced(HeroClasses.Wizard, 10);             // Mind, Might, Agility
        Assert.Equal(new HeroAttributes(12, 11, 13), w);
    }
}
