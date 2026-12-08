using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>A level on its map and its result: moving, the boss and its warning, surges, leaving, and continuing from the result. The routes' guards have checked the phase.</summary>
internal sealed class DungeonHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    /// <summary>A command on the level's map. A move into a fight puts the fight on screen; every change is checkpointed.</summary>
    public async Task OnDungeonCommand(ClientMessage msg)
    {
        var d = _s.Dungeon!;
        R.DungeonResult result;
        int done = 0;
        switch (msg)
        {
            case MoveToRoomCmd m when d.Map.Rooms.FirstOrDefault(r => r.Id == m.RoomId)?.Kind == R.RoomKind.Boss:
                result = new R.DungeonResult(R.DungeonRefusal.NotNextDoor, "UseEnterBoss");
                break;
            case MoveToRoomCmd or LeaveLevelCmd:
                result = d.Apply(Wire.ToDungeon(msg)!);
                break;
            case EnterBossCmd enter:
                if (d.Map.Neighbours(d.Here).FirstOrDefault(r => r.Kind == R.RoomKind.Boss) is not { } boss) result = new R.DungeonResult(R.DungeonRefusal.NotNextDoor, "NoBossHere");
                else if (d.Config.FinalBoss && d.BossDoorOpen && !enter.Confirmed) result = new R.DungeonResult(R.DungeonRefusal.BossWarning);   // the gate warning stands in between (M3.6)
                else result = d.Apply(new R.MoveToRoom(boss.Id));
                break;
            case SpendSurgesCmd sp:
                result = new R.DungeonResult(R.DungeonRefusal.None);
                foreach (var hero in sp.Heroes is { Count: > 0 } list ? list.Select(h => (int?)h) : [null])
                {
                    result = d.Apply(new R.SpendSurge(hero));
                    if (!result.Ok) break;
                    done++;
                }
                break;
            default:
                result = new R.DungeonResult(R.DungeonRefusal.WrongPhase);
                break;
        }

        if (result.Ok) _out.Ok(msg.Seq);
        else Fail(msg.Seq, result.Refusal.ToString(), result.Detail ?? (done > 0 ? $"done {done}" : null));
        if (!result.Ok && done == 0) return;

        await Checkpoint();
        if (d.Phase == R.DungeonPhase.Fight) _combat.Start(d.Fight!, d, 0);
        else _out.Send(_screen.Dungeon(d, 0));
    }

    /// <summary>The facts of the gate warning (the route's guard has checked that it stands).</summary>
    public void OnBossWarning(long seq) => _out.Send(Wire.BossWarning(_s.Dungeon!, _out.Next(), seq));

    /// <summary>Leaves the level's result: for the campaign's next screen, or for the menu after a sandbox level. A finished fight is left first (<see cref="FightHandlers.TryContinue"/>).</summary>
    public async Task OnContinue(long seq)
    {
        var over = _s.Dungeon!;
        if (_s.Campaign is not null)
        {
            SyncCampaign();
            var outcome = new R.LevelOutcome(over.Config.Level, over.Result.End == R.EndState.Completed, over.KeptLoot, Enumerable.Range(0, over.PartySize).Select(over.Wounds).ToArray(), over.KeptEssence, over.RoomsCleared, Enumerable.Range(0, over.PartySize).Select(over.Xp).ToArray());   // what the result screen shows is what the party keeps, the prologue too (only Wounds and the visit fee wait for the temple)
            var (campaign, party) = _s.RequireCampaign();
            var step = R.CampaignMachine.Continue(campaign, outcome);
            if (!step.Ok) { Fail(seq, Refusals.CampaignRefused, step.Refusal.ToString()); return; }
            var next = Armory.Ensure(step.State, party);   // the loadouts reach the new levels before a hero joins
            if (next.Mode == R.GameMode.HeroJoins) (party, next) = Armory.Join(party, next);   // nobody went up, so no level-up screen stands in between
            await CommitAndReply(seq, new Outcome(next, Party: party), show: 0, committed: () =>
            {
                _s.Dungeon = null;
                _saves.EndRun();
            });
            return;
        }
        await _saves.SaveMenu(_s.Party!, _s.Level!);
        _s.Dungeon = null;
        _out.Ok(seq);
    }
}
