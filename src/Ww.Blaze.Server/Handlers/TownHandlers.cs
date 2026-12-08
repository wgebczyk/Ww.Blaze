using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>The world map and the town between levels: moving, curing, respec, the forge and the runes. Every change is saved. The routes' guards have checked the mode.</summary>
internal sealed class TownHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    private static bool OnTownScreen(R.CampaignState c) => c.Mode is R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash;

    /// <summary>The world map and the town: moving between them, curing, respec and forging. The machine decides; every change is saved.</summary>
    public Task OnTownCommand(ClientMessage msg)
    {
        var (c, party) = _s.RequireCampaign();
        decimal price = R.CampaignMachine.CureFee(Math.Min(c.NextLevel, R.CampaignState.LastLevel));
        decimal? paid = null;
        Outcome outcome;
        switch (msg)
        {
            case GoToTownCmd:
            {
                decimal fee = c.WoundsCount ? R.CampaignMachine.VisitFee(Math.Min(c.NextLevel, R.CampaignState.LastLevel)) : 0;   // no fee before the temple is open (the prologue)
                var step = R.CampaignMachine.EnterTown(c, fee);
                if (step.Ok && c.Loot > step.State.Loot) paid = c.Loot - step.State.Loot;   // a free re-entry keeps the amount paid on the first arrival
                outcome = Outcome.From(step);
                break;
            }
            case LeaveTownCmd:
                if (OnTownScreen(c)) c = R.CampaignMachine.CloseTownScreen(c).State;   // from a town screen the party walks out through the square: two legal moves
                outcome = Outcome.From(R.CampaignMachine.LeaveTown(c));
                break;
            case OpenTownScreenCmd o:
                if (OnTownScreen(c) && o.Screen is WireScreens.Temple or WireScreens.PartyHall or WireScreens.Forge or WireScreens.Stash) c = R.CampaignMachine.CloseTownScreen(c).State;   // from one screen to another through the square
                outcome = o.Screen switch
                {
                    WireScreens.Temple => Outcome.From(R.CampaignMachine.OpenTownScreen(c, R.GameMode.Temple)),
                    WireScreens.Town => Outcome.From(R.CampaignMachine.CloseTownScreen(c)),
                    WireScreens.PartyHall => Outcome.From(R.CampaignMachine.OpenTownScreen(c, R.GameMode.PartyHall)),
                    WireScreens.Forge => Outcome.From(R.CampaignMachine.OpenTownScreen(c, R.GameMode.Forge)),
                    WireScreens.Stash => Outcome.From(R.CampaignMachine.OpenTownScreen(c, R.GameMode.Stash)),
                    _ => Outcome.No(c, Refusals.UnknownScreen, o.Screen),
                };
                break;
            case RespecCmd r:
                outcome = Outcome.From(Armory.Respec(c, party, r.Hero, new Ww.Blaze.Content.HeroAttributes(r.Might, r.Agility, r.Mind)));
                break;
            case ForgeRuneCmd f:
                outcome = c.Mode is not (R.GameMode.Forge or R.GameMode.Stash) ? Outcome.No(c, Refusals.WrongMode)
                    : !c.Unlocked.HasFlag(R.TownFacility.Forge) ? Outcome.No(c, Refusals.Locked)   // the stash is open, the forge is not (prologue)
                    : Outcome.From(Armory.Make(c, f.Def, f.Tier));
                break;
            case CureCmd cure:
                outcome = Outcome.From(cure.Hero is { } h ? R.CampaignMachine.Cure(c, h, price) : R.CampaignMachine.CureAll(c, price));
                break;
            default:
                outcome = Outcome.No(c, Refusals.WrongMode);
                break;
        }
        return CommitAndReply(msg.Seq, outcome, show: 0, committed: () => _s.FeePaid = paid ?? _s.FeePaid);
    }

    /// <summary>Socketing, unsocketing, moving and breaking runes: in the town only (powers-and-runes.md 5.3). Every change is saved.</summary>
    public Task OnRuneCommand(ClientMessage msg)
    {
        var (c, party) = _s.RequireCampaign();
        bool topBar = c.Mode is R.GameMode.Forge or R.GameMode.Stash;   // the essence on the top bar changes
        var change = msg switch
        {
            SocketRuneCmd s => Armory.Socket(c, party, s.Hero, s.Serial, s.Target),
            UnsocketRuneCmd u => Armory.Unsocket(c, party, u.Hero, u.Serial),
            MoveRuneCmd m => Armory.Move(c, party, m.Hero, m.Serial, m.Target),
            BreakRuneCmd b => Armory.Break(c, party, b.Serial),
            _ => new Armory.Change(c, Refusals.UnknownMessage),
        };
        return CommitAndReply(msg.Seq, Outcome.From(change), show: topBar ? 0 : null);
    }

    /// <summary>What the forge can make: in the forge or the stash only.</summary>
    public void OnForgeQuery(ForgeQuery q) => _out.Send(new ForgeReply(_out.Next(), q.Seq, Armory.Forge(_s.RequireCampaign().Campaign)));

    /// <summary>The respec preview (M4.6): in the party hall or on the level-up screen, nothing changes.</summary>
    public void OnRespecPreview(RespecPreviewQuery q)
    {
        var (c, party) = _s.RequireCampaign();
        if (q.Hero < 0 || q.Hero >= party.Classes.Length) { _out.Refuse(q.Seq, Refusals.UnknownHero); return; }
        var cur = c.Loadouts![q.Hero].Attributes;
        _out.Send(new RespecPreviewReply(_out.Next(), q.Seq, Armory.RespecPreview(c, party, q.Hero, new Ww.Blaze.Content.HeroAttributes(q.Might ?? cur.Might, q.Agility ?? cur.Agility, q.Mind ?? cur.Mind))));
    }
}
