using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>A square the current hero can walk to: the cost of the cheapest way and the square that way comes from (null at the hero's own square).
/// <paramref name="CanStop"/> is false for a square held by an ally (it can be walked through, not stopped on).</summary>
public sealed record MoveTile(Pos Pos, int Cost, Pos? From, bool CanStop);

/// <summary>Everything the hero can reach with the speed left (<paramref name="Budget"/>), the answer to <c>PreviewMove</c> (architecture 7.2). A path is rebuilt by following <see cref="MoveTile.From"/>.</summary>
public sealed record MovePreview(int Actor, int Budget, IReadOnlyList<MoveTile> Tiles)
{
    public MoveTile? At(Pos p) => Tiles.FirstOrDefault(t => t.Pos == p);

    /// <summary>The squares after the hero's own, in order, to give a <see cref="MoveCommand"/>; null when <paramref name="to"/> cannot be reached or stopped on.</summary>
    public List<Pos>? PathTo(Pos to)
    {
        if (At(to) is not { CanStop: true, From: not null }) return null;
        var path = new List<Pos>();
        for (var tile = At(to); tile is { From: not null }; tile = At(tile.From.Value)) path.Add(tile.Pos);
        path.Reverse();
        return path;
    }
}

/// <summary>One creature an attack would touch. <paramref name="LineOfSight"/> false: it is in the area but cannot be seen from the origin, so it is not hit.
/// Hit chance and damage are those of this attack from where the hero stands; damage is the same on every hit today (<c>DamageMin == DamageMax</c>),
/// after the target's resist and before reactions (a reaction such as Perfect Parry is not previewed).</summary>
public sealed record Affected(int Unit, bool LineOfSight, double HitChance, int DamageMin, int DamageMax, int Ongoing, IReadOnlyList<string> Statuses);

/// <summary>One way to aim a power: a target (single attacks), an origin (blast corner or area centre) or neither (burst). <paramref name="Valid"/> false: it cannot be used
/// (the target is out of sight, or nobody would be hit).</summary>
public sealed record PowerOption(int? Target, Pos? Origin, bool Valid, IReadOnlyList<Affected> Affected);

/// <summary>The answer to <c>PreviewPower</c>: whether the power can be used now and, for every target or origin, who it would hit and how likely.
/// <paramref name="Shape"/>: single, burst, blast or area.</summary>
public sealed record PowerPreview(string AttackId, string? PowerId, string Shape, bool Usable, Refusal WhyNot, int Range, int? Radius, bool Mastery, IReadOnlyList<PowerOption> Options);

/// <summary>The answer to <c>PreviewApproach</c>: the squares the hero can walk to (with their cost) from which the power reaches the aimed square. <paramref name="InRange"/>: he can use it where he stands.
/// <paramref name="Short"/>: squares of range still missing from the best square he can reach (0 when there is a square, or he is in range).</summary>
public sealed record ApproachPreview(string AttackId, Pos At, int Range, bool InRange, int Short, int Budget, IReadOnlyList<MoveTile> Tiles);

/// <summary>A power of the current hero and whether it can be used right now.</summary>
public sealed record PowerState(string AttackId, string? PowerId, string Name, AttackKind Kind, AttackUsage Usage, bool Minor, bool Usable, Refusal WhyNot);

/// <summary>What the current hero may do: the legal actions of the turn.</summary>
public sealed record LegalActions(int Actor, int SpeedLeft, bool CanMove, IReadOnlyList<PowerState> Powers, bool CanSurge, Refusal SurgeWhyNot, bool MasteryReady, bool CanDash = false);

/// <summary>The squares an aura reaches, from one bearer (<paramref name="Radius"/> squares, walls do not stop it), and who on the aura's side stands in it.</summary>
public sealed record AuraZone(int Unit, string Aura, AuraSide Side, int Radius, IReadOnlyList<Pos> Tiles, IReadOnlyList<int> Covered);

/// <summary>Result of a once-per-turn Perception check (Mind vs DC) to see a selected enemy's movement range.</summary>
public sealed record EnemyMoveInspection(int Unit, bool Passed, bool AlreadyChecked, int Roll, int Bonus, int Dc, IReadOnlyList<Pos> Tiles);

/// <summary>Attack-type icon flags derived from a creature's attacks.</summary>
public readonly record struct EnemyAttackIcons(bool Support, bool Magic, bool Melee, bool Ranged);
