namespace Ww.Blaze.Client.Avalonia.Text;

/// <summary>
/// Client string table keyed by id, English only (decision D16): the client builds all text from ids and numbers, so
/// localization stays possible. In M1 the mock view models fill it with the canvas's sample text; that text never moves into
/// rules, content or tests (the canvas text is made up). A missing id returns the id itself and is remembered.
/// </summary>
public static class UiStrings
{
    private static readonly Dictionary<string, string> Table = new();
    private static readonly HashSet<string> MissingIds = new();

    static UiStrings() { MockStrings.Register(); ScreenTips.Register(); }

    public static IReadOnlyCollection<string> Missing => MissingIds;

    public static void Set(string id, string text) => Table[id] = text;

    /// <summary>Forgets a text (the live screens reuse ids from turn to turn, so a detail that no longer applies must go).</summary>
    public static void Remove(string id) => Table.Remove(id);

    public static bool Has(string id) => Table.ContainsKey(id);

    public static string Get(string id)
    {
        if (Table.TryGetValue(id, out var text)) return text;
        MissingIds.Add(id);
        return id;
    }

    /// <summary>Plain tip line of a hover target; <c>&lt;id&gt;.tip</c>.</summary>
    public static string Tip(string id) => Get(id + ".tip");

    /// <summary>Long-hover details of a hover target, or null when it has none; <c>&lt;id&gt;.detail</c>.</summary>
    public static string? Detail(string id) => Table.TryGetValue(id + ".detail", out var t) ? t : null;
}

/// <summary>Sample texts for the M1 screens, taken from the canvas look (made up; to be replaced by real ones).</summary>
internal static class MockStrings
{
    public static void Register()
    {
        Status("slowed", "Slowed", "Slowed: speed is halved. Save ends.", "Rounds down. Slowed and Immobilized together give speed 0.");
        Status("immobilized", "Immobilized", "Immobilized: cannot move on its own. Save ends.", null);
        Status("dazed", "Dazed", "Dazed: move or attack, not both. Save ends.", null);
        Status("weakened", "Weakened", "Weakened: hits do half damage. Save ends.", "Ongoing damage and healing are not affected.");
        Status("stunned", "Stunned", "Stunned: loses its whole turn. Save ends.", "It cannot take a reaction either.");
        Status("blinded", "Blinded", "Blinded: attacks have a penalty. Save ends.", null);
        Status("dominated", "Dominated", "Dominated: acts for the other side. Save ends.", null);
        Status("marked", "Marked", "Marked: takes a penalty on attacks against others.", "Until the end of the marker's next turn.");
        Tip("turn.move", "Move: up to your speed, 7 squares.", "Moves go in 8 directions. A diagonal costs 1 but cannot cut a wall corner. Rubble costs 2 per tile. Allies can be passed, enemies block the way.");
        Tip("turn.standard", "Standard: one action, an attack or a surge.", "Using a surge costs the standard action. You may do it once per fight.");
        Tip("turn.minor", "Minor: only a power with the Minor action rune can use it.", "A minor action comes in addition to your standard action and does not use your move.");
        Tip("turn.reaction", "Reaction: one per round.", "It covers every reaction power you have. It can happen on anyone's turn, and resets at the start of your turn.");
        Tip("turn.movebutton", "Move: pick a square to walk to.", "Squares in gold are a dash: the standard action buys a whole move again, so you cannot attack or use a surge after it. Once per turn.");
        Tip("turn.surge", "Use a surge: heal 25% of max HP as your standard action.", "Once per hero per fight. A hero who is down cannot do it. The surge comes out of the shared pool.");
        Tip("turn.surge.used", "Isolde already used her surge this fight.", "Each hero may use one surge per fight.");
        Tip("turn.end", "End turn.", null);
        Tip("power.1", "Power 1.", null); Tip("power.2", "Power 2.", null); Tip("power.3", "Power 3, selected.", null); Tip("power.4", "Power 4, used this fight.", null);
        Tip("reaction.once", "Orm has not used his reaction this round.", "Any reaction power counts: using one now means no other reaction until his next turn.");
        Tip("initiative", "Turn order for this round. Dim with a check: already acted. Orange ring: acting now.", "Heroes and creatures are mixed in one order set by initiative. A boss appears twice because it acts twice.");
        Tip("key.pillar", "Pillar: blocks movement and sight, one square.", null); Tip("key.entrance", "Entrance: where the party came in.", null); Tip("key.wall", "Wall: blocks movement and sight.", null); Tip("key.door", "Door: where the party enters.", null);
        Tip("key.rubble", "Rubble: costs 2 to cross.", null); Tip("key.reach", "Reach: squares you can walk to.", null);
        Tip("key.area", "Area: squares an attack covers.", null); Tip("key.hatched", "Hatched: no line of sight, or an enemy aura.", null);
        Tip("log.1", "Cinder Brute attacks Brann: d20 11 + 7 against Reflex 15, hit.", "15 damage.");
        Tip("log.2", "Orm attacks the Cinder Brute: d20 14 + 6 against Reflex 16, hit.", "13 damage.");
        Tip("log.3", "Kess attacks the Cinder Acolyte: d20 4 + 6 against Reflex 14, miss.", null);
        Tip("log.4", "Brann uses Provoke.", "Enemies in range have -2 on attacks against anyone but Brann.");
        Tip("log.5", "Cinder Acolyte → Isolde · vs Reflex\nHit for 11 and Dazed. Isolde is at 41 / 55.", "Attack   d20 12 + 14 = 26 vs Reflex 21, hit\nDamage   11 fire = 11\nThen   Dazed, save ends");
        Tip("log.6", "Isolde saves against Dazed: d20 13, saved.", "Dazed ends.");
        UiStrings.Set("room.start.name", "Stairs up"); UiStrings.Set("room.easy.name", "Guard post"); UiStrings.Set("room.normal.name", "Barracks");
        UiStrings.Set("room.hard.name", "Elite lair"); UiStrings.Set("room.boss.name", "Boss room"); UiStrings.Set("room.hall.name", "Hall");
        Tip("dungeon.surges", "Surges heal 25% of a hero's max HP and get a downed hero back up.", "The pool is shared by the party: 5 per hero on a 10-room level. It is the clock of the level: when it runs low, head for the boss or go home.");
        Tip("dungeon.bossdoor", "The boss door opens after 6 cleared rooms.", "Clear rooms in any order. Rooms you skip do not count.");
        Tip("dungeon.spend", "Spend surges: heal the party between fights.", "The lowest HP goes first unless you pick. A surge heals 25% of max HP and revives a downed hero.");
        Tip("dungeon.leave", "Leave the level and keep half the loot.", "Essence is kept too. The level counts as not cleared.");
        UiStrings.Set("wounds.tip", "2 Wounds: max HP is lower until cured.");
        UiStrings.Set("wounds.detail", "Each Wound takes 10% of base HP off the maximum. Cure them at the temple, or in town for a fee. A hero holds at most 3.");
    }

    private static void Tip(string id, string tip, string? detail)
    {
        UiStrings.Set(id + ".tip", tip);
        if (detail is not null) UiStrings.Set(id + ".detail", detail);
    }

    private static void Status(string id, string name, string tip, string? detail)
    {
        UiStrings.Set($"status.{id}.name", name);
        UiStrings.Set($"status.{id}.tip", tip);
        if (detail is not null) UiStrings.Set($"status.{id}.detail", detail);
    }
}
