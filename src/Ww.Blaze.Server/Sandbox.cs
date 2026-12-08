using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>Development-only fights (decision D12): a preset party against a few monsters of the same level in a room made from a seed.</summary>
public static class Sandbox
{
    public static readonly IReadOnlyDictionary<string, string[]> Presets = new Dictionary<string, string[]>
    {
        // "class:race:aura side" (see DungeonFactory.Party): the races give the aura zones the grid can show
        ["default"] = ["duelist:dwarf:ally", "assassin:elf:enemy", "sorcerer:elf:ally", "cleric:dwarf:ally"],
        ["duo"] = ["duelist:dwarf:ally", "cleric:elf:ally"],
        ["solo"] = ["duelist"],
        // a fixed scene to check melee reach: the Assassin with two creatures side by side above him, one straight in front and one diagonal (see Create)
        ["diagonal"] = ["assassin:elf:ally"],
    };

    public const int Foes = 3;

    /// <summary>The fight, or the reason it cannot be made. Reactions are asked of the player; events are recorded for the wire.</summary>
    public static (Encounter? Fight, string? Why) Create(int level, string preset, long roomSeed, DoorSide entry)
    {
        if (level is < 1 or > 30) return (null, Refusals.BadLevel);
        if (!Presets.TryGetValue(preset, out var classes)) return (null, Refusals.UnknownPreset);
        var rules = new RulesConfig();
        var heroes = DungeonFactory.Party(rules, level, classes, Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, Foes).Select(i => DungeonFactory.Monster(rules, level, i % 4)).ToArray();
        FightLayout? layout = null;
        if (preset == "diagonal")
        {
            foes = foes.Take(2).ToArray();
            layout = new FightLayout(BattleMap.FromRows(Enumerable.Repeat("............", 12).ToArray()), [new Pos(5, 6)], [new Pos(5, 5), new Pos(6, 5)]);
        }
        var fight = Encounter.Create(roomSeed, new FightSetup(heroes, foes, rules, null, new SurgeBudget { Left = 3 }, layout, entry));
        fight.RecordEvents = true;
        fight.HeroReactions = HeroReactionMode.Ask;
        return (fight, null);
    }
}
