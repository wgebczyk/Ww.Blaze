using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Ww.Blaze.Server;

/// <summary>Server settings. <see cref="Development"/> switches on the sandbox commands (decision D12); M5.1 removes them from normal play.</summary>
public sealed class ServerOptions
{
    public bool Development { get; set; }

    /// <summary>How long a reaction prompt waits for the player. After it the safe default is applied: Decline (decided 2026-11-21, problem P15).</summary>
    public TimeSpan ReactionTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a new socket may take to send its first message (the Hello with the token).</summary>
    public TimeSpan HelloTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Largest accepted client message in bytes.</summary>
    public int MaxMessageBytes { get; set; } = 64 * 1024;

    /// <summary>The SQLite file of the save store (architecture 6.3, on a volume in Docker). Null = saves live in memory and are lost when the server stops
    /// (tests; the program itself uses <see cref="DefaultSaveFile"/> unless told <c>--in-memory</c>).</summary>
    public string? SaveFile { get; set; }

    public static string DefaultSaveFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Blaze", "server", "blaze.db");

    /// <summary>How long a session with no socket stays in memory. After it the session ends; the next connect loads the world from the store.</summary>
    public TimeSpan SessionIdleTimeout { get; set; } = TimeSpan.FromMinutes(30);
}

/// <summary>
/// What the server keeps for players (architecture 6.3 and 6.4): who they are (device token, no accounts; the session actor only ever sees the player id), the world save
/// of each player, and the combat logs. <see cref="SqliteSaveStore"/> is the real one (one file on a volume); <see cref="MemorySaveStore"/> is for tests and for a server run
/// without a save file. Postgres would be another implementation of this interface.
/// </summary>
public interface ISaveStore
{
    /// <summary>A new player: returns the device token the client keeps.</summary>
    string Register();

    /// <summary>The player a token belongs to, or null.</summary>
    string? PlayerOf(string token);

    /// <summary>The player's world save, migrated to the current schema; null if there is none.</summary>
    WorldSave? LoadWorld(string playerId);

    /// <summary>Replaces the player's world save (a checkpoint).</summary>
    void SaveWorld(string playerId, WorldSave save);

    /// <summary>Removes the player's world save (a new game). The combat logs stay.</summary>
    void DeleteWorld(string playerId);

    /// <summary>Stores the log of a fight that ended; returns its id.</summary>
    long AddCombatLog(string playerId, CombatLogEntry log);

    /// <summary>The player's combat logs, oldest first.</summary>
    IReadOnlyList<CombatLogEntry> CombatLogs(string playerId);
}

public sealed class MemorySaveStore : ISaveStore
{
    private readonly ConcurrentDictionary<string, string> _players = new();
    private readonly ConcurrentDictionary<string, string> _worlds = new();
    private readonly ConcurrentDictionary<string, List<CombatLogEntry>> _logs = new();
    private readonly SaveMigrations _migrations;

    public MemorySaveStore(SaveMigrations? migrations = null) => _migrations = migrations ?? SaveMigrations.Default;

    public string Register()
    {
        string token = NewToken();
        _players[token] = Guid.NewGuid().ToString("N");
        return token;
    }

    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    public string? PlayerOf(string token) => token.Length > 0 && _players.TryGetValue(token, out var id) ? id : null;

    public WorldSave? LoadWorld(string playerId) =>
        _worlds.TryGetValue(playerId, out var json) ? _migrations.Read(json) : null;

    public void SaveWorld(string playerId, WorldSave save) => _worlds[playerId] = SaveMigrations.Write(save);

    public void DeleteWorld(string playerId) => _worlds.TryRemove(playerId, out _);

    public long AddCombatLog(string playerId, CombatLogEntry log)
    {
        var list = _logs.GetOrAdd(playerId, _ => []);
        lock (list) { list.Add(log); return list.Count; }
    }

    public IReadOnlyList<CombatLogEntry> CombatLogs(string playerId)
    {
        if (!_logs.TryGetValue(playerId, out var list)) return [];
        lock (list) return list.ToArray();
    }
}
