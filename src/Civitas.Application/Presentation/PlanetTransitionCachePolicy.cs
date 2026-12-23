using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Pure, engine-free policies governing planet layer LRU eviction, dynamic-visual dirty signatures,
/// and zoom-transition prewarm gating.
/// </summary>
public static class PlanetTransitionCachePolicy
{
    public const int DefaultMaxCachedPlanetLayers = 3;
    public const int DefaultPrewarmSettleDelayMs = 350;
    public const int DefaultInterNeighborYieldMs = 25;

    private const long FnvOffsetBasis = unchecked((long)14695981039346656037UL);
    private const long FnvPrime = 1099511628211L;

    /// <summary>Returns the initial FNV-1a 64-bit hash basis.</summary>
    public static long BeginSignature() => FnvOffsetBasis;

    /// <summary>Mixes a 64-bit value into an ordered FNV-1a signature.</summary>
    public static long MixSignature(long hash, long value) => unchecked((hash ^ value) * FnvPrime);

    /// <summary>Mixes an integer value into an ordered FNV-1a signature.</summary>
    public static long MixSignature(long hash, int value) => MixSignature(hash, unchecked((uint)value));

    /// <summary>Mixes a <see cref="HexCoord"/> into an ordered FNV-1a signature.</summary>
    public static long MixCoord(long hash, HexCoord coord)
    {
        hash = MixSignature(hash, coord.Q);
        return MixSignature(hash, coord.R);
    }

    /// <summary>Mixes a nullable <see cref="HexCoord"/> into an ordered FNV-1a signature.</summary>
    public static long MixNullableCoord(long hash, HexCoord? coord)
    {
        if (!coord.HasValue)
        {
            return MixSignature(hash, 0L);
        }

        hash = MixSignature(hash, 1L);
        return MixCoord(hash, coord.Value);
    }

    /// <summary>Mixes a string using ordinal character values for deterministic cross-process signatures.</summary>
    public static long MixString(long hash, string? value)
    {
        if (value is null)
        {
            return MixSignature(hash, 0L);
        }

        hash = MixSignature(hash, (long)(value.Length + 1));
        for (int i = 0; i < value.Length; i++)
        {
            hash = MixSignature(hash, value[i]);
        }

        return hash;
    }

    /// <summary>
    /// Computes an order-independent accumulator mix with 64-bit SplitMix avalanche for unordered
    /// collections such as dictionaries or sets so iteration order and symmetric coordinates never collide.
    /// </summary>
    public static long CombineUnordered(long accumulator, long itemHash)
    {
        ulong x = unchecked((ulong)itemHash);
        x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL);
        x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
        x ^= x >> 31;
        return unchecked(accumulator + (long)x);
    }

    /// <summary>
    /// Returns whether neighbor-planet background prewarming is permitted at <paramref name="activeScale"/>.
    /// </summary>
    public static bool IsPrewarmAllowedForScale(MapScale activeScale) =>
        activeScale is MapScale.Planet or MapScale.StarSystem;

    /// <summary>
    /// Returns whether neighbor-planet prewarming may start given the active scale and foreground transition state.
    /// </summary>
    public static bool CanStartPrewarm(MapScale activeScale, bool hasPendingForegroundTransition) =>
        IsPrewarmAllowedForScale(activeScale) && !hasPendingForegroundTransition;

    /// <summary>
    /// Determines whether background neighbor prewarming should wait before starting so active zoom
    /// transitions finish settling without CPU or GC contention.
    /// </summary>
    public static bool ShouldDeferPrewarm(
        long lastScaleTransitionTimestamp,
        long currentTimestamp,
        long timestampFrequency,
        TimeSpan settleDelay,
        out TimeSpan remainingDelay)
    {
        if (settleDelay <= TimeSpan.Zero || lastScaleTransitionTimestamp <= 0 || timestampFrequency <= 0)
        {
            remainingDelay = TimeSpan.Zero;
            return false;
        }

        long elapsedTicks = currentTimestamp - lastScaleTransitionTimestamp;
        if (elapsedTicks < 0)
        {
            remainingDelay = settleDelay;
            return true;
        }

        Int128 scaledElapsed = (Int128)elapsedTicks * TimeSpan.TicksPerSecond;
        Int128 scaledSettle = (Int128)settleDelay.Ticks * timestampFrequency;
        if (scaledElapsed >= scaledSettle)
        {
            remainingDelay = TimeSpan.Zero;
            return false;
        }

        long elapsedTimeSpanTicks = (long)(scaledElapsed / timestampFrequency);
        remainingDelay = TimeSpan.FromTicks(Math.Max(1L, settleDelay.Ticks - elapsedTimeSpanTicks));
        return true;
    }

    /// <summary>
    /// Returns whether off-thread terrain/mesh preparation can be bypassed because an up-to-date
    /// cached scene layer already exists for the target planet.
    /// </summary>
    public static bool CanBypassOffThreadPreparation(
        bool isAlreadyMaterialized,
        bool hasMatchingCachedLayer) =>
        isAlreadyMaterialized && hasMatchingCachedLayer;

    /// <summary>
    /// Returns whether a cached dynamic visual layer can be reused without rebuilding meshes/nodes.
    /// </summary>
    public static bool CanReuseDynamicVisuals(long? cachedSignature, long currentSignature) =>
        cachedSignature.HasValue && cachedSignature.Value == currentSignature;

    /// <summary>
    /// Selects the key of the oldest non-active cached planet layer to evict when
    /// <paramref name="entries"/> exceeds <paramref name="maxCachedLayers"/>.
    /// </summary>
    public static bool TrySelectEvictionCandidate<TKey>(
        IEnumerable<(TKey Key, long LastUsedStamp, bool IsActive)> entries,
        int totalCount,
        int maxCachedLayers,
        out TKey? candidateKey)
    {
        ArgumentNullException.ThrowIfNull(entries);

        if (totalCount <= Math.Max(1, maxCachedLayers))
        {
            candidateKey = default;
            return false;
        }

        bool found = false;
        long oldestStamp = long.MaxValue;
        TKey? oldestKey = default;
        foreach ((TKey key, long stamp, bool isActive) in entries)
        {
            if (isActive)
            {
                continue;
            }

            if (!found || stamp < oldestStamp)
            {
                found = true;
                oldestStamp = stamp;
                oldestKey = key;
            }
        }

        candidateKey = oldestKey;
        return found;
    }
}
