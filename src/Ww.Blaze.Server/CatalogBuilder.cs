using System.Security.Cryptography;
using System.Text;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Server;

/// <summary>
/// Builds the display catalog from <c>Content</c> (architecture 4, problem P13): ids, names from <see cref="ContentNames"/> (names.md), and one-line descriptions made from the
/// content's own numbers. Prose rules text (tips, status effects as the player reads them) stays in the client's string table (D16); the catalog never holds behaviour.
/// <see cref="CatalogDto.Version"/> is a hash of the rest, so any content change changes it.
/// </summary>
public static class CatalogBuilder
{
    private static CatalogDto? _cached;

    public static CatalogDto Build() => _cached ??= BuildNew();

    private static CatalogDto BuildNew()
    {
        var dungeons = ContentIds.Dungeons.Select(d =>
        {
            var (name, flavour) = ContentNames.Dungeons[d.Id];
            return new CatalogEntryDto(d.Id, name, $"Levels {d.FirstLevel} to {d.LastLevel}.", flavour);
        }).ToList();
        dungeons.Add(new CatalogEntryDto(ContentIds.Town, "Cinderford", "The town the prologue ends in."));

        var creatures = new List<CatalogCreatureDto>();
        foreach (var d in ContentIds.Dungeons)
        {
            int roles = d.Id == "undercroft" ? ContentIds.PrologueRoleCount : ContentIds.MonsterRoles.Count;
            for (int i = 0; i < roles; i++)
            {
                string role = ContentIds.MonsterRoles[i], id = d.Id + "." + role;
                creatures.Add(new CatalogCreatureDto(id, ContentNames.Monsters[id], role, d.Id, ContentNames.RoleFlavour.GetValueOrDefault(role), false));
            }
        }
        foreach (var (id, (name, flavour)) in ContentNames.Bosses)
            creatures.Add(new CatalogCreatureDto(id, name, id.EndsWith(".final") ? "final-boss" : "boss", id[..id.IndexOf('.')], flavour, true));

        var rules = new RulesConfig();
        var classes = HeroClasses.All.Select(a =>
        {
            var def = GenericHero.AtLevel(30, rules).As(a).Balanced().DefaultPowers().Build().Definition;
            var passives = (a.Passives ?? []).Select(p => new CatalogPassiveDto(p.Level, p.Id)).ToArray();
            return new CatalogClassDto(a.Id, Title(a.Id), passives, def.Attacks.Select(Attack).ToArray());
        }).ToList();

        var races = Race.All.Select(r => new CatalogEntryDto(r.Id, Title(r.Id),
            $"Speed {r.Speed}. Ally aura {r.Ally.Name}, enemy aura {r.Enemy.Name}. Attributes {r.First} and {r.Second}.")).ToList();

        var statuses = Enum.GetValues<Status>().Select(s => new CatalogEntryDto(s.ToString(), s.ToString(), StatusText(s))).ToList();

        var passiveOwner = HeroClasses.All.SelectMany(a => (a.Passives ?? []).Select(p => (p.Id, Class: a.Id, p.Level))).ToDictionary(x => x.Id);
        var passives = typeof(PassiveIds).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).Distinct().Order(StringComparer.Ordinal)
            .Select(id => new CatalogEntryDto(id, ContentIds.PassiveName(id), passiveOwner.TryGetValue(id, out var o) ? $"{Title(o.Class)} passive from level {o.Level}." : "Class passive.")).ToList();

        var body = new CatalogDto("", dungeons, creatures, classes, races, statuses, passives);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ProtocolJson.Write(body)))).ToLowerInvariant()[..16];
        return body with { Version = hash };
    }

    internal static CatalogAttackDto Attack(AttackDefinition a)
    {
        string shape = a.Kind switch
        {
            AttackKind.Melee => "Melee",
            AttackKind.Ranged => $"Ranged {a.Range}",
            AttackKind.Area => $"Area burst {a.AreaRadius} within {a.Range}",
            _ => a.CloseAttackKind == CloseShape.Burst ? $"Close burst {a.Range}" : $"Close blast {a.Range}"
        };
        var results = a.Results.Select(r => r.Kind switch
        {
            ResultKind.Damage => $"{r.Value} damage",
            ResultKind.OngoingDamage => $"ongoing {r.Value} {r.DamageKind}".Trim(),
            _ => r.DamageKind ?? "status"
        });
        string text = $"{shape}, {(a.Usage == AttackUsage.AtWill ? "at-will" : "encounter")}{(a.MinorAction ? ", minor action" : "")}, versus {a.AttackHit.Defense}: {string.Join(", ", results)}.";
        return new CatalogAttackDto(a.Id, a.PowerId, a.Name, a.Kind.ToString(), a.Usage.ToString(), a.IsBasic, a.MinorAction, a.Range, a.AreaRadius, text);
    }

    /// <summary>The one-line effect of each status, as the engine plays it (Statuses.cs).</summary>
    private static string StatusText(Status s) => s switch
    {
        Status.Slowed => "Half speed. Ends with a saving throw.",
        Status.Immobilized => "Cannot move. Ends with a saving throw.",
        Status.Dazed => "A move or an attack in a turn, not both. Ends with a saving throw.",
        Status.Weakened => "Hit damage dealt is halved. Ends with a saving throw.",
        Status.Stunned => "Loses the turn and cannot react. Ends with a saving throw.",
        Status.Blinded => $"{Statuses.BlindedPenalty} on attack rolls. Ends with a saving throw.",
        Status.Dominated => "Loses the turn. Ends with a saving throw.",
        _ => $"{Statuses.MarkedPenalty} on attack rolls against anyone but the marker. Ends after its next turn."
    };

    /// <summary>"warding-prayer" or "cleric" as a name: words capitalised. Names that matter (statuses, dungeons) come from content, not from here.</summary>
    internal static string Title(string id) => string.Join(' ', id.Split('-', '.').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));
}
