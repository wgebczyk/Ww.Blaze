using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

/// <summary>Runes and gear count in fights: the hero built from a loadout has the numbers of the generic hero when he wears the kit, and the numbers of his runes and attributes when he does not.</summary>
public class LoadoutHeroTests
{
    private static readonly RulesConfig Config = new();

    private static CreatureDefinition Generic(HeroArchetype cls, int level) =>
        GenericHero.AtLevel(level, Config).As(cls).Balanced().DefaultPowers().Build().Definition;

    private static CreatureDefinition Of(Loadout l, HeroArchetype cls) => LoadoutHero.Build(l, Generic(cls, l.Level), null, AuraSide.Ally, Config);

    private static int Damage(AttackDefinition a) => a.Results.First(r => r.Kind == ResultKind.Damage).Value;

    [Fact]
    public void A_hero_in_his_kit_without_runes_fights_with_the_numbers_of_the_sheet_and_of_the_generic_hero_where_the_weapon_is_plain()
    {
        foreach (var cls in HeroClasses.All)
            foreach (int level in new[] { 1, 5, 6, 10, 14, 19, 24, 30 })
            {
                var generic = Generic(cls, level);
                var l = HeroKits.Default(cls.Id, level);
                var hero = Of(l, cls);
                var sheet = HeroSheets.Compute(l, HeroContext.For(cls, level, Config));
                string who = $"{cls.Name} {level}";
                Assert.Equal(generic.Id, hero.Id);
                Assert.Equal(generic.Name, hero.Name);
                Assert.Equal(generic.HitPoints, hero.HitPoints);
                Assert.Equal(generic.Attacks.Count, hero.Attacks.Count);

                // what the sheet says is what the fight uses
                Assert.Equal(new Defenses(sheet.ArmorClass.Total, sheet.Fortitude.Total, sheet.Reflex.Total, sheet.Will.Total), hero.Defenses);
                var basic = hero.Attacks.First(a => a.IsBasic);
                Assert.True(basic.AttackHit.AttackModifier == sheet.BasicBonus.Total, $"{who}: basic bonus {basic.AttackHit.AttackModifier} against the sheet's {sheet.BasicBonus.Total}");
                Assert.True(Damage(basic) == sheet.BasicHit.Total, $"{who}: basic hit {Damage(basic)} against the sheet's {sheet.BasicHit.Total}");

                // a plain one-handed weapon or an implement is the generic hero exactly
                if (l.Weapon!.Type is not (WeaponType.OneHanded or WeaponType.Implement)) continue;
                Assert.True(generic.Defenses == hero.Defenses, $"{who}: {generic.Defenses} against {hero.Defenses}");
                for (int i = 0; i < generic.Attacks.Count; i++)
                {
                    var a = generic.Attacks[i]; var b = hero.Attacks[i];
                    Assert.True(a.AttackHit == b.AttackHit, $"{who}: attack {a.Id} bonus {a.AttackHit.AttackModifier} against {b.AttackHit.AttackModifier}");
                    Assert.True(Damage(a) == Damage(b), $"{who}: attack {a.Id} damage {Damage(a)} against {Damage(b)}");
                    Assert.Equal(a.Results.Count, b.Results.Count);
                }
            }
    }

    private static (Loadout L, HeroContext Ctx, PowerInfo Power) WithPower(string classId, int level)
    {
        var ctx = HeroContext.For(classId, level, Config);
        var l = HeroKits.Default(classId, level);
        var power = ctx.Powers.First(p => Sockets.Capacity(l, p) > 0);
        return (l, ctx, power);
    }

    private static Loadout Socket(Loadout l, HeroContext ctx, Rune rune, SocketTarget target)
    {
        var put = Sockets.Put(l, ctx, rune, target);
        Assert.True(put.Ok, $"{rune.Def} does not go there: {put.Refusal}");
        return put.Loadout;
    }

    [Fact]
    public void A_rune_changes_the_hit_and_the_bonus_of_its_power_by_what_the_sheet_says_and_adds_its_effect()
    {
        var cls = HeroClasses.All.First(c => c.Id == "duelist");
        var (l, ctx, power) = WithPower("duelist", 10);
        var before = Of(l, cls).Attacks.First(a => a.PowerId == power.Id);
        var sheetBefore = HeroSheets.Compute(l, ctx).Powers.First(p => p.Id == power.Id);
        var target = SocketTarget.OnPower(power.Id);

        // slowed: a status for one hit damage
        var slowed = Socket(l, ctx, new Rune(1, "slowed", 1), target);
        var a = Of(slowed, cls).Attacks.First(x => x.PowerId == power.Id);
        var sheet = HeroSheets.Compute(slowed, ctx).Powers.First(p => p.Id == power.Id);
        Assert.Equal(Damage(before) + (sheet.HitDamage - sheetBefore.HitDamage), Damage(a));
        Assert.Equal(before.AttackHit.AttackModifier + (sheet.AttackBonus - sheetBefore.AttackBonus), a.AttackHit.AttackModifier);
        Assert.Contains(a.Results, r => r.Kind == ResultKind.Status && r.DamageKind == "Slowed");
        Assert.DoesNotContain(before.Results, r => r.Kind == ResultKind.Status && r.DamageKind == "Slowed");

        // ongoing II: ongoing damage 10, save ends, for a larger price and a bonus change
        var ongoing = Socket(l, ctx, new Rune(1, "ongoing", 2), target);
        a = Of(ongoing, cls).Attacks.First(x => x.PowerId == power.Id);
        sheet = HeroSheets.Compute(ongoing, ctx).Powers.First(p => p.Id == power.Id);
        Assert.Equal(sheet.HitDamage, Damage(a) - (Damage(before) - sheetBefore.HitDamage));
        Assert.Equal(before.AttackHit.AttackModifier + (sheet.AttackBonus - sheetBefore.AttackBonus), a.AttackHit.AttackModifier);
        var og = Assert.Single(a.Results, r => r.Kind == ResultKind.OngoingDamage);
        Assert.Equal(Runes.Amount(new Rune(1, "ongoing", 2)), og.Value);
        Assert.Equal("SavingThrow", og.EndOn);
    }

    [Fact]
    public void Movement_healing_a_second_attack_and_a_minor_action_are_in_the_attack()
    {
        var cls = HeroClasses.All.First(c => c.Id == "duelist");
        var (l, ctx, power) = WithPower("duelist", 10);
        var target = SocketTarget.OnPower(power.Id);
        AttackDefinition Attack(string def, int tier)
        {
            var with = Socket(l, ctx, new Rune(1, def, tier), target);
            return Of(with, cls).Attacks.First(x => x.PowerId == power.Id);
        }

        Assert.Equal(new ForcedMove(ForcedKind.Push, 2), Attack("push", 2).Forced);
        Assert.Equal(ForcedKind.Pull, Attack("pull", 1).Forced!.Kind);
        var encounter = ctx.Powers.First(p => p.Usage == AttackUsage.Encounter && Sockets.Capacity(l, p) > 0);
        var healed = Of(Socket(l, ctx, new Rune(1, "heal", 2), SocketTarget.OnPower(encounter.Id)), cls).Attacks.First(x => x.PowerId == encounter.Id);
        Assert.Contains(healed.AllyEffects!, e => e.Kind == AllyEffectKind.Heal && e.Value == 10);
        var multi = Attack("multi-attack", 1);
        Assert.Equal(2, multi.Hits);
        var minor = Of(Socket(l, ctx, new Rune(1, "minor-action", 1), SocketTarget.OnPower(encounter.Id)), cls).Attacks.First(x => x.PowerId == encounter.Id);
        Assert.True(minor.MinorAction);
        Assert.Equal(5, Damage(minor));                                       // the floor of 5
        var stunned = Of(Socket(l, ctx, new Rune(1, "stunned", 1), SocketTarget.OnPower(encounter.Id)), cls).Attacks.First(x => x.PowerId == encounter.Id);
        Assert.Contains(stunned.Results, r => r.Kind == ResultKind.Status && r.DamageKind == "Stunned" && r.EndOn == "EndOfNextTurn");
    }

    [Fact]
    public void A_weapon_rune_changes_the_basic_attack()
    {
        var cls = HeroClasses.All.First(c => c.Id == "duelist");
        var ctx = HeroContext.For("duelist", 10, Config);
        var l = HeroKits.Default("duelist", 10);
        var plain = Of(l, cls).Attacks.First(a => a.IsBasic);
        var with = Of(Socket(l, ctx, new Rune(1, "slowed", 1), SocketTarget.OnWeapon()), cls).Attacks.First(a => a.IsBasic);
        Assert.Contains(with.Results, r => r.Kind == ResultKind.Status && r.DamageKind == "Slowed");
        Assert.Equal(Damage(plain) - 1, Damage(with));
    }

    [Fact]
    public void Defense_runes_raise_the_armor_class_the_saves_and_the_damage_reduction()
    {
        var cls = HeroClasses.All.First(c => c.Id == "duelist");
        var ctx = HeroContext.For("duelist", 10, Config);
        var l = HeroKits.Default("duelist", 10);
        var plain = Of(l, cls);
        Assert.Equal(0, plain.Resist);

        var guard = Of(Socket(l, ctx, new Rune(1, "guard", 1), SocketTarget.OnArmor(ArmorSlot.Body)), cls);
        Assert.Equal(plain.Defenses.ArmorClass + 1, guard.Defenses.ArmorClass);

        var ward = Of(Socket(l, ctx, new Rune(1, "ward", 1), SocketTarget.OnArmor(ArmorSlot.Helmet)), cls);
        Assert.Equal((plain.Defenses.Fortitude + 1, plain.Defenses.Reflex + 1, plain.Defenses.Will + 1), (ward.Defenses.Fortitude, ward.Defenses.Reflex, ward.Defenses.Will));

        var resist = Of(Socket(l, ctx, new Rune(1, "resist", 2), SocketTarget.OnArmor(ArmorSlot.Belt)), cls);
        Assert.Equal(3, resist.Resist);
    }

    [Fact]
    public void Attributes_set_the_saves_and_gear_that_does_not_fit_counts_for_nothing()
    {
        var cls = HeroClasses.All.First(c => c.Id == "duelist");
        var l = HeroKits.Default("duelist", 10);
        var plain = Of(l, cls);

        int pool = Baseline.AttributePool(10);
        var stacked = l with { Attributes = new HeroAttributes(7, 7, pool - 14) };
        var hero = Of(stacked, cls);
        Assert.Equal(10 + 7, hero.Defenses.Fortitude);
        Assert.Equal(10 + 7, hero.Defenses.Reflex);
        Assert.Equal(10 + (pool - 14), hero.Defenses.Will);
        Assert.True(hero.Defenses.ArmorClass < plain.Defenses.ArmorClass);                       // the heavy armor does not fit a Might of 7
        Assert.Equal(10, hero.Defenses.ArmorClass);
        Assert.True(hero.Attacks.First(a => a.IsBasic).AttackHit.AttackModifier < plain.Attacks.First(a => a.IsBasic).AttackHit.AttackModifier);
    }
}
