using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>Development only: a fight, a level or a campaign for a preset party, replacing whatever the player was doing (a test tool, D12).</summary>
internal sealed class SandboxHandlers(SessionContext ctx) : SessionHandlers(ctx)
{
    public void StartSandbox(StartSandboxEncounter s)
    {
        if (!_options.Development)
        {
            _out.Refuse(s.Seq, "NotAvailable", "Sandbox commands exist only in development.");
            return;
        }
        R.DoorSide entry;
        try { entry = Wire.ParseEntry(s.Entry); }
        catch (ArgumentException) { _out.Refuse(s.Seq, "BadEntry", s.Entry); return; }

        var (fight, why) = Sandbox.Create(s.Level, s.PartyPreset, s.RoomSeed, entry);
        if (fight is null) { _out.Refuse(s.Seq, why!, s.PartyPreset); return; }

        DropEverything();
        _combat.Start(fight, null, s.Seq);
    }

    /// <summary>Development only: a whole level for a preset party. Replaces whatever the player was doing (it is a test tool, D12).</summary>
    public void StartLevel(StartSandboxLevel s)
    {
        if (!_options.Development)
        {
            _out.Refuse(s.Seq, "NotAvailable", "Sandbox commands exist only in development.");
            return;
        }
        if (s.Level is < 1 or > 30) { _out.Refuse(s.Seq, "BadLevel"); return; }
        if (s.Rooms is < 6 or > 12) { _out.Refuse(s.Seq, "BadRooms", s.Rooms.ToString()); return; }
        if (!Sandbox.Presets.TryGetValue(s.PartyPreset, out var classes)) { _out.Refuse(s.Seq, "UnknownPreset", s.PartyPreset); return; }

        var party = new PartySpec(classes);
        var level = new LevelSpec(s.Level, s.Rooms, s.FinalBoss || Ww.Blaze.Content.ContentIds.HasFinalBoss(s.Level));   // levels 10, 14, 19, 24 and 30 always end in their final boss
        var dungeon = DungeonSaves.Start(party, level, s.Seed);
        SessionSaves.Prepare(dungeon);
        _saves.StartRun(dungeon, party, level);
        DropEverything();
        (_s.Campaign, _s.Party, _s.Level, _s.Dungeon) = (null, party, level, dungeon);
        _screen.SendCurrent(s.Seq);
    }

    /// <summary>Development only: a campaign on the world map with a preset party (M4.2). Replaces whatever the player was doing.</summary>
    public void StartCampaign(StartSandboxCampaign s)
    {
        if (!_options.Development)
        {
            _out.Refuse(s.Seq, "NotAvailable", "Sandbox commands exist only in development.");
            return;
        }
        if (s.HighestCleared is < 1 or >= R.CampaignState.LastLevel) { _out.Refuse(s.Seq, "BadLevel"); return; }   // 1 to 4: the prologue's town, its places locked
        if (!Sandbox.Presets.TryGetValue(s.PartyPreset, out var classes)) { _out.Refuse(s.Seq, "UnknownPreset", s.PartyPreset); return; }
        if (s.Wounds is { } given && (given.Count != classes.Length || given.Any(w => w is < 0 or > R.CampaignState.MaxWounds))) { _out.Refuse(s.Seq, "BadWounds"); return; }
        bool prologue = s.HighestCleared < PrologueEnd;
        if (prologue && classes.Length != R.Prologue.PartySize(s.HighestCleared + 1)) { _out.Refuse(s.Seq, "PartyNotReady"); return; }
        var party = new PartySpec(classes);
        var campaign = R.CampaignState.New(classes.Length) with { HighestCleared = s.HighestCleared, Loot = Math.Max(0, s.Loot), Unlocked = prologue ? R.TownFacility.None : R.TownFacility.All };   // past the prologue: every place is open
        if (prologue) campaign = campaign with { Mode = R.GameMode.Town, VisitFeePaid = true };   // the prologue's levels end in the town
        if (s.Wounds is { } wounds) campaign = campaign with { Wounds = [.. wounds] };
        campaign = campaign with { Essence = Math.Max(0, s.Essence), Stash = Armory.StashOf(s.Runes), FreeUndo = s.FreeUndo > 0 ? [.. classes.Select(_ => Math.Min(s.FreeUndo, 3))] : null };
        // a sandbox party stands at the level of the next dungeon level, one XP short of the next: a level played there shows the level-up screen
        int heroLevel = Math.Min(campaign.NextLevel, R.Progression.MaxHeroLevel);
        campaign = campaign with { Heroes = [.. classes.Select(_ => new R.HeroProgress(heroLevel, R.Progression.XpToNext(heroLevel) - 1))] };
        Commit(campaign, party);
        DropEverything();
        _s.Level = new LevelSpec(campaign.NextLevel);
        _saves.EndRun();
        if (prologue) _screen.SendCurrent(s.Seq);
        else _out.Send(Wire.World(campaign, party, _out.Next(), s.Seq));
    }

    private const int PrologueEnd = 5;   // the campaign (world map, town) starts after level 5
}
