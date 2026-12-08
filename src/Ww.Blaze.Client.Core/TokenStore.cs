namespace Ww.Blaze.Client.Core;

/// <summary>Where the device token is kept (architecture 6.4). Losing it loses the world, for now.</summary>
public interface ITokenStore
{
    string? Load();
    void Save(string token);
}

public sealed class MemoryTokenStore(string? token = null) : ITokenStore
{
    private string? _token = token;
    public string? Load() => _token;
    public void Save(string token) => _token = token;
}

/// <summary>A one-line text file; by default in the user's local application data.</summary>
public sealed class FileTokenStore(string path) : ITokenStore
{
    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Blaze", "device-token.txt");

    public FileTokenStore() : this(DefaultPath) { }

    public string? Load()
    {
        try { return File.Exists(path) ? File.ReadAllText(path).Trim() is { Length: > 0 } t ? t : null : null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>A different token that is already stored is never thrown away: it is copied to a <c>.bak</c> file next to it first (it is the only key to its world).</summary>
    public void Save(string token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        if (Load() is { } old && old != token) File.Copy(path, $"{path}.{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}.bak");
        File.WriteAllText(path, token);
    }
}
