using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>Shape of one dungeon level and its healing economy. Every number is tunable.</summary>
public sealed record DungeonConfig(
    int Level,
    int Rooms = 10,
    int BossDoorAfter = 6,            // the boss can be entered once this many rooms are cleared
    double SurgeFraction = 0.25,      // a surge heals this part of the hero's max HP (also revives a downed hero)
    int FreeSurgesPerFight = 1,       // party-wide, available after each fight, not banked
    double PoolSurgesPerHero = 5.0,   // per level, shared by the party, spent only between fights
    double BossRewardFactor = 3.0,    // boss reward = boss encounter cost x factor
    double BossBudgetFactor = 0.0,    // boss encounter cost = party size x level cost x factor (0.5 = boss + 1 minion at 4 heroes)
    double RoomScale = 1.0,           // multiplies the number of monsters per room
    bool WoundsEnabled = true,        // a hero dropped to 0 HP gains a Wound (once per fight)
    double WoundPenalty = 0.10,       // each Wound lowers max HP by this part of the base HP
    int WoundCap = 3,                 // a hero with this many Wounds who goes down again is out until cured
    double WoundCureFactor = 0.5,     // price to cure one Wound = factor x the level-typical creature cost (reference currency)
    bool OutAtCap = false,
    string Mix = "all",
    double VisitFeeFactor = 1.5,      // a town visit costs this x the level-typical creature cost, on top of the cure price (campaign); decided 2026-11-18: 1 to 2
    double BossHpFactor = 1.0,       // boss HP = champion HP x this (decided 2026-11-18; it was 2)
    int BossActions = 2,              // attacks per turn of the boss, the extra ones do not move (decided 2026-11-18; it was 1)
    bool BossSaveAtStart = true,      // the boss also rolls its saves against statuses at the start of its turn (decided 2026-11-18)
    bool BossImmuneDominated = true,  // the boss cannot be Dominated; a Stun costs it at most one action (decided 2026-11-18)
    bool BossBurstAtWill = false,
    int BossLevelOffset = -1,          // the level boss is a champion this many levels above the party (-1 = the rule, Baseline.BossLevelOffset)
    double MonsterHpFactor = 1.0,     // room monsters have this share of the typical HP (and cost): minions for a party of 1 to 3 in the prologue
    double BossRoomHpFactor = 1.0,
    bool BossPartyDamage = true,
    double MonsterDamageFactor = 1.0,
    bool FinalBoss = false,           // the boss of a dungeon's last level: more HP, a second area attack, immune to Stunned and Dominated (boss-and-town.md 2.5)
    double FinalBossHpFactor = -1,  // -1: the rule (Baseline.FinalBossHpFactor)
    double FinalBossRewardFactor = 5.0, // hit damage of room monsters and the boss (prologue: weaker attackers while the party is short)   // the boss hits for the party's own damage tier (and ongoing value), not the tier of its higher level   // extra factor on the boss HP on top of BossHpFactor (prologue, per level)    // the boss's Close burst with ongoing damage is at-will, not once per fight              // monster mix: all, ac, save (see DungeonFactory.Templates)           // true: a hero downed at the cap is out for the level; false (default): further downs add nothing
    double PayFactor = 1.0,            // the part of the loot and essence paid: less on a replay (M6.5)
    int[]? ExtraMinions = null,        // extra melee-only minions per fight room, by room number (prologue level 1: 1, 3, 3)
    double ExtraMinionHp = 0.2,        // their HP as a share of the typical monster's
    int ExtraMinionAttack = -3,        // their attack modifier change (fewer hits)
    string Recipe = "classic")         // how the level is built (see LevelRecipes): "classic", or a special level such as "cellar-prologue"
{
    /// <summary>The rules switches every fight of this run is played under (one object per session).</summary>
    public required RulesConfig Rules { get; init; }
}

/// <summary>What the party does between rooms.</summary>
/// <param name="ClearRooms">Rooms to clear before taking the boss door (at least <c>BossDoorAfter</c>).</param>
/// <param name="StopPoolFraction">Once the door is open, go to the boss when the surge pool falls to this fraction (0 = never).</param>
/// <param name="HealBelow">Spend pool surges on a hero below this HP fraction (before the boss: always).</param>
/// <param name="Reserve">Pool surges kept back for the boss fight.</param>
public sealed record DungeonPolicy(string Name, int ClearRooms, double StopPoolFraction = 0, double HealBelow = 0.75, int Reserve = 0);

public sealed record Room(IReadOnlyList<CreatureDefinition> Enemies)
{
    public int Cost => Enemies.Sum(e => e.Cost);
}

public sealed record DungeonLevel(IReadOnlyList<Room> Rooms, Room Boss);

public enum EndState { Completed, WipedInRoom, WipedAtBoss, Exhausted, Left }

public sealed class RunResult
{
    public EndState End { get; set; }
    public int RoomsCleared { get; set; }
    public decimal Reward { get; set; }          // everything defeated, even if the run failed later
    public bool BossReached { get; set; }
    public double HpFractionAtBoss { get; set; }
    public int AliveAtBoss { get; set; }
    public int PoolUsed { get; set; }
    public int WindUsed { get; set; }           // ... of which spent during fights (--wind)
    public int FreeUsed { get; set; }
    public int Downs { get; set; }              // times a hero dropped to 0 HP
    public int BossDowns { get; set; }          // ... of which in the boss fight
    public int WoundsGained { get; set; }
    public int BossWounds { get; set; }
    public int HeroesOut { get; set; }          // heroes that went down at the Wound cap
    public int[] Wounds { get; set; } = [];     // per hero at the end of the level
    public long HpLost { get; set; }
    public bool Completed => End == EndState.Completed;
}

public static class DungeonRun
{
    /// <summary>A hero's maximum HP with Wounds: each Wound takes the penalty off the base HP (at least 1).</summary>
    public static int MaxHp(DungeonConfig cfg, int baseHp, int wounds) =>
        cfg.WoundsEnabled ? Math.Max(1, (int)Math.Round(baseHp * (1 - cfg.WoundPenalty * wounds))) : baseHp;

    public static int PoolSize(DungeonConfig cfg, int partySize) => (int)Math.Round(cfg.PoolSurgesPerHero * partySize);

    public static decimal CureCost(DungeonConfig cfg, int wounds) => Money.Of(wounds * cfg.WoundCureFactor * Baseline.Cost(cfg.Level));

    public static RunResult Play(IReadOnlyList<CreatureDefinition> party, DungeonConfig cfg, DungeonLevel level,
        DungeonPolicy policy, Rng rng, int[]? startWounds = null)
    {
        int n = party.Count;
        var wounds = startWounds is null ? new int[n] : (int[])startWounds.Clone();
        var isOut = new bool[n];
        var maxHp = new int[n];
        var eff = new CreatureDefinition[n];   // the party with Wound penalties applied
        void Refresh(int i)
        {
            maxHp[i] = cfg.WoundsEnabled
                ? Math.Max(1, (int)Math.Round(party[i].HitPoints * (1 - cfg.WoundPenalty * wounds[i])))
                : party[i].HitPoints;
            eff[i] = party[i] with { HitPoints = maxHp[i] };
        }
        for (int i = 0; i < n; i++) Refresh(i);
        var hp = (int[])maxHp.Clone();

        int poolTotal = PoolSize(cfg, n), pool = poolTotal;
        int target = Math.Clamp(policy.ClearRooms, cfg.BossDoorAfter, level.Rooms.Count);
        var res = new RunResult { Wounds = wounds };

        RunResult Finish(EndState end) { res.End = end; res.HeroesOut = isOut.Count(o => o); return res; }

        for (int r = 0; r < level.Rooms.Count; r++)
        {
            if (hp.All(h => h == 0)) return Finish(EndState.Exhausted);

            bool won = Fight(eff, hp, wounds, isOut, level.Rooms[r].Enemies, rng, res, cfg, Refresh, boss: false, ref pool);
            if (!won) return Finish(EndState.WipedInRoom);
            int cleared = r + 1;
            res.RoomsCleared = cleared;
            res.Reward += Money.Of(level.Rooms[r].Cost);

            int free = cfg.FreeSurgesPerFight;
            Rest(maxHp, isOut, hp, cfg, ref free, ref pool, policy.HealBelow, policy.Reserve, res);

            bool doorOpen = cleared >= cfg.BossDoorAfter;
            bool stop = doorOpen && policy.StopPoolFraction > 0 && poolTotal > 0 && pool / (double)poolTotal <= policy.StopPoolFraction;
            if (cleared >= target || stop)
            {
                int none = 0;
                Rest(maxHp, isOut, hp, cfg, ref none, ref pool, healBelow: 1.01, reserve: 0, res); // last rest: all-in for the boss
                break;
            }
        }

        if (hp.All(h => h == 0)) return Finish(EndState.Exhausted);
        res.BossReached = true;
        res.AliveAtBoss = hp.Count(h => h > 0);
        res.HpFractionAtBoss = hp.Sum() / (double)maxHp.Sum();

        if (!Fight(eff, hp, wounds, isOut, level.Boss.Enemies, rng, res, cfg, Refresh, boss: true, ref pool))
            return Finish(EndState.WipedAtBoss);
        res.Reward += Money.Of(level.Boss.Cost * (cfg.FinalBoss ? cfg.FinalBossRewardFactor : cfg.BossRewardFactor));
        return Finish(EndState.Completed);
    }

    private static bool Fight(CreatureDefinition[] eff, int[] hp, int[] wounds, bool[] isOut, IReadOnlyList<CreatureDefinition> enemies,
        Rng rng, RunResult res, DungeonConfig cfg, Action<int> refresh, bool boss, ref int pool)
    {
        var budget = new SurgeBudget { Left = pool };
        var fight = new Encounter(eff, enemies, rng, cfg.Rules, hp) { Surges = budget }.Run();
        pool = budget.Left;
        res.PoolUsed += budget.Used;
        res.WindUsed += budget.Used;
        for (int i = 0; i < eff.Length; i++) // combatants are listed heroes first
        {
            int after = fight.Combatants[i].Hp;
            res.HpLost += hp[i] - after;
            if (hp[i] > 0 && (after == 0 || fight.Combatants[i].DownedInFight))
            {
                res.Downs++;
                if (boss) res.BossDowns++;
                if (cfg.WoundsEnabled)
                {
                    if (wounds[i] >= cfg.WoundCap) { if (cfg.OutAtCap) isOut[i] = true; }   // out until cured: no more revives this level
                    else
                    {
                        wounds[i]++;
                        res.WoundsGained++;
                        if (boss) res.BossWounds++;
                        refresh(i);                                    // lower max HP, applies from the next revive
                    }
                }
            }
            hp[i] = after;
        }
        return fight.Outcome == Outcome.HeroesWin;
    }

    /// <summary>Spend surges on the hero with the lowest HP fraction: free ones first, then the pool.</summary>
    private static void Rest(int[] maxHp, bool[] isOut, int[] hp, DungeonConfig cfg, ref int free, ref int pool,
        double healBelow, int reserve, RunResult res)
    {
        while (true)
        {
            int worst = -1;
            double worstFrac = double.MaxValue;
            for (int i = 0; i < hp.Length; i++)
            {
                if (isOut[i] || hp[i] >= maxHp[i]) continue;
                double frac = hp[i] / (double)maxHp[i];
                if (frac < worstFrac) { worst = i; worstFrac = frac; }
            }
            if (worst < 0) return;

            int max = maxHp[worst];
            int amount = Math.Max(1, (int)Math.Ceiling(cfg.SurgeFraction * max));
            if (free > 0)
            {
                if (max - hp[worst] < amount / 2.0) return; // would be mostly wasted
                free--; res.FreeUsed++;
            }
            else
            {
                if (pool <= reserve || worstFrac >= healBelow) return;
                pool--; res.PoolUsed++;
            }
            hp[worst] = Math.Min(max, hp[worst] + amount);
        }
    }
}
