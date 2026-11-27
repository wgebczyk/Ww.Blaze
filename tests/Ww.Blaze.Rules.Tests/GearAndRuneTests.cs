using System.Collections.Immutable;
using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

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

    [Test]
    public async Task Three_heavy_pieces_of_tier_4_and_a_shield_give_the_worked_example_AC_of_24()
    {
        var (l, ctx) = Duelist();
        l = WithHeavy(l) with { Shield = new(4), Weapon = new(WeaponType.OneHanded, 2) };
        var sheet = HeroSheets.Compute(l, ctx);
        await Assert.That(sheet.ArmorClass.Total).IsEqualTo(24);                                   // rules.md 5.6: 10 + 12 + 2
        await Assert.That(sheet.ArmorClass.Parts.Sum(p => p.Value)).IsEqualTo(sheet.ArmorClass.Total);
        await Assert.That(sheet.Problems).IsEmpty();
    }

    [Test]
    public async Task A_piece_gives_k_minus_0_1_or_2_by_family_and_never_less_than_0()
    {
        await Assert.That(new ArmorPiece(ArmorSlot.Body, ArmorFamily.Heavy, 4).ArmorClass).IsEqualTo(4);
        await Assert.That(new ArmorPiece(ArmorSlot.Body, ArmorFamily.Light, 4).ArmorClass).IsEqualTo(3);
        await Assert.That(new ArmorPiece(ArmorSlot.Body, ArmorFamily.Cloth, 4).ArmorClass).IsEqualTo(2);
        await Assert.That(new ArmorPiece(ArmorSlot.Body, ArmorFamily.Cloth, 1).ArmorClass).IsEqualTo(0);
        foreach (var f in Enum.GetValues<ArmorFamily>())
            for (int k = 1; k <= 10; k++)
                await Assert.That(3 * new ArmorPiece(ArmorSlot.Body, f, k).ArmorClass).IsEqualTo(Content.Baseline.ArmorValue(f, k));   // three pieces are the table's value
    }

    [Test]
    public async Task The_level_gate_keeps_a_piece_above_the_level_out_of_the_sheet()
    {
        var (l, ctx) = Duelist();
        l = l with { Armor = [new(ArmorSlot.Body, ArmorFamily.Heavy, 5), new(ArmorSlot.Helmet, ArmorFamily.Heavy, 4)] };
        var problems = GearRules.Check(l, ctx);
        var gate = await Assert.That(problems).HasSingleItem();
        await Assert.That((gate.Item, gate.Code)).IsEqualTo(("armor body", "TierAboveLevel"));
        await Assert.That(HeroSheets.Compute(l, ctx).ArmorClass.Total).IsEqualTo(10 + 4);      // only the helmet counts
    }

    [Test]
    public async Task Both_attributes_of_the_armor_pair_must_reach_3k_minus_1()
    {
        var (l, ctx) = Duelist(attrs: new HeroAttributes(8, 20, 8));              // pool 36; Might 8 is under the 11 tier 4 needs
        l = WithHeavy(l);
        var problems = GearRules.Check(l, ctx);
        await Assert.That(problems.Count(p => p.Code == "AttributeTooLow")).IsEqualTo(3);
        await Assert.That(HeroSheets.Compute(l, ctx).ArmorClass.Total).IsEqualTo(10);

        var ok = l with { Attributes = new(11, 14, 11) };
        await Assert.That(GearRules.Check(ok, ctx)).IsEmpty();
    }

    [Test]
    public async Task A_two_handed_weapon_leaves_no_shield_and_has_its_own_numbers()
    {
        var (l, ctx) = Duelist();
        l = l with { Weapon = new(WeaponType.TwoHanded, 2), Shield = new(4) };
        await Assert.That(GearRules.Check(l, ctx).Any(p => p is { Item: "shield", Code: "TwoHandedWeapon" })).IsTrue();
        var sheet = HeroSheets.Compute(l, ctx);
        await Assert.That(sheet.ArmorClass.Total).IsEqualTo(10);                                  // no shield counted
        await Assert.That(sheet.BasicHit.Total).IsEqualTo(15 + 4);
        await Assert.That(sheet.BasicBonus.Total).IsEqualTo(13 + 1 - 1);                          // attack attribute + tier accuracy - 1

        var finesse = Duelist().L with { Weapon = new(WeaponType.Finesse, 2) };
        var fs = HeroSheets.Compute(finesse, ctx);
        await Assert.That(fs.BasicHit.Total).IsEqualTo(15 - 2);
        await Assert.That(fs.BasicBonus.Total).IsEqualTo(13 + 1 + 1);
    }

    [Test]
    public async Task A_weapon_needs_its_attributes_and_a_tier_the_level_allows()
    {
        var (l, ctx) = Duelist();
        await Assert.That(GearRules.Check(l with { Weapon = new(WeaponType.OneHanded, 3) }, ctx).Any(p => p.Code == "TierAboveLevel")).IsTrue();
        var weak = l with { Weapon = new(WeaponType.OneHanded, 2), Attributes = new(14, 8, 14) };   // attack attribute (Agility) 8 < 9
        await Assert.That(GearRules.Check(weak, ctx).Any(p => p is { Item: "weapon", Code: "AttributeTooLow" })).IsTrue();
        await Assert.That(HeroSheets.Compute(weak, ctx).BasicHit.Total).IsEqualTo(Content.Baseline.WeaponDamage(0));     // not wielded: bare hands
    }

    [Test]
    public async Task An_implement_is_for_the_implement_classes_only_and_follows_the_level()
    {
        var ctx = HeroContext.For("wizard", 10);
        var (p, s, t) = Content.Baseline.BalancedAttributes(10);
        var l = Loadout.Start("wizard", 10, new HeroAttributes(s, t, p));
        await Assert.That(GearRules.Check(l with { Weapon = new(WeaponType.Implement, 2) }, ctx).Any(x => x.Item == "weapon")).IsFalse();
        await Assert.That(GearRules.Check(l with { Weapon = new(WeaponType.Implement, 3) }, ctx).Any(x => x.Code == "ImplementTier")).IsTrue();
        await Assert.That(GearRules.Check(l with { Weapon = new(WeaponType.OneHanded, 2) }, ctx).Any(x => x.Code == "WrongKind")).IsTrue();
        await Assert.That(GearRules.Check(Duelist().L with { Weapon = new(WeaponType.Implement, 2) }, Duelist().Ctx).Any(x => x.Code == "WrongKind")).IsTrue();
    }

    [Test]
    public async Task The_attributes_must_add_up_to_the_pool_and_stay_above_the_floor()
    {
        var (l, ctx) = Duelist();
        await Assert.That(GearRules.Check(l, ctx)).IsEmpty();
        await Assert.That(GearRules.Check(l with { Attributes = new(12, 13, 12) }, ctx).Any(p => p.Code == "PoolMismatch")).IsTrue();
        await Assert.That(GearRules.Check(l with { Attributes = new(5, 20, 11) }, ctx).Any(p => p.Code == "BelowFloor")).IsTrue();   // floor at level 10 is 7
    }

    // ------------------------------------------------------------------ defense runes on armor

    [Test]
    public async Task Armor_takes_defense_runes_only_one_per_piece_and_one_per_category_on_the_whole_set()
    {
        var (l, ctx) = Duelist();
        l = WithHeavy(l);
        await Assert.That(Sockets.WhyNot(l, ctx, R("slowed"), SocketTarget.OnArmor(ArmorSlot.Body))).IsEqualTo(SocketRefusal.NeedsDefenseRune);

        var guard = Sockets.Put(l, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Body));
        await Assert.That(guard.Ok).IsTrue();
        await Assert.That(Sockets.WhyNot(guard.Loadout, ctx, R("ward"), SocketTarget.OnArmor(ArmorSlot.Body))).IsEqualTo(SocketRefusal.NoFreeSocket);      // one socket a piece
        await Assert.That(Sockets.WhyNot(guard.Loadout, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Helmet))).IsEqualTo(SocketRefusal.CategoryTaken);   // not three Guards

        var ward = Sockets.Put(guard.Loadout, ctx, R("ward"), SocketTarget.OnArmor(ArmorSlot.Helmet));
        var resist = Sockets.Put(ward.Loadout, ctx, R("resist", 2), SocketTarget.OnArmor(ArmorSlot.Belt));
        await Assert.That(ward.Ok && resist.Ok).IsTrue();
        await Assert.That(resist.Loadout.ArmorRunes.Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_piece_that_does_not_fit_has_no_usable_socket()
    {
        var (l, ctx) = Duelist();
        l = l with { Armor = [new(ArmorSlot.Body, ArmorFamily.Heavy, 6)] };
        await Assert.That(Sockets.WhyNot(l, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Body))).IsEqualTo(SocketRefusal.ItemNotWorn);
        await Assert.That(Sockets.WhyNot(l, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Belt))).IsEqualTo(SocketRefusal.NoSuchTarget);
    }

    [Test]
    public async Task Guard_Ward_and_Resist_change_the_sheet_by_their_numbers()
    {
        var (l, ctx) = Duelist();
        l = WithHeavy(l) with { Weapon = new(WeaponType.OneHanded, 2) };
        var plain = HeroSheets.Compute(l, ctx);
        l = Sockets.Put(l, ctx, R("guard"), SocketTarget.OnArmor(ArmorSlot.Body)).Loadout;
        l = Sockets.Put(l, ctx, R("ward"), SocketTarget.OnArmor(ArmorSlot.Helmet)).Loadout;
        l = Sockets.Put(l, ctx, R("resist", 3), SocketTarget.OnArmor(ArmorSlot.Belt)).Loadout;
        var s = HeroSheets.Compute(l, ctx);
        await Assert.That(s.ArmorClass.Total).IsEqualTo(plain.ArmorClass.Total + 1);
        await Assert.That(s.ArmorClass.Parts.Any(p => p.Source == "Guard rune" && p.Value == 1)).IsTrue();
        await Assert.That(s.Fortitude.Total).IsEqualTo(plain.Fortitude.Total + 1);
        await Assert.That(s.Reflex.Total).IsEqualTo(plain.Reflex.Total + 1);
        await Assert.That(s.Will.Total).IsEqualTo(plain.Will.Total + 1);
        await Assert.That(s.Resist.Total).IsEqualTo(5);
        await Assert.That(plain.Resist.Total).IsEqualTo(0);
        foreach (var n in new[] { s.ArmorClass, s.Fortitude, s.Reflex, s.Will, s.Resist }) await Assert.That(n.Parts.Sum(p => p.Value)).IsEqualTo(n.Total);
    }

    [Test]
    public async Task Resist_values_are_1_3_and_5_by_tier()
    {
        await Assert.That(new[] { 1, 2, 3 }.Select(t => Runes.ResistValue(R("resist", t)))).IsEquivalentTo([1, 3, 5], CollectionOrdering.Matching);
    }

    // ------------------------------------------------------------------ the weapon socket

    [Test]
    public async Task The_weapon_socket_takes_the_runes_of_its_type_for_the_basic_attack_only_at_will()
    {
        var (l, ctx) = Duelist();
        l = l with { Weapon = new(WeaponType.Finesse, 2) };
        var w = SocketTarget.OnWeapon();
        await Assert.That(Sockets.WhyNot(l, ctx, R("ongoing"), w)).IsEqualTo(SocketRefusal.NotOnWeaponList);         // finesse: multi-attack, slowed, shift
        await Assert.That(Sockets.WhyNot(l, ctx, R("guard"), w)).IsEqualTo(SocketRefusal.NeedsShapeRune);
        await Assert.That(Sockets.WhyNot(l, ctx, R("slowed"), w)).IsEqualTo(SocketRefusal.None);

        var two = l with { Weapon = new(WeaponType.TwoHanded, 2) };
        await Assert.That(Sockets.WhyNot(two, ctx, R("push"), w)).IsEqualTo(SocketRefusal.None);
        await Assert.That(Sockets.WhyNot(two, ctx, R("immobilized"), w)).IsEqualTo(SocketRefusal.NotOnWeaponList);    // on no weapon list (powers-and-runes.md 2.2)

        var put = Sockets.Put(l, ctx, R("slowed"), w);
        await Assert.That(Sockets.WhyNot(put.Loadout, ctx, R("multi-attack"), w)).IsEqualTo(SocketRefusal.NoFreeSocket);   // one socket
        await Assert.That(Sockets.WhyNot(Duelist().L, ctx, R("slowed"), w)).IsEqualTo(SocketRefusal.NoSuchTarget);          // no weapon
    }

    [Test]
    public async Task Every_weapon_list_is_made_of_known_non_defense_runes_and_none_is_encounter_only()
    {
        foreach (var type in Enum.GetValues<WeaponType>())
            foreach (var id in new Weapon(type, 1).RuneList)
            {
                var def = Runes.Get(id);
                await Assert.That(def.IsDefense).IsFalse();
                await Assert.That(def.EncounterOnly).IsFalse();
            }
    }

    [Test]
    public async Task A_weapon_rune_changes_the_basic_attack()
    {
        var (l, ctx) = Duelist();
        l = l with { Weapon = new(WeaponType.Finesse, 2) };
        l = Sockets.Put(l, ctx, R("multi-attack"), SocketTarget.OnWeapon()).Loadout;
        var s = HeroSheets.Compute(l, ctx);
        await Assert.That(s.BasicHit.Total).IsEqualTo(13 - 6);                                   // finesse 13, multi-attack costs 6 at weapon tier 2
        await Assert.That(s.BasicBonus.Total).IsEqualTo(13 + 2 - 1);
        await Assert.That(s.BasicHit.Parts.Any(p => p.Source == "Multi-attack rune" && p.Value == -6)).IsTrue();
        await Assert.That(s.BasicHit.Parts.Sum(p => p.Value)).IsEqualTo(s.BasicHit.Total);
    }

    // ------------------------------------------------------------------ power sockets

    private static PowerInfo FindPower(HeroContext ctx, Func<PowerInfo, bool> where) => ctx.Powers.First(where);

    [Test]
    public async Task A_power_holds_as_many_runes_as_its_tier_plus_its_upgrades_at_most_six()
    {
        var ctx = HeroContext.For("duelist", 23);
        var p = ctx.Powers.First();
        var (a, b, c) = Content.Baseline.BalancedAttributes(23);
        var l = Loadout.Start("duelist", 23, new HeroAttributes(b, a, c));
        await Assert.That(Sockets.Capacity(l, p)).IsEqualTo(p.Tier);
        var up = l with { Upgrades = [p.Id, p.Id] };
        await Assert.That(Sockets.Capacity(up, p)).IsEqualTo(Math.Min(6, p.Tier + 2));
        var many = l with { Upgrades = [p.Id, p.Id, p.Id, p.Id, p.Id, p.Id, p.Id] };
        await Assert.That(Sockets.Capacity(many, p)).IsEqualTo(6);
        await Assert.That(ctx.UpgradesEarned).IsEqualTo(4);
    }

    [Test]
    public async Task A_power_takes_one_rune_per_category_and_stops_at_its_capacity()
    {
        var ctx = HeroContext.For("duelist", 23);
        var (a, b, c) = Content.Baseline.BalancedAttributes(23);
        var p = ctx.Powers.First(x => x.Usage == AttackUsage.Encounter && x.Kind != AttackKind.Area);
        var l = Loadout.Start("duelist", 23, new HeroAttributes(b, a, c)) with { Upgrades = [.. Enumerable.Repeat(p.Id, 6 - p.Tier)] };   // room for six
        var t = SocketTarget.OnPower(p.Id);

        l = Sockets.Put(l, ctx, R("ongoing"), t).Loadout;
        await Assert.That(Sockets.WhyNot(l, ctx, R("ongoing", 2), t)).IsEqualTo(SocketRefusal.CategoryTaken);
        await Assert.That(Sockets.WhyNot(l, ctx, R("ongoing", 3), t)).IsEqualTo(SocketRefusal.CategoryTaken);
        l = Sockets.Put(l, ctx, R("slowed"), t).Loadout;
        await Assert.That(Sockets.WhyNot(l, ctx, R("dazed"), t)).IsEqualTo(SocketRefusal.CategoryTaken);         // both are Status
        l = Sockets.Put(l, ctx, R("push"), t).Loadout;
        l = Sockets.Put(l, ctx, R("heal"), t).Loadout;
        l = Sockets.Put(l, ctx, R("multi-attack"), t).Loadout;
        l = Sockets.Put(l, ctx, R("minor-action"), t).Loadout;
        await Assert.That(l.PowerRunesOf(p.Id).Count()).IsEqualTo(6);                                            // one of each of the six categories
        await Assert.That(Sockets.WhyNot(l, ctx, R("pull"), t)).IsEqualTo(SocketRefusal.CategoryTaken);
    }

    [Test]
    public async Task A_full_power_refuses_even_a_new_category()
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
            await Assert.That(why is SocketRefusal.NoFreeSocket or SocketRefusal.EncounterOnly).IsTrue();
            if (p.Usage == AttackUsage.Encounter) await Assert.That(why).IsEqualTo(SocketRefusal.NoFreeSocket);
        }
    }

    [Test]
    public async Task Usage_and_shape_limits_keep_runes_off_the_wrong_powers()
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
                await Assert.That(Sockets.WhyNot(l, atWill.Ctx, R(id), SocketTarget.OnPower(atWill.P.Id))).IsEqualTo(SocketRefusal.EncounterOnly);
        }
        await Assert.That(area.P).IsNotNull();
        var al = Loadout.Start(area.Ctx.Archetype.Id, 25, new HeroAttributes(a, b, c));
        var at = SocketTarget.OnPower(area.P.Id);
        await Assert.That(Sockets.WhyNot(al, area.Ctx, R("multi-attack"), at)).IsEqualTo(SocketRefusal.NotOnArea);
        foreach (var id in new[] { "slide", "pull", "shift" })
            await Assert.That(Sockets.WhyNot(al, area.Ctx, R(id), at)).IsEqualTo(SocketRefusal.NeedsMovementKind);
    }

    [Test]
    public async Task A_defense_rune_does_not_fit_a_power_and_an_unknown_power_is_no_target()
    {
        var (l, ctx) = Duelist();
        var p = ctx.Powers.First();
        await Assert.That(Sockets.WhyNot(l, ctx, R("guard"), SocketTarget.OnPower(p.Id))).IsEqualTo(SocketRefusal.NeedsShapeRune);
        await Assert.That(Sockets.WhyNot(l, ctx, R("slowed"), SocketTarget.OnPower("duelist.no-such-power"))).IsEqualTo(SocketRefusal.NoSuchTarget);
    }

    [Test]
    public async Task An_ongoing_rune_is_refused_on_a_power_that_already_has_ongoing_damage()
    {
        var ctx = HeroContext.For("sorcerer", 10);
        var (a, b, c) = Content.Baseline.BalancedAttributes(10);
        var l = Loadout.Start("sorcerer", 10, new HeroAttributes(c, b, a));
        var withOngoing = ctx.Powers.First(p => p.HasOngoing);
        var without = ctx.Powers.First(p => !p.HasOngoing && p.Usage == AttackUsage.Encounter);
        await Assert.That(Sockets.WhyNot(l, ctx, R("ongoing"), SocketTarget.OnPower(withOngoing.Id))).IsEqualTo(SocketRefusal.AlreadyOngoing);
        await Assert.That(Sockets.WhyNot(l, ctx, R("slowed"), SocketTarget.OnPower(withOngoing.Id))).IsNotEqualTo(SocketRefusal.AlreadyOngoing);
        await Assert.That(Sockets.WhyNot(l, ctx, R("ongoing"), SocketTarget.OnPower(without.Id))).IsEqualTo(SocketRefusal.None);
        await Assert.That(Sockets.Reason(SocketRefusal.AlreadyOngoing)).Contains("ongoing");
    }

    [Test]
    public async Task A_rune_cannot_sit_in_two_sockets_and_moving_is_free_and_all_or_nothing()
    {
        var ctx = HeroContext.For("duelist", 10);
        var (a, b, c) = Content.Baseline.BalancedAttributes(10);
        var l = Loadout.Start("duelist", 10, new HeroAttributes(b, a, c));
        var ps = ctx.Powers.Where(x => x.Kind != AttackKind.Area).Take(2).ToList();
        await Assert.That(ps.Count).IsEqualTo(2);
        var rune = R("slowed");
        var put = Sockets.Put(l, ctx, rune, SocketTarget.OnPower(ps[0].Id));
        await Assert.That(put.Ok).IsTrue();
        await Assert.That(Sockets.Put(put.Loadout, ctx, rune, SocketTarget.OnPower(ps[1].Id)).Ok).IsFalse();

        var moved = Sockets.Move(put.Loadout, ctx, SocketTarget.OnPower(ps[0].Id), rune.Serial, SocketTarget.OnPower(ps[1].Id));
        await Assert.That(moved.Ok).IsTrue();
        await Assert.That(moved.Loadout.PowerRunesOf(ps[0].Id)).IsEmpty();
        await Assert.That(moved.Loadout.PowerRunesOf(ps[1].Id)).IsEquivalentTo([rune], CollectionOrdering.Matching);

        var refused = Sockets.Move(put.Loadout, ctx, SocketTarget.OnPower(ps[0].Id), rune.Serial, SocketTarget.OnArmor(ArmorSlot.Body));
        await Assert.That(refused.Ok).IsFalse();
        await Assert.That(refused.Loadout).IsEqualTo(put.Loadout);                                              // the rune stayed where it was
        await Assert.That(Sockets.Move(l, ctx, SocketTarget.OnPower(ps[0].Id), 999999, SocketTarget.OnPower(ps[1].Id)).Refusal).IsEqualTo(SocketRefusal.NoSuchTarget);
        await Assert.That(Sockets.Take(l, SocketTarget.OnWeapon(), 1).Rune).IsNull();
    }

    // ------------------------------------------------------------------ what a rune does

    [Test]
    public async Task Rune_costs_follow_the_price_list()
    {
        int Hit(string def, int tier, AttackUsage u, int plain, int weaponTier = 2) => Runes.HitDamage(plain, [Runes.Effect(R(def, tier), u, weaponTier)]);
        await Assert.That(Hit("ongoing", 1, AttackUsage.AtWill, 20)).IsEqualTo(15);
        await Assert.That(Hit("ongoing", 2, AttackUsage.AtWill, 20)).IsEqualTo(13);
        await Assert.That(Hit("ongoing", 3, AttackUsage.AtWill, 20)).IsEqualTo(5);                              // -15 from 20
        await Assert.That(Hit("ongoing", 3, AttackUsage.Encounter, 22)).IsEqualTo(5);                           // -25, down to the floor of 5
        await Assert.That(Hit("slowed", 1, AttackUsage.AtWill, 20)).IsEqualTo(19);
        await Assert.That(Hit("dazed", 1, AttackUsage.AtWill, 20)).IsEqualTo(19);
        await Assert.That(Hit("blinded", 1, AttackUsage.AtWill, 20)).IsEqualTo(17);
        await Assert.That(Hit("push", 1, AttackUsage.AtWill, 20)).IsEqualTo(20);
        await Assert.That(Hit("pull", 1, AttackUsage.AtWill, 20)).IsEqualTo(19);
        await Assert.That(Hit("shift", 1, AttackUsage.AtWill, 20)).IsEqualTo(18);                               // 2.5 pays 2
        await Assert.That(Hit("heal", 2, AttackUsage.Encounter, 20)).IsEqualTo(12);
        await Assert.That(Hit("stunned", 1, AttackUsage.Encounter, 22)).IsEqualTo(5);                           // the hit goes down to the floor
        await Assert.That(Hit("minor-action", 1, AttackUsage.Encounter, 17)).IsEqualTo(5);
        await Assert.That(Enumerable.Range(1, 6).Select(Runes.MultiCost)).IsEquivalentTo([4, 6, 9, 11, 14, 16], CollectionOrdering.Matching);
        await Assert.That(Hit("multi-attack", 1, AttackUsage.AtWill, 20, 2)).IsEqualTo(20 - 6);
    }

    [Test]
    public async Task Immobilized_Slowed_and_Dazed_are_tiered_by_duration_and_save_and_price()
    {
        int Hit(string def, int tier) => 100 - Runes.HitDamage(100, [Runes.Effect(R(def, tier), AttackUsage.AtWill, 2)]);
        await Assert.That(new[] { 1, 2, 3 }.Select(t => Hit("immobilized", t))).IsEquivalentTo([1, 3, 6], CollectionOrdering.Matching);
        await Assert.That(new[] { 1, 2, 3 }.Select(t => Hit("slowed", t))).IsEquivalentTo([1, 1, 3], CollectionOrdering.Matching);
        await Assert.That(new[] { 1, 2, 3 }.Select(t => Hit("dazed", t))).IsEquivalentTo([1, 3, 6], CollectionOrdering.Matching);
        await Assert.That(Runes.BonusAdjust([Runes.Effect(R("immobilized", 3), AttackUsage.AtWill, 2)])).IsEqualTo(-1);
        await Assert.That(Runes.BonusAdjust([Runes.Effect(R("dazed", 3), AttackUsage.AtWill, 2)])).IsEqualTo(-1);

        await Assert.That(Runes.IsBrief(R("slowed", 1))).IsTrue();
        await Assert.That(Runes.IsBrief(R("slowed", 2))).IsFalse();
        await Assert.That(Runes.IsBrief(R("blinded", 1))).IsFalse();
        await Assert.That(Runes.SavePenalty(R("dazed", 3))).IsEqualTo(Runes.HardSavePenalty);
        await Assert.That(Runes.SavePenalty(R("dazed", 2))).IsEqualTo(0);
        await Assert.That(Runes.SavePenalty(R("weakened", 3))).IsEqualTo(0);

        await Assert.That(Runes.Describe(R("immobilized", 1))).Contains("end of the target's next turn");
        await Assert.That(Runes.Describe(R("immobilized", 2))).IsEqualTo("Immobilized, save ends.");
        await Assert.That(Runes.Describe(R("immobilized", 3))).Contains("−2");
    }

    [Test]
    public async Task A_tiered_status_rune_puts_the_duration_and_save_penalty_on_the_attack()
    {
        AttackResult StatusOf(string def, int tier)
        {
            var rune = R(def, tier);
            var creature = Content.GenericCreature.AtLevel(10, new RulesConfig()).Basic(AttackKind.Melee, s => LoadoutHero.Apply(s, rune, AttackUsage.AtWill, 2)).Build();
            return creature.Attacks.Single().Results.Single(r => r.Kind == ResultKind.Status);
        }
        var t1 = StatusOf("immobilized", 1);
        await Assert.That((t1.DamageKind, t1.EndOn, t1.Value)).IsEqualTo(("Immobilized", "EndOfNextTurn", 0));
        var t2 = StatusOf("slowed", 2);
        await Assert.That((t2.DamageKind, t2.EndOn, t2.Value)).IsEqualTo(("Slowed", "SavingThrow", 0));
        var t3 = StatusOf("dazed", 3);
        await Assert.That((t3.DamageKind, t3.EndOn, t3.Value)).IsEqualTo(("Dazed", "SavingThrow", Runes.HardSavePenalty));
    }

    [Test]
    public async Task Hit_damage_never_drops_below_5_and_runes_add_up()
    {
        var effects = new[] { "ongoing", "slowed", "dazed", "blinded" }.Select(d => Runes.Effect(R(d), AttackUsage.AtWill, 2)).ToList();   // 5 + 1 + 1 + 3 = 10
        await Assert.That(Runes.HitDamage(20, effects)).IsEqualTo(10);
        await Assert.That(Runes.HitDamage(12, effects)).IsEqualTo(5);
        await Assert.That(Runes.HitDamage(7, [])).IsEqualTo(7);
    }

    [Test]
    public async Task Bonus_adjustments_add_up_and_round_half_to_even()
    {
        int Bonus(AttackUsage u, params string[] defs) => Runes.BonusAdjust(defs.Select(d => Runes.Effect(R(d), u, 2)));
        await Assert.That(Bonus(AttackUsage.AtWill, "ongoing")).IsEqualTo(1);
        await Assert.That(Bonus(AttackUsage.Encounter, "ongoing")).IsEqualTo(2);
        await Assert.That(Bonus(AttackUsage.AtWill, "immobilized")).IsEqualTo(0);                                // -0.5 rounds to 0
        await Assert.That(Bonus(AttackUsage.AtWill, "weakened")).IsEqualTo(-2);
        await Assert.That(Bonus(AttackUsage.AtWill, "slide")).IsEqualTo(-4);
        await Assert.That(Bonus(AttackUsage.AtWill, "multi-attack")).IsEqualTo(-1);
        await Assert.That(Bonus(AttackUsage.Encounter, "stunned")).IsEqualTo(-2);
        await Assert.That(Bonus(AttackUsage.AtWill, "ongoing", "weakened")).IsEqualTo(-1);                       // +1 - 2
    }

    [Test]
    public async Task The_sheet_shows_each_power_with_its_runes()
    {
        var ctx = HeroContext.For("duelist", 10);
        var (a, b, c) = Content.Baseline.BalancedAttributes(10);
        var l = Loadout.Start("duelist", 10, new HeroAttributes(b, a, c)) with { Weapon = new(WeaponType.OneHanded, 2) };
        var p = ctx.Powers.First(x => x.Kind != AttackKind.Area);
        var plain = HeroSheets.Compute(l, ctx).Powers.Single(x => x.Id == p.Id);
        await Assert.That(plain.PlainHit).IsEqualTo(15 + Content.Baseline.KindDamageAdjustment(p.Kind) + Content.Baseline.UsageDamageAdjustment(p.Usage));
        await Assert.That(plain.HitDamage).IsEqualTo(plain.PlainHit);
        await Assert.That(plain.Sockets).IsEqualTo(Sockets.Capacity(l, p));

        var with = Sockets.Put(l, ctx, R("ongoing"), SocketTarget.OnPower(p.Id));
        await Assert.That(with.Ok).IsTrue();
        var s = HeroSheets.Compute(with.Loadout, ctx).Powers.Single(x => x.Id == p.Id);
        await Assert.That(s.HitDamage).IsEqualTo(plain.HitDamage - 5);
        await Assert.That(s.AttackBonus).IsEqualTo(plain.AttackBonus + (p.Usage == AttackUsage.Encounter ? 2 : 1));
        await Assert.That(s.Runes).HasSingleItem();
    }

    // ------------------------------------------------------------------ upgrades

    [Test]
    public async Task Upgrade_picks_are_limited_by_level_and_must_name_a_power()
    {
        var ctx = HeroContext.For("duelist", 12);
        var (a, b, c) = Content.Baseline.BalancedAttributes(12);
        var l = Loadout.Start("duelist", 12, new HeroAttributes(b, a, c));
        await Assert.That(ctx.UpgradesEarned).IsEqualTo(2);                                                       // levels 8 and 12
        var id = ctx.Powers[0].Id;
        await Assert.That(GearRules.Check(l with { Upgrades = [id, id] }, ctx)).IsEmpty();
        await Assert.That(GearRules.Check(l with { Upgrades = [id, id, id] }, ctx).Any(p => p.Code == "TooMany")).IsTrue();
        await Assert.That(GearRules.Check(l with { Upgrades = ["duelist.nothing"] }, ctx).Any(p => p.Code == "UnknownPower")).IsTrue();
    }

    // ------------------------------------------------------------------ essence and the forge

    [Test]
    public async Task Forge_prices_are_weight_times_the_essence_of_a_creature_of_the_tier()
    {
        await Assert.That(Runes.ForgePrice("slowed", 1)).IsEqualTo(4);
        await Assert.That(Runes.ForgePrice("slowed", 2)).IsEqualTo(12);
        await Assert.That(Runes.ForgePrice("slowed", 3)).IsEqualTo(41);
        await Assert.That(Runes.ForgePrice("ongoing", 3)).IsEqualTo(3 * 41);
        await Assert.That(Runes.ForgePrice("minor-action", 2)).IsEqualTo(4 * 12);
        await Assert.That(Runes.ForgePrice("pull", 1)).IsEqualTo(2 * 4);
        await Assert.That(Runes.ForgePrice("resist", 1)).IsEqualTo(3 * 4);
        await Assert.That(Runes.ForgePrice("guard", 1)).IsEqualTo(1 * 4);
        foreach (var d in Runes.Catalog) await Assert.That(d.Weight).IsBetween(1,4);
    }

    [Test]
    public async Task Essence_income_is_a_quarter_of_the_creature_cost_doubled_for_elites_and_times_5_for_bosses()
    {
        await Assert.That(Runes.EssenceFor(36)).IsEqualTo(9);
        await Assert.That(Runes.EssenceFor(36, elite: true)).IsEqualTo(18);
        await Assert.That(Runes.EssenceFor(36, boss: true)).IsEqualTo(45);
        await Assert.That(Runes.EssenceFor(36, elite: true, boss: true)).IsEqualTo(45);
    }

    [Test]
    public async Task Forging_spends_essence_and_breaking_returns_half()
    {
        var stash = Stash.Empty;
        var made = Forge.Make(stash, 50, "ongoing", 2);                                           // 3 x 12 = 36
        await Assert.That(made.Ok).IsTrue();
        await Assert.That(made.Essence).IsEqualTo(14);
        await Assert.That(made.Rune!.Serial).IsEqualTo(1);
        await Assert.That(made.Stash.Runes).HasSingleItem();

        var second = Forge.Make(made.Stash, made.Essence, "guard", 1);                           // 4
        await Assert.That(second.Rune!.Serial).IsEqualTo(2);
        await Assert.That(second.Essence).IsEqualTo(10);

        var broken = Forge.Break(second.Stash, second.Essence, 1);
        await Assert.That(broken.Ok).IsTrue();
        await Assert.That(broken.Essence).IsEqualTo(10 + 18);
        await Assert.That(broken.Stash.Runes).HasSingleItem();
    }

    [Test]
    public async Task A_forge_action_that_cannot_be_done_changes_nothing()
    {
        var stash = Stash.Empty;
        var poor = Forge.Make(stash, 35, "ongoing", 2);
        await Assert.That(poor.Refusal).IsEqualTo(ForgeRefusal.NotEnoughEssence);
        await Assert.That((poor.Stash, poor.Essence)).IsEqualTo((stash, 35.0));
        await Assert.That(Forge.Make(stash, 999, "nonsense", 1).Refusal).IsEqualTo(ForgeRefusal.UnknownRune);
        await Assert.That(Forge.Make(stash, 999, "slowed", 4).Refusal).IsEqualTo(ForgeRefusal.BadTier);
        await Assert.That(Forge.Make(stash, 999, "slowed", 0).Refusal).IsEqualTo(ForgeRefusal.BadTier);
        await Assert.That(Forge.Break(stash, 5, 7).Refusal).IsEqualTo(ForgeRefusal.NotInStash);
        await Assert.That(Forge.Make(stash, 36, "ongoing", 2).Essence + 36).IsEqualTo(36);                       // exact change is enough
    }

    [Test]
    public async Task Runes_are_frozen_at_their_tier()
    {
        var made = Forge.Make(Stash.Empty, 100, "heal", 1).Rune!;
        await Assert.That(made.Tier).IsEqualTo(1);
        await Assert.That(Runes.Amount(made)).IsEqualTo(5);
        await Assert.That(Runes.Amount(R("heal", 3))).IsEqualTo(20);
        await Assert.That(Runes.PushDistance(R("push", 3))).IsEqualTo(3);
        Assert.Throws<ArgumentException>(() => Runes.Make(1, "nonsense", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Runes.Make(1, "slowed", 4));
    }
}