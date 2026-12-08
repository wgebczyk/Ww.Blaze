using Ww.Blaze.Protocol;
using Ww.Blaze.Rules;
using static Ww.Blaze.Server.Tests.ServerTests;
using CommandResult = Ww.Blaze.Protocol.CommandResult;

namespace Ww.Blaze.Server.Tests;

/// <summary>
/// Characterization of the session's routing (A1 step 0, docs/review/a1-player-session-refactor.md): in each mode the session can be in, every client message
/// is sent once from a fresh state and what comes back is recorded: the replies to it in full (type, ok, refusal, detail), anything else as type names.
/// The golden files (<c>golden/session-routes/</c>) pin the guards and refusal shapes while <c>PlayerSession</c> is split. A change to them must be on purpose.
/// To write them again: set <c>BLAZE_WRITE_ROUTES</c> to the folder (the source one) and run these tests.
/// </summary>
public sealed class SessionRouteTests
{
    private static readonly HeroPickDto Pick = new("wizard", "elf", "Ally", "Mind", "Mind", "Isolde");
    private static readonly Square Here = new(0, 0);

    /// <summary>Every client message, with harmless arguments. Hello is in: a second Hello is refused.</summary>
    private static readonly (string Name, Func<long, ClientMessage> Make)[] Probes =
    [
        ("Hello", q => new Hello(q, "x")),
        ("StartSandboxEncounter", q => new StartSandboxEncounter(q, 5, "default", 42, "north")),
        ("StartSandboxLevel", q => new StartSandboxLevel(q, 5, "default", 7)),
        ("StartSandboxCampaign", q => new StartSandboxCampaign(q, "default")),
        ("EnterLevelCmd", q => new EnterLevelCmd(q, 6)),
        ("GoToTownCmd", q => new GoToTownCmd(q)),
        ("EnterQuestCmd", q => new EnterQuestCmd(q, WireScreens.Temple)),
        ("LeaveTownCmd", q => new LeaveTownCmd(q)),
        ("OpenTownScreenCmd", q => new OpenTownScreenCmd(q, WireScreens.Temple)),
        ("OpenTownScreenCmd(bad)", q => new OpenTownScreenCmd(q, "nowhere")),
        ("CureCmd", q => new CureCmd(q)),
        ("RespecPreviewQuery", q => new RespecPreviewQuery(q, 0)),
        ("RespecCmd", q => new RespecCmd(q, 0, 0, 0, 0)),
        ("ForgeQuery", q => new ForgeQuery(q)),
        ("ForgeRuneCmd", q => new ForgeRuneCmd(q, "nothing", 1)),
        ("SocketRuneCmd", q => new SocketRuneCmd(q, 0, 999, "weapon")),
        ("UnsocketRuneCmd", q => new UnsocketRuneCmd(q, 0, 999)),
        ("MoveRuneCmd", q => new MoveRuneCmd(q, 0, 999, "weapon")),
        ("BreakRuneCmd", q => new BreakRuneCmd(q, 999)),
        ("MoveToRoomCmd", q => new MoveToRoomCmd(q, "nowhere")),
        ("EnterBossCmd", q => new EnterBossCmd(q)),
        ("SpendSurgesCmd", q => new SpendSurgesCmd(q)),
        ("LeaveLevelCmd", q => new LeaveLevelCmd(q)),
        ("ContinueCmd", q => new ContinueCmd(q)),
        ("MoveCmd", q => new MoveCmd(q, [])),
        ("UsePowerCmd", q => new UsePowerCmd(q, "nothing")),
        ("UseSurgeCmd", q => new UseSurgeCmd(q)),
        ("EndTurnCmd", q => new EndTurnCmd(q)),
        ("ReactCmd", q => new ReactCmd(q, 0, "nothing")),
        ("DeclineCmd", q => new DeclineCmd(q)),
        ("PreviewMoveQuery", q => new PreviewMoveQuery(q)),
        ("PreviewPowerQuery", q => new PreviewPowerQuery(q, "nothing")),
        ("PreviewApproachQuery", q => new PreviewApproachQuery(q, "nothing", Here)),
        ("LegalActionsQuery", q => new LegalActionsQuery(q)),
        ("AuraZonesQuery", q => new AuraZonesQuery(q)),
        ("HeroSheetQuery", q => new HeroSheetQuery(q, 0)),
        ("HeroSheetQuery(bad)", q => new HeroSheetQuery(q, 99)),
        ("WorldSummaryQuery", q => new WorldSummaryQuery(q)),
        ("NewGameCmd", q => new NewGameCmd(q)),
        ("HeroOptionsQuery", q => new HeroOptionsQuery(q)),
        ("HeroPreviewQuery", q => new HeroPreviewQuery(q, Pick)),
        ("CreateHeroCmd", q => new CreateHeroCmd(q, Pick)),
        ("PickUpgradeCmd", q => new PickUpgradeCmd(q, 0, "nothing")),
        ("LeaveLevelUpCmd", q => new LeaveLevelUpCmd(q)),
        ("WelcomeHeroCmd", q => new WelcomeHeroCmd(q)),
        ("LeaveEpilogueCmd", q => new LeaveEpilogueCmd(q)),
        ("BossWarningQuery", q => new BossWarningQuery(q)),
    ];

    /// <summary>How a mode is reached: an optional save put in the store before connecting (picked up on connect), then commands.</summary>
    private sealed record Setup(Func<WorldSave?>? Seed, Func<Session, Task> Steps);

    private static readonly string[] Party = [.. Sandbox.Presets["default"]];

    private static readonly Dictionary<string, Setup> Modes = new()
    {
        ["menu"] = new(null, _ => Task.CompletedTask),
        ["menu-sandbox-left"] = new(null, async s => { await s.Do(q => new StartSandboxLevel(q, 5, "default", 7)); await s.Do(q => new LeaveLevelCmd(q)); await s.Do(q => new ContinueCmd(q)); }),
        ["sandbox-combat"] = new(null, s => s.Do(q => new StartSandboxEncounter(q, 5, "default", 42, "north"))),
        ["sandbox-map"] = new(null, s => s.Do(q => new StartSandboxLevel(q, 5, "default", 7))),
        ["sandbox-fight"] = new(null, async s => { await s.Do(q => new StartSandboxLevel(q, 5, "default", 7)); await s.WalkToFight(); }),
        ["sandbox-result"] = new(null, async s => { await s.Do(q => new StartSandboxLevel(q, 5, "default", 7)); await s.Do(q => new LeaveLevelCmd(q)); }),
        ["world-new-hero"] = new(null, s => s.Do(q => new CreateHeroCmd(q, Pick))),
        ["world"] = new(null, s => s.Do(q => new StartSandboxCampaign(q, "default"))),
        ["prologue-town"] = new(null, s => s.Do(q => new StartSandboxCampaign(q, "duo", HighestCleared: 1))),
        ["town"] = new(null, async s => { await s.Do(q => new StartSandboxCampaign(q, "default")); await s.Do(q => new GoToTownCmd(q)); }),
        ["temple"] = new(null, async s => { await s.Do(q => new StartSandboxCampaign(q, "default")); await s.Do(q => new GoToTownCmd(q)); await s.Do(q => new OpenTownScreenCmd(q, WireScreens.Temple)); }),
        ["partyHall"] = new(null, async s => { await s.Do(q => new StartSandboxCampaign(q, "default")); await s.Do(q => new GoToTownCmd(q)); await s.Do(q => new OpenTownScreenCmd(q, WireScreens.PartyHall)); }),
        ["forge"] = new(null, async s => { await s.Do(q => new StartSandboxCampaign(q, "default")); await s.Do(q => new GoToTownCmd(q)); await s.Do(q => new OpenTownScreenCmd(q, WireScreens.Forge)); }),
        ["stash"] = new(null, async s => { await s.Do(q => new StartSandboxCampaign(q, "default")); await s.Do(q => new GoToTownCmd(q)); await s.Do(q => new OpenTownScreenCmd(q, WireScreens.Stash)); }),
        ["levelUp"] = new(LevelUpSave, _ => Task.CompletedTask),
        ["heroJoins"] = new(HeroJoinsSave, _ => Task.CompletedTask),
        ["epilogue"] = new(EpilogueSave, _ => Task.CompletedTask),
        ["dungeon"] = new(DungeonSave, _ => Task.CompletedTask),
        ["combat"] = new(DungeonSave, s => s.WalkToFight()),
        ["result"] = new(DungeonSave, s => s.Do(q => new LeaveLevelCmd(q))),
    };

    public static IEnumerable<string> ModeNames() => Modes.Keys;

    [Test]
    [MethodDataSource(nameof(ModeNames))]
    public async Task Every_message_in_a_mode_gets_the_recorded_answer(string mode)
    {
        var store = new MemorySaveStore();
        await using var server = await Start(store: store);
        string token = store.Register();
        string player = store.PlayerOf(token)!;
        var setup = Modes[mode];

        var lines = new List<string>();
        Session? last = null;
        try
        {
            foreach (var (name, make) in Probes)
            {
                // a fresh state for each probe: the world thrown away, the seed stored, a new connection that picks it up
                if (last is not null) await last.DisposeAsync();
                var reset = await Session.Open(server, token);
                await reset.Do(q => new NewGameCmd(q));
                await reset.DisposeAsync();
                if (setup.Seed?.Invoke() is { } save) store.SaveWorld(player, save);
                var s = last = await Session.Open(server, token);
                await setup.Steps(s);
                if (lines.Count == 0) lines.Add($"# {mode}: setup {string.Join(", ", s.Seen)}");
                lines.Add($"{name,-24} -> {await s.Probe(make)}");
            }
        }
        finally { if (last is not null) await last.DisposeAsync(); }

        if (Environment.GetEnvironmentVariable("BLAZE_WRITE_ROUTES") is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, mode + ".txt"), lines);
            return;
        }
        var golden = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "golden", "session-routes", mode + ".txt"));
        await Assert.That(string.Join("\n", lines)).IsEqualTo(string.Join("\n", golden));
    }

    // ---------------------------------------------------------------- saves for the modes the sandbox commands cannot reach

    /// <summary>The sandbox campaign's party past the prologue (as <c>StartSandboxCampaign</c> makes it): level 6, one XP short of 7.</summary>
    private static CampaignState Past(int highestCleared)
    {
        int heroLevel = Math.Min(highestCleared + 1, Progression.MaxHeroLevel);
        return CampaignState.New(Party.Length) with
        {
            HighestCleared = highestCleared, Unlocked = TownFacility.All,
            Heroes = [.. Party.Select(_ => new HeroProgress(heroLevel, Progression.XpToNext(heroLevel) - 1))],
        };
    }

    private static CampaignState Ok(CampaignStep step) => step.Ok ? step.State : throw new InvalidOperationException("Setup step refused: " + step.Refusal);

    /// <summary>A level played to its end (the machine's moves only); the outcome then goes to Continue.</summary>
    private static CampaignStep Played(CampaignState c, int level, bool completed, int xp) =>
        CampaignMachine.Continue(Ok(CampaignMachine.EndLevel(Ok(CampaignMachine.EnterLevel(c, level)))),
            new LevelOutcome(level, completed, 0, new int[c.Wounds.Length], 0, 0, [.. Enumerable.Repeat(xp, c.Wounds.Length)]));

    private static WorldSave World(PartySpec party, CampaignState c, GameMode expected) =>
        c.Mode == expected ? DungeonSaves.CaptureWorld(party, Armory.Ensure(c, party)) : throw new InvalidOperationException($"Setup reached {c.Mode}, not {expected}");

    private static WorldSave LevelUpSave() => World(new PartySpec(Party), Ok(Played(Past(5), 6, false, 5)), GameMode.LevelUp);

    private static WorldSave EpilogueSave() => World(new PartySpec(Party), Ok(Played(Past(CampaignState.LastLevel - 1), CampaignState.LastLevel, true, 0)), GameMode.Epilogue);

    /// <summary>After prologue level 1 the second hero joins (through the level-up screen when the first one went up), as the session does it.</summary>
    private static WorldSave HeroJoinsSave()
    {
        var party = new PartySpec([Party[0]]);
        var c = Ok(Played(CampaignState.New(1) with { Unlocked = TownFacility.None }, 1, true, 0));
        if (c.Mode == GameMode.LevelUp) c = Ok(CampaignMachine.FinishLevelUp(c, CampaignMachine.HeroIsDue(c)));
        (party, c) = Armory.Join(party, c);
        return World(party, c, GameMode.HeroJoins);
    }

    /// <summary>Campaign level 6 entered (as <c>BeginLevel</c> does), with a fixed seed so the map and its fights are the same every run.</summary>
    private static WorldSave DungeonSave()
    {
        var party = new PartySpec(Party);
        var entered = Ok(CampaignMachine.EnterLevel(Past(5), 6));
        var spec = new LevelSpec(6, 10, Ww.Blaze.Content.ContentIds.HasFinalBoss(6), false, false, entered.IsReplay(6));
        var campaign = Armory.Ensure(entered, party);
        var dungeon = DungeonSaves.Start(party, spec, 12345, campaign.Wounds.ToArray(), campaign.Loadouts, campaign.HeroLevels());
        return DungeonSaves.Capture(dungeon, party, spec, campaign);
    }

    // ---------------------------------------------------------------- the client side

    /// <summary>A connection that knows where the answers to a command end: after each command it asks for the world summary, which changes nothing and is answered in turn.</summary>
    private sealed class Session : IAsyncDisposable
    {
        private readonly Client _c;
        private Session(Client c) => _c = c;
        public List<string> Seen { get; } = [];

        public static async Task<Session> Open(Running server, string token)
        {
            var s = new Session(await Client.Open(server));
            long hello = await s._c.Hello(token);
            s.Seen.AddRange(Describe(await s.Drain(hello)));
            return s;
        }

        public async Task Do(Func<long, ClientMessage> make) => Seen.AddRange(Describe(await Drain(await _c.Send(make))));

        public async Task<string> Probe(Func<long, ClientMessage> make)
        {
            long seq = await _c.Send(make);
            var got = await Drain(seq);
            var direct = got.Where(m => ReplyTo(m) == seq).Select(Full);
            var other = Describe(got.Where(m => ReplyTo(m) != seq));
            string text = string.Join(", ", direct);
            if (other.Count > 0) text += " | " + string.Join(", ", other);
            return text.Length == 0 ? "(nothing)" : text;
        }

        public async Task WalkToFight()
        {
            await _c.WalkToFight(_lastMap ?? throw new InvalidOperationException("No map to walk from"));
            Seen.Add("(walked to a fight)");
            Seen.AddRange(Describe(await Drain(0)));
        }

        /// <summary>Everything up to the world summary that answers a query sent after <paramref name="seq"/>.</summary>
        private async Task<List<ServerMessage>> Drain(long seq)
        {
            long sentinel = await _c.Send(q => new WorldSummaryQuery(q));
            var got = await DrainTo(sentinel);
            got.RemoveAt(got.Count - 1);
            _lastMap = got.OfType<DungeonSnapshot>().LastOrDefault() ?? _lastMap;
            return got;
        }

        private DungeonSnapshot? _lastMap;

        private async Task<List<ServerMessage>> DrainTo(long sentinel)
        {
            var got = new List<ServerMessage>();
            while (true)
            {
                var m = await _c.Next() ?? throw new InvalidOperationException("The socket closed");
                got.Add(m);
                if (m is WorldSummaryReply r && r.ReplyTo == sentinel) return got;
            }
        }

        private static long? ReplyTo(ServerMessage m) => (long?)m.GetType().GetProperty("ReplyTo")?.GetValue(m);

        private static string Full(ServerMessage m) => m switch
        {
            Refused r => $"Refused {r.Reason}" + (r.Detail is null ? "" : $" ({r.Detail})"),
            CommandResult { Ok: true } => "CommandResult ok",
            CommandResult r => $"CommandResult {r.Refusal}" + (r.Detail is null ? "" : $" ({r.Detail})"),
            Welcome w => $"Welcome {w.Mode}",
            _ => m.GetType().Name,
        };

        /// <summary>Type names in the order first seen; fight events are one word, their number depends on the dice.</summary>
        private static List<string> Describe(IEnumerable<ServerMessage> messages) =>
            [.. messages.Select(m => m is EventMessage ? "events" : m is Welcome or Refused or CommandResult ? Full(m) : m.GetType().Name).Distinct()];

        public async ValueTask DisposeAsync() => await _c.DisposeAsync();
    }
}
