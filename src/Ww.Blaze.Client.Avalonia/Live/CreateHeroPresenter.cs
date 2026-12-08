using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The new hero screen's logic (plan M5.2): the options come from the server, each pick is kept here, the starting numbers are asked from the server whenever the picks are complete,
/// and Recruit sends <see cref="CreateHeroCmd"/>. No rules here: what a race or class gives, the pool and the numbers are the server's.
/// </summary>
public sealed class CreateHeroPresenter : INewHeroActions
{
    private readonly GameClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;
    private HeroOptionsReply? _options;
    private HeroNumbersDto? _numbers;
    private NewHeroState _state = new(null, null, "heavy", null, null, null, "");

    public CreateHeroPresenter(GameClient client) => _client = client;

    public event Action? Changed;

    /// <summary>Set by the game view: the hero was recruited, the world is on screen.</summary>
    public Func<Task>? Recruited { get; set; }

    /// <summary>Set by the game view: back to the menu.</summary>
    public Action? Back { get; set; }

    public string? Notice { get; private set; }
    public bool Busy => _running > 0;
    public NewHeroState State => _state;
    public HeroNumbersDto? Numbers => _numbers;

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    /// <summary>Starts a fresh screen: nothing picked, the options asked again.</summary>
    public Task OpenAsync()
    {
        _state = new NewHeroState(null, null, "heavy", null, null, null, "");
        _numbers = null;
        Notice = null;
        return Run(async () => _options = ((HeroOptionsReply)await _client.RequestAsync(q => new HeroOptionsQuery(q))));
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

    private HeroPickDto? Pick()
    {
        var s = _state;
        return s.Race is null || s.Aura is null || s.Class is null || s.RacePoint is null || s.ClassPoint is null ? null : new HeroPickDto(s.Class, s.Race, s.Aura, s.RacePoint, s.ClassPoint, s.Name.Trim().Length > 0 ? s.Name : "Hero");
    }

    private void Update(NewHeroState next)
    {
        _state = next;
        Notice = null;
        _ = Run(async () =>
        {
            if (Pick() is { } pick && (await _client.RequestAsync(q => new HeroPreviewQuery(q, pick))) is HeroPreviewReply r) _numbers = r.Numbers;
            else if (Pick() is null)
            {
                // attributes are shown as soon as a race and a class are picked, even before the aura
                var s = _state;
                if (s.Race is not null && s.Class is not null && s.RacePoint is not null && s.ClassPoint is not null && _client.Connected
                    && await _client.RequestAsync(q => new HeroPreviewQuery(q, new HeroPickDto(s.Class, s.Race, "Ally", s.RacePoint, s.ClassPoint, "Hero"))) is HeroPreviewReply r2) _numbers = r2.Numbers;
                else _numbers = null;
            }
        });
    }

    public void RacePicked(string id)
    {
        var race = _options?.Races.FirstOrDefault(r => r.Id == id);
        if (race is null) return;
        var rp = _state.RacePoint == race.First || _state.RacePoint == race.Second ? _state.RacePoint : race.First;
        // an empty or suggested name is replaced by a suggestion of the race (names.md 4); a typed name stays
        string name = _state.Name.Trim().Length == 0 || HeroNamePool.IsSuggestion(_state.Name) ? HeroNamePool.Suggest(id, null) : _state.Name;
        Update(_state with { Race = id, RacePoint = rp, Name = name });
    }

    public void AuraPicked(string side) => Update(_state with { Aura = side });

    public void ArmorTabPicked(string armor)
    {
        var keep = _options?.Classes.FirstOrDefault(c => c.Id == _state.Class)?.Armor == armor;
        Update(keep ? _state with { Armor = armor } : _state with { Armor = armor, Class = null, ClassPoint = null });
    }

    public void ClassPicked(string id)
    {
        var cls = _options?.Classes.FirstOrDefault(c => c.Id == id);
        if (cls is null) return;
        var cp = _state.ClassPoint == cls.Primary || _state.ClassPoint == cls.Second ? _state.ClassPoint : cls.Primary;
        Update(_state with { Class = id, Armor = cls.Armor, ClassPoint = cp });
    }

    public void RacePointPicked(string attribute) => Update(_state with { RacePoint = attribute });

    public void ClassPointPicked(string attribute) => Update(_state with { ClassPoint = attribute });

    public void NameChanged(string name) => _state = _state with { Name = name };

    public void BackClicked() => Back?.Invoke();

    public void RecruitClicked()
    {
        if (_running > 0 || Pick() is not { } pick) return;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new CreateHeroCmd(q, pick));
            if (!result.Ok)
            {
                Notice = result.Refusal switch
                {
                    Refusals.NameEmpty => "Give your hero a name.",
                    Refusals.NameTooLong => "The name is too long (20 letters at most).",
                    Refusals.NameCharacters => "A name has letters, spaces, hyphens and apostrophes only.",
                    Refusals.HasParty => "This world already has a hero.",
                    _ => $"Not allowed: {result.Refusal}.",
                };
                return;
            }
            await _client.FlushAsync();
            if (Recruited is { } done) await done();
        });
    }

    public NewHeroModel? BuildModel() => _options is null ? null : new NewHeroModel(_options, _state, _numbers, Notice, Busy);

    public TopBarModel BuildTopBar() => new("New hero");
}
