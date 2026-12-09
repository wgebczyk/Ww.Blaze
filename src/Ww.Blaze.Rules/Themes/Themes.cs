using System.Reflection;

namespace Ww.Blaze.Rules;

/// <summary>The themes of the game, read once from the <c>.theme.json</c> files built into this assembly. A new theme is a new file in <c>Themes/</c>; nothing here changes.</summary>
public static class Themes
{
    private static readonly Lazy<IReadOnlyDictionary<string, LevelTheme>> Loaded = new(Load);

    public static IReadOnlyCollection<LevelTheme> All => Loaded.Value.Values.ToArray();

    public static LevelTheme Get(string id) => Loaded.Value.TryGetValue(id, out var t) ? t : throw new KeyNotFoundException($"No theme '{id}'.");

    private static IReadOnlyDictionary<string, LevelTheme> Load()
    {
        var asm = typeof(Themes).Assembly;
        var themes = new Dictionary<string, LevelTheme>();
        foreach (var name in asm.GetManifestResourceNames().Where(n => n.EndsWith(".theme.json", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal))
        {
            using var stream = asm.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            var theme = ThemeCodec.Read(reader.ReadToEnd(), name);
            themes[theme.Id] = theme;
        }
        return themes;
    }
}
