using Avalonia.Input;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Avalonia.Text;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The live Dungeon screen's logic (plan M3.5): it turns the server's <see cref="DungeonSnapshot"/> (what <c>Client.Core</c> mirrors) into the plain models the controls
/// draw, and the player's clicks into dungeon commands. It holds no rules: which rooms can be entered, whether a hero can be healed and what the level result is all come from
/// the snapshot; the server decides, and a refusal is shown as a notice. The fog is the server's: the map holds only the rooms the snapshot lists.
/// </summary>
public sealed class DungeonPresenter : IDungeonActions, ILevelResultActions
{
    private static readonly string[] Tints = ["#e2b857", "#6fb0d6", "#7fc9a0", "#d98fc7", "#c9a27f", "#9a8fe0"];

    private readonly GameClient _client;
    private readonly Random _seeds;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;
    private bool _pickerOpen, _leaveArmed, _gateLeaveArmed;
    private BossWarningReply? _gate;       // the gate warning is open (a final boss is next door and the player has not confirmed yet)
    private int _level = 5, _rooms = 10;
    private bool _final;
    private string _preset = "default";

    public DungeonPresenter(GameClient client, int? seed = null)
    {
        _client = client;
        _seeds = seed is { } s ? new Random(s) : new Random();
    }

    /// <summary>The whole screen changed (a new model is ready).</summary>
    public event Action? Changed;

    /// <summary>The last thing the server refused (or a failure), shown under the buttons until the next action.</summary>
    public string? Notice { get; private set; }

    public DungeonSnapshot? Snapshot => _client.Dungeon;

    /// <summary>The player is in a campaign (M4.2): a level result goes back to the world map, not to a new sandbox level.</summary>
    public bool Campaign { get; set; }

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

    /// <summary>A snapshot arrived: tell the view to redraw.</summary>
    public void Refresh() => Changed?.Invoke();

    /// <summary>Completes when no operation is running (tests, and the flow).</summary>
    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    /// <summary>Development only: asks the server for a sandbox level (a random seed each time).</summary>
    public Task StartLevelAsync(int level, string preset, int rooms = 10, bool finalBoss = false) => Run(async () =>
    {
        _level = level; _preset = preset; _rooms = rooms; _final = finalBoss;
        await StartLevel();
    });

    private async Task StartLevel()
    {
        long seed = _seeds.Next(1, int.MaxValue);
        var reply = await _client.RequestAsync(q => new StartSandboxLevel(q, _level, _preset, seed, _rooms, _final));
        Notice = reply is Refused r ? $"The server refused the level: {r.Reason}." : null;
        _pickerOpen = false; _leaveArmed = false;
        await _client.FlushAsync();
    }

    /// <summary>Sends a dungeon command; the new state arrives as a snapshot (read before this returns, thanks to the flush).</summary>
    private async Task<CommandResult> Send(Func<long, ClientMessage> make)
    {
        Notice = null;
        var result = await _client.CommandAsync(make);
        await _client.FlushAsync();
        if (!result.Ok) Notice = Refusal(result);
        return result;
    }

    private string Refusal(CommandResult r) => r.Refusal switch
    {
        Refusals.NotNextDoor => "That room is not next to you.",
        Refusals.BossDoorShut => $"The boss door is shut: {r.Detail ?? "more rooms"} to clear.",
        Refusals.BossWarning => "",
        Refusals.NobodyStanding => "Nobody can stand. Spend surges to bring someone back.",
        Refusals.FullHp => "Nobody needs a surge.",
        Refusals.NoSurge => "No surges left.",
        Refusals.HeroOut => "That hero is out of the level.",
        Refusals.WrongMode or Refusals.WrongPhase => "Not now.",
        var other => $"Not allowed: {other}{(r.Detail is null ? "" : " (" + r.Detail + ")")}."
    };

    // ------------------------------------------------------------------------------------------------ actions

    public void RoomClicked(string roomId)
    {
        if (Snapshot is not { Phase: WirePhases.Map } snap || _running > 0) return;
        var room = snap.Map.Rooms.FirstOrDefault(r => r.Id == roomId);
        if (room is null || room.HasParty) return;
        if (!room.CanEnter)
        {
            Notice = ClosedNotice(snap, room);
            Changed?.Invoke();
            return;
        }
        _pickerOpen = false; _leaveArmed = false;
        _ = Run(async () =>
        {
            var result = await Send(q => new MoveToRoomCmd(q, roomId));
            // The boss room is entered with its own command (the gate warning of M3.6 stands between the two); the player only clicked a room.
            if (!result.Ok && result.Detail == "UseEnterBoss") await EnterBoss(confirmed: false);
        });
    }

    /// <summary>Walks into the boss room. Before a final boss the server asks for the gate warning first: its facts are fetched and the warning opens; the player's Enter then confirms.</summary>
    private async Task EnterBoss(bool confirmed)
    {
        var result = await Send(q => new EnterBossCmd(q, confirmed));
        if (result.Ok || result.Refusal != Refusals.BossWarning) return;
        Notice = null;
        _gateLeaveArmed = false;
        var reply = await _client.RequestAsync(q => new BossWarningQuery(q));
        if (reply is BossWarningReply warning) _gate = warning;
        else Notice = "The boss room is not ready to enter.";
    }

    /// <summary>Why a click on a room that cannot be entered does nothing: a room next to the party that stays shut is the boss door (fewer rooms cleared than it needs); any other room is simply not next door.</summary>
    public static string ClosedNotice(DungeonSnapshot snap, MapRoomDto room)
    {
        bool nextDoor = snap.Map.Links.Any(l => (l.A == snap.Here && l.B == room.Id) || (l.B == snap.Here && l.A == room.Id));
        return nextDoor && !snap.BossDoorOpen ? $"This door will not open yet: clear {snap.BossDoorNeeded - snap.RoomsCleared} more rooms." : "That room is not next to you.";
    }

    /// <summary>W, A, S, D: the room next to the party in that direction, if it can be entered.</summary>
    public bool HandleKey(Key key)
    {
        if (_gate is not null) { if (key == Key.Escape) GateClosed(); return true; }       // the warning is modal
        var (dc, dr) = key switch { Key.W or Key.Up => (0, -1), Key.S or Key.Down => (0, 1), Key.A or Key.Left => (-1, 0), Key.D or Key.Right => (1, 0), _ => (0, 0) };
        if (dc == 0 && dr == 0) return false;
        if (Snapshot is not { Phase: WirePhases.Map } snap) return false;
        var here = snap.Map.Rooms.FirstOrDefault(r => r.HasParty);
        if (here is null) return false;
        if (snap.Map.Rooms.FirstOrDefault(r => r.Col == here.Col + dc && r.Row == here.Row + dr && r.CanEnter) is { } to) RoomClicked(to.Id);
        return true;
    }

    public void GateEnterClicked()
    {
        if (_gate is null || _running > 0) return;
        _gate = null;
        _ = Run(async () => await EnterBoss(confirmed: true));
    }

    public void GateSurgesClicked()
    {
        if (_gate is null) return;
        _gate = null; _gateLeaveArmed = false; _pickerOpen = true; Notice = null;
        Changed?.Invoke();
    }

    public void GateLeaveClicked()
    {
        if (_gate is null || _running > 0) return;
        if (!_gateLeaveArmed) { _gateLeaveArmed = true; Changed?.Invoke(); return; }
        _gate = null; _gateLeaveArmed = false;
        _ = Run(async () => await Send(q => new LeaveLevelCmd(q)));
    }

    public void GateClosed()
    {
        if (_gate is null) return;
        _gate = null; _gateLeaveArmed = false;
        Changed?.Invoke();
    }

    public void SpendSurgesToggled()
    {
        if (Snapshot is not { Phase: WirePhases.Map }) return;
        _pickerOpen = !_pickerOpen;
        _leaveArmed = false;
        Notice = null;
        Changed?.Invoke();
    }

    public void SurgeHeroClicked(int hero)
    {
        if (Snapshot is not { Phase: WirePhases.Map } || _running > 0) return;
        _ = Run(async () => await Send(q => new SpendSurgesCmd(q, [hero])));
    }

    public void LeaveClicked()
    {
        if (Snapshot is not { Phase: WirePhases.Map } || _running > 0) return;
        if (!_leaveArmed)
        {
            _leaveArmed = true; _pickerOpen = false; Notice = null;
            Changed?.Invoke();
            return;
        }
        _leaveArmed = false;
        _ = Run(async () => await Send(q => new LeaveLevelCmd(q)));
    }

    /// <summary>The result screen's "Back to the sandbox": a new sandbox level with the same level and party (town and the world map come in M4).</summary>
    public void ContinueClicked()
    {
        if (Snapshot is not { Phase: WirePhases.Result } snap || _running > 0) return;
        _level = snap.Level;
        _ = Run(async () =>
        {
            var result = await Send(q => new ContinueCmd(q));
            if (result.Ok && !Campaign) await StartLevel();
        });
    }

    /// <summary>The result screen's "Next level": the level after this one with the same party. Levels 10, 14, 19, 24 and 30 get their final boss from the server.</summary>
    public void NextLevelClicked()
    {
        if (Campaign) { ContinueClicked(); return; }
        if (Snapshot is not { Phase: WirePhases.Result, Result: { NextLevelExists: true } } snap || _running > 0) return;
        _level = snap.Level + 1;
        _final = false;
        _ = Run(async () =>
        {
            var result = await Send(q => new ContinueCmd(q));
            if (result.Ok) await StartLevel();
        });
    }

    public void PrimaryClicked()
    {
        if (!Campaign && Snapshot is { Phase: WirePhases.Result, Result: { End: "Completed", NextLevelExists: true } }) NextLevelClicked();
        else ContinueClicked();
    }

    public void SecondaryClicked() => ContinueClicked();

    // ------------------------------------------------------------------------------------------------ models

    private static string ShortName(string name) => CombatPresenter.DisplayName(name).Split(' ').Last();
    private static string ClassOf(string name) { var w = CombatPresenter.DisplayName(name).Split(' '); return w.Length > 1 ? string.Join(' ', w[..^1]) : "Hero"; }

    private static RoomKind KindOf(string? kind) => kind switch
    {
        "corridor" => RoomKind.Hall, "start" => RoomKind.Start, "easy" => RoomKind.Easy, "normal" => RoomKind.Normal, "hard" => RoomKind.Hard, "boss" => RoomKind.Boss,
        _ => RoomKind.Hall          // a room only seen: the map draws "?" and ignores the kind
    };

    public TopBarModel BuildTopBar() => Snapshot is { } s
        ? new TopBarModel($"Sandbox / Level {s.Level} / Dungeon", "Loot", (int)Math.Round(s.Loot), "Essence", (int)Math.Round(s.Essence))
        : new TopBarModel("Sandbox / Dungeon");

    public PartyRailModel BuildRail()
    {
        if (Snapshot is not { } s) return new PartyRailModel(_level, [], new RailFooterModel("Surge pool", "-"));
        var heroes = s.Heroes.Select(h => new HeroTileModel(ShortName(h.Name), ClassOf(h.Name), s.Level, h.Hp, h.MaxHp, h.Wounds, [], Tints[h.Id % Tints.Length])).ToList();
        string pool = s.Phase == WirePhases.Result ? $"{s.Pool} of {s.PoolMax}" : s.FreeSurges > 0 ? $"{s.Pool} + {s.FreeSurges} free" : $"{s.Pool}";
        return new PartyRailModel(s.Level, heroes, new RailFooterModel("Surge pool", pool));
    }

    public DungeonScreenModel BuildScreen()
    {
        if (Snapshot is not { } s) return MockDungeonShell();

        var rooms = s.Map.Rooms.Select(r => new MapRoom(r.Id, r.Col, r.Row, KindOf(r.Kind), r.Visibility == "visited" ? RoomVisibility.Visited : RoomVisibility.Seen, r.Cleared, r.HasParty, r.CanEnter && s.Phase == WirePhases.Map)).ToList();
        var links = s.Map.Links.Select(l => new MapLink(l.A, l.B)).ToList();
        var map = new DungeonMapState { Rooms = rooms, Links = links, FogOn = true };
        var panel = new MapPanelModel($"Level {s.Level} map", "", map,
            "You see visited tiles and the tiles their doors lead to. Click a room with a dashed ember frame, or press W, A, S, D, to walk in. Unseen rooms hold a fight.");

        var here = s.Map.Rooms.FirstOrDefault(r => r.HasParty) ?? s.Map.Rooms.FirstOrDefault(r => r.Id == s.Here);
        var hereKind = here?.Kind ?? "start";
        string title = UiStrings.Get($"room.{(hereKind == "corridor" ? "hall" : hereKind)}.name");
        string text = hereKind == "start" ? "The stairs up. Leave from here or from any room, and keep half the loot." : here?.Cleared == true ? "This room is cleared." : "The party stands here.";

        var surges = new SurgePoolModel(s.Pool, s.PoolMax, s.FreeSurges > 0 ? $"{s.FreeSurges} free surge from the last fight, used first." : "About 2 surges per fight.");
        var door = new BossDoorModel(s.RoomsCleared, s.BossDoorNeeded, s.BossDoorOpen ? "The boss door is open." : $"Clear {s.BossDoorNeeded} rooms to open the boss door.");

        IReadOnlyList<SurgeHeroModel>? picker = null;
        if (_pickerOpen && s.Phase == WirePhases.Map)
        {
            bool any = s.Pool + s.FreeSurges > 0;
            picker = s.Heroes.Select(h =>
            {
                string? why = h.Out ? "Out of the level until cured." : h.Hp >= h.MaxHp ? "Already at full HP." : !any ? "No surges left." : null;
                return new SurgeHeroModel(h.Id, ShortName(h.Name), h.Hp, h.MaxHp, h.Wounds, why is null, why);
            }).ToList();
        }

        GateBossModel? gate = _gate is { } w && s.Phase == WirePhases.Map ? BuildGate(s, w) : null;
        string leave = _leaveArmed ? $"Click again to leave and keep {Math.Round(s.LootAtStake)} of {Math.Round(s.Loot)} loot." : $"Leave now and keep half the loot: {Math.Round(s.LootAtStake)} of {Math.Round(s.Loot)}.";
        return new DungeonScreenModel(panel, surges, door, title, text, MockLegend, leave, picker, _leaveArmed, Notice, gate,
            $"Level {s.Level}", s.FinalBoss ? "final boss level" : null, (int)Math.Round(s.Loot), (int)Math.Round(s.Essence), Xp: XpKit.Warning(Snapshot?.Xp));
    }

    /// <summary>The gate warning: the boss's facts from the server's answer, and the party's HP (Wounds already taken off), Wounds and surges from the snapshot.</summary>
    private GateBossModel BuildGate(DungeonSnapshot s, BossWarningReply w)
    {
        UiStrings.Set("gate.acts.tip", w.Actions >= 2 ? "It attacks twice every turn." : "It attacks once a turn.");
        UiStrings.Set("gate.acts.detail", w.Actions >= 2 ? "The second attack does not move. It also makes a save at the start of its turn to shake off statuses." : "No extra attack.");
        UiStrings.Set("gate.control.tip", "Control will not hold it.");
        UiStrings.Set("gate.control.detail", "Slowing, dazing and weakening still work." + (w.SecondAreaAttack ? " A second big area attack comes once per fight." : ""));
        UiStrings.Set("gate.reward.tip", "The best loot of the dungeon.");
        UiStrings.Set("gate.reward.detail", "Paid only if the boss falls.");
        UiStrings.Set("gate.party.tip", "Current HP over maximum HP, with the Wounds already taken off.");
        UiStrings.Set("gate.party.detail", "Each surge heals 25% of a hero's max HP and gets a downed hero back up.");
        UiStrings.Set("gate.leave.tip", "You keep half the loot and lose the boss reward.");
        UiStrings.Set("gate.leave.detail", "Wounds and HP stay as they are.");

        string control = w.ImmuneStunned && w.ImmuneDominated ? "Stunned or Dominated" : w.ImmuneDominated ? "Dominated" : w.ImmuneStunned ? "Stunned" : "nothing";
        var facts = new List<GateFactModel>
        {
            new("Acts", w.Actions >= 2 ? "Twice a turn" : "Once a turn", "gate.acts"),
            new("Cannot be", control, "gate.control"),
            new("Reward", $"{w.RewardFactor:0.#} times a room", "gate.reward"),
        };
        int hp = s.Heroes.Sum(h => h.Hp), max = s.Heroes.Sum(h => h.MaxHp);
        return new GateBossModel($"Final boss of {w.Dungeon}", $"{w.Boss} waits", "This fight can end the run. A defeat sends the party home, and the Wounds you gain go with it.", facts,
            $"{hp} of {max}", s.Heroes.Sum(h => h.Wounds), $"{s.Pool + s.FreeSurges} of {s.PoolMax}", _gateLeaveArmed);
    }

    // ------------------------------------------------------------------------------------------------ the level result (M3.7)

    private static string Rooms(int n) => n == 1 ? "1 room" : $"{n} rooms";

    public TopBarModel BuildResultTopBar() => Snapshot is { Result: { } r }
        ? new TopBarModel($"{r.Dungeon} / Level result", "Loot", (int)Math.Round(r.KeptLoot), "Essence", (int)Math.Round(r.KeptEssence))
        : new TopBarModel("Level result");

    /// <summary>The result of the level as the boards show it (LevelResultIlluminated when the boss fell, LevelFailedIlluminated when the party did, the same layout in gold for a level the party left).</summary>
    public LevelResultScreenModel BuildResult()
    {
        if (Snapshot is not { Result: { } r } s) return new LevelResultScreenModel(ResultTone.Left, "Level over", "", [], [], "", null, null, "Back to the sandbox", "Level result", 0);

        var tone = r.End switch { "Completed" => ResultTone.Cleared, "Left" => ResultTone.Left, _ => ResultTone.Failed };
        string where = $"{r.Dungeon} level {r.LevelInDungeon} of {r.LevelsInDungeon}";
        string title, subtitle;
        switch (tone)
        {
            case ResultTone.Cleared:
                title = r.FinalBoss ? $"{r.Dungeon} cleared" : $"Level {s.Level} cleared";
                subtitle = $"{(r.FinalBoss ? "Final boss" : "Boss")} defeated. Level {r.LevelInDungeon} of {r.LevelsInDungeon}.";
                break;
            case ResultTone.Left:
                title = "You left the level";
                subtitle = $"{where}.";
                break;
            default:
                title = "The party fell";
                subtitle = (r.FellIn is { } kind ? UiStrings.Get($"room.{kind}.name") + ", " : "") + $"{where}.";
                break;
        }

        string room = Rooms(r.RoomsCleared);
        var rewards = new List<ResultRowModel>();
        UiStrings.Set("result.boss.detail", "The reward is paid only for a boss you defeat.");
        if (tone == ResultTone.Cleared)
        {
            UiStrings.Set("result.boss.tip", $"{(r.FinalBoss ? "A final boss" : "A level boss")} pays {r.BossRewardFactor:0.#} times a normal room.");
            UiStrings.Set("result.boss.detail", r.FinalBoss ? "A level boss pays 3 times. The reward is paid only for a boss you defeat." : "A final boss pays 5 times. The reward is paid only for a boss you defeat.");
            rewards.Add(new($"Loot from {room}", Math.Round(r.RoomLoot).ToString()));
            rewards.Add(new($"{(r.FinalBoss ? "Final boss" : "Boss")} reward", Math.Round(r.BossReward).ToString(), TipId: "result.boss"));
            rewards.Add(new("Loot gained", Math.Round(r.KeptLoot).ToString(), Big: true, DividerBefore: true));
            rewards.Add(new("Essence from rooms", Math.Round(r.Essence - r.BossEssence).ToString()));
            rewards.Add(new($"{(r.FinalBoss ? "Final boss" : "Boss")} essence", Math.Round(r.BossEssence).ToString()));
            rewards.Add(new("Essence gained", Math.Round(r.KeptEssence).ToString(), Big: true, DividerBefore: true));
        }
        else
        {
            UiStrings.Set("result.half.tip", "Half the loot of cleared rooms is kept.");
            UiStrings.Set("result.half.detail", "The other half is lost. The boss was not defeated, so there is no boss reward.");
            rewards.Add(new($"Loot from {room}", Math.Round(r.Loot).ToString(), TipId: "result.half"));
            rewards.Add(new("Kept", Math.Round(r.KeptLoot).ToString(), Big: true));
            rewards.Add(new("Essence kept", $"{Math.Round(r.KeptEssence)} of {Math.Round(r.Essence)}", Big: true, DividerBefore: true));
        }

        var heroes = s.Heroes.Select(h => new ResultHeroModel(ShortName(h.Name), Tints[h.Id % Tints.Length], h.NewWounds, h.Wounds >= r.WoundCap,
            r.Gains?.FirstOrDefault(g => g.Hero == h.Id) is { } g ? ResultXp(g) : null, h.Wounds, r.WoundCap)).ToList();
        int up = heroes.Count(h => h.Xp is { } x && x.Level > x.FromLevel);

        string text = tone switch
        {
            ResultTone.Cleared when r.Replay => "A level played again: loot, essence and the clear bonus are a quarter.",
            ResultTone.Cleared => s.Level < 5 ? "The party returns to town." : r.NextLevelExists ? $"The party goes on to level {s.Level + 1}." : "That was the last level.",   // the prologue's levels end in the town
            _ => "The party goes home. The Wounds you gained stay until you cure them.",
        };
        string? note = r.PartyWounds > 0
            ? $"Curing {r.PartyWounds} Wound{(r.PartyWounds == 1 ? "" : "s")} in town would cost {Math.Round(r.CureCost)}, plus the {Math.Round(r.VisitFee)} visit fee."
            : "The party has no Wounds to cure.";
        bool next = tone == ResultTone.Cleared && r.NextLevelExists;
        if (Campaign) return new LevelResultScreenModel(tone, title, subtitle, rewards, heroes, text, note, null, up > 0 ? $"Level up {up} hero{(up == 1 ? "" : "es")}" : "Back to the world map", $"{r.Dungeon} / Level result", (int)Math.Round(r.KeptLoot));
        return new LevelResultScreenModel(tone, title, subtitle, rewards, heroes, text, note, next ? "Back to the sandbox" : null, next ? "Next level" : "Back to the sandbox", $"{r.Dungeon} / Level result", (int)Math.Round(r.KeptLoot));
    }

    private static ResultXpModel ResultXp(HeroGainDto g)
    {
        bool up = g.Level > g.FromLevel;
        int total = g.Kills + g.Bonus;
        string note = g.ToNext == 0 ? "no further XP" : up ? $"Level {g.FromLevel} → {g.Level}" : total > 0 ? $"+{total} this level" : $"{g.ToNext - g.Xp} to level {g.Level + 1}";
        var bar = new XpBarModel(g.Level, g.Xp, g.ToNext, note, up ? g.Xp : Math.Min(total, g.Xp), up ? g.FromLevel : 0);
        return new ResultXpModel(bar, g.FromLevel, g.Level, g.Kills, g.Bonus, Controls.XpKit.Rate(g.Rate), g.Percent);
    }

    private static readonly IReadOnlyList<LegendRow> MockLegend =
    [
        new("Stairs up", "start; leave and keep half the loot"),
        new("Guard post", "easy fight"),
        new("Barracks", "normal fight"),
        new("Elite lair", "hard fight"),
        new("Boss room", "ends the level; door after 6 rooms"),
    ];

    /// <summary>Before the first snapshot: an empty map, so the screen has something to draw.</summary>
    private static DungeonScreenModel MockDungeonShell() =>
        new(new MapPanelModel("Level map", "", new DungeonMapState { Rooms = [], Links = [], FogOn = true }, "Waiting for the server."), new SurgePoolModel(0, 1, ""), new BossDoorModel(0, 6, ""),
            "", "", MockLegend, "");
}
