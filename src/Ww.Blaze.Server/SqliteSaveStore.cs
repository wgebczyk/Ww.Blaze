using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Ww.Blaze.Server;

/// <summary>
/// <see cref="ISaveStore"/> on one SQLite file (architecture 6.3). Tokens are stored as hashes; the world save is one JSON row per player, replaced at each checkpoint in a
/// single transaction (so a crash leaves the previous checkpoint whole); combat logs are rows of their own. A new connection per call: the session actors never share one.
/// </summary>
public sealed class SqliteSaveStore : ISaveStore
{
    private readonly string _connectionString;
    private readonly SaveMigrations _migrations;

    public SqliteSaveStore(string file, SaveMigrations? migrations = null)
    {
        _migrations = migrations ?? SaveMigrations.Default;
        _connectionString = new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString();
        using var c = Open();
        Run(c, "PRAGMA journal_mode = WAL");
        Run(c, "CREATE TABLE IF NOT EXISTS players (token_hash TEXT PRIMARY KEY, player_id TEXT NOT NULL UNIQUE, created TEXT NOT NULL)");
        Run(c, "CREATE TABLE IF NOT EXISTS worlds (player_id TEXT PRIMARY KEY, schema_version INTEGER NOT NULL, content_version TEXT NOT NULL, mode TEXT NOT NULL, json TEXT NOT NULL, updated TEXT NOT NULL)");
        Run(c, "CREATE TABLE IF NOT EXISTS combat_logs (id INTEGER PRIMARY KEY AUTOINCREMENT, player_id TEXT NOT NULL, fight_seed INTEGER NOT NULL, room_id TEXT NOT NULL, outcome TEXT NOT NULL, " +
               "rounds INTEGER NOT NULL, content_version TEXT NOT NULL, json TEXT NOT NULL, created TEXT NOT NULL)");
        Run(c, "CREATE INDEX IF NOT EXISTS combat_logs_player ON combat_logs (player_id, id)");
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_connectionString);
        c.Open();
        return c;
    }

    private static void Run(SqliteConnection c, string sql, params (string, object)[] args)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        cmd.ExecuteNonQuery();
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public string Register()
    {
        string token = MemorySaveStore.NewToken();
        using var c = Open();
        Run(c, "INSERT INTO players (token_hash, player_id, created) VALUES ($h, $p, $t)",
            ("$h", Hash(token)), ("$p", Guid.NewGuid().ToString("N")), ("$t", DateTimeOffset.UtcNow.ToString("O")));
        return token;
    }

    public string? PlayerOf(string token)
    {
        if (token.Length == 0) return null;
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT player_id FROM players WHERE token_hash = $h";
        cmd.Parameters.AddWithValue("$h", Hash(token));
        return cmd.ExecuteScalar() as string;
    }

    public WorldSave? LoadWorld(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT json FROM worlds WHERE player_id = $p";
        cmd.Parameters.AddWithValue("$p", playerId);
        return cmd.ExecuteScalar() is string json ? _migrations.Read(json) : null;
    }

    public void SaveWorld(string playerId, WorldSave save)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        Run(c, "INSERT INTO worlds (player_id, schema_version, content_version, mode, json, updated) VALUES ($p, $v, $cv, $m, $j, $t) " +
               "ON CONFLICT (player_id) DO UPDATE SET schema_version = $v, content_version = $cv, mode = $m, json = $j, updated = $t",
            ("$p", playerId), ("$v", save.SchemaVersion), ("$cv", save.ContentVersion), ("$m", save.Mode), ("$j", SaveMigrations.Write(save)), ("$t", DateTimeOffset.UtcNow.ToString("O")));
        tx.Commit();
    }

    public void DeleteWorld(string playerId)
    {
        using var c = Open();
        Run(c, "DELETE FROM worlds WHERE player_id = $p", ("$p", playerId));
    }

    public long AddCombatLog(string playerId, CombatLogEntry log)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO combat_logs (player_id, fight_seed, room_id, outcome, rounds, content_version, json, created) VALUES ($p, $s, $r, $o, $n, $cv, $j, $t); " +
                          "SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$p", playerId);
        cmd.Parameters.AddWithValue("$s", log.FightSeed);
        cmd.Parameters.AddWithValue("$r", log.RoomId);
        cmd.Parameters.AddWithValue("$o", log.Outcome);
        cmd.Parameters.AddWithValue("$n", log.Rounds);
        cmd.Parameters.AddWithValue("$cv", log.ContentVersion);
        cmd.Parameters.AddWithValue("$j", SaveMigrations.WriteLog(log));
        cmd.Parameters.AddWithValue("$t", log.Created.ToString("O"));
        return (long)cmd.ExecuteScalar()!;
    }

    public IReadOnlyList<CombatLogEntry> CombatLogs(string playerId)
    {
        var list = new List<CombatLogEntry>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT json FROM combat_logs WHERE player_id = $p ORDER BY id";
        cmd.Parameters.AddWithValue("$p", playerId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(SaveMigrations.ReadLog(r.GetString(0)));
        return list;
    }
}
