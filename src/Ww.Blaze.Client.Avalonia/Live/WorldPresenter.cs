using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Avalonia.Text;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The live world map's logic (plan M4.2): the server's <see cref="WorldSnapshot"/> becomes the model the map draws, and the player's click on Enter becomes <see cref="EnterLevelCmd"/>.
/// No rules here: which dungeon is open, which level is next and the costs all come from the snapshot; a refusal is shown in the panel.
/// </summary>
public sealed class WorldPresenter : IWorldActions, IPrologueActions
{
    private readonly GameClient _client;
    private readonly UiCommand _ui;

    public WorldPresenter(GameClient client)
    {
        _client = client;
        _ui = new UiCommand(n => Notice = n, () => Changed?.Invoke());
    }

    /// <summary>The screen changed (a new model is ready).</summary>
    public event Action? Changed;

    /// <summary>The last thing the server refused, shown in the panel until the next action.</summary>
    public string? Notice { get; private set; }

    public WorldSnapshot? Snapshot => _client.World;

    public void Refresh() => Changed?.Invoke();

    /// <summary>Opens the hero sheet overlay (set by the game view).</summary>
    public Action? OpenSheet { get; set; }

    public void HeroSheetsClicked() => OpenSheet?.Invoke();

    public Task WhenIdleAsync() => _ui.WhenIdleAsync();

    private Task Run(Func<Task> op) => _ui.RunAsync(op);

    /// <summary>Development only: puts a preset party on the world map with the prologue behind it.</summary>
    public Task StartCampaignAsync(string preset, int highestCleared = 5, double loot = 0, int[]? wounds = null, double essence = 0, string[]? runes = null) => Run(async () =>
    {
        var reply = await _client.RequestAsync(q => new StartSandboxCampaign(q, preset, highestCleared, loot, wounds, essence, runes));
        Notice = reply is Refused r ? $"The server refused the campaign: {r.Reason}." : null;
        await _client.FlushAsync();
    });

    private int? _picked;   // a cleared level chosen to play again; null: the next one

    /// <summary>The last level the stepper reaches: the next one, or the last one when the campaign is finished.</summary>
    private static int Top(WorldSnapshot w) => w.Finished ? w.HighestCleared : w.NextLevel;

    /// <summary>The level Enter starts.</summary>
    private int Chosen(WorldSnapshot w) => _picked is { } p && w.ReplayFrom > 0 && p >= w.ReplayFrom && p <= Top(w) ? p : Top(w);

    public void LevelStepClicked(int step)
    {
        if (Snapshot is not { ReplayFrom: > 0 } w || _ui.Busy) return;
        _picked = Math.Clamp(Chosen(w) + step, w.ReplayFrom, Top(w));
        Notice = null;
        Changed?.Invoke();
    }

    public void EnterLevelClicked()
    {
        if (Snapshot is not { } w || w is { Finished: true, ReplayFrom: 0 } || _ui.Busy) return;
        int level = Chosen(w);
        Notice = null;
        _picked = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new EnterLevelCmd(q, level));
            await _client.FlushAsync();
            if (!result.Ok) Notice = result.Refusal == Refusals.LevelNotAvailable ? "That floor is not open." : $"Not allowed: {result.Refusal}.";
        });
    }

    public void TownClicked()
    {
        if (Snapshot is null || _ui.Busy) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new GoToTownCmd(q));
            await _client.FlushAsync();
            if (!result.Ok) Notice = $"Not allowed: {result.Refusal}.";
        });
    }

    /// <summary>The first five levels are the prologue (M5.4): the road to town replaces the world map until the party reaches it.</summary>
    public bool IsPrologue => Snapshot is { Finished: false, NextLevel: >= 1 and <= 5 };

    /// <summary>Levels 2 to 4 are quests taken in the town (any order): from the world map the way there is the town.</summary>
    private bool AtTownQuests => Snapshot is { NextLevel: >= 2 and <= 4 };

    public void BeginClicked()
    {
        if (AtTownQuests) TownClicked();
        else EnterLevelClicked();
    }

    public PrologueModel? BuildPrologue()
    {
        if (!IsPrologue || Snapshot is not { } w) return null;
        int level = w.NextLevel;
        string[] quests = ["Reopen the temple", "Relight the forge", "Reclaim the party hall"];
        var stops = new List<PrologueStop> { new(1, Words.Floor(1), "Alone", level == 1, level > 1) };
        string[] places = ["temple", "forge", "party hall"];
        for (int p = 0; p < 3; p++) stops.Add(new PrologueStop(p + 2, quests[p], "", false,   // the quest name says what it opens (V4)
             (w.Unlocked & (1 << p)) != 0, Group: true));
        stops.Add(new PrologueStop(5, Words.Floor(5), "The road out", level == 5, false));
        bool wounds = (w.Unlocked & 1) != 0;
        string rooms = (level <= 3 ? "Rooms hold single weak creatures. " : "Rooms hold full monsters, as in the rest of the game. ") + $"{w.Rooms} rooms, then a boss" + (level <= 2 ? " with one action only." : level <= 3 ? " with two actions." : " alone.");
        var notes = new List<(string, string, string)>();
        if (wounds) notes.Add(("Wounds count", "The temple is open.", "Heroes who drop gain Wounds, loot is kept as in the rest of the game, and the temple cures them."));
        else notes.Add(("No Wounds yet", "The temple is shut.", "Heroes can drop to 0 HP, but nothing is lost for it. Wounds start to matter once the temple is open."));
        if (level == 1) notes.Add(("Surges heal fully", "On floor 1, one surge is enough.", "Until floor 2 a surge restores a hero completely. After that a surge heals a quarter of max HP, as in the rest of the game."));
        if (!wounds) notes.Add(("Defeat is a free retry", "No loot lost, nothing to pay.", "If the party falls, the floor starts again. HP is restored between floors. This holds until the temple is open."));
        string title = level == 1 ? "You wake in the dark" : level == 5 ? "The road out" : "The town";
        return new PrologueModel(level, stops, Words.Floor(level, 5), title, "", rooms, notes,
            [.. w.Heroes.Select(h => HeroView.ShortName(h.Name))], AtTownQuests ? "Go to the town" : $"Begin {Words.FloorInText(level)}", !_ui.Busy, Notice);
    }

    public TopBarModel BuildTopBar() => IsPrologue ? new TopBarModel($"Prologue / {Words.Floor(Snapshot!.NextLevel, 5)}") : Snapshot is { } w
        ? new TopBarModel("World map", "Loot", (int)Math.Round(w.Loot), "Essence", (int)Math.Round(w.Essence))
        : new TopBarModel("World map");


    /// <summary>The party rail on the world map: every hero at full HP (the party heals between levels) with his Wounds, and the Wounds in the party as the footer.</summary>
    public PartyRailModel BuildRail()
    {
        if (Snapshot is not { } w) return new PartyRailModel(0, [], new RailFooterModel("Wounds in party", "-"));
        int level = w.Finished ? Math.Max(1, w.HighestCleared) : w.NextLevel;
        var heroes = w.Heroes.Select(h => new HeroTileModel(HeroView.ShortName(h.Name), HeroView.Kind(h.RaceId, h.ClassId), h.Level > 0 ? h.Level : level, h.MaxHp, h.MaxHp, h.Wounds, [], HeroView.Tint(h.Id))).ToList();
        return new PartyRailModel(heroes.Count > 0 ? heroes.Max(h => h.Level) : 1, heroes, new RailFooterModel("Wounds in party", w.Heroes.Sum(h => h.Wounds).ToString()));
    }


    public WorldScreenModel BuildScreen()
    {
        if (Snapshot is not { } w) return MockWorld.Model;

        static string Voice(WorldDungeonDto d) =>
            (d.HeroFrom > 0 ? Words.ForHeroes(d.HeroFrom, d.HeroTo) : $"{d.LastLevel - d.FirstLevel + 1} floors") + ", " + (d.State switch { "done" => "cleared", "locked" => "locked", _ => $"{d.Cleared} cleared" });
        var entry = w.XpLevels?.FirstOrDefault(x => x.Level == Chosen(w));
        var xp = XpKit.Warning(entry);
        var nodes = new List<WorldNodeModel> { new("Town", "temple, forge, party hall", WorldNodeState.Normal) };
        nodes.AddRange(w.Dungeons.Select(d => new WorldNodeModel(d.Name, Voice(d), d.State == "current" ? WorldNodeState.Current : d.State == "locked" ? WorldNodeState.Locked : WorldNodeState.Normal,
            Chosen(w) >= d.FirstLevel && Chosen(w) <= d.LastLevel ? xp : null)));

        int level = Chosen(w);
        bool replay = level <= w.HighestCleared;
        int index = w.Dungeons.ToList().FindIndex(d => level >= d.FirstLevel && level <= d.LastLevel);
        if (index < 0) index = 0;
        var d0 = w.Dungeons[index];
        int floor = level - d0.FirstLevel + 1, floors = d0.LastLevel - d0.FirstLevel + 1;
        int wounds = w.Heroes.Sum(h => h.Wounds);
        var warning = Notice;
        bool finalBoss = replay ? level == d0.LastLevel : w.NextIsFinalBoss;
        if (warning is null && wounds > 0)
            warning = $"{wounds} Wound{(wounds == 1 ? "" : "s")} in the party. Each lowers a hero's maximum HP." + (finalBoss ? " Full HP for the final boss is worth a trip to the temple." : "");

        string progress = replay ? $"{(w.Finished ? "Every dungeon is cleared. " : "")}{Words.Floor(floor, floors)} again pays a quarter of the loot and essence, and less XP."
            : $"{Words.Floor(floor, floors)} is next" + (w.NextIsFinalBoss ? ", and it ends in the final boss." : ".");
        // one line under the buttons; the rest is the tip on Go to town (V6)
        string town = $"Town visit: {Math.Round(w.VisitFee)} loot, paid on arrival.";
        string townTip = $"A visit costs {Math.Round(w.VisitFee)} loot" + (wounds > 0 ? $", plus {Math.Round(w.CureCost / wounds)} for each Wound cured. " : ". ")
                         + "The fee is paid when you arrive and not again until the next visit. Wounds you do not cure keep your maximum HP lower.";
        var panel = new WorldPanelModel($"Dungeon {index + 1} of {w.Dungeons.Count}" + (d0.HeroFrom > 0 ? $" · {Words.ForHeroes(d0.HeroFrom, d0.HeroTo)}" : ""), d0.Name, d0.LastLevel - d0.FirstLevel + 1, d0.Cleared, progress,
            w.Rooms.ToString(), $"{w.BossDoorNeeded} rooms", w.PoolOnEntry.ToString(), warning, replay ? Words.ReplayFloor(floor) : Words.EnterFloor(floor), true, true, town,
            w.ReplayFrom > 0 ? Words.Floor(floor, floors) : null, level > w.ReplayFrom, level < Top(w),
            entry is null ? null : xp is null ? "full" : $"{w.Heroes.Count - xp.Cuts.Count} full, {xp.Cuts.Count} reduced", xp, townTip);
        return new WorldScreenModel(nodes, panel);
    }
}
