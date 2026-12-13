using System.Text.Json;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using R = Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Protocol.Tests;

/// <summary>M2.7: every message round-trips through JSON, the engine maps onto the wire, and the catalog comes from Content.</summary>
public class ProtocolTests
{
    private static readonly Square A = new(3, 4), B = new(5, 6);
    private static readonly PartDto[] Parts = [new("attack", 7), new("aura", 1)];
    private static readonly ReactionPromptDto Prompt = new(1, 2, "slip-away", "attack", 5, 2, "x.bite", 11);

    private static readonly ClientMessage[] ClientSamples =
    [
        new Hello(1, "token", "abc", 1), new StartSandboxEncounter(2, 5, "balanced", 99, "north"),
        new MoveCmd(3, [A, B], "assassin.skirmish"), new UsePowerCmd(4, "duelist.strike", 7, A, true), new UseSurgeCmd(5, 1), new EndTurnCmd(6),
        new ReactCmd(7, 2, "slip-away"), new DeclineCmd(8),
        new StartSandboxLevel(13, 10, "default", 77, 9, true), new StartSandboxCampaign(20, "default", 9, 120), new EnterLevelCmd(21, 10), new GoToTownCmd(22), new EnterQuestCmd(22, "temple"), new LeaveTownCmd(23), new OpenTownScreenCmd(24, "temple"), new CureCmd(25, 1), new SocketRuneCmd(27, 0, 3, "armor:body"), new UnsocketRuneCmd(28, 0, 3), new MoveRuneCmd(29, 0, 3, "weapon"), new BreakRuneCmd(30, 3), new HeroSheetQuery(34, 1, "power:duelist.x"), new RespecPreviewQuery(36, 0, 11, 12, 13), new RespecCmd(37, 0, 11, 12, 13), new ForgeQuery(38), new WorldSummaryQuery(40), new NewGameCmd(41), new HeroOptionsQuery(43), new PickUpgradeCmd(49, 1, "duelist.x"), new LeaveLevelUpCmd(50), new WelcomeHeroCmd(52), new LeaveEpilogueCmd(54), new HeroPreviewQuery(44, new HeroPickDto("wizard", "elf", "Ally", "Mind", "Mind", "Isolde")), new CreateHeroCmd(45, new HeroPickDto("wizard", "elf", "Ally", "Mind", "Mind", "Isolde")), new ForgeRuneCmd(39, "slowed", 2), new MoveToRoomCmd(14, "r3"), new EnterBossCmd(15, true), new BossWarningQuery(19), new SpendSurgesCmd(16, [0, 0, 2]), new LeaveLevelCmd(17), new ContinueCmd(18),
        new PreviewMoveQuery(9, "p"), new InspectEnemyMoveQuery(55, 1), new PreviewPowerQuery(10, "duelist.strike", true), new LegalActionsQuery(11), new AuraZonesQuery(12), new PreviewApproachQuery(46, "duelist.strike", A),
    ];

    private static readonly UnitDto Unit = new(0, true, "duelist", "Duelist", 5, A, 20, 40, true, true, 6, new DefensesDto(17, 15, 14, 13), ["riposte"],
        [new UnitStatusDto("Marked", 3, false)], [new UnitOngoingDto("Fire", 5, 3)], [new UnitBuffDto("AttackBonus", 2, 1, 1)], true, false, 2,
        [new UnitAttackDto("strike", "duelist.strike", "Strike", "Melee", "AtWill", true, false, "AC", 15, 12, null, null, "Melee, at-will")]);

    private static readonly ServerMessage[] ServerSamples =
    [
        new Welcome(1, 1, 1, "abc", "Combat"), new CommandResult(2, 3, false, "TooFar", "x"), new Refused(3, 4, "NotAHeroTurn"),
        new MovePreviewReply(4, 5, 0, 6, [new MoveTileDto(A, 2, B, true), new MoveTileDto(B, 0, null, false)]),
        new EnemyMovePreviewReply(56, 55, 1, true, false, 15, 2, 12, [A, B]),
        new PowerPreviewReply(5, 6, "x", "c.x", "area", true, null, 10, 1, false,
            [new PowerOptionDto(null, A, true, [new AffectedDto(4, true, 0.55, 5, 9, 3, ["Slowed"])]), new PowerOptionDto(3, null, false, [])]),
        new ApproachPreviewReply(47, 46, "x", A, 6, false, 0, 6, [new MoveTileDto(B, 3, A, true)]),
        new LegalActionsReply(6, 7, 0, 4, true, [new PowerStateDto("x", null, "X", "Melee", "AtWill", false, false, "PowerUsed")], true, null, false),
        new AuraZonesReply(7, 8, [new AuraZoneDto(0, "Rally", "Ally", 2, [A, B], [1])]),
        new CombatSnapshot(8, 0, new MapDto(2, ["..", ".#"], 3, [new DoorDto("west", 6, 4)]), "west", 2, [Unit], [0], 0, new TurnDto(0, 3, false, true, true, false), Prompt, 3, null, [], null, [new TurnStartedEvent(1, 1, 1)]),
        new WorldSnapshot(32, 20, 9, 10, false, 120, 0, [new WorldDungeonDto("mossgrave", "Mossgrave Barrows", "A flooded barrow.", 6, 10, "current", 4)], [new HeroWoundsDto(0, "duelist", "Duelist", 1, 48)], 10, 6, 20, 54, 18, true),
        new RespecPreviewReply(40, 36, new RespecPreviewDto(0, "Duelist", "duelist", 10, 36, 7, 12, 13, 11, 11, 12, 13, ["Heavy pair · Fortitude", "Heavy pair · Reflex", "Off pair · Will"], true, null, 2, 3, true, 0, 900, true,
            [new RespecChangeDto("Armor Class", 24, 24)], [new GearProblemDto("armor body", "AttributeTooLow", "Might 11, needs 12.")], [new GearProblemDto("armor body", "AttributeTooLow", "Might 11, needs 12.")])),
        new ForgeReply(41, 38, new ForgeDto(96, [new RuneDto(3, "slowed", "Slowed", "status", 1, "Slowed, save ends.", 4, 2)], [new ForgeItemDto("slowed", "Slowed", "status", false, 1, false, false, false, [new ForgeTierDto(1, 4, 2, "Slowed, save ends.")])])),
        new TownSnapshot(33, 22, "temple", 900, 0, 54, 54, 18, 10, [new TownHeroDto(0, "duelist", "Duelist", 1, 68, 75, 18)], 1, 18, 3, 10),
        new HeroOptionsReply(46, 43, [new RaceOptionDto("elf", "Elf", "Agility", "Mind", 7, new AuraOptionDto("Keen Aim", "Ally", "+3"), new AuraOptionDto("Moonlit Veil", "Enemy", "-3"))],
            [new ClassOptionDto("wizard", "Wizard", "cloth", "Mind", "Might", "Frail", "Frail, attacks with Mind.", [new ClassPowerDto("Force Dart", "Ranged 10")])], 9, 2),
        new HeroPreviewReply(47, 44, null, new HeroNumbersDto("Isolde", 2, 2, 5, 13, 12, 12, 12, 15, 6, "Ranged basic attack", 7)),
        new LevelUpSnapshot(51, 50, 8, [new LevelUpHeroDto(0, "Duelist", "duelist", "Duelist", 8, "This level brings an upgrade and 3 attribute points.", [new LevelUpStepDto(8, "Upgrade: +1 socket on a power", "now")], 1, 0, true,
            [new LevelUpPowerDto("duelist.x", "X", "Encounter, Melee", 1, true, null)], 3)]),
        new HeroJoinsSnapshot(53, 52, 3, 3, "scout", "Scout", "Gnome", "Befuddling Haze", new HeroNumbersDto("Kess", 2, 5, 4, 25, 14, 12, 15, 14, 8, "Melee basic attack", 5), [new ClassPowerDto("a", "x")], ["Isolde", "Brann", "Kess"]),
        new EpilogueSnapshot(55, 54, "Zhar-Molok", 5, 5, 30, 27, 214, 100, 20, [new EpilogueHeroDto("Brann", "Duelist", "Human")]),
        new WorldSummaryReply(42, 40, true, "Cinder Vault, floor 5 of 5", "Floor 5 is next.", 3, 1240, 86),
        new HeroSheetReply(35, 34, new HeroSheetDto(0, "Duelist", "duelist", "dwarf", "Stout", true, 5, 10, 70, 75, 1, 12, 13, 11, 36, "Might and Agility", 11, new SheetNumberDto("Armor class", 24, [new PartDto("Base", 10), new PartDto("Body armor", 4)]), new SheetNumberDto("Armor class", 24, [new PartDto("Base", 10), new PartDto("Body armor", 4)]), new SheetNumberDto("Armor class", 24, [new PartDto("Base", 10), new PartDto("Body armor", 4)]), new SheetNumberDto("Armor class", 24, [new PartDto("Base", 10), new PartDto("Body armor", 4)]), new SheetNumberDto("Armor class", 24, [new PartDto("Base", 10), new PartDto("Body armor", 4)]), new SheetNumberDto("Armor class", 24, [new PartDto("Base", 10), new PartDto("Body armor", 4)]), new SheetNumberDto("Armor class", 24, [new PartDto("Base", 10), new PartDto("Body armor", 4)]), [new ArmorPieceDto("body", "heavy", 4, 4, true, null, new RuneDto(3, "guard", "Guard", "guard", 1, "+1 Armor Class.", 4, 2))], new ShieldDto(4, 2, true, null), new WeaponDto("OneHanded", 2, 15, 1, true, null, null, ["slowed", "push"]), [new StashRuneDto(new RuneDto(3, "guard", "Guard", "guard", 1, "+1 Armor Class.", 4, 2), false, "No free socket.")], [new PowerSheetDto("duelist.x", "X", "melee", "encounter", 5, 1, 0, 1, [new RuneDto(3, "guard", "Guard", "guard", 1, "+1 Armor Class.", 4, 2)], 17, 14, 12, 14)], "weapon", 2, 1, 18, ["riposte"], [new GearProblemDto("shield", "TwoHandedWeapon", "no hand")], true, 100)),
        new BossWarningReply(31, 19, "Mossgrave Barrows", "Hadrec, the Barrow King", 2, true, true, true, 5),
        new DungeonSnapshot(30, 0, "result", 10, true,
            new DungeonMapDto(10, 8, [new MapRoomDto("start", 0, 3, "start", "visited", false, true, false), new MapRoomDto("r1", 1, 3, null, "seen", false, false, true)], [new MapLinkDto("start", "r1")]),
            "start", 14, 20, 1, 12.5, 6.25, 3, 6, false, [new HeroStateDto(0, "duelist", "Duelist", 30, 36, 1, false)],
            new LevelResultDto("Left", 12.5, 6.25, 3, 1, 2, 9)),
        new FightStartedEvent(9, [new UnitStartDto(0, true, "duelist", "Duelist", A, 40, 40)], [0], 16), new RoundStartedEvent(10, 1), new TurnStartedEvent(11, 0, 1),
        new TurnSkippedEvent(12, 0, "stunned"), new TurnEndedEvent(13, 0), new PerceptionCheckedEvent(99, 0, 1, "attacks", true, 15, 2, 12), new UnitMovedEvent(14, 0, [A, B], 2, "walk"),
        new PowerUsedEvent(15, 0, "x", "c.x", [3], A, false, "standard"),
        new AttackRolledEvent(16, 0, 3, "x", 14, 9, Parts, "ArmorClass", 20, Parts, false, false, "deflected"),
        new DamageDealtEvent(17, null, 3, "ongoing:Fire", Parts, 1, 6, 12), new HealedEvent(18, 0, 5, "surge", 30), new SurgeUsedEvent(19, 0, 0, 10, 2, "standard"),
        new UnitDownedEvent(20, 3, 0), new StatusAppliedEvent(21, 3, "Slowed", 0, false), new StatusEndedEvent(22, 3, "Slowed", 12), new OngoingAppliedEvent(23, 3, "Fire", 5, 0),
        new OngoingEndedEvent(24, 3, "Fire", null), new BuffAppliedEvent(25, 1, "AttackBonus", 2, 1, 0), new TriggeredEvent(26, 0, "riposte", "x"),
        new ReactionOfferedEvent(27, Prompt), new ReactionAnsweredEvent(28, 2, "slip-away", true), new FightEndedEvent(29, "HeroesWin", 7),
        new XpSharedEvent(30, 4, 48, [new XpShareDto(0, 12, "full", 100), new XpShareDto(1, 5, "strong", 40)]),
    ];

    private static IEnumerable<Type> Concrete(Type root) => typeof(ClientMessage).Assembly.GetTypes().Where(t => root.IsAssignableFrom(t) && !t.IsAbstract);

    [Test]
    public async Task Every_client_message_round_trips_with_a_type_discriminator()
    {
        await Assert.That(ClientSamples.Select(m => m.GetType().Name).OrderBy(n => n)).IsEquivalentTo(Concrete(typeof(ClientMessage)).OrderBy(t => t.Name).Select(t => t.Name), CollectionOrdering.Matching);   // no message without a sample
        foreach (var m in ClientSamples)
        {
            string json = ProtocolJson.Write(m);
            using var doc = JsonDocument.Parse(json);
            await Assert.That(doc.RootElement.TryGetProperty("type", out _)).IsTrue();
            await Assert.That(doc.RootElement.TryGetProperty("seq", out var seq) && seq.GetInt64() == m.Seq).IsTrue();
            var back = ProtocolJson.ReadClient(json);
            await Assert.That(back.GetType()).IsEqualTo(m.GetType());
            await Assert.That(ProtocolJson.Write(back)).IsEqualTo(json);
        }
    }

    [Test]
    public async Task Every_server_message_round_trips_with_a_type_discriminator()
    {
        await Assert.That(ServerSamples.Select(m => m.GetType().Name).OrderBy(n => n)).IsEquivalentTo(Concrete(typeof(ServerMessage)).OrderBy(t => t.Name).Select(t => t.Name), CollectionOrdering.Matching);
        foreach (var m in ServerSamples)
        {
            string json = ProtocolJson.Write(m);
            await Assert.That(json).Contains("\"type\":");
            var back = ProtocolJson.ReadServer(json);
            await Assert.That(back.GetType()).IsEqualTo(m.GetType());
            await Assert.That(ProtocolJson.Write(back)).IsEqualTo(json);
        }
        // names are camelCase and nulls are left out
        await Assert.That(ProtocolJson.Write(ServerSamples.OfType<UnitDownedEvent>().Single())).IsEqualTo("{\"type\":\"unitDowned\",\"unit\":3,\"by\":0,\"seq\":20}");
        await Assert.That(ProtocolJson.Write(new UnitDownedEvent(1, 3, null))).DoesNotContain("by");
    }

    [Test]
    public async Task Every_engine_event_has_a_wire_event()
    {
        var engine = typeof(R.GameEvent).Assembly.GetTypes().Where(t => typeof(R.GameEvent).IsAssignableFrom(t) && !t.IsAbstract).Select(t => t.Name + "Event");
        var wire = Concrete(typeof(EventMessage)).Where(t => t != typeof(XpSharedEvent)).Select(t => t.Name).ToHashSet();   // XP is the dungeon's, not the fight engine's (M6.7)
        foreach (var n in engine) await Assert.That(wire).Contains(n);
        await Assert.That(wire.Count).IsEqualTo(engine.Count());
    }

    private static R.Encounter Fight(int seed, bool ask)
    {
        var rules = new RulesConfig();
        var heroes = R.DungeonFactory.Party(rules, 5, ["duelist", "assassin", "sorcerer", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, 3).Select(i => R.DungeonFactory.Monster(rules, 5, i % 4)).ToArray();
        var e = R.Encounter.Create(seed, new R.FightSetup(heroes, foes, rules, null, new R.SurgeBudget { Left = 3 }));
        e.RecordEvents = true;
        if (ask) e.HeroReactions = R.HeroReactionMode.Ask;
        return e;
    }

    [Test]
    public async Task A_whole_fight_plays_through_the_wire_with_snapshots_and_previews()
    {
        var kinds = new HashSet<string>();
        for (int seed = 1; seed <= 30; seed++)
        {
            var e = Fight(seed, ask: true);
            long server = 0, client = 0;
            int seen = 0;
            async Task SendEvents(IEnumerable<R.GameEvent> events)
            {
                foreach (var ev in events)
                {
                    var msg = Wire.Event(ev, ++server);
                    string json = ProtocolJson.Write(msg);
                    var back = ProtocolJson.ReadServer(json);
                    await Assert.That(ProtocolJson.Write(back)).IsEqualTo(json);
                    kinds.Add(back.GetType().Name);
                }
            }

            for (int step = 0; !e.IsOver && step < 5000; step++)
            {
                // a snapshot at every step: it must serialize, and a pending prompt must be in it
                var snap = Wire.Snapshot(e, ++server);
                string sj = ProtocolJson.Write(snap);
                await Assert.That(ProtocolJson.Write(ProtocolJson.ReadServer(sj))).IsEqualTo(sj);
                await Assert.That(snap.Pending is not null).IsEqualTo(e.PendingReaction is not null);
                await Assert.That(snap.Actor).IsEqualTo(e.CurrentActor?.Index);
                await Assert.That(snap.Units.Count).IsEqualTo(e.Combatants.Count);

                ClientMessage msg;
                if (e.PendingReaction is { } p) msg = step % 3 == 0 ? new DeclineCmd(++client) : new ReactCmd(++client, p.Reactor, p.ReactionId);
                else
                {
                    // ask the server what the hero may do, as a client would, then play the bot's command
                    var q = Wire.Answer(e, new LegalActionsQuery(++client), ++server);
                    await Assert.That(q).IsTypeOf<LegalActionsReply>();
                    await Assert.That(Wire.Answer(e, new PreviewMoveQuery(++client), ++server)).IsTypeOf<MovePreviewReply>();
                    await Assert.That(Wire.Answer(e, new AuraZonesQuery(++client), ++server)).IsTypeOf<AuraZonesReply>();
                    msg = FromEngine(e.BotCommand()!, ++client);
                }
                // the message goes over the wire as JSON and comes back as an engine command
                var received = ProtocolJson.ReadClient(ProtocolJson.Write(msg));
                var cmd = Wire.ToEngine(received);
                await Assert.That(cmd).IsNotNull();
                var result = e.Apply(cmd!);
                var reply = Wire.Result(++server, received.Seq, result);
                await Assert.That(reply.Ok).IsEqualTo(result.Ok);
                await Assert.That(result.Ok).IsTrue().Because($"{received} refused: {reply.Refusal}");
                await SendEvents(e.Events.Skip(seen)); seen = e.Events.Count;
            }
            await Assert.That(e.IsOver).IsTrue();
            await Assert.That(Wire.Snapshot(e, ++server).Outcome).IsEqualTo(e.FightOutcome.ToString());
        }
        await Assert.That(kinds).Contains(nameof(ReactionOfferedEvent));
        await Assert.That(kinds).Contains(nameof(AttackRolledEvent));
        await Assert.That(kinds).Contains(nameof(FightEndedEvent));
    }

    /// <summary>The wire message for an engine command (what a client would send).</summary>
    private static ClientMessage FromEngine(R.Command c, long seq) => c switch
    {
        R.MoveCommand m => new MoveCmd(seq, m.Path.Select(p => new Square(p.X, p.Y)).ToArray(), m.ShiftForPower),
        R.UsePowerCommand u => new UsePowerCmd(seq, u.AttackId, u.Target, u.Origin is { } o ? new Square(o.X, o.Y) : null, u.Mastery),
        R.UseSurgeCommand s => new UseSurgeCmd(seq, s.Revive),
        R.EndTurnCommand => new EndTurnCmd(seq),
        _ => throw new NotSupportedException(c.GetType().Name)
    };

    [Test]
    public async Task The_snapshot_shows_the_map_doors_units_and_a_pending_prompt()
    {
        for (int seed = 1; seed <= 100; seed++)
        {
            var e = Fight(seed, ask: true);
            while (!e.IsOver && e.PendingReaction is null) await Assert.That(e.Apply(e.BotCommand()!).Ok).IsTrue();
            if (e.PendingReaction is null) continue;
            var snap = Wire.Snapshot(e, 1);
            await Assert.That(snap.Map.Size).IsEqualTo(16);
            foreach (var r in snap.Map.Rows) await Assert.That(r.Length).IsEqualTo(16);
            await Assert.That(snap.Map.Doors.Select(d => d.Side)).IsEquivalentTo(["west", "north", "east", "south"], CollectionOrdering.Matching);
            await Assert.That(snap.Map.LayoutId).IsEqualTo(e.Map.LayoutId);
            await Assert.That(snap.Pending!.ReactionId).IsEqualTo(e.PendingReaction.ReactionId);
            await Assert.That(snap.Units.Count).IsEqualTo(7);
            await Assert.That(snap.SurgesLeft!.Value).IsBetween(0,3);
            await Assert.That(snap.Outcome).IsNull();
            var json = ProtocolJson.Write(snap);
            await Assert.That(((CombatSnapshot)ProtocolJson.ReadServer(json)).Pending).IsEqualTo(snap.Pending);
            return;
        }
        Assert.Fail("no sample fight stopped at a prompt");
    }

    [Test]
    public async Task Queries_without_a_hero_turn_or_with_an_unknown_power_are_refused()
    {
        var e = Fight(3, ask: true);
        await Assert.That(Wire.Answer(e, new PreviewPowerQuery(1, "no-such-power"), 1)).IsTypeOf<Refused>();
        await Assert.That(Wire.Answer(e, new EndTurnCmd(2), 2)).IsNull();                     // not a query
        await Assert.That(Wire.ToEngine(new LegalActionsQuery(3))).IsNull();                  // not a command
    }

    // ------------------------------------------------------------------ the catalog

    [Test]
    public async Task The_catalog_is_generated_from_content_and_round_trips()
    {
        var cat = CatalogBuilder.Build();
        await Assert.That(CatalogBuilder.Build()).IsSameReferenceAs(cat);
        await Assert.That(cat.Version).Matches("^[0-9a-f]{16}$");
        string json = ProtocolJson.Write(cat);
        var back = ProtocolJson.ReadCatalog(json);
        await Assert.That(ProtocolJson.Write(back)).IsEqualTo(json);
        await Assert.That(back.Version).IsEqualTo(cat.Version);

        // every monster role of every dungeon and every boss of names.md is there, and nothing without a name
        await Assert.That(cat.Dungeons.Count).IsEqualTo(6 + 1);
        await Assert.That(cat.Creatures.Count).IsEqualTo(44 + 30);
        foreach (var d in ContentIds.Dungeons)
            for (int i = 0; i < (d.Id == "undercroft" ? ContentIds.PrologueRoleCount : ContentIds.MonsterRoles.Count); i++)
                await Assert.That(cat.Creatures.Any(c => c.Id == d.Id + "." + ContentIds.MonsterRoles[i] && c.Name.Length > 0 && !c.Boss)).IsTrue();
        for (int level = 1; level <= 30; level++)
            await Assert.That(cat.Creatures.Any(c => c.Id == ContentIds.BossId(level, final: false) || (ContentIds.HasFinalBoss(level) && c.Id == ContentIds.BossId(level, final: true)))).IsTrue();
        foreach (var c in cat.Creatures) await Assert.That(string.IsNullOrWhiteSpace(c.Name)).IsFalse();

        await Assert.That(cat.Classes.Count).IsEqualTo(HeroClasses.All.Count);
        foreach (var c in cat.Classes) { await Assert.That(c.Powers).IsNotEmpty(); await Assert.That(c.Passives).IsNotEmpty(); foreach (var p in c.Powers) await Assert.That(string.IsNullOrWhiteSpace(p.Name)).IsFalse(); }
        await Assert.That(cat.Races.Count).IsEqualTo(Race.All.Count);
        await Assert.That(cat.Statuses.Count).IsEqualTo(Enum.GetValues<Status>().Length);
        // the passives the engine knows by id all have a name
        foreach (var f in typeof(PassiveIds).GetFields().Where(f => f.IsLiteral))
            await Assert.That(cat.Passives.Any(p => p.Id == (string)f.GetRawConstantValue()!)).IsTrue();
    }

    [Test]
    public async Task Units_in_a_fight_name_things_the_catalog_knows()
    {
        var cat = CatalogBuilder.Build();
        var e = Fight(1, ask: false);
        var snap = Wire.Snapshot(e, 1);
        // every passive on a unit is in the catalog
        foreach (var id in snap.Units.SelectMany(u => u.Passives)) await Assert.That(cat.Passives.Any(p => p.Id == id)).IsTrue();
    }

    [Test]
    public async Task A_boss_has_two_actions_on_the_wire_and_everyone_else_one()
    {
        var rules = new RulesConfig();
        var heroes = R.DungeonFactory.Party(rules, 10, ["fighter", "mage"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var cfg = new R.DungeonConfig(10) { Rules = rules };
        var boss = R.DungeonFactory.BossRoom(cfg, 2).Enemies;
        var fight = R.Encounter.Create(3, new R.FightSetup(heroes, boss.Concat([R.DungeonFactory.Monster(rules, 10, 0)]).ToArray(), rules));
        var units = Wire.Snapshot(fight, 1).Units;
        await Assert.That(units.Single(u => u.Name.StartsWith("Hadrec")).Actions).IsEqualTo(2);
        foreach (var u in units.Where(u => !u.Name.StartsWith("Hadrec"))) await Assert.That(u.Actions).IsEqualTo(1);
        await Assert.That(ProtocolJson.ReadServer(ProtocolJson.Write(Wire.Snapshot(fight, 1))) is CombatSnapshot s ? s.Units.Max(u => u.Actions) : 0).IsEqualTo(2);
    }
}