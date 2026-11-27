using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

public class RngTests
{
    [Test]
    public async Task Same_seed_gives_the_same_sequence_and_different_seeds_differ()
    {
        var a = new Rng(42); var b = new Rng(42); var c = new Rng(43);
        var sa = Enumerable.Range(0, 100).Select(_ => a.NextUInt64()).ToList();
        var sb = Enumerable.Range(0, 100).Select(_ => b.NextUInt64()).ToList();
        var sc = Enumerable.Range(0, 100).Select(_ => c.NextUInt64()).ToList();
        await Assert.That(sb).IsEquivalentTo(sa, CollectionOrdering.Matching);
        await Assert.That(sc).IsNotEqualTo(sa);
    }

    [Test]
    public async Task The_sequence_matches_an_independent_xoshiro256_reference()
    {
        // Saves store the state, and one seed must give the same fight on every platform and build, so the algorithm is pinned.
        var r = new Rng(12345);
        await Assert.That(Enumerable.Range(0, Reference.Length).Select(_ => r.NextUInt64()).ToArray()).IsEquivalentTo(Reference, CollectionOrdering.Matching);
    }

    private static readonly ulong[] Reference = ReferenceValues();
    private static ulong[] ReferenceValues()
    {
        // xoshiro256** reference computation, written independently of Rng (splitmix64 seeding, then the standard step)
        ulong x = 12345;
        ulong Sm() { ulong z = unchecked(x += 0x9E3779B97F4A7C15UL); z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); }
        ulong s0 = Sm(), s1 = Sm(), s2 = Sm(), s3 = Sm();
        ulong Rol(ulong v, int k) => (v << k) | (v >> (64 - k));
        var o = new ulong[4];
        for (int i = 0; i < 4; i++)
        {
            o[i] = Rol(s1 * 5, 7) * 9;
            ulong t = s1 << 17;
            s2 ^= s0; s3 ^= s1; s1 ^= s2; s0 ^= s3; s2 ^= t; s3 = Rol(s3, 45);
        }
        return o;
    }

    [Test]
    public async Task State_can_be_saved_and_restored_to_continue_the_same_sequence()
    {
        var a = new Rng(7);
        for (int i = 0; i < 37; i++) a.Next(20);
        var saved = a.State;
        var next = Enumerable.Range(0, 50).Select(_ => a.Next(20)).ToList();
        var b = Rng.FromState(saved);
        await Assert.That(Enumerable.Range(0, 50).Select(_ => b.Next(20)).ToList()).IsEquivalentTo(next, CollectionOrdering.Matching);
        Assert.Throws<ArgumentException>(() => Rng.FromState(new RngState(0, 0, 0, 0)));
    }

    [Test]
    public async Task Ranges_hold_and_are_roughly_uniform()
    {
        var r = new Rng(1);
        var counts = new int[20];
        for (int i = 0; i < 200_000; i++) counts[r.Next(20)]++;
        foreach (var c in counts) await Assert.That(c).IsBetween(9_600,10_400);   // 10 000 expected, about 4 sigma
        for (int i = 0; i < 10_000; i++)
        {
            double d = r.NextDouble();
            await Assert.That(d).IsBetween(0.0,1.0 - double.Epsilon);
            await Assert.That(r.Next(-3, 4)).IsBetween(-3,3);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => r.Next(0));
    }
}

public class RulesConfigTests
{
    private static string Play(RulesConfig rules, int seed)
    {
        var party = DungeonFactory.Party(rules, 10, ["fighter", "mage", "rogue", "fighter"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = new[] { DungeonFactory.Monster(rules, 10, 0), DungeonFactory.Monster(rules, 10, 3) };
        var fight = new Encounter(party, foes, new Rng(seed), rules).Run();
        return $"{fight.Outcome} r{fight.Rounds} " + string.Join(",", fight.Combatants.Select(c => c.Hp));
    }

    [Test]
    public async Task Two_fights_with_one_seed_and_one_config_are_identical()
    {
        for (int seed = 0; seed < 20; seed++)
            await Assert.That(Play(new RulesConfig(), seed)).IsEqualTo(Play(new RulesConfig(), seed));
    }

    [Test]
    public async Task Configs_are_independent_so_sessions_in_one_process_do_not_leak()
    {
        var a = new RulesConfig();
        var b = a.With(c => { c.AurasEnabled = false; c.WindMode = "off"; c.StatusOverrides[Status.Stunned] = 9; c.AuraValues["rally"] = 1; });
        await Assert.That(a.AurasEnabled).IsTrue();
        await Assert.That(a.WindMode).IsEqualTo("standard");
        await Assert.That(a.StatusOverrides).IsEmpty();
        await Assert.That(a.AuraValues).IsEmpty();
        await Assert.That(b.AurasEnabled).IsFalse();
        await Assert.That(b.StatusOverrides[Status.Stunned]).IsEqualTo(9);
    }

    [Test]
    public async Task A_switch_changes_what_the_hero_builder_makes()
    {
        var with = GenericHero.AtLevel(10, new RulesConfig()).As(HeroClasses.All.First(c => c.Id == "wizard")).DefaultPowers().Build();
        var without = GenericHero.AtLevel(10, new RulesConfig { StatusesEnabled = false }).As(HeroClasses.All.First(c => c.Id == "wizard")).DefaultPowers().Build();
        int Statuses(HeroBuild h) => h.Definition.Attacks.Sum(a => a.Results.Count(r => r.Kind == ResultKind.Status));
        await Assert.That(Statuses(with) > 0).IsTrue();
        await Assert.That(Statuses(without)).IsEqualTo(0);
    }
}