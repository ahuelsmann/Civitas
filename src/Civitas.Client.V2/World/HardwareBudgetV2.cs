using System.Globalization;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client.V2.World;

internal enum HardwareTierV2
{
    Compact,
    Balanced,
    Grand,
}

internal sealed record HardwareBudgetV2(
    HardwareTierV2 Tier,
    string AdapterName,
    int LogicalCores,
    int TotalRamGb,
    bool IsDiscreteGpu,
    HexMapDimensions PlanetDimensions,
    HexMapDimensions GalaxyDimensions,
    float ScatterDensity,
    float CritterDensity)
{
    public string SummaryLine => string.Create(
        CultureInfo.InvariantCulture,
        $"HW: {ShortAdapterName} · {LogicalCores}T · {TotalRamGb} GB -> {Tier} ({PlanetDimensions.Width}×{PlanetDimensions.Height})");

    private string ShortAdapterName
    {
        get
        {
            string s = AdapterName.Trim()
                .Replace("(TM)", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace(" Graphics", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Trim();
            if (s.Length <= 24) return s;
            return s[..24].TrimEnd();
        }
    }

    public static HardwareBudgetV2 Detect()
    {
        int cores = Math.Max(1, System.Environment.ProcessorCount);
        long totalRamBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        int ramGb = Math.Max(4, (int)MathF.Round(totalRamBytes / (1024f * 1024f * 1024f)));

        string raw = RenderingServer.GetVideoAdapterName();
        string adapter = string.IsNullOrWhiteSpace(raw) ? "Unknown GPU" : raw.Trim();

        bool isIntegrated =
            adapter.Contains("860M", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("780M", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("890M", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("Radeon Graphics", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("Iris", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("UHD", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("Vega", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase);

        bool isDiscrete = !isIntegrated && (
            adapter.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("GTX", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("RX 6", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("RX 7", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("RX 8", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("RX 9", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("Arc A", StringComparison.OrdinalIgnoreCase) ||
            adapter.Contains("Arc B", StringComparison.OrdinalIgnoreCase));

        if (isDiscrete && cores >= 16 && ramGb >= 32)
        {
            return new HardwareBudgetV2(
                HardwareTierV2.Grand,
                adapter,
                cores,
                ramGb,
                IsDiscreteGpu: true,
                PlanetDimensions: HexMapDimensions.Large,
                GalaxyDimensions: new HexMapDimensions(19, 13, wrapsEastWest: false),
                ScatterDensity: 1.35f,
                CritterDensity: 1.35f);
        }

        // Note: 16 GB laptops with integrated GPU UMA reservation often report 14-15 GB available RAM
        if (cores <= 8 || ramGb < 12)
        {
            return new HardwareBudgetV2(
                HardwareTierV2.Compact,
                adapter,
                cores,
                ramGb,
                IsDiscreteGpu: isDiscrete,
                PlanetDimensions: HexMapDimensions.Compact,
                GalaxyDimensions: new HexMapDimensions(13, 9, wrapsEastWest: false),
                ScatterDensity: 0.70f,
                CritterDensity: 0.70f);
        }

        return new HardwareBudgetV2(
            HardwareTierV2.Balanced,
            adapter,
            cores,
            ramGb,
            IsDiscreteGpu: isDiscrete,
            PlanetDimensions: new HexMapDimensions(128, 64, wrapsEastWest: true),
            GalaxyDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
            ScatterDensity: 1.0f,
            CritterDensity: 1.0f);
    }
}
