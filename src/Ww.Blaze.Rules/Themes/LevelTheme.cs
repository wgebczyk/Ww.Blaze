namespace Ww.Blaze.Rules;

/// <summary>A theme: the rooms and boss rooms a level of one look is built from (the Cellar, later others). Pure data, loaded from a <c>.theme.json</c> file.</summary>
public sealed class LevelTheme(string id, string name, IReadOnlyDictionary<char, LegendEntry> legend, IReadOnlyList<RoomLook> looks, string about = "")
{
    public string About { get; } = about;
    /// <summary>What each character in the looks of this theme stands for.</summary>
    public IReadOnlyDictionary<char, LegendEntry> Legend { get; } = legend;
    public string Id { get; } = id;
    public string Name { get; } = name;
    public IReadOnlyList<RoomLook> Looks { get; } = looks;
    public IReadOnlyList<RoomLook> FightLooks { get; } = looks.Where(l => !l.IsBoss).ToArray();
    public IReadOnlyList<RoomLook> BossLooks { get; } = looks.Where(l => l.IsBoss).ToArray();

    public RoomLook Look(string id) => Looks.FirstOrDefault(l => l.Id == id) ?? throw new KeyNotFoundException($"Theme {Id} has no look {id}.");
}
