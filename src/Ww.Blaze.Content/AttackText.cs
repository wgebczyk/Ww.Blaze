namespace Ww.Blaze.Content;

/// <summary>
/// The words for what an attack does, all of it: damage (and the number of attacks), ongoing damage, statuses with how long they last, forced movement, shifts, what it gives the hero's side and a counterattack.
/// One place, so the combat card, the turn bar, the hero sheet, the level-up screen and the catalog never leave an effect out (a rune's effect is part of the power: the attack is built with it).
/// </summary>
public static class AttackText
{
    /// <summary>Each effect on its own, in reading order.</summary>
    public static IReadOnlyList<string> Effects(AttackDefinition a)
    {
        var list = new List<string>();
        foreach (var r in a.Results.Where(r => r.Kind == ResultKind.Damage))
            list.Add(a.Hits > 1 ? $"{a.Hits} attacks, {r.Value / a.Hits} damage each" : $"{r.Value} damage");
        foreach (var r in a.Results.Where(r => r.Kind == ResultKind.OngoingDamage))
            list.Add($"ongoing {r.Value}{(string.IsNullOrWhiteSpace(r.DamageKind) ? "" : " " + r.DamageKind!.ToLowerInvariant())} damage, {Ends(r.EndOn)}");
        foreach (var r in a.Results.Where(r => r.Kind == ResultKind.Status))
            list.Add($"{r.DamageKind}, {Ends(r.EndOn)}{(r.Value > 0 && r.EndOn != "EndOfNextTurn" ? $" at −{r.Value} to the save" : "")}");
        if (a.Forced is { } f) list.Add($"{f.Kind.ToString().ToLowerInvariant()} {f.Distance}");
        if (a.ShiftBefore > 0) list.Add($"shift {a.ShiftBefore} before the attack");
        if (a.ShiftAfter > 0) list.Add($"shift {a.ShiftAfter} after the attack");
        foreach (var e in a.AllyEffects ?? []) list.Add(Ally(e));
        if (a.CounterBasic) list.Add("until your next turn, you make a basic attack against the first enemy that attacks you");
        return list;
    }

    /// <summary>The effects as one sentence part: "26 damage, ongoing 20 damage, save ends".</summary>
    public static string Effect(AttackDefinition a) => string.Join(", ", Effects(a));

    private static string Ends(string? endOn) => endOn switch
    {
        "EndOfNextTurn" => "until the end of its next turn",
        _ => "save ends",
    };

    private static string Who(AllyEffect e) => e.Scope switch
    {
        AllyScope.Self => "you",
        AllyScope.OneAlly => $"one ally within {e.Range}",
        AllyScope.TwoAllies => $"two allies within {e.Range}",
        AllyScope.Burst => $"allies within {e.Range}",
        _ => "all allies",
    };

    private static string Ally(AllyEffect e)
    {
        string who = Who(e);
        return e.Kind switch
        {
            AllyEffectKind.AttackBonus => $"{who}: +{e.Value} attack until the end of the next turn",
            AllyEffectKind.ArmorClassBonus => $"{who}: +{e.Value} AC until the end of the next turn",
            AllyEffectKind.AllDefensesBonus => $"{who}: +{e.Value} to all defenses until the end of the next turn",
            AllyEffectKind.Resist => $"{who}: resist {e.Value} until the end of the next turn",
            AllyEffectKind.DamageOnTarget => e.Value > 0 ? $"{who}: +{e.Value} damage against the target" : $"{who}: bonus damage against the target",
            AllyEffectKind.Heal => e.Scale > 1 ? $"{who}: regains twice the heal amount" : $"{who}: regains the heal amount",
            AllyEffectKind.BasicAttack => $"{who}: makes a basic attack against the target",
            _ => $"{who}: shifts up to {e.Value}",
        };
    }
}
