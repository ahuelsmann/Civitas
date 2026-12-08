using System.Globalization;

namespace Civitas.Core.Generation;

/// <summary>
/// Immutable 64-bit world seed with deterministic, cross-platform SplitMix64 sub-seed derivation.
/// </summary>
[CLSCompliant(false)]
public readonly record struct WorldSeed(ulong Value)
{
    /// <summary>
    /// Default campaign seed (<c>0x4349564954415301</c>).
    /// </summary>
    public static WorldSeed Default { get; } = new(0x4349_5649_5441_5301UL);

    /// <summary>
    /// Derives an independent deterministic child <see cref="WorldSeed"/> for <paramref name="salt"/>
    /// using SplitMix64 bit mixing.
    /// </summary>
    public WorldSeed Derive(ulong salt) =>
        new(SplitMix64(unchecked(Value ^ SplitMix64(salt))));

    /// <summary>
    /// Computes a deterministic 64-bit unsigned hash at stream <paramref name="index"/>.
    /// </summary>
    public ulong NextUInt64(ulong index) =>
        SplitMix64(unchecked(Value + (index * 0x9E37_79B9_7F4A_7C15UL)));

    /// <summary>
    /// Computes a deterministic unit double in <c>[0.0, 1.0)</c> at stream <paramref name="index"/>.
    /// </summary>
    public double NextUnitDouble(ulong index) =>
        (NextUInt64(index) >> 11) * (1.0 / (1UL << 53));

    /// <summary>
    /// Computes a deterministic integer in <c>[0, maxExclusive)</c> at stream <paramref name="index"/>.
    /// </summary>
    public int NextInt(ulong index, int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxExclusive, 1);
        ulong upper = NextUInt64(index) >> 32;
        return (int)((upper * (ulong)maxExclusive) >> 32);
    }

    /// <summary>
    /// Computes the standard SplitMix64 avalanche hash for <paramref name="state"/>.
    /// </summary>
    public static ulong SplitMix64(ulong state)
    {
        ulong z = unchecked(state + 0x9E37_79B9_7F4A_7C15UL);
        z = unchecked((z ^ (z >> 30)) * 0xBF58_476D_1CE4_E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D0_49BB_1331_11EBUL);
        return z ^ (z >> 31);
    }

    /// <inheritdoc />
    public override string ToString() => Value.ToString("X16", CultureInfo.InvariantCulture);
}
