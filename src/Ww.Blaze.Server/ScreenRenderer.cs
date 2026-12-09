using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>What the player's screen shows, made from the session state (A1 step 4). It reads the state and sends; it changes nothing but the message numbering.</summary>
internal sealed class ScreenRenderer(Outbox output, SessionState s, FightController combat)
{
    /// <summary>The mode's name on the wire (<see cref="Welcome.Mode"/>, and the detail of a refusal).</summary>
    public string ModeName() => s.Mode switch
    {
        SessionMode.Combat => WireModes.Combat,
        SessionMode.Result => WireModes.Result,
        SessionMode.Dungeon => WireModes.Dungeon,
        SessionMode.World => WireModes.World,
        SessionMode.Town => WireModes.Town,
        SessionMode.Temple => WireModes.Temple,
        SessionMode.PartyHall => WireModes.PartyHall,
        SessionMode.Forge => WireModes.Forge,
        SessionMode.Stash => WireModes.Stash,
        SessionMode.LevelUp => WireModes.LevelUp,
        SessionMode.HeroJoins => WireModes.HeroJoins,
        SessionMode.Epilogue => WireModes.Epilogue,
        _ => WireModes.Menu,
    };

    /// <summary>The state the player's screen needs now: the fight, the dungeon map or result, or the campaign's screen. Nothing in the menu.</summary>
    public void SendCurrent(long replyTo)
    {
        switch (s.Mode)
        {
            case SessionMode.Menu: break;
            case SessionMode.Combat: combat.SendSnapshot(replyTo, s.Dungeon); break;
            case SessionMode.Dungeon or SessionMode.Result: output.Send(Dungeon(s.Dungeon!, replyTo)); break;
            default: Campaign(s.Mode, replyTo); break;
        }
    }

    /// <summary>A campaign screen between levels: the mode says one is on screen, so the campaign and its party are there.</summary>
    private void Campaign(SessionMode mode, long replyTo)
    {
        var (c, party) = s.RequireCampaign();
        switch (mode)
        {
            case SessionMode.World: output.Send(Wire.World(c, party, output.Next(), replyTo)); break;
            case SessionMode.Epilogue: output.Send(Armory.Epilogue(c, party, output.Next(), replyTo)); break;
            case SessionMode.HeroJoins: output.Send(Armory.HeroJoins(c, party, output.Next(), replyTo)); break;
            case SessionMode.LevelUp: output.Send(Armory.LevelUp(c, party, output.Next(), replyTo)); break;
            case SessionMode.Town or SessionMode.Temple or SessionMode.PartyHall or SessionMode.Forge or SessionMode.Stash: output.Send(Wire.Town(c, party, s.FeePaid, output.Next(), replyTo)); break;
        }
    }

    /// <summary>The dungeon snapshot; a level that ended in a campaign also says what XP each hero takes from it (M6.8).</summary>
    public DungeonSnapshot Dungeon(R.DungeonState d, long replyTo)
    {
        var message = Wire.Dungeon(d, output.Next(), replyTo);
        if (message.Result is not { } result || s.Campaign is not { } c) return message;
        var awards = R.CampaignMachine.XpAwards(c, d.Config.Level, d.Result.End == R.EndState.Completed, Enumerable.Range(0, d.PartySize).Select(d.Xp).ToArray());
        return message with { Result = result with { Gains = Wire.Gains(awards, d.Config.Level) } };
    }

    /// <summary>The world card of the main menu (M5.1): where the campaign stands, or that there is nothing to continue.</summary>
    public WorldSummaryReply WorldSummary(long replyTo)
    {
        if (s.Campaign is not { } c)
        {
            // a sandbox level (development) has no campaign: say what is there, so the menu can offer to go back to it
            if (s.Dungeon is { } d && s.Level is { } l) return new WorldSummaryReply(output.Next(), replyTo, true, $"Sandbox level {l.Level}", d.Phase == R.DungeonPhase.Over ? "The floor is over." : "A floor is in progress.", 0, (double)d.Loot, 0);
            return new WorldSummaryReply(output.Next(), replyTo, false, "", "", 0, 0, 0);
        }
        int shown = c.Finished ? R.CampaignState.LastLevel : c.NextLevel;
        var dungeon = ContentIds.DungeonOfLevel(shown);
        string name = ContentNames.Dungeons[dungeon.Id].Item1;
        // a dungeon level is a floor, counted inside its dungeon (decision D24)
        static int FloorOf(int level) => level - ContentIds.DungeonOfLevel(level).FirstLevel + 1;
        string title = $"{name}, floor {FloorOf(shown)} of {dungeon.LastLevel - dungeon.FirstLevel + 1}";
        // the title already names the floor (V2): the line only adds what the title cannot say, or nothing
        string line = s.Dungeon is not null ? "This floor is in progress."
            : c.Finished ? "Every dungeon is cleared." : ContentIds.HasFinalBoss(c.NextLevel) ? "The final boss is next." : "";
        return new WorldSummaryReply(output.Next(), replyTo, true, title, line, c.TotalWounds, (double)c.Loot, (double)c.Essence);
    }
}
