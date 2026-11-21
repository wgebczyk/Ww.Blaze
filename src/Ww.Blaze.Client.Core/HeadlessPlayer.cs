using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Core;

/// <summary>What a headless fight came to.</summary>
public sealed record HeadlessResult(string? Outcome, int Commands, int Refusals, int ReactionsTaken, int ReactionsDeclined, int Moves, int Powers);

/// <summary>
/// A client with no screen that plays a fight with random legal commands, asking the server what is legal (architecture 7.3) exactly as a screen would.
/// Used for end-to-end tests against the real server and as a smoke test of the protocol. Every command it sends comes from a legal-actions or preview answer,
/// so a refusal counts as a finding.
/// </summary>
public sealed class HeadlessPlayer(GameClient client, Random rng)
{
    private int _commands, _refusals, _taken, _declined, _moves, _powers;

    public async Task<HeadlessResult> PlayToEndAsync(int maxCommands = 3000, CancellationToken ct = default)
    {
        var player = client.Player;
        player.Pump();
        while (_commands < maxCommands)
        {
            ct.ThrowIfCancellationRequested();

            // Any query is answered after every event sent before it, so afterwards the pumped state is current.
            var reply = await client.RequestAsync(q => new LegalActionsQuery(q), ct);
            player.Pump();
            var state = player.State ?? throw new InvalidOperationException("No fight: start one first.");
            if (state.IsOver) break;

            if (state.Pending is { } prompt)
            {
                bool take = rng.Next(2) == 0;
                var r = await Command(q => take ? new ReactCmd(q, prompt.Reactor, prompt.ReactionId) : new DeclineCmd(q), ct);
                if (r.Ok) { if (take) _taken++; else _declined++; }
                continue;
            }
            if (reply is not LegalActionsReply legal) { await Task.Delay(10, ct); continue; }     // nobody's turn yet (a timeout is about to fire)
            await Act(legal, state, ct);
        }
        return new HeadlessResult(player.State?.Outcome, _commands, _refusals, _taken, _declined, _moves, _powers);
    }

    private async Task Act(LegalActionsReply legal, CombatState state, CancellationToken ct)
    {
        var usable = legal.Powers.Where(p => p.Usable).ToList();
        int roll = rng.Next(100);
        if (usable.Count > 0 && roll < 65 && await TryPower(usable[rng.Next(usable.Count)], ct)) return;
        if (legal.CanMove && legal.SpeedLeft > 0 && roll < 85 && await TryMove(false, ct)) return;
        if (legal.CanDash && rng.Next(100) < 15 && await TryMove(true, ct)) return;               // the standard action spent on a second move
        if (legal.CanSurge && roll >= 85 && roll < 92)
        {
            var hurt = state.Units.Where(u => u.IsHero && u.Alive && u.Hp < u.MaxHp).ToList();
            if (hurt.Count > 0 && (await Command(q => new UseSurgeCmd(q), ct)).Ok) return;
        }
        await Command(q => new EndTurnCmd(q), ct);
    }

    private async Task<bool> TryPower(PowerStateDto power, CancellationToken ct)
    {
        if (await client.RequestAsync(q => new PreviewPowerQuery(q, power.AttackId), ct) is not PowerPreviewReply preview) return false;
        var options = preview.Options.Where(o => o.Valid && o.Affected.Count > 0).ToList();
        if (!preview.Usable || options.Count == 0) return false;
        var o = options[rng.Next(options.Count)];
        var r = await Command(q => new UsePowerCmd(q, power.AttackId, o.Target, o.Origin), ct);
        if (r.Ok) _powers++;
        return r.Ok;
    }

    private async Task<bool> TryMove(bool dash, CancellationToken ct)
    {
        if (await client.RequestAsync(q => new PreviewMoveQuery(q, null, dash), ct) is not MovePreviewReply preview) return false;
        var tiles = preview.Tiles.ToDictionary(t => t.Pos);
        var stops = preview.Tiles.Where(t => t.CanStop && t.From is not null).ToList();
        if (stops.Count == 0) return false;

        // the path is the chain of "from" squares back to the hero's own square
        var path = new List<Square>();
        for (var t = stops[rng.Next(stops.Count)]; t.From is not null; t = tiles[t.From.Value]) path.Add(t.Pos);
        path.Reverse();
        var r = await Command(q => new MoveCmd(q, path, null, dash), ct);
        if (r.Ok) _moves++;
        return r.Ok;
    }

    private async Task<CommandResult> Command(Func<long, ClientMessage> make, CancellationToken ct)
    {
        var r = await client.CommandAsync(make, ct);
        _commands++;
        if (!r.Ok) _refusals++;
        return r;
    }
}
