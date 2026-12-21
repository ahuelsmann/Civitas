using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private const int EarthPreviewTemplateWidth = 160;
    private const int EarthPreviewTemplateHeight = 80;
    private const long Sqrt3Over2Q30 = 929_887_637L;
    private const int EarthCoreNorthLatTenths = 700;
    private const int EarthCoreSouthLatTenths = -600;
    private const int EarthCoreLatSpanTenths = 1300;

    private static readonly Lazy<string[]> CachedEarthPreviewRows = new(BuildEarthPreviewTemplateRows);

    private readonly record struct EarthLatitudeProjection(
        bool UsesPolarCompression,
        long VNorthEndQ30,
        long VSouthStartQ30);

    private readonly record struct TemplateSampleQ30(
        long LandMaskQ30,
        long BaseElevQ30,
        long RidgeBiasQ30,
        long MoistBiasQ30,
        long WarmthBiasQ30);

    internal static IReadOnlyList<string> GetEarthTemplateRows() => CachedEarthPreviewRows.Value;

    /// <summary>
    /// Projects real-world geographic coordinates (<paramref name="lonDeg"/> in <c>[-180, 180)</c>,
    /// <paramref name="latDeg"/> in <c>[-90, 90]</c>) onto continuous Pointy-Top hex-grid <c>(Col, Row)</c>
    /// coordinates using the hex-aspect-ratio compensated 2:1 Earth projection (exact 1:1 world XZ scale
    /// across <c>[-60 deg, +70 deg]</c> with smooth polar latitude framing to <c>[-90 deg, +90 deg]</c>).
    /// </summary>
    public static (double Col, double Row) ProjectEarthLonLatToOffset(
        double lonDeg,
        double latDeg,
        HexMapDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        double u = ((lonDeg + 180.0) / 360.0) % 1.0;
        if (u < 0.0)
        {
            u += 1.0;
        }

        EarthLatitudeProjection proj = ComputeEarthLatitudeProjection(dimensions);
        double lat = Math.Clamp(latDeg, -90.0, 90.0);
        double v;
        if (!proj.UsesPolarCompression)
        {
            v = (90.0 - lat) / 180.0;
        }
        else
        {
            double vNorthEnd = proj.VNorthEndQ30 / (double)One;
            double vSouthStart = proj.VSouthStartQ30 / (double)One;
            if (lat >= 70.0)
            {
                v = ((90.0 - lat) / 20.0) * vNorthEnd;
            }
            else if (lat >= -60.0)
            {
                v = vNorthEnd + (((70.0 - lat) / 130.0) * (vSouthStart - vNorthEnd));
            }
            else
            {
                v = vSouthStart + (((-60.0 - lat) / 30.0) * (1.0 - vSouthStart));
            }
        }

        double col = u * dimensions.Width;
        double row = Math.Clamp(v, 0.0, 1.0) * Math.Max(1, dimensions.Height - 1);
        return (col, row);
    }

    private static bool ShouldUseEarthContinentShaping(
        HexMapDimensions dimensions,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        bool useEarthTemplate) =>
        useEarthTemplate &&
        kind == PlanetKind.EarthLike &&
        bodyKind != PlanetBodyKind.Moon &&
        dimensions.TotalTiles > 1200;

    private static EarthLatitudeProjection ComputeEarthLatitudeProjection(HexMapDimensions dimensions)
    {
        long heightSpan = Math.Max(1, dimensions.Height - 1);
        long unwarpedLatSpanTenths = (3600L * heightSpan * Sqrt3Over2Q30) / (dimensions.Width * One);
        if (unwarpedLatSpanTenths >= 1800L)
        {
            return new EarthLatitudeProjection(false, 0L, One);
        }

        long vCoreSpanQ30 = Math.Min(PctQ30(88), (EarthCoreLatSpanTenths * One) / Math.Max(1L, unwarpedLatSpanTenths));
        long vPolarTotalQ30 = One - vCoreSpanQ30;
        long vNorthEndQ30 = (vPolarTotalQ30 * 2L) / 5L;
        long vSouthStartQ30 = vNorthEndQ30 + vCoreSpanQ30;
        return new EarthLatitudeProjection(true, vNorthEndQ30, vSouthStartQ30);
    }

    private static int MapEarthNormalizedVToLatTenths(long vQ30, in EarthLatitudeProjection proj)
    {
        long clampedVQ30 = Math.Clamp(vQ30, 0L, One);
        if (!proj.UsesPolarCompression)
        {
            return 900 - (int)((clampedVQ30 * 1800L) / One);
        }

        if (clampedVQ30 <= proj.VNorthEndQ30)
        {
            return 900 - (int)((clampedVQ30 * 200L) / Math.Max(1L, proj.VNorthEndQ30));
        }

        if (clampedVQ30 <= proj.VSouthStartQ30)
        {
            return EarthCoreNorthLatTenths -
                (int)(((clampedVQ30 - proj.VNorthEndQ30) * EarthCoreLatSpanTenths) / Math.Max(1L, proj.VSouthStartQ30 - proj.VNorthEndQ30));
        }

        return EarthCoreSouthLatTenths -
            (int)(((clampedVQ30 - proj.VSouthStartQ30) * 300L) / Math.Max(1L, One - proj.VSouthStartQ30));
    }

    private static long ComputeEarthAbsLatitudeQ30(HexMapDimensions dimensions, int row)
    {
        EarthLatitudeProjection proj = ComputeEarthLatitudeProjection(dimensions);
        long heightSpan = Math.Max(1, dimensions.Height - 1);
        long vQ30 = (row * One) / heightSpan;
        int latTenths = MapEarthNormalizedVToLatTenths(vQ30, in proj);
        return Math.Clamp((Math.Abs(latTenths) * One) / 900L, 0L, One);
    }

    private static long EvaluateEarthTemplateV4Q30(
        int col,
        int row,
        HexMapDimensions dimensions,
        long rawElevQ30,
        long archElevQ30,
        long angleQ30,
        long latNormQ30,
        WorldSeed elevationSeed,
        ref long ridgeQ30,
        ref long moistureQ30,
        out long warmthBiasQ30)
    {
        // Gentle seed-driven cylindrical domain warp keeps coastlines organic across seeds without bridging real straits.
        long warpRadiusQ30 = (26L * One) / 10L;
        long warpSampleLon = DeterministicNoise.SampleCylinderFbmQ30(
            elevationSeed.Derive(0x4541_5254_4857_0303UL),
            angleQ30,
            latNormQ30,
            warpRadiusQ30,
            warpRadiusQ30,
            octaves: 2);
        long warpSampleLat = DeterministicNoise.SampleCylinderFbmQ30(
            elevationSeed.Derive(0x4541_5254_4857_0404UL),
            angleQ30,
            latNormQ30,
            warpRadiusQ30,
            warpRadiusQ30,
            octaves: 2);

        long uQ30 = ((2L * col + (row & 1)) * One) / (2L * dimensions.Width);
        long vQ30 = (row * One) / Math.Max(1, dimensions.Height - 1);

        long wLonQ30 = ((warpSampleLon - (One / 2L)) * 10L) / 1000L; // +-0.5% map width (~1.8 deg)
        long wLatQ30 = ((warpSampleLat - (One / 2L)) * 10L) / 1000L; // +-0.5% map height (~0.8 deg)

        long warpedUQ30 = WrapUnitQ30(uQ30 + wLonQ30);
        long warpedVQ30 = Math.Clamp(vQ30 + wLatQ30, 0L, One);

        EarthLatitudeProjection proj = ComputeEarthLatitudeProjection(dimensions);
        int latTenths = MapEarthNormalizedVToLatTenths(warpedVQ30, in proj);

        TemplateSampleQ30 sample = SampleEarthGeographyBilinearQ30(warpedUQ30, latTenths);

        // Concentrate fractal coastal detail along shoreline transitions while keeping continent interiors cohesive.
        long oneMinusLandQ30 = One - sample.LandMaskQ30;
        long coastFactorQ30 = Math.Clamp(4L * DeterministicNoise.MulQ30(sample.LandMaskQ30, oneMinusLandQ30), 0L, One);
        long jitterAmpQ30 = PctQ30(20) + ((coastFactorQ30 * 80L) / 100L);

        long rawReliefQ30 = rawElevQ30 - (One / 2L);
        long archReliefQ30 = archElevQ30 - (One / 2L);
        long rawCoastNoiseQ30 = ((rawReliefQ30 * 24L) / 100L) + ((archReliefQ30 * 14L) / 100L);
        long coastJitterQ30 = DeterministicNoise.MulQ30(rawCoastNoiseQ30, jitterAmpQ30);

        long shapedElevQ30 = Math.Clamp(sample.BaseElevQ30 + coastJitterQ30, 0L, One);

        if (sample.RidgeBiasQ30 > PctQ30(40))
        {
            ridgeQ30 = Math.Clamp(((sample.RidgeBiasQ30 * 88L) + (ridgeQ30 * 12L)) / 100L, 0L, One);
        }
        else
        {
            ridgeQ30 = Math.Clamp((ridgeQ30 * 82L) / 100L, 0L, One);
        }

        moistureQ30 = Math.Clamp(((sample.MoistBiasQ30 * 72L) + (moistureQ30 * 28L)) / 100L, 0L, One);
        warmthBiasQ30 = sample.WarmthBiasQ30;
        return shapedElevQ30;
    }

    private static string[] BuildEarthPreviewTemplateRows()
    {
        var rows = new string[EarthPreviewTemplateHeight];
        Span<char> line = stackalloc char[EarthPreviewTemplateWidth];
        var previewDims = new HexMapDimensions(EarthPreviewTemplateWidth, EarthPreviewTemplateHeight, wrapsEastWest: true);
        EarthLatitudeProjection proj = ComputeEarthLatitudeProjection(previewDims);

        for (int r = 0; r < EarthPreviewTemplateHeight; r++)
        {
            long vQ30 = (r * One) / (EarthPreviewTemplateHeight - 1);
            int latTenths = MapEarthNormalizedVToLatTenths(vQ30, in proj);
            for (int c = 0; c < EarthPreviewTemplateWidth; c++)
            {
                long uQ30 = (c * One) / EarthPreviewTemplateWidth;
                TemplateSampleQ30 s = SampleEarthGeographyBilinearQ30(uQ30, latTenths);
                line[c] = ClassifyPreviewChar(s, latTenths);
            }

            rows[r] = new string(line);
        }

        return rows;
    }

    private static char ClassifyPreviewChar(TemplateSampleQ30 s, int latTenths)
    {
        if (s.LandMaskQ30 < PctQ30(50))
        {
            return s.BaseElevQ30 >= PctQ30(28) ? '~' : '.';
        }

        int absLat = Math.Abs(latTenths);
        if (s.WarmthBiasQ30 <= -PctQ30(40) || absLat >= 740)
        {
            return 's';
        }

        if (absLat >= 620 && s.WarmthBiasQ30 <= PctQ30(8))
        {
            return 't';
        }

        if (s.RidgeBiasQ30 >= PctQ30(75) && s.BaseElevQ30 >= PctQ30(72))
        {
            return 'm';
        }

        if (s.BaseElevQ30 >= PctQ30(68) || s.RidgeBiasQ30 >= PctQ30(55))
        {
            return 'h';
        }

        if (s.MoistBiasQ30 <= PctQ30(26))
        {
            return 'd';
        }

        if (absLat <= 200 && s.MoistBiasQ30 >= PctQ30(68))
        {
            return 'j';
        }

        if (s.MoistBiasQ30 >= PctQ30(62))
        {
            return 'f';
        }

        return s.MoistBiasQ30 < PctQ30(46) ? 'p' : 'g';
    }

    private static long WrapUnitQ30(long uQ30)
    {
        long m = uQ30 % One;
        return m < 0L ? m + One : m;
    }
}
