using Ww.Blaze.Content;
using P = Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// The only place that knows both sides: engine types in, wire records out (and the other way for commands). The wire uses strings for every enum, so a client
/// in another language needs no C# tables. Sequence numbers are the caller's (the session actor's counter).
/// </summary>
public static class Wire
{
    private static P.Square Sq(R.Pos p) => new(p.X, p.Y);
    private static R.Pos Pos(P.Square s) => new(s.X, s.Y);
    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
    private static IReadOnlyList<P.PartDto> Parts(IReadOnlyList<R.Part> parts) => parts.Select(p => new P.PartDto(p.Source, p.Value)).ToArray();

    public static string EntryName(R.DoorSide side) => side.ToString().ToLowerInvariant();
    public static R.DoorSide ParseEntry(string? name) => name is null ? R.DoorSide.West : Enum.Parse<R.DoorSide>(name, ignoreCase: true);

    // ------------------------------------------------------------------ client -> engine

    /// <summary>The engine command a client message asks for, or null when the message is not a combat command (a query, hello ...).</summary>
    public static R.Command? ToEngine(P.ClientMessage m) => m switch
    {
        P.MoveCmd c => new R.MoveCommand(c.Path.Select(Pos).ToArray(), c.ShiftForPower, c.Dash),
        P.UsePowerCmd c => new R.UsePowerCommand(c.AttackId, c.Target, c.Origin is { } o ? Pos(o) : null, c.Mastery),
        P.UseSurgeCmd c => new R.UseSurgeCommand(c.Revive),
        P.EndTurnCmd => new R.EndTurnCommand(),
        P.ReactCmd c => new R.ReactCommand(c.Reactor, c.ReactionId),
        P.DeclineCmd => new R.DeclineCommand(),
        _ => null
    };

    /// <summary>The dungeon command a client message asks for, or null (the boss room, surges for several heroes and the rest are handled by the session).</summary>
    public static R.DungeonCommand? ToDungeon(P.ClientMessage m) => m switch
    {
        P.MoveToRoomCmd c => new R.MoveToRoom(c.RoomId),
        P.LeaveLevelCmd => new R.LeaveLevel(),
        _ => null
    };

    public static P.CommandResult Result(long seq, long replyTo, R.CommandResult r) =>
        new(seq, replyTo, r.Ok, r.Ok ? null : r.Refusal.ToString(), r.Detail);

    // ------------------------------------------------------------------ engine -> events

    public static P.ReactionPromptDto Prompt(R.ReactionPrompt p) => new(p.Id, p.Reactor, p.ReactionId, p.Trigger, p.Attacker, p.Target, p.AttackId, p.D20);

    /// <summary>One engine event as a wire event with the next sequence number.</summary>
    public static P.EventMessage Event(R.GameEvent e, long seq) => e switch
    {
        R.FightStarted x => new P.FightStartedEvent(seq, x.Units.Select(u => new P.UnitStartDto(u.Unit, u.IsHero, u.DefinitionId, u.Name, Sq(u.Pos), u.Hp, u.MaxHp)).ToArray(), x.InitiativeOrder, x.MapSize),
        R.RoundStarted x => new P.RoundStartedEvent(seq, x.Round),
        R.TurnStarted x => new P.TurnStartedEvent(seq, x.Unit, x.Round),
        R.TurnSkipped x => new P.TurnSkippedEvent(seq, x.Unit, x.Reason),
        R.TurnEnded x => new P.TurnEndedEvent(seq, x.Unit),
        R.PerceptionChecked x => new P.PerceptionCheckedEvent(seq, x.Unit, x.Target, x.Kind, x.Passed, x.Roll, x.Bonus, x.Dc),
        R.UnitMoved x => new P.UnitMovedEvent(seq, x.Unit, x.Path.Select(Sq).ToArray(), x.Cost, x.Kind),
        R.PowerUsed x => new P.PowerUsedEvent(seq, x.Unit, x.AttackId, x.PowerId, x.Targets, x.Origin is { } o ? Sq(o) : null, x.Mastery, x.Action),
        R.AttackRolled x => new P.AttackRolledEvent(seq, x.Unit, x.Target, x.AttackId, x.D20, x.AttackBonus, Parts(x.BonusParts), x.DefenseKind, x.Defense, Parts(x.DefenseParts), x.Hit, x.Crit, x.Note),
        R.DamageDealt x => new P.DamageDealtEvent(seq, x.Source, x.Target, x.Cause, Parts(x.Parts), x.Resisted, x.Total, x.HpAfter),
        R.Healed x => new P.HealedEvent(seq, x.Unit, x.Amount, x.Cause, x.HpAfter),
        R.SurgeUsed x => new P.SurgeUsedEvent(seq, x.Unit, x.Target, x.Amount, x.PoolLeft, x.Action),
        R.UnitDowned x => new P.UnitDownedEvent(seq, x.Unit, x.By),
        R.StatusApplied x => new P.StatusAppliedEvent(seq, x.Unit, x.Status, x.Source, x.Brief),
        R.StatusEnded x => new P.StatusEndedEvent(seq, x.Unit, x.Status, x.Roll),
        R.OngoingApplied x => new P.OngoingAppliedEvent(seq, x.Unit, x.Kind, x.Value, x.Source),
        R.OngoingEnded x => new P.OngoingEndedEvent(seq, x.Unit, x.Kind, x.Roll),
        R.BuffApplied x => new P.BuffAppliedEvent(seq, x.Unit, x.Kind, x.Value, x.Turns, x.Source),
        R.Triggered x => new P.TriggeredEvent(seq, x.Unit, x.Id, x.Detail),
        R.ReactionOffered x => new P.ReactionOfferedEvent(seq, Prompt(x.Prompt)),
        R.ReactionAnswered x => new P.ReactionAnsweredEvent(seq, x.Reactor, x.ReactionId, x.Taken),
        R.FightEnded x => new P.FightEndedEvent(seq, x.Outcome.ToString(), x.Rounds),
        _ => throw new NotSupportedException("No wire event for " + e.GetType().Name)
    };

    // ------------------------------------------------------------------ engine -> snapshot and replies

    public static P.MapDto Map(R.BattleMap map)
    {
        var rows = new string[map.Size];
        for (int y = 0; y < map.Size; y++)
            rows[y] = new string(Enumerable.Range(0, map.Size).Select(x => map.TileAt(x, y) switch { R.Tile.Wall => '#', R.Tile.Rubble => 'r', _ => '.' }).ToArray());
        return new P.MapDto(map.Size, rows, map.LayoutId, map.Doors.Select(d => new P.DoorDto(EntryName(d.Side), d.Offset, R.Door.Width)).ToArray());
    }

    public static P.UnitDto Unit(R.Combatant c, bool known = false, P.AttackIconsDto? attackIcons = null) => new(c.Index, c.IsHero, c.Def.Id, c.Def.Name, c.Def.Level, Sq(c.Pos), c.Hp, c.MaxHp, c.Alive, c.Bloodied, c.Speed,
        new P.DefensesDto(c.Def.Defenses.ArmorClass, c.Def.Defenses.Fortitude, c.Def.Defenses.Reflex, c.Def.Defenses.Will),
        c.Def.Passives ?? [],
        c.StatusList().Select(s => new P.UnitStatusDto(s.Status.ToString(), s.Source, s.Brief)).ToArray(),
        c.OngoingList().Select(o => new P.UnitOngoingDto(o.Kind, o.Value, o.Source)).ToArray(),
        c.BuffList().Select(b => new P.UnitBuffDto(b.Kind.ToString(), b.Value, b.Turns, b.Source)).ToArray(),
        c.CounterArmed, c.ReactionSpent, c.Def.Actions,
        c.Def.Attacks.Select(a =>
        {
            var info = CatalogBuilder.Attack(a);
            return new P.UnitAttackDto(a.Id, a.PowerId, a.Name, a.Kind.ToString(), a.Usage.ToString(), a.IsBasic, a.MinorAction, a.AttackHit.Defense.ToString(), a.AttackHit.AttackModifier,
                a.Results.Where(r => r.Kind == Ww.Blaze.Content.ResultKind.Damage).Select(r => r.Value).FirstOrDefault(), a.Range, a.AreaRadius, info.Description);
        }).ToArray(), c.Def.ClassId ?? "", c.Def.RaceId ?? "", known, attackIcons);

    // ------------------------------------------------------------------ the dungeon

    /// <summary>
    /// The dungeon snapshot. Fog by omission (architecture 7): a room is sent only if the party has been in it or it is next to one it has been in, and then without its kind unless it is visited;
    /// a link is sent only if both its rooms are shown and one of them is visited. Nothing about the monsters of a room leaves the server.
    /// </summary>
    /// <summary>The look of a room the party has seen, turned to the side the party comes in by (null for a room with a random layout).</summary>
    private static P.RoomLookDto? Look(R.LevelMap map, R.LevelRoom room)
    {
        if (room.Look is not { } reference) return null;
        var look = reference.Resolve();
        return new P.RoomLookDto(reference.Theme, reference.Look, look.Name, look.Oriented(map.EntryOf(room.Id)).Rows,
            look.Legend.ToDictionary(e => e.Key.ToString(), e => Lower(e.Value.Tile.ToString())));
    }

    public static P.DungeonSnapshot Dungeon(R.DungeonState d, long seq, long replyTo)
    {
        var map = d.Map;
        var shown = new HashSet<string>(map.Rooms.Where(r => d.IsVisited(r.Id)).Select(r => r.Id));
        foreach (var id in shown.ToArray())
            foreach (var n in map.Neighbours(id)) shown.Add(n.Id);

        var next = d.Phase == R.DungeonPhase.Map ? map.Neighbours(d.Here).Select(r => r.Id).ToHashSet() : [];
        var rooms = map.Rooms.Where(r => shown.Contains(r.Id)).Select(r =>
        {
            bool visited = d.IsVisited(r.Id);
            return new P.MapRoomDto(r.Id, r.Col, r.Row, visited ? Lower(r.Kind.ToString()) : null, visited ? "visited" : "seen", d.IsCleared(r.Id), r.Id == d.Here && d.Phase != R.DungeonPhase.Over,
                next.Contains(r.Id) && (r.Kind != R.RoomKind.Boss || d.BossDoorOpen), visited ? Look(map, r) : null);
        }).ToArray();
        var links = map.Links.Where(l => shown.Contains(l.A) && shown.Contains(l.B) && (d.IsVisited(l.A) || d.IsVisited(l.B))).Select(l => new P.MapLinkDto(l.A, l.B)).ToArray();

        var heroes = Enumerable.Range(0, d.PartySize).Select(i => new P.HeroStateDto(i, d.HeroDefinition(i).Id, d.HeroDefinition(i).Name, d.Hp(i), d.MaxHp(i), d.Wounds(i), d.IsOut(i), d.NewWounds(i),
            d.HeroDefinition(i).Level, d.HeroDefinition(i).ClassId ?? "", d.HeroDefinition(i).RaceId ?? "")).ToArray();
        var res = d.Result;
        var floorOf = ContentIds.DungeonOfLevel(d.Config.Level);
        var result = d.Phase == R.DungeonPhase.Over
            ? ResultOf(d)
            : null;
        return new P.DungeonSnapshot(seq, replyTo, result is null ? P.WirePhases.Map : P.WirePhases.Result, d.Config.Level, d.Config.FinalBoss, new P.DungeonMapDto(R.LevelMap.Columns, R.LevelMap.Rows, rooms, links), d.Here,
            d.Pool, d.PoolMax, d.FreeSurges, (double)d.Loot, (double)d.LootAtStake, d.RoomsCleared, d.Config.BossDoorAfter, d.BossDoorOpen, heroes, result, (double)d.Essence,
            LevelXp(d.Config.Level, Enumerable.Range(0, d.PartySize).Select(i => (d.HeroDefinition(i).Name, d.HeroLevel(i))).ToArray()),
            ContentNames.Dungeons[floorOf.Id].Name, d.Config.Level - floorOf.FirstLevel + 1, floorOf.LastLevel - floorOf.FirstLevel + 1);
    }

    // ------------------------------------------------------------------ XP rates (M6.7)

    private static string RateWord(R.XpRate rate) => rate switch { R.XpRate.TooStrong => "strong", R.XpRate.TooWeak => "weak", _ => "full" };

    private static int Percent(int heroLevel, int dungeonLevel) => R.Progression.Rate(heroLevel, dungeonLevel) == R.XpRate.Full ? 100 : (int)Math.Round(100 * R.Progression.GapModifier(heroLevel, dungeonLevel));

    private static P.LevelXpDto LevelXp(int dungeonLevel, IReadOnlyList<(string Name, int Level)> heroes) => new(dungeonLevel, (int)Math.Round(R.Progression.ExpectedLevel(dungeonLevel)),
        // a hero at the top level earns no XP, so their rate is no warning (M7.7)
        heroes.Select((h, i) => (h, i)).Where(x => x.h.Level < R.Progression.MaxHeroLevel && R.Progression.Rate(x.h.Level, dungeonLevel) != R.XpRate.Full)
            .Select(x => new P.XpCutDto(x.i, x.h.Name, x.h.Level, RateWord(R.Progression.Rate(x.h.Level, dungeonLevel)), Percent(x.h.Level, dungeonLevel))).ToArray());

    /// <summary>The result screen's XP rows (M6.8): what a level that ended gives each hero, with the rate of the level they went in at.</summary>
    public static P.HeroGainDto[] Gains(IReadOnlyList<R.XpAward> awards, int dungeonLevel) => awards.Select((a, i) =>
        new P.HeroGainDto(i, a.Kills, a.Bonus, a.FromLevel, a.After.Level, a.After.Xp, a.After.Level >= R.Progression.MaxHeroLevel ? 0 : R.Progression.XpToNext(a.After.Level),
            RateWord(R.Progression.Rate(a.FromLevel, dungeonLevel)), Percent(a.FromLevel, dungeonLevel))).ToArray();

    /// <summary>The XP of a fallen monster, to follow its event; null when the unit is not a monster that fell in this run's fight.</summary>
    public static P.XpSharedEvent? XpShared(R.DungeonState d, R.Encounter fight, int unit, long seq) =>
        d.KillXp(fight, unit) is not { } kill ? null : new P.XpSharedEvent(seq, unit, kill.Worth,
            kill.Shares.Select(x => new P.XpShareDto(x.Hero, x.Xp, RateWord(R.Progression.Rate(d.HeroLevel(x.Hero), d.Config.Level)), Percent(d.HeroLevel(x.Hero), d.Config.Level))).ToArray());

    // ------------------------------------------------------------------ the world map (M4.2)

    /// <summary>The world map for a campaign: the dungeons with their state, the party's Wounds, and what the next level and a town visit cost.</summary>
    public static P.WorldSnapshot World(R.CampaignState c, PartySpec party, long seq, long replyTo)
    {
        int next = c.Finished ? R.CampaignState.LastLevel : c.NextLevel;
        var spec = new LevelSpec(next, FinalBoss: ContentIds.HasFinalBoss(next), Prologue: !c.Finished && next <= R.Prologue.LastLevel);
        var loadouts = Armory.Ensure(c, party).Loadouts!;
        var (heroes, cfg) = DungeonSaves.Build(party, spec, loadouts);
        var dungeons = ContentIds.Dungeons.Where(d => d.Id != "undercroft").Select(d =>   // the prologue is played before the world map exists (M5.4)
        {
            int levels = d.LastLevel - d.FirstLevel + 1;
            int cleared = Math.Clamp(c.HighestCleared - d.FirstLevel + 1, 0, levels);
            string state = cleared == levels ? "done" : !c.Finished && c.NextLevel >= d.FirstLevel && c.NextLevel <= d.LastLevel ? "current" : c.DungeonOpen(d.Id) ? "open" : "locked";
            var (name, flavour) = ContentNames.Dungeons[d.Id];
            return new P.WorldDungeonDto(d.Id, name, flavour, d.FirstLevel, d.LastLevel, state, cleared,
                (int)Math.Round(R.Progression.ExpectedLevel(d.FirstLevel)), (int)Math.Round(R.Progression.ExpectedLevel(d.LastLevel)));
        }).ToArray();
        var wounds = heroes.Select((h, i) => new P.HeroWoundsDto(i, h.Id, h.Name, c.Wounds[i], R.DungeonRun.MaxHp(cfg, h.HitPoints, c.Wounds[i]), Armory.ClassOf(party, i), loadouts[i].Level, Armory.RaceIdOf(party, i))).ToArray();
        return new P.WorldSnapshot(seq, replyTo, c.HighestCleared, c.Finished ? 0 : c.NextLevel, c.Finished, (double)c.Loot, (double)c.Essence, dungeons, wounds, cfg.Rooms, cfg.BossDoorAfter,
            R.DungeonRun.PoolSize(cfg, heroes.Length), (double)R.CampaignMachine.VisitFee(next), (double)R.DungeonRun.CureCost(cfg, c.TotalWounds), !c.Finished && cfg.FinalBoss, (int)c.Unlocked,
            c.IsReplay(R.Prologue.LastLevel + 1) ? R.Prologue.LastLevel + 1 : 0,
            Enumerable.Range(1, R.CampaignState.LastLevel).Where(c.CanEnter).Select(l => LevelXp(l, heroes.Select((h, i) => (h.Name, loadouts[i].Level)).ToArray())).ToArray());
    }

    /// <summary>The town for a campaign in the town or one of its screens. The cure price and the visit fee are those of the level the party is at.</summary>
    public static P.TownSnapshot Town(R.CampaignState c, PartySpec party, decimal feePaid, long seq, long replyTo)
    {
        int next = c.Finished ? R.CampaignState.LastLevel : c.NextLevel;
        var (heroes, cfg) = DungeonSaves.Build(party, new LevelSpec(next, FinalBoss: ContentIds.HasFinalBoss(next)), Armory.Ensure(c, party).Loadouts);
        decimal price = R.CampaignMachine.CureFee(next, cfg.WoundCureFactor);
        var rows = heroes.Select((h, i) => new P.TownHeroDto(i, h.Id, h.Name, c.Wounds[i], R.DungeonRun.MaxHp(cfg, h.HitPoints, c.Wounds[i]), h.HitPoints, (double)(price * c.Wounds[i]), Armory.ClassOf(party, i), h.Level, Armory.RaceIdOf(party, i))).ToArray();
        string screen = c.Mode switch { R.GameMode.Temple => P.WireScreens.Temple, R.GameMode.PartyHall => P.WireScreens.PartyHall, R.GameMode.Forge => P.WireScreens.Forge, R.GameMode.Stash => P.WireScreens.Stash, _ => P.WireScreens.Town };
        // the quest on offer: the prologue level the party stands at (2 to 4), while its places are locked
        P.TownQuestDto? quest = null;
        if (R.CampaignState.IsQuestLevel(next) && c.Unlocked != R.TownFacility.All)
        {
            var spec = R.Prologue.Of(next);
            int done = System.Numerics.BitOperations.PopCount((uint)c.Unlocked);
            quest = new P.TownQuestDto(next, spec.PartySize, spec.Rooms, spec.BossActions, next < R.Prologue.LastLevel - 1, done);
        }
        return new P.TownSnapshot(seq, replyTo, screen, (double)c.Loot, (double)c.Essence, (double)R.CampaignMachine.VisitFee(next, cfg.VisitFeeFactor), (double)feePaid, (double)price, next, rows, c.TotalWounds, (double)(price * c.TotalWounds),
            cfg.WoundCap, (int)Math.Round(cfg.WoundPenalty * 100), (double)R.CampaignMachine.RespecFee(next), (int)c.Unlocked, !c.QuestsOpen, quest);
    }

    /// <summary>The gate warning's facts (M3.6), from the boss the party is about to meet. Names come from the content's name table.</summary>
    public static P.BossWarningReply BossWarning(R.DungeonState d, long seq, long replyTo)
    {
        var boss = d.Map.Boss.Content!.Enemies[0];
        int level = d.Config.Level;
        string dungeonId = ContentIds.DungeonOfLevel(level).Id;
        string bossId = ContentIds.HasFinalBoss(level) ? ContentIds.BossId(level, final: true) : ContentIds.BossId(level);
        string bossName = ContentNames.Bosses.TryGetValue(bossId, out var b) ? b.Name : "The final boss";
        return new P.BossWarningReply(seq, replyTo, ContentNames.Dungeons[dungeonId].Name, bossName, boss.Actions, boss.ImmuneStunned, boss.ImmuneDominated, boss.Attacks.Count > 1, d.Config.FinalBossRewardFactor);
    }

    private static P.LevelResultDto ResultOf(R.DungeonState d)
    {
        var res = d.Result;
        int level = d.Config.Level;
        var dungeon = ContentIds.DungeonOfLevel(level);
        return new P.LevelResultDto(res.End.ToString(), (double)d.Loot, (double)d.KeptLoot, res.RoomsCleared, res.WoundsGained, res.Downs, (double)d.CureCost,
            (double)(d.Loot - d.BossLoot), (double)d.BossLoot, d.Config.FinalBoss ? d.Config.FinalBossRewardFactor : d.Config.BossRewardFactor, (double)d.VisitFee, d.Config.WoundCap,
            ContentNames.Dungeons[dungeon.Id].Name, level - dungeon.FirstLevel + 1, dungeon.LastLevel - dungeon.FirstLevel + 1,
            d.LastFightRoom is { } room ? Lower(room.Kind.ToString()) : null, d.Config.FinalBoss, level < 30, Enumerable.Range(0, d.PartySize).Sum(d.Wounds), (double)d.Essence, (double)d.KeptEssence, (double)d.BossEssence, d.Config.PayFactor < 1);
    }

    public static P.AuraZoneDto Zone(R.AuraZone z) => new(z.Unit, z.Aura, z.Side.ToString(), z.Radius, z.Tiles.Select(Sq).ToArray(), z.Covered);

    /// <summary>The full combat state. A reconnect gets this and then the events that follow; the pending reaction is part of it.</summary>
    public static P.CombatSnapshot Snapshot(R.Encounter e, long seq, long replyTo = 0)
    {
        var turn = e.TurnInfo;
        return new P.CombatSnapshot(seq, replyTo, Map(e.Map), EntryName(e.Entry), e.Round, e.Combatants.Select(c =>
        {
            bool known = !c.IsHero && e.IsEnemyKnown(c.Def);
            var icons = !c.IsHero && (known || e.IsEnemyAttacksRevealed(c.Index)) ? AttackIcons(R.Encounter.AttackIconsOf(c.Def)) : null;
            return Unit(c, known, icons);
        }).ToArray(), e.InitiativeOrder,
            e.CurrentActor?.Index, turn is null ? null : new P.TurnDto(turn.Actor, turn.SpeedLeft, turn.StandardUsed, turn.MinorUsed, turn.Moved, turn.SurgeAvailable),
            e.PendingReaction is { } p ? Prompt(p) : null, e.Surges?.Left, e.FightOutcome?.ToString(), e.GetAuraZones().Select(Zone).ToArray(), e.TurnOwner);
    }

    public static P.MovePreviewReply MovePreview(R.MovePreview m, long seq, long replyTo) =>
        new(seq, replyTo, m.Actor, m.Budget, m.Tiles.Select(t => new P.MoveTileDto(Sq(t.Pos), t.Cost, t.From is { } f ? Sq(f) : null, t.CanStop)).ToArray());

    public static P.AttackIconsDto AttackIcons(R.EnemyAttackIcons i) => new(i.Support, i.Magic, i.Melee, i.Ranged);

    public static P.EnemyMovePreviewReply EnemyMovePreview(R.EnemyMoveInspection m, long seq, long replyTo) =>
        new(seq, replyTo, m.Unit, m.Passed, m.AlreadyChecked, m.Roll, m.Bonus, m.Dc, m.Tiles.Select(Sq).ToArray());

    public static P.PowerPreviewReply PowerPreview(R.PowerPreview p, long seq, long replyTo) =>
        new(seq, replyTo, p.AttackId, p.PowerId, p.Shape, p.Usable, p.WhyNot == R.Refusal.None ? null : p.WhyNot.ToString(), p.Range, p.Radius, p.Mastery,
            p.Options.Select(o => new P.PowerOptionDto(o.Target, o.Origin is { } og ? Sq(og) : null, o.Valid,
                o.Affected.Select(a => new P.AffectedDto(a.Unit, a.LineOfSight, a.HitChance, a.DamageMin, a.DamageMax, a.Ongoing, a.Statuses)).ToArray())).ToArray());

    public static P.ApproachPreviewReply Approach(R.ApproachPreview a, long seq, long replyTo) =>
        new(seq, replyTo, a.AttackId, Sq(a.At), a.Range, a.InRange, a.Short, a.Budget, a.Tiles.Select(t => new P.MoveTileDto(Sq(t.Pos), t.Cost, t.From is { } f ? Sq(f) : null, t.CanStop)).ToArray());

    public static P.LegalActionsReply Legal(R.LegalActions l, long seq, long replyTo) =>
        new(seq, replyTo, l.Actor, l.SpeedLeft, l.CanMove,
            l.Powers.Select(p => new P.PowerStateDto(p.AttackId, p.PowerId, p.Name, p.Kind.ToString(), p.Usage.ToString(), p.Minor, p.Usable, p.WhyNot == R.Refusal.None ? null : p.WhyNot.ToString(), Verb: ContentIds.PowerVerb(p.PowerId, p.Kind.ToString()))).ToArray(),
            l.CanSurge, l.SurgeWhyNot == R.Refusal.None ? null : l.SurgeWhyNot.ToString(), l.MasteryReady, l.CanDash);

    public static P.AuraZonesReply Zones(IReadOnlyList<R.AuraZone> zones, long seq, long replyTo) => new(seq, replyTo, zones.Select(Zone).ToArray());

    /// <summary>Answers a query message from the fight (a reply, or a refusal when it is nobody's turn or the power is unknown).</summary>
    public static P.ServerMessage? Answer(R.Encounter e, P.ClientMessage query, long seq) => query switch
    {
        P.PreviewMoveQuery q => e.PreviewMove(q.ShiftForPower, q.Dash) is { } m ? MovePreview(m, seq, q.Seq) : new P.Refused(seq, q.Seq, P.Refusals.NotAHeroTurn),
        P.InspectEnemyMoveQuery q => e.InspectEnemyMove(q.UnitId) is { } m ? EnemyMovePreview(m, seq, q.Seq) : new P.Refused(seq, q.Seq, P.Refusals.NotAHeroTurn),
        P.PreviewPowerQuery q => e.PreviewPower(q.AttackId, q.Mastery) is { } p ? PowerPreview(p, seq, q.Seq) : new P.Refused(seq, q.Seq, "UnknownPower", q.AttackId),
        P.PreviewApproachQuery q => e.PreviewApproach(q.AttackId, new R.Pos(q.At.X, q.At.Y)) is { } a ? Approach(a, seq, q.Seq) : new P.Refused(seq, q.Seq, "NoApproach", q.AttackId),
        P.LegalActionsQuery q => e.GetLegalActions() is { } l ? Legal(l, seq, q.Seq) : new P.Refused(seq, q.Seq, P.Refusals.NotAHeroTurn),
        P.AuraZonesQuery q => Zones(e.GetAuraZones(), seq, q.Seq),
        _ => null
    };
}
