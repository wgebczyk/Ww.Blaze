using Microsoft.Extensions.Logging;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// What a handler gets (A1 step 6): the session's parts, and the moves several handlers share. Used by the session actor's loop only.
/// Memory never runs ahead of the store: a change is saved first and then taken over (<see cref="Commit"/>); where the engine has already moved on
/// (a level's checkpoint, a fight that broke) the session throws its state away and loads it again (<see cref="Reload"/>).
/// </summary>
internal sealed class SessionContext
{
    public SessionContext(string playerId, ServerOptions options, StoreThread store, ILogger log, Action<int, int> postTimeout)
    {
        PlayerId = playerId;
        Options = options;
        Log = log;
        Out = new Outbox();
        Saves = new SessionSaves(playerId, store, log);
        Fight = new FightController(Out, options.ReactionTimeout, postTimeout);
        State = new SessionState(Fight);
        Screen = new ScreenRenderer(Out, State, Fight);
    }

    public string PlayerId { get; }
    public ServerOptions Options { get; }
    public ILogger Log { get; }
    public Outbox Out { get; }
    public SessionSaves Saves { get; }
    public FightController Fight { get; }
    public SessionState State { get; }
    public ScreenRenderer Screen { get; }

    /// <summary>A change to the campaign between levels: stored first, then taken over. If the store fails, nothing changed.
    /// The loadouts are brought in line with the party and the heroes' levels, and a world without a seed gets one, here and on load (<see cref="SessionSaves.Normalize"/>).</summary>
    public async Task Commit(R.CampaignState campaign, PartySpec? party = null)
    {
        party ??= State.Party!;
        campaign = SessionSaves.Normalize(campaign, party);
        await Saves.SaveCampaign(party, campaign);
        (State.Campaign, State.Party) = (campaign, party);
    }

    /// <summary>A message is not taken: a command hears it in a <see cref="CommandResult"/>, anything else in a <see cref="Refused"/> (A1 step 9).</summary>
    /// <param name="detail">Empty for none.</param>
    public void TurnAway(MessageKind kind, long seq, string code, string? detail)
    {
        if (detail == "") detail = null;
        if (kind == MessageKind.Command) Out.Fail(seq, code, detail);
        else Out.Refuse(seq, code, detail);
    }

    /// <summary>A command is refused by the rules; a wrong mode says the mode, like a guard does.</summary>
    public void Fail(long seq, string code, string? detail = null) => Out.Fail(seq, code, code == Refusals.WrongMode ? Screen.ModeName() : detail);

    /// <summary>
    /// The end of a campaign command (A1 step 8): a refusal is sent as it is (a wrong mode with the mode); a change is committed, confirmed and,
    /// when <paramref name="show"/> is given, the screen sent again in reply to it.
    /// </summary>
    /// <param name="committed">Runs after the commit and before the screen is sent (what the screen shows besides the campaign).</param>
    public async Task CommitAndReply(long seq, Outcome outcome, long? show, Action? committed = null)
    {
        if (outcome.Refusal is { } why) { Fail(seq, why, outcome.Detail); return; }
        await Commit(outcome.State, outcome.Party);
        committed?.Invoke();
        Out.Ok(seq);
        if (show is { } replyTo) Screen.SendCurrent(replyTo);
    }

    /// <summary>Keeps the campaign's mode in step with what the session shows (map, fight, result), through the machine's legal moves.</summary>
    public void SyncCampaign()
    {
        if (State.Campaign is not { } c || State.RunMode is not { } want) return;
        if (c.Mode == want) return;
        var step = want switch
        {
            R.GameMode.Combat => R.CampaignMachine.StartFight(c),
            R.GameMode.LevelResult => R.CampaignMachine.EndLevel(c),
            _ => R.CampaignMachine.EndFight(c),
        };
        if (step.Ok) State.Campaign = step.State;
        else Log.LogWarning("Session {Player}: campaign could not go from {From} to {To}", PlayerId, c.Mode, want);
    }

    /// <summary>Picks up what the player left (a restart, a crash, a reload): the level at its last checkpoint, back on the map, or the campaign between levels. Nothing stored leaves memory as it is.</summary>
    public async Task ResumeLevel()
    {
        if (await Saves.Load() is not { } found) return;
        (State.Party, State.Level, State.Campaign, State.Dungeon) = (found.Party, found.Level, found.Campaign, found.Run);
        if (found.Run is { Phase: R.DungeonPhase.Fight, Fight: { } fight }) Fight.Resume(fight);   // a fight saved in the middle goes back on screen (the caller sends it)
        SyncCampaign();
    }

    /// <summary>Throws memory away and loads what is stored.</summary>
    public async Task Reload()
    {
        DropEverything();
        (State.Campaign, State.Party, State.Level) = (null, null, null);
        await ResumeLevel();
    }

    /// <summary>The fight and the level leave memory (the party and the campaign stay).</summary>
    public void DropEverything()
    {
        Fight.Drop();
        State.Dungeon = null;
    }

    /// <summary>Writes the run's last checkpoint when it is newer than the one stored.</summary>
    public async Task Checkpoint()
    {
        if (State.Dungeon is null || State.Party is null || State.Level is null || !Saves.IsBehind(State.Dungeon)) return;
        SyncCampaign();
        await Saves.Checkpoint(State.Dungeon, State.Party, State.Level, State.Campaign);
    }

    /// <summary>A fight of the level ended (the dungeon state has settled it): save the checkpoint and the combat log. The fight view stays until the player continues.</summary>
    public async Task AfterDungeonFight()
    {
        if (State.Dungeon is not { } d) return;
        if (State.Campaign is { } c)
            State.Campaign = c with { BestiaryKills = new R.ValueMap<string, int>(d.BestiaryKills) };
        await Checkpoint();
        await Saves.LogFight(d);
    }

    /// <summary>A command for the fight on screen, from the player or the reaction timeout; then the timer is armed for what the fight waits on next.</summary>
    public async Task Apply(R.Command cmd, long? replyTo)
    {
        if (Fight.Apply(cmd, replyTo, State.Dungeon))
        {
            if (State.Dungeon is { Phase: not R.DungeonPhase.Fight }) await AfterDungeonFight();
            else if (State.Dungeon is not null) await Checkpoint();   // the fight's new state (a level's fight checkpoints every command)
        }
        Fight.ArmTimeout();
    }
}

/// <summary>What a campaign command comes to: the next state, or why not (A1 step 8). One type for the machine's steps and the armory's changes.</summary>
/// <param name="Party">The party, when the command changes it (a hero joins).</param>
internal readonly record struct Outcome(R.CampaignState State, string? Refusal = null, PartySpec? Party = null, string? Detail = null)
{
    public static Outcome From(R.CampaignStep step) => new(step.State, step.Ok ? null : step.Refusal.ToString());
    public static Outcome From(Armory.Change change) => new(change.State, change.Refusal);
    public static Outcome No(R.CampaignState state, string refusal, string? detail = null) => new(state, refusal, Detail: detail);
}

/// <summary>The base of the handler groups (<c>Handlers/</c>): short names for the session's parts, and its shared moves.</summary>
internal abstract class SessionHandlers(SessionContext ctx)
{
    protected readonly Outbox _out = ctx.Out;
    protected readonly SessionState _s = ctx.State;
    protected readonly ScreenRenderer _screen = ctx.Screen;
    protected readonly FightController _combat = ctx.Fight;
    protected readonly SessionSaves _saves = ctx.Saves;
    protected readonly ServerOptions _options = ctx.Options;
    protected readonly ILogger _log = ctx.Log;

    protected string PlayerId => ctx.PlayerId;

    protected Task Commit(R.CampaignState campaign, PartySpec? party = null) => ctx.Commit(campaign, party);
    protected void Fail(long seq, string code, string? detail = null) => ctx.Fail(seq, code, detail);
    protected Task CommitAndReply(long seq, Outcome outcome, long? show, Action? committed = null) => ctx.CommitAndReply(seq, outcome, show, committed);
    protected void SyncCampaign() => ctx.SyncCampaign();
    protected void DropEverything() => ctx.DropEverything();
    protected Task Checkpoint() => ctx.Checkpoint();
    protected Task Apply(R.Command cmd, long? replyTo) => ctx.Apply(cmd, replyTo);
}
