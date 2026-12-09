using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ww.Blaze.Rules;

public enum LookKind { Fight, Boss }

/// <summary>The theme file as it is stored (<c>*.theme.json</c>): what <see cref="ThemeCodec"/> reads and writes. Property names are camelCase, enums are written as words.</summary>
public sealed record ThemeFile(string Id, string Name, string About, Dictionary<char, LegendEntry> Legend, List<LookFile> Looks);

/// <summary>One room of a theme file. <paramref name="Rows"/> are the 16 rows of the drawing for the west door; <paramref name="Starts"/> the enemy start squares; <paramref name="Boss"/> the boss square of a boss look.</summary>
public sealed record LookFile(string Id, LookKind Kind, string Name, string Tag, string Note, string[] Rows, Pos[] Starts, Pos? Boss = null);

/// <summary>Reads and writes themes with the standard JSON serializer; the file format is the <see cref="ThemeFile"/> record, nothing is parsed by hand.</summary>
public static class ThemeCodec
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static LevelTheme Read(string json, string source = "theme")
    {
        try
        {
            var file = JsonSerializer.Deserialize<ThemeFile>(json, Options) ?? throw new FormatException($"{source}: empty theme.");
            return ToTheme(file);
        }
        catch (JsonException e) { throw new FormatException($"{source}: {e.Message}", e); }
    }

    public static string Write(LevelTheme theme) => JsonSerializer.Serialize(ToFile(theme), Options);

    public static LevelTheme ToTheme(ThemeFile f)
    {
        var looks = f.Looks.Select(l => new RoomLook(l.Id, l.Name, l.Tag, l.Note, l.Kind == LookKind.Boss, l.Rows, l.Starts, l.Boss, f.Legend)).ToArray();
        return new LevelTheme(f.Id, f.Name, f.Legend, looks, f.About);
    }

    public static ThemeFile ToFile(LevelTheme t) => new(t.Id, t.Name, t.About, new(t.Legend),
        t.Looks.Select(l => new LookFile(l.Id, l.IsBoss ? LookKind.Boss : LookKind.Fight, l.Name, l.Tag, l.Note, l.Rows.ToArray(), l.EnemyStarts.ToArray(), l.BossStart)).ToList());
}
