using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>Between levels, outside the town: entering a level or a quest, the level-up and hero-joins screens, and the epilogue.</summary>
internal sealed class ProgressHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    /// <summary>World map to a dungeon level: the campaign's machine decides, the level is started with the party's Wounds carried in.</summary>
    public void OnEnterLevel(EnterLevelCmd e)
    {
        if (_s.Campaign is not { Mode: R.GameMode.World } c || _s.Dungeon is not null || _combat.Current is not null)
        {
            _out.Refuse(e.Seq, "WrongMode", _screen.ModeName());
            return;
        }
        var step = R.CampaignMachine.EnterLevel(c, e.Level);
        if (!step.Ok)
        {
            _out.Fail(e.Seq, step.Refusal.ToString());
            return;
        }
        BeginLevel(c, step.State, e.Level, e.Seq);
    }

    /// <summary>Town to a prologue quest (levels 2 to 4, any order): the machine opens the level, the quest is the place it unlocks.</summary>
    public void OnEnterQuest(EnterQuestCmd e)
    {
        if (_s.Campaign is not { Mode: R.GameMode.Town } c || _s.Dungeon is not null || _combat.Current is not null)
        {
            _out.Refuse(e.Seq, "WrongMode", _screen.ModeName());
            return;
        }
        var place = e.Place switch { WireScreens.Temple => R.TownFacility.Temple, WireScreens.Forge => R.TownFacility.Forge, WireScreens.PartyHall => R.TownFacility.PartyHall, _ => R.TownFacility.None };
        var step = R.CampaignMachine.EnterQuest(c, place);
        if (!step.Ok)
        {
            _out.Fail(e.Seq, step.Refusal.ToString());
            return;
        }
        BeginLevel(c, step.State, step.State.Level, e.Seq);
    }

    /// <summary>Starts the level the machine just opened (<paramref name="entered"/>) with the party's Wounds carried in. A prologue level needs the party it was tuned for; if not, nothing changes (<paramref name="before"/> stays).</summary>
    private void BeginLevel(R.CampaignState before, R.CampaignState entered, int level, long seq)
    {
        bool prologue = level <= R.Prologue.LastLevel;
        if (prologue && _s.Party!.Classes.Length != R.Prologue.PartySize(level)) { _out.Fail(seq, "PartyNotReady"); return; }
        var spec = new LevelSpec(level, 10, Ww.Blaze.Content.ContentIds.HasFinalBoss(level), prologue, prologue && entered.WoundsCount, entered.IsReplay(level));
        var campaign = Armory.Ensure(entered, _s.Party!);   // the loadouts of the level being entered
        var dungeon = DungeonSaves.Start(_s.Party!, spec, Random.Shared.NextInt64(), campaign.Wounds, campaign.Loadouts, campaign.HeroLevels());
        SessionSaves.Prepare(dungeon);
        _saves.StartRun(dungeon, _s.Party!, spec, campaign);
        (_s.Campaign, _s.Level, _s.Dungeon) = (campaign, spec, dungeon);
        _out.Ok(seq);
        _out.Send(_screen.Dungeon(dungeon, 0));
    }

    /// <summary>The level-up screen's commands (M5.3): the upgrade pick, and leaving for the world map.</summary>
    public void OnLevelUpCommand(ClientMessage msg)
    {
        if (_s.Campaign is not { Mode: R.GameMode.LevelUp or R.GameMode.HeroJoins } c || _s.Party is null || (msg is WelcomeHeroCmd) != (c.Mode == R.GameMode.HeroJoins)) { _out.Fail(msg.Seq, "WrongMode", _screen.ModeName()); return; }
        c = Armory.Ensure(c, _s.Party);
        if (msg is PickUpgradeCmd pick)
        {
            var change = Armory.PickUpgrade(c, _s.Party, pick.Hero, pick.PowerId);
            if (!change.Ok) { _out.Fail(msg.Seq, change.Refusal); return; }
            Commit(change.State);
            _out.Ok(msg.Seq);
            _screen.SendCurrent(msg.Seq);
            return;
        }
        // after prologue levels 1 to 3 a hero joins (M5.4): fixed order, the class fills what the party lacks
        if (msg is WelcomeHeroCmd)
        {
            var done = R.CampaignMachine.FinishHeroJoins(c);
            if (!done.Ok) { _out.Fail(msg.Seq, done.Refusal.ToString()); return; }
            Commit(done.State);
            _out.Ok(msg.Seq);
            _screen.SendCurrent(msg.Seq);
            return;
        }
        bool joins = R.CampaignMachine.HeroIsDue(c);
        var step = R.CampaignMachine.FinishLevelUp(c, joins);
        if (!step.Ok) { _out.Fail(msg.Seq, step.Refusal.ToString()); return; }
        var (party, next) = joins ? Armory.Join(_s.Party, step.State) : (_s.Party, step.State);
        Commit(next, party);
        _out.Ok(msg.Seq);
        _screen.SendCurrent(msg.Seq);
    }

    public void OnLeaveEpilogue(long seq)
    {
        if (_s.Campaign is not { Mode: R.GameMode.Epilogue } c) { _out.Fail(seq, "WrongMode", _screen.ModeName()); return; }
        var step = R.CampaignMachine.FinishEpilogue(c);
        if (step.Ok) Commit(step.State);
        _out.Send(new CommandResult(_out.Next(), seq, step.Ok, step.Ok ? null : step.Refusal.ToString()));
        _screen.SendCurrent(seq);
    }
}
