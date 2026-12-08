using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The live level-up screen (plan M5.3): the snapshot names the heroes and their paths, the upgrade pick is a command, and the attribute points are moved with the same preview the party hall uses
/// (<see cref="RespecPreviewQuery"/>, free here because only the level's new points may move). Confirm applies every moved hero and goes to the world map; Decide later goes without applying.
/// No rules here: the floor, the pool, the numbers and what is free all come from the server.
/// </summary>
public sealed class LevelUpPresenter : ILevelUpActions
{
    private static readonly string[] Attributes = ["Might", "Agility", "Mind"];

    private readonly GameClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<int, int[]> _draft = [];
    private readonly Dictionary<int, RespecPreviewDto> _preview = [];
    private int _running;
    private int _hero;

    public LevelUpPresenter(GameClient client) => _client = client;

    public event Action? Changed;

    /// <summary>Set by the game view: the screen is done, the world map is on its way.</summary>
    public Func<Task>? Left { get; set; }

    public string? Notice { get; private set; }
    public int Hero => _hero;
    public LevelUpSnapshot? Snapshot => _client.LevelUp;
    public RespecPreviewDto? Preview => _preview.GetValueOrDefault(_hero);

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    /// <summary>The screen was opened afresh: drafts are forgotten and the numbers of the first hero with a new level are asked.</summary>
    public void Reset()
    {
        _draft.Clear(); _preview.Clear(); _hero = Snapshot?.Focus ?? 0; Notice = null;
        Reload(_hero);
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

    private void Reload(int hero)
    {
        _draft.TryGetValue(hero, out var d);
        _ = Run(async () =>
        {
            if (await _client.RequestAsync(q => new RespecPreviewQuery(q, hero, d?[0], d?[1], d?[2])) is RespecPreviewReply r)
            {
                _preview[hero] = r.Preview;
                _draft.TryAdd(hero, [r.Preview.NewMight, r.Preview.NewAgility, r.Preview.NewMind]);
            }
        });
    }

    public void HeroPicked(int hero)
    {
        if (hero == _hero || Snapshot is not { } s || hero < 0 || hero >= s.Heroes.Count) return;
        _hero = hero; Notice = null;
        Changed?.Invoke();
        if (!_preview.ContainsKey(hero)) Reload(hero);
    }

    public void UpgradePicked(int hero, string powerId)
    {
        if (_running > 0) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new PickUpgradeCmd(q, hero, powerId));
            await _client.FlushAsync();
            if (!result.Ok) Notice = result.Refusal switch { Refusals.NoUpgradeToPick => "No upgrade to pick.", Refusals.PowerFull => "That power already has 6 sockets.", var o => $"Not allowed: {o}." };
        });
    }

    public void AttributeChanged(int attribute, int value)
    {
        if (!_draft.TryGetValue(_hero, out var d) || attribute is < 0 or > 2 || d[attribute] == value) return;
        d[attribute] = value;
        Notice = null;
        Reload(_hero);
    }

    /// <summary>The free points where the server suggests them (on top of what the hero already had placed).</summary>
    public void SuggestClicked()
    {
        if (Preview is { } p) Place([p.SuggestedMight, p.SuggestedAgility, p.SuggestedMind]);
    }

    /// <summary>Back to the points as they were.</summary>
    public void ResetClicked()
    {
        if (Preview is { } p) Place([p.Might, p.Agility, p.Mind]);
    }

    private void Place(int[] values)
    {
        if (!_draft.TryGetValue(_hero, out var d) || d.SequenceEqual(values)) return;
        values.CopyTo(d, 0);
        Notice = null;
        Reload(_hero);
    }

    public void DecideLaterClicked() => Leave(apply: false);

    public void ConfirmClicked() => Leave(apply: true);

    private void Leave(bool apply)
    {
        if (_running > 0) return;
        Notice = null;
        _ = Run(async () =>
        {
            if (apply)
                foreach (var (hero, p) in _preview.Where(kv => !_draft[kv.Key].SequenceEqual([kv.Value.Might, kv.Value.Agility, kv.Value.Mind])).ToArray())
                {
                    if (!p.Valid || !p.Free) { Notice = "Those points cannot be placed like that."; return; }
                    var d = _draft[hero];
                    var result = await _client.CommandAsync(q => new RespecCmd(q, hero, d[0], d[1], d[2]));
                    if (!result.Ok) { Notice = $"Not allowed: {result.Refusal}."; return; }
                }
            var left = await _client.CommandAsync(q => new LeaveLevelUpCmd(q));
            await _client.FlushAsync();
            if (!left.Ok) { Notice = $"Not allowed: {left.Refusal}."; return; }
            if (Left is { } done) await done();
        });
    }

    // ------------------------------------------------------------------------------------------------ model

    private static string Sign(int v) => (v >= 0 ? "+" : "−") + Math.Abs(v);

    private static RespecNumberModel Number(RespecChangeDto c) =>
        new(c.Name, c.Name == "Attack" ? Sign(c.Was) : c.Was.ToString(), c.Name == "Attack" ? Sign(c.Now) : c.Now.ToString(), c.Now.CompareTo(c.Was));

    public LevelUpModel? BuildModel()
    {
        if (Snapshot is not { } s || _hero >= s.Heroes.Count) return null;
        var attrs = new List<RespecAttributeModel>();
        var changes = new List<RespecNumberModel>();
        string note = "You can move these points again, free, until you enter the next room. After that a respec in town costs loot.";
        bool can = true;
        string? why = null;
        int free = 0, left = 0;
        int[] added = [0, 0, 0];
        bool suggest = false, reset = false;
        if (Preview is { } p && _draft.TryGetValue(_hero, out var d))
        {
            int unplaced = p.Pool - d.Sum();
            free = Math.Max(0, p.Pool - p.Might - p.Agility - p.Mind);
            left = unplaced;
            added = [d[0] - p.Might, d[1] - p.Agility, d[2] - p.Mind];
            suggest = free > 0 && !d.SequenceEqual([p.SuggestedMight, p.SuggestedAgility, p.SuggestedMind]);
            reset = added.Any(x => x != 0);
            int[] now = [p.Might, p.Agility, p.Mind];
            for (var i = 0; i < 3; i++)
            {
                int diff = d[i] - now[i];
                attrs.Add(new RespecAttributeModel(Attributes[i], p.Roles[i], d[i], p.Floor, d[i] + Math.Max(0, unplaced), diff != 0 ? $"was {now[i]}" : null, diff == 0 ? null : (diff > 0 ? "+" : "−") + Math.Abs(diff)));
            }
            changes.AddRange(p.Changes.Where(c => c.Now != c.Was || c.Name is "Fortitude" or "Will" or "Attack").Select(Number));
            if (unplaced != 0) note = unplaced > 0 ? $"{unplaced} point{(unplaced == 1 ? "" : "s")} still to place." : $"{-unplaced} point{(unplaced == -1 ? "" : "s")} too many.";
            if (p.Moved > 0 && !p.Free) { can = false; why = "Only the new points move here. Anything more is a respec in the party hall."; }
            else if (!p.Valid) { can = false; why = p.WhyNot; }
        }
        return new LevelUpModel(s, _hero, attrs, note, changes, null, can, why, Notice, _running > 0, free, left, added, suggest, reset);
    }

    public TopBarModel BuildTopBar() => new("Level cleared / Level up");   // the board has no counters here
}
