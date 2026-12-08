using Microsoft.Extensions.Logging;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// One player's side of the store (A1 step 3): what is written, when, and what the session knows about it. Memory never runs ahead of the store:
/// the session saves first and takes the change over after. Where the engine has already moved on (a level's checkpoint) the session is <see cref="Stale"/>
/// until the save lands, and reloads if it does not. Used by the session actor's loop only.
/// Every store call runs on the <see cref="StoreThread"/> and is awaited (S4): the loop waits for the disk without holding a thread.
/// </summary>
internal sealed class SessionSaves(string playerId, StoreThread io, ILogger log)
{
    private long _loggedSeed = long.MinValue;

    /// <summary>Memory may be ahead of the store: the session reloads before doing anything else.</summary>
    public bool Stale { get; private set; }

    /// <summary>The checkpoint version of the run that is stored; 0 when no run is.</summary>
    public long SavedVersion { get; private set; }

    public void MarkStale() => Stale = true;

    /// <summary>
    /// What a campaign needs before it is kept, in memory or in the store: loadouts in line with the party and the heroes' levels, and a world seed (A4).
    /// A new world, a sandbox one, or a save from before world seeds gets its seed here; the one place the session draws a random number.
    /// </summary>
    public static R.CampaignState Normalize(R.CampaignState campaign, PartySpec party)
    {
        campaign = Armory.Ensure(campaign, party);
        return campaign.Seed != 0 ? campaign : campaign with { Seed = NewWorldSeed() };
    }

    private static long NewWorldSeed()
    {
        long seed;
        do seed = Random.Shared.NextInt64(long.MinValue, long.MaxValue); while (seed == 0);
        return seed;
    }

    /// <summary>What a fresh dungeon state needs before the session drives it: the fight events recorded for the wire, hero reactions asked of the player,
    /// and fights checkpointed command by command, so a restart resumes a fight where it was.</summary>
    public static void Prepare(R.DungeonState d)
    {
        d.RecordFightEvents = true;
        d.HeroReactions = R.HeroReactionMode.Ask;
        d.CheckpointFights = true;
    }

    /// <summary>A change to the campaign between levels (no run stored).</summary>
    public Task SaveCampaign(PartySpec party, R.CampaignState campaign)
    {
        var save = DungeonSaves.CaptureWorld(party, campaign);
        return io.Run(s => s.SaveWorld(playerId, save));
    }

    /// <summary>A new run starts: stored at its first checkpoint.</summary>
    public async Task StartRun(R.DungeonState run, PartySpec party, LevelSpec level, R.CampaignState? campaign = null)
    {
        var save = DungeonSaves.Capture(run, party, level, campaign);
        await io.Run(s => s.SaveWorld(playerId, save));
        SavedVersion = run.Checkpoint.Version;
    }

    /// <summary>The run has a checkpoint the store does not have yet.</summary>
    public bool IsBehind(R.DungeonState run) => run.Checkpoint.Version > SavedVersion;

    /// <summary>Stores the run's checkpoint. The engine has moved on already, so until this lands the store is the truth: a failure leaves the session stale.</summary>
    public async Task Checkpoint(R.DungeonState run, PartySpec party, LevelSpec level, R.CampaignState? campaign)
    {
        Stale = true;
        var save = DungeonSaves.Capture(run, party, level, campaign);   // taken on the loop: the engine is not touched from the store's thread
        await io.Run(s => s.SaveWorld(playerId, save));
        Stale = false;
        SavedVersion = run.Checkpoint.Version;
    }

    /// <summary>The run is over and something else is stored in its place (the caller saved the campaign, or calls <see cref="SaveMenu"/>).</summary>
    public void EndRun() => SavedVersion = 0;

    /// <summary>A sandbox level that was left: a world with nothing to go back to.</summary>
    public async Task SaveMenu(PartySpec party, LevelSpec level)
    {
        var save = new WorldSave(SaveMigrations.CurrentVersion, CatalogBuilder.Build().Version, DungeonSaves.MenuMode, party, level, null);
        await io.Run(s => s.SaveWorld(playerId, save));
        SavedVersion = 0;
    }

    /// <summary>A new game: the world is thrown away. The combat logs stay.</summary>
    public async Task Delete()
    {
        await io.Run(s => s.DeleteWorld(playerId));
        SavedVersion = 0;
        _loggedSeed = long.MinValue;   // a fight of the new world is logged even if its seed matches the last one of the old
    }

    /// <summary>Stores the log of the run's last fight, once.</summary>
    public async Task LogFight(R.DungeonState run)
    {
        if (run.LastFight is not { } done || done.Seed == _loggedSeed) return;
        _loggedSeed = done.Seed;
        if (DungeonSaves.LogOf(playerId, run) is { } entry) await io.Run(s => s.AddCombatLog(playerId, entry));
    }

    /// <summary>What the store holds for the player. The campaign's loadouts are brought in line with the party (as <see cref="SessionContext.Commit"/> does).</summary>
    /// <param name="Run">The level in progress, prepared, at its last checkpoint; null when the campaign stands between levels.</param>
    public sealed record Loaded(PartySpec Party, LevelSpec Level, R.CampaignState? Campaign, R.DungeonState? Run);

    /// <summary>
    /// Picks up what the player left (a restart, a crash, a reload): the level at its last checkpoint, or a campaign standing on the world map or in the town (a visit's fee
    /// is not remembered across a restart). Null when there is nothing to pick up, or the save cannot be read (logged). Clears <see cref="Stale"/> unless the store throws.
    /// </summary>
    public async Task<Loaded?> Load()
    {
        SavedVersion = 0;
        Loaded? found = null;
        try
        {
            var stored = await io.Run(s => s.LoadWorld(playerId));     // read on the store's thread, rebuilt here
            if (DungeonSaves.Resume(stored, playerId, log, Prepare) is { } r)
            {
                Prepare(r.State);
                found = new Loaded(r.Party, r.Level, stored!.Campaign is { } k ? Normalize(k, r.Party) : null, r.State);
                SavedVersion = r.State.Checkpoint.Version;
                log.LogInformation("Session {Player}: level resumed at checkpoint {Version}{Fight}", playerId, SavedVersion, r.State.Phase == R.DungeonPhase.Fight ? ", in a fight" : "");
            }
            else if (stored is { Mode: DungeonSaves.WorldMode, Campaign: { } c } save)
            {
                found = new Loaded(save.Party, save.Level, Normalize(c, save.Party), null);
                if (save.ContentVersion != CatalogBuilder.Build().Version) log.LogWarning("Session {Player}: the world was saved with content {Saved}", playerId, save.ContentVersion);
                log.LogInformation("Session {Player}: campaign resumed on the world map", playerId);
            }
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException or ArgumentException)
        {
            log.LogError(e, "Session {Player}: the saved level could not be read", playerId);
            found = null;
        }
        Stale = false;
        return found;
    }
}
