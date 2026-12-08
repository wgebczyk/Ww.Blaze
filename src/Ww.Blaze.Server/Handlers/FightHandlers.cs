using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>The fight on screen: engine commands, queries, and leaving it once it is over.</summary>
internal sealed class FightHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    /// <summary>A message for the fight on screen: an engine command, or a query answered from the fight.</summary>
    public void OnFightMessage(ClientMessage msg)
    {
        if (_combat.Current is not { } fight)
        {
            _out.Refuse(msg.Seq, "NoFight");
            return;
        }

        if (Wire.ToEngine(msg) is { } cmd) Apply(cmd, msg.Seq);
        else if (Wire.Answer(fight, msg, _out.Next()) is { } reply) _out.Send(Armory.WithRunes(reply, _s.Campaign, _s.Party));
        else _out.Refuse(msg.Seq, "UnknownMessage", msg.GetType().Name);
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
