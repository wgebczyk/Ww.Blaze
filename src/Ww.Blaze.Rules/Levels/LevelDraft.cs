namespace Ww.Blaze.Rules;

/// <summary>
/// The level while a <see cref="LevelRecipe"/> is building it: each <see cref="ILevelStage"/> reads what the stages before it left and adds its part.
/// Tiles are kept in parallel lists (index 0 is the start, <see cref="BossIdx"/> the boss) until a stage turns them into <see cref="Rooms"/>.
/// </summary>
public sealed class LevelDraft(DungeonConfig cfg, int partySize, Rng rng)
{
    public DungeonConfig Cfg { get; } = cfg;
    public int PartySize { get; } = partySize;
    public Rng Rng { get; } = rng;

    /// <summary>Tile of each node, in layout order: the spine first (start .. boss), side nodes after it.</summary>
    public List<(int Col, int Row)> Cells { get; } = [];
    /// <summary>True where the node is a corridor tile.</summary>
    public List<bool> Corridor { get; } = [];
    /// <summary>Index of the node each one hangs off (-1 for the start).</summary>
    public List<int> Parent { get; } = [];
    public HashSet<(int Col, int Row)> Occupied { get; } = [];
    public int BossIdx { get; set; }

    /// <summary>Fight rooms wanted, the spine's fight rooms (the boss door count), and how many fight rooms are placed so far.</summary>
    public int Fights { get; set; }
    public int Spine { get; set; }
    public int Placed { get; set; }

    /// <summary>Set by the stage that makes the rooms; index-aligned with <see cref="Cells"/>.</summary>
    public List<LevelRoom> Rooms { get; set; } = [];
    public List<LevelLink> Links { get; set; } = [];

    public LevelMap ToMap() => new() { Rooms = Rooms, Links = Links };
}

/// <summary>One step of building a level (a layout, a fill, a decoration). A stage changes the <see cref="LevelDraft"/> and nothing else, so a new kind of level is a new stage and a line in a recipe.</summary>
public interface ILevelStage
{
    void Apply(LevelDraft draft);
}

/// <summary>An ordered list of stages. The same config, party size and seed always build the same level, so a saved run can rebuild its level from the seed.</summary>
public sealed class LevelRecipe(string id, params ILevelStage[] stages)
{
    public string Id { get; } = id;
    public IReadOnlyList<ILevelStage> Stages { get; } = stages;

    public LevelMap Build(DungeonConfig cfg, int partySize, Rng rng)
    {
        var draft = new LevelDraft(cfg, partySize, rng);
        foreach (var stage in Stages) stage.Apply(draft);
        return draft.ToMap();
    }
}

/// <summary>The recipes of the game by id (<see cref="DungeonConfig.Recipe"/>). A special level is a new entry here and the stages it needs.</summary>
public static class LevelRecipes
{
    public static LevelRecipe Classic { get; } = new("classic", new ClassicSpine(), new ClassicSideRooms(), new ClassicFill(), new ClassicLoops());

    /// <summary>Level 1 of the prologue: a chain of fight rooms with at most one corridor, every room an authored Cellar look.</summary>
    public static LevelRecipe CellarPrologue { get; } = new("cellar-prologue", new ChainSpine(maxCorridors: 1), new ClassicFill(), new AssignLooks("cellar"));

    private static readonly IReadOnlyDictionary<string, LevelRecipe> ById = new[] { Classic, CellarPrologue }.ToDictionary(r => r.Id);

    public static LevelRecipe For(DungeonConfig cfg) => ById.TryGetValue(cfg.Recipe, out var r) ? r : throw new KeyNotFoundException($"No level recipe '{cfg.Recipe}'.");
}
