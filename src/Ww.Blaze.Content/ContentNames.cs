namespace Ww.Blaze.Content;

/// <summary>Display names and flavour lines of the content ids, copied from docs/blaze/names.md (approved 2026-11-20). Ids never change; these may. The catalog (M2.7) is built from here.</summary>
public static class ContentNames
{
    public static readonly IReadOnlyDictionary<string, (string Name, string Flavour)> Dungeons = new Dictionary<string, (string, string)>
    {
        ["undercroft"] = ("The Undercroft", "Cellars and drains under a town that has forgotten them."),
        ["mossgrave"] = ("Mossgrave Barrows", "Peat, bells and the dead of an old king."),
        ["foundry"] = ("The Sunken Foundry", "Slag and steam; the forges never went out."),
        ["glasswood"] = ("The Glasswood Deeps", "A forest of glass and spores that grows downward."),
        ["veilspire"] = ("Veilspire", "A fallen order's keep, still keeping its vows."),
        ["emberheart"] = ("The Ember Heart", "Where the fire that the town lives by comes from."),
    };

    /// <summary>Monster names by <c>dungeon.role</c> id (the prologue has four roles).</summary>
    public static readonly IReadOnlyDictionary<string, string> Monsters = new Dictionary<string, string>
    {
        ["undercroft.brute"] = "Cellar Ghoul",
        ["mossgrave.brute"] = "Barrow Hulk",
        ["foundry.brute"] = "Slag Brute",
        ["glasswood.brute"] = "Briar Hulk",
        ["veilspire.brute"] = "Hollow Vanguard",
        ["emberheart.brute"] = "Magma Juggernaut",
        ["undercroft.archer"] = "Bone Slinger",
        ["mossgrave.archer"] = "Peat Archer",
        ["foundry.archer"] = "Bolt Thrower",
        ["glasswood.archer"] = "Thistle Archer",
        ["veilspire.archer"] = "Gravebow Warden",
        ["emberheart.archer"] = "Flare Archer",
        ["undercroft.spitter"] = "Mold Spitter",
        ["mossgrave.spitter"] = "Bog Spewer",
        ["foundry.spitter"] = "Scald Vent",
        ["glasswood.spitter"] = "Spore Spitter",
        ["veilspire.spitter"] = "Censer Bearer",
        ["emberheart.spitter"] = "Flame Maw",
        ["undercroft.caster"] = "Drain Witch",
        ["mossgrave.caster"] = "Barrow Whisperer",
        ["foundry.caster"] = "Slag Adept",
        ["glasswood.caster"] = "Gloam Weaver",
        ["veilspire.caster"] = "Veil Acolyte",
        ["emberheart.caster"] = "Ember Adept",
        ["mossgrave.fort-spitter"] = "Rot Belcher",
        ["foundry.fort-spitter"] = "Vitriol Crawler",
        ["glasswood.fort-spitter"] = "Sap Drooler",
        ["veilspire.fort-spitter"] = "Grave Fume",
        ["emberheart.fort-spitter"] = "Ash Belcher",
        ["mossgrave.will-caster"] = "Dirge Priest",
        ["foundry.will-caster"] = "Whisper Engine",
        ["glasswood.will-caster"] = "Mirror Hag",
        ["veilspire.will-caster"] = "Doom Cantor",
        ["emberheart.will-caster"] = "Dread Oracle",
        ["mossgrave.fort-caster"] = "Plague Weaver",
        ["foundry.fort-caster"] = "Furnace Priest",
        ["glasswood.fort-caster"] = "Blight Druid",
        ["veilspire.fort-caster"] = "Winter Herald",
        ["emberheart.fort-caster"] = "Pyre Warlock",
        ["mossgrave.reflex-caster"] = "Wisp Caller",
        ["foundry.reflex-caster"] = "Spark Tinker",
        ["glasswood.reflex-caster"] = "Lantern Sprite",
        ["veilspire.reflex-caster"] = "Shard Seer",
        ["emberheart.reflex-caster"] = "Spark Conjurer",
    };

    /// <summary>One flavour line per monster role, the same in every dungeon.</summary>
    public static readonly IReadOnlyDictionary<string, string> RoleFlavour = new Dictionary<string, string>
    {
        ["brute"] = "Hits hard, stands in front.",
        ["archer"] = "Shoots from the back.",
        ["spitter"] = "Spits a cone and leaves it burning.",
        ["caster"] = "Throws a burst at a group.",
        ["fort-spitter"] = "A cone that sickens.",
        ["will-caster"] = "A burst that clouds the mind.",
        ["fort-caster"] = "A burst that wears the body down.",
        ["reflex-caster"] = "A burst you must dodge.",
    };

    public static readonly IReadOnlyDictionary<string, (string Name, string Flavour)> Bosses = new Dictionary<string, (string, string)>
    {
        ["undercroft.boss-l01"] = ("Skitterfang", "Biggest rat in the drain, and it knows it."),
        ["undercroft.boss-l02"] = ("Wick, the Candle-Eater", "Hoards the light the town stopped buying."),
        ["undercroft.boss-l03"] = ("The Drowned Warden", "Still guarding a flooded door."),
        ["undercroft.boss-l04"] = ("Gravel Matron", "Grew from the rubble of the old wall."),
        ["undercroft.boss-l05"] = ("Hobb Underking", "Rules the cellars; the road to Cinderford goes through him."),
        ["mossgrave.boss-l06"] = ("Marrowjaw", "A hound that fed on the barrows."),
        ["mossgrave.boss-l07"] = ("Mother Sedge", "The bog's patient keeper."),
        ["mossgrave.boss-l08"] = ("The Bell-Ringer", "Every toll wakes another sleeper."),
        ["mossgrave.boss-l09"] = ("Cairn Shade", "What is left of the king's champion."),
        ["mossgrave.final"] = ("Hadrec, the Barrow King", "Buried with his crown, and his grudge."),
        ["foundry.boss-l11"] = ("Slagmaw", "A furnace that learned to hunger."),
        ["foundry.boss-l12"] = ("The Quenchmaster", "Cools everything it touches, forever."),
        ["foundry.boss-l13"] = ("Brass Cantor", "Sings the machines awake."),
        ["foundry.final"] = ("Orn Vael, the Last Foundryman", "Keeps one forge lit for a master who never came back."),
        ["glasswood.boss-l15"] = ("Thornmother", "Every root in the wood answers her."),
        ["glasswood.boss-l16"] = ("The Gloam Piper", "Plays, and the spores walk."),
        ["glasswood.boss-l17"] = ("Queen Spore", "A crown of mushrooms on a hollow head."),
        ["glasswood.boss-l18"] = ("The Antlered Lord", "Older than the glass."),
        ["glasswood.final"] = ("Maelith, Lady of the Glasswood", "Grows the wood downward, one lie at a time."),
        ["veilspire.boss-l20"] = ("Ser Vael the Hollow", "Still bound by a vow nobody remembers."),
        ["veilspire.boss-l21"] = ("The Bannerless Captain", "His standard burned; his orders did not."),
        ["veilspire.boss-l22"] = ("Dame Corvane", "Judges every intruder, always guilty."),
        ["veilspire.boss-l23"] = ("The Pale Chancellor", "Keeps the keep's last ledger."),
        ["veilspire.final"] = ("Aurelian, the Last Seneschal", "Opens the way to the Ember Heart, or does not."),
        ["emberheart.boss-l25"] = ("Cinderwing", "First of the fire's children."),
        ["emberheart.boss-l26"] = ("The Brand-Warden", "Marks those who pass; marks do not heal."),
        ["emberheart.boss-l27"] = ("The Twin-Voiced", "One body, two commands."),
        ["emberheart.boss-l28"] = ("Syth, Pyrelord", "Burns for the pleasure of it."),
        ["emberheart.boss-l29"] = ("The Kindled Knight", "A hero who stayed too close to the flame."),
        ["emberheart.final"] = ("Zhar-Molok, the Undying Blaze", "The last boss of the game."),
    };
}
