using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>The world map and the town between levels: moving, curing, respec, the forge and the runes. Every change is saved.</summary>
internal sealed class TownHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    /// <summary>The world map and the town: moving between them and curing. The machine decides; every change is saved.</summary>
    public void OnTownCommand(ClientMessage msg)
    {
        if (_s.Campaign is not { } c || _s.Dungeon is not null || _combat.Current is not null)
        {
            _out.Refuse(msg.Seq, "WrongMode", _screen.ModeName());
            return;
        }
        double price = R.CampaignMachine.CureFee(Math.Min(c.NextLevel, R.CampaignState.LastLevel));
        R.CampaignStep step;
        double? paid = null;
        switch (msg)
        {
            case GoToTownCmd:
            {
                double fee = c.WoundsCount ? R.CampaignMachine.VisitFee(Math.Min(c.NextLevel, R.CampaignState.LastLevel)) : 0;   // no fee before the temple is open (the prologue)
                step = R.CampaignMachine.EnterTown(c, fee);
                if (step.Ok && c.Loot > step.State.Loot) paid = c.Loot - step.State.Loot;   // a free re-entry keeps the amount paid on the first arrival
                break;
            }
            case LeaveTownCmd:
                // from a town screen the party walks out through the square: two legal moves
                if (c.Mode is R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash) c = R.CampaignMachine.CloseTownScreen(c).State;
                step = R.CampaignMachine.LeaveTown(c);
                break;
            case OpenTownScreenCmd o:
                if (c.Mode is R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash && o.Screen is WireScreens.Temple or WireScreens.PartyHall or WireScreens.Forge or WireScreens.Stash) c = R.CampaignMachine.CloseTownScreen(c).State;   // from one screen to another through the square
                switch (o.Screen)
                {
                    case WireScreens.Temple: step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Temple); break;
                    case WireScreens.Town: step = R.CampaignMachine.CloseTownScreen(c); break;
                    case WireScreens.PartyHall:
                        step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.PartyHall);
                        if (step.Ok) step = step with { State = Armory.Ensure(step.State, _s.Party!) };   // the loadouts exist before the party hall asks for them
                        break;
                    case WireScreens.Forge: step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Forge); break;
                    case WireScreens.Stash: step = R.CampaignMachine.OpenTownScreen(c, R.GameMode.Stash); break;
                    default:
                        _out.Fail(msg.Seq, "UnknownScreen", o.Screen);
                        return;
                }
                break;
            case RespecCmd r:
            {
                var change = Armory.Respec(Armory.Ensure(c, _s.Party!), _s.Party!, r.Hero, new Ww.Blaze.Content.HeroAttributes(r.Might, r.Agility, r.Mind));
                step = new R.CampaignStep(change.State, change.Ok ? R.CampaignRefusal.None : Enum.TryParse<R.CampaignRefusal>(change.Refusal, out var why) ? why : R.CampaignRefusal.BadAttributes, true);
                break;
            }
            case ForgeRuneCmd f:
            {
                if (c.Mode is not (R.GameMode.Forge or R.GameMode.Stash)) { step = new R.CampaignStep(c, R.CampaignRefusal.WrongMode); break; }
                if (!c.Unlocked.HasFlag(R.TownFacility.Forge)) { step = new R.CampaignStep(c, R.CampaignRefusal.Locked); break; }   // the stash is open, the forge is not (prologue)
                var made = Armory.Make(Armory.Ensure(c, _s.Party!), f.Def, f.Tier);
                if (!made.Ok) { _out.Fail(msg.Seq, made.Refusal); return; }
                step = new R.CampaignStep(made.State, R.CampaignRefusal.None, true);
                break;
            }
            case CureCmd cure:
                step = cure.Hero is { } h ? R.CampaignMachine.Cure(c, h, price) : R.CampaignMachine.CureAll(c, price);
                break;
            default:
                step = new R.CampaignStep(c, R.CampaignRefusal.WrongMode);
                break;
        }
        if (!step.Ok)
        {
            _out.Fail(msg.Seq, step.Refusal.ToString());
            return;
        }
        Commit(step.State);
        _s.FeePaid = paid ?? _s.FeePaid;
        _out.Ok(msg.Seq);
        _screen.SendCurrent(0);
    }

    /// <summary>Socketing, unsocketing, moving and breaking runes: in the town only (powers-and-runes.md 5.3). Every change is saved.</summary>
    public void OnRuneCommand(ClientMessage msg)
    {
        if (_s.Campaign is null || _s.Party is null) { _out.Refuse(msg.Seq, "NoCampaign"); return; }
        if (_s.Campaign.Mode is not (R.GameMode.Town or R.GameMode.Temple or R.GameMode.PartyHall or R.GameMode.Forge or R.GameMode.Stash))
        {
            _out.Fail(msg.Seq, "WrongMode", _screen.ModeName());
            return;
        }
        var c = Armory.Ensure(_s.Campaign, _s.Party);
        var change = msg switch
        {
            SocketRuneCmd s => Armory.Socket(c, _s.Party, s.Hero, s.Serial, s.Target),
            UnsocketRuneCmd u => Armory.Unsocket(c, _s.Party, u.Hero, u.Serial),
            MoveRuneCmd m => Armory.Move(c, _s.Party, m.Hero, m.Serial, m.Target),
            BreakRuneCmd b => Armory.Break(c, _s.Party, b.Serial),
            _ => new Armory.Change(c, "UnknownMessage"),
        };
        if (!change.Ok)
        {
            _out.Fail(msg.Seq, change.Refusal);
            return;
        }
        Commit(change.State);
        _out.Ok(msg.Seq);
        if (_s.Campaign.Mode is R.GameMode.Forge or R.GameMode.Stash) _screen.SendCurrent(0);   // the essence on the top bar
    }

    /// <summary>What the forge can make: in the forge or the stash only.</summary>
    public void OnForgeQuery(ForgeQuery q)
    {
        if (_s.Campaign is not { Mode: R.GameMode.Forge or R.GameMode.Stash } || _s.Party is null) { _out.Refuse(q.Seq, "WrongMode", _screen.ModeName()); return; }
        _s.Campaign = Armory.Ensure(_s.Campaign, _s.Party);
        _out.Send(new ForgeReply(_out.Next(), q.Seq, Armory.Forge(_s.Campaign)));
    }

    /// <summary>The respec preview (M4.6): in the party hall only, nothing changes.</summary>
    public void OnRespecPreview(RespecPreviewQuery q)
    {
        if (_s.Campaign is not { Mode: R.GameMode.PartyHall or R.GameMode.LevelUp } || _s.Party is null) { _out.Refuse(q.Seq, "WrongMode", _screen.ModeName()); return; }
        if (q.Hero < 0 || q.Hero >= _s.Party.Classes.Length) { _out.Refuse(q.Seq, "UnknownHero"); return; }
        _s.Campaign = Armory.Ensure(_s.Campaign, _s.Party);
        var cur = _s.Campaign.Loadouts![q.Hero].Attributes;
        _out.Send(new RespecPreviewReply(_out.Next(), q.Seq, Armory.RespecPreview(_s.Campaign, _s.Party, q.Hero, new Ww.Blaze.Content.HeroAttributes(q.Might ?? cur.Might, q.Agility ?? cur.Agility, q.Mind ?? cur.Mind))));
    }
}
