using Microsoft.Extensions.Logging;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// What a handler gets (A1 step 6): the session's parts, and the moves several handlers share. Used by the session actor's loop only.
/// Memory never runs ahead of the store: a change is saved first and then taken over (<see cref="Commit"/>); where the engine has already moved on
/// (a level's checkpoint, a fight that broke) the session throws its state away and loads it again (<see cref="Reload"/>).
/// </summary>
internal sealed class SessionContext
{
    public SessionContext(string playerId, ServerOptions options, ISaveStore store, ILogger log, Action<int, int> postTimeout)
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

    /// <summary>A change to the campaign between levels: stored first, then taken over. If the store fails, nothing changed.</summary>
    public void Commit(R.CampaignState campaign, PartySpec? party = null)
    {
        party ??= State.Party!;
        Saves.SaveCampaign(party, campaign);
        (State.Campaign, State.Party) = (campaign, party);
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
    public void ResumeLevel()
    {
        if (Saves.Load() is not { } found) return;
        (State.Party, State.Level, State.Campaign, State.Dungeon) = (found.Party, found.Level, found.Campaign, found.Run);
        SyncCampaign();
    }

    /// <summary>Throws memory away and loads what is stored.</summary>
    public void Reload()
    {
        DropEverything();
        (State.Campaign, State.Party, State.Level) = (null, null, null);
        ResumeLevel();
    }

    /// <summary>The fight and the level leave memory (the party and the campaign stay).</summary>
    public void DropEverything()
    {
        Fight.Drop();
        State.Dungeon?.Fight?.Dispose();
        State.Dungeon = null;
    }

    /// <summary>Writes the run's last checkpoint when it is newer than the one stored.</summary>
    public void Checkpoint()
    {
        if (State.Dungeon is null || State.Party is null || State.Level is null || !Saves.IsBehind(State.Dungeon)) return;
        SyncCampaign();
        Saves.Checkpoint(State.Dungeon, State.Party, State.Level, State.Campaign);
    }

    /// <summary>A fight of the level ended (the dungeon state has settled it): save the checkpoint and the combat log. The fight view stays until the player continues.</summary>
    public void AfterDungeonFight()
    {
        if (State.Dungeon is not { } d) return;
        Checkpoint();
        Saves.LogFight(d);
    }

    /// <summary>A command for the fight on screen, from the player or the reaction timeout; then the timer is armed for what the fight waits on next.</summary>
    public void Apply(R.Command cmd, long? replyTo)
    {
        if (Fight.Apply(cmd, replyTo, State.Dungeon) && State.Dungeon is { Phase: not R.DungeonPhase.Fight }) AfterDungeonFight();
        Fight.ArmTimeout();
    }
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

    protected void Commit(R.CampaignState campaign, PartySpec? party = null) => ctx.Commit(campaign, party);
    protected void SyncCampaign() => ctx.SyncCampaign();
    protected void DropEverything() => ctx.DropEverything();
    protected void Checkpoint() => ctx.Checkpoint();
    protected void Apply(R.Command cmd, long? replyTo) => ctx.Apply(cmd, replyTo);
}
