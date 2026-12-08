using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>What every campaign mode shows over its screen: the hero sheet.</summary>
internal sealed class OverlayHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    /// <summary>The hero sheet is an overlay of every mode of a campaign (M4.5): the numbers come from the rules, the HP from the level in progress when there is one.</summary>
    public void OnHeroSheet(HeroSheetQuery q)
    {
        var (campaign, party) = (_s.Campaign!, _s.Party!);
        if (q.Hero < 0 || q.Hero >= party.Classes.Length) { _out.Refuse(q.Seq, Refusals.UnknownHero); return; }
        (int, int)? live = _s.Dungeon is { } d && q.Hero < d.PartySize ? (d.Hp(q.Hero), d.MaxHp(q.Hero)) : null;
        bool town = campaign.Mode is R.GameMode.Town or R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash;
        _out.Send(new HeroSheetReply(_out.Next(), q.Seq, Armory.Sheet(campaign, party, q.Hero, q.Target, town, live, _s.Dungeon is { } run && q.Hero < run.PartySize ? (run.Config.Level, run.Xp(q.Hero)) : null)));
    }
}
