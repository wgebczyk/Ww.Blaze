using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>A level on its map and its result: moving, the boss and its warning, surges, leaving, and continuing from the result.</summary>
internal sealed class DungeonHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    public void OnDungeonCommand(ClientMessage msg)
    {
        if (_s.Dungeon is null || _combat.Current is not null || _s.Dungeon.Phase != R.DungeonPhase.Map)
        {
            _out.Refuse(msg.Seq, _s.Dungeon is null ? "NoLevel" : "WrongMode", _screen.ModeName());
            return;
        }
        var d = _s.Dungeon;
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

        _out.Send(new CommandResult(_out.Next(), msg.Seq, result.Ok, result.Ok ? null : result.Refusal.ToString(), result.Ok ? null : result.Detail ?? (done > 0 ? $"done {done}" : null)));
        if (!result.Ok && done == 0) return;

        Checkpoint();
        if (d.Phase == R.DungeonPhase.Fight)
        {
            _combat.Start(d.Fight!, d, 0);
        }
        else _out.Send(_screen.Dungeon(d, 0));
    }

    /// <summary>The facts of the gate warning: only on the map, with an open boss door next to the party, on a final-boss level.</summary>
    public void OnBossWarning(long seq)
    {
        if (_s.Dungeon is not { Phase: R.DungeonPhase.Map } d || _combat.Current is not null || !d.Config.FinalBoss || !d.BossDoorOpen || !d.Map.Neighbours(d.Here).Any(r => r.Kind == R.RoomKind.Boss))
        {
            _out.Refuse(seq, "NoBossWarning", _screen.ModeName());
            return;
        }
        _out.Send(Wire.BossWarning(d, _out.Next(), seq));
    }

    /// <summary>Leaves the level's result: for the campaign's next screen, or for the menu after a sandbox level. A finished fight is left first (<see cref="FightHandlers.TryContinue"/>).</summary>
    public void OnContinue(long seq)
    {
        if (_combat.Current is null && _s.Dungeon is { Phase: R.DungeonPhase.Over } over && _s.Campaign is not null)
        {
            SyncCampaign();
            var outcome = new R.LevelOutcome(over.Config.Level, over.Result.End == R.EndState.Completed, over.KeptLoot, Enumerable.Range(0, over.PartySize).Select(over.Wounds).ToArray(), over.KeptEssence, over.RoomsCleared, Enumerable.Range(0, over.PartySize).Select(over.Xp).ToArray());   // what the result screen shows is what the party keeps, the prologue too (only Wounds and the visit fee wait for the temple)
            var step = R.CampaignMachine.Continue(_s.Campaign, outcome);
            if (!step.Ok) { _out.Refuse(seq, "CampaignRefused", step.Refusal.ToString()); return; }
            var (party, next) = (_s.Party!, Armory.Ensure(step.State, _s.Party!));   // the loadouts reach the new levels before a screen asks
            if (next.Mode == R.GameMode.HeroJoins) (party, next) = Armory.Join(party, next);   // nobody went up, so no level-up screen stands in between
            Commit(next, party);
            _s.Dungeon = null;
            _saves.EndRun();
            _out.Ok(seq);
            _screen.SendCurrent(0);
            return;
        }
        if (_combat.Current is null && _s.Dungeon is { Phase: R.DungeonPhase.Over })
        {
            _saves.SaveMenu(_s.Party!, _s.Level!);
            _s.Dungeon = null;
            _out.Ok(seq);
            return;
        }
        _out.Refuse(seq, "NothingToContinue", _screen.ModeName());
    }
}
