using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>The fight on screen: engine commands, queries, and leaving it once it is over.</summary>
internal sealed class FightHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    /// <summary>An engine command for the fight on screen (the route's guard has checked that one is).</summary>
    public Task OnCommand(ClientMessage msg) => Apply(Wire.ToEngine(msg)!, msg.Seq);

    /// <summary>A query answered from the fight on screen.</summary>
    public void OnQuery(ClientMessage msg)
    {
        if (Wire.Answer(_combat.Current!, msg, _out.Next()) is { } reply) _out.Send(Armory.WithRunes(reply, _s.Campaign, _s.Party));
        else _out.Refuse(msg.Seq, Refusals.UnknownMessage, msg.GetType().Name);
    }

    /// <summary>Leaves the finished fight for the map or the level result.</summary>
    /// <returns>False when no finished fight is on screen: the level's result may be continued instead (<see cref="DungeonHandlers.OnContinue"/>).</returns>
    public bool TryContinue(long seq)
    {
        if (_combat.Current is not { IsOver: true }) return false;
        _combat.Drop();
        SyncCampaign();
        _out.Ok(seq);
        if (_s.Dungeon is not null) _out.Send(_screen.Dungeon(_s.Dungeon, 0));
        return true;
    }
}
