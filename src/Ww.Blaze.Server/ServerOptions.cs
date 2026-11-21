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
}

/// <summary>
/// Who the players are (architecture 6.4: device token, no accounts). The session actor only ever sees the player id, so a stronger scheme can replace this.
/// In memory for now: the world save and SQLite come in M3, behind this interface.
/// </summary>
public interface ISaveStore
{
    /// <summary>A new player: returns the device token the client keeps.</summary>
    string Register();

    /// <summary>The player a token belongs to, or null.</summary>
    string? PlayerOf(string token);
}

public sealed class MemorySaveStore : ISaveStore
{
    private readonly ConcurrentDictionary<string, string> _players = new();

    public string Register()
    {
        string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        _players[token] = Guid.NewGuid().ToString("N");
        return token;
    }

    public string? PlayerOf(string token) => token.Length > 0 && _players.TryGetValue(token, out var id) ? id : null;
}
