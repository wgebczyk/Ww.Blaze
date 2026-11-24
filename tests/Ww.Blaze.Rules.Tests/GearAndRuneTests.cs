using System.Collections.Immutable;
using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M4.4: armor, weapon, runes, sockets, the forge and the computed sheet.</summary>
public class GearAndRuneTests
{
    private static int next = 1000;
    private static Rune R(string def, int tier = 1) => new(++next, def, tier);


    private static (Loadout L, HeroContext Ctx) Duelist(int level = 10, HeroAttributes? attrs = null)
    {
        var ctx = HeroContext.For("duelist", level);
        var (p, s, t) = Content.Baseline.BalancedAttributes(level);
        var a = attrs ?? new HeroAttributes(s, p, t);
        return (Loadout.Start("duelist", level, a), ctx);
    }

    private static Loadout WithHeavy(Loadout l, int tier = 4) =>
        l with { Armor = [new(ArmorSlot.Body, ArmorFamily.Heavy, tier), new(ArmorSlot.Helmet, ArmorFamily.Heavy, tier), new(ArmorSlot.Belt, ArmorFamily.Heavy, tier)] };

    // ------------------------------------------------------------------ armor, shield, weapon

    [Fact]
    public void Three_heavy_pieces_of_tier_4_and_a_shield_give_the_worked_example_AC_of_24()
    {
        var (l, ctx) = Duelist();
        l = WithHeavy(l) with { Shield = new(4), Weapon = new(WeaponType.OneHanded, 2) };
        var sheet = HeroSheets.Compute(l, ctx);
        Assert.Equal(24, sheet.ArmorClass.Total);                                   // rules.md 5.6: 10 + 12 + 2
        Assert.Equal(sheet.ArmorClass.Total, sheet.ArmorClass.Parts.Sum(p => p.Value));
        Assert.Empty(sheet.Problems);
    }

    [Fact]
    public void A_piece_gives_k_minus_0_1_or_2_by_family_and_never_less_than_0()
    {
        Assert.Equal(4, new ArmorPiece(ArmorSlot.Body, ArmorFamily.Heavy, 4).ArmorClass);
        Assert.Equal(3, new ArmorPiece(ArmorSlot.Body, ArmorFamily.Light, 4).ArmorClass);
        Assert.Equal(2, new ArmorPiece(ArmorSlot.Body, ArmorFamily.Cloth, 4).ArmorClass);
        Assert.Equal(0, new ArmorPiece(ArmorSlot.Body, ArmorFamily.Cloth, 1).ArmorClass);
        foreach (var f in Enum.GetValues<ArmorFamily>())
            for (int k = 1; k <= 10; k++)
                Assert.Equal(Content.Baseline.ArmorValue(f, k), 3 * new ArmorPiece(ArmorSlot.Body, f, k).ArmorClass);   // three pieces are the table's value
    }

    [Fact]
    public void The_level_gate_keeps_a_piece_above_the_level_out_of_the_sheet()
    {
        var (l, ctx) = Duelist();
        l = l with { Armor = [new(ArmorSlot.Body, ArmorFamily.Heavy, 5), new(ArmorSlot.Helmet, ArmorFamily.Heavy, 4)] };
        var problems = GearRules.Check(l, ctx);
        var gate = Assert.Single(problems);
        Assert.Equal(("armor body", "TierAboveLevel"), (gate.Item, gate.Code));
        Assert.Equal(10 + 4, HeroSheets.Compute(l, ctx).ArmorClass.Total);      // only the helmet counts
    }

    [Fact]
    public void Both_attributes_of_the_armor_pair_must_reach_3k_minus_1()
    {
        var (l, ctx) = Duelist(attrs: new HeroAttributes(8, 20, 8));              // pool 36; Might 8 is under the 11 tier 4 needs
        l = WithHeavy(l);
        var problems = GearRules.Check(l, ctx);
        Assert.Equal(3, problems.Count(p => p.Code == "AttributeTooLow"));
        Assert.Equal(10, HeroSheets.Compute(l, ctx).ArmorClass.Total);

        var ok = l with { Attributes = new(11, 14, 11) };
        Assert.Empty(GearRules.Check(ok, ctx));
    }

    [Fact]
    public void A_two_handed_weapon_leaves_no_shield_and_has_its_own_numbers()
    {
        var (l, ctx) = Duelist();
        l = l with { Weapon = new(WeaponType.TwoHanded, 2), Shield = new(4) };
        Assert.Contains(GearRules.Check(l, ctx), p => p is { Item: "shield", Code: "TwoHandedWeapon" });
        var sheet = HeroSheets.Compute(l, ctx);
        Assert.Equal(10, sheet.ArmorClass.Total);                                  // no shield counted
        Assert.Equal(15 + 4, sheet.BasicHit.Total);
        Assert.Equal(13 + 1 - 1, sheet.BasicBonus.Total);                          // attack attribute + tier accuracy - 1

        var finesse = Duelist().L with { Weapon = new(WeaponType.Finesse, 2) };
        var fs = HeroSheets.Compute(finesse, ctx);
        Assert.Equal(15 - 2, fs.BasicHit.Total);
        Assert.Equal(13 + 1 + 1, fs.BasicBonus.Total);
    }

    [Fact]
    public void A_weapon_needs_its_attributes_and_a_tier_the_level_allows()
    {
        var (l, ctx) = Duelist();
        Assert.Contains(GearRules.Check(l with { Weapon = new(WeaponType.OneHanded, 3) }, ctx), p => p.Code == "TierAboveLevel");
        var weak = l with { Weapon = new(WeaponType.OneHanded, 2), Attributes = new(14, 8, 14) };   // attack attribute (Agility) 8 < 9
        Assert.Contains(GearRules.Check(weak, ctx), p => p is { Item: "weapon", Code: "AttributeTooLow" });
        Assert.Equal(Content.Baseline.WeaponDamage(0), HeroSheets.Compute(weak, ctx).BasicHit.Total);     // not wielded: bare hands
    }

    [Fact]
    public void An_implement_is_for_the_implement_classes_only_and_follows_the_level()
    {
        var ctx = HeroContext.For("wizard", 10);
        var (p, s, t) = Content.Baseline.BalancedAttributes(10);
        var l = Loadout.Start("wizard", 10, new HeroAttributes(s, t, p));
        Assert.DoesNotContain(GearRules.Check(l with { Weapon = new(WeaponType.Implement, 2) }, ctx), x => x.Item == "weapon");
        Assert.Contains(GearRules.Check(l with { Weapon = new(WeaponType.Implement, 3) }, ctx), x => x.Code == "ImplementTier");
        Assert.Contains(GearRules.Check(l with { Weapon = new(WeaponType.OneHanded, 2) }, ctx), x => x.Code == "WrongKind");
        Assert.Contains(GearRules.Check(Duelist().L with { Weapon = new(WeaponType.Implement, 2) }, Duelist().Ctx), x => x.Code == "WrongKind");
    }

    [Fact]
    public void The_attributes_must_add_up_to_the_pool_and_stay_above_the_floor()
    {
        var (l, ctx) = Duelist();
        Assert.Empty(GearRules.Check(l, ctx));
        Assert.Contains(GearRules.Check(l with { Attributes = new(12, 13, 12) }, ctx), p => p.Code == "PoolMismatch");
        Assert.Contains(GearRules.Check(l with { Attributes = new(5, 20, 11) }, ctx), p => p.Code == "BelowFloor");   // floor at level 10 is 7
    }

    // ------------------------------------------------------------------ defense runes on armor

    [Fact]
    public void Armor_takes_defense_runes_only_one_per_piece_and_one_per_category_on_the_whole_set()
    {
        var (l, ctx) = Duelist();
        l = WithHeavy(l);
        Assert.Equal(SocketRefusal.NeedsDefenseRune, Sockets.WhyNot(l, ctx, R("slowed"), SocketTarget.OnArmor(ArmorSlot.Body)));

        var guard = Sockets.Put(l, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Body));
        Assert.True(guard.Ok);
        Assert.Equal(SocketRefusal.NoFreeSocket, Sockets.WhyNot(guard.Loadout, ctx, R("ward"), SocketTarget.OnArmor(ArmorSlot.Body)));      // one socket a piece
        Assert.Equal(SocketRefusal.CategoryTaken, Sockets.WhyNot(guard.Loadout, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Helmet)));   // not three Guards

        var ward = Sockets.Put(guard.Loadout, ctx, R("ward"), SocketTarget.OnArmor(ArmorSlot.Helmet));
        var resist = Sockets.Put(ward.Loadout, ctx, R("resist", 2), SocketTarget.OnArmor(ArmorSlot.Belt));
        Assert.True(ward.Ok && resist.Ok);
        Assert.Equal(3, resist.Loadout.ArmorRunes.Count);
    }

    [Fact]
    public void A_piece_that_does_not_fit_has_no_usable_socket()
    {
        var (l, ctx) = Duelist();
        l = l with { Armor = [new(ArmorSlot.Body, ArmorFamily.Heavy, 6)] };
        Assert.Equal(SocketRefusal.ItemNotWorn, Sockets.WhyNot(l, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Body)));
        Assert.Equal(SocketRefusal.NoSuchTarget, Sockets.WhyNot(l, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Belt)));
    }

    [Fact]
    public void Guard_Ward_and_Resist_change_the_sheet_by_their_numbers()
    {
        var (l, ctx) = Duelist();
        l = WithHeavy(l) with { Weapon = new(WeaponType.OneHanded, 2) };
        var plain = HeroSheets.Compute(l, ctx);
        l = Sockets.Put(l, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Body)).Loadout;
        l = Sockets.Put(l, ctx, R("ward"), SocketTarget.OnArmor(ArmorSlot.Helmet)).Loadout;
        l = Sockets.Put(l, ctx, R("resist", 3), SocketTarget.OnArmor(ArmorSlot.Belt)).Loadout;
        var s = HeroSheets.Compute(l, ctx);
        Assert.Equal(plain.ArmorClass.Total + 1, s.ArmorClass.Total);
        Assert.Contains(s.ArmorClass.Parts, p => p.Source == "Guard rune" && p.Value == 1);
        Assert.Equal(plain.Fortitude.Total + 1, s.Fortitude.Total);
        Assert.Equal(plain.Reflex.Total + 1, s.Reflex.Total);
        Assert.Equal(plain.Will.Total + 1, s.Will.Total);
        Assert.Equal(5, s.Resist.Total);
        Assert.Equal(0, plain.Resist.Total);
        Assert.All(new[] { s.ArmorClass, s.Fortitude, s.Reflex, s.Will, s.Resist }, n => Assert.Equal(n.Total, n.Parts.Sum(p => p.Value)));
    }

    [Fact]
    public void Resist_values_are_1_3_and_5_by_tier()
    {
        Assert.Equal([1, 3, 5], new[] { 1, 2, 3 }.Select(t => Runes.ResistValue(R("resist", t))));
    }

    // ------------------------------------------------------------------ the weapon socket

    [Fact]
    public void The_weapon_socket_takes_the_runes_of_its_type_for_the_basic_attack_only_at_will()
    {
        var (l, ctx) = Duelist();
        l = l with { Weapon = new(WeaponType.Finesse, 2) };
        var w = SocketTarget.OnWeapon();
        Assert.Equal(SocketRefusal.NotOnWeaponList, Sockets.WhyNot(l, ctx, R("ongoing"), w));         // finesse: multi-attack, slowed, shift
        Assert.Equal(SocketRefusal.NeedsShapeRune, Sockets.WhyNot(l, ctx, R("guard"), w));
        Assert.Equal(SocketRefusal.None, Sockets.WhyNot(l, ctx, R("slowed"), w));

        var two = l with { Weapon = new(WeaponType.TwoHanded, 2) };
        Assert.Equal(SocketRefusal.None, Sockets.WhyNot(two, ctx, R("push"), w));
        Assert.Equal(SocketRefusal.NotOnWeaponList, Sockets.WhyNot(two, ctx, R("immobilized"), w));    // on no weapon list (powers-and-runes.md 2.2)

        var put = Sockets.Put(l, ctx, R("slowed"), w);
        Assert.Equal(SocketRefusal.NoFreeSocket, Sockets.WhyNot(put.Loadout, ctx, R("multi-attack"), w));   // one socket
        Assert.Equal(SocketRefusal.NoSuchTarget, Sockets.WhyNot(Duelist().L, ctx, R("slowed"), w));          // no weapon
    }

    [Fact]
    public void Every_weapon_list_is_made_of_known_non_defense_runes_and_none_is_encounter_only()
    {
        foreach (var type in Enum.GetValues<WeaponType>())
            foreach (var id in new Weapon(type, 1).RuneList)
            {
                var def = Runes.Get(id);
                Assert.False(def.IsDefense);
                Assert.False(def.EncounterOnly);
            }
    }

    [Fact]
    public void A_weapon_rune_changes_the_basic_attack()
    {
        var (l, ctx) = Duelist();
        l = l with { Weapon = new(WeaponType.Finesse, 2) };
        l = Sockets.Put(l, ctx, R("multi-attack"), SocketTarget.OnWeapon()).Loadout;
        var s = HeroSheets.Compute(l, ctx);
        Assert.Equal(13 - 6, s.BasicHit.Total);                                   // finesse 13, multi-attack costs 6 at weapon tier 2
        Assert.Equal(13 + 2 - 1, s.BasicBonus.Total);
        Assert.Contains(s.BasicHit.Parts, p => p.Source == "Multi-attack rune" && p.Value == -6);
        Assert.Equal(s.BasicHit.Total, s.BasicHit.Parts.Sum(p => p.Value));
    }

    // ------------------------------------------------------------------ power sockets

    private static PowerInfo FindPower(HeroContext ctx, Func<PowerInfo, bool> where) => ctx.Powers.First(where);

    [Fact]
    public void A_power_holds_as_many_runes_as_its_tier_plus_its_upgrades_at_most_six()
    {
        var ctx = HeroContext.For("duelist", 23);
        var p = ctx.Powers.First();
        var (a, b, c) = Content.Baseline.BalancedAttributes(23);
        var l = Loadout.Start("duelist", 23, new HeroAttributes(b, a, c));
        Assert.Equal(p.Tier, Sockets.Capacity(l, p));
        var up = l with { Upgrades = [p.Id, p.Id] };
        Assert.Equal(Math.Min(6, p.Tier + 2), Sockets.Capacity(up, p));
        var many = l with { Upgrades = [p.Id, p.Id, p.Id, p.Id, p.Id, p.Id, p.Id] };
        Assert.Equal(6, Sockets.Capacity(many, p));
        Assert.Equal(4, ctx.UpgradesEarned);
    }

    [Fact]
    public void A_power_takes_one_rune_per_category_and_stops_at_its_capacity()
    {
        var ctx = HeroContext.For("duelist", 23);
        var (a, b, c) = Content.Baseline.BalancedAttributes(23);
        var p = ctx.Powers.First(x => x.Usage == AttackUsage.Encounter && x.Kind != AttackKind.Area);
        var l = Loadout.Start("duelist", 23, new HeroAttributes(b, a, c)) with { Upgrades = [.. Enumerable.Repeat(p.Id, 6 - p.Tier)] };   // room for six
        var t = SocketTarget.OnPower(p.Id);

        l = Sockets.Put(l, ctx, R("ongoing"), t).Loadout;
        Assert.Equal(SocketRefusal.CategoryTaken, Sockets.WhyNot(l, ctx, R("ongoing", 2), t));
        Assert.Equal(SocketRefusal.CategoryTaken, Sockets.WhyNot(l, ctx, R("ongoing", 3), t));
        l = Sockets.Put(l, ctx, R("slowed"), t).Loadout;
        Assert.Equal(SocketRefusal.CategoryTaken, Sockets.WhyNot(l, ctx, R("dazed"), t));         // both are Status
        l = Sockets.Put(l, ctx, R("push"), t).Loadout;
        l = Sockets.Put(l, ctx, R("heal"), t).Loadout;
        l = Sockets.Put(l, ctx, R("multi-attack"), t).Loadout;
        l = Sockets.Put(l, ctx, R("minor-action"), t).Loadout;
        Assert.Equal(6, l.PowerRunesOf(p.Id).Count());                                            // one of each of the six categories
        Assert.Equal(SocketRefusal.CategoryTaken, Sockets.WhyNot(l, ctx, R("pull"), t));
    }

    [Fact]
    public void A_full_power_refuses_even_a_new_category()
    {
        var ctx = HeroContext.For("duelist", 10);
        var p = ctx.Powers.First(x => x.Kind != AttackKind.Area);
        var (a, b, c) = Content.Baseline.BalancedAttributes(10);
        var l = Loadout.Start("duelist", 10, new HeroAttributes(b, a, c));
        var t = SocketTarget.OnPower(p.Id);
        int cap = Sockets.Capacity(l, p);
        string[] order = ["slowed", "push", "ongoing", "multi-attack", "heal", "minor-action"];
        foreach (var id in order.Take(cap)) l = Sockets.Put(l, ctx, R(id), t).Loadout;
        if (cap < 6)
        {
            var extra = order[cap];
            var why = Sockets.WhyNot(l, ctx, R(extra), t);
            Assert.True(why is SocketRefusal.NoFreeSocket or SocketRefusal.EncounterOnly, why.ToString());
            if (p.Usage == AttackUsage.Encounter) Assert.Equal(SocketRefusal.NoFreeSocket, why);
        }
    }

    [Fact]
    public void Usage_and_shape_limits_keep_runes_off_the_wrong_powers()
    {
        // an at-will power refuses the encounter-only runes; an area power refuses multi-attack and the movement runes that need a direction
        var all = HeroClasses.All.Select(c => (Ctx: HeroContext.For(c.Id, 25), C: c)).ToList();
        var atWill = all.SelectMany(x => x.Ctx.Powers.Select(p => (x.Ctx, P: p))).FirstOrDefault(x => x.P.Usage == AttackUsage.AtWill && x.P.Kind != AttackKind.Area);
        var area = all.SelectMany(x => x.Ctx.Powers.Select(p => (x.Ctx, P: p))).FirstOrDefault(x => x.P.Kind == AttackKind.Area);
        var (a, b, c) = Content.Baseline.BalancedAttributes(25);

        if (atWill.P is not null)
        {
            var l = Loadout.Start(atWill.Ctx.Archetype.Id, 25, new HeroAttributes(a, b, c)) with { Upgrades = [atWill.P.Id] };
            foreach (var id in new[] { "stunned", "heal", "minor-action" })
                Assert.Equal(SocketRefusal.EncounterOnly, Sockets.WhyNot(l, atWill.Ctx, R(id), SocketTarget.OnPower(atWill.P.Id)));
        }
        Assert.NotNull(area.P);
        var al = Loadout.Start(area.Ctx.Archetype.Id, 25, new HeroAttributes(a, b, c));
        var at = SocketTarget.OnPower(area.P.Id);
        Assert.Equal(SocketRefusal.NotOnArea, Sockets.WhyNot(al, area.Ctx, R("multi-attack"), at));
        foreach (var id in new[] { "slide", "pull", "shift" })
            Assert.Equal(SocketRefusal.NeedsMovementKind, Sockets.WhyNot(al, area.Ctx, R(id), at));
    }

    [Fact]
    public void A_defense_rune_does_not_fit_a_power_and_an_unknown_power_is_no_target()
    {
        var (l, ctx) = Duelist();
        var p = ctx.Powers.First();
        Assert.Equal(SocketRefusal.NeedsShapeRune, Sockets.WhyNot(l, ctx, R("guard"), SocketTarget.OnPower(p.Id)));
        Assert.Equal(SocketRefusal.NoSuchTarget, Sockets.WhyNot(l, ctx, R("slowed"), SocketTarget.OnPower("duelist.no-such-power")));
    }

    [Fact]
    public void A_rune_cannot_sit_in_two_sockets_and_moving_is_free_and_all_or_nothing()
    {
        var ctx = HeroContext.For("duelist", 10);
        var (a, b, c) = Content.Baseline.BalancedAttributes(10);
        var l = Loadout.Start("duelist", 10, new HeroAttributes(b, a, c));
        var ps = ctx.Powers.Where(x => x.Kind != AttackKind.Area).Take(2).ToList();
        Assert.Equal(2, ps.Count);
        var rune = R("slowed");
        var put = Sockets.Put(l, ctx, rune, SocketTarget.OnPower(ps[0].Id));
        Assert.True(put.Ok);
        Assert.False(Sockets.Put(put.Loadout, ctx, rune, SocketTarget.OnPower(ps[1].Id)).Ok);

        var moved = Sockets.Move(put.Loadout, ctx, SocketTarget.OnPower(ps[0].Id), rune.Serial, SocketTarget.OnPower(ps[1].Id));
        Assert.True(moved.Ok);
        Assert.Empty(moved.Loadout.PowerRunesOf(ps[0].Id));
        Assert.Equal([rune], moved.Loadout.PowerRunesOf(ps[1].Id));

        var refused = Sockets.Move(put.Loadout, ctx, SocketTarget.OnPower(ps[0].Id), rune.Serial, SocketTarget.OnArmor(ArmorSlot.Body));
        Assert.False(refused.Ok);
        Assert.Equal(put.Loadout, refused.Loadout);                                              // the rune stayed where it was
        Assert.Equal(SocketRefusal.NoSuchTarget, Sockets.Move(l, ctx, SocketTarget.OnPower(ps[0].Id), 999999, SocketTarget.OnPower(ps[1].Id)).Refusal);
        Assert.Null(Sockets.Take(l, SocketTarget.OnWeapon(), 1).Rune);
    }

    // ------------------------------------------------------------------ what a rune does

    [Fact]
    public void Rune_costs_follow_the_price_list()
    {
        int Hit(string def, int tier, AttackUsage u, int plain, int weaponTier = 2) => Runes.HitDamage(plain, [Runes.Effect(R(def, tier), u, weaponTier)]);
        Assert.Equal(15, Hit("ongoing", 1, AttackUsage.AtWill, 20));
        Assert.Equal(13, Hit("ongoing", 2, AttackUsage.AtWill, 20));
        Assert.Equal(5, Hit("ongoing", 3, AttackUsage.AtWill, 20));                              // -15 from 20
        Assert.Equal(5, Hit("ongoing", 3, AttackUsage.Encounter, 22));                           // -25, down to the floor of 5
        Assert.Equal(19, Hit("slowed", 1, AttackUsage.AtWill, 20));
        Assert.Equal(18, Hit("dazed", 1, AttackUsage.AtWill, 20));
        Assert.Equal(17, Hit("blinded", 1, AttackUsage.AtWill, 20));
        Assert.Equal(20, Hit("push", 1, AttackUsage.AtWill, 20));
        Assert.Equal(19, Hit("pull", 1, AttackUsage.AtWill, 20));
        Assert.Equal(18, Hit("shift", 1, AttackUsage.AtWill, 20));                               // 2.5 pays 2
        Assert.Equal(12, Hit("heal", 2, AttackUsage.Encounter, 20));
        Assert.Equal(5, Hit("stunned", 1, AttackUsage.Encounter, 22));                           // the hit goes down to the floor
        Assert.Equal(5, Hit("minor-action", 1, AttackUsage.Encounter, 17));
        Assert.Equal([4, 6, 9, 11, 14, 16], Enumerable.Range(1, 6).Select(Runes.MultiCost));
        Assert.Equal(20 - 6, Hit("multi-attack", 1, AttackUsage.AtWill, 20, 2));
    }

    [Fact]
    public void Hit_damage_never_drops_below_5_and_runes_add_up()
    {
        var effects = new[] { "ongoing", "slowed", "dazed", "blinded" }.Select(d => Runes.Effect(R(d), AttackUsage.AtWill, 2)).ToList();   // 5 + 1 + 2 + 3 = 11
        Assert.Equal(9, Runes.HitDamage(20, effects));
        Assert.Equal(5, Runes.HitDamage(12, effects));
        Assert.Equal(7, Runes.HitDamage(7, []));
    }

    [Fact]
    public void Bonus_adjustments_add_up_and_round_half_to_even()
    {
        int Bonus(AttackUsage u, params string[] defs) => Runes.BonusAdjust(defs.Select(d => Runes.Effect(R(d), u, 2)));
        Assert.Equal(1, Bonus(AttackUsage.AtWill, "ongoing"));
        Assert.Equal(2, Bonus(AttackUsage.Encounter, "ongoing"));
        Assert.Equal(0, Bonus(AttackUsage.AtWill, "immobilized"));                                // -0.5 rounds to 0
        Assert.Equal(-2, Bonus(AttackUsage.AtWill, "weakened"));
        Assert.Equal(-4, Bonus(AttackUsage.AtWill, "slide"));
        Assert.Equal(-1, Bonus(AttackUsage.AtWill, "multi-attack"));
        Assert.Equal(-2, Bonus(AttackUsage.Encounter, "stunned"));
        Assert.Equal(-1, Bonus(AttackUsage.AtWill, "ongoing", "weakened"));                       // +1 - 2
    }

    [Fact]
    public void The_sheet_shows_each_power_with_its_runes()
    {
        var ctx = HeroContext.For("duelist", 10);
        var (a, b, c) = Content.Baseline.BalancedAttributes(10);
        var l = Loadout.Start("duelist", 10, new HeroAttributes(b, a, c)) with { Weapon = new(WeaponType.OneHanded, 2) };
        var p = ctx.Powers.First(x => x.Kind != AttackKind.Area);
        var plain = HeroSheets.Compute(l, ctx).Powers.Single(x => x.Id == p.Id);
        Assert.Equal(15 + Content.Baseline.KindDamageAdjustment(p.Kind) + Content.Baseline.UsageDamageAdjustment(p.Usage), plain.PlainHit);
        Assert.Equal(plain.PlainHit, plain.HitDamage);
        Assert.Equal(Sockets.Capacity(l, p), plain.Sockets);

        var with = Sockets.Put(l, ctx, R("ongoing"), SocketTarget.OnPower(p.Id));
        Assert.True(with.Ok);
        var s = HeroSheets.Compute(with.Loadout, ctx).Powers.Single(x => x.Id == p.Id);
        Assert.Equal(plain.HitDamage - 5, s.HitDamage);
        Assert.Equal(plain.AttackBonus + (p.Usage == AttackUsage.Encounter ? 2 : 1), s.AttackBonus);
        Assert.Single(s.Runes);
    }

    // ------------------------------------------------------------------ upgrades

    [Fact]
    public void Upgrade_picks_are_limited_by_level_and_must_name_a_power()
    {
        var ctx = HeroContext.For("duelist", 12);
        var (a, b, c) = Content.Baseline.BalancedAttributes(12);
        var l = Loadout.Start("duelist", 12, new HeroAttributes(b, a, c));
        Assert.Equal(2, ctx.UpgradesEarned);                                                       // levels 8 and 12
        var id = ctx.Powers[0].Id;
        Assert.Empty(GearRules.Check(l with { Upgrades = [id, id] }, ctx));
        Assert.Contains(GearRules.Check(l with { Upgrades = [id, id, id] }, ctx), p => p.Code == "TooMany");
        Assert.Contains(GearRules.Check(l with { Upgrades = ["duelist.nothing"] }, ctx), p => p.Code == "UnknownPower");
    }

    // ------------------------------------------------------------------ essence and the forge

    [Fact]
    public void Forge_prices_are_weight_times_the_essence_of_a_creature_of_the_tier()
    {
        Assert.Equal(4, Runes.ForgePrice("slowed", 1));
        Assert.Equal(12, Runes.ForgePrice("slowed", 2));
        Assert.Equal(41, Runes.ForgePrice("slowed", 3));
        Assert.Equal(3 * 41, Runes.ForgePrice("ongoing", 3));
        Assert.Equal(4 * 12, Runes.ForgePrice("minor-action", 2));
        Assert.Equal(2 * 4, Runes.ForgePrice("pull", 1));
        Assert.Equal(3 * 4, Runes.ForgePrice("resist", 1));
        Assert.Equal(1 * 4, Runes.ForgePrice("guard", 1));
        Assert.All(Runes.Catalog, d => Assert.InRange(d.Weight, 1, 4));
    }

    [Fact]
    public void Essence_income_is_a_quarter_of_the_creature_cost_doubled_for_elites_and_times_5_for_bosses()
    {
        Assert.Equal(9, Runes.EssenceFor(36));
        Assert.Equal(18, Runes.EssenceFor(36, elite: true));
        Assert.Equal(45, Runes.EssenceFor(36, boss: true));
        Assert.Equal(45, Runes.EssenceFor(36, elite: true, boss: true));
    }

    [Fact]
    public void Forging_spends_essence_and_breaking_returns_half()
    {
        var stash = Stash.Empty;
        var made = Forge.Make(stash, 50, "ongoing", 2);                                           // 3 x 12 = 36
        Assert.True(made.Ok);
        Assert.Equal(14, made.Essence);
        Assert.Equal(1, made.Rune!.Serial);
        Assert.Single(made.Stash.Runes);

        var second = Forge.Make(made.Stash, made.Essence, "guard", 1);                           // 4
        Assert.Equal(2, second.Rune!.Serial);
        Assert.Equal(10, second.Essence);

        var broken = Forge.Break(second.Stash, second.Essence, 1);
        Assert.True(broken.Ok);
        Assert.Equal(10 + 18, broken.Essence);
        Assert.Single(broken.Stash.Runes);
    }

    [Fact]
    public void A_forge_action_that_cannot_be_done_changes_nothing()
    {
        var stash = Stash.Empty;
        var poor = Forge.Make(stash, 35, "ongoing", 2);
        Assert.Equal(ForgeRefusal.NotEnoughEssence, poor.Refusal);
        Assert.Equal((stash, 35.0), (poor.Stash, poor.Essence));
        Assert.Equal(ForgeRefusal.UnknownRune, Forge.Make(stash, 999, "nonsense", 1).Refusal);
        Assert.Equal(ForgeRefusal.BadTier, Forge.Make(stash, 999, "slowed", 4).Refusal);
        Assert.Equal(ForgeRefusal.BadTier, Forge.Make(stash, 999, "slowed", 0).Refusal);
        Assert.Equal(ForgeRefusal.NotInStash, Forge.Break(stash, 5, 7).Refusal);
        Assert.Equal(36, Forge.Make(stash, 36, "ongoing", 2).Essence + 36);                       // exact change is enough
    }

    [Fact]
    public void Runes_are_frozen_at_their_tier()
    {
        var made = Forge.Make(Stash.Empty, 100, "heal", 1).Rune!;
        Assert.Equal(1, made.Tier);
        Assert.Equal(5, Runes.Amount(made));
        Assert.Equal(20, Runes.Amount(R("heal", 3)));
        Assert.Equal(3, Runes.PushDistance(R("push", 3)));
        Assert.Throws<ArgumentException>(() => Runes.Make(1, "nonsense", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Runes.Make(1, "slowed", 4));
    }
}
