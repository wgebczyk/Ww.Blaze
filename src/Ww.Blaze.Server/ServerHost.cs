using System.Collections.Concurrent;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Server;

/// <summary>One session actor per player, created on first connect and kept in memory (a dungeon run is also saved at its checkpoints).</summary>
public sealed class SessionHub(ServerOptions options, ISaveStore store, ILoggerFactory logs)
{
    private readonly ConcurrentDictionary<string, PlayerSession> _sessions = new();

    public PlayerSession For(string playerId) => _sessions.GetOrAdd(playerId, id => new PlayerSession(id, options, store, logs.CreateLogger("Session")));

    public Task StopAllAsync() => Task.WhenAll(_sessions.Values.Select(s => s.StopAsync()));
}

/// <summary>Stops every session actor when the host stops (no blocking: the host awaits it).</summary>
public sealed class SessionShutdown(SessionHub hub) : IHostedService
{
    public Task StartAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StopAsync(CancellationToken ct) => hub.StopAllAsync();
}

/// <summary>The web host: <c>GET /health</c>, <c>POST /register</c> (a device token), <c>GET /catalog</c>, and the <c>/ws</c> socket (architecture 6 and 7).</summary>
public static class ServerHost
{
    public static WebApplication Build(ServerOptions options, string[]? args = null, ISaveStore? store = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args ?? []);
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(store ?? (options.SaveFile is { } file ? new SqliteSaveStore(file) : new MemorySaveStore()));
        builder.Services.AddSingleton<SessionHub>();
        builder.Services.AddHostedService<SessionShutdown>();
        var app = builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });

        app.MapGet("/health", () => Results.Json(new { status = "ok", mode = options.Development ? "development" : "production" }));
        app.MapPost("/register", (ISaveStore s) => Results.Json(new { token = s.Register() }));
        app.MapGet("/catalog", () => Results.Text(ProtocolJson.Write(CatalogBuilder.Build()), "application/json"));
        app.Map("/ws", (HttpContext ctx, ISaveStore s, SessionHub hub) => Socket(ctx, s, hub, options));

        return app;
    }

    private static async Task Socket(HttpContext ctx, ISaveStore store, SessionHub hub, ServerOptions options)
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = StatusCodes.Status400BadRequest; return; }
        using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
        var conn = new Connection(socket);

        // The first message must be Hello with a known token, within a short time.
        // (Cancelling a pending receive would abort the socket, so the timeout races the read instead.)
        var read = conn.ReceiveAsync(options.MaxMessageBytes, ctx.RequestAborted);
        if (await Task.WhenAny(read, Task.Delay(options.HelloTimeout)) != read)
        {
            conn.Send(ProtocolJson.Write(new Refused(1, 0, "HelloTimeout")));
            await conn.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Hello timeout");
            return;
        }
        var first = await read;
        Hello? h = null;
        if (first is not null) { try { h = ProtocolJson.ReadClient(first) as Hello; } catch (System.Text.Json.JsonException) { } }
        if (h is null)
        {
            conn.Send(ProtocolJson.Write(new Refused(1, 0, "HelloExpected")));
            await conn.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Hello expected");
            return;
        }
        if (h.ProtocolVersion != ProtocolInfo.Version)
        {
            conn.Send(ProtocolJson.Write(new Refused(1, h.Seq, "ProtocolVersion", $"Server speaks {ProtocolInfo.Version}.")));
            await conn.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Protocol version");
            return;
        }
        if (store.PlayerOf(h.Token) is not { } player)
        {
            conn.Send(ProtocolJson.Write(new Refused(1, h.Seq, "BadToken")));
            await conn.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Bad token");
            return;
        }

        var session = hub.For(player);
        session.Connect(conn, h);
        try
        {
            while (await conn.ReceiveAsync(options.MaxMessageBytes, ctx.RequestAborted) is { } text)
            {
                ClientMessage msg;
                try { msg = ProtocolJson.ReadClient(text); }
                catch (System.Text.Json.JsonException)
                {
                    session.Reject(conn, "BadMessage");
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
