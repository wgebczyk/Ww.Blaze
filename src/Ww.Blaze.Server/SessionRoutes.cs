using Ww.Blaze.Protocol;
using R = Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>How a message is answered (A1 step 9): a command always with a <see cref="CommandResult"/>; a request (a query, a sandbox start, Hello) with its own reply or a <see cref="Refused"/>.</summary>
internal enum MessageKind { Command, Request }

/// <summary>The handler groups of one session.</summary>
internal sealed record HandlerSet(MenuHandlers Menu, SandboxHandlers Sandbox, TownHandlers Town, ProgressHandlers Progress, DungeonHandlers Dungeon, FightHandlers Fight, OverlayHandlers Overlay)
{
    public HandlerSet(SessionContext ctx) : this(new(ctx), new(ctx), new(ctx), new(ctx), new(ctx), new(ctx), new(ctx)) { }
}

/// <summary>Where a message may be sent: null when it fits, otherwise the refusal code.</summary>
internal delegate string? Guard(SessionContext ctx);

/// <param name="Detail">The detail of a guard's refusal; null gives the mode.</param>
/// <param name="Handle">Awaited by the session's loop: a handler that saves waits for the store (S4).</param>
internal sealed record Route(MessageKind Kind, Guard Guard, Func<HandlerSet, ClientMessage, Task> Handle, string? Detail = null);

/// <summary>
/// Every client message, where it may be sent and who handles it (A1 step 7). The guards are the "allowed messages per mode" table: a message whose guard fails
/// is turned away with the guard's code and the mode, and its handler never runs, so the handlers check only their own arguments.
/// </summary>
internal static class SessionRoutes
{
    public static IReadOnlyDictionary<Type, Route> Table { get; } = Build();

    /// <summary>Answers one client message.</summary>
    public static Task Dispatch(SessionContext ctx, HandlerSet handlers, ClientMessage msg)
    {
        if (!Table.TryGetValue(msg.GetType(), out var route)) { ctx.Out.Refuse(msg.Seq, Refusals.UnknownMessage, msg.GetType().Name); return Task.CompletedTask; }
        if (route.Guard(ctx) is { } code) { ctx.TurnAway(route.Kind, msg.Seq, code, route.Detail ?? ctx.Screen.ModeName()); return Task.CompletedTask; }
        return route.Handle(handlers, msg);
    }

    private static readonly R.GameMode[] TownModes = [R.GameMode.Town, R.GameMode.Temple, R.GameMode.PartyHall, R.GameMode.Forge, R.GameMode.Stash];

    // ---------------------------------------------------------------- the guards

    private static string? Always(SessionContext _) => null;
    private static string? Development(SessionContext c) => c.Options.Development ? null : Refusals.NotAvailable;

    /// <summary>No world yet: no party, no campaign, nothing in progress.</summary>
    private static string? NoWorld(SessionContext c) => c.State is { Party: null, Campaign: null, Dungeon: null, Fight: null } ? null : Refusals.HasParty;

    /// <summary>A campaign, between levels.</summary>
    private static string? BetweenLevels(SessionContext c) => c.State is { Campaign: not null, Dungeon: null, Fight: null } ? null : Refusals.WrongMode;

    private static Guard InCampaignMode(params R.GameMode[] modes) =>
        c => c.State is { Campaign: { } k, Party: not null, Dungeon: null, Fight: null } && modes.Contains(k.Mode) ? null : Refusals.WrongMode;

    private static string? InTown(SessionContext c) => c.State is not { Campaign: { } k, Party: not null } ? Refusals.NoCampaign : TownModes.Contains(k.Mode) ? null : Refusals.WrongMode;
    private static string? HasCampaign(SessionContext c) => c.State is { Campaign: not null, Party: not null } ? null : Refusals.NoCampaign;

    /// <summary>A level on its map, no fight on screen.</summary>
    private static string? OnMap(SessionContext c) => c.State.Dungeon is not { } d ? Refusals.NoLevel : c.State.Fight is null && d.Phase == R.DungeonPhase.Map ? null : Refusals.WrongMode;

    /// <summary>The gate warning: on the map, with an open boss door next to the party, on a final-boss level.</summary>
    private static string? AtBossGate(SessionContext c) =>
        c.State is { Dungeon: { Phase: R.DungeonPhase.Map } d, Fight: null } && d.Config.FinalBoss && d.BossDoorOpen && d.Map.Neighbours(d.Here).Any(r => r.Kind == R.RoomKind.Boss) ? null : Refusals.NoBossWarning;

    /// <summary>A finished fight, or a level that is over.</summary>
    private static string? CanContinue(SessionContext c) =>
        c.State.Fight is { IsOver: true } || c.State is { Fight: null, Dungeon.Phase: R.DungeonPhase.Over } ? null : Refusals.NothingToContinue;

    private static string? InFight(SessionContext c) => c.State.Fight is not null ? null : Refusals.NoFight;

    // ---------------------------------------------------------------- the table

    private static Dictionary<Type, Route> Build()
    {
        var t = new Dictionary<Type, Route>();
        // every command may save, so Cmd takes an async handler; Req is for a request that only answers, ReqAsync for one that saves
        // (distinct names, so a Task is never dropped by an Action overload)
        void Req<T>(Guard g, Action<HandlerSet, T> h, string? detail = null) where T : ClientMessage => t.Add(typeof(T), new(MessageKind.Request, g, (s, m) => { h(s, (T)m); return Task.CompletedTask; }, detail));
        void Cmd<T>(Guard g, Func<HandlerSet, T, Task> h) where T : ClientMessage => t.Add(typeof(T), new(MessageKind.Command, g, (s, m) => h(s, (T)m)));
        void ReqAsync<T>(Guard g, Func<HandlerSet, T, Task> h, string? detail = null) where T : ClientMessage => t.Add(typeof(T), new(MessageKind.Request, g, (s, m) => h(s, (T)m), detail));

        Req<Hello>(_ => Refusals.AlreadyHello, (_, _) => { }, "");

        // development only
        const string devOnly = "Sandbox commands exist only in development.";
        Req<StartSandboxEncounter>(Development, (h, m) => h.Sandbox.StartSandbox(m), devOnly);
        ReqAsync<StartSandboxLevel>(Development, (h, m) => h.Sandbox.StartLevel(m), devOnly);
        ReqAsync<StartSandboxCampaign>(Development, (h, m) => h.Sandbox.StartCampaign(m), devOnly);

        // the main menu
        Req<WorldSummaryQuery>(Always, (h, m) => h.Menu.OnWorldSummary(m.Seq));
        Cmd<NewGameCmd>(Always, (h, m) => h.Menu.OnNewGame(m.Seq));
        Req<HeroOptionsQuery>(Always, (h, m) => h.Menu.OnHeroOptions(m.Seq));
        Req<HeroPreviewQuery>(Always, (h, m) => h.Menu.OnHeroPreview(m));
        Cmd<CreateHeroCmd>(NoWorld, (h, m) => h.Menu.OnCreateHero(m));

        // the world map and the town
        Cmd<GoToTownCmd>(BetweenLevels, (h, m) => h.Town.OnTownCommand(m));
        Cmd<LeaveTownCmd>(BetweenLevels, (h, m) => h.Town.OnTownCommand(m));
        Cmd<OpenTownScreenCmd>(BetweenLevels, (h, m) => h.Town.OnTownCommand(m));
        Cmd<CureCmd>(BetweenLevels, (h, m) => h.Town.OnTownCommand(m));
        Cmd<RespecCmd>(BetweenLevels, (h, m) => h.Town.OnTownCommand(m));
        Cmd<ForgeRuneCmd>(BetweenLevels, (h, m) => h.Town.OnTownCommand(m));
        Cmd<SocketRuneCmd>(InTown, (h, m) => h.Town.OnRuneCommand(m));
        Cmd<UnsocketRuneCmd>(InTown, (h, m) => h.Town.OnRuneCommand(m));
        Cmd<MoveRuneCmd>(InTown, (h, m) => h.Town.OnRuneCommand(m));
        Cmd<BreakRuneCmd>(InTown, (h, m) => h.Town.OnRuneCommand(m));
        Req<ForgeQuery>(InCampaignMode(R.GameMode.Forge, R.GameMode.Stash), (h, m) => h.Town.OnForgeQuery(m));
        Req<RespecPreviewQuery>(InCampaignMode(R.GameMode.PartyHall, R.GameMode.LevelUp), (h, m) => h.Town.OnRespecPreview(m));

        // between levels
        Cmd<EnterLevelCmd>(InCampaignMode(R.GameMode.World), (h, m) => h.Progress.OnEnterLevel(m));
        Cmd<EnterQuestCmd>(InCampaignMode(R.GameMode.Town), (h, m) => h.Progress.OnEnterQuest(m));
        Cmd<PickUpgradeCmd>(InCampaignMode(R.GameMode.LevelUp), (h, m) => h.Progress.OnPickUpgrade(m));
        Cmd<LeaveLevelUpCmd>(InCampaignMode(R.GameMode.LevelUp), (h, m) => h.Progress.OnLeaveLevelUp(m.Seq));
        Cmd<WelcomeHeroCmd>(InCampaignMode(R.GameMode.HeroJoins), (h, m) => h.Progress.OnWelcomeHero(m.Seq));
        Cmd<LeaveEpilogueCmd>(InCampaignMode(R.GameMode.Epilogue), (h, m) => h.Progress.OnLeaveEpilogue(m.Seq));

        // over every campaign screen
        Req<HeroSheetQuery>(HasCampaign, (h, m) => h.Overlay.OnHeroSheet(m));

        // a level
        Cmd<MoveToRoomCmd>(OnMap, (h, m) => h.Dungeon.OnDungeonCommand(m));
        Cmd<EnterBossCmd>(OnMap, (h, m) => h.Dungeon.OnDungeonCommand(m));
        Cmd<SpendSurgesCmd>(OnMap, (h, m) => h.Dungeon.OnDungeonCommand(m));
        Cmd<LeaveLevelCmd>(OnMap, (h, m) => h.Dungeon.OnDungeonCommand(m));
        Req<BossWarningQuery>(AtBossGate, (h, m) => h.Dungeon.OnBossWarning(m.Seq));
        Cmd<ContinueCmd>(CanContinue, (h, m) => h.Fight.TryContinue(m.Seq) ? Task.CompletedTask : h.Dungeon.OnContinue(m.Seq));

        // a fight
        Cmd<MoveCmd>(InFight, (h, m) => h.Fight.OnCommand(m));
        Cmd<UsePowerCmd>(InFight, (h, m) => h.Fight.OnCommand(m));
        Cmd<UseSurgeCmd>(InFight, (h, m) => h.Fight.OnCommand(m));
        Cmd<EndTurnCmd>(InFight, (h, m) => h.Fight.OnCommand(m));
        Cmd<ReactCmd>(InFight, (h, m) => h.Fight.OnCommand(m));
        Cmd<DeclineCmd>(InFight, (h, m) => h.Fight.OnCommand(m));
        Req<PreviewMoveQuery>(InFight, (h, m) => h.Fight.OnQuery(m));
        Req<InspectEnemyMoveQuery>(InFight, (h, m) => h.Fight.OnQuery(m));
        Req<PreviewPowerQuery>(InFight, (h, m) => h.Fight.OnQuery(m));
        Req<PreviewApproachQuery>(InFight, (h, m) => h.Fight.OnQuery(m));
        Req<LegalActionsQuery>(InFight, (h, m) => h.Fight.OnQuery(m));
        Req<AuraZonesQuery>(InFight, (h, m) => h.Fight.OnQuery(m));
        return t;
    }
}
