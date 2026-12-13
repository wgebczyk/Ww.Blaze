using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Core;

/// <summary>A creature as the client mirrors it. Everything here is kept current from events; what an event does not carry (defenses, speed) stays as the last snapshot gave it.</summary>
public sealed class UnitState
{
    public int Id { get; init; }
    public bool IsHero { get; init; }
    public string DefinitionId { get; init; } = "";
    public string Name { get; init; } = "";
    public int Level { get; init; }
    /// <summary>A hero's class and race ids ("duelist", "dwarf"); empty for a monster, and the race for a hero without one.</summary>
    public string ClassId { get; init; } = "";
    public string RaceId { get; init; } = "";
    public bool Known { get; init; }
    public AttackIconsDto? AttackIcons { get; set; }
    public Square Pos { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; init; }
    public bool Alive { get; set; }

    /// <summary>The hero's reaction for the round is spent (set by a taken reaction, cleared when their next turn starts).</summary>
    public bool ReactionSpent { get; set; }
    public bool Bloodied => Alive && Hp * 2 <= MaxHp;
    public int Speed { get; init; }
    /// <summary>Attacks per turn (a boss makes 2); the turn order bar draws that many tokens.</summary>
    public int Actions { get; init; } = 1;
    public DefensesDto Defenses { get; init; } = new(0, 0, 0, 0);
    public IReadOnlyList<string> Passives { get; init; } = [];
    /// <summary>The creature's attacks and powers as the server describes them (for its card); empty from an older server.</summary>
    public IReadOnlyList<UnitAttackDto> Attacks { get; init; } = [];
    public List<string> Statuses { get; } = [];
    public List<(string Kind, int Value)> Ongoing { get; } = [];
    public List<UnitBuffDto> Buffs { get; } = [];

    public static UnitState From(UnitDto u)
    {
        var s = new UnitState
        {
            Id = u.Id, IsHero = u.IsHero, DefinitionId = u.DefinitionId, Name = u.Name, Level = u.Level, ClassId = u.ClassId, RaceId = u.RaceId, Known = u.Known, AttackIcons = u.AttackIcons, Pos = u.Pos, Hp = u.Hp, MaxHp = u.MaxHp, Alive = u.Alive,
            Speed = u.Speed, Actions = u.Actions, Defenses = u.Defenses, Passives = u.Passives, ReactionSpent = u.ReactionSpent, Attacks = u.Attacks ?? []
        };
        s.Statuses.AddRange(u.Statuses.Select(x => x.Status));
        s.Ongoing.AddRange(u.Ongoing.Select(o => (o.Kind, o.Value)));
        s.Buffs.AddRange(u.Buffs);
        return s;
    }
}

/// <summary>
/// The fight as the client knows it: set whole by a snapshot, then moved on one event at a time by the <see cref="EventPlayer"/>, so the screen can show it at
/// the pace of its animation. It holds no rules: what a hero may do now is asked of the server (legal actions and previews).
/// <see cref="Turn"/> is the server's account of the turn from the snapshot only; it is cleared by events, so ask for legal actions instead.
/// </summary>
public sealed class CombatState
{
    public MapDto Map { get; private set; } = null!;
    public string Entry { get; private set; } = "west";
    public int Round { get; private set; }
    public IReadOnlyList<int> Initiative { get; private set; } = [];
    private readonly Dictionary<int, UnitState> _units = new();
    public IReadOnlyCollection<UnitState> Units => _units.Values;
    public UnitState Unit(int id) => _units[id];

    /// <summary>The hero who waits for a command (null during a monster's turn or when over).</summary>
    public int? Actor { get; private set; }

    /// <summary>Whose turn it is, hero or creature (for the turn order bar); null before the round's first turn.</summary>
    public int? TurnOwner { get; private set; }
    public TurnDto? Turn { get; private set; }
    public ReactionPromptDto? Pending { get; private set; }
    public int? SurgesLeft { get; private set; }
    public string? Outcome { get; private set; }
    public IReadOnlyList<AuraZoneDto> Auras { get; private set; } = [];

    /// <summary>Counts every hero turn that starts (and the snapshot itself): a client that has acted knows a new decision is due when it changes.</summary>
    public int TurnToken { get; private set; }

    public bool IsOver => Outcome is not null;

    public static CombatState From(CombatSnapshot s)
    {
        var c = new CombatState
        {
            Map = s.Map, Entry = s.Entry, Round = s.Round, Initiative = s.Initiative, Actor = s.Actor, Turn = s.Turn, Pending = s.Pending, SurgesLeft = s.SurgesLeft,
            Outcome = s.Outcome, Auras = s.Auras, TurnOwner = s.TurnOwner, TurnToken = 1
        };
        foreach (var u in s.Units) c._units[u.Id] = UnitState.From(u);
        return c;
    }

    /// <summary>Moves the state on by one event.</summary>
    public void Apply(EventMessage e)
    {
        switch (e)
        {
            case RoundStartedEvent x: Round = x.Round; TurnOwner = null; break;
            case TurnStartedEvent x:
                _units[x.Unit].ReactionSpent = false;
                TurnOwner = x.Unit;
                Actor = _units[x.Unit].IsHero ? x.Unit : null;
                Turn = null;
                if (Actor is not null) TurnToken++;
                break;
            case TurnSkippedEvent x: if (Actor == x.Unit) Actor = null; break;
            case TurnEndedEvent x: if (Actor == x.Unit) Actor = null; Turn = null; break;
            case UnitMovedEvent x: if (x.Path.Count > 0) _units[x.Unit].Pos = x.Path[^1]; break;
            case DamageDealtEvent x: _units[x.Target].Hp = x.HpAfter; break;
            case HealedEvent x: _units[x.Unit].Hp = x.HpAfter; break;
            case SurgeUsedEvent x: SurgesLeft = x.PoolLeft; break;
            case UnitDownedEvent x:
                var d = _units[x.Unit];
                d.Alive = false; d.Hp = 0;
                d.Statuses.Clear(); d.Ongoing.Clear(); d.Buffs.Clear();      // a downed creature carries nothing (the server's snapshot lists none)
                break;
            case StatusAppliedEvent x: _units[x.Unit].Statuses.Add(x.Status); break;
            case StatusEndedEvent x: _units[x.Unit].Statuses.Remove(x.Status); break;
            case OngoingAppliedEvent x: _units[x.Unit].Ongoing.Add((x.Kind, x.Value)); break;
            case OngoingEndedEvent x: _units[x.Unit].Ongoing.RemoveAll(o => o.Kind == x.Kind); break;
            case BuffAppliedEvent x: _units[x.Unit].Buffs.Add(new UnitBuffDto(x.Kind, x.Value, x.Turns, x.Source)); break;
            case ReactionOfferedEvent x: Pending = x.Prompt; break;
            case ReactionAnsweredEvent x: Pending = null; if (x.Taken && _units.TryGetValue(x.Reactor, out var reactor)) reactor.ReactionSpent = true; break;
            case FightEndedEvent x: TurnOwner = null; Outcome = x.Outcome; Actor = null; Turn = null; Pending = null; break;
            // FightStarted (the snapshot carries the same), PowerUsed, AttackRolled and Triggered change nothing the mirror keeps: they are for the animation and the log.
        }
    }
}
