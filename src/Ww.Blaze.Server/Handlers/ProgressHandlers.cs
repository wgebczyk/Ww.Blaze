using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>Between levels, outside the town: entering a level or a quest, the level-up and hero-joins screens, and the epilogue. The routes' guards have checked the mode.</summary>
internal sealed class ProgressHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    /// <summary>World map to a dungeon level: the campaign's machine decides, the level is started with the party's Wounds carried in.</summary>
    public async Task OnEnterLevel(EnterLevelCmd e)
    {
        var (c, _) = _s.RequireCampaign();
        var step = R.CampaignMachine.EnterLevel(c, e.Level);
        if (!step.Ok) { Fail(e.Seq, step.Refusal.ToString()); return; }
        await BeginLevel(step.State, e.Level, e.Seq);
    }

    /// <summary>Town to a prologue quest (levels 2 to 4, any order): the machine opens the level, the quest is the place it unlocks.</summary>
    public async Task OnEnterQuest(EnterQuestCmd e)
    {
        var (c, _) = _s.RequireCampaign();
        var place = e.Place switch { WireScreens.Temple => R.TownFacility.Temple, WireScreens.Forge => R.TownFacility.Forge, WireScreens.PartyHall => R.TownFacility.PartyHall, _ => R.TownFacility.None };
        var step = R.CampaignMachine.EnterQuest(c, place);
        if (!step.Ok) { Fail(e.Seq, step.Refusal.ToString()); return; }
        await BeginLevel(step.State, step.State.Level, e.Seq);
    }

    /// <summary>Starts the level the machine just opened (<paramref name="entered"/>) with the party's Wounds carried in. A prologue level needs the party it was tuned for; if not, nothing changes.</summary>
    private async Task BeginLevel(R.CampaignState entered, int level, long seq)
    {
        var (_, party) = _s.RequireCampaign();
        bool prologue = level <= R.Prologue.LastLevel;
        if (prologue && party.Classes.Length != R.Prologue.PartySize(level)) { Fail(seq, Refusals.PartyNotReady); return; }
        var spec = new LevelSpec(level, 10, Ww.Blaze.Content.ContentIds.HasFinalBoss(level), prologue, prologue && entered.WoundsCount, entered.IsReplay(level));
        var dungeon = DungeonSaves.Start(party, spec, entered.LevelSeed, entered.Wounds.ToArray(), entered.Loadouts, entered.HeroLevels(), entered.BestiaryKills);   // the loadouts in memory are in line with the heroes (commit and load see to it)
        SessionSaves.Prepare(dungeon);
        await _saves.StartRun(dungeon, party, spec, entered);
        (_s.Campaign, _s.Level, _s.Dungeon) = (entered, spec, dungeon);
        _out.Ok(seq);
        _out.Send(_screen.Dungeon(dungeon, 0));
    }

    /// <summary>The level-up screen (M5.3): an upgrade pick.</summary>
    public Task OnPickUpgrade(PickUpgradeCmd pick)
    {
        var (c, party) = _s.RequireCampaign();
        return CommitAndReply(pick.Seq, Outcome.From(Armory.PickUpgrade(c, party, pick.Hero, pick.PowerId)), show: pick.Seq);
    }

    /// <summary>Leaving the level-up screen: on to the town or the world map, or to the hero who joins after prologue levels 1 to 3 (M5.4: fixed order, the class fills what the party lacks).</summary>
    public async Task OnLeaveLevelUp(long seq)
    {
        var (c, party) = _s.RequireCampaign();
        bool joins = R.CampaignMachine.HeroIsDue(c);
        var step = R.CampaignMachine.FinishLevelUp(c, joins);
        if (!step.Ok) { Fail(seq, step.Refusal.ToString()); return; }
        var (after, next) = joins ? Armory.Join(party, step.State) : (party, step.State);
        await CommitAndReply(seq, new Outcome(next, Party: after), show: seq);
    }

    /// <summary>The "a hero joins" screen is done (M5.4).</summary>
    public Task OnWelcomeHero(long seq) => CommitAndReply(seq, Outcome.From(R.CampaignMachine.FinishHeroJoins(_s.RequireCampaign().Campaign)), show: seq);

    /// <summary>Leaving the epilogue (M5.5) for the world map.</summary>
    public Task OnLeaveEpilogue(long seq) => CommitAndReply(seq, Outcome.From(R.CampaignMachine.FinishEpilogue(_s.RequireCampaign().Campaign)), show: seq);
}
