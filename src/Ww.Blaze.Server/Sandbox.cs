using Ww.Blaze.Content;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>Development-only fights (decision D12): a preset party against a few monsters of the same level in a room made from a seed.</summary>
public static class Sandbox
{
    public static readonly IReadOnlyDictionary<string, string[]> Presets = new Dictionary<string, string[]>
    {
        ["default"] = ["duelist", "assassin", "sorcerer", "cleric"],
        ["duo"] = ["duelist", "cleric"],
        ["solo"] = ["duelist"],
    };

    public const int Foes = 3;

    /// <summary>The fight, or the reason it cannot be made. Reactions are asked of the player; events are recorded for the wire.</summary>
    public static (Encounter? Fight, string? Why) Create(int level, string preset, long roomSeed, DoorSide entry)
    {
        if (level is < 1 or > 30) return (null, "BadLevel");
        if (!Presets.TryGetValue(preset, out var classes)) return (null, "UnknownPreset");
        var rules = new RulesConfig();
        var heroes = DungeonFactory.Party(rules, level, classes, Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, Foes).Select(i => DungeonFactory.Monster(rules, level, i % 4)).ToArray();
        var fight = Encounter.Create(roomSeed, new FightSetup(heroes, foes, rules, null, new SurgeBudget { Left = 3 }, null, entry));
        fight.RecordEvents = true;
        fight.HeroReactions = HeroReactionMode.Ask;
        return (fight, null);
    }
}
