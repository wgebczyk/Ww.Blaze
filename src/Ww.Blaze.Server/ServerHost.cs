using System.Collections.Concurrent;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Server;

/// <summary>One session actor per player, created on first connect and dropped after <see cref="ServerOptions.SessionIdleTimeout"/> without a socket (the world is in the store).</summary>
public sealed class SessionHub(ServerOptions options, StoreThread store, ILoggerFactory logs)
{
    // Lazy: GetOrAdd may run its factory twice, and a session starts a loop that somebody has to own
    private readonly ConcurrentDictionary<string, Lazy<PlayerSession>> _sessions = new();

    /// <summary>How many sessions are in memory.</summary>
    public int Count => _sessions.Count;

    /// <summary>Hands the socket to the player's session, a new one if there is none or the old one has just ended.</summary>
    public PlayerSession Connect(string playerId, Connection conn, Hello hello)
    {
        while (true)
        {
            var entry = _sessions.GetOrAdd(playerId, id => new Lazy<PlayerSession>(() => new PlayerSession(id, options, store, logs.CreateLogger("Session"), Remove)));
            if (entry.Value.Connect(conn, hello)) return entry.Value;
            _sessions.TryRemove(new KeyValuePair<string, Lazy<PlayerSession>>(playerId, entry));
        }
    }

    private void Remove(PlayerSession session)
    {
        if (_sessions.TryGetValue(session.PlayerId, out var entry) && entry.IsValueCreated && entry.Value == session)
            _sessions.TryRemove(new KeyValuePair<string, Lazy<PlayerSession>>(session.PlayerId, entry));
    }

    public Task StopAllAsync() => Task.WhenAll(_sessions.Values.Select(s => s.Value.StopAsync()));
}

/// <summary>Builds the battle maps at startup, off the request path (review E3), and stops every session actor when the host stops (no blocking: the host awaits it).</summary>
public sealed class SessionShutdown(SessionHub hub, StoreThread store) : IHostedService
{
    public Task StartAsync(CancellationToken ct)
    {
        _ = Task.Run(() => Ww.Blaze.Rules.BattleMap.Warm(new Ww.Blaze.Content.RulesConfig()), CancellationToken.None);   // a fight that comes first waits for the same build
        return Task.CompletedTask;
    }

    /// <summary>The sessions stop first (each awaits its last save), then the store's thread finishes what is queued.</summary>
    public async Task StopAsync(CancellationToken ct)
    {
        await hub.StopAllAsync();
        store.Dispose();
    }
}

/// <summary>The web host: <c>GET /health</c>, <c>POST /register</c> (a device token), <c>GET /catalog</c>, and the <c>/ws</c> socket (architecture 6 and 7).</summary>
public static class ServerHost
{
    public static WebApplication Build(ServerOptions options, string[]? args = null, ISaveStore? store = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args ?? []);
        builder.Services.AddSingleton(options);
        if (store is null && options.SaveFile is { } file) Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        builder.Services.AddSingleton(store ?? (options.SaveFile is { } saveFile ? new SqliteSaveStore(saveFile) : new MemorySaveStore()));
        builder.Services.AddSingleton(sp => new StoreThread(sp.GetRequiredService<ISaveStore>()));
        builder.Services.AddSingleton<SessionHub>();
        builder.Services.AddHostedService<SessionShutdown>();
        var app = builder.Build();
        if (app.Services.GetRequiredService<ISaveStore>() is MemorySaveStore) app.Logger.LogWarning("Saves are kept in memory: every world is lost when the server stops.");
        else app.Logger.LogInformation("Saves are stored in {File}", options.SaveFile is { } path ? Path.GetFullPath(path) : "the store given to the host");
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });

        app.MapGet("/health", () => Results.Json(new { status = "ok", mode = options.Development ? "development" : "production" }));
        app.MapPost("/register", async (StoreThread io) => Results.Json(new { token = await io.Run(s => s.Register()) }));
        app.MapGet("/catalog", () => Results.Text(ProtocolJson.Write(CatalogBuilder.Build()), "application/json"));
        app.Map("/ws", (HttpContext ctx, StoreThread io, SessionHub hub) => Socket(ctx, io, hub, options));

        return app;
    }

    private static async Task Socket(HttpContext ctx, StoreThread io, SessionHub hub, ServerOptions options)
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = StatusCodes.Status400BadRequest; return; }
        using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
        var conn = new Connection(socket);

        // The first message must be Hello with a known token, within a short time.
        // (Cancelling a pending receive would abort the socket, so the timeout races the read instead.)
        var read = conn.ReceiveAsync(options.MaxMessageBytes, ctx.RequestAborted);
        if (await Task.WhenAny(read, Task.Delay(options.HelloTimeout)) != read)
        {
            conn.Send(ProtocolJson.Write(new Refused(1, 0, Refusals.HelloTimeout)));
            await conn.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Hello timeout");
            return;
        }
        var first = await read;
        Hello? h = null;
        if (first is not null) { try { h = ProtocolJson.ReadClient(first) as Hello; } catch (System.Text.Json.JsonException) { } }
        if (h is null)
        {
            conn.Send(ProtocolJson.Write(new Refused(1, 0, Refusals.HelloExpected)));
            await conn.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Hello expected");
            return;
        }
        if (h.ProtocolVersion != ProtocolInfo.Version)
        {
            conn.Send(ProtocolJson.Write(new Refused(1, h.Seq, Refusals.ProtocolVersion, $"Server speaks {ProtocolInfo.Version}.")));
            await conn.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Protocol version");
            return;
        }
        if (await io.Run(s => s.PlayerOf(h.Token)) is not { } player)
        {
            conn.Send(ProtocolJson.Write(new Refused(1, h.Seq, Refusals.BadToken)));
            await conn.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Bad token");
            return;
        }

        var session = hub.Connect(player, conn, h);
        try
        {
            while (await conn.ReceiveAsync(options.MaxMessageBytes, ctx.RequestAborted) is { } text)
            {
                ClientMessage msg;
                try { msg = ProtocolJson.ReadClient(text); }
                catch (System.Text.Json.JsonException)
                {
                    session.Reject(conn, Refusals.BadMessage);
                    continue;
                }
                session.Post(conn, msg);
            }
        }
        finally
        {
            session.Disconnect(conn);
            await conn.CloseAsync(WebSocketCloseStatus.NormalClosure, "Bye");
        }
    }
}
