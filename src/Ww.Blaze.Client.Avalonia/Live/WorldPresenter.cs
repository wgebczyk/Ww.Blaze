using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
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
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;

    public WorldPresenter(GameClient client) => _client = client;

    /// <summary>The screen changed (a new model is ready).</summary>
    public event Action? Changed;

    /// <summary>The last thing the server refused, shown in the panel until the next action.</summary>
    public string? Notice { get; private set; }

    public WorldSnapshot? Snapshot => _client.World;

    public void Refresh() => Changed?.Invoke();

    /// <summary>Opens the hero sheet overlay (set by the game view).</summary>
    public Action? OpenSheet { get; set; }

    public void HeroSheetsClicked() => OpenSheet?.Invoke();

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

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

    /// <summary>Development only: puts a preset party on the world map with the prologue behind it.</summary>
    public Task StartCampaignAsync(string preset, int highestCleared = 5, double loot = 0, int[]? wounds = null, double essence = 0, string[]? runes = null) => Run(async () =>
    {
        var reply = await _client.RequestAsync(q => new StartSandboxCampaign(q, preset, highestCleared, loot, wounds, essence, runes));
        Notice = reply is Refused r ? $"The server refused the campaign: {r.Reason}." : null;
        await _client.FlushAsync();
    });

    public void EnterLevelClicked()
    {
        if (Snapshot is not { Finished: false } w || _running > 0) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new EnterLevelCmd(q, w.NextLevel));
            await _client.FlushAsync();
            if (!result.Ok) Notice = result.Refusal == "LevelNotAvailable" ? "That level is not open." : $"Not allowed: {result.Refusal}.";
        });
    }

    public void TownClicked()
    {
        if (Snapshot is null || _running > 0) return;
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

    public void BeginClicked() => EnterLevelClicked();

    public PrologueModel? BuildPrologue()
    {
        if (!IsPrologue || Snapshot is not { } w) return null;
        int level = w.NextLevel;
        string[] voices = ["Alone", "A second hero joins", "A third hero joins", "The party is complete", "Reach town"];
        var stops = Enumerable.Range(1, 5).Select(l => new PrologueStop(l, $"Level {l}", voices[l - 1], l == level, l < level)).ToArray();
        string rooms = (level <= 3 ? "Rooms hold single weak creatures. " : "Rooms hold full monsters, as in the rest of the game. ") + $"{w.Rooms} rooms, then a boss" + (level <= 2 ? " with one action only." : level <= 3 ? " with two actions." : " alone.");
        var notes = new List<(string, string, string)>
        {
            ("No Wounds", "There is no town to cure them yet.", "Heroes can drop to 0 HP, but nothing is lost for it. Wounds start to matter from level 6."),
        };
        if (level == 1) notes.Add(("Surges heal fully", "At level 1, one surge is enough.", "Until level 2 a surge restores a hero completely. After that a surge heals a quarter of max HP, as in the rest of the game."));
        notes.Add(("Defeat is a free retry", "No loot lost, nothing to pay.", "If the party falls, the level starts again. HP is restored between levels. This only holds until the party reaches town."));
        string title = level == 1 ? "You wake in the dark" : $"Level {level}";
        return new PrologueModel(level, stops, $"Level {level}", title, "[Story text. Where the party is, why, and what it is looking for. Not written yet.]", rooms, notes,
            [.. w.Heroes.Select(h => CombatPresenter.DisplayName(h.Name).Split(' ').Last())], $"Begin level {level}", _running == 0, Notice);
    }

    public TopBarModel BuildTopBar() => IsPrologue ? new TopBarModel($"Prologue / Level {Snapshot!.NextLevel} of 5") : Snapshot is { } w
        ? new TopBarModel("World map", "Loot", (int)Math.Round(w.Loot), "Essence", (int)Math.Round(w.Essence))
        : new TopBarModel("World map");

    private static readonly string[] Tints = ["#e2b857", "#6fb0d6", "#7fc9a0", "#d98fc7", "#c9a27f", "#9a8fe0"];

    /// <summary>The party rail on the world map: every hero at full HP (the party heals between levels) with his Wounds, and the Wounds in the party as the footer.</summary>
    public PartyRailModel BuildRail()
    {
        if (Snapshot is not { } w) return new PartyRailModel(0, [], new RailFooterModel("Wounds in party", "-"));
        int level = w.Finished ? Math.Max(1, w.HighestCleared) : w.NextLevel;
        var heroes = w.Heroes.Select(h => new HeroTileModel(CombatPresenter.DisplayName(h.Name).Split(' ').Last(), h.ClassId.Length > 0 ? char.ToUpperInvariant(h.ClassId[0]) + h.ClassId[1..] : ClassName(h.Name), level, h.MaxHp, h.MaxHp, h.Wounds, [], Tints[h.Id % Tints.Length])).ToList();
        return new PartyRailModel(level, heroes, new RailFooterModel("Wounds in party", w.Heroes.Sum(h => h.Wounds).ToString()));
    }

    private static string ClassName(string name) { var p = CombatPresenter.DisplayName(name).Split(' '); return p.Length > 1 ? string.Join(' ', p[..^1]) : "Hero"; }

    public WorldScreenModel BuildScreen()
    {
        if (Snapshot is not { } w) return MockWorld.Model;

        static string Voice(WorldDungeonDto d) =>
            $"levels {d.FirstLevel} to {d.LastLevel}, " + (d.State switch { "done" => "cleared", "locked" => "locked", _ => $"{d.Cleared} cleared" });
        var nodes = new List<WorldNodeModel> { new("Town", "temple, forge, party hall", WorldNodeState.Normal) };
        nodes.AddRange(w.Dungeons.Select(d => new WorldNodeModel(d.Name, Voice(d), d.State == "current" ? WorldNodeState.Current : d.State == "locked" ? WorldNodeState.Locked : WorldNodeState.Normal)));

        int index = Math.Max(0, w.Dungeons.ToList().FindIndex(d => d.State == "current"));
        if (w.Finished) index = w.Dungeons.Count - 1;
        var d0 = w.Dungeons[index];
        int wounds = w.Heroes.Sum(h => h.Wounds);
        var warning = Notice;
        if (warning is null && wounds > 0)
            warning = $"{wounds} Wound{(wounds == 1 ? "" : "s")} in the party. Each lowers a hero's maximum HP." + (w.NextIsFinalBoss ? " Full HP for the final boss is worth a trip to the temple." : "");

        string progress = w.Finished ? "Every dungeon is cleared." : $"Level {w.NextLevel} is next" + (w.NextIsFinalBoss ? ", and it ends in the final boss." : ".");
        string town = $"A visit costs {Math.Round(w.VisitFee)} loot" + (wounds > 0 ? $", plus {Math.Round(w.CureCost / wounds)} for each Wound cured. " : ". ")
                      + "The fee is paid when you arrive. Wounds you do not cure keep your maximum HP lower.";
        var panel = new WorldPanelModel($"Dungeon {index + 1} of {w.Dungeons.Count} · levels {d0.FirstLevel} to {d0.LastLevel}", d0.Name, d0.LastLevel - d0.FirstLevel + 1, d0.Cleared, progress,
            w.Rooms.ToString(), $"{w.BossDoorNeeded} rooms", w.PoolOnEntry.ToString(), warning, w.Finished ? "Campaign cleared" : $"Enter level {w.NextLevel}", !w.Finished, true, town);
        return new WorldScreenModel(nodes, panel);
    }
}
