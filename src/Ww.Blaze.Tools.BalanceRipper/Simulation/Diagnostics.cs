using System.Collections.Concurrent;

namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

/// <summary>
/// Tool switch <c>--diag &lt;class&gt;</c>: counts what the heroes of one class do (attacks used, hits, damage, heals, reactions) over all fights of the run,
/// to see why a class measures the way it does. Off by default; thread-safe.
/// </summary>
public static class Diagnostics
{
    public static string? Class { get; set; }
    private static readonly ConcurrentDictionary<string, double> Counters = new();

    public static bool Tracks(Combatant c) => Class is not null && c.IsHero && c.Def.Id.StartsWith(Class + "-", StringComparison.Ordinal);

    public static void Add(string key, double value = 1) => Counters.AddOrUpdate(key, value, (_, old) => old + value);

    public static void Print(TextWriter w)
    {
        if (Class is null) return;
        double fights = Counters.GetValueOrDefault("fights", 1);
        w.WriteLine();
        w.WriteLine($"Diagnostics for {Class}: {fights:N0} fights, per fight and per hero of the class");
        foreach (var kv in Counters.OrderBy(k => k.Key, StringComparer.Ordinal))
            if (kv.Key != "fights") w.WriteLine($"  {kv.Key,-44} {kv.Value / fights,9:F2}");
    }
}
