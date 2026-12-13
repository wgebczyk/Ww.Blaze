using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Avalonia.Text;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Which part of a turn the player is in (plan M2.10): nothing chosen, picking a square to walk to, picking the target of a power, or picking where an area goes.</summary>
public enum CombatMode { Idle, Move, Target, PlaceArea }

/// <summary>
/// The live combat screen's logic: it turns what <c>Client.Core</c> mirrors into the plain models the controls draw, and the player's clicks into commands
/// (architecture 8: view models depend on Client.Core, never on the socket). It holds no rules: what is legal and what an attack would do come from the server's
/// legal-actions and preview answers; hovering a square only looks into the answer already received.
/// <para>Rhythm: every action goes through <see cref="Run"/> (one at a time); after a command the presenter asks for the legal actions, which flushes the events the command
/// caused, plays them one by one (with <see cref="Playback"/> between, for the animation) and then shows the new state of the turn.</para>
/// </summary>
public sealed class CombatPresenter : ICombatActions
{
    private const string IconMelee = "M4 20 L16 8 M14 4 V10 M11 7 H17 M19 14 V18 M17 16 H21";
    private const string IconRanged = "M4 20 C10 22 12 14 18 16 C22 17 22 10 20 7 M20 7 L17 9 M20 7 L22 10";
    private const string IconArea = "M12 3 V8 M12 16 V21 M3 12 H8 M16 12 H21 M6 6 L9.5 9.5 M14.5 14.5 L18 18 M18 6 L14.5 9.5 M9.5 14.5 L6 18 M10 12 a2 2 0 1 0 4 0 a2 2 0 1 0 -4 0";
    private const string IconClose = "M12 3 V21 M4.2 7.5 L19.8 16.5 M4.2 16.5 L19.8 7.5";
    public const int MaxPowers = 6;
    private const int MaxLogRows = 14;

    private readonly GameClient _client;
    private readonly Random _seeds;
    private CatalogDto? _catalog => _client.Catalog;     // fetched again by the client when the server's content changes

    // what the server last told us about the hero's turn; what the player is choosing is in _t
    private LegalActionsReply? _legal;
    private readonly CombatTargeting _t = new();
    private IReadOnlyList<AuraZoneDto>? _auras;
    private bool _showAuras;
    private int _turnToken;

    private readonly CombatLog _log;

    // one operation at a time
    private readonly UiCommand _ui;
    private int _level = 5;
    private string _preset = "default";

    public CombatPresenter(GameClient client, int? seed = null)
    {
        _ui = new UiCommand(n => Notice = n, () => Changed?.Invoke());
        _log = new CombatLog(AttackName, ReactionName);
        _client = client;
        _seeds = seed is { } s ? new Random(s) : new Random();
        client.Player.Played += _log.Played;
        client.Player.History += _log.Played;   // what happened before the fight's first snapshot goes to the log too
        client.Player.Reset += _ => { _log.Clear(); _t.Mode = CombatMode.Idle; _t.Aimed = null; };
    }

    public CombatMode Mode => _t.Mode;

    /// <summary>True when the fights belong to a dungeon level (M3.5): the result overlay's button then leaves the fight for the map (<c>ContinueCmd</c>) instead of starting a sandbox fight.</summary>
    public bool LevelMode { get; set; }

    /// <summary>The server put the player in a fight (a combat snapshot arrived): flush its events into the mirror and show the turn.</summary>
    public Task AttachAsync() => Run(Sync);

    /// <summary>Time shown between two events (the animation hook; zero in tests).</summary>
    public TimeSpan Playback { get; set; } = TimeSpan.Zero;

    /// <summary>The last thing the server refused or a failure, shown above the log until the next action.</summary>
    public string? Notice { get; private set; }

    public CombatState? State => _client.Player.State;

    /// <summary>The whole screen changed (a new model is ready).</summary>
    public event Action? Changed;

    /// <summary>Only what the grid draws changed (the pointer moved over another square).</summary>
    public event Action? GridChanged;

    // ------------------------------------------------------------------------------------------------ running

    private Task Run(Func<Task> op) => _ui.RunAsync(op);

    /// <summary>Completes when no operation is running (tests, and the poll).</summary>
    public Task WhenIdleAsync() => _ui.WhenIdleAsync();

    /// <summary>Connects (a device token is registered on first use), loads the catalog and asks for a sandbox fight when the server has none for this player.</summary>
    public Task StartAsync(int level, string preset, bool sandbox) => Run(async () =>
    {
        _level = level; _preset = preset;
        await _client.GetCatalogAsync();
        var welcome = await _client.ConnectAsync();
        if (welcome.Mode == WireModes.Menu && sandbox) await StartSandbox();
        else await Sync();
    });

    private async Task StartSandbox()
    {
        long seed = _seeds.Next(1, int.MaxValue);
        var reply = await _client.RequestAsync(q => new StartSandboxEncounter(q, _level, _preset, seed));
        if (reply is Refused r) { Notice = $"The server refused the fight: {r.Reason}."; return; }
        Notice = null;
        _legal = null; _t.Clear();
        await Sync();
    }

    /// <summary>The poll of the running app: events the server sent on its own (a reaction that timed out) are played.</summary>
    public Task PollAsync() => !_ui.Busy && _client.Player.Waiting > 0 ? Run(Sync) : Task.CompletedTask;

    /// <summary>Asks for the legal actions (which also flushes every event sent before the answer), plays the events and keeps the answer.</summary>
    private async Task Sync()
    {
        _legal = null;
        var reply = await _client.RequestAsync(q => new LegalActionsQuery(q));
        await DrainAsync();
        _legal = reply as LegalActionsReply;
        if (State is not { IsOver: false } st) { _t.Mode = CombatMode.Idle; _t.Aimed = null; return; }
        if (st.TurnToken != _turnToken)
        {
            _turnToken = st.TurnToken;
            var prevInspected = _t.InspectedUnit;
            _t.Clear();
            if (prevInspected is { Id: var pid } && st.Units.FirstOrDefault(u => u.Id == pid && u.Alive) is { } unit
                && await _client.RequestAsync(q => new InspectEnemyMoveQuery(q, unit.Id, RollIfNeeded: false)) is EnemyMovePreviewReply inspected
                && inspected.Passed)
            {
                _t.InspectedUnit = (unit.Id, unit.IsHero, inspected.Tiles);
            }
        }
        if (_showAuras) _auras = (await _client.RequestAsync(q => new AuraZonesQuery(q)) as AuraZonesReply)?.Zones;
    }

    /// <summary>Plays the events one by one (the log takes each from the player's Played event), with <see cref="Playback"/> between them for the animation.</summary>
    private async Task DrainAsync()
    {
        while (_client.Player.Step() is not null)
        {
            Changed?.Invoke();
            if (Playback > TimeSpan.Zero) await Task.Delay(Playback);
        }
    }

    // ------------------------------------------------------------------------------------------------ actions

    public void MoveClicked()
    {
        if (!CanAct) return;
        if (Mode == CombatMode.Move) { CancelClicked(); return; }
        if (!MoveButtonOn()) return;
        bool canDash = _legal?.CanDash == true;
        _ = Run(async () =>
        {
            Notice = null;
            if (await _client.RequestAsync(q => new PreviewMoveQuery(q)) is not MovePreviewReply move) return;
            var dash = canDash ? await _client.RequestAsync(q => new PreviewMoveQuery(q, null, true)) as MovePreviewReply : null;
            _t.StartMove(move, dash);
        });
    }

    public void PowerClicked(int number)
    {
        if (!CanAct || _legal is null || number < 1 || number > Math.Min(MaxPowers, _legal.Powers.Count)) return;
        var slot = _legal.Powers[number - 1];
        if (_t.PowerSlot?.AttackId == slot.AttackId) { CancelClicked(); return; }
        if (!slot.Usable) { Notice = $"{slot.Name} cannot be used now ({Words(slot.WhyNot)})."; Changed?.Invoke(); return; }
        _ = Run(async () =>
        {
            Notice = null;
            if (await _client.RequestAsync(q => new PreviewPowerQuery(q, slot.AttackId)) is not PowerPreviewReply preview) return;
            if (!preview.Usable) { Notice = $"{slot.Name} cannot be used now ({Words(preview.WhyNot)})."; return; }
            if (!_t.StartPower(slot, preview)) Notice = $"{slot.Name}: nothing to aim at from here.";
        });
    }

    public void TileHovered(int col, int row)
    {
        if (!_t.HoverAt(col, row)) return;
        GridChanged?.Invoke();
        if (_t.DropStaleApproach()) TargetsChanged?.Invoke();
        // a creature or a square the power cannot be aimed at from here: ask where the hero could walk to use it
        if (State is { } st && _t.ApproachWanted(st) is { } sq) _ = AskApproachAsync(_t.PowerSlot!.AttackId, sq);
        else if (_t.Mode == CombatMode.Idle && CanAct && State is { } idleSt)
        {
            if (idleSt.Units.FirstOrDefault(u => u.Alive && u.Pos == new Square(col, row)) is { } unit)
            {
                if (_t.HoveredUnit?.Id != unit.Id) _ = HoverUnitMoveAsync(unit);
            }
            else if (_t.HoveredUnit is not null)
            {
                _t.HoveredUnit = null;
                GridChanged?.Invoke();
            }
        }
    }

    private async Task HoverUnitMoveAsync(UnitState unit)
    {
        try
        {
            if (await _client.RequestAsync(q => new InspectEnemyMoveQuery(q, unit.Id, RollIfNeeded: false)) is not EnemyMovePreviewReply reply) return;
            if (_t.Hover != (unit.Pos.X, unit.Pos.Y) || _t.Mode != CombatMode.Idle) return;
            _t.HoveredUnit = reply.Passed ? (unit.Id, unit.IsHero, reply.Tiles) : null;
            GridChanged?.Invoke();
        }
        catch { }
    }

    private async Task AskApproachAsync(string attack, Square sq)
    {
        try
        {
            if (await _client.RequestAsync(q => new PreviewApproachQuery(q, attack, sq)) is not ApproachPreviewReply reply) return;
            if (reply.Tiles.Count > 0) _t.ApproachMove = await _client.RequestAsync(q => new PreviewMoveQuery(q)) as MovePreviewReply;   // the walking paths to draw
            if (_t.ApproachArrived(attack, sq, reply)) TargetsChanged?.Invoke();
        }
        catch (Exception e) { Notice = UiCommand.Describe(e); }      // a hover is not an operation: a failure only shows, it stops nothing
    }

    /// <summary>The panel text and the grid changed because of what the pointer rests on (not the fight): refresh them in place.</summary>
    public event Action? TargetsChanged;

    public TargetsModel? BuildTargetsModel() => BuildTargets();

    public void TileClicked(int col, int row)
    {
        if (!CanAct || State is not { } st) return;
        if (_t.Mode == CombatMode.Idle)
        {
            var sq = new Square(col, row);
            if (st.Units.FirstOrDefault(u => u.Alive && u.Pos == sq) is { } unit && unit.Id != _t.InspectedUnit?.Id)
                InspectUnit(unit);
            else if (_t.InspectedUnit is not null)
            {
                _t.InspectedUnit = null;
                GridChanged?.Invoke();
            }
            return;
        }
        switch (_t.Click(st.Units, new Square(col, row), out var path))
        {
            case TileClick.Walk: _ = Command(q => new MoveCmd(q, path!)); break;
            case TileClick.Dash: _ = Command(q => new MoveCmd(q, path!, null, true)); break;
            case TileClick.Aimed or TileClick.FarPicked: Changed?.Invoke(); break;
            case TileClick.StandChosen: TargetsChanged?.Invoke(); break;
        }
    }

    private void InspectUnit(UnitState unit) => _ = Run(async () =>
    {
        var msg = await _client.RequestAsync(q => new InspectEnemyMoveQuery(q, unit.Id));
        if (msg is Refused r) { Notice = $"Cannot inspect unit: {Words(r.Reason)}."; return; }
        if (msg is not EnemyMovePreviewReply reply) return;
        if (unit.IsHero) { _t.InspectedUnit = (unit.Id, true, reply.Tiles); return; }

        if (!reply.AlreadyChecked)
        {
            string actorName = State is { Actor: { } a } st ? DisplayName(st.Unit(a).Name) : "Hero";
            _log.AddPerception(actorName, DisplayName(unit.Name), reply.Passed, reply.Roll, reply.Bonus, reply.Dc);
        }
        _t.InspectedUnit = reply.Passed ? (unit.Id, false, reply.Tiles) : null;
        Notice = reply.Passed ? null : "Cannot read enemy movement this turn.";
    });

    /// <summary>Confirm on an out-of-reach target: walk to the chosen square, then use the power from there.</summary>
    private void ConfirmFar()
    {
        if (!CanAct || State is not { } st || _t.FarPlan(st) is not { } plan) return;
        string shape = _t.Power!.Shape;
        _ = Run(async () =>
        {
            Notice = null;
            if (await _client.RequestAsync(q => new PreviewMoveQuery(q)) is not MovePreviewReply move || CombatTargeting.PathIn(move, plan.Stand) is not { } path) Notice = "That square can no longer be reached.";
            else if (!(await _client.CommandAsync(q => new MoveCmd(q, path))).Ok) Notice = "The move was not allowed.";
            else if (await FarUse(shape, plan.AttackId, plan.Unit, plan.Origin, plan.At) is { Ok: false } used) Notice = $"Moved, but the power was not allowed: {Words(used.Refusal)}.";
            _t.Clear();
            await Sync();
        });
    }

    /// <summary>Uses the power after the walk. A burst needs no aim; a blast needs the square it starts from, found now that the hero has moved.</summary>
    private async Task<CommandResult> FarUse(string shape, string id, int? unit, Square? origin, Square at)
    {
        if (shape == "blast" && State is { } st && st.Units.FirstOrDefault(u => u.Alive && u.Pos == at) is { } target
            && await _client.RequestAsync(q => new PreviewPowerQuery(q, id)) is PowerPreviewReply now)
        {
            if (CombatTargeting.BestBlast(now, target.Id) is not { } best) return new CommandResult(0, 0, false, "NoTarget");
            origin = best.Origin;
        }
        return await _client.CommandAsync(q => new UsePowerCmd(q, id, unit, origin));
    }

    public void ConfirmClicked()
    {
        if (_t.FarSel is not null) { ConfirmFar(); return; }
        if (!CanAct || _t.PowerSlot is null || _t.Aimed is not { Valid: true } o) return;
        string id = _t.PowerSlot.AttackId;
        _ = Command(q => new UsePowerCmd(q, id, o.Target, o.Origin));
    }

    public void CancelClicked()
    {
        _t.Cancel();
        Changed?.Invoke();
    }

    public void SurgeClicked() { if (CanAct && _legal is { CanSurge: true }) _ = Command(q => new UseSurgeCmd(q)); }
    public void EndTurnClicked() { if (CanAct) _ = Command(q => new EndTurnCmd(q)); }

    public void ReactClicked()
    {
        if (State?.Pending is { } p) _ = Command(q => new ReactCmd(q, p.Reactor, p.ReactionId));
    }

    public void PassClicked()
    {
        if (State?.Pending is not null) _ = Command(q => new DeclineCmd(q));
    }

    public void NewFightClicked()
    {
        if (State is not { IsOver: true }) return;
        if (LevelMode) ContinueClicked();
        else _ = Run(StartSandbox);
    }

    /// <summary>Leaves the finished fight for the dungeon map or the level result; the server answers with a dungeon snapshot.</summary>
    private void ContinueClicked() => _ = Run(async () =>
    {
        var result = await _client.CommandAsync(q => new ContinueCmd(q));
        await _client.FlushAsync();
        Notice = result.Ok ? null : $"Not allowed: {Words(result.Refusal)}.";
    });

    public void AurasToggled()
    {
        _showAuras = !_showAuras;
        if (!_showAuras) { Changed?.Invoke(); return; }
        _ = Run(async () => _auras = (await _client.RequestAsync(q => new AuraZonesQuery(q)) as AuraZonesReply)?.Zones);
    }

    /// <summary>True when the player may act: a hero waits for a command, nothing is being played or sent and no prompt is open.</summary>
    public bool CanAct => !_ui.Busy && State is { IsOver: false, Pending: null } && _legal is not null;

    private Task Command(Func<long, ClientMessage> make) => Run(async () =>
    {
        Notice = null;
        var result = await _client.CommandAsync(make);
        if (!result.Ok) Notice = $"Not allowed: {Words(result.Refusal)}{(result.Detail is null ? "" : " (" + result.Detail + ")")}.";
        _t.Clear();
        await Sync();
    });

    private static string Words(string? refusal) => string.IsNullOrEmpty(refusal) ? "refused" : System.Text.RegularExpressions.Regex.Replace(refusal, "(?<!^)([A-Z])", " $1").ToLowerInvariant();

    // ------------------------------------------------------------------------------------------------ names

    /// <summary>The engine's placeholder names ("Dwarf Duelist L5 (Balanced)", "Brute L5") without the level and build tags; the real names come with the content pass (M5.7).</summary>
    public static string DisplayName(string name) =>
        System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(name, @"\s*\([^)]*\)", ""), @"\s+L\d+$", "").Trim();

    internal static string NameOf(CombatState st, int? id) => id is { } i && st.Units.Any(u => u.Id == i) ? DisplayName(st.Unit(i).Name) : "someone";

    private string AttackName(string id) =>
        _catalog?.Classes.SelectMany(c => c.Powers).FirstOrDefault(p => p.Id == id)?.Name
        ?? string.Join(' ', System.Text.RegularExpressions.Regex.Replace(id, @"-\d+$", "").Split('-', '.').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));

    private string ReactionName(string id) =>
        _catalog?.Passives.FirstOrDefault(p => p.Id == id)?.Name ?? string.Join(' ', id.Split('-').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));

    // ------------------------------------------------------------------------------------------------ models

    // a hero's name, kind and colour come from HeroView (plan M7.1); the hero's combat id is their party position
    private static string ShortName(UnitState u) => HeroView.ShortName(u.Name);
    private static string Letter(UnitState u) => HeroView.Letter(u.Name);
    private static string Tint(CombatState st, UnitState u) => HeroView.Tint(u.Id);

    public TopBarModel BuildTopBar()
    {
        // the fight's place: the dungeon and floor it is on; a lone test fight has none
        return new TopBarModel(LevelMode && _client.Dungeon is { Dungeon.Length: > 0 } d ? $"{d.Dungeon} / {Text.Words.Floor(d.Floor, d.Floors)} / Fight" : "Fight");
    }

    public PartyRailModel BuildRail()
    {
        if (State is not { } st) return new PartyRailModel(_level, [], new RailFooterModel("Round", "-"));
        var heroes = st.Units.Where(u => u.IsHero).OrderBy(u => u.Id).Select(u => new HeroTileModel(ShortName(u), HeroView.Kind(u.RaceId, u.ClassId), u.Level, u.Hp, u.MaxHp, 0,
            u.Statuses.Select(s => Enum.TryParse<StatusKind>(s, out var k) ? (StatusKind?)k : null).Where(k => k is not null).Select(k => k!.Value).Distinct().ToArray(),
            Tint(st, u), st.Actor == u.Id)).ToList();
        return new PartyRailModel(heroes.FirstOrDefault()?.Level ?? _level, heroes, new RailFooterModel("Surge pool", $"{st.SurgesLeft ?? 0}"));
    }

    public CombatScreenModel BuildScreen()
    {
        var st = State;
        // the dock head names the room and its place, with this floor's loot and essence (board P2Room); a lone test fight has no dungeon
        var d = LevelMode ? _client.Dungeon : null;
        string room = d?.Map.Rooms.FirstOrDefault(r => r.HasParty)?.Kind is { } kind ? UiStrings.Get($"room.{(kind == "corridor" ? "hall" : kind)}.name") : "Fight";
        string? place = d is { Dungeon.Length: > 0 } ? $"{d.Dungeon} · {Text.Words.Floor(d.Floor, d.Floors)}" : null;
        return new CombatScreenModel(
            st?.Round ?? 1, room, BuildTurnBar(), BuildGrid(), BuildTargets(), new CombatLogModel(_log.Round, _log.Rows.TakeLast(MaxLogRows).ToArray()),
            BuildReaction(), BuildResult(), Notice, BuildInitiative(), place, LevelMode ? XpKit.Warning(_client.Dungeon?.Xp) : null,
            d is null ? null : (int)Math.Round(d.Loot), d is null ? null : (int)Math.Round(d.Essence));
    }

    private TurnBarModel BuildTurnBar()
    {
        var st = State;
        var hero = st?.Actor is { } a ? st.Unit(a) : null;
        string? lostTitle = null, lostText = null;
        if (st is null) { lostTitle = "Connecting"; lostText = "Waiting for the server."; }
        else if (st.IsOver) { lostTitle = "Fight over"; lostText = st.Outcome == "HeroesWin" ? "The party won." : "The party fell."; }
        else if (st.Pending is { } p) { lostTitle = "Reaction"; lostText = "Waiting for a choice."; }   // who may react is said in the dialog (V11)
        else if (hero is null || _legal is null) { lostTitle = "Enemy turn"; lostText = "Waiting for the monsters."; }

        var chipReady = ActionChipState.Ready; var used = ActionChipState.Used;
        var powers = new List<PowerSlotModel>();
        ActionChipState move = used, standard = used, minor = ActionChipState.Unavailable, reaction = hero?.ReactionSpent == true ? used : chipReady;
        if (_legal is { } l)
        {
            standard = l.Powers.Any(p => !p.Minor && p.Usable) || l.CanSurge ? chipReady : used;
            move = WalkSpent() ? used : chipReady;
            minor = l.Powers.Any(p => p.Minor) ? (l.Powers.Any(p => p.Minor && p.Usable) ? chipReady : used) : ActionChipState.Unavailable;
            for (int i = 0; i < Math.Min(MaxPowers, l.Powers.Count); i++)
            {
                var p = l.Powers[i];
                int n = i + 1;
                var state = _t.PowerSlot?.AttackId == p.AttackId ? PowerSlotState.Selected : p.Usable ? PowerSlotState.Available : PowerSlotState.Used;
                var cat = _catalog?.Classes.SelectMany(c => c.Powers).FirstOrDefault(c => c.Id == p.AttackId);
                UiStrings.Set($"live.power.{n}.tip", $"{Humanize(p.Name)}: {hero?.Attacks?.FirstOrDefault(x => x.Id == p.AttackId)?.Text ?? cat?.Description ?? p.Kind}" + (p.Runes is { Count: > 0 } held ? $" Runes: {string.Join(", ", held.Select(RuneLabel))}." : ""));
                if (!p.Usable) UiStrings.Set($"live.power.{n}.detail", $"Cannot be used now: {Words(p.WhyNot)}.");
                else UiStrings.Remove($"live.power.{n}.detail");          // the slot id is reused by every hero and turn: no stale reason
                powers.Add(new PowerSlotModel(n, p.Kind switch { "Melee" => IconMelee, "Ranged" => IconRanged, "Area" => IconArea, _ => IconClose }, state, p.Sockets, p.Runes?.Count ?? 0, $"live.power.{n}", UseCard: true, Label: Humanize(p.Name), Icon: Controls.PowerIcons.Find(p.AttackId, p.Name)));
            }
        }
        return new TurnBarModel(hero is null ? "?" : Letter(hero), hero is null || st is null ? Palette.Hex.NoHero : Tint(st, hero), move, standard, minor, reaction, powers,
            _legal?.CanSurge == true, st?.SurgesLeft ?? 0, lostTitle, lostText, _legal is null || MoveButtonOn(),
            hero is null ? null : new HeroBarModel(ShortName(hero), HeroView.Identity(hero.RaceId, hero.ClassId, hero.Level), hero.Hp, hero.MaxHp, 0, _legal?.SpeedLeft));
    }

    /// <summary>The Move action is spent: no speed left, or the hero has walked and then used the standard action (the turn bar strikes Move out and the button is off).</summary>
    private bool WalkSpent()
    {
        if (_legal is not { } l || State is not { } st || st.Actor is not { } a) return true;
        bool standardLeft = l.Powers.Any(p => !p.Minor && p.Usable) || l.CanSurge;
        return !l.CanMove || l.SpeedLeft <= 0 || (l.SpeedLeft < st.Unit(a).Speed && !standardLeft);
    }

    /// <summary>The Move button works: there is walking left, or the standard action can buy a second move (a dash).</summary>
    private bool MoveButtonOn() => !WalkSpent() || _legal?.CanDash == true;

    private InitiativeModel? BuildInitiative()
    {
        if (State is not { } st || st.Initiative.Count == 0) return null;
        int owner = st.TurnOwner is { } o ? st.Initiative.ToList().IndexOf(o) : -1;
        var tokens = new List<InitiativeTokenModel>();
        for (int i = 0; i < st.Initiative.Count; i++)
        {
            var u = st.Unit(st.Initiative[i]);
            if (!u.Alive) continue;
            var state = owner < 0 || i > owner ? InitiativeState.Waiting : i == owner ? InitiativeState.Acting : InitiativeState.Done;
            if (st.IsOver) state = InitiativeState.Waiting;
            // a creature with two actions (a boss) shows twice: it acts twice in its turn
            for (int a = 0; a < Math.Max(1, u.Actions); a++)
                tokens.Add(new InitiativeTokenModel(u.IsHero ? Letter(u) : "", u.IsHero ? Tint(st, u) : "", u.IsHero, state, DisplayName(u.Name)));
        }
        return new InitiativeModel(st.Round, tokens);
    }

    private ReactionPromptModel? BuildReaction()
    {
        if (State is not { Pending: { } p } st) return null;
        string situation = p.Trigger switch
        {
            "attack" => $"{NameOf(st, p.Attacker)} attacks {NameOf(st, p.Target)}{(p.D20 is { } d ? $" (d20 {d})" : "")}.",
            "move" => $"{NameOf(st, p.Attacker)} moves near {NameOf(st, p.Target)}.",
            _ => $"{NameOf(st, p.Target)} takes damage.",
        };
        return new ReactionPromptModel(NameOf(st, p.Reactor), ReactionName(p.ReactionId), situation);
    }

    private FightResultModel? BuildResult()
    {
        if (State is not { IsOver: true } st) return null;
        bool won = st.Outcome == "HeroesWin";
        string button = LevelMode ? "Continue" : "New fight";
        return won ? new FightResultModel(true, "Victory", $"The party wins in round {st.Round}.", button) : new FightResultModel(false, "Defeat", st.Outcome == "Draw" ? "Nobody is left standing." : $"The party falls in round {st.Round}.", button);
    }

    /// <summary>The Confirm word of the selected power ("Cast", "Smite"), from the server.</summary>
    private string Verb() => _t.PowerSlot?.Verb is { Length: > 0 } v ? v : "Use";

    private TargetsModel? BuildTargets()
    {
        if (State is not { } st || Mode is CombatMode.Idle or CombatMode.Move || _t.Power is not { } power) return null;
        if (_t.Aimed is not { } aimed)
        {
            string heading = Mode == CombatMode.PlaceArea ? "Choose where to aim" : "Choose a target";
            if (_t.ShownApproach() is { } ap)
            {
                var unit = st.Units.FirstOrDefault(u => u.Alive && u.Pos == ap.At);
                string name = unit is null ? "That square" : NameOf(st, unit.Id);
                string verb = Verb();
                if (_t.FarSel is not null && _t.FarStand is { } stand && ap.Tiles.FirstOrDefault(t => t.Pos == stand) is { } at)
                    return new TargetsModel("Walk, then use", [new TargetRowModel(name, "Out of reach from here", true, at.Cost.ToString())], true, $"Move and {verb.ToLowerInvariant()}", $"Move {at.Cost} / {ap.Budget}, then {verb.ToLowerInvariant()}. Click another green square to stand elsewhere.");
                string text = ap.Tiles.Count > 0
                    ? $"Range {ap.Range}. Click to walk: the nearest square costs {ap.Tiles.Where(t => t.Cost > 0).Min(t => t.Cost)} of your {ap.Budget} move."
                    : $"{ap.Short} more square{(ap.Short == 1 ? "" : "s")} than your {ap.Budget} move covers (range {ap.Range}).";
                return new TargetsModel(ap.Tiles.Count > 0 ? $"Out of reach: click to walk {ap.Tiles.Where(t => t.Cost > 0).Min(t => t.Cost)} and use" : "Out of reach this turn", [new TargetRowModel(name, "Out of reach from here", false, ap.Tiles.Count > 0 ? ap.Tiles.Where(t => t.Cost > 0).Min(t => t.Cost).ToString() : "—")], false, verb, text);
            }
            return new TargetsModel(heading, [], false, Verb());
        }
        var rows = aimed.Affected.Select(a => new TargetRowModel(NameOf(st, a.Unit),
            a.LineOfSight ? $"{(int)Math.Round(a.HitChance * 100)}% to hit, {(a.DamageMin == a.DamageMax ? a.DamageMin.ToString() : a.DamageMin + "-" + a.DamageMax)} damage" : "no line of sight", a.LineOfSight,
            a.LineOfSight ? $"{(int)Math.Round(a.HitChance * 100)}%" : "—")).ToArray();
        // the map labels say each target's chance; the box says one line: how many (V10)
        int seen = rows.Count(r => r.HasLineOfSight), hidden = rows.Length - seen;
        string note = rows.Length == 0 ? "Nobody in the area." : $"{seen} target{(seen == 1 ? "" : "s")}" + (hidden > 0 ? $", {hidden} hidden." : ".");
        return new TargetsModel(power.Shape == "single" ? "Target" : "Targets in the area", rows, aimed.Valid && aimed.Affected.Any(a => a.LineOfSight), Verb(), note);
    }

    // ------------------------------------------------------------------------------------------------ the grid

    private static (int Col, int Row) Drawn(Square s) => (s.X + 1, s.Y + 1);

    // ---- cards (the creature on the map, the power in the turn bar)

    /// <summary>The unit standing on a drawn grid square (the ring counts as one square), or null.</summary>
    public int? UnitIdAtDrawn(int col, int row) => State is { } st ? st.Units.FirstOrDefault(u => u.Alive && Drawn(u.Pos) == (col, row))?.Id : null;

    private static string RuneLabel(RuneDto r) => $"{r.Name} {new[] { "", "I", "II", "III", "IV", "V", "VI" }[Math.Clamp(r.Tier, 0, 6)]}".Trim();

    private static string Humanize(string id)
    {
        var last = id.Split('.').Last().Replace('-', ' ');
        last = System.Text.RegularExpressions.Regex.Replace(last, @"\s*\d+$", "");   // "basic-melee-1" is the basic melee attack
        return last.Length == 0 ? id : char.ToUpperInvariant(last[0]) + last[1..];
    }

    private static string IconFor(string kind) => kind switch { "Melee" => IconMelee, "Ranged" => IconRanged, "Area" => IconArea, _ => IconClose };

    private static string Shape(UnitAttackDto a) => a.Kind switch
    {
        "Melee" => "Melee",
        "Ranged" => $"Ranged {a.Range}",
        "Area" => $"Area burst {a.Radius} within {a.Range}",
        _ => $"Close {a.Range}",
    };

    private static string Usage(UnitAttackDto a) => Text.Words.Usage(a.Usage);

    /// <summary>A creature's or a hero's card: the numbers the server sent for the unit (HP now, defenses, speed, passives, its attacks), the chance its basic attack has against each hero on base defenses.</summary>
    public CreatureCardModel? CreatureCard(int unitId, CardView view, double wait)
    {
        if (State is not { } st || st.Units.FirstOrDefault(u => u.Id == unitId) is not { } u) return null;
        string id = u.DefinitionId;
        var tier = id.EndsWith(".final", StringComparison.Ordinal) ? CreatureTier.FinalBoss : id.Contains(".boss", StringComparison.Ordinal) ? CreatureTier.LevelBoss : CreatureTier.Regular;
        string subtitle = u.IsHero ? HeroView.Identity(u.RaceId, u.ClassId, u.Level) : $"Level {u.Level}, {Humanize(id.Contains('.') ? id[(id.IndexOf('.') + 1)..] : id)}";
        var traits = u.Passives.Select(p => new CreatureTrait(ReactionName(p), "")).ToList();
        var attacks = u.Attacks.Select(a =>
        {
            var tags = new List<CardTag> { new(Usage(a), a.Usage == "AtWill" ? TagKind.Plain : TagKind.Encounter), new(Shape(a)) };
            if (a.Minor) tags.Add(new CardTag("Minor"));
            string text = $"{(a.AttackBonus >= 0 ? "+" : "−")}{Math.Abs(a.AttackBonus)} vs {Defence(a.Defense)}" + (a.Damage > 0 ? $", {a.Damage} damage" : "");
            return new CreatureAbility(Humanize(a.Name), tags, text, IconFor(a.Kind), a.Usage != "AtWill", u.IsHero ? Controls.PowerIcons.Find(a.Id, a.PowerId, a.Name) : null);
        }).ToList();

        // what its basic attack would roll against each hero's base defense (d20, a 20 always hits and a 1 always misses)
        var threat = new List<int>();
        var letters = new List<string>();
        if (!u.IsHero && (u.Attacks.FirstOrDefault(a => a.Basic) ?? u.Attacks.FirstOrDefault()) is { } basic)
            foreach (var h in st.Units.Where(x => x.IsHero).OrderBy(x => x.Id))
            {
                int def = basic.Defense switch { "Fortitude" => h.Defenses.Fortitude, "Reflex" => h.Defenses.Reflex, "Will" => h.Defenses.Will, _ => h.Defenses.ArmorClass };
                threat.Add((int)Math.Round(Math.Clamp((21 - (def - basic.AttackBonus)) / 20.0, 0.05, 0.95) * 100));
                letters.Add(Letter(h));
            }
        var effects = u.Statuses.Select(x => x.ToLowerInvariant()).Concat(u.Ongoing.Select(o => $"ongoing {o.Value}")).ToList();
        return new CreatureCardModel(tier, DisplayName(u.Name), subtitle, u.Hp, u.MaxHp, u.Defenses.ArmorClass, u.Defenses.Fortitude, u.Defenses.Reflex, u.Defenses.Will, u.Speed, traits, attacks, [], threat,
            view, false, wait, effects.Count == 0 ? "none" : string.Join(", ", effects), letters,
            u.Statuses.Select(x => Enum.TryParse<StatusKind>(x, true, out var k) ? (StatusKind?)k : null).OfType<StatusKind>().Distinct().ToList(),
            Known: u.Known);
    }

    private static string Defence(string d) => d switch { "ArmorClass" => "AC", "Fortitude" => "Fortitude", "Reflex" => "Reflex", "Will" => "Will", var o => o };

    /// <summary>The card of the power in a turn bar slot (1 to 6) of the hero acting: what it is, the numbers the server gave for it and its text, or null when there is no such power.</summary>
    public PowerCardModel? PowerCard(int slot, CardView view, double wait)
    {
        if (State is not { Actor: { } actor } st || _legal is not { } l || slot < 1 || slot > l.Powers.Count) return null;
        var p = l.Powers[slot - 1];
        var hero = st.Unit(actor);
        var a = hero.Attacks.FirstOrDefault(x => x.Id == p.AttackId);
        string name = Humanize(p.Name);
        string subtitle = $"{HeroView.Kind(null, hero.ClassId)} {Text.Words.Usage(p.Usage).ToLowerInvariant()} power, level {hero.Level}";
        var chips = new List<CardTag> { new(a is null ? Text.Words.Usage(p.Usage) : Usage(a), p.Usage == "AtWill" ? TagKind.Plain : TagKind.Encounter) };
        var stats = new List<CardStat>();
        string effect = p.Usable ? "" : $"Cannot be used now: {Words(p.WhyNot)}. ";
        if (a is not null)
        {
            chips.Add(new CardTag(Shape(a)));
            chips.Add(new CardTag("vs " + Defence(a.Defense)));
            if (a.Minor) chips.Add(new CardTag("Minor action"));
            stats.Add(new CardStat("Attack", (a.AttackBonus >= 0 ? "+" : "−") + Math.Abs(a.AttackBonus)));
            if (a.Damage > 0) stats.Add(new CardStat("Damage", a.Damage.ToString()));
            stats.Add(new CardStat(a.Kind == "Area" ? "Area" : "Range", a.Kind == "Area" ? $"Burst {a.Radius}" : a.Range is { } rng ? rng.ToString() : "Melee"));
            effect += a.Text;
        }
        else effect += _catalog?.Classes.SelectMany(c => c.Powers).FirstOrDefault(c => c.Id == p.AttackId)?.Description ?? p.Kind;
        // the sockets of the power and the runes in them (campaign heroes)
        var sockets = new List<SocketModel>();
        foreach (var r in p.Runes ?? []) sockets.Add(new SocketModel(true, RuneLabel(r), r.Text));
        while (sockets.Count < p.Sockets) sockets.Add(new SocketModel(false, "Empty", ""));
        if (p.Runes is { Count: > 0 } held) effect += " " + string.Join(" ", held.Select(r => $"{RuneLabel(r)}: {r.Text}"));   // a socketed rune is part of the power
        return new PowerCardModel(name, subtitle, Tint(st, hero), IconFor(p.Kind), chips, stats, effect, sockets, "", "", "", view, false, wait, Controls.PowerIcons.Find(p.AttackId, p.Name));
    }

    /// <summary>A number that stays the same for the same room (its layout and its walls and rubble), on every run: it seeds the look of the floor tiles.</summary>
    private static int RoomSeed(Ww.Blaze.Protocol.MapDto map)
    {
        unchecked
        {
            int h = 17 + map.LayoutId * 31;
            foreach (var row in map.Rows) foreach (var ch in row) h = h * 31 + ch;
            return h;
        }
    }

    public CombatGridState BuildGrid()
    {
        if (State is not { } st) return new CombatGridState(18, 18);
        var map = st.Map;
        int n = map.Size, d = n + 2;
        var g = new CombatGridState(d, d) { Seed = RoomSeed(map) };
        for (int r = 0; r < d; r++)
            for (int c = 0; c < d; c++)
                g.Terrain[c, r] = g.IsPlayable(c, r) ? map.Rows[r - 1][c - 1] switch { '#' => Terrain.Wall, 'r' => Terrain.Rubble, _ => Terrain.Floor } : Terrain.Wall;
        foreach (var door in map.Doors)
            for (int i = 0; i < door.Width; i++)
            {
                int k = door.Offset + 1 + i;
                var (c, r) = door.Side switch { "north" => (k, 0), "south" => (k, d - 1), "east" => (d - 1, k), _ => (0, k) };
                g.Terrain[c, r] = Terrain.Door;
                if (door.Side == st.Entry) g.EntryDoors.Add((c, r));
            }

        if (_showAuras && _auras is not null)
            foreach (var z in _auras)
                foreach (var t in z.Tiles)
                {
                    var (c, r) = Drawn(t);
                    if (g.IsPlayable(c, r)) g.Overlays[c, r] |= z.Side.Contains("ally", StringComparison.OrdinalIgnoreCase) ? CellOverlay.AllyAura : CellOverlay.EnemyAura;
                }

        var actor = st.Actor is { } a ? st.Unit(a) : null;
        _t.Draw(g, st, actor);

        foreach (var u in st.Units.Where(u => u.Alive))
        {
            var (c, r) = Drawn(u.Pos);
            g.Units.Add(new GridUnit(c, r, u.IsHero ? UnitSide.Hero : UnitSide.Monster, u.IsHero ? Letter(u) : "", u.IsHero ? Tint(st, u) : "", u.MaxHp <= 0 ? 0 : (double)u.Hp / u.MaxHp, u.Id == st.Actor, DisplayName(u.Name)));
        }
        return g;
    }
}
