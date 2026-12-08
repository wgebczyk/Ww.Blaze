using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>The main menu (M5.1, M5.2): the world card, a new game, and making the first hero.</summary>
internal sealed class MenuHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    public void OnWorldSummary(long seq) => _out.Send(_screen.WorldSummary(seq));

    public void OnHeroOptions(long seq) => _out.Send(HeroOptions.Reply(_out.Next(), seq));

    public void OnHeroPreview(HeroPreviewQuery q)
    {
        var (pick, problem) = HeroOptions.Read(q.Pick);
        _out.Send(new HeroPreviewReply(_out.Next(), q.Seq, problem, pick is null ? null : HeroOptions.Numbers(pick)));
    }

    /// <summary>Recruits the first hero of a world with no party (M5.2): the party is that one hero at level 1 and stands on the world map. Heroes who join later come with the prologue (M5.4).</summary>
    public void OnCreateHero(CreateHeroCmd c)
    {
        if (_s.Party is not null || _s.Campaign is not null || _s.Dungeon is not null || _combat.Current is not null)
        {
            _out.Fail(c.Seq, "HasParty");
            return;
        }
        var (pick, problem) = HeroOptions.Read(c.Pick);
        if (pick is null)
        {
            _out.Fail(c.Seq, problem);
            return;
        }
        var party = new PartySpec([Content.HeroCreation.Entry(pick)]);
        Commit(Armory.Ensure(R.CampaignState.New(1), party), party);   // the loadout keeps the attributes the hero was made with
        _s.Level = new LevelSpec(1);
        _s.FeePaid = 0;
        _log.LogInformation("Session {Player}: hero {Name} recruited", PlayerId, pick.Name);
        _out.Ok(c.Seq);
        _screen.SendCurrent(c.Seq);
    }

    /// <summary>A new game (M5.1): the player's world is thrown away, in memory and in the store. The client has asked the player to confirm.</summary>
    public void OnNewGame(long seq)
    {
        _saves.Delete();
        DropEverything();
        (_s.Campaign, _s.Party, _s.Level) = (null, null, null);
        _s.FeePaid = 0;
        _log.LogInformation("Session {Player}: new game, the world was deleted", PlayerId);
        _out.Ok(seq);
    }
}
