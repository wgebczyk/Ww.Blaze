using Ww.Blaze.Content;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Server;

/// <summary>The races, classes and starting numbers a new hero is made from (plan M5.2). Everything comes from the content; the client adds no rules.</summary>
public static class HeroOptions
{
    /// <summary>What each aura does (docs/blaze/races.md 3), at level 1.</summary>
    private static readonly Dictionary<string, string> AuraText = new()
    {
        ["Rally"] = "+2 attack for you and allies in range.",
        ["Provoke"] = "Enemies in range have -2 on attacks against anyone but you.",
        ["Verdant Calm"] = "You and allies in range regain 3 HP at the start of the turn while bloodied.",
        ["Thornbark"] = "Enemies in range take 2 damage at the start of their turn.",
        ["Keen Aim"] = "+3 on Ranged and Area attacks for you and allies in range.",
        ["Moonlit Veil"] = "Enemies in range have -3 on Ranged and Area attacks.",
        ["Trickery"] = "+3 to Fortitude, Reflex and Will for you and allies in range.",
        ["Befuddling Haze"] = "Enemies in range have -1 on all attacks.",
        ["Stout"] = "Resist 1 to every hit and every ongoing tick for you and allies in range.",
        ["Grind"] = "Enemies in range have speed -1.",
        ["Scales"] = "+1 Armor Class for you and allies in range.",
        ["Dread Presence"] = "Enemies in range have -1 to all defenses.",
    };

    private static AuraOptionDto Aura(AuraOption a) => new(a.Name, a.Side.ToString(), AuraText.GetValueOrDefault(a.Name, ""));

    public static HeroOptionsReply Reply(long seq, long replyTo)
    {
        var races = Race.All.Select(r => new RaceOptionDto(r.Id, CatalogBuilder.Title(r.Id), r.First.ToString(), r.Second.ToString(), r.Speed, Aura(r.Ally), Aura(r.Enemy))).ToArray();
        var classes = HeroClasses.All.Select(a =>
        {
            var sample = new HeroPick(a.Id, Race.Human.Id, AuraSide.Ally, Race.Human.First, a.Primary, "Sample");
            var powers = HeroCreation.Build(sample).Definition.Attacks.Select(CatalogBuilder.Attack).Select(x => new ClassPowerDto(x.Name, x.Description)).ToArray();
            string hp = a.HitPointAdjustment > 0 ? "Sturdy" : a.HitPointAdjustment < 0 ? "Frail" : "Standard HP";
            string weapon = a.ImplementWeapon ? "an implement" : "a weapon";
            return new ClassOptionDto(a.Id, CatalogBuilder.Title(a.Id), a.Armor.ToString().ToLowerInvariant(), a.Primary.ToString(), a.Second.ToString(),
                hp, $"{hp}, attacks with {a.AttackAttribute[a.BasicKind]}. Uses {weapon}.", powers);
        }).ToArray();
        return new HeroOptionsReply(seq, replyTo, races, classes, Baseline.AttributePool(1), Baseline.AttributeFloor(1));
    }

    /// <summary>The pick as the rules read it, or the reason it is not allowed.</summary>
    public static (HeroPick? Pick, string? Problem) Read(HeroPickDto d)
    {
        if (!Enum.TryParse<AuraSide>(d.Aura, true, out var side)) return (null, Refusals.BadAura);
        if (!Enum.TryParse<Content.Attribute>(d.RacePoint, true, out var rp)) return (null, Refusals.BadRacePoint);
        if (!Enum.TryParse<Content.Attribute>(d.ClassPoint, true, out var cp)) return (null, Refusals.BadClassPoint);
        var pick = new HeroPick(d.Class.Trim().ToLowerInvariant(), d.Race.Trim().ToLowerInvariant(), side, rp, cp, d.Name ?? "");
        return HeroCreation.WhyNot(pick) is { } why ? (null, why) : (pick, null);
    }

    public static HeroNumbersDto Numbers(HeroPick pick)
    {
        var b = HeroCreation.Build(pick);
        var d = b.Definition;
        var basic = d.Attacks.FirstOrDefault(x => x.IsBasic) ?? d.Attacks[0];
        return new HeroNumbersDto(d.Name, b.Attributes.Might, b.Attributes.Agility, b.Attributes.Mind, d.HitPoints, d.Defenses.ArmorClass, d.Defenses.Fortitude, d.Defenses.Reflex, d.Defenses.Will,
            basic.AttackHit.AttackModifier, $"{basic.Kind} basic attack", d.Movement.Speed);
    }
}
