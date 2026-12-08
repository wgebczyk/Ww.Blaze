using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Core;

/// <summary>What a headless level came to (milestone M3.8).</summary>
public sealed record HeadlessLevelResult(string End, int Fights, int FightsWon, int Commands, int Refusals, int SurgesSpent, double KeptLoot, int RoomsCleared, bool SawGateWarning);

/// <summary>
/// A client with no screen that plays a whole dungeon level over the socket like a careful player: it explores the map it is shown (fog included, so it only knows what the snapshots say),
/// clears the rooms the boss door needs, heals the weakest hero with surges between fights, goes to the boss, confirms the gate warning when there is one, and fights with a greedy policy that asks the server
/// for previews (<see cref="PlayFightAsync"/>: the power with the best expected damage, else walk towards the nearest creature, a surge when low). Every command it sends comes from a snapshot or an answer of the
/// server, so a refusal counts as a finding. Used by the end-to-end tests and as a smoke test of the whole milestone.
/// </summary>
public sealed class HeadlessLevelPlayer(GameClient client, Random rng)
{
    private int _commands, _refusals, _surges, _fights, _won;
    private bool _gate;
    private string? _lastRefusal;
    private string? _boss;                       // the room that stayed shut while the door was: the boss's

    public int Commands => _commands;

    /// <summary>Plays the level the server has for this player (or starts a sandbox level when there is none) until its result, then leaves the result for the menu.</summary>
    public async Task<HeadlessLevelResult> PlayLevelAsync(int level, string preset, int rooms, long seed, int maxSteps = 400, Func<GameClient, Task<bool>>? beforeStep = null, CancellationToken ct = default)
    {
        if (client.Welcome is null) { await client.ConnectAsync(ct); await client.FlushAsync(ct); }     // a level the server had is on screen once everything it sent has been read
        if (client.Dungeon is null && client.Screen == ClientScreen.None)
        {
            var reply = await client.RequestAsync(q => new StartSandboxLevel(q, level, preset, seed, rooms), ct);
            if (reply is Refused r) throw new InvalidOperationException($"The server refused the level: {r.Reason}.");
            await client.FlushAsync(ct);
        }

        for (int step = 0; step < maxSteps; step++)
        {
            ct.ThrowIfCancellationRequested();
            await client.FlushAsync(ct);
            if (beforeStep is not null && await beforeStep(client)) return Unfinished();

            switch (client.Screen)
            {
                case ClientScreen.Combat:
                    await PlayFightAsync(ct);
                    await Command(q => new ContinueCmd(q), ct);
                    break;

                case ClientScreen.Dungeon:
                    await ExploreAsync(client.Dungeon!, ct);
                    break;

                case ClientScreen.Result:
                    var res = client.Dungeon!.Result!;
                    var done = new HeadlessLevelResult(res.End, _fights, _won, _commands, _refusals, _surges, res.KeptLoot, res.RoomsCleared, _gate);
                    await Command(q => new ContinueCmd(q), ct);
                    return done;

                default:
                    throw new InvalidOperationException("The server has no level for this player.");
            }
        }
        throw new InvalidOperationException($"The level did not end in {maxSteps} steps (screen {client.Screen}, in {client.Dungeon?.Here}, {client.Dungeon?.RoomsCleared} cleared, last refusal: {_lastRefusal}).");
    }

    private HeadlessLevelResult Unfinished() => new("Unfinished", _fights, _won, _commands, _refusals, _surges, 0, client.Dungeon?.RoomsCleared ?? 0, _gate);

    // ------------------------------------------------------------------ the map

    private async Task ExploreAsync(DungeonSnapshot snap, CancellationToken ct)
    {
        // A room next to the party that will not open while the boss door is shut is the boss's (a far room is not enterable either, so only the party's neighbours count).
        if (!snap.BossDoorOpen)
        {
            var near = snap.Map.Links.Where(l => l.A == snap.Here || l.B == snap.Here).Select(l => l.A == snap.Here ? l.B : l.A).ToHashSet();
            foreach (var r in snap.Map.Rooms)
                if (r.Visibility == "seen" && !r.CanEnter && near.Contains(r.Id)) _boss = r.Id;
        }

        bool toBoss = snap.BossDoorOpen && snap.RoomsCleared >= snap.BossDoorNeeded;

        // between fights: heal the weakest hero (everyone before the boss)
        if (await HealAsync(snap, all: toBoss, ct)) return;

        var here = snap.Here;
        var path = toBoss && _boss is not null ? PathTo(snap, here, r => r.Id == _boss) : PathTo(snap, here, r => !r.Cleared && r.Id != _boss && r.Id != here && r.Visibility == "seen");
        if (path is null || path.Count == 0)
        {
            if (toBoss) throw new InvalidOperationException("No way to the boss in the map the server shows.");
            await Command(q => new LeaveLevelCmd(q), ct);                  // everything explored and the door still shut: nothing else to do
            return;
        }

        string next = path[0];
        if (path.Count == 1 && next == _boss)
        {
            await EnterBossAsync(ct);
            return;
        }
        var move = await Command(q => new MoveToRoomCmd(q, next), ct, countRefusal: false);
        if (!move.Ok && move.Detail == "UseEnterBoss") _boss = next;           // the server says this is the boss room: not for now
        else if (!move.Ok) _refusals++;
    }

    private async Task EnterBossAsync(CancellationToken ct)
    {
        var r = await Command(q => new EnterBossCmd(q), ct, countRefusal: false);
        if (r.Ok || r.Refusal != Refusals.BossWarning) { if (!r.Ok) _refusals++; return; }
        _gate = true;
        if (await client.RequestAsync(q => new BossWarningQuery(q), ct) is not BossWarningReply) throw new InvalidOperationException("The gate warning has no facts.");
        await Command(q => new EnterBossCmd(q, Confirmed: true), ct);
    }

    /// <summary>The way to the nearest room that matches, over the rooms and links the snapshot shows: the rooms to walk through, the last one being the goal. Null when there is none.</summary>
    private static List<string>? PathTo(DungeonSnapshot snap, string from, Func<MapRoomDto, bool> goal)
    {
        var rooms = snap.Map.Rooms.ToDictionary(r => r.Id);
        var adj = rooms.Keys.ToDictionary(id => id, _ => new List<string>());
        foreach (var l in snap.Map.Links)
        {
            if (!adj.ContainsKey(l.A) || !adj.ContainsKey(l.B)) continue;
            adj[l.A].Add(l.B); adj[l.B].Add(l.A);
        }
        var prev = new Dictionary<string, string?> { [from] = null };
        var queue = new Queue<string>([from]);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            foreach (var n in adj[id])
            {
                if (prev.ContainsKey(n)) continue;
                prev[n] = id;
                if (goal(rooms[n]))
                {
                    var path = new List<string>();
                    for (var at = n; at != from; at = prev[at]!) path.Add(at);
                    path.Reverse();
                    return path;
                }
                queue.Enqueue(n);
            }
        }
        return null;
    }

    private async Task<bool> HealAsync(DungeonSnapshot snap, bool all, CancellationToken ct)
    {
        if (snap.Pool + snap.FreeSurges <= 0) return false;
        var hurt = snap.Heroes.Where(h => !h.Out && h.Hp < h.MaxHp && (all || h.Hp < 0.75 * h.MaxHp)).OrderBy(h => h.Hp / (double)h.MaxHp).FirstOrDefault();
        if (hurt is null) return false;
        var r = await Command(q => new SpendSurgesCmd(q, [hurt.Id]), ct);
        if (r.Ok) _surges++;
        return r.Ok;
    }

    // ------------------------------------------------------------------ a fight

    /// <summary>Plays the fight on the screen to its end with a greedy policy (heroes act on their turns, reactions are taken, a surge when a hero is low).</summary>
    public async Task PlayFightAsync(CancellationToken ct = default)
    {
        var player = client.Player;
        player.Pump();
        _fights++;
        int stuck = 0;
        while (_commands < 100000)
        {
            ct.ThrowIfCancellationRequested();
            var reply = await client.RequestAsync(q => new LegalActionsQuery(q), ct);
            player.Pump();
            var state = player.State ?? throw new InvalidOperationException("No fight on screen.");
            if (state.IsOver) { if (state.Outcome == "HeroesWin") _won++; return; }

            if (state.Pending is { } prompt)
            {
                await Command(q => new ReactCmd(q, prompt.Reactor, prompt.ReactionId), ct);
                continue;
            }
            if (reply is not LegalActionsReply legal) { await Task.Delay(10, ct); continue; }
            if (++stuck > 60) { await Command(q => new EndTurnCmd(q), ct); stuck = 0; continue; }
            if (await ActAsync(legal, state, ct)) stuck = 0; else { await Command(q => new EndTurnCmd(q), ct); stuck = 0; }
        }
        throw new InvalidOperationException("The fight did not end.");
    }

    private async Task<bool> ActAsync(LegalActionsReply legal, CombatState state, CancellationToken ct)
    {
        var me = state.Unit(legal.Actor);
        if (legal.CanSurge && me.Hp <= 0.35 * me.MaxHp && me.Hp < me.MaxHp)
            if ((await Command(q => new UseSurgeCmd(q), ct)).Ok) return true;

        // the power with the best expected damage on creatures, minus what it would do to heroes
        (double Score, string Id, PowerOptionDto Option)? best = null;
        foreach (var power in legal.Powers.Where(p => p.Usable))
        {
            if (await client.RequestAsync(q => new PreviewPowerQuery(q, power.AttackId), ct) is not PowerPreviewReply preview || !preview.Usable) continue;
            foreach (var o in preview.Options.Where(o => o.Valid))
            {
                double score = 0;
                foreach (var a in o.Affected)
                {
                    if (!a.LineOfSight) continue;
                    double value = a.HitChance * (a.DamageMin + a.DamageMax) / 2.0 + a.Ongoing * 0.5;
                    score += state.Unit(a.Unit).IsHero ? -value : value;
                }
                if (score > 0 && (best is null || score > best.Value.Score)) best = (score, power.AttackId, o);
            }
        }
        if (best is { } b)
        {
            var r = await Command(q => new UsePowerCmd(q, b.Id, b.Option.Target, b.Option.Origin), ct);
            if (r.Ok) return true;
        }

        // nothing to hit from here: walk towards the nearest creature
        if (legal.CanMove && legal.SpeedLeft > 0)
        {
            var foes = state.Units.Where(u => !u.IsHero && u.Alive).Select(u => u.Pos).ToList();
            if (foes.Count > 0 && await client.RequestAsync(q => new PreviewMoveQuery(q), ct) is MovePreviewReply preview)
            {
                int Dist(Square s) => foes.Min(f => Math.Max(Math.Abs(f.X - s.X), Math.Abs(f.Y - s.Y)));
                var tiles = preview.Tiles.ToDictionary(t => t.Pos);
                var here = tiles.Values.FirstOrDefault(t => t.From is null);
                var stops = preview.Tiles.Where(t => t.CanStop && t.From is not null).ToList();
                if (here is not null && stops.Count > 0)
                {
                    int now = Dist(here.Pos);
                    var target = stops.OrderBy(t => Dist(t.Pos)).ThenBy(_ => rng.Next()).First();
                    if (Dist(target.Pos) < now)
                    {
                        var path = new List<Square>();
                        for (var t = target; t.From is not null; t = tiles[t.From.Value]) path.Add(t.Pos);
                        path.Reverse();
                        if ((await Command(q => new MoveCmd(q, path), ct)).Ok) return true;
                    }
                }
            }
        }
        return false;
    }

    private async Task<CommandResult> Command(Func<long, ClientMessage> make, CancellationToken ct, bool countRefusal = true)
    {
        var r = await client.CommandAsync(make, ct);
        _commands++;
        if (!r.Ok) _lastRefusal = $"{r.Refusal} {r.Detail}";
        if (!r.Ok && countRefusal) _refusals++;
        return r;
    }
}
