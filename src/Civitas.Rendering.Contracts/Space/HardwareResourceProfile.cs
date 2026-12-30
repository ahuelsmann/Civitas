namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Hardware capability tier used to scale startup universe size and pre-generated surface blueprints.
/// </summary>
public enum HardwareTier
{
    Compact = 0,
    Standard = 1,
    Grand = 2,
    Epic = 3,
}

/// <summary>
/// Immutable hardware profile classifying host CPU, RAM, and GPU capabilities into a universe scaling tier.
/// </summary>
public sealed record HardwareResourceProfile(
    HardwareTier Tier,
    int LogicalProcessorCount,
    int SystemMemoryGiB,
    string VideoAdapterName,
    bool IsDiscreteGpu,
    int TargetStarSystemCount,
    int PreGeneratedSurfaceBlueprintCount,
    int MaxExoplanetMapSize)
{
    public const int CompactStarSystems = 24;
    public const int StandardStarSystems = 36;
    public const int GrandStarSystems = 54;
    public const int EpicStarSystems = 72;

    /// <summary>
    /// Classifies host system resources into a <see cref="HardwareTier"/> and computes universe scaling targets.
    /// </summary>
    public static HardwareResourceProfile Classify(
        int logicalProcessorCount,
        int systemMemoryGiB,
        string? videoAdapterName)
    {
        int threads = Math.Max(1, logicalProcessorCount);
        int memoryGiB = Math.Max(2, systemMemoryGiB);
        string adapter = string.IsNullOrWhiteSpace(videoAdapterName) ? "Unknown GPU" : videoAdapterName.Trim();
        bool isDiscrete = DetectDiscreteGpu(adapter);

        HardwareTier tier;
        if ((threads >= 16 && memoryGiB >= 32 && isDiscrete) || (threads >= 24 && memoryGiB >= 32))
        {
            tier = HardwareTier.Epic;
        }
        else if ((threads >= 12 && memoryGiB >= 16) || (threads >= 8 && memoryGiB >= 16 && isDiscrete))
        {
            tier = HardwareTier.Grand;
        }
        else if ((threads >= 6 && memoryGiB >= 8) || (threads >= 4 && memoryGiB >= 8 && isDiscrete))
        {
            tier = HardwareTier.Standard;
        }
        else
        {
            tier = HardwareTier.Compact;
        }

        return new HardwareResourceProfile(
            Tier: tier,
            LogicalProcessorCount: threads,
            SystemMemoryGiB: memoryGiB,
            VideoAdapterName: adapter,
            IsDiscreteGpu: isDiscrete,
            TargetStarSystemCount: GetStarSystemCount(tier),
            PreGeneratedSurfaceBlueprintCount: GetPreGeneratedBlueprintCount(tier),
            MaxExoplanetMapSize: GetMaxExoplanetMapSize(tier));
    }

    /// <summary>
    /// Creates a representative profile for a given <see cref="HardwareTier"/>.
    /// </summary>
    public static HardwareResourceProfile ForTier(HardwareTier tier)
    {
        return tier switch
        {
            HardwareTier.Compact => new HardwareResourceProfile(tier, 4, 8, "Integrated Graphics", false, CompactStarSystems, 6, 12),
            HardwareTier.Standard => new HardwareResourceProfile(tier, 8, 16, "Integrated Graphics", false, StandardStarSystems, 12, 12),
            HardwareTier.Grand => new HardwareResourceProfile(tier, 16, 16, "Discrete GPU", true, GrandStarSystems, 18, 24),
            HardwareTier.Epic => new HardwareResourceProfile(tier, 24, 32, "Discrete GPU", true, EpicStarSystems, 24, 24),
            _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unsupported hardware tier."),
        };
    }

    /// <summary>
    /// Returns the maximum dynamically generated exoplanet map dimension (12 or 24) for the specified tier.
    /// Tighter hardware scales down max exoplanet map size alongside galaxy system count to keep rendering fluid.
    /// </summary>
    public static int GetMaxExoplanetMapSize(HardwareTier tier)
    {
        return tier switch
        {
            HardwareTier.Compact => 12,
            HardwareTier.Standard => 12,
            HardwareTier.Grand => 24,
            HardwareTier.Epic => 24,
            _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unsupported hardware tier."),
        };
    }

    /// <summary>
    /// Resolves a playable surface map dimension (12x12 minimum for moons/small worlds — room for 5+ cities,
    /// 24x24 for medium/large planets &amp; super-Earths) capped by the hardware tier's <see cref="GetMaxExoplanetMapSize"/>.
    /// </summary>
    public static int ResolveWorldMapSize(float bodyRadius, bool isMoon, HardwareTier tier)
    {
        if (isMoon || bodyRadius < 0.72f)
        {
            return 12;
        }

        int maxDim = GetMaxExoplanetMapSize(tier);
        if (maxDim <= 12)
        {
            return 12;
        }

        return 24;
    }

    /// <summary>
    /// Returns the target number of star systems (excluding wormholes) for the specified tier.
    /// </summary>
    public static int GetStarSystemCount(HardwareTier tier)
    {
        return tier switch
        {
            HardwareTier.Compact => CompactStarSystems,
            HardwareTier.Standard => StandardStarSystems,
            HardwareTier.Grand => GrandStarSystems,
            HardwareTier.Epic => EpicStarSystems,
            _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unsupported hardware tier."),
        };
    }

    /// <summary>
    /// Returns the number of pre-generated exoplanet/moon surface blueprint presets for the specified tier.
    /// </summary>
    public static int GetPreGeneratedBlueprintCount(HardwareTier tier)
    {
        return tier switch
        {
            HardwareTier.Compact => 6,
            HardwareTier.Standard => 12,
            HardwareTier.Grand => 18,
            HardwareTier.Epic => 24,
            _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unsupported hardware tier."),
        };
    }

    /// <summary>
    /// Heuristic to distinguish discrete GPUs from integrated or software adapters.
    /// </summary>
    public static bool DetectDiscreteGpu(string? videoAdapterName)
    {
        if (string.IsNullOrWhiteSpace(videoAdapterName))
        {
            return false;
        }

        if (videoAdapterName.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("UHD Graphics", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("Iris", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("Intel HD", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("Intel(R) HD", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (videoAdapterName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("GTX", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("Quadro", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("Radeon RX", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("Radeon Pro", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("FirePro", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("Intel Arc", StringComparison.OrdinalIgnoreCase) ||
            videoAdapterName.Contains("Intel(R) Arc", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
