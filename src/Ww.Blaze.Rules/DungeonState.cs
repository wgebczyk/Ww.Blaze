using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

public enum DungeonPhase
{
    /// <summary>The party stands in a room and decides: surges, the next room, leaving.</summary>
    Map,
    /// <summary>A fight is on (<see cref="DungeonState.Fight"/>); its commands go through <see cref="DungeonState.ApplyFight"/>.</summary>
    Fight,
    /// <summary>The level is over (<see cref="DungeonState.Result"/>).</summary>
    Over
}

/// <summary>What the player can ask of the party between fights. These records become the protocol's dungeon commands in M3.4.</summary>
public abstract record DungeonCommand;

/// <summary>Walk to a room next to the current one. An uncleared fight room starts the fight; the boss room needs the boss door to be open (<see cref="DungeonConfig.BossDoorAfter"/> cleared rooms).</summary>
public sealed record MoveToRoom(string RoomId) : DungeonCommand;

/// <summary>Spend one surge on a hero: the free surge after a fight first, then the pool. <paramref name="Hero"/> null = the hero with the lowest HP fraction.</summary>
public sealed record SpendSurge(int? Hero = null) : DungeonCommand;

/// <summary>Leave the level from the map: the party keeps half the loot of the cleared rooms (dungeon-runs.md 11.3).</summary>
public sealed record LeaveLevel : DungeonCommand;

public enum DungeonRefusal
{
    None,
    WrongPhase,
    UnknownRoom,
    NotNextDoor,
    BossDoorShut,
    NobodyStanding,
    UnknownHero,
    HeroOut,
    FullHp,
    NoSurge,
    FightRefused,
    /// <summary>The boss is a final boss and the player has not seen the gate warning yet (the session decides; the state itself does not ask).</summary>
    BossWarning
}

/// <summary>A saved moment of a run (plan M3.3): everything that is a choice or a result, nothing that can be derived. The party and the configuration come from the player's choices.</summary>
public sealed record DungeonCheckpoint(long Seed, RngState Rng, string Here, int Pool, int FreeSurges, int[] Hp, int[] Wounds, bool[] Out, string[] Cleared, bool Over, RunFigures Figures, long Version, string[]? Visited = null, int[]? StartWounds = null, decimal BossLoot = 0, string? LastFightRoom = null, decimal Essence = 0, decimal BossEssence = 0, int[]? Xp = null, FightCheckpoint? Fight = null);

/// <summary>The fight in progress at a checkpoint (review E1, mid-fight saves): its seed, the room the party came from (the door it entered by), and the fight's own state.
/// <paramref name="State"/> null: the fight starts again from its seed (a save whose content changed, or one that could not be read back).</summary>
public sealed record FightCheckpoint(long Seed, string? CameFrom, FightState? State);

/// <summary>The counters of <see cref="RunResult"/> that a snapshot keeps.</summary>
public sealed record RunFigures(EndState End, int RoomsCleared, decimal Reward, bool BossReached, int PoolUsed, int FreeUsed, int WindUsed, int Downs, int BossDowns, int WoundsGained, int BossWounds, int HeroesOut, long HpLost);

/// <summary>A fight that is over: the room, the seed it was played from, and the fight itself (events included when they were recorded).</summary>
public sealed record FinishedFight(string RoomId, long Seed, Encounter Fight);

public sealed record DungeonResult(DungeonRefusal Refusal, string? Detail = null)
{
    public bool Ok => Refusal == DungeonRefusal.None;
}

/// <summary>
/// One run through a generated level, stepped (plan M3.2; the player's counterpart of <see cref="DungeonRun.Play"/>, which plays a level in one call with a policy).
/// The party stands in a room of the <see cref="LevelMap"/>. Walking into an uncleared fight room starts an <see cref="Encounter"/>; when the fight ends the
/// state settles it (Wounds, loot, the free surge). Rules: dungeon-runs.md 2, 4, 5 and 11.3. HP is not restored between rooms; Wounds lower max HP; a party in which
/// nobody stands and no surge is left has failed.
/// </summary>
public sealed class DungeonState
{
    private readonly CreatureDefinition[] _party;
    private readonly int[] _wounds, _hp, _maxHp, _startWounds, _heroLevels, _xp;
    private decimal _bossLoot, _essence, _bossEssence;
    private readonly bool[] _out;
    private readonly HashSet<string> _cleared = [];
    private readonly HashSet<string> _visited = [];
    private readonly Dictionary<string, int> _bestiaryKills;
    private readonly Rng _rng;
    private readonly RunResult _res;
    private SurgeBudget? _budget;
    private string? _fightRoom;
    private string? _cameFrom;
    private long _fightSeed;

    private DungeonState(IReadOnlyList<CreatureDefinition> party, DungeonConfig cfg, long seed, LevelMap map, Rng rng, int[]? startWounds, int[]? heroLevels, IReadOnlyDictionary<string, int>? bestiaryKills = null)
    {
        Config = cfg;
        Seed = seed;
        Map = map;
        _rng = rng;
        _bestiaryKills = bestiaryKills is null ? new() : new Dictionary<string, int>(bestiaryKills);
        _party = party.ToArray();
        int n = _party.Length;
        if (heroLevels is not null && heroLevels.Length != n) throw new ArgumentException("The hero levels do not match the party.", nameof(heroLevels));
        int onSchedule = Math.Min((int)Progression.ExpectedLevel(Math.Max(1, cfg.Level)), Progression.MaxHeroLevel);
        _heroLevels = heroLevels?.ToArray() ?? Enumerable.Repeat(onSchedule, n).ToArray();
        _xp = new int[n];
        _wounds = startWounds is null ? new int[n] : (int[])startWounds.Clone();
        _startWounds = (int[])_wounds.Clone();
        _out = new bool[n];
        _hp = new int[n];
        _maxHp = new int[n];
        for (int i = 0; i < n; i++) { _maxHp[i] = MaxHpFor(i); _hp[i] = _maxHp[i]; }
        PoolMax = DungeonRun.PoolSize(cfg, n);
        Pool = PoolMax;
        Here = map.Start.Id;
        _visited.Add(Here);
        _res = new RunResult { Wounds = _wounds };
    }

    /// <summary>A new run: the level is generated from the seed, and the same random stream plays the fights.</summary>
    /// <param name="heroLevels">The heroes' levels, which size their XP; they do not change during the run. Left out: every hero at the level the dungeon expects.</param>
    public static DungeonState Start(IReadOnlyList<CreatureDefinition> party, DungeonConfig cfg, long seed, int[]? startWounds = null, int[]? heroLevels = null, IReadOnlyDictionary<string, int>? bestiaryKills = null)
    {
        var rng = new Rng(seed);
        var map = LevelGenerator.Generate(cfg, party.Count, rng);
        var state = new DungeonState(party, cfg, seed, map, rng, startWounds, heroLevels, bestiaryKills);
        state.Mark();
        return state;
    }

    /// <summary>Picks a run up again from a checkpoint. The party and the configuration are rebuilt from the player's choices (derived stats are never saved); the level is
    /// generated again from the seed, and the random stream continues where the checkpoint left it, so the run goes on exactly as it would have.</summary>
    /// <param name="prepare">Sets the state's switches (<see cref="RecordFightEvents"/>, <see cref="HeroReactions"/>, <see cref="CheckpointFights"/>) before a saved fight is rebuilt with them.</param>
    public static DungeonState Restore(IReadOnlyList<CreatureDefinition> party, DungeonConfig cfg, DungeonCheckpoint snap, int[]? heroLevels = null, Action<DungeonState>? prepare = null, IReadOnlyDictionary<string, int>? bestiaryKills = null)
    {
        if (snap.Hp.Length != party.Count) throw new ArgumentException("The saved party does not match the party.", nameof(snap));
        var map = LevelGenerator.Generate(cfg, party.Count, new Rng(snap.Seed));
        var state = new DungeonState(party, cfg, snap.Seed, map, Rng.FromState(snap.Rng), snap.Wounds, heroLevels, bestiaryKills);
        snap.Xp?.CopyTo(state._xp, 0);
        for (int i = 0; i < state._party.Length; i++)
        {
            state._maxHp[i] = state.MaxHpFor(i);
            state._hp[i] = Math.Min(snap.Hp[i], state._maxHp[i]);
            state._out[i] = snap.Out[i];
        }
        for (int i = 0; i < state._party.Length; i++) state._startWounds[i] = snap.StartWounds?[i] ?? snap.Wounds[i];
        state._bossLoot = snap.BossLoot;
        state._essence = snap.Essence;
        state._bossEssence = snap.BossEssence;
        state._fightRoom = snap.LastFightRoom;
        foreach (var id in snap.Cleared) state._cleared.Add(id);
        foreach (var id in snap.Visited ?? snap.Cleared) state._visited.Add(id);
        state._visited.Add(snap.Here);
        state.Here = snap.Here;
        state.Pool = snap.Pool;
        state.FreeSurges = snap.FreeSurges;
        state.Phase = snap.Over ? DungeonPhase.Over : DungeonPhase.Map;
        prepare?.Invoke(state);
        if (snap.Fight is { } fight && !snap.Over) state.ResumeFight(fight);
        var f = snap.Figures;
        var r = state._res;
        (r.End, r.RoomsCleared, r.Reward, r.BossReached, r.PoolUsed, r.FreeUsed, r.WindUsed, r.Downs, r.BossDowns, r.WoundsGained, r.BossWounds, r.HeroesOut, r.HpLost) =
            (f.End, f.RoomsCleared, f.Reward, f.BossReached, f.PoolUsed, f.FreeUsed, f.WindUsed, f.Downs, f.BossDowns, f.WoundsGained, f.BossWounds, f.HeroesOut, f.HpLost);
        state.Checkpoint = snap;   // versions keep counting from the saved one
        state.Mark();
        return state;
    }

    /// <summary>The fight of a checkpoint taken in the middle of it: rebuilt from its seed and the room, then set to its saved state (or played again from the start when
    /// there is none, or it does not fit the fight the seed builds now).</summary>
    private void ResumeFight(FightCheckpoint saved)
    {
        _fightRoom = Here;
        _cameFrom = saved.CameFrom;
        _fightSeed = saved.Seed;
        Fight = null;
        if (saved.State is { } state)
        {
            try { Fight = Encounter.Restore(saved.Seed, NewFightSetup(), state, RecordFightEvents, HeroReactions); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or IndexOutOfRangeException or ArgumentOutOfRangeException) { Fight = null; }
        }
        if (Fight is null)
        {
            Fight = Encounter.Create(saved.Seed, NewFightSetup());
            Fight.RecordEvents = RecordFightEvents;
            Fight.HeroReactions = HeroReactions;
        }
        LastFight = null;
        Phase = DungeonPhase.Fight;
    }

    /// <summary>The setup of the fight in the room the party stands in: the heroes at their HP when they came in, a fresh surge budget from the pool.</summary>
    private FightSetup NewFightSetup()
    {
        _budget = new SurgeBudget { Left = Pool };
        var heroes = Enumerable.Range(0, _party.Length).Select(i => _party[i] with { HitPoints = _maxHp[i] }).ToArray();
        var room = Map.Room(Here);
        var entry = Map.DoorTowards(Here, _cameFrom ?? Map.Start.Id);
        var layout = room.Look is { } look && Config.Rules.Obstacles ? look.Resolve().Oriented(entry).Layout(heroes.Length, room.Content!.Enemies.Count) : null;
        return new FightSetup(heroes, room.Content!.Enemies, Config.Rules, _hp.ToArray(), _budget, layout, entry, _bestiaryKills);
    }

    /// <summary>Does every room the checkpoint names exist on the map that its seed generates now?</summary>
    public static bool Fits(int partySize, DungeonConfig cfg, DungeonCheckpoint snap)
    {
        var rooms = LevelGenerator.Generate(cfg, partySize, new Rng(snap.Seed)).Rooms.Select(r => r.Id).ToHashSet();
        return new[] { snap.Here, snap.LastFightRoom }.Concat(snap.Cleared).Concat(snap.Visited ?? []).All(id => id is null || rooms.Contains(id));
    }

    /// <summary>The seed the level was generated from.</summary>
    public long Seed { get; }

    /// <summary>The last safe point (architecture 6.3): the start, every command between fights, the end of each fight, the end of the level. With
    /// <see cref="CheckpointFights"/> also the start of a fight and every command in it, so a crash resumes the fight where it was; without, the fight is played
    /// again from its beginning, the same way if the player decides the same.</summary>
    public DungeonCheckpoint Checkpoint { get; private set; } = null!;

    /// <summary>The fight that ended last (its events, when recorded, make the combat log), until the next fight starts.</summary>
    public FinishedFight? LastFight { get; private set; }

    private void Mark() => Checkpoint = Snapshot();

    private DungeonCheckpoint Snapshot() => new(Seed, _rng.State, Here, Pool, FreeSurges, _hp.ToArray(), _wounds.ToArray(), _out.ToArray(), _cleared.Order().ToArray(),
        Phase == DungeonPhase.Over, new RunFigures(_res.End, _res.RoomsCleared, _res.Reward, _res.BossReached, _res.PoolUsed, _res.FreeUsed, _res.WindUsed, _res.Downs,
            _res.BossDowns, _res.WoundsGained, _res.BossWounds, _res.HeroesOut, _res.HpLost), (Checkpoint?.Version ?? 0) + 1, _visited.Order().ToArray(), _startWounds.ToArray(), _bossLoot, _fightRoom, _essence, _bossEssence, _xp.ToArray(),
            CheckpointFights && Phase == DungeonPhase.Fight && Fight is { Failed: false } f ? new FightCheckpoint(_fightSeed, _cameFrom, f.Save()) : null);

    public DungeonConfig Config { get; }
    public LevelMap Map { get; }
    public DungeonPhase Phase { get; private set; } = DungeonPhase.Map;

    /// <summary>The room the party is in (the room being fought for while a fight is on, because the party has stepped through its door).</summary>
    public string Here { get; private set; }

    public int Pool { get; private set; }
    public int PoolMax { get; }

    /// <summary>The free surge of the last fight: one per fight, not banked, lost when the next fight room is entered.</summary>
    public int FreeSurges { get; private set; }

    public int PartySize => _party.Length;
    public int RoomsCleared => _cleared.Count;
    public bool IsCleared(string roomId) => _cleared.Contains(roomId);

    /// <summary>Rooms the party has been in (the start, every room it walked into). The map shows these and the rooms next to them (fog).</summary>
    public bool IsVisited(string roomId) => _visited.Contains(roomId);

    /// <summary>The hero as the party was built (name, class id, level), before Wounds.</summary>
    public CreatureDefinition HeroDefinition(int hero) => _party[hero];
    public bool BossDoorOpen => _cleared.Count >= Config.BossDoorAfter;

    public int Hp(int hero) => _hp[hero];
    public int MaxHp(int hero) => _maxHp[hero];
    public int Wounds(int hero) => _wounds[hero];

    /// <summary>The XP a hero has earned from kills in this level (plan M6.2). It is kept however the level ends; the campaign adds it on Continue.</summary>
    public int Xp(int hero) => _xp[hero];

    /// <summary>The Wounds a hero gained in this level (the result screen's gold rows).</summary>
    public int NewWounds(int hero) => _wounds[hero] - _startWounds[hero];

    /// <summary>The part of <see cref="Loot"/> that the defeated boss paid (0 until it falls).</summary>
    public decimal BossLoot => _bossLoot;

    /// <summary>The room of the fight that was played last (where the party fell, or the boss room); null before the first fight.</summary>
    public LevelRoom? LastFightRoom => _fightRoom is null ? null : Map.Room(_fightRoom);

    /// <summary>What a visit to town costs on top of the cure price (dungeon-runs.md, boss-and-town.md 5).</summary>
    public decimal VisitFee => Money.Of(Config.VisitFeeFactor * Baseline.Cost(Config.Level));
    public bool IsOut(int hero) => _out[hero];
    public bool Standing(int hero) => _hp[hero] > 0;

    /// <summary>The fight in progress (null unless <see cref="Phase"/> is <see cref="DungeonPhase.Fight"/>).</summary>
    public Encounter? Fight { get; private set; }

    /// <summary>The loot of everything defeated so far (before the rule on leaving or failing).</summary>
    public decimal Loot => _res.Reward;

    /// <summary>The essence of everything defeated so far (powers-and-runes.md 5.1: a creature gives its cost divided by 4, a boss five times that; the engine has no elites yet). The same keep rule as the loot applies at the end.</summary>
    public decimal Essence => _essence;

    /// <summary>The part of <see cref="Essence"/> that the defeated boss paid (0 until it falls).</summary>
    public decimal BossEssence => _bossEssence;

    /// <summary>The essence the party keeps at the end, in whole units: all of it for a completed level, half when it left or failed (dungeon-runs.md 11.3).</summary>
    public decimal KeptEssence => Phase != DungeonPhase.Over ? 0 : Math.Round(_res.End == EndState.Completed ? _essence : _essence * 0.5m, MidpointRounding.AwayFromZero);

    /// <summary>What the party would keep if it left now (dungeon-runs.md 11.3: half).</summary>
    public decimal LootAtStake => Loot * 0.5m;

    /// <summary>The run's figures. <c>End</c> is set when <see cref="Phase"/> is <see cref="DungeonPhase.Over"/>.</summary>
    public RunResult Result => _res;

    /// <summary>The loot the party keeps at the end: all of it for a completed level, half when it left or failed (the boss reward only for a boss that fell).</summary>
    public decimal KeptLoot => Phase != DungeonPhase.Over ? 0 : _res.End == EndState.Completed ? _res.Reward : _res.Reward * 0.5m;

    public RulesConfig Rules => Config.Rules;

    /// <summary>The cost to cure the Wounds the party now has.</summary>
    public decimal CureCost => DungeonRun.CureCost(Config, _wounds.Sum());

    private int MaxHpFor(int i) => DungeonRun.MaxHp(Config, _party[i].HitPoints, _wounds[i]);

    private int SurgeAmount(int hero) => Math.Max(1, (int)Math.Ceiling(Config.SurgeFraction * _maxHp[hero]));

    /// <summary>The hero the surge would go to by default: the lowest HP fraction among those who can be healed.</summary>
    public int? LowestHero()
    {
        int worst = -1;
        double frac = double.MaxValue;
        for (int i = 0; i < _party.Length; i++)
        {
            if (_out[i] || _hp[i] >= _maxHp[i]) continue;
            double f = _hp[i] / (double)_maxHp[i];
            if (f < frac) { worst = i; frac = f; }
        }
        return worst < 0 ? null : worst;
    }

    public int SurgesAvailable => FreeSurges + Pool;

    // ---------------------------------------------------------------- commands between fights

    public DungeonResult Apply(DungeonCommand command) => command switch
    {
        MoveToRoom m => Move(m.RoomId),
        SpendSurge s => Spend(s.Hero),
        LeaveLevel => Leave(),
        _ => new DungeonResult(DungeonRefusal.WrongPhase, "unknown command")
    };

    private DungeonResult Move(string roomId)
    {
        if (Phase != DungeonPhase.Map) return new(DungeonRefusal.WrongPhase);
        var target = Map.Rooms.FirstOrDefault(r => r.Id == roomId);
        if (target is null) return new(DungeonRefusal.UnknownRoom);
        if (!Map.Neighbours(Here).Any(r => r.Id == roomId)) return new(DungeonRefusal.NotNextDoor);

        bool needsFight = target.Kind is not (RoomKind.Start or RoomKind.Corridor) && !_cleared.Contains(roomId);   // the start and the corridors are walked through
        if (!needsFight) { Here = roomId; _visited.Add(roomId); Mark(); return new(DungeonRefusal.None); }

        if (target.Kind == RoomKind.Boss && !BossDoorOpen) return new(DungeonRefusal.BossDoorShut, $"{Config.BossDoorAfter - _cleared.Count} more");
        if (!Enumerable.Range(0, _party.Length).Any(Standing)) return new(DungeonRefusal.NobodyStanding);

        _cameFrom = Here;
        Here = roomId;
        _visited.Add(roomId);
        _fightRoom = roomId;
        FreeSurges = 0;
        var setup = NewFightSetup();
        _fightSeed = (long)_rng.NextUInt64();
        LastFight = null;
        Fight = Encounter.Create(_fightSeed, setup);
        Fight.RecordEvents = RecordFightEvents;
        Fight.HeroReactions = HeroReactions;
        Phase = DungeonPhase.Fight;
        if (CheckpointFights) Mark();
        return new(DungeonRefusal.None);
    }

    /// <summary>Set before the first move: whether fights record events (the server's wire needs them; the simulator does not).</summary>
    public bool RecordFightEvents { get; set; }

    /// <summary>Set before the first move: who answers the heroes' reactions (the player, or the bot).</summary>
    public HeroReactionMode HeroReactions { get; set; } = HeroReactionMode.Automatic;

    /// <summary>Set before the first move: checkpoints include the fight in progress, and every command of a fight makes one (the server; the simulator has no use for them).</summary>
    public bool CheckpointFights { get; set; }

    private DungeonResult Spend(int? hero)
    {
        if (Phase != DungeonPhase.Map) return new(DungeonRefusal.WrongPhase);
        int i;
        if (hero is { } h)
        {
            if (h < 0 || h >= _party.Length) return new(DungeonRefusal.UnknownHero);
            i = h;
        }
        else if (LowestHero() is { } low) i = low;
        else return new(DungeonRefusal.FullHp);
        if (_out[i]) return new(DungeonRefusal.HeroOut);
        if (_hp[i] >= _maxHp[i]) return new(DungeonRefusal.FullHp);
        if (FreeSurges > 0) { FreeSurges--; _res.FreeUsed++; }
        else if (Pool > 0) { Pool--; _res.PoolUsed++; }
        else return new(DungeonRefusal.NoSurge);

        _hp[i] = Math.Min(_maxHp[i], _hp[i] + SurgeAmount(i));
        Mark();
        return new(DungeonRefusal.None);
    }

    /// <summary>Surge the weakest heroes until nobody can be healed or no surge is left (the all-in rest before a boss).</summary>
    public void SpendAll()
    {
        while (LowestHero() is not null && SurgesAvailable > 0) if (!Spend(null).Ok) break;
    }

    /// <summary>The party cannot go on (nobody stands) and gives up: the level fails.</summary>
    public void Abandon()
    {
        if (Phase == DungeonPhase.Map) End(EndState.Exhausted);
    }

    private DungeonResult Leave()
    {
        if (Phase != DungeonPhase.Map) return new(DungeonRefusal.WrongPhase);
        End(EndState.Left);
        return new(DungeonRefusal.None);
    }

    // ---------------------------------------------------------------- the fight

    /// <summary>A command of the fight in progress. When it ends the fight, the state settles it (Wounds, loot, the free surge, the end of the level).</summary>
    public CommandResult ApplyFight(Command command)
    {
        if (Phase != DungeonPhase.Fight || Fight is null) return new CommandResult(Refusal.FightOver, []);
        if (Fight.IsOver) { Settle(); return new CommandResult(Refusal.None, []); }   // decided by the monsters' opening turns, before any hero command: settle it now, the command has nothing to do
        var result = Fight.Apply(command);
        if (result.Ok && Fight.IsOver) Settle();
        else if (result.Ok && CheckpointFights) Mark();
        return result;
    }

    /// <summary>What the fall of a monster in the current (or just finished) fight is worth, and each hero's part of it; null for a hero or a monster still standing.</summary>
    public (int Worth, (int Hero, int Xp)[] Shares)? KillXp(Encounter fight, int unit)
    {
        if (unit < _party.Length || unit >= fight.Combatants.Count || fight.Combatants[unit].HeroesAliveAtDeath is not { Length: > 0 } sharers) return null;
        double weight = Map.Room(_fightRoom!).Kind == RoomKind.Boss && unit == _party.Length ? Progression.BossWeight : 1;   // the boss room lists its boss first
        return ((int)Math.Round(Progression.CreatureXp(Config.Level, weight)), [.. sharers.Select(h => (h, Progression.KillShare(Config.Level, weight, sharers.Length, _heroLevels[h])))]);
    }

    /// <summary>The hero's level in this run (it does not change during one).</summary>
    public int HeroLevel(int hero) => _heroLevels[hero];

    /// <summary>Total monster kills per bestiary key (campaign history plus monsters slain so far in this run).</summary>
    public IReadOnlyDictionary<string, int> BestiaryKills => _bestiaryKills;

    private void Settle()
    {
        var fight = Fight!;
        bool boss = Map.Room(_fightRoom!).Kind == RoomKind.Boss;
        var combatants = fight.Combatants;

        Pool = _budget!.Left;
        _res.PoolUsed += _budget.Used;
        _res.WindUsed += _budget.Used;
        for (int i = 0; i < _party.Length; i++)
        {
            int after = combatants[i].Hp;
            _res.HpLost += _hp[i] - after;
            if (_hp[i] > 0 && (after == 0 || combatants[i].DownedInFight))
            {
                _res.Downs++;
                if (boss) _res.BossDowns++;
                if (Config.WoundsEnabled)
                {
                    if (_wounds[i] >= Config.WoundCap) { if (Config.OutAtCap) _out[i] = true; }
                    else
                    {
                        _wounds[i]++;
                        _res.WoundsGained++;
                        if (boss) _res.BossWounds++;
                        _maxHp[i] = MaxHpFor(i);
                    }
                }
            }
            _hp[i] = Math.Min(after, _maxHp[i]);
        }

        // every fallen monster, in a lost fight too; the boss room lists its boss first
        for (int i = _party.Length; i < combatants.Count; i++)
        {
            if (!combatants[i].Alive) Bestiary.AddKill(_bestiaryKills, combatants[i].Def);
            foreach (var (hero, xp) in KillXp(fight, i)?.Shares ?? [])
                _xp[hero] += xp;
        }

        var room = Map.Room(_fightRoom!);
        LastFight = new FinishedFight(room.Id, _fightSeed, fight);
        bool won = fight.FightOutcome == Outcome.HeroesWin;
        Fight = null;
        _budget = null;
        if (!won)
        {
            End(boss ? EndState.WipedAtBoss : EndState.WipedInRoom);
            return;
        }

        if (boss)
        {
            _res.BossReached = true;
            _bossLoot = Money.Of(room.Content!.Cost * (Config.FinalBoss ? Config.FinalBossRewardFactor : Config.BossRewardFactor) * Config.PayFactor);
            _res.Reward += _bossLoot;
            _bossEssence = Money.Of(Runes.EssenceFor(room.Content.Cost, boss: true) * Config.PayFactor);
            _essence += _bossEssence;
            End(EndState.Completed);
            return;
        }

        _cleared.Add(room.Id);
        _res.RoomsCleared = _cleared.Count;
        _res.Reward += Money.Of(room.Content!.Cost * Config.PayFactor);
        _essence += Money.Of(Runes.EssenceFor(room.Content.Cost) * Config.PayFactor);
        FreeSurges = Config.FreeSurgesPerFight;
        Phase = DungeonPhase.Map;
        Mark();
        if (NobodyCanFight()) End(EndState.Exhausted);
    }

    /// <summary>Nobody stands and no surge is left to bring anyone back (dungeon-runs.md 4).</summary>
    private bool NobodyCanFight() =>
        !Enumerable.Range(0, _party.Length).Any(Standing) &&
        (SurgesAvailable == 0 || !Enumerable.Range(0, _party.Length).Any(i => !_out[i]));

    private void End(EndState end)
    {
        Phase = DungeonPhase.Over;
        _res.End = end;
        _res.HeroesOut = _out.Count(o => o);
        _res.BossReached |= end is EndState.WipedAtBoss;
        Fight = null;
        Mark();
    }

    /// <summary>HP fraction of the party now (used by the boss warning in M3.6).</summary>
    public double HpFraction => _hp.Sum() / (double)_maxHp.Sum();
}
