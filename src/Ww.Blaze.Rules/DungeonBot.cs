namespace Ww.Blaze.Rules;

/// <summary>
/// Plays a whole level through <see cref="DungeonState"/> with a <see cref="DungeonPolicy"/>: the same decisions as <see cref="DungeonRun.Play"/> (surge the weakest hero
/// after a fight, clear rooms up to the policy's target, a last all-in rest before the boss), but through the commands a player would give, on a laid-out map.
/// </summary>
public static class DungeonBot
{
    /// <param name="onStep">Called each time the bot is about to decide (on the map, or when a fight has just begun): a place to save a checkpoint, store a log, or stop (tests throw to simulate a crash).</param>
    public static RunResult Play(DungeonState state, DungeonPolicy policy, Action<DungeonState>? onStep = null)
    {
        var cfg = state.Config;
        int fights = state.Map.FightRooms.Count();
        int target = Math.Clamp(policy.ClearRooms, cfg.BossDoorAfter, fights);
        bool goingToBoss = false;

        while (state.Phase != DungeonPhase.Over)
        {
            onStep?.Invoke(state);
            if (state.Phase == DungeonPhase.Fight)
            {
                // the bot plays the heroes through the same command door as a player
                while (state.Phase == DungeonPhase.Fight)
                {
                    var result = state.ApplyFight(state.Fight!.BotCommand()!);
                    if (!result.Ok) throw new InvalidOperationException($"The hero bot's command was refused: {result.Refusal} {result.Detail}");
                }
                continue;
            }

            if (!goingToBoss)
            {
                Rest(state, policy.HealBelow, policy.Reserve);
                bool stop = state.BossDoorOpen && policy.StopPoolFraction > 0 && state.PoolMax > 0 && state.Pool / (double)state.PoolMax <= policy.StopPoolFraction;
                if (state.RoomsCleared >= target || stop)
                {
                    goingToBoss = true;
                    state.SpendAll();   // the last rest: all-in for the boss
                }
            }
            if (state.Phase != DungeonPhase.Map) break;

            var next = goingToBoss ? NextStep(state, to => to.Kind == RoomKind.Boss) : NextStep(state, OnWayToBoss(state)) ?? NextStep(state, to => to.IsFight && !state.IsCleared(to.Id));
            next ??= NextStep(state, to => to.Kind == RoomKind.Boss);   // nothing left to clear: the boss
            if (next is null) { state.Apply(new LeaveLevel()); break; }
            var go = state.Apply(new MoveToRoom(next));
            if (!go.Ok)
            {
                if (go.Refusal == DungeonRefusal.NobodyStanding) { state.Abandon(); break; }
                throw new InvalidOperationException($"The bot's move was refused: {go.Refusal} {go.Detail}");
            }
        }
        onStep?.Invoke(state);
        return state.Result;
    }

    /// <summary>Surge the weakest hero: the free surge first (not when it would be mostly wasted), then the pool down to the reserve for heroes below the fraction.</summary>
    private static void Rest(DungeonState s, double healBelow, int reserve)
    {
        while (s.LowestHero() is { } worst)
        {
            int max = s.MaxHp(worst);
            double frac = s.Hp(worst) / (double)max;
            if (s.FreeSurges > 0)
            {
                int amount = Math.Max(1, (int)Math.Ceiling(s.Config.SurgeFraction * max));
                if (max - s.Hp(worst) < amount / 2.0) return;
            }
            else if (s.Pool <= reserve || frac >= healBelow) return;
            if (!s.Apply(new SpendSurge(worst)).Ok) return;
        }
    }

    /// <summary>The uncleared fight rooms that lie on a way to the boss needing the fewest fights: clearing those first never costs a fight more than the boss door asks for
    /// (a room in a dead end is fought only when nothing on the way is left). Corridors and cleared rooms are free to walk through.</summary>
    private static Func<LevelRoom, bool> OnWayToBoss(DungeonState s)
    {
        var map = s.Map;
        int Cost(LevelRoom r) => r.IsFight && !s.IsCleared(r.Id) ? 1 : 0;
        Dictionary<string, int> Costs(string from)
        {
            var dist = map.Rooms.ToDictionary(r => r.Id, _ => int.MaxValue);
            dist[from] = 0;
            var queue = new PriorityQueue<string, int>();
            queue.Enqueue(from, 0);
            while (queue.TryDequeue(out var id, out var d))
            {
                if (d > dist[id]) continue;
                foreach (var n in map.Neighbours(id))
                {
                    int nd = d + Cost(n);
                    if (nd < dist[n.Id]) { dist[n.Id] = nd; queue.Enqueue(n.Id, nd); }
                }
            }
            return dist;
        }
        var here = Costs(s.Here);
        var boss = Costs(map.Boss.Id);
        int best = here[map.Boss.Id];
        return r => r.IsFight && !s.IsCleared(r.Id) && here[r.Id] != int.MaxValue && here[r.Id] + boss[r.Id] - Cost(r) == best;
    }

    /// <summary>The next room on the shortest way to the nearest room that matches (through cleared and uncleared rooms alike; an uncleared room on the way is fought).</summary>
    private static string? NextStep(DungeonState s, Func<LevelRoom, bool> goal)
    {
        var map = s.Map;
        var first = new Dictionary<string, string?> { [s.Here] = null };
        var queue = new Queue<string>([s.Here]);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            foreach (var n in map.Neighbours(id))
            {
                if (first.ContainsKey(n.Id)) continue;
                first[n.Id] = id == s.Here ? n.Id : first[id];
                if (goal(n)) return first[n.Id];
                queue.Enqueue(n.Id);
            }
        }
        return null;
    }
}
