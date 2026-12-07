using System.Net.WebSockets;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// The session actor of one player (architecture 6.1): one loop reads one queue, so the engine needs no locks. Everything that touches the fight goes through
/// the queue: client messages, a new socket taking over, a socket that went away, and the reaction timeout. The fight belongs to the player, not to the socket,
/// so a takeover or a reconnect finds it where it was.
/// Modes (architecture 6.2): menu, dungeon (the map), combat (a fight, in a level or a sandbox encounter), result (a level that ended). A dungeon run is saved at its checkpoints
/// (<see cref="DungeonSaves"/>) and picked up again on connect, so a server restart loses at most the fight in progress.
/// </summary>
public sealed class PlayerSession
{
    private abstract record Work;
    private sealed record Attach(Connection Conn, Hello Hello) : Work;
    private sealed record Detach(Connection Conn) : Work;
    private sealed record Message(Connection Conn, ClientMessage Msg) : Work;
    private sealed record Rejected(Connection Conn, string Reason) : Work;
    private sealed record Timeout(int Generation, int PromptId) : Work;

    private readonly Channel<Work> _inbox = Channel.CreateUnbounded<Work>(new UnboundedChannelOptions { SingleReader = true });
    private readonly ServerOptions _options;
    private readonly ISaveStore _store;
    private readonly ILogger _log;
    private readonly Task _loop;

    // owned by the loop
    private Connection? _conn;
    private long _seq;
    private R.Encounter? _fight;          // the fight on screen (a dungeon's, or a sandbox encounter); stays after it ends until the player continues
    private R.DungeonState? _dungeon;
    private PartySpec? _party;
    private LevelSpec? _level;
    private double _feePaid;               // what the arrival in the current town visit cost (shown in the temple)
    private R.CampaignState? _campaign;   // set when the player is in a campaign (M4); null in a sandbox level or fight
    private long _savedVersion;
    private long _loggedSeed = long.MinValue;
    private int _generation, _sentEvents;
    private int _timerPrompt = -1;
    private CancellationTokenSource? _timer;

    public PlayerSession(string playerId, ServerOptions options, ISaveStore store, ILogger log)
    {
        PlayerId = playerId;
        _options = options;
        _store = store;
        _log = log;
        _loop = Task.Run(Loop);
    }

    public string PlayerId { get; }

    /// <summary>A socket that has said Hello with a good token. It becomes the session's connection; an older one is closed (takeover).</summary>
    public void Connect(Connection conn, Hello hello) => _inbox.Writer.TryWrite(new Attach(conn, hello));
    public void Disconnect(Connection conn) => _inbox.Writer.TryWrite(new Detach(conn));
    public void Post(Connection conn, ClientMessage msg) => _inbox.Writer.TryWrite(new Message(conn, msg));

    /// <summary>A message that could not be read: the client is told, nothing else happens.</summary>
    public void Reject(Connection conn, string reason) => _inbox.Writer.TryWrite(new Rejected(conn, reason));

    public async Task StopAsync()
    {
        _inbox.Writer.TryComplete();
        await _loop.ConfigureAwait(false);
    }

    private async Task Loop()
    {
        await foreach (var work in _inbox.Reader.ReadAllAsync())
        {
            try { Handle(work); }
            catch (Exception e)
            {
                _log.LogError(e, "Session {Player}: {Work} failed", PlayerId, work.GetType().Name);
                if (work is Message m && m.Conn == _conn) Send(new Refused(Next(), m.Msg.Seq, "InternalError"));
            }
        }
        CancelTimer();
        _fight?.Dispose();
        _dungeon?.Fight?.Dispose();
        if (_conn is { } c) await c.CloseAsync(WebSocketCloseStatus.EndpointUnavailable, "Server stopping");
    }

    private long Next() => ++_seq;

    private void Send(ServerMessage m) => _conn?.Send(ProtocolJson.Write(m));

    private void Handle(Work work)
    {
        switch (work)
        {
            case Attach a:
                if (_conn is { } old) _ = old.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Another connection took over");
                _conn = a.Conn;
                _seq = 0;
                if (_dungeon is null && _fight is null) ResumeLevel();
                Send(new Welcome(Next(), a.Hello.Seq, ProtocolInfo.Version, CatalogBuilder.Build().Version, Mode()));
                SendCurrent(a.Hello.Seq);
                ArmTimeout();
                break;

            case Detach d:
                if (_conn == d.Conn) _conn = null;
                break;

            case Message m when m.Conn == _conn:
                OnMessage(m.Msg);
                break;

            case Rejected r when r.Conn == _conn:
                Send(new Refused(Next(), 0, r.Reason));
                break;

            case Timeout t when t.Generation == _generation && _fight?.PendingReaction is { } p && p.Id == t.PromptId:
                _timerPrompt = -1;
                _log.LogInformation("Session {Player}: reaction prompt {Prompt} timed out, declined", PlayerId, p.Id);
                Apply(new R.DeclineCommand(), replyTo: null);
                break;
        }
    }

    private void OnMessage(ClientMessage msg)
    {
        switch (msg)
        {
            case Hello:
                Send(new Refused(Next(), msg.Seq, "AlreadyHello"));
                return;

            case StartSandboxEncounter s:
                StartSandbox(s);
                return;

            case StartSandboxLevel s:
                StartLevel(s);
                return;

            case StartSandboxCampaign s:
                StartCampaign(s);
                return;

            case EnterLevelCmd e:
                OnEnterLevel(e);
                return;

            case GoToTownCmd or LeaveTownCmd or OpenTownScreenCmd or CureCmd or RespecCmd or ForgeRuneCmd:
                OnTownCommand(msg);
                return;

            case EnterQuestCmd q:
                OnEnterQuest(q);
                return;

            case SocketRuneCmd or UnsocketRuneCmd or MoveRuneCmd or BreakRuneCmd:
                OnRuneCommand(msg);
                return;

            case LeaveEpilogueCmd:
                OnLeaveEpilogue(msg.Seq);
                return;

            case PickUpgradeCmd or LeaveLevelUpCmd or WelcomeHeroCmd:
                OnLevelUpCommand(msg);
                return;

            case HeroSheetQuery q:
                OnHeroSheet(q);
                return;

            case RespecPreviewQuery q:
                OnRespecPreview(q);
                return;

            case ForgeQuery q:
                if (_campaign is not { Mode: R.GameMode.Forge or R.GameMode.Stash } || _party is null) { Send(new Refused(Next(), q.Seq, "WrongMode", Mode())); return; }
                _campaign = Armory.Ensure(_campaign, _party);
                Send(new ForgeReply(Next(), q.Seq, Armory.Forge(_campaign)));
                return;

            case MoveToRoomCmd or EnterBossCmd or SpendSurgesCmd or LeaveLevelCmd:
                OnDungeonCommand(msg);
                return;

            case ContinueCmd:
                OnContinue(msg.Seq);
                return;

            case WorldSummaryQuery:
                Send(WorldSummary(msg.Seq));
                return;

            case NewGameCmd:
                OnNewGame(msg.Seq);
                return;

            case HeroOptionsQuery:
                Send(HeroOptions.Reply(Next(), msg.Seq));
                return;

            case HeroPreviewQuery q:
                {
                    var (pick, problem) = HeroOptions.Read(q.Pick);
                    Send(new HeroPreviewReply(Next(), q.Seq, problem, pick is null ? null : HeroOptions.Numbers(pick)));
                }
                return;

            case CreateHeroCmd c:
                OnCreateHero(c);
                return;

            case BossWarningQuery:
                OnBossWarning(msg.Seq);
                return;
        }

        if (_fight is null)
        {
            Send(new Refused(Next(), msg.Seq, "NoFight"));
            return;
        }

        if (Wire.ToEngine(msg) is { } cmd) Apply(cmd, msg.Seq);
        else if (Wire.Answer(_fight, msg, Next()) is { } reply) Send(Armory.WithRunes(reply, _campaign, _party));
        else Send(new Refused(Next(), msg.Seq, "UnknownMessage", msg.GetType().Name));
    }

    private void StartSandbox(StartSandboxEncounter s)
    {
        if (!_options.Development)
        {
            Send(new Refused(Next(), s.Seq, "NotAvailable", "Sandbox commands exist only in development."));
            return;
        }
        R.DoorSide entry;
        try { entry = Wire.ParseEntry(s.Entry); }
        catch (ArgumentException) { Send(new Refused(Next(), s.Seq, "BadEntry", s.Entry)); return; }

        var (fight, why) = Sandbox.Create(s.Level, s.PartyPreset, s.RoomSeed, entry);
        if (fight is null) { Send(new Refused(Next(), s.Seq, why!, s.PartyPreset)); return; }

        DropEverything();
        _fight = fight;
        _generation++;
        SendSnapshot(s.Seq, opening: true);
        ArmTimeout();
    }

    /// <summary>Development only: a whole level for a preset party. Replaces whatever the player was doing (it is a test tool, D12).</summary>
    private void StartLevel(StartSandboxLevel s)
    {
        if (!_options.Development)
        {
            Send(new Refused(Next(), s.Seq, "NotAvailable", "Sandbox commands exist only in development."));
            return;
        }
        if (s.Level is < 1 or > 30) { Send(new Refused(Next(), s.Seq, "BadLevel")); return; }
        if (s.Rooms is < 6 or > 12) { Send(new Refused(Next(), s.Seq, "BadRooms", s.Rooms.ToString())); return; }
        if (!Sandbox.Presets.TryGetValue(s.PartyPreset, out var classes)) { Send(new Refused(Next(), s.Seq, "UnknownPreset", s.PartyPreset)); return; }

        DropEverything();
        _campaign = null;
        _party = new PartySpec(classes);
        _level = new LevelSpec(s.Level, s.Rooms, s.FinalBoss || Ww.Blaze.Content.ContentIds.HasFinalBoss(s.Level));   // levels 10, 14, 19, 24 and 30 always end in their final boss
        _dungeon = DungeonSaves.Start(_party, _level, s.Seed);
        Prepare(_dungeon);
        _savedVersion = 0;
        Checkpoint();
        _generation++;
        SendCurrent(s.Seq);
    }

    private static void Prepare(R.DungeonState d)
    {
        d.RecordFightEvents = true;
        d.HeroReactions = R.HeroReactionMode.Ask;
    }

    private string Mode() => _fight is not null ? "combat" : _dungeon is null ? CampaignMode() : _dungeon.Phase == R.DungeonPhase.Over ? "result" : "dungeon";

    private string CampaignMode() => _campaign?.Mode switch
    {
        R.GameMode.World => "world",
        R.GameMode.Town => "town",
        R.GameMode.Temple => "temple",
        R.GameMode.PartyHall => "partyHall",
        R.GameMode.Forge => "forge",
        R.GameMode.Stash => "stash",
        R.GameMode.LevelUp => "levelUp",
        R.GameMode.HeroJoins => "heroJoins",
        R.GameMode.Epilogue => "epilogue",
        _ => "menu",
    };

    /// <summary>The hero sheet is an overlay of every mode of a campaign (M4.5): the numbers come from the rules, the HP from the level in progress when there is one.</summary>
    private void OnHeroSheet(HeroSheetQuery q)
    {
        if (_campaign is null || _party is null) { Send(new Refused(Next(), q.Seq, "NoCampaign")); return; }
        if (q.Hero < 0 || q.Hero >= _party.Classes.Length) { Send(new Refused(Next(), q.Seq, "UnknownHero")); return; }
        _campaign = Armory.Ensure(_campaign, _party);
        (int, int)? live = _dungeon is { } d && q.Hero < d.PartySize ? (d.Hp(q.Hero), d.MaxHp(q.Hero)) : null;
        bool town = _campaign.Mode is R.GameMode.Town or R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash;
        Send(new HeroSheetReply(Next(), q.Seq, Armory.Sheet(_campaign, _party, q.Hero, q.Target, town, live, _dungeon is { } run && q.Hero < run.PartySize ? (run.Config.Level, run.Xp(q.Hero)) : null)));
    }

    /// <summary>The respec preview (M4.6): in the party hall only, nothing changes.</summary>
    private void OnRespecPreview(RespecPreviewQuery q)
    {
        if (_campaign is not { Mode: R.GameMode.PartyHall or R.GameMode.LevelUp } || _party is null) { Send(new Refused(Next(), q.Seq, "WrongMode", Mode())); return; }
        if (q.Hero < 0 || q.Hero >= _party.Classes.Length) { Send(new Refused(Next(), q.Seq, "UnknownHero")); return; }
        _campaign = Armory.Ensure(_campaign, _party);
        var cur = _campaign.Loadouts![q.Hero].Attributes;
        Send(new RespecPreviewReply(Next(), q.Seq, Armory.RespecPreview(_campaign, _party, q.Hero, new Ww.Blaze.Content.HeroAttributes(q.Might ?? cur.Might, q.Agility ?? cur.Agility, q.Mind ?? cur.Mind))));
    }

    private void OnLeaveEpilogue(long seq)
    {
        if (_campaign is not { Mode: R.GameMode.Epilogue } c) { Send(new CommandResult(Next(), seq, false, "WrongMode", Mode())); return; }
        var step = R.CampaignMachine.FinishEpilogue(c);
        _campaign = step.State;
        SaveWorldMap();
        Send(new CommandResult(Next(), seq, step.Ok, step.Ok ? null : step.Refusal.ToString()));
        SendCurrent(seq);
    }

    /// <summary>The level-up screen's commands (M5.3): the upgrade pick, and leaving for the world map.</summary>
    private void OnLevelUpCommand(ClientMessage msg)
    {
        if (_campaign is not { Mode: R.GameMode.LevelUp or R.GameMode.HeroJoins } c || _party is null || (msg is WelcomeHeroCmd) != (c.Mode == R.GameMode.HeroJoins)) { Send(new CommandResult(Next(), msg.Seq, false, "WrongMode", Mode())); return; }
        c = Armory.Ensure(c, _party);
        if (msg is PickUpgradeCmd pick)
        {
            var change = Armory.PickUpgrade(c, _party, pick.Hero, pick.PowerId);
            if (!change.Ok) { Send(new CommandResult(Next(), msg.Seq, false, change.Refusal)); return; }
            _campaign = change.State;
            SaveWorldMap();
            Send(new CommandResult(Next(), msg.Seq, true));
            SendCurrent(msg.Seq);
            return;
        }
        // after prologue levels 1 to 3 a hero joins (M5.4): fixed order, the class fills what the party lacks
        if (msg is WelcomeHeroCmd)
        {
            var done = R.CampaignMachine.FinishHeroJoins(c);
            if (!done.Ok) { Send(new CommandResult(Next(), msg.Seq, false, done.Refusal.ToString())); return; }
            _campaign = done.State;
            SaveWorldMap();
            Send(new CommandResult(Next(), msg.Seq, true));
            SendCurrent(msg.Seq);
            return;
        }
        bool joins = R.CampaignMachine.HeroIsDue(c);
        var step = R.CampaignMachine.FinishLevelUp(c, joins);
        if (!step.Ok) { Send(new CommandResult(Next(), msg.Seq, false, step.Refusal.ToString())); return; }
        _campaign = step.State;
        if (joins) (_party, _campaign) = Armory.Join(_party, _campaign);
        SaveWorldMap();
        Send(new CommandResult(Next(), msg.Seq, true));
        SendCurrent(msg.Seq);
    }

    /// <summary>Socketing, unsocketing, moving and breaking runes: in the town only (powers-and-runes.md 5.3). Every change is saved.</summary>
    private void OnRuneCommand(ClientMessage msg)
    {
        if (_campaign is null || _party is null) { Send(new Refused(Next(), msg.Seq, "NoCampaign")); return; }
        if (_campaign.Mode is not (R.GameMode.Town or R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash))
        {
            Send(new CommandResult(Next(), msg.Seq, false, "WrongMode", Mode()));
            return;
        }
        var c = Armory.Ensure(_campaign, _party);
        var change = msg switch
        {
            SocketRuneCmd s => Armory.Socket(c, _party, s.Hero, s.Serial, s.Target),
            UnsocketRuneCmd u => Armory.Unsocket(c, _party, u.Hero, u.Serial),
            MoveRuneCmd m => Armory.Move(c, _party, m.Hero, m.Serial, m.Target),
            BreakRuneCmd b => Armory.Break(c, _party, b.Serial),
            _ => new Armory.Change(c, "UnknownMessage"),
        };
        if (!change.Ok)
        {
            Send(new CommandResult(Next(), msg.Seq, false, change.Refusal));
            return;
        }
        _campaign = change.State;
        SaveWorldMap();
        Send(new CommandResult(Next(), msg.Seq, true));
        if (_campaign.Mode is R.GameMode.Forge or R.GameMode.Stash) SendCurrent(0);   // the essence on the top bar
    }

    /// <summary>The world map and the town: moving between them and curing. The machine decides; every change is saved.</summary>
    private void OnTownCommand(ClientMessage msg)
    {
        if (_campaign is not { } c || _dungeon is not null || _fight is not null)
        {
            Send(new Refused(Next(), msg.Seq, "WrongMode", Mode()));
            return;
        }
        double price = R.CampaignMachine.CureFee(Math.Min(c.NextLevel, R.CampaignState.LastLevel));
        R.CampaignStep step;
        switch (msg)
        {
            case GoToTownCmd:
            {
                double fee = c.WoundsCount ? R.CampaignMachine.VisitFee(Math.Min(c.NextLevel, R.CampaignState.LastLevel)) : 0;   // no fee before the temple is open (the prologue)
                step = R.CampaignMachine.EnterTown(c, fee);
                if (step.Ok && c.Loot > step.State.Loot) _feePaid = c.Loot - step.State.Loot;   // a free re-entry keeps the amount paid on the first arrival
                break;
            }
            case LeaveTownCmd:
                // from a town screen the party walks out through the square: two legal moves
                if (c.Mode is R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash) c = R.CampaignMachine.CloseTownScreen(c).State;
                step = R.CampaignMachine.LeaveTown(c);
                break;
            case OpenTownScreenCmd o:
                if (c.Mode is R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash && o.Screen is "temple" or "partyHall" or "forge" or "stash") c = R.CampaignMachine.CloseTownScreen(c).State;   // from one screen to another through the square
                switch (o.Screen)
                {
                    case "temple": step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Temple); break;
                    case "town": step = R.CampaignMachine.CloseTownScreen(c); break;
                    case "partyHall":
                        step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.PartyHall);
                        if (step.Ok) step = step with { State = Armory.Ensure(step.State, _party!) };   // the loadouts exist before the party hall asks for them
                        break;
                    case "forge": step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Forge); break;
                    case "stash": step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Stash); break;
                    default:
                        Send(new CommandResult(Next(), msg.Seq, false, "UnknownScreen", o.Screen));
                        return;
                }
                break;
            case RespecCmd r:
            {
                var change = Armory.Respec(Armory.Ensure(c, _party!), _party!, r.Hero, new Ww.Blaze.Content.HeroAttributes(r.Might, r.Agility, r.Mind));
                step = new R.CampaignStep(change.State, change.Ok ? R.CampaignRefusal.None : Enum.TryParse<R.CampaignRefusal>(change.Refusal, out var why) ? why : R.CampaignRefusal.BadAttributes, true);
                break;
            }
            case ForgeRuneCmd f:
            {
                if (c.Mode is not (R.GameMode.Forge or R.GameMode.Stash)) { step = new R.CampaignStep(c, R.CampaignRefusal.WrongMode); break; }
                if (!c.Unlocked.HasFlag(R.TownFacility.Forge)) { step = new R.CampaignStep(c, R.CampaignRefusal.Locked); break; }   // the stash is open, the forge is not (prologue)
                var made = Armory.Make(Armory.Ensure(c, _party!), f.Def, f.Tier);
                if (!made.Ok) { Send(new CommandResult(Next(), msg.Seq, false, made.Refusal)); return; }
                step = new R.CampaignStep(made.State, R.CampaignRefusal.None, true);
                break;
            }
            case CureCmd cure:
                step = cure.Hero is { } h ? R.CampaignMachine.Cure(c, h, price) : R.CampaignMachine.CureAll(c, price);
                break;
            default:
                step = new R.CampaignStep(c, R.CampaignRefusal.WrongMode);
                break;
        }
        if (!step.Ok)
        {
            Send(new CommandResult(Next(), msg.Seq, false, step.Refusal.ToString()));
            return;
        }
        _campaign = step.State;
        SaveWorldMap();
        Send(new CommandResult(Next(), msg.Seq, true));
        SendCurrent(0);
    }

    /// <summary>Development only: a campaign on the world map with a preset party (M4.2). Replaces whatever the player was doing.</summary>
    private void StartCampaign(StartSandboxCampaign s)
    {
        if (!_options.Development)
        {
            Send(new Refused(Next(), s.Seq, "NotAvailable", "Sandbox commands exist only in development."));
            return;
        }
        if (s.HighestCleared is < 1 or >= R.CampaignState.LastLevel) { Send(new Refused(Next(), s.Seq, "BadLevel")); return; }   // 1 to 4: the prologue's town, its places locked
        if (!Sandbox.Presets.TryGetValue(s.PartyPreset, out var classes)) { Send(new Refused(Next(), s.Seq, "UnknownPreset", s.PartyPreset)); return; }
        if (s.Wounds is { } given && (given.Count != classes.Length || given.Any(w => w is < 0 or > R.CampaignState.MaxWounds))) { Send(new Refused(Next(), s.Seq, "BadWounds")); return; }
        bool prologue = s.HighestCleared < PrologueEnd;
        if (prologue && classes.Length != R.Prologue.PartySize(s.HighestCleared + 1)) { Send(new Refused(Next(), s.Seq, "PartyNotReady")); return; }
        DropEverything();
        _party = new PartySpec(classes);
        _campaign = R.CampaignState.New(classes.Length) with { HighestCleared = s.HighestCleared, Loot = Math.Max(0, s.Loot), Unlocked = prologue ? R.TownFacility.None : R.TownFacility.All };   // past the prologue: every place is open
        if (prologue) _campaign = _campaign with { Mode = R.GameMode.Town, VisitFeePaid = true };   // the prologue's levels end in the town
        if (s.Wounds is { } wounds) _campaign = _campaign with { Wounds = [.. wounds] };
        _campaign = _campaign with { Essence = Math.Max(0, s.Essence), Stash = Armory.StashOf(s.Runes), FreeUndo = s.FreeUndo > 0 ? [.. classes.Select(_ => Math.Min(s.FreeUndo, 3))] : null };
        // a sandbox party stands at the level of the next dungeon level, one XP short of the next: a level played there shows the level-up screen
        int heroLevel = Math.Min(_campaign.NextLevel, R.Progression.MaxHeroLevel);
        _campaign = _campaign with { Heroes = [.. classes.Select(_ => new R.HeroProgress(heroLevel, R.Progression.XpToNext(heroLevel) - 1))] };
        _level = new LevelSpec(_campaign.NextLevel);
        _savedVersion = 0;
        SaveWorldMap();
        _generation++;
        if (prologue) SendCurrent(s.Seq);
        else Send(Wire.World(_campaign, _party, Next(), s.Seq));
    }

    private const int PrologueEnd = 5;   // the campaign (world map, town) starts after level 5

    private void SaveWorldMap() => _store.SaveWorld(PlayerId, DungeonSaves.CaptureWorld(_party!, _campaign!));

    /// <summary>World map to a dungeon level: the campaign's machine decides, the level is started with the party's Wounds carried in.</summary>
    private void OnEnterLevel(EnterLevelCmd e)
    {
        if (_campaign is not { Mode: R.GameMode.World } c || _dungeon is not null || _fight is not null)
        {
            Send(new Refused(Next(), e.Seq, "WrongMode", Mode()));
            return;
        }
        var step = R.CampaignMachine.EnterLevel(c, e.Level);
        if (!step.Ok)
        {
            Send(new CommandResult(Next(), e.Seq, false, step.Refusal.ToString()));
            return;
        }
        BeginLevel(c, step.State, e.Level, e.Seq);
    }

    /// <summary>Town to a prologue quest (levels 2 to 4, any order): the machine opens the level, the quest is the place it unlocks.</summary>
    private void OnEnterQuest(EnterQuestCmd e)
    {
        if (_campaign is not { Mode: R.GameMode.Town } c || _dungeon is not null || _fight is not null)
        {
            Send(new Refused(Next(), e.Seq, "WrongMode", Mode()));
            return;
        }
        var place = e.Place switch { "temple" => R.TownFacility.Temple, "forge" => R.TownFacility.Forge, "partyHall" => R.TownFacility.PartyHall, _ => R.TownFacility.None };
        var step = R.CampaignMachine.EnterQuest(c, place);
        if (!step.Ok)
        {
            Send(new CommandResult(Next(), e.Seq, false, step.Refusal.ToString()));
            return;
        }
        BeginLevel(c, step.State, step.State.Level, e.Seq);
    }

    /// <summary>Starts the level the machine just opened (<paramref name="entered"/>) with the party's Wounds carried in. A prologue level needs the party it was tuned for; if not, nothing changes (<paramref name="before"/> stays).</summary>
    private void BeginLevel(R.CampaignState before, R.CampaignState entered, int level, long seq)
    {
        bool prologue = level <= R.Prologue.LastLevel;
        if (prologue && _party!.Classes.Length != R.Prologue.PartySize(level)) { Send(new CommandResult(Next(), seq, false, "PartyNotReady")); return; }
        _campaign = entered;
        _level = new LevelSpec(level, 10, Ww.Blaze.Content.ContentIds.HasFinalBoss(level), prologue, prologue && entered.WoundsCount, entered.IsReplay(level));
        _campaign = Armory.Ensure(_campaign, _party!);   // the loadouts of the level being entered
        _dungeon = DungeonSaves.Start(_party!, _level, Random.Shared.NextInt64(), _campaign.Wounds, _campaign.Loadouts, _campaign.HeroLevels());
        Prepare(_dungeon);
        _savedVersion = 0;
        Checkpoint();
        _generation++;
        Send(new CommandResult(Next(), seq, true));
        Send(DungeonMessage(_dungeon, 0));
    }

    /// <summary>Keeps the campaign's mode in step with what the session shows (map, fight, result), through the machine's legal moves.</summary>
    private void SyncCampaign()
    {
        if (_campaign is not { } c || _dungeon is null) return;
        var want = _fight is not null ? R.GameMode.Combat : _dungeon.Phase == R.DungeonPhase.Over ? R.GameMode.LevelResult : R.GameMode.Dungeon;
        if (c.Mode == want) return;
        var step = want switch
        {
            R.GameMode.Combat => R.CampaignMachine.StartFight(c),
            R.GameMode.LevelResult => R.CampaignMachine.EndLevel(c),
            _ => R.CampaignMachine.EndFight(c),
        };
        if (step.Ok) _campaign = step.State;
        else _log.LogWarning("Session {Player}: campaign could not go from {From} to {To}", PlayerId, c.Mode, want);
    }

    /// <summary>Picks up the level the player left (a restart, a crash): back on the map at the last checkpoint.</summary>
    private void ResumeLevel()
    {
        try
        {
            if (DungeonSaves.Resume(_store, PlayerId) is not { } r)
            {
                // no level in progress: a campaign standing on the world map
                if (_store.LoadWorld(PlayerId) is { Mode: DungeonSaves.WorldMode, Campaign: { } c } save)   // the world map, or the town (a visit's fee is not remembered across a restart)
                {
                    (_campaign, _party, _level) = (c, save.Party, save.Level);
                    _log.LogInformation("Session {Player}: campaign resumed on the world map", PlayerId);
                }
                return;
            }
            (_dungeon, _party, _level) = r;
            _campaign = _store.LoadWorld(PlayerId)?.Campaign;
            Prepare(_dungeon);
            SyncCampaign();
            _savedVersion = _dungeon.Checkpoint.Version;
            _log.LogInformation("Session {Player}: level resumed at checkpoint {Version}", PlayerId, _savedVersion);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException or ArgumentException)
        {
            _log.LogError(e, "Session {Player}: the saved level could not be read", PlayerId);
        }
    }

    /// <summary>The world card of the main menu (M5.1): where the campaign stands, or that there is nothing to continue.</summary>
    private WorldSummaryReply WorldSummary(long replyTo)
    {
        if (_campaign is not { } c)
        {
            // a sandbox level (development) has no campaign: say what is there, so the menu can offer to go back to it
            if (_dungeon is { } d && _level is { } l) return new WorldSummaryReply(Next(), replyTo, true, $"Sandbox level {l.Level}", d.Phase == R.DungeonPhase.Over ? "The level is over." : "A level is in progress.", 0, d.Loot, 0);
            return new WorldSummaryReply(Next(), replyTo, false, "", "", 0, 0, 0);
        }
        int shown = c.Finished ? R.CampaignState.LastLevel : c.NextLevel;
        var dungeon = ContentIds.DungeonOfLevel(shown);
        string name = ContentNames.Dungeons[dungeon.Id].Item1;
        string title = $"{name}, level {shown - dungeon.FirstLevel + 1} of {dungeon.LastLevel - dungeon.FirstLevel + 1}";
        string line = _dungeon is not null ? $"Level {_dungeon.Config.Level} is in progress."
            : c.Finished ? "Every dungeon is cleared." : $"Level {c.NextLevel} is next" + (ContentIds.HasFinalBoss(c.NextLevel) ? ", and it ends in the final boss." : ".");
        return new WorldSummaryReply(Next(), replyTo, true, title, line, c.TotalWounds, c.Loot, c.Essence);
    }

    /// <summary>Recruits the first hero of a world with no party (M5.2): the party is that one hero at level 1 and stands on the world map. Heroes who join later come with the prologue (M5.4).</summary>
    private void OnCreateHero(CreateHeroCmd c)
    {
        if (_party is not null || _campaign is not null || _dungeon is not null || _fight is not null)
        {
            Send(new CommandResult(Next(), c.Seq, false, "HasParty"));
            return;
        }
        var (pick, problem) = HeroOptions.Read(c.Pick);
        if (pick is null)
        {
            Send(new CommandResult(Next(), c.Seq, false, problem));
            return;
        }
        _party = new PartySpec([Content.HeroCreation.Entry(pick)]);
        _level = new LevelSpec(1);
        _campaign = Armory.Ensure(R.CampaignState.New(1), _party);   // the loadout keeps the attributes the hero was made with
        _feePaid = 0;
        SaveWorldMap();
        _log.LogInformation("Session {Player}: hero {Name} recruited", PlayerId, pick.Name);
        Send(new CommandResult(Next(), c.Seq, true));
        SendCurrent(c.Seq);
    }

    /// <summary>A new game (M5.1): the player's world is thrown away, in memory and in the store. The client has asked the player to confirm.</summary>
    private void OnNewGame(long seq)
    {
        DropEverything();
        (_campaign, _party, _level) = (null, null, null);
        _savedVersion = 0;
        _feePaid = 0;
        _store.DeleteWorld(PlayerId);
        _log.LogInformation("Session {Player}: new game, the world was deleted", PlayerId);
        Send(new CommandResult(Next(), seq, true));
    }

    private void DropEverything()
    {
        CancelTimer();
        _fight?.Dispose();
        _dungeon?.Fight?.Dispose();
        _fight = null;
        _dungeon = null;
    }

    /// <summary>Writes the run's last checkpoint when it is newer than the one stored.</summary>
    private void Checkpoint()
    {
        if (_dungeon is null || _party is null || _level is null || _dungeon.Checkpoint.Version <= _savedVersion) return;
        SyncCampaign();
        _store.SaveWorld(PlayerId, DungeonSaves.Capture(_dungeon, _party, _level, _campaign));
        _savedVersion = _dungeon.Checkpoint.Version;
    }

    /// <summary>The state the player's screen needs now: the fight, or the dungeon map or result. Nothing in the menu.</summary>
    private void SendCurrent(long replyTo)
    {
        if (_fight is not null) SendSnapshot(replyTo);
        else if (_dungeon is not null) Send(DungeonMessage(_dungeon, replyTo));
        else if (_campaign is { Mode: R.GameMode.World } c) Send(Wire.World(c, _party!, Next(), replyTo));
        else if (_campaign is { Mode: R.GameMode.Epilogue } ep) Send(Armory.Epilogue(ep, _party!, Next(), replyTo));
        else if (_campaign is { Mode: R.GameMode.HeroJoins } hj) Send(Armory.HeroJoins(Armory.Ensure(hj, _party!), _party!, Next(), replyTo));
        else if (_campaign is { Mode: R.GameMode.LevelUp } lu) Send(Armory.LevelUp(Armory.Ensure(lu, _party!), _party!, Next(), replyTo));
        else if (_campaign is { Mode: R.GameMode.Town or R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash } t) Send(Wire.Town(t, _party!, _feePaid, Next(), replyTo));
    }

    private void OnDungeonCommand(ClientMessage msg)
    {
        if (_dungeon is null || _fight is not null || _dungeon.Phase != R.DungeonPhase.Map)
        {
            Send(new Refused(Next(), msg.Seq, _dungeon is null ? "NoLevel" : "WrongMode", Mode()));
            return;
        }
        var d = _dungeon;
        R.DungeonResult result;
        int done = 0;
        switch (msg)
        {
            case MoveToRoomCmd m when d.Map.Rooms.FirstOrDefault(r => r.Id == m.RoomId)?.Kind == R.RoomKind.Boss:
                result = new R.DungeonResult(R.DungeonRefusal.NotNextDoor, "UseEnterBoss");
                break;
            case MoveToRoomCmd or LeaveLevelCmd:
                result = d.Apply(Wire.ToDungeon(msg)!);
                break;
            case EnterBossCmd enter:
                if (d.Map.Neighbours(d.Here).FirstOrDefault(r => r.Kind == R.RoomKind.Boss) is not { } boss) result = new R.DungeonResult(R.DungeonRefusal.NotNextDoor, "NoBossHere");
                else if (d.Config.FinalBoss && d.BossDoorOpen && !enter.Confirmed) result = new R.DungeonResult(R.DungeonRefusal.BossWarning);   // the gate warning stands in between (M3.6)
                else result = d.Apply(new R.MoveToRoom(boss.Id));
                break;
            case SpendSurgesCmd sp:
                result = new R.DungeonResult(R.DungeonRefusal.None);
                foreach (var hero in sp.Heroes is { Count: > 0 } list ? list.Select(h => (int?)h) : [null])
                {
                    result = d.Apply(new R.SpendSurge(hero));
                    if (!result.Ok) break;
                    done++;
                }
                break;
            default:
                result = new R.DungeonResult(R.DungeonRefusal.WrongPhase);
                break;
        }

        Send(new CommandResult(Next(), msg.Seq, result.Ok, result.Ok ? null : result.Refusal.ToString(), result.Ok ? null : result.Detail ?? (done > 0 ? $"done {done}" : null)));
        if (!result.Ok && done == 0) return;

        Checkpoint();
        if (d.Phase == R.DungeonPhase.Fight)
        {
            _fight = d.Fight;
            _generation++;
            SendSnapshot(0, opening: true);
            ArmTimeout();
        }
        else Send(DungeonMessage(d, 0));
    }

    /// <summary>The facts of the gate warning: only on the map, with an open boss door next to the party, on a final-boss level.</summary>
    private void OnBossWarning(long seq)
    {
        if (_dungeon is not { Phase: R.DungeonPhase.Map } d || _fight is not null || !d.Config.FinalBoss || !d.BossDoorOpen || !d.Map.Neighbours(d.Here).Any(r => r.Kind == R.RoomKind.Boss))
        {
            Send(new Refused(Next(), seq, "NoBossWarning", Mode()));
            return;
        }
        Send(Wire.BossWarning(d, Next(), seq));
    }

    /// <summary>The dungeon snapshot; a level that ended in a campaign also says what XP each hero takes from it (M6.8).</summary>
    private DungeonSnapshot DungeonMessage(R.DungeonState d, long replyTo)
    {
        var message = Wire.Dungeon(d, Next(), replyTo);
        if (message.Result is not { } result || _campaign is null) return message;
        var awards = R.CampaignMachine.XpAwards(_campaign, d.Config.Level, d.Result.End == R.EndState.Completed, Enumerable.Range(0, d.PartySize).Select(d.Xp).ToArray());
        return message with { Result = result with { Gains = Wire.Gains(awards, d.Config.Level) } };
    }

    /// <summary>Leaves the finished fight for the map or the level result; leaves the result for the menu.</summary>
    private void OnContinue(long seq)
    {
        if (_fight is { IsOver: true })
        {
            CancelTimer();
            _fight.Dispose();
            _fight = null;
            SyncCampaign();
            Send(new CommandResult(Next(), seq, true));
            if (_dungeon is not null) Send(DungeonMessage(_dungeon, 0));
            return;
        }
        if (_fight is null && _dungeon is { Phase: R.DungeonPhase.Over } over && _campaign is not null)
        {
            SyncCampaign();
            var outcome = new R.LevelOutcome(over.Config.Level, over.Result.End == R.EndState.Completed, over.KeptLoot, Enumerable.Range(0, over.PartySize).Select(over.Wounds).ToArray(), over.KeptEssence, over.RoomsCleared, Enumerable.Range(0, over.PartySize).Select(over.Xp).ToArray());   // what the result screen shows is what the party keeps, the prologue too (only Wounds and the visit fee wait for the temple)
            var step = R.CampaignMachine.Continue(_campaign, outcome);
            if (!step.Ok) { Send(new Refused(Next(), seq, "CampaignRefused", step.Refusal.ToString())); return; }
            _campaign = step.State;
            _campaign = Armory.Ensure(_campaign, _party!);   // the loadouts reach the new levels before a screen asks
            if (_campaign.Mode == R.GameMode.HeroJoins) (_party, _campaign) = Armory.Join(_party!, _campaign);   // nobody went up, so no level-up screen stands in between
            _dungeon = null;
            _savedVersion = 0;
            SaveWorldMap();
            Send(new CommandResult(Next(), seq, true));
            SendCurrent(0);
            return;
        }
        if (_fight is null && _dungeon is { Phase: R.DungeonPhase.Over })
        {
            _store.SaveWorld(PlayerId, new WorldSave(SaveMigrations.CurrentVersion, CatalogBuilder.Build().Version, "menu", _party!, _level!, null));
            _dungeon = null;
            _savedVersion = 0;
            Send(new CommandResult(Next(), seq, true));
            return;
        }
        Send(new Refused(Next(), seq, "NothingToContinue", Mode()));
    }

    /// <summary>A fight of the level ended (the dungeon state has settled it): save the checkpoint and the combat log. The fight view stays until the player continues.</summary>
    private void AfterDungeonFight()
    {
        if (_dungeon is not { } d) return;
        Checkpoint();
        if (d.LastFight is { } done && done.Seed != _loggedSeed)
        {
            _loggedSeed = done.Seed;
            if (DungeonSaves.LogOf(PlayerId, d) is { } log) _store.AddCombatLog(PlayerId, log);
        }
    }

    /// <summary>The snapshot is the whole state, so the events that made it need not be sent: only those after it.</summary>
    /// <param name="opening">A new fight: the events that ran before the first snapshot (the monsters who act before the first hero) go along for the client's log only; the snapshot already includes their effects.</param>
    private void SendSnapshot(long replyTo, bool opening = false)
    {
        var snap = Wire.Snapshot(_fight!, Next(), replyTo);
        _sentEvents = _fight!.Events.Count;
        if (opening && _sentEvents > 0) snap = snap with { Opening = _fight.Events.SelectMany(e => e is R.UnitDowned down && _dungeon is { } run && Wire.XpShared(run, _fight, down.Unit, 0) is { } xp
            ? new ServerMessage[] { Wire.Event(e, 0), xp } : [Wire.Event(e, 0)]).ToArray() };
        Send(snap);
    }

    private void Apply(R.Command cmd, long? replyTo)
    {
        var fight = _fight!;
        var result = _dungeon is { Phase: R.DungeonPhase.Fight } d && ReferenceEquals(d.Fight, fight) ? d.ApplyFight(cmd) : fight.Apply(cmd);
        if (replyTo is { } to) Send(Wire.Result(Next(), to, result));
        if (result.Ok)
        {
            for (int i = _sentEvents; i < fight.Events.Count; i++)
            {
                Send(Wire.Event(fight.Events[i], Next()));
                if (fight.Events[i] is R.UnitDowned down && _dungeon is { } run && Wire.XpShared(run, fight, down.Unit, 0) is { } xp) Send(xp with { Seq = Next() });
            }
            _sentEvents = fight.Events.Count;
            if (_dungeon is { Phase: not R.DungeonPhase.Fight }) AfterDungeonFight();
        }
        ArmTimeout();
    }

    // ---------------------------------------------------------------- the reaction timeout

    private void ArmTimeout()
    {
        var p = _fight?.PendingReaction;
        if (p is null) { CancelTimer(); return; }
        if (_timerPrompt == p.Id) return;
        CancelTimer();
        _timerPrompt = p.Id;
        var cts = _timer = new CancellationTokenSource();
        int generation = _generation, id = p.Id;
        _ = Task.Delay(_options.ReactionTimeout, cts.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled) _inbox.Writer.TryWrite(new Timeout(generation, id));
        }, TaskScheduler.Default);
    }

    private void CancelTimer()
    {
        _timer?.Cancel();
        _timer?.Dispose();
        _timer = null;
        _timerPrompt = -1;
    }
}
