using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// How a hero is named and coloured on every screen (UI review H1–H4, K5; plan M7.1). Class and race come from the snapshots as ids, never from the display name.
/// Identity pattern: the name, then "Race Class · level N".
/// </summary>
public static class HeroView
{
    /// <summary>The hero's colour by party position (the hero id is the position).</summary>
    public static string Tint(int hero) => Pigments.Heroes[((hero % Pigments.Heroes.Count) + Pigments.Heroes.Count) % Pigments.Heroes.Count];

    /// <summary>"duelist" → "Duelist", "half-orc" → "Half orc"; empty stays empty.</summary>
    public static string Title(string? id) => string.IsNullOrEmpty(id) ? "" : char.ToUpperInvariant(id[0]) + id[1..].Replace('-', ' ');

    /// <summary>"Dwarf Duelist", or "Duelist" without a race; "Hero" when the server sent no class.</summary>
    public static string Kind(string? raceId, string? classId)
    {
        string cls = string.IsNullOrEmpty(classId) ? "Hero" : Title(classId);
        return string.IsNullOrEmpty(raceId) ? cls : $"{Title(raceId)} {cls}";
    }

    /// <summary>"Dwarf Duelist · level 6"; without a level (0) just the kind.</summary>
    public static string Identity(string? raceId, string? classId, int level) =>
        level > 0 ? $"{Kind(raceId, classId)} · level {level}" : Kind(raceId, classId);

    /// <summary>The name a hero is called by: the last word of the display name ("Brann"; "Duelist" for an engine placeholder).</summary>
    public static string ShortName(string name) => CombatPresenter.DisplayName(name).Split(' ').Last();

    /// <summary>The monogram letter.</summary>
    public static string Letter(string name) => ShortName(name) is { Length: > 0 } n ? char.ToUpperInvariant(n[0]).ToString() : "?";
}
