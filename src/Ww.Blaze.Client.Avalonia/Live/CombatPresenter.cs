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
    private static readonly string[] Tints = ["#e2b857", "#6fb0d6", "#7fc9a0", "#d98fc7", "#c9a27f", "#9a8fe0"];
    private const string IconMelee = "M4 20 L16 8 M14 4 V10 M11 7 H17 M19 14 V18 M17 16 H21";
    private const string IconRanged = "M4 20 C10 22 12 14 18 16 C22 17 22 10 20 7 M20 7 L17 9 M20 7 L22 10";
    private const string IconArea = "M12 3 V8 M12 16 V21 M3 12 H8 M16 12 H21 M6 6 L9.5 9.5 M14.5 14.5 L18 18 M18 6 L14.5 9.5 M9.5 14.5 L6 18 M10 12 a2 2 0 1 0 4 0 a2 2 0 1 0 -4 0";
    private const string IconClose = "M12 3 V21 M4.2 7.5 L19.8 16.5 M4.2 16.5 L19.8 7.5";
    public const int MaxPowers = 6;
    private const int MaxLogRows = 14;
    private const int MaxLogKept = 200;

    private readonly GameClient _client;
    private readonly Random _seeds;
    private CatalogDto? _catalog;

    // what the server last told us about the hero's turn
    private LegalActionsReply? _legal;
    private MovePreviewReply? _move, _dash;     // the plain reach, and the reach when the standard action is spent on a second move (null when not allowed)
    private PowerPreviewReply? _power;
    private PowerStateDto? _powerSlot;
    private PowerOptionDto? _aimed;
    private ApproachPreviewReply? _approach;    // where the hero can walk to reach the aimed-at square, asked when the pointer rests on something out of range or out of sight
    private ApproachPreviewReply? _farSel;      // the out-of-reach target the player clicked: Confirm then walks to _farStand and uses the power
    private Square? _farStand;
    private MovePreviewReply? _approachMove;    // the plain reach, to draw the walk to a green square

    /// <summary>The approach to show: the clicked one, else the one for the square under the pointer.</summary>
    private ApproachPreviewReply? ShownApproach() => _farSel ?? (_approach is { InRange: false } a && _hover is { } h && a.At == new Square(h.X, h.Y) ? a : null);

    /// <summary>Where to stand by default: the cheapest square to walk to, the one nearest the target among equals.</summary>
    private static Square? BestTile(ApproachPreviewReply ap) =>
        ap.Tiles.Where(t => t.Cost > 0).OrderBy(t => t.Cost).ThenBy(t => Math.Max(Math.Abs(t.Pos.X - ap.At.X), Math.Abs(t.Pos.Y - ap.At.Y))).Select(t => (Square?)t.Pos).FirstOrDefault();
    private IReadOnlyList<AuraZoneDto>? _auras;
    private bool _showAuras;
    private (int X, int Y)? _hover;
    private int _turnToken;

    // the log
    private readonly List<LogRowModel> _log = [];
    private int _logRound = 1, _logId;

    // one operation at a time
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;
    private int _level = 5;
    private string _preset = "default";

    public CombatPresenter(GameClient client, int? seed = null)
    {
        _client = client;
        _seeds = seed is { } s ? new Random(s) : new Random();
        client.Player.Played += OnPlayed;
        client.Player.History += OnPlayed;   // what happened before the fight's first snapshot goes to the log too
        client.Player.Reset += _ => { _log.Clear(); _fightXp.Clear(); Mode = CombatMode.Idle; _aimed = null; };
    }

    public CombatMode Mode { get; private set; }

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

    private async Task Run(Func<Task> op)
    {
        Interlocked.Increment(ref _running);
        await _lock.WaitAsync();
        try { await op(); }
        catch (Exception e) when (e is IOException or InvalidOperationException or TimeoutException or OperationCanceledException or System.Net.WebSockets.WebSocketException)
        {
            Notice = e is TimeoutException ? "The server did not answer." : e.Message;
        }
        finally
        {
            _lock.Release();
            Interlocked.Decrement(ref _running);
        }
        Changed?.Invoke();
    }

    /// <summary>Completes when no operation is running (tests, and the poll).</summary>
    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    /// <summary>Connects (a device token is registered on first use), loads the catalog and asks for a sandbox fight when the server has none for this player.</summary>
    public Task StartAsync(int level, string preset, bool sandbox) => Run(async () =>
    {
        _level = level; _preset = preset;
        _catalog ??= await _client.GetCatalogAsync();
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
        _legal = null; _move = null; _power = null; _powerSlot = null; _aimed = null; Mode = CombatMode.Idle;
        await Sync();
    }

    /// <summary>The poll of the running app: events the server sent on its own (a reaction that timed out) are played.</summary>
    public Task PollAsync() => _running == 0 && _client.Player.Waiting > 0 ? Run(Sync) : Task.CompletedTask;

    /// <summary>Asks for the legal actions (which also flushes every event sent before the answer), plays the events and keeps the answer.</summary>
    private async Task Sync()
    {
        _legal = null;
        var reply = await _client.RequestAsync(q => new LegalActionsQuery(q));
        await DrainAsync();
        _legal = reply as LegalActionsReply;
        if (State is not { IsOver: false } st) { Mode = CombatMode.Idle; _aimed = null; return; }
        if (st.TurnToken != _turnToken) { _turnToken = st.TurnToken; Mode = CombatMode.Idle; _aimed = null; _move = null; _power = null; _powerSlot = null; }
        if (_showAuras) _auras = (await _client.RequestAsync(q => new AuraZonesQuery(q)) as AuraZonesReply)?.Zones;
    }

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
            _dash = canDash ? await _client.RequestAsync(q => new PreviewMoveQuery(q, null, true)) as MovePreviewReply : null;
            _move = move; Mode = CombatMode.Move; _aimed = null; _power = null; _powerSlot = null;
        });
    }

    public void PowerClicked(int number)
    {
        if (!CanAct || _legal is null || number < 1 || number > Math.Min(MaxPowers, _legal.Powers.Count)) return;
        var slot = _legal.Powers[number - 1];
        if (_powerSlot?.AttackId == slot.AttackId) { CancelClicked(); return; }
        if (!slot.Usable) { Notice = $"{slot.Name} cannot be used now ({Words(slot.WhyNot)})."; Changed?.Invoke(); return; }
        _ = Run(async () =>
        {
            Notice = null;
            if (await _client.RequestAsync(q => new PreviewPowerQuery(q, slot.AttackId)) is not PowerPreviewReply preview) return;
            if (!preview.Usable) { Notice = $"{slot.Name} cannot be used now ({Words(preview.WhyNot)})."; return; }
            var options = preview.Options.Where(o => o.Valid).ToList();
            // a single, area, burst or blast power with nothing in reach is still aimed: the pointer then shows where to walk to use it
            if (options.Count == 0 && preview.Shape is not ("single" or "area" or "burst" or "blast")) { Notice = $"{slot.Name}: nothing to aim at from here."; return; }
            _power = preview; _powerSlot = slot; _move = null; _approach = null; _farSel = null; _farStand = null;
            _aimed = options.Count == 1 && options[0] is { Target: null, Origin: null } ? options[0] : null;      // a burst has nothing to aim: go straight to the panel
            Mode = options.Any(o => o.Origin is not null) ? CombatMode.PlaceArea : CombatMode.Target;
        });
    }

    public void TileHovered(int col, int row)
    {
        var h = col < 0 || row < 0 ? ((int, int)?)null : (col, row);
        if (_hover == h) return;
        _hover = h;
        GridChanged?.Invoke();
        AskApproach();
    }

    /// <summary>The square the pointer rests on, when it is a creature (single powers) or any square (area powers) that the power cannot be aimed at from here: ask where the hero could walk to use it.</summary>
    private void AskApproach()
    {
        if (_approach is not null && (_hover is not { } hv || _approach.At != new Square(hv.X, hv.Y))) { _approach = null; TargetsChanged?.Invoke(); }
        if (_hover is not { } h || _power is null || _powerSlot is null || Mode is not (CombatMode.Target or CombatMode.PlaceArea) || State is not { } st) return;
        var sq = new Square(h.X, h.Y);
        if (_approach?.At == sq) return;
        if (_power.Shape == "single")
        {
            var unit = st.Units.FirstOrDefault(u => u.Alive && u.Pos == sq && !u.IsHero);   // only heroes act here, so a foe is a creature
            if (unit is null || _power.Options.Any(o => o.Valid && o.Target == unit.Id)) return;
        }
        else if (_power.Shape is "burst" or "blast")
        {
            // a close power: a creature that no valid burst or blast already takes in can be walked up to
            var unit = st.Units.FirstOrDefault(u => u.Alive && u.Pos == sq && !u.IsHero);
            if (unit is null || _power.Options.Any(o => o.Valid && o.Affected.Any(a => a.Unit == unit.Id && a.LineOfSight))) return;
        }
        else if (_power.Shape != "area" || _power.Options.Any(o => o.Valid && o.Origin == sq) || !IsFloor(st, sq)) return;
        string attack = _powerSlot.AttackId;
        _ = AskApproachAsync(attack, sq);
    }

    private bool IsFloor(CombatState st, Square sq) => sq.X >= 0 && sq.Y >= 0 && sq.X < st.Map.Size && sq.Y < st.Map.Size && st.Map.Rows[sq.Y][sq.X] is not '#';

    private async Task AskApproachAsync(string attack, Square sq)
    {
        if (await _client.RequestAsync(q => new PreviewApproachQuery(q, attack, sq)) is not ApproachPreviewReply reply) return;
        if (reply.Tiles.Count > 0) _approachMove = await _client.RequestAsync(q => new PreviewMoveQuery(q)) as MovePreviewReply;   // the walking paths to draw
        if (_hover is not { } h || new Square(h.X, h.Y) != sq || _powerSlot?.AttackId != attack) return;   // the pointer or the power moved on meanwhile
        _approach = reply;
        TargetsChanged?.Invoke();
    }

    /// <summary>The panel text and the grid changed because of what the pointer rests on (not the fight): refresh them in place.</summary>
    public event Action? TargetsChanged;

    public TargetsModel? BuildTargetsModel() => BuildTargets();

    public void TileClicked(int col, int row)
    {
        if (!CanAct || State is not { } st) return;
        var sq = new Square(col, row);
        switch (Mode)
        {
            case CombatMode.Move when _move is not null:
                if (PathIn(_move, sq) is { } path) _ = Command(q => new MoveCmd(q, path));
                else if (PathIn(_dash, sq) is { } dashPath) _ = Command(q => new MoveCmd(q, dashPath, null, true));       // past the plain reach: the standard action pays for it
                break;
            case CombatMode.Target when _power is not null:
                if (ClickedFar(sq)) break;
                var unit = st.Units.FirstOrDefault(u => u.Alive && u.Pos == sq);
                if (unit is not null && _power.Options.FirstOrDefault(o => o.Valid && o.Target == unit.Id) is { } t) { _aimed = t; _farSel = null; Changed?.Invoke(); }
                break;
            case CombatMode.PlaceArea when _power is not null:
                if (ClickedFar(sq)) break;
                if (_power.Options.FirstOrDefault(o => o.Valid && o.Origin == sq) is { } a) { _aimed = a; _farSel = null; Changed?.Invoke(); }
                break;
        }
    }

    /// <summary>A click on something out of reach picks it (Confirm then walks and uses the power); a click on a green square of the picked one chooses where to stand.</summary>
    private bool ClickedFar(Square sq)
    {
        if (_farSel is { } sel && sel.Tiles.Any(t => t.Cost > 0 && t.Pos == sq)) { _farStand = sq; TargetsChanged?.Invoke(); return true; }
        if (_approach is { InRange: false, Tiles.Count: > 0 } ap && ap.At == sq && BestTile(ap) is { } best)
        {
            _farSel = ap; _farStand = best; _aimed = null;
            Changed?.Invoke();
            return true;
        }
        return false;
    }

    /// <summary>Confirm on an out-of-reach target: walk to the chosen square, then use the power from there.</summary>
    private void ConfirmFar()
    {
        if (!CanAct || _powerSlot is null || _power is null || _farSel is not { } ap || _farStand is not { } stand || State is not { } st) return;
        string id = _powerSlot.AttackId;
        int? unit = _power.Shape == "single" ? st.Units.FirstOrDefault(u => u.Alive && u.Pos == ap.At)?.Id : null;
        Square? origin = _power.Shape == "area" ? ap.At : null;
        _ = Run(async () =>
        {
            Notice = null;
            if (await _client.RequestAsync(q => new PreviewMoveQuery(q)) is not MovePreviewReply move || PathIn(move, stand) is not { } path) Notice = "That square can no longer be reached.";
            else if (!(await _client.CommandAsync(q => new MoveCmd(q, path))).Ok) Notice = "The move was not allowed.";
            else if (await FarUse(id, unit, origin, ap.At) is { Ok: false } used) Notice = $"Moved, but the power was not allowed: {Words(used.Refusal)}.";
            _farSel = null; _farStand = null; _approach = null; _aimed = null; _move = null; _power = null; _powerSlot = null; Mode = CombatMode.Idle;
            await Sync();
        });
    }

    /// <summary>Uses the power after the walk. A burst needs no aim; a blast needs the square it starts from, found now that the hero has moved: the one that takes in the creature walked up to and the most creatures besides.</summary>
    private async Task<CommandResult> FarUse(string id, int? unit, Square? origin, Square at)
    {
        if (_power?.Shape == "blast" && State is { } st && st.Units.FirstOrDefault(u => u.Alive && u.Pos == at) is { } target
            && await _client.RequestAsync(q => new PreviewPowerQuery(q, id)) is PowerPreviewReply now)
        {
            var best = now.Options.Where(o => o.Valid && o.Affected.Any(a => a.Unit == target.Id && a.LineOfSight))
                .OrderByDescending(o => o.Affected.Count(a => a.LineOfSight)).FirstOrDefault();
            if (best is null) return new CommandResult(0, 0, false, "NoTarget");
            origin = best.Origin;
        }
        return await _client.CommandAsync(q => new UsePowerCmd(q, id, unit, origin));
    }

    public void ConfirmClicked()
    {
        if (_farSel is not null) { ConfirmFar(); return; }
        if (!CanAct || _powerSlot is null || _aimed is not { Valid: true } o) return;
        string id = _powerSlot.AttackId;
        _ = Command(q => new UsePowerCmd(q, id, o.Target, o.Origin));
    }

    public void CancelClicked()
    {
        if (_farSel is not null) { _farSel = null; _farStand = null; Changed?.Invoke(); return; }       // back to choosing, power still selected
        if (_aimed is not null && _power?.Options.Any(x => x.Target is not null || x.Origin is not null) == true) _aimed = null;     // back to choosing, power still selected
        else { Mode = CombatMode.Idle; _aimed = null; _move = null; _power = null; _powerSlot = null; }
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
    public bool CanAct => _running == 0 && State is { IsOver: false, Pending: null } && _legal is not null;

    private Task Command(Func<long, ClientMessage> make) => Run(async () =>
    {
        Notice = null;
        var result = await _client.CommandAsync(make);
        if (!result.Ok) Notice = $"Not allowed: {Words(result.Refusal)}{(result.Detail is null ? "" : " (" + result.Detail + ")")}.";
        _farSel = null; _farStand = null; _aimed = null; _move = null; _power = null; _powerSlot = null; Mode = CombatMode.Idle;
        await Sync();
    });

    private static string Words(string? refusal) => string.IsNullOrEmpty(refusal) ? "refused" : System.Text.RegularExpressions.Regex.Replace(refusal, "(?<!^)([A-Z])", " $1").ToLowerInvariant();

    private static List<Square>? PathIn(MovePreviewReply? move, Square to)
    {
        if (move is null) return null;
        var tiles = move.Tiles.ToDictionary(t => t.Pos);
        if (!tiles.TryGetValue(to, out var tile) || !tile.CanStop || tile.From is null) return null;
        var path = new List<Square>();
        for (var t = tile; t.From is not null; t = tiles[t.From.Value]) path.Add(t.Pos);
        path.Reverse();
        return path;
    }

    // ------------------------------------------------------------------------------------------------ the log

    /// <summary>The engine's placeholder names ("Dwarf Duelist L5 (Balanced)", "Brute L5") without the level and build tags; the real names come with the content pass (M5.7).</summary>
    public static string DisplayName(string name) =>
        System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(name, @"\s*\([^)]*\)", ""), @"\s+L\d+$", "").Trim();

    private string NameOf(CombatState st, int? id) => id is { } i && st.Units.Any(u => u.Id == i) ? DisplayName(st.Unit(i).Name) : "someone";

    /// <summary>A new round does not clear the log: a divider row marks where it starts.</summary>
    private void RoundDivider(int round)
    {
        _log.Add(new LogRowModel($"Round {round}", "", LogTone.Note, "live.log.round", null, true));
        if (_log.Count > MaxLogKept) _log.RemoveAt(0);
    }

    private void Row(string text, string result, LogTone tone, string tip, string? detail = null, string? power = null)
    {
        _cur = null;
        string id = "live.log." + (++_logId);
        UiStrings.Set(id + ".tip", tip);
        if (detail is not null) UiStrings.Set(id + ".detail", detail);
        _log.Add(new LogRowModel(text, result, tone, id, power));
        if (_log.Count > MaxLogKept) _log.RemoveAt(0);
    }

    /// <summary>One action in the log: the attack, what it did and what followed are one row, with the steps in the long hover.</summary>
    private sealed class LogAction
    {
        public int Index, Target;
        public string Who = "", Power = "", Attack = "", Damage = "";
        public readonly List<string> Then = [];
        public bool Hit, Crit, HasDamage, Mine;
        public int Total, HpAfter;
        public string Id = "", Who2 = "";
        public XpLogModel? Xp;
    }

    private LogAction? _cur;
    private string? _lastPower;
    private int _lastPowerUnit = -1;

    private void Commit(LogAction a, CombatState st)
    {
        var tone = !a.Hit ? LogTone.Miss : a.Mine ? LogTone.Good : LogTone.Hurt;
        var result = !a.Hit ? "miss" : a.HasDamage ? (a.Crit ? $"critical, {a.Total}" : $"hit, {a.Total}") : (a.Crit ? "critical hit" : "hit");
        if (a.Then.Count > 0 && a.Hit) result += " · " + string.Join(", ", a.Then.Select(t => t.Split(':')[0].ToLowerInvariant()).Take(2));
        var tip = !a.Hit ? $"{a.Attack} Missed."
            : a.HasDamage ? $"Hit for {a.Total}. {a.Who2} is at {a.HpAfter}." : "Hit.";
        UiStrings.Set(a.Id + ".tip", $"{a.Who} → {a.Who2}{(a.Power.Length > 0 ? " · " + a.Power : "")}\n" + tip);   // the board's tip: a title line, then the outcome
        // Steps of the long hover: the roll, the damage, and an optional third row for what followed.
        var steps = new List<string> { "Attack   " + a.Attack };
        if (a.HasDamage) steps.Add("Damage   " + a.Damage);
        if (a.Then.Count > 0) steps.Add("Then   " + string.Join("; ", a.Then));
        UiStrings.Set(a.Id + ".detail", string.Join("\n", steps));
        _log[a.Index] = new LogRowModel($"{a.Who} → {a.Who2}", result, tone, a.Id, a.Power, Xp: a.Xp);
    }

    private readonly Dictionary<int, XpShareDto> _fightXp = [];   // what each hero has from this fight's kills so far

    /// <summary>The XP hangs under the row of the kill; holding the row lists who shared it.</summary>
    private void Share(XpSharedEvent x, CombatState st)
    {
        foreach (var s in x.Shares) _fightXp[s.Hero] = s with { Xp = s.Xp + (_fightXp.TryGetValue(s.Hero, out var had) ? had.Xp : 0) };
        if (x.Shares.Count == 0 || _log.Count == 0) return;
        var line = XpLine(x.Shares);
        var cut = x.Shares.Where(s => s.Rate != "full").ToList();
        var detail = new List<string> { $"Kill   {NameOf(st, x.Monster)}, worth {x.Worth} XP" };
        var whole = x.Shares.Where(s => s.Rate == "full").ToList();
        if (whole.Count > 0) detail.Add($"Share   {string.Join(", ", whole.Select(s => NameOf(st, s.Hero)))}: +{whole.Max(s => s.Xp)} each");
        detail.AddRange(cut.Select(s => $"Cut   {NameOf(st, s.Hero)}, {XpKit.Why(XpKit.Rate(s.Rate))}, about {s.Percent} %: +{s.Xp}"));

        int at = _cur is { } cur && cur.Target == x.Monster ? cur.Index : _log.Count - 1;
        if (_cur is { } mine && mine.Target == x.Monster) { mine.Xp = line; Commit(mine, st); }
        else _log[at] = _log[at] with { Xp = line };
        string id = _log[at].HoverId + ".detail";
        UiStrings.Set(id, string.Join("\n", (UiStrings.Has(id) ? new[] { UiStrings.Get(id) } : []).Concat(detail)));
    }

    private static XpLogModel XpLine(IReadOnlyCollection<XpShareDto> shares)
    {
        var cut = shares.FirstOrDefault(s => s.Rate != "full");
        return new XpLogModel($"+{shares.Max(s => s.Xp)} XP each", cut is null ? XpRateKind.Full : XpKit.Rate(cut.Rate));
    }

    /// <summary>One row ends the fight: what the kills gave, and who got less.</summary>
    private void Summarise(FightEndedEvent f, CombatState st)
    {
        _cur = null;
        if (_fightXp.Count == 0) return;
        var line = XpLine(_fightXp.Values.ToList()) with { Summary = f.Outcome == "HeroesWin" ? "Fight won" : "Fight over" };
        var cut = _fightXp.Values.Where(s => s.Rate != "full").Select(s => $"{NameOf(st, s.Hero)} {s.Xp} (about {s.Percent} %)").ToList();
        _log.Add(new LogRowModel("", "", LogTone.Note, "live.log.xp", Xp: cut.Count == 0 ? line : line with { CutLine = string.Join(", ", cut) }));
        if (_log.Count > MaxLogKept) _log.RemoveAt(0);
        _fightXp.Clear();
    }

    private static string Sum(IReadOnlyList<PartDto> parts) => string.Join(" ", parts.Select((p, i) => (i > 0 && p.Value >= 0 ? "+" : "") + p.Value + " " + p.Source));

    private void OnPlayed(EventMessage e, CombatState st)
    {
        switch (e)
        {
            case RoundStartedEvent r: _logRound = r.Round; _cur = null; if (r.Round > 1) RoundDivider(r.Round); break;
            case PowerUsedEvent p:
                _lastPower = AttackName(p.AttackId); _lastPowerUnit = p.Unit; _cur = null;
                if (p.Targets.Count == 0)
                    Row(NameOf(st, p.Unit), "used", LogTone.Note, $"{NameOf(st, p.Unit)} uses {_lastPower}.", power: _lastPower);
                break;
            case AttackRolledEvent a:
            {
                var cur = new LogAction
                {
                    Who = NameOf(st, a.Unit), Who2 = NameOf(st, a.Target), Target = a.Target, Power = a.Unit == _lastPowerUnit ? _lastPower ?? "" : "", Mine = st.Unit(a.Unit).IsHero,
                    Hit = a.Hit, Crit = a.Crit,
                    Attack = $"d20 {a.D20} + {a.AttackBonus} = {a.D20 + a.AttackBonus} vs {a.DefenseKind} {a.Defense}, {(a.Crit ? "critical hit" : a.Hit ? "hit" : "miss")}{(a.Note is null ? "" : " (" + a.Note + ")")}",
                };
                string id = "live.log." + (++_logId);
                cur.Id = id; cur.Index = _log.Count;
                _log.Add(new LogRowModel("", "", LogTone.Note, id));
                if (_log.Count > MaxLogKept) { _log.RemoveAt(0); cur.Index--; }
                _cur = cur;
                Commit(cur, st);
                break;
            }
            case DamageDealtEvent d when _cur is { HasDamage: false } cur && cur.Target == d.Target && d.Cause is not "ongoing":
                cur.HasDamage = true; cur.Total = d.Total; cur.HpAfter = d.HpAfter;
                cur.Damage = $"{Sum(d.Parts)}{(d.Resisted > 0 ? $", resisted {d.Resisted}" : "")} = {d.Total}";
                Commit(cur, st);
                break;
            case DamageDealtEvent d:
                bool hurtHero = st.Unit(d.Target).IsHero;
                Row(NameOf(st, d.Target), $"takes {d.Total}", hurtHero ? LogTone.Hurt : LogTone.Good, $"{d.Total} damage ({d.Cause}); {d.HpAfter} HP left.",
                    "Damage   " + Sum(d.Parts) + (d.Resisted > 0 ? $", resisted {d.Resisted}" : ""), d.Cause);
                break;
            case StatusAppliedEvent s when _cur is { } cur && cur.Target == s.Unit:
                cur.Then.Add($"{s.Status}: {NameOf(st, s.Unit)} is {s.Status.ToLowerInvariant()}");
                Commit(cur, st);
                break;
            case UnitDownedEvent d when _cur is { } cur && cur.Target == d.Unit:
                cur.Then.Add($"Down: {NameOf(st, d.Unit)} is down");
                Commit(cur, st);
                break;
            case XpSharedEvent x: Share(x, st); break;
            case FightEndedEvent f: Summarise(f, st); break;
            case HealedEvent h: Row(NameOf(st, h.Unit), $"heals {h.Amount}", LogTone.Good, $"{NameOf(st, h.Unit)} heals {h.Amount} ({h.Cause}); {h.HpAfter} HP."); break;
            case SurgeUsedEvent s: Row(NameOf(st, s.Unit), $"surge +{s.Amount}", LogTone.Good, $"{NameOf(st, s.Unit)} uses a surge; {s.PoolLeft} left in the pool.", power: "surge"); break;
            case UnitDownedEvent d: Row(NameOf(st, d.Unit), "is down", st.Unit(d.Unit).IsHero ? LogTone.Hurt : LogTone.Good, $"{NameOf(st, d.Unit)} is down."); break;
            case StatusAppliedEvent s: Row(NameOf(st, s.Unit), s.Status, LogTone.Note, $"{NameOf(st, s.Unit)} is {s.Status}."); break;
            case StatusEndedEvent s: Row(NameOf(st, s.Unit), s.Status + " ends", LogTone.Good, s.Roll is { } roll ? $"Saving throw {roll}: {s.Status} ends." : $"{s.Status} ran out.", power: "save"); break;
            case TurnSkippedEvent t: Row(NameOf(st, t.Unit), "loses the turn", LogTone.Note, $"{NameOf(st, t.Unit)} loses the turn ({t.Reason})."); break;
            case ReactionAnsweredEvent r:
                Row(NameOf(st, r.Reactor), r.Taken ? "reacts" : "passes", LogTone.Note, r.Taken ? $"{NameOf(st, r.Reactor)} uses {ReactionName(r.ReactionId)}." : $"{NameOf(st, r.Reactor)} does not react.", power: r.Taken ? ReactionName(r.ReactionId) : null);
                break;
        }
    }

    private string AttackName(string id) =>
        _catalog?.Classes.SelectMany(c => c.Powers).FirstOrDefault(p => p.Id == id)?.Name
        ?? string.Join(' ', System.Text.RegularExpressions.Regex.Replace(id, @"-\d+$", "").Split('-', '.').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));

    private string ReactionName(string id) =>
        _catalog?.Passives.FirstOrDefault(p => p.Id == id)?.Name ?? string.Join(' ', id.Split('-').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));

    // ------------------------------------------------------------------------------------------------ models

    /// <summary>A hero's short name (the last word: "Duelist") and the words before it ("Dwarf"), for the rail's name and class lines.</summary>
    private static string ShortName(UnitState u) => DisplayName(u.Name).Split(' ').Last();
    private static string ClassOf(UnitState u)
    {
        // a created hero has his own name; the class is in the definition id ("elf-wizard-L1-custom", "duelist-L10-balanced")
        var m = System.Text.RegularExpressions.Regex.Match(u.DefinitionId, @"(?:^|-)([a-z]+)-L\d+");
        if (m.Success && m.Groups[1].Value is { Length: > 0 } cls) return char.ToUpperInvariant(cls[0]) + cls[1..];
        var w = DisplayName(u.Name).Split(' ');
        return w.Length > 1 ? string.Join(' ', w[..^1]) : "Hero";
    }

    private string Tint(CombatState st, UnitState u) => Tints[Math.Max(0, st.Units.Where(x => x.IsHero).OrderBy(x => x.Id).ToList().FindIndex(x => x.Id == u.Id)) % Tints.Length];

    private static string Letter(UnitState u) => ShortName(u) is { Length: > 0 } n ? char.ToUpperInvariant(n[0]).ToString() : "?";

    public TopBarModel BuildTopBar()
    {
        var heroLevel = State?.Units.FirstOrDefault(u => u.IsHero)?.Level ?? _level;
        return new TopBarModel(LevelMode ? $"Sandbox / Level {heroLevel} / Fight" : $"Sandbox / Level {heroLevel} / {_preset} party");
    }

    public PartyRailModel BuildRail()
    {
        if (State is not { } st) return new PartyRailModel(_level, [], new RailFooterModel("Round", "-"));
        var heroes = st.Units.Where(u => u.IsHero).OrderBy(u => u.Id).Select(u => new HeroTileModel(ShortName(u), ClassOf(u), u.Level, u.Hp, u.MaxHp, 0,
            u.Statuses.Select(s => Enum.TryParse<StatusKind>(s, out var k) ? (StatusKind?)k : null).Where(k => k is not null).Select(k => k!.Value).Distinct().ToArray(),
            Tint(st, u), st.Actor == u.Id)).ToList();
        return new PartyRailModel(heroes.FirstOrDefault()?.Level ?? _level, heroes, new RailFooterModel("Surge pool", $"{st.SurgesLeft ?? 0}"));
    }

    public CombatScreenModel BuildScreen()
    {
        var st = State;
        return new CombatScreenModel(
            st?.Round ?? 1, "Sandbox room", BuildTurnBar(), BuildGrid(), BuildTargets(), new CombatLogModel(_logRound, _log.TakeLast(MaxLogRows).ToArray()),
            BuildReaction(), BuildResult(), Notice, BuildInitiative(), Xp: LevelMode ? XpKit.Warning(_client.Dungeon?.Xp) : null);
    }

    private TurnBarModel BuildTurnBar()
    {
        var st = State;
        var hero = st?.Actor is { } a ? st.Unit(a) : null;
        string? lostTitle = null, lostText = null;
        if (st is null) { lostTitle = "Connecting"; lostText = "Waiting for the server."; }
        else if (st.IsOver) { lostTitle = "Fight over"; lostText = st.Outcome == "HeroesWin" ? "The party won." : "The party fell."; }
        else if (st.Pending is { } p) { lostTitle = "Reaction"; lostText = $"{NameOf(st, p.Reactor)} may react."; }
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
                var state = _powerSlot?.AttackId == p.AttackId ? PowerSlotState.Selected : p.Usable ? PowerSlotState.Available : PowerSlotState.Used;
                var cat = _catalog?.Classes.SelectMany(c => c.Powers).FirstOrDefault(c => c.Id == p.AttackId);
                UiStrings.Set($"live.power.{n}.tip", $"{Humanize(p.Name)}: {hero?.Attacks?.FirstOrDefault(x => x.Id == p.AttackId)?.Text ?? cat?.Description ?? p.Kind}" + (p.Runes is { Count: > 0 } held ? $" Runes: {string.Join(", ", held.Select(RuneLabel))}." : ""));
                if (!p.Usable) UiStrings.Set($"live.power.{n}.detail", $"Cannot be used now: {Words(p.WhyNot)}.");
                else UiStrings.Remove($"live.power.{n}.detail");          // the slot id is reused by every hero and turn: no stale reason
                powers.Add(new PowerSlotModel(n, p.Kind switch { "Melee" => IconMelee, "Ranged" => IconRanged, "Area" => IconArea, _ => IconClose }, state, p.Sockets, p.Runes?.Count ?? 0, $"live.power.{n}", UseCard: true, Label: Humanize(p.Name), Icon: Controls.PowerIcons.Find(p.AttackId, p.Name)));
            }
        }
        return new TurnBarModel(hero is null ? "?" : Letter(hero), hero is null || st is null ? "#6a5d4b" : Tint(st, hero), move, standard, minor, reaction, powers,
            _legal?.CanSurge == true, st?.SurgesLeft ?? 0, lostTitle, lostText, _legal is null || MoveButtonOn(),
            hero is null ? null : new HeroBarModel(ShortName(hero), $"{ClassOf(hero)} · level {hero.Level}", hero.Hp, hero.MaxHp, 0, _legal?.SpeedLeft));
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
    private string Verb() => _powerSlot?.Verb is { Length: > 0 } v ? v : "Use";

    private TargetsModel? BuildTargets()
    {
        if (State is not { } st || Mode is CombatMode.Idle or CombatMode.Move || _power is null) return null;
        if (_aimed is null)
        {
            string heading = Mode == CombatMode.PlaceArea ? "Choose where to aim" : "Choose a target";
            if (ShownApproach() is { } ap)
            {
                var unit = st.Units.FirstOrDefault(u => u.Alive && u.Pos == ap.At);
                string name = unit is null ? "That square" : NameOf(st, unit.Id);
                string verb = Verb();
                if (_farSel is not null && _farStand is { } stand && ap.Tiles.FirstOrDefault(t => t.Pos == stand) is { } at)
                    return new TargetsModel("Walk, then use", [new TargetRowModel(name, "Out of reach from here", true, at.Cost.ToString())], true, $"Move and {verb.ToLowerInvariant()}", $"Move {at.Cost} of {ap.Budget}, then {verb.ToLowerInvariant()}. Click another green square to stand elsewhere.");
                string text = ap.Tiles.Count > 0
                    ? $"Range {ap.Range}. Click to walk: the nearest square costs {ap.Tiles.Where(t => t.Cost > 0).Min(t => t.Cost)} of your {ap.Budget} move."
                    : $"{ap.Short} more square{(ap.Short == 1 ? "" : "s")} than your {ap.Budget} move covers (range {ap.Range}).";
                return new TargetsModel(ap.Tiles.Count > 0 ? $"Out of reach: click to walk {ap.Tiles.Where(t => t.Cost > 0).Min(t => t.Cost)} and use" : "Out of reach this turn", [new TargetRowModel(name, "Out of reach from here", false, ap.Tiles.Count > 0 ? ap.Tiles.Where(t => t.Cost > 0).Min(t => t.Cost).ToString() : "—")], false, verb, text);
            }
            return new TargetsModel(heading, [], false, Verb());
        }
        var rows = _aimed.Affected.Select(a => new TargetRowModel(NameOf(st, a.Unit),
            a.LineOfSight ? $"{(int)Math.Round(a.HitChance * 100)}% to hit, {(a.DamageMin == a.DamageMax ? a.DamageMin.ToString() : a.DamageMin + "-" + a.DamageMax)} damage" : "no line of sight", a.LineOfSight,
            a.LineOfSight ? $"{(int)Math.Round(a.HitChance * 100)}%" : "—")).ToArray();
        string note = rows.Length == 1 ? $"{rows[0].Name}: {rows[0].Text}" : rows.Length == 0 ? "Nobody in the area." : "Hover a creature for its hit chance and damage.";
        return new TargetsModel(_power.Shape == "single" ? "Target" : "Targets in the area", rows, _aimed.Valid && _aimed.Affected.Any(a => a.LineOfSight), Verb(), note);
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

    private static string Usage(UnitAttackDto a) => a.Usage == "AtWill" ? "At-will" : "Encounter";

    /// <summary>A creature's or a hero's card: the numbers the server sent for the unit (HP now, defenses, speed, passives, its attacks), the chance its basic attack has against each hero on base defenses.</summary>
    public CreatureCardModel? CreatureCard(int unitId, CardView view, double wait)
    {
        if (State is not { } st || st.Units.FirstOrDefault(u => u.Id == unitId) is not { } u) return null;
        string id = u.DefinitionId;
        var tier = id.EndsWith(".final", StringComparison.Ordinal) ? CreatureTier.FinalBoss : id.Contains(".boss", StringComparison.Ordinal) ? CreatureTier.LevelBoss : CreatureTier.Regular;
        string role = u.IsHero ? ClassOf(u) : Humanize(id.Contains('.') ? id[(id.IndexOf('.') + 1)..] : id);
        string subtitle = u.IsHero ? $"{role}, level {u.Level}" : $"Level {u.Level}, {role}";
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
            u.Statuses.Select(x => Enum.TryParse<StatusKind>(x, true, out var k) ? (StatusKind?)k : null).OfType<StatusKind>().Distinct().ToList());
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
        string subtitle = $"{ClassOf(hero)} {(p.Usage == "AtWill" ? "at-will" : "encounter")} power, level {hero.Level}";
        var chips = new List<CardTag> { new(a is null ? p.Usage : Usage(a), p.Usage == "AtWill" ? TagKind.Plain : TagKind.Encounter) };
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
        if (Mode == CombatMode.Move && _move is not null && actor is not null) MoveOverlays(g);
        if (Mode is CombatMode.Target or CombatMode.PlaceArea && _power is not null && actor is not null) AimOverlays(g, st, actor);

        foreach (var u in st.Units.Where(u => u.Alive))
        {
            var (c, r) = Drawn(u.Pos);
            g.Units.Add(new GridUnit(c, r, u.IsHero ? UnitSide.Hero : UnitSide.Monster, u.IsHero ? Letter(u) : "", u.IsHero ? Tint(st, u) : "", u.MaxHp <= 0 ? 0 : (double)u.Hp / u.MaxHp, u.Id == st.Actor, DisplayName(u.Name)));
        }
        return g;
    }

    private void MoveOverlays(CombatGridState g)
    {
        // The squares past the plain reach (gold) are the dash: the standard action pays for them.
        var plain = _move!.Tiles.Where(t => t.From is not null && t.CanStop).Select(t => t.Pos).ToHashSet();
        foreach (var (preview, flag) in new[] { (_dash, CellOverlay.Dash), (_move, CellOverlay.Reach) })
        {
            if (preview is null) continue;
            var tiles = preview.Tiles.ToDictionary(t => t.Pos);
            foreach (var t in preview.Tiles)
            {
                if (t.From is null || !t.CanStop || (flag == CellOverlay.Dash && plain.Contains(t.Pos))) continue;
                var (c, r) = Drawn(t.Pos);
                g.Overlays[c, r] |= flag;
                if (tiles.TryGetValue(t.From.Value, out var from) && t.Cost - from.Cost >= 2) g.Labels[c, r] = "x" + (t.Cost - from.Cost);
            }
        }
        if (_hover is { } h)
        {
            var sq = new Square(h.X, h.Y);
            bool dash = PathIn(_move, sq) is null && PathIn(_dash, sq) is not null;
            var preview = dash ? _dash : _move;
            if (PathIn(preview, sq) is { } path)
            {
                var tiles = preview!.Tiles.ToDictionary(t => t.Pos);
                var start = Drawn(tiles.Values.First(t => t.From is null).Pos);
                var steps = new List<(int, int)>();
                foreach (var p in path) { var (c, r) = Drawn(p); steps.Add((c, r)); g.StepNumbers[c, r] = tiles[p].Cost; }
                int cost = tiles[path[^1]].Cost;
                g.Path = new GridPath(start.Item1, start.Item2, steps, dash ? $"{cost} squares, uses Standard" : $"{cost} of {_move.Budget} move");
            }
        }
    }

    /// <summary>The line to a square the power cannot reach from here: red when no walk helps, otherwise green along the straight line up to the first square the hero may stop on to use it (the cheapest one when the line crosses none), black after it.</summary>
    private AimLine ApproachLine(ApproachPreviewReply ap, Square hero, Square? stand)
    {
        var (fc, fr) = Drawn(hero); var (tc, tr) = Drawn(ap.At);
        var arc = _powerSlot is { Kind: "Ranged" or "Area" };
        if (stand is null) return new AimLine(fc, fr, tc, tr, AimLineKind.Red, Arc: arc);
        var (sc, sr) = Drawn(stand.Value);
        return new AimLine(fc, fr, tc, tr, AimLineKind.GreenThenBlack, sc, sr, arc);
    }

    private void AimOverlays(CombatGridState g, CombatState st, UnitState actor)
    {
        var p = _power!;
        var shownApproach = ShownApproach();
        if (shownApproach is { Tiles.Count: > 0 } ap)
        {
            var stand = _farSel is not null ? _farStand : BestTile(ap);   // the nearest square stands out, or the one the player chose
            foreach (var t in ap.Tiles)
            {
                if (t.Cost == 0) continue;
                var (c, r) = Drawn(t.Pos);
                g.Overlays[c, r] |= CellOverlay.Approach;
                if (t.Pos == stand) g.Overlays[c, r] |= CellOverlay.ApproachBest;
                g.Labels[c, r] = t.Cost.ToString();
            }
        }
        var shown = _aimed ?? (_hover is { } h ? p.Options.FirstOrDefault(o => o.Valid && (o.Origin == new Square(h.X, h.Y) || (o.Target is { } t && st.Unit(t).Pos == new Square(h.X, h.Y)))) : null);

        // what can be aimed at: targets get the area colour, origins the reach colour
        foreach (var o in p.Options.Where(o => o.Valid))
        {
            if (o.Target is { } t) { var (c, r) = Drawn(st.Unit(t).Pos); g.Overlays[c, r] |= CellOverlay.Reach; }
            else if (o.Origin is { } og) { var (c, r) = Drawn(og); g.Overlays[c, r] |= CellOverlay.Reach; }
        }
        if (shown is null)
        {
            if (shownApproach is { } ap2)
            {
                var standSq = _farSel is not null ? _farStand : BestTile(ap2);
                if (standSq is { } ss && _approachMove is { } mv && PathIn(mv, ss) is { } way)
                {
                    // the walk as the move preview draws it, then a straight line from where the hero stops to the target
                    var tiles = mv.Tiles.ToDictionary(t => t.Pos);
                    var start = Drawn(actor.Pos);
                    var steps = new List<(int, int)>();
                    foreach (var p2 in way) { var (c, r) = Drawn(p2); steps.Add((c, r)); g.StepNumbers[c, r] = tiles[p2].Cost; }
                    g.Path = new GridPath(start.Item1, start.Item2, steps, $"{tiles[ss].Cost} of {mv.Budget} move");
                    var (sc, sr) = Drawn(ss); var (tc, tr) = Drawn(ap2.At);
                    g.Aim = new AimLine(sc, sr, tc, tr, AimLineKind.Black, Arc: _powerSlot is { Kind: "Ranged" or "Area" });
                }
                else g.Aim = ApproachLine(ap2, actor.Pos, standSq);
            }
            return;
        }

        var center = shown.Origin ?? (shown.Target is { } tg ? st.Unit(tg).Pos : actor.Pos);
        int radius = p.Shape is "burst" or "area" ? p.Radius ?? p.Range : 0;
        if (radius > 0)
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    var (c, r) = Drawn(new Square(center.X + dx, center.Y + dy));
                    if (g.IsPlayable(c, r) && g.Terrain[c, r] is Terrain.Floor or Terrain.Rubble) g.Overlays[c, r] |= CellOverlay.Area;
                }
        string hit = ""; string noLos = ""; (int, int) noLosAt = (0, 0);
        foreach (var a in shown.Affected)
        {
            var (c, r) = Drawn(st.Unit(a.Unit).Pos);
            if (a.LineOfSight) { g.Overlays[c, r] |= CellOverlay.Area; if (hit == "") hit = $"{(int)Math.Round(a.HitChance * 100)}%"; }
            else { g.Overlays[c, r] |= CellOverlay.NoLos; if (noLos == "") { noLos = "no LOS"; noLosAt = (c, r); } }
        }
        var from = Drawn(actor.Pos); var to = Drawn(center);
        g.Aim = new AimLine(from.Item1, from.Item2, to.Item1, to.Item2, AimLineKind.Black, Arc: _powerSlot is { Kind: "Ranged" or "Area" });   // usable from where the hero stands
        g.Attack =new AttackPreview(from.Item1, from.Item2, to.Item1, to.Item2, to.Item1, to.Item2, radius > 0 ? radius * 2 + 1 : p.Shape == "single" ? 1 : 0, hit, noLosAt.Item1, noLosAt.Item2, noLos);
    }
}
