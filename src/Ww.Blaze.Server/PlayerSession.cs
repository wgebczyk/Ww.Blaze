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
/// Memory never runs ahead of the store: a change is saved first and then taken over (<see cref="Commit"/>); where the engine has already moved on
/// (a level's checkpoint, a fight that broke) the session throws its state away and loads it again (<see cref="Reload"/>).
/// </summary>
public sealed class PlayerSession
{
    private abstract record Work;
    private sealed record Attach(Connection Conn, Hello Hello) : Work;
    private sealed record Detach(Connection Conn) : Work;
    private sealed record Message(Connection Conn, ClientMessage Msg) : Work;
    private sealed record Rejected(Connection Conn, string Reason) : Work;
    private sealed record Timeout(int Generation, int PromptId) : Work;
    private sealed record Idle(int Generation) : Work;

    private readonly Channel<Work> _inbox = Channel.CreateUnbounded<Work>();   // not SingleReader: eviction counts what waits
    private readonly Lock _gate = new();                                       // a connect and the eviction must not cross
    private readonly Action<PlayerSession>? _evicted;
    private CancellationTokenSource? _idle;
    private int _idleGeneration;
    private readonly ServerOptions _options;
    private readonly ILogger _log;
    private readonly Task _loop;

    // owned by the loop
    private readonly Outbox _out = new();
    private readonly FightController _combat;   // the fight on screen and its reaction timer
    private readonly SessionSaves _saves;       // what is stored, and whether memory is ahead of it
    private readonly SessionState _s;           // the party, the level, the campaign and the run in memory
    private readonly ScreenRenderer _screen;     // what the player's screen shows, made from _s

    public PlayerSession(string playerId, ServerOptions options, ISaveStore store, ILogger log, Action<PlayerSession>? evicted = null)
    {
        _evicted = evicted;
        PlayerId = playerId;
        _options = options;
        _log = log;
        _saves = new SessionSaves(playerId, store, log);
        _combat = new FightController(_out, options.ReactionTimeout, (generation, prompt) => _inbox.Writer.TryWrite(new Timeout(generation, prompt)));
        _s = new SessionState(_combat);
        _screen = new ScreenRenderer(_out, _s, _combat);
        _loop = Task.Run(Loop);
    }

    public string PlayerId { get; }

    /// <summary>A socket that has said Hello with a good token. It becomes the session's connection; an older one is closed (takeover).</summary>
    /// <returns>False when the session has ended (idle too long): the caller makes a new one.</returns>
    public bool Connect(Connection conn, Hello hello)
    {
        lock (_gate) return _inbox.Writer.TryWrite(new Attach(conn, hello));
    }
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
                if (work is Message m && m.Conn == _out.Conn) _out.Refuse(m.Msg.Seq, "InternalError");
                Recover();
            }
        }
        _idle?.Cancel();
        _combat.Drop();
        _s.Dungeon?.Fight?.Dispose();
        if (_out.Conn is { } c) await c.CloseAsync(WebSocketCloseStatus.EndpointUnavailable, "Server stopping");
    }

    /// <summary>After a failure: if memory cannot be trusted, go back to what is stored and show it. A store that is still failing leaves the session stale, and the next work tries again.</summary>
    private void Recover()
    {
        if (!_saves.Stale && _combat.Current?.Failed != true) return;
        _saves.MarkStale();
        try { Reload(); _screen.SendCurrent(0); }
        catch (Exception e) { _log.LogError(e, "Session {Player}: could not reload", PlayerId); }
    }

    private void Reload()
    {
        DropEverything();
        (_s.Campaign, _s.Party, _s.Level) = (null, null, null);
        ResumeLevel();
    }

    private void ArmIdle()
    {
        _idle?.Cancel();
        var cts = _idle = new CancellationTokenSource();
        int generation = ++_idleGeneration;
        _ = Task.Delay(_options.SessionIdleTimeout, cts.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled) _inbox.Writer.TryWrite(new Idle(generation));
        }, TaskScheduler.Default);
    }

    private void Evict()
    {
        lock (_gate)
        {
            if (_inbox.Reader.Count > 0) { ArmIdle(); return; }   // something arrived meanwhile
            _inbox.Writer.TryComplete();                          // the loop ends and disposes the fight
        }
        _log.LogInformation("Session {Player}: idle, unloaded", PlayerId);
        _evicted?.Invoke(this);
    }

    private void Handle(Work work)
    {
        if (_saves.Stale && work is Attach or Message) Reload();
        switch (work)
        {
            case Attach a:
                _idle?.Cancel();
                _idleGeneration++;
                if (_out.Attach(a.Conn) is { } old) _ = old.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Another connection took over");
                if (_s.Dungeon is null && _combat.Current is null) ResumeLevel();
                _out.Send(new Welcome(_out.Next(), a.Hello.Seq, ProtocolInfo.Version, CatalogBuilder.Build().Version, _screen.ModeName()));
                _screen.SendCurrent(a.Hello.Seq);
                _combat.ArmTimeout();
                break;

            case Detach d:
                if (_out.Conn == d.Conn) { _out.Detach(); ArmIdle(); }
                break;

            case Idle i when i.Generation == _idleGeneration && _out.Conn is null:
                Evict();
                break;

            case Message m when m.Conn == _out.Conn:
                OnMessage(m.Msg);
                break;

            case Rejected r when r.Conn == _out.Conn:
                _out.Refuse(0, r.Reason);
                break;

            case Timeout t when _combat.IsDue(t.Generation, t.PromptId):
                _log.LogInformation("Session {Player}: reaction prompt {Prompt} timed out, declined", PlayerId, t.PromptId);
                Apply(new R.DeclineCommand(), replyTo: null);
                break;
        }
    }

    private void OnMessage(ClientMessage msg)
    {
        switch (msg)
        {
            case Hello:
                _out.Refuse(msg.Seq, "AlreadyHello");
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
                if (_s.Campaign is not { Mode: R.GameMode.Forge or R.GameMode.Stash } || _s.Party is null) { _out.Refuse(q.Seq, "WrongMode", _screen.ModeName()); return; }
                _s.Campaign = Armory.Ensure(_s.Campaign, _s.Party);
                _out.Send(new ForgeReply(_out.Next(), q.Seq, Armory.Forge(_s.Campaign)));
                return;

            case MoveToRoomCmd or EnterBossCmd or SpendSurgesCmd or LeaveLevelCmd:
                OnDungeonCommand(msg);
                return;

            case ContinueCmd:
                OnContinue(msg.Seq);
                return;

            case WorldSummaryQuery:
                _out.Send(_screen.WorldSummary(msg.Seq));
                return;

            case NewGameCmd:
                OnNewGame(msg.Seq);
                return;

            case HeroOptionsQuery:
                _out.Send(HeroOptions.Reply(_out.Next(), msg.Seq));
                return;

            case HeroPreviewQuery q:
                {
                    var (pick, problem) = HeroOptions.Read(q.Pick);
                    _out.Send(new HeroPreviewReply(_out.Next(), q.Seq, problem, pick is null ? null : HeroOptions.Numbers(pick)));
                }
                return;

            case CreateHeroCmd c:
                OnCreateHero(c);
                return;

            case BossWarningQuery:
                OnBossWarning(msg.Seq);
                return;
        }

        if (_combat.Current is not { } fight)
        {
            _out.Refuse(msg.Seq, "NoFight");
            return;
        }

        if (Wire.ToEngine(msg) is { } cmd) Apply(cmd, msg.Seq);
        else if (Wire.Answer(fight, msg, _out.Next()) is { } reply) _out.Send(Armory.WithRunes(reply, _s.Campaign, _s.Party));
        else _out.Refuse(msg.Seq, "UnknownMessage", msg.GetType().Name);
    }

    private void StartSandbox(StartSandboxEncounter s)
    {
        if (!_options.Development)
        {
            _out.Refuse(s.Seq, "NotAvailable", "Sandbox commands exist only in development.");
            return;
        }
        R.DoorSide entry;
        try { entry = Wire.ParseEntry(s.Entry); }
        catch (ArgumentException) { _out.Refuse(s.Seq, "BadEntry", s.Entry); return; }

        var (fight, why) = Sandbox.Create(s.Level, s.PartyPreset, s.RoomSeed, entry);
        if (fight is null) { _out.Refuse(s.Seq, why!, s.PartyPreset); return; }

        DropEverything();
        _combat.Start(fight, null, s.Seq);
    }

    /// <summary>Development only: a whole level for a preset party. Replaces whatever the player was doing (it is a test tool, D12).</summary>
    private void StartLevel(StartSandboxLevel s)
    {
        if (!_options.Development)
        {
            _out.Refuse(s.Seq, "NotAvailable", "Sandbox commands exist only in development.");
            return;
        }
        if (s.Level is < 1 or > 30) { _out.Refuse(s.Seq, "BadLevel"); return; }
        if (s.Rooms is < 6 or > 12) { _out.Refuse(s.Seq, "BadRooms", s.Rooms.ToString()); return; }
        if (!Sandbox.Presets.TryGetValue(s.PartyPreset, out var classes)) { _out.Refuse(s.Seq, "UnknownPreset", s.PartyPreset); return; }

        var party = new PartySpec(classes);
        var level = new LevelSpec(s.Level, s.Rooms, s.FinalBoss || Ww.Blaze.Content.ContentIds.HasFinalBoss(s.Level));   // levels 10, 14, 19, 24 and 30 always end in their final boss
        var dungeon = DungeonSaves.Start(party, level, s.Seed);
        SessionSaves.Prepare(dungeon);
        _saves.StartRun(dungeon, party, level);
        DropEverything();
        (_s.Campaign, _s.Party, _s.Level, _s.Dungeon) = (null, party, level, dungeon);
        _screen.SendCurrent(s.Seq);
    }

    /// <summary>The hero sheet is an overlay of every mode of a campaign (M4.5): the numbers come from the rules, the HP from the level in progress when there is one.</summary>
    private void OnHeroSheet(HeroSheetQuery q)
    {
        if (_s.Campaign is null || _s.Party is null) { _out.Refuse(q.Seq, "NoCampaign"); return; }
        if (q.Hero < 0 || q.Hero >= _s.Party.Classes.Length) { _out.Refuse(q.Seq, "UnknownHero"); return; }
        _s.Campaign = Armory.Ensure(_s.Campaign, _s.Party);
        (int, int)? live = _s.Dungeon is { } d && q.Hero < d.PartySize ? (d.Hp(q.Hero), d.MaxHp(q.Hero)) : null;
        bool town = _s.Campaign.Mode is R.GameMode.Town or R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash;
        _out.Send(new HeroSheetReply(_out.Next(), q.Seq, Armory.Sheet(_s.Campaign, _s.Party, q.Hero, q.Target, town, live, _s.Dungeon is { } run && q.Hero < run.PartySize ? (run.Config.Level, run.Xp(q.Hero)) : null)));
    }

    /// <summary>The respec preview (M4.6): in the party hall only, nothing changes.</summary>
    private void OnRespecPreview(RespecPreviewQuery q)
    {
        if (_s.Campaign is not { Mode: R.GameMode.PartyHall or R.GameMode.LevelUp } || _s.Party is null) { _out.Refuse(q.Seq, "WrongMode", _screen.ModeName()); return; }
        if (q.Hero < 0 || q.Hero >= _s.Party.Classes.Length) { _out.Refuse(q.Seq, "UnknownHero"); return; }
        _s.Campaign = Armory.Ensure(_s.Campaign, _s.Party);
        var cur = _s.Campaign.Loadouts![q.Hero].Attributes;
        _out.Send(new RespecPreviewReply(_out.Next(), q.Seq, Armory.RespecPreview(_s.Campaign, _s.Party, q.Hero, new Ww.Blaze.Content.HeroAttributes(q.Might ?? cur.Might, q.Agility ?? cur.Agility, q.Mind ?? cur.Mind))));
    }

    private void OnLeaveEpilogue(long seq)
    {
        if (_s.Campaign is not { Mode: R.GameMode.Epilogue } c) { _out.Fail(seq, "WrongMode", _screen.ModeName()); return; }
        var step = R.CampaignMachine.FinishEpilogue(c);
        if (step.Ok) Commit(step.State);
        _out.Send(new CommandResult(_out.Next(), seq, step.Ok, step.Ok ? null : step.Refusal.ToString()));
        _screen.SendCurrent(seq);
    }

    /// <summary>The level-up screen's commands (M5.3): the upgrade pick, and leaving for the world map.</summary>
    private void OnLevelUpCommand(ClientMessage msg)
    {
        if (_s.Campaign is not { Mode: R.GameMode.LevelUp or R.GameMode.HeroJoins } c || _s.Party is null || (msg is WelcomeHeroCmd) != (c.Mode == R.GameMode.HeroJoins)) { _out.Fail(msg.Seq, "WrongMode", _screen.ModeName()); return; }
        c = Armory.Ensure(c, _s.Party);
        if (msg is PickUpgradeCmd pick)
        {
            var change = Armory.PickUpgrade(c, _s.Party, pick.Hero, pick.PowerId);
            if (!change.Ok) { _out.Fail(msg.Seq, change.Refusal); return; }
            Commit(change.State);
            _out.Ok(msg.Seq);
            _screen.SendCurrent(msg.Seq);
            return;
        }
        // after prologue levels 1 to 3 a hero joins (M5.4): fixed order, the class fills what the party lacks
        if (msg is WelcomeHeroCmd)
        {
            var done = R.CampaignMachine.FinishHeroJoins(c);
            if (!done.Ok) { _out.Fail(msg.Seq, done.Refusal.ToString()); return; }
            Commit(done.State);
            _out.Ok(msg.Seq);
            _screen.SendCurrent(msg.Seq);
            return;
        }
        bool joins = R.CampaignMachine.HeroIsDue(c);
        var step = R.CampaignMachine.FinishLevelUp(c, joins);
        if (!step.Ok) { _out.Fail(msg.Seq, step.Refusal.ToString()); return; }
        var (party, next) = joins ? Armory.Join(_s.Party, step.State) : (_s.Party, step.State);
        Commit(next, party);
        _out.Ok(msg.Seq);
        _screen.SendCurrent(msg.Seq);
    }

    /// <summary>Socketing, unsocketing, moving and breaking runes: in the town only (powers-and-runes.md 5.3). Every change is saved.</summary>
    private void OnRuneCommand(ClientMessage msg)
    {
        if (_s.Campaign is null || _s.Party is null) { _out.Refuse(msg.Seq, "NoCampaign"); return; }
        if (_s.Campaign.Mode is not (R.GameMode.Town or R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash))
        {
            _out.Fail(msg.Seq, "WrongMode", _screen.ModeName());
            return;
        }
        var c = Armory.Ensure(_s.Campaign, _s.Party);
        var change = msg switch
        {
            SocketRuneCmd s => Armory.Socket(c, _s.Party, s.Hero, s.Serial, s.Target),
            UnsocketRuneCmd u => Armory.Unsocket(c, _s.Party, u.Hero, u.Serial),
            MoveRuneCmd m => Armory.Move(c, _s.Party, m.Hero, m.Serial, m.Target),
            BreakRuneCmd b => Armory.Break(c, _s.Party, b.Serial),
            _ => new Armory.Change(c, "UnknownMessage"),
        };
        if (!change.Ok)
        {
            _out.Fail(msg.Seq, change.Refusal);
            return;
        }
        Commit(change.State);
        _out.Ok(msg.Seq);
        if (_s.Campaign.Mode is R.GameMode.Forge or R.GameMode.Stash) _screen.SendCurrent(0);   // the essence on the top bar
    }

    /// <summary>The world map and the town: moving between them and curing. The machine decides; every change is saved.</summary>
    private void OnTownCommand(ClientMessage msg)
    {
        if (_s.Campaign is not { } c || _s.Dungeon is not null || _combat.Current is not null)
        {
            _out.Refuse(msg.Seq, "WrongMode", _screen.ModeName());
            return;
        }
        double price = R.CampaignMachine.CureFee(Math.Min(c.NextLevel, R.CampaignState.LastLevel));
        R.CampaignStep step;
        double? paid = null;
        switch (msg)
        {
            case GoToTownCmd:
            {
                double fee = c.WoundsCount ? R.CampaignMachine.VisitFee(Math.Min(c.NextLevel, R.CampaignState.LastLevel)) : 0;   // no fee before the temple is open (the prologue)
                step = R.CampaignMachine.EnterTown(c, fee);
                if (step.Ok && c.Loot > step.State.Loot) paid = c.Loot - step.State.Loot;   // a free re-entry keeps the amount paid on the first arrival
                break;
            }
            case LeaveTownCmd:
                // from a town screen the party walks out through the square: two legal moves
                if (c.Mode is R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash) c = R.CampaignMachine.CloseTownScreen(c).State;
                step = R.CampaignMachine.LeaveTown(c);
                break;
            case OpenTownScreenCmd o:
                if (c.Mode is R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash && o.Screen is WireScreens.Temple or WireScreens.PartyHall or WireScreens.Forge or WireScreens.Stash) c = R.CampaignMachine.CloseTownScreen(c).State;   // from one screen to another through the square
                switch (o.Screen)
                {
                    case WireScreens.Temple: step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Temple); break;
                    case WireScreens.Town: step = R.CampaignMachine.CloseTownScreen(c); break;
                    case WireScreens.PartyHall:
                        step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.PartyHall);
                        if (step.Ok) step = step with { State = Armory.Ensure(step.State, _s.Party!) };   // the loadouts exist before the party hall asks for them
                        break;
                    case WireScreens.Forge: step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Forge); break;
                    case WireScreens.Stash: step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Stash); break;
                    default:
                        _out.Fail(msg.Seq, "UnknownScreen", o.Screen);
                        return;
                }
                break;
            case RespecCmd r:
            {
                var change = Armory.Respec(Armory.Ensure(c, _s.Party!), _s.Party!, r.Hero, new Ww.Blaze.Content.HeroAttributes(r.Might, r.Agility, r.Mind));
                step = new R.CampaignStep(change.State, change.Ok ? R.CampaignRefusal.None : Enum.TryParse<R.CampaignRefusal>(change.Refusal, out var why) ? why : R.CampaignRefusal.BadAttributes, true);
                break;
            }
            case ForgeRuneCmd f:
            {
                if (c.Mode is not (R.GameMode.Forge or R.GameMode.Stash)) { step = new R.CampaignStep(c, R.CampaignRefusal.WrongMode); break; }
                if (!c.Unlocked.HasFlag(R.TownFacility.Forge)) { step = new R.CampaignStep(c, R.CampaignRefusal.Locked); break; }   // the stash is open, the forge is not (prologue)
                var made = Armory.Make(Armory.Ensure(c, _s.Party!), f.Def, f.Tier);
                if (!made.Ok) { _out.Fail(msg.Seq, made.Refusal); return; }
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
            _out.Fail(msg.Seq, step.Refusal.ToString());
            return;
        }
        Commit(step.State);
        _s.FeePaid = paid ?? _s.FeePaid;
        _out.Ok(msg.Seq);
        _screen.SendCurrent(0);
    }

    /// <summary>Development only: a campaign on the world map with a preset party (M4.2). Replaces whatever the player was doing.</summary>
    private void StartCampaign(StartSandboxCampaign s)
    {
        if (!_options.Development)
        {
            _out.Refuse(s.Seq, "NotAvailable", "Sandbox commands exist only in development.");
            return;
        }
        if (s.HighestCleared is < 1 or >= R.CampaignState.LastLevel) { _out.Refuse(s.Seq, "BadLevel"); return; }   // 1 to 4: the prologue's town, its places locked
        if (!Sandbox.Presets.TryGetValue(s.PartyPreset, out var classes)) { _out.Refuse(s.Seq, "UnknownPreset", s.PartyPreset); return; }
        if (s.Wounds is { } given && (given.Count != classes.Length || given.Any(w => w is < 0 or > R.CampaignState.MaxWounds))) { _out.Refuse(s.Seq, "BadWounds"); return; }
        bool prologue = s.HighestCleared < PrologueEnd;
        if (prologue && classes.Length != R.Prologue.PartySize(s.HighestCleared + 1)) { _out.Refuse(s.Seq, "PartyNotReady"); return; }
        var party = new PartySpec(classes);
        var campaign = R.CampaignState.New(classes.Length) with { HighestCleared = s.HighestCleared, Loot = Math.Max(0, s.Loot), Unlocked = prologue ? R.TownFacility.None : R.TownFacility.All };   // past the prologue: every place is open
        if (prologue) campaign = campaign with { Mode = R.GameMode.Town, VisitFeePaid = true };   // the prologue's levels end in the town
        if (s.Wounds is { } wounds) campaign = campaign with { Wounds = [.. wounds] };
        campaign = campaign with { Essence = Math.Max(0, s.Essence), Stash = Armory.StashOf(s.Runes), FreeUndo = s.FreeUndo > 0 ? [.. classes.Select(_ => Math.Min(s.FreeUndo, 3))] : null };
        // a sandbox party stands at the level of the next dungeon level, one XP short of the next: a level played there shows the level-up screen
        int heroLevel = Math.Min(campaign.NextLevel, R.Progression.MaxHeroLevel);
        campaign = campaign with { Heroes = [.. classes.Select(_ => new R.HeroProgress(heroLevel, R.Progression.XpToNext(heroLevel) - 1))] };
        Commit(campaign, party);
        DropEverything();
        _s.Level = new LevelSpec(campaign.NextLevel);
        _saves.EndRun();
        if (prologue) _screen.SendCurrent(s.Seq);
        else _out.Send(Wire.World(campaign, party, _out.Next(), s.Seq));
    }

    private const int PrologueEnd = 5;   // the campaign (world map, town) starts after level 5

    /// <summary>A change to the campaign between levels: stored first, then taken over. If the store fails, nothing changed.</summary>
    private void Commit(R.CampaignState campaign, PartySpec? party = null)
    {
        party ??= _s.Party!;
        _saves.SaveCampaign(party, campaign);
        (_s.Campaign, _s.Party) = (campaign, party);
    }

    /// <summary>World map to a dungeon level: the campaign's machine decides, the level is started with the party's Wounds carried in.</summary>
    private void OnEnterLevel(EnterLevelCmd e)
    {
        if (_s.Campaign is not { Mode: R.GameMode.World } c || _s.Dungeon is not null || _combat.Current is not null)
        {
            _out.Refuse(e.Seq, "WrongMode", _screen.ModeName());
            return;
        }
        var step = R.CampaignMachine.EnterLevel(c, e.Level);
        if (!step.Ok)
        {
            _out.Fail(e.Seq, step.Refusal.ToString());
            return;
        }
        BeginLevel(c, step.State, e.Level, e.Seq);
    }

    /// <summary>Town to a prologue quest (levels 2 to 4, any order): the machine opens the level, the quest is the place it unlocks.</summary>
    private void OnEnterQuest(EnterQuestCmd e)
    {
        if (_s.Campaign is not { Mode: R.GameMode.Town } c || _s.Dungeon is not null || _combat.Current is not null)
        {
            _out.Refuse(e.Seq, "WrongMode", _screen.ModeName());
            return;
        }
        var place = e.Place switch { WireScreens.Temple => R.TownFacility.Temple, WireScreens.Forge => R.TownFacility.Forge, WireScreens.PartyHall => R.TownFacility.PartyHall, _ => R.TownFacility.None };
        var step = R.CampaignMachine.EnterQuest(c, place);
        if (!step.Ok)
        {
            _out.Fail(e.Seq, step.Refusal.ToString());
            return;
        }
        BeginLevel(c, step.State, step.State.Level, e.Seq);
    }

    /// <summary>Starts the level the machine just opened (<paramref name="entered"/>) with the party's Wounds carried in. A prologue level needs the party it was tuned for; if not, nothing changes (<paramref name="before"/> stays).</summary>
    private void BeginLevel(R.CampaignState before, R.CampaignState entered, int level, long seq)
    {
        bool prologue = level <= R.Prologue.LastLevel;
        if (prologue && _s.Party!.Classes.Length != R.Prologue.PartySize(level)) { _out.Fail(seq, "PartyNotReady"); return; }
        var spec = new LevelSpec(level, 10, Ww.Blaze.Content.ContentIds.HasFinalBoss(level), prologue, prologue && entered.WoundsCount, entered.IsReplay(level));
        var campaign = Armory.Ensure(entered, _s.Party!);   // the loadouts of the level being entered
        var dungeon = DungeonSaves.Start(_s.Party!, spec, Random.Shared.NextInt64(), campaign.Wounds, campaign.Loadouts, campaign.HeroLevels());
        SessionSaves.Prepare(dungeon);
        _saves.StartRun(dungeon, _s.Party!, spec, campaign);
        (_s.Campaign, _s.Level, _s.Dungeon) = (campaign, spec, dungeon);
        _out.Ok(seq);
        _out.Send(_screen.Dungeon(dungeon, 0));
    }

    /// <summary>Keeps the campaign's mode in step with what the session shows (map, fight, result), through the machine's legal moves.</summary>
    private void SyncCampaign()
    {
        if (_s.Campaign is not { } c || _s.RunMode is not { } want) return;
        if (c.Mode == want) return;
        var step = want switch
        {
            R.GameMode.Combat => R.CampaignMachine.StartFight(c),
            R.GameMode.LevelResult => R.CampaignMachine.EndLevel(c),
            _ => R.CampaignMachine.EndFight(c),
        };
        if (step.Ok) _s.Campaign = step.State;
        else _log.LogWarning("Session {Player}: campaign could not go from {From} to {To}", PlayerId, c.Mode, want);
    }

    /// <summary>Picks up what the player left (a restart, a crash, a reload): the level at its last checkpoint, back on the map, or the campaign between levels. Nothing stored leaves memory as it is.</summary>
    private void ResumeLevel()
    {
        if (_saves.Load() is not { } found) return;
        (_s.Party, _s.Level, _s.Campaign, _s.Dungeon) = (found.Party, found.Level, found.Campaign, found.Run);
        SyncCampaign();
    }

    /// <summary>Recruits the first hero of a world with no party (M5.2): the party is that one hero at level 1 and stands on the world map. Heroes who join later come with the prologue (M5.4).</summary>
    private void OnCreateHero(CreateHeroCmd c)
    {
        if (_s.Party is not null || _s.Campaign is not null || _s.Dungeon is not null || _combat.Current is not null)
        {
            _out.Fail(c.Seq, "HasParty");
            return;
        }
        var (pick, problem) = HeroOptions.Read(c.Pick);
        if (pick is null)
        {
            _out.Fail(c.Seq, problem);
            return;
        }
        var party = new PartySpec([Content.HeroCreation.Entry(pick)]);
        Commit(Armory.Ensure(R.CampaignState.New(1), party), party);   // the loadout keeps the attributes the hero was made with
        _s.Level = new LevelSpec(1);
        _s.FeePaid = 0;
        _log.LogInformation("Session {Player}: hero {Name} recruited", PlayerId, pick.Name);
        _out.Ok(c.Seq);
        _screen.SendCurrent(c.Seq);
    }

    /// <summary>A new game (M5.1): the player's world is thrown away, in memory and in the store. The client has asked the player to confirm.</summary>
    private void OnNewGame(long seq)
    {
        _saves.Delete();
        DropEverything();
        (_s.Campaign, _s.Party, _s.Level) = (null, null, null);
        _s.FeePaid = 0;
        _log.LogInformation("Session {Player}: new game, the world was deleted", PlayerId);
        _out.Ok(seq);
    }

    private void DropEverything()
    {
        _combat.Drop();
        _s.Dungeon?.Fight?.Dispose();
        _s.Dungeon = null;
    }

    /// <summary>Writes the run's last checkpoint when it is newer than the one stored.</summary>
    private void Checkpoint()
    {
        if (_s.Dungeon is null || _s.Party is null || _s.Level is null || !_saves.IsBehind(_s.Dungeon)) return;
        SyncCampaign();
        _saves.Checkpoint(_s.Dungeon, _s.Party, _s.Level, _s.Campaign);
    }

    private void OnDungeonCommand(ClientMessage msg)
    {
        if (_s.Dungeon is null || _combat.Current is not null || _s.Dungeon.Phase != R.DungeonPhase.Map)
        {
            _out.Refuse(msg.Seq, _s.Dungeon is null ? "NoLevel" : "WrongMode", _screen.ModeName());
            return;
        }
        var d = _s.Dungeon;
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

        _out.Send(new CommandResult(_out.Next(), msg.Seq, result.Ok, result.Ok ? null : result.Refusal.ToString(), result.Ok ? null : result.Detail ?? (done > 0 ? $"done {done}" : null)));
        if (!result.Ok && done == 0) return;

        Checkpoint();
        if (d.Phase == R.DungeonPhase.Fight)
        {
            _combat.Start(d.Fight!, d, 0);
        }
        else _out.Send(_screen.Dungeon(d, 0));
    }

    /// <summary>The facts of the gate warning: only on the map, with an open boss door next to the party, on a final-boss level.</summary>
    private void OnBossWarning(long seq)
    {
        if (_s.Dungeon is not { Phase: R.DungeonPhase.Map } d || _combat.Current is not null || !d.Config.FinalBoss || !d.BossDoorOpen || !d.Map.Neighbours(d.Here).Any(r => r.Kind == R.RoomKind.Boss))
        {
            _out.Refuse(seq, "NoBossWarning", _screen.ModeName());
            return;
        }
        _out.Send(Wire.BossWarning(d, _out.Next(), seq));
    }

    /// <summary>Leaves the finished fight for the map or the level result; leaves the result for the menu.</summary>
    private void OnContinue(long seq)
    {
        if (_combat.Current is { IsOver: true })
        {
            _combat.Drop();
            SyncCampaign();
            _out.Ok(seq);
            if (_s.Dungeon is not null) _out.Send(_screen.Dungeon(_s.Dungeon, 0));
            return;
        }
        if (_combat.Current is null && _s.Dungeon is { Phase: R.DungeonPhase.Over } over && _s.Campaign is not null)
        {
            SyncCampaign();
            var outcome = new R.LevelOutcome(over.Config.Level, over.Result.End == R.EndState.Completed, over.KeptLoot, Enumerable.Range(0, over.PartySize).Select(over.Wounds).ToArray(), over.KeptEssence, over.RoomsCleared, Enumerable.Range(0, over.PartySize).Select(over.Xp).ToArray());   // what the result screen shows is what the party keeps, the prologue too (only Wounds and the visit fee wait for the temple)
            var step = R.CampaignMachine.Continue(_s.Campaign, outcome);
            if (!step.Ok) { _out.Refuse(seq, "CampaignRefused", step.Refusal.ToString()); return; }
            var (party, next) = (_s.Party!, Armory.Ensure(step.State, _s.Party!));   // the loadouts reach the new levels before a screen asks
            if (next.Mode == R.GameMode.HeroJoins) (party, next) = Armory.Join(party, next);   // nobody went up, so no level-up screen stands in between
            Commit(next, party);
            _s.Dungeon = null;
            _saves.EndRun();
            _out.Ok(seq);
            _screen.SendCurrent(0);
            return;
        }
        if (_combat.Current is null && _s.Dungeon is { Phase: R.DungeonPhase.Over })
        {
            _saves.SaveMenu(_s.Party!, _s.Level!);
            _s.Dungeon = null;
            _out.Ok(seq);
            return;
        }
        _out.Refuse(seq, "NothingToContinue", _screen.ModeName());
    }

    /// <summary>A fight of the level ended (the dungeon state has settled it): save the checkpoint and the combat log. The fight view stays until the player continues.</summary>
    private void AfterDungeonFight()
    {
        if (_s.Dungeon is not { } d) return;
        Checkpoint();
        _saves.LogFight(d);
    }

    private void Apply(R.Command cmd, long? replyTo)
    {
        if (_combat.Apply(cmd, replyTo, _s.Dungeon) && _s.Dungeon is { Phase: not R.DungeonPhase.Fight }) AfterDungeonFight();
        _combat.ArmTimeout();
    }
}
