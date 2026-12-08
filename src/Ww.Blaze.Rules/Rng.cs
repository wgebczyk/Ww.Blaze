using System.Numerics;

namespace Ww.Blaze.Rules;

/// <summary>The saveable state of an <see cref="Rng"/> (four 64-bit words). Store it in a save; restore with <see cref="Rng.FromState"/>.</summary>
public readonly record struct RngState(ulong S0, ulong S1, ulong S2, ulong S3);

/// <summary>
/// The engine's random numbers: xoshiro256** seeded through splitmix64. Deterministic for a seed on every platform and runtime, and its whole state
/// can be read and restored, so a save can resume a fight with the same future rolls (architecture 6.3). Not thread safe: one fight (or session) owns one.
/// </summary>
public sealed class Rng
{
    private ulong _s0, _s1, _s2, _s3;

    public Rng(long seed)
    {
        ulong x = unchecked((ulong)seed);
        _s0 = SplitMix(ref x);
        _s1 = SplitMix(ref x);
        _s2 = SplitMix(ref x);
        _s3 = SplitMix(ref x);
    }

    private Rng(RngState s) { (_s0, _s1, _s2, _s3) = (s.S0, s.S1, s.S2, s.S3); }

    public static Rng FromState(RngState state)
    {
        if (state is { S0: 0, S1: 0, S2: 0, S3: 0 }) throw new ArgumentException("The all-zero state is not valid.", nameof(state));
        return new Rng(state);
    }

    public RngState State => new(_s0, _s1, _s2, _s3);

    /// <summary>Continues from a saved state (a fight restored in the middle).</summary>
    public void Load(RngState state)
    {
        if (state is { S0: 0, S1: 0, S2: 0, S3: 0 }) throw new ArgumentException("The all-zero state is not valid.", nameof(state));
        (_s0, _s1, _s2, _s3) = (state.S0, state.S1, state.S2, state.S3);
    }

    /// <summary>A seed derived from <paramref name="seed"/> and the parts, in order (A4): the same inputs give the same seed on every platform; any change in one part gives an unrelated one.</summary>
    public static long Derive(long seed, params ReadOnlySpan<long> parts)
    {
        ulong x = unchecked((ulong)seed);
        ulong h = SplitMix(ref x);
        foreach (long p in parts)
        {
            x = h ^ unchecked((ulong)p);
            h = SplitMix(ref x);
        }
        return unchecked((long)h);
    }

    private static ulong SplitMix(ref ulong x)
    {
        ulong z = unchecked(x += 0x9E3779B97F4A7C15UL);
        z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
        return z ^ (z >> 31);
    }

    public ulong NextUInt64()
    {
        ulong result = unchecked(BitOperations.RotateLeft(_s1 * 5, 7) * 9);
        ulong t = _s1 << 17;
        _s2 ^= _s0; _s3 ^= _s1; _s1 ^= _s2; _s0 ^= _s3;
        _s2 ^= t;
        _s3 = BitOperations.RotateLeft(_s3, 45);
        return result;
    }

    /// <summary>A uniform integer in [0, <paramref name="maxExclusive"/>), without modulo bias.</summary>
    public int Next(int maxExclusive)
    {
        if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        ulong bound = (ulong)maxExclusive, threshold = unchecked(0 - bound) % bound, r;
        do r = NextUInt64(); while (r < threshold);
        return (int)(r % bound);
    }

    /// <summary>A uniform integer in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
    public int Next(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        return minInclusive + Next(maxExclusive - minInclusive);
    }

    /// <summary>A uniform double in [0, 1).</summary>
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));
}
