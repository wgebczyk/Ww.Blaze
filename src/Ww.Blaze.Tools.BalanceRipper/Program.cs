using System.Diagnostics;
using Ww.Blaze.Tools.BalanceRipper.Analysis;
using Ww.Blaze.Content;
using Ww.Blaze.Rules;

const string Usage = """
    Ww.Blaze.Tools.BalanceRipper - encounter balance checker

    Plays every matchup of 2 heroes vs 1, 2 or 3 opponents (all combinations, each creature type at most once per battle)
    on a square field (--map, --mapsize) with a greedy bot, many times, and reports win rates.

    Options:
      --data <dir>      creature json folder (default: auto-detected docs/set-basic)
      --runs <n>        fights per matchup (default 1000)
      --seed <n>        RNG seed, results are reproducible for a given seed (default 12345)
      --threads <n>     max parallelism (default: all cores)
      --csv <file>      also write every matchup to a CSV file
      --heroes <a,b>    fixed hero ids (e.g. elfSorcerer,humanMercenary): instead of the full report, print
                        histograms of the heroes' HP left vs every group of 1, 2 and 3 other creatures
      --dungeon         dungeon-run mode (generated heroes and rooms, no json needed): the party plays a level of rooms
                        plus a boss with HP and healing surges carried over; sweeps "how many rooms to clear before the boss"
        --level <n>     hero and monster level (default 10)
        --party <list>  classes, e.g. fighter,mage,rogue,fighter (default fighter,mage,rogue,fighter); optional race and aura side: fighter:dwarf:enemy
                        (races: human, sylvaren, elf, gnome, dwarf, drakin)
        --dist <d>      balanced | stackedprimary | stackedpair (default balanced)
        --mix <m>       monsters: all (default) | ac (attacks against AC only) | save (Close/Area against Reflex, Fortitude, Will) | fort | will | areafort | areareflex | areawill (one save only; area* = the same ranged Area burst against that defense)
        --nogate        experiment: allow armor and weapon tiers above the one typical for the hero's level (rule: gated)
        --reqshift <n> experiment: add n to every armor and weapon attribute requirement (rules value 0)
        --rooms <n>   rooms before the boss (default 10)
        --door <n>      rooms to clear before the boss door opens (default 6)
        --free <n>      free surges per fight, party-wide (default 1)
        --pool <x>      pool surges per hero per level (default 5)
        --surge <x>     part of max HP a surge heals (default 0.25)
        --boss <x>      boss encounter budget, x party cost; minions are added only when the budget exceeds the boss (default 0: the boss comes alone)
        --roomscale <x> multiplies the monsters per room (default 1)
        --nowounds      switch the Wound rule off (a downed hero is just revived by a surge)
        --wound <x>     max HP lost per Wound, part of base HP (default 0.10); cap is 3
        --hardcap       a hero downed at 3 Wounds is out for the level until cured (default: a further down adds nothing)
        --cure <x>     price to cure one Wound, x level-typical creature cost (default 0.5)
      --prologue        levels 1 to 5 as authored: the party grows from 1 hero to 4 (heroes join in --party order), minions, lighter boss, no Wounds, retry after a wipe;
                        prints first-try completion and expected attempts per level (dungeon-runs.md 10; --runs default 1000)
      --noengage        switch engagement off (the rule before 2026-11-22: a creature next to an enemy walks its whole speed)
      --noscreen        an enemy on the line no longer blocks a single-target or Area attack (the rule before 2026-11-22: walls only); --screen is the default
      --engage <m>      engagement (decided 2026-11-22: all, both sides, stop on entry; flags below change it): a creature next to an enemy that holds it can only shift 1 square, not walk: none | all (the rule) | melee (basic attack is melee) | class list, e.g. duelist,marshal; monsters are held by heroes only unless --engageheroes
      --engageheroes    monsters hold heroes too (the default); --heroesfree: only heroes hold monsters
      --speedshift <n>  added to every creature's speed (default 0; roadmap step 10)
      --diagonalextra <n> a diagonal step costs n more than a straight one (default 1; roadmap step 10)
      --diagonalevery <n> only every n-th diagonal step of a turn pays it (default 2; 1 = every diagonal)
      --rangescale <x>  multiplier on Ranged range and Area placing distance (default 1; roadmap step 10)
      --engagepenalty <n> (default 4) experiment: a Ranged or Area attack made next to an enemy that holds rolls n lower (with --engage none: any adjacent enemy)
      --crit <n>        (default 2) damage multiplier of a natural 20 on the hit's damage; 1 = no effect (the earlier rule)
      --flank <n>       (default 2) attack bonus of a Melee attack next to its target with an ally on the opposite side of it; 0 = none
      --engagestop      (the default) walking onto a square next to a holding enemy ends the move (rooms map)
      --onereaction     a creature has one reaction per round in all (decided 2026-11-20, the default); --perpowerreaction gives every reaction power its own limit (the earlier rule)
      --wind <m>        heroes may spend a pool surge during a fight (decided 2026-11-20: standard, the default): off (the earlier rule) | minor (a minor action) | standard (costs the turn); --windat <x> HP fraction (default 0.35), --windrevive also revives a downed adjacent ally
      --hpmode <m>      frail and sturdy HP: flat (the rule before 2026-11-20) | pct (--hppct, default 0.15; the rule, default) | floor (frail not below --hpfloor HP, default 10) | hybrid (flat to level 10, a percentage after)
      --wprofile <list> experiment: weapon type per class, class=damage:accuracy[:noshield] (e.g. berserker=2:-1:noshield,assassin=-2:1); rules value: none
      --defrunes        measure candidate defense runes for armor pieces (AC, saves, Resist) in hit-damage points; --only 5,10,20 picks the levels (powers-and-runes.md 2.1)
      --finalboss       the boss is the final boss of a dungeon: HP x --finalhp (default: 1.8 up to level 19, 1.3 from level 20), a second area attack, immune to Stunned and Dominated, reward 5 x
      --plevel <spec>   with --prologue: override one level, level=rooms:minionHp:dmg:bossHp:actions:offset:budget:surge[:partySize] (repeatable)
      --campaign        like --dungeon, but the party plays --levels levels in a row (default 12; --runs = campaigns per row)
                        with Wounds carried over, comparing town-visit rules (--cure sets the price)
      --map <m>         battle field: rooms (default: random layouts with walls, rubble and line of sight, 32 per size) | empty (the earlier
                        empty grid: no obstacles, no line of sight, creatures do not block movement)
      --massrenewal <b,s> experiment: the Cleric's Mass Renewal with burst radius b (rule 4) and heal scale s (rule 2, twice the heal amount)
      --healmult <x>    experiment: power heals are x times the heal amount (default 1)
      --resistmult <x>  experiment: power wards give x times the resist (default 1)
      --diag <class>    count what the heroes of one class do (attacks, hits, damage, heals, reactions) per fight; prints after the run
      --smartheals      experiment: the bot holds an encounter heal until it would restore a full heal's worth (or until round 5)
      --visitfee <x>    campaign: every town visit costs x the level-typical creature cost on top of the cure price (default 1.5)
      --bosshp <x>      boss HP = champion HP x this (default 1.0)
      --bossactions <n> attacks per turn of the boss; the extra ones do not move (default 2)
      --bosssave        the boss also rolls its saves against statuses at the start of its turn (default on; the boss is also immune to Dominated and a Stun costs it one action)
      --nobosssave      switch that off (no start-of-turn save, Dominated works)
      --oldboss         the boss of before 2026-11-18: HP x2, one action, no resistances
      --bossoffset <n>  the level boss is a champion n levels above the party (default: +3 up to level 19, +6 from level 20; not capped at 30)
      --monsterhp <x>   room monsters (and boss minions) have x of the typical HP and cost (default 1; minions for small parties)
      --bosspartydamage the boss keeps the stats of its higher level but hits for the damage tier and ongoing value of the party level (default on)
      --nobosspartydamage the boss hits for the damage tier of its own level
      --bossburst       the boss's Close burst with ongoing damage is at-will, not once per fight
      --powerties       experiment: a class power wins a tie with the basic attack (default: the basic attack, first in the list, wins)
      --attackcap <n>   experiment: attack bonus from other creatures (aura bonuses such as Rally plus ally buffs) capped at +n in total
      --aurarunemode <m> with --aurarune: once (default, the rule: applied once per enemy per fight, save ends) | while (the earlier experiment: lasts while the enemy is in range, no save)
      --density <x>     rooms map: multiplies the pillars, wall segments and rubble patches (default 1 = the earlier sparse layouts; 2 to 3 = dense)
      --mapsize <n>     side of the square field in squares (default 16)
      --showmap <i>     print layout i (0-31) of the rooms pool for the current --mapsize and exit (# wall, r rubble)
      --formation <w>   bot formation weight: heroes keep within their ally auras (score per square outside, default 3; 0 = ignore auras)
      --races           value every race and aura option for one hero of --party (each class in turn) against the plain party,
                        on the probe ladder (--runs default 400): speed, aura and total change in win rate and HP lost
      --classes         value every class (duelist, berserker, marshal, assassin, scout, bard, wizard, sorcerer, cleric) against the generic
                        archetype party (--party, default fighter,mage,rogue,fighter), one slot at a time, on the probe ladder (--runs default 400)
      --nobuffs         powers give their side no buffs, heals or ally attacks: the baseline for measuring them
      --stackbuffs      experiment: bonuses of the same kind from different sources add up (default: the highest counts)
      --nostatuses      powers apply no statuses (slowed, immobilized, dazed, weakened, stunned, blinded, marked): the baseline for measuring them
      --onceperturn     experiment: conditional damage passives (+5/+10 on a condition) apply once per turn, to the first hit only
      --gate            experiment: Kindling, Exploit Snare and Exploit Weakness do not count a condition made by the hero's own at-will attack
      --opening <m>     experiment: Marshal's Exploit Opening, flat (default, +5 at every level) | step (+5, +10 from level 9, the original) | bloodied | bloodiedflat | none
      --combobot        experiment: the bot values an attack that creates the condition of its own passive (Exploit Snare, Kindling) for the bonus it earns later
      --inspire <m>     experiment: Marshal's Inspire Greatness, default | flat (+5 at every level) | fight (once per fight) | flatfight
      --nopassives      class passives are not built into heroes (the baseline for measuring them)
      --runes           measure the shape runes the sim can model (Ongoing, Heal, Multi-attack) against the plain power: every hero of --party
                        carries the test power, plain versus socketed, on the probe ladder (--runs default 1500; --only ongoing,heal,multi,status,movement or a rune name; --runeusage atwill|encounter|both; --runeone (only the first hero carries the test power); --runeprices old|new; --stunmode / --warpmode aswritten|rune|plain re-price Silent Kill / Reality Warp (Reality Warp default: rune); --statusvalue stunned=30 makes the bot value a status at that many damage)
      --dungeonclasses  like --classes, but in whole dungeon levels (HP, surges and Wounds carried over, same dungeons for every party): change in completed levels,
                        Wounds, surge pool spent and net reward when a class replaces one hero of --party (--runs default 600; --only; --rooms, --door and the surge options apply)
      --ablate <v>      experiment on the Sorcerer's powers: none | boltplain | boltac | noongoing | onlybolt (class-balance-review.md 8.9)
      --parties         play every party of --size different classes (default 4: 126 parties) and rank them; also shows what each class adds
                        and how the buff stacking rule (--stackbuffs) changes parties with several buffers (--runs default 300)
        --size <n>      party size for --parties (default 4)
      --only <list>     with --races or --classes: only these races or race:side (e.g. human,sylvaren:enemy)
      --auraval <list>  experiment: aura value overrides, name=value (e.g. thornbark=3,rally=1,befuddlinghaze=1; name without spaces;
                        a value replaces the aura's number at every level; tuned values: see rules.AuraValues)
      --auraradius <n>  experiment: added to every aura radius (usual 2/3/4/5 by level band)
      --aurarune <s>    experiment: a status rune (slowed, immobilized, dazed, weakened, stunned, blinded) in every enemy aura: enemies in range have it while in range;
                        combine with --auraval to cut the aura's own number and price the rune (races.md 4)
      --noauras        race auras have no effect (heroes keep race speed): the baseline for comparing auras
      --probe           like --dungeon, but only a calibration ladder: the party vs 1..6 monsters and the boss room, single fights
      -h, --help        this text
    """;

string? dataDir = null, csv = null, heroes = null;
int runs = 1000, seed = 12345;
bool runsSet = false, prologue = false, dungeon = false, probe = false, races = false, classes = false, parties = false, runesMode = false, dungeonClasses = false;
int partySize = 4;
string[]? only = null;
int? threads = null;
int level = 10, rooms = 10, door = 6, free = 1;
double pool = 5.0, surge = 0.25, bossBudget = 0.0, roomScale = 1.0, woundPenalty = 0.10, woundCure = 0.5;
bool noWounds = false, campaign = false, hardCap = false;
int levels = 12;
string party = "fighter,mage,rogue,fighter", dist = "balanced", mix = "all";
double visitFee = 1.5, bossHp = 1.0, monsterHp = 1.0;
int bossOffset = -1;   // -1: the rule (Baseline.BossLevelOffset: +3 up to level 19, +6 from level 20)
var plevels = new List<string>();
var rules = new RulesConfig();
bool finalBoss = false, defRunes = false;
double finalHp = -1;
int bossActions = 2;
bool bossPartyDamage = true, bossSave = true, bossImmune = true, bossBurst = false;

try
{
    for (int i = 0; i < args.Length; i++)
    {
        string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Missing value for {args[i]}");
        switch (args[i])
        {
            case "--data": dataDir = Next(); break;
            case "--runs": runs = int.Parse(Next()); runsSet = true; break;
            case "--map":
                rules.Obstacles = Next().ToLowerInvariant() switch
                {
                    "rooms" => true,
                    "empty" => false,
                    var m => throw new ArgumentException($"--map expects rooms or empty, got '{m}'.")
                };
                break;
            case "--massrenewal":
            {
                var mr = Next().Split(',');
                rules.MassRenewalBurst = int.Parse(mr[0]);
                if (mr.Length > 1) rules.MassRenewalScale = double.Parse(mr[1], System.Globalization.CultureInfo.InvariantCulture);
                break;
            }
            case "--healmult": rules.HealMultiplier = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--resistmult": rules.ResistMultiplier = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--diag": Diagnostics.Class = Next().ToLowerInvariant(); break;
            case "--smartheals": rules.SmartHeals = true; break;
            case "--visitfee": visitFee = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--bosshp": bossHp = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--bossactions": bossActions = int.Parse(Next()); break;
            case "--bosssave": bossSave = true; break;
            case "--nobosssave": bossSave = false; bossImmune = false; break;
            case "--oldboss": bossHp = 2.0; bossActions = 1; bossBudget = 0.5; bossOffset = 3; bossPartyDamage = false; bossSave = false; bossImmune = false; break;
            case "--bossoffset": bossOffset = int.Parse(Next()); break;
            case "--monsterhp": monsterHp = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--bosspartydamage": bossPartyDamage = true; break;
            case "--nobosspartydamage": bossPartyDamage = false; break;
            case "--bossburst": bossBurst = true; break;
            case "--powerties": rules.PreferPowers = true; break;
            case "--attackcap": rules.AttackCap = int.Parse(Next()); break;
            case "--aurarunemode":
                rules.EnemyRuneOnce = Next().ToLowerInvariant() switch
                {
                    "once" => true,
                    "while" => false,
                    var m => throw new ArgumentException($"--aurarunemode expects while or once, got '{m}'.")
                };
                break;
            case "--density": rules.MapDensity = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--mapsize":
                rules.MapSize = int.Parse(Next());
                if (rules.MapSize is < 8 or > 32) throw new ArgumentException("--mapsize must be 8 to 32.");
                break;
            case "--showmap":
            {
                int layout = int.Parse(Next());
                var map = BattleMap.Pool(rules.MapSize)[layout];
                for (int y = 0; y < map.Size; y++)
                    Console.WriteLine(string.Concat(Enumerable.Range(0, map.Size).Select(x => map.TileAt(x, y) switch { Tile.Wall => '#', Tile.Rubble => 'r', _ => '.' })));
                return 0;
            }
            case "--formation": rules.FormationWeight = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--auraval":
                foreach (var kv in Next().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = kv.Split('=');
                    if (parts.Length != 2) throw new ArgumentException($"--auraval expects name=value pairs, got '{kv}'.");
                    rules.AuraValues[AuraEngine.Key(parts[0])] = int.Parse(parts[1]);
                }
                break;
            case "--auraradius": rules.AuraRadiusBonus = int.Parse(Next()); break;
            case "--aurarune":
                rules.EnemyRune = Enum.Parse<Status>(Next(), ignoreCase: true);
                if (rules.EnemyRune is Status.Marked or Status.Dominated) throw new ArgumentException("--aurarune: Marked and Dominated need a source and cannot sit in an aura.");
                break;
            case "--only": only = Next().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); break;
            case "--races": dungeon = true; races = true; break;
            case "--classes": dungeon = true; classes = true; break;
            case "--parties": dungeon = true; parties = true; break;
            case "--runes": dungeon = true; runesMode = true; break;
            case "--dungeonclasses": dungeon = true; dungeonClasses = true; break;
            case "--runeprices": RuneReport.OldPrices = Next().ToLowerInvariant() == "old"; break;
            case "--runegrid": RuneReport.SetGrid(Next().Split(',').Select(int.Parse).ToArray()); break;
            case "--statusvalue":
                foreach (var kv in Next().Split(','))
                {
                    var parts = kv.Split('=');
                    rules.StatusOverrides[Enum.Parse<Status>(parts[0], ignoreCase: true)] = double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                }
                break;
            case "--stunmode": rules.Stun = Enum.Parse<StunMode>(Next(), ignoreCase: true); break;
            case "--warpmode": rules.Warp = Enum.Parse<StunMode>(Next(), ignoreCase: true); break;
            case "--ablate": rules.Ablate = Next().ToLowerInvariant(); break;
            case "--runeone": RuneReport.OnlyFirst = true; break;
            case "--runeusage": RuneReport.Usage = Next().ToLowerInvariant(); break;
            case "--size": partySize = int.Parse(Next()); break;
            case "--nobuffs": rules.AllyEffectsEnabled = false; break;
            case "--stackbuffs": rules.StackBuffs = true; break;
            case "--nostatuses": rules.StatusesEnabled = false; break;
            case "--onceperturn": rules.OncePerTurn = true; break;
            case "--gate": rules.Gate = true; break;
            case "--opening": rules.Opening = Enum.Parse<OpeningMode>(Next(), ignoreCase: true); break;
            case "--combobot": rules.ComboBot = true; break;
            case "--inspire": rules.Inspire = Enum.Parse<InspireMode>(Next(), ignoreCase: true); break;
            case "--nopassives": rules.PassivesEnabled = false; break;
            case "--noauras": rules.AurasEnabled = false; break;
            case "--dungeon": dungeon = true; break;
            case "--noengage": rules.Engage = "none"; break;
            case "--engage": rules.Engage = Next().ToLowerInvariant(); break;
            case "--engageheroes": rules.EngageHeroes = true; break;
            case "--noscreen": rules.EnemiesScreen = false; break;
            case "--screen": rules.EnemiesScreen = true; break;
            case "--engagestop": rules.EngageStop = true; break;
            case "--nostop": rules.EngageStop = false; break;
            case "--heroesfree": rules.EngageHeroes = false; break;
            case "--engagepenalty": rules.EngagePenalty = int.Parse(Next()); break;
            case "--crit": rules.CritMultiplier = int.Parse(Next()); break;
            case "--flank": rules.FlankBonus = int.Parse(Next()); break;
            case "--speedshift": rules.SpeedShift = int.Parse(Next()); break;
            case "--diagonalextra": rules.DiagonalExtra = int.Parse(Next()); break;
            case "--diagonalevery": rules.DiagonalEvery = int.Parse(Next()); break;
            case "--rangescale": rules.RangeScale = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--onereaction": rules.OneReactionPerRound = true; break;
            case "--perpowerreaction": rules.OneReactionPerRound = false; break;
            case "--wind": rules.WindMode = Next().ToLowerInvariant(); break;
            case "--windat": rules.WindThreshold = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--windreviverange": rules.WindReviveRange = int.Parse(Next()); rules.WindRevive = true; break;
            case "--windrevive": rules.WindRevive = true; break;
            case "--hpmode": rules.HpMode = Next().ToLowerInvariant(); break;
            case "--hppct": rules.HpPercent = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--hpfloor": rules.HpFloor = int.Parse(Next()); break;
            case "--wprofile":
                foreach (var kv in Next().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = kv.Split('=');   // class=damage:accuracy[:noshield]
                    var v = parts[1].Split(':');
                    rules.WeaponProfiles[parts[0]] = (int.Parse(v[0]), int.Parse(v[1]), !(v.Length > 2 && v[2] == "noshield"));
                }
                break;
            case "--defrunes": dungeon = true; defRunes = true; break;
            case "--finalboss": finalBoss = true; break;
            case "--finalhp": finalHp = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--plevel": plevels.Add(Next()); break;
            case "--prologue": dungeon = true; prologue = true; break;
            case "--campaign": dungeon = true; campaign = true; break;
            case "--levels": levels = int.Parse(Next()); break;
            case "--probe":dungeon = true; probe = true; break;
            case "--level": level = int.Parse(Next()); break;
            case "--party": party = Next(); break;
            case "--dist": dist = Next(); break;
            case "--rooms": rooms = int.Parse(Next()); break;
            case "--door": door = int.Parse(Next()); break;
            case "--free": free = int.Parse(Next()); break;
            case "--pool": pool = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--nowounds": noWounds = true; break;
            case "--hardcap": hardCap = true; break;
            case "--mix": mix = Next(); break;
            case "--nogate": rules.LevelGateGear = false; break;
            case "--reqshift":rules.GearRequirementShift = int.Parse(Next()); break;
            case "--wound": woundPenalty = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--cure": woundCure = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--boss":bossBudget = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--roomscale": roomScale = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--surge":surge = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--seed": seed = int.Parse(Next()); break;
            case "--threads": threads = int.Parse(Next()); break;
            case "--csv": csv = Next(); break;
            case "--heroes": heroes = Next(); break;
            case "-h" or "--help": Console.WriteLine(Usage); return 0;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }
    if (runs < 1) throw new ArgumentException("--runs must be >= 1");
}
catch (Exception ex) when (ex is ArgumentException or FormatException)
{
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine(Usage);
    return 2;
}

if (dungeon)
{
    try
    {
        if (!runsSet) runs = 300; // a run is a whole level, much heavier than one fight
        var distribution = Enum.Parse<Distribution>(dist, ignoreCase: true);
        var builds = DungeonFactory.Party(rules, level, party.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), distribution);
        var cfg = new DungeonConfig(level, rooms, Math.Min(door, rooms), surge, free, pool, BossBudgetFactor: bossBudget, RoomScale: roomScale,
            WoundsEnabled: !noWounds, WoundPenalty: woundPenalty, WoundCureFactor: woundCure, OutAtCap: hardCap, Mix: mix,
            VisitFeeFactor: visitFee, BossHpFactor: bossHp, BossActions: bossActions, BossSaveAtStart: bossSave, BossImmuneDominated: bossImmune, BossBurstAtWill: bossBurst, BossLevelOffset: bossOffset, BossPartyDamage: bossPartyDamage, MonsterHpFactor: monsterHp, FinalBoss: finalBoss, FinalBossHpFactor: finalHp) { Rules = rules };
        if (defRunes)
        {
            if (!runsSet) runs = 1500;
            DefenseRuneReport.Run(cfg, party.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), only is null ? [5, 10, 20, 25] : only.Select(int.Parse).ToArray(), runs, seed, threads, Console.Out);
            return 0;
        }
        if (prologue)
        {
            if (!runsSet) runs = 1000;
            PrologueReport.Run(cfg, party.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), PrologueReport.Override(PrologueReport.Default, plevels), distribution, runs, seed, threads, Console.Out);
            return 0;
        }
        if (campaign)
        {
            DungeonReport.RunCampaign(cfg, builds, levels, runsSet ? runs : 200, seed, threads, Console.Out);
            return 0;
        }
        if (races)
        {
            if (!runsSet) runs = 400;
            RaceReport.Run(cfg, party.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), distribution, runs, seed, threads, Console.Out, only);
            return 0;
        }
        if (dungeonClasses)
        {
            if (!runsSet) runs = 600;
            DungeonClassReport.Run(cfg, party.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), distribution, runs, seed, threads, Console.Out, only);
            return 0;
        }
        if (runesMode)
        {
            if (!runsSet) runs = 1500;
            RuneReport.Run(cfg, party.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), runs, seed, threads, Console.Out, only);
            return 0;
        }
        if (parties)
        {
            if (!runsSet) runs = 300;
            PartyReport.Run(cfg, partySize, distribution, runs, seed, threads, Console.Out);
            return 0;
        }
        if (classes)
        {
            if (!runsSet) runs = 400;
            ClassReport.Run(cfg, party.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), distribution, runs, seed, threads, Console.Out, only);
            Diagnostics.Print(Console.Out);
            return 0;
        }
        if (probe)
        {
            DungeonReport.Probe(cfg, builds, runs, seed, maxMonsters: 6, threads, Console.Out);
            return 0;
        }
        var sw0 = Stopwatch.StartNew();
        DungeonReport.Run(cfg, builds, DungeonReport.DefaultPolicies(cfg), runs, seed, threads, Console.Out);
        Console.WriteLine($"Done in {sw0.Elapsed.TotalSeconds:F1}s");
        return 0;
    }
    catch (Exception ex) when (ex is ArgumentException or FormatException)
    {
        Console.Error.WriteLine(ex.Message);
        return 2;
    }
}

dataDir ??= FindDataDir();
if (dataDir is null || !Directory.Exists(dataDir))
{
    Console.Error.WriteLine("Could not find docs/set-basic; pass --data <dir>.");
    return 2;
}

var creatures = CreatureLoader.LoadDirectory(dataDir);
Console.WriteLine($"Loaded {creatures.Count} creatures from {dataDir}");
Console.WriteLine(string.Join(", ", creatures.Select(c => $"{c.Name} (cost {c.Cost})")));

if (heroes is not null)
{
    try { HpHistogram.Run(rules, creatures, heroes.Split(',', StringSplitOptions.TrimEntries), runs, seed, threads, Console.Out); }
    catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }
    return 0;
}

int matchupCount =MatchupRunner.BuildMatchups(creatures.Count).Count;
Console.WriteLine($"{matchupCount} matchups x {runs} runs = {(long)matchupCount * runs:N0} fights on {threads ?? Environment.ProcessorCount} threads, seed {seed}");

var sw = Stopwatch.StartNew();
var results = MatchupRunner.RunAll(rules, creatures, runs, seed, threads);
sw.Stop();
Console.WriteLine($"Done in {sw.Elapsed.TotalSeconds:F1}s");

Report.Print(creatures, results, runs, Console.Out);
if (csv is not null)
{
    Report.WriteCsv(creatures, results, csv);
    Console.WriteLine($"\nWrote {csv}");
}
return 0;

static string? FindDataDir()
{
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        for (var d = new DirectoryInfo(start); d is not null; d = d.Parent)
        {
            var candidate = Path.Combine(d.FullName, "docs", "set-basic");
            if (Directory.Exists(candidate)) return candidate;
        }
    return null;
}
