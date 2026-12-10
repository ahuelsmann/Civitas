using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private readonly record struct GeoLobe(
        int LonDeciDeg,
        int LatDeciDeg,
        int RadiusLonDeciDeg,
        int RadiusLatDeciDeg,
        long WeightQ30);

    private static readonly GeoLobe[] EarthLandLobes =
    [
        // North America + Central America + Alaska + Panama bridge (keep Bering Strait open west of -162 deg)
        new(-1020, 500, 390, 220, PctQ30(108)),
        new(-1440, 620, 210, 100, PctQ30(96)),
        new(-830, 380, 180, 145, PctQ30(98)),
        new(-960, 220, 145, 115, PctQ30(98)),
        new(-840, 125, 130, 95, PctQ30(104)),
        new(-770, 55, 115, 85, PctQ30(106)),

        // South America
        new(-590, -70, 245, 195, PctQ30(112)),
        new(-720, 40, 120, 100, PctQ30(102)),
        new(-670, -330, 100, 155, PctQ30(96)),

        // Greenland (distinct northern island continent)
        new(-390, 710, 200, 120, PctQ30(115)),

        // Europe + Scandinavia + Iberia + Anatolia/Caucasus/Urals bridge
        new(140, 500, 245, 140, PctQ30(108)),
        new(-40, 405, 85, 55, PctQ30(92)),
        new(170, 630, 130, 85, PctQ30(98)),
        new(310, 530, 260, 165, PctQ30(114)),

        // Eurasia + Siberia + India + SE Asia
        new(490, 545, 290, 175, PctQ30(114)),
        new(710, 495, 270, 175, PctQ30(112)),
        new(960, 610, 400, 155, PctQ30(112)),
        new(1420, 620, 240, 120, PctQ30(100)),
        new(970, 390, 340, 185, PctQ30(112)),
        new(460, 250, 195, 135, PctQ30(108)),
        new(355, 310, 165, 130, PctQ30(114)),
        new(780, 200, 125, 130, PctQ30(100)),
        new(1020, 160, 115, 120, PctQ30(94)),

        // Africa (joined cleanly via Sinai/Levant)
        new(70, 210, 270, 140, PctQ30(112)),
        new(320, 80, 185, 160, PctQ30(110)),
        new(230, -160, 165, 195, PctQ30(108)),

        // Australia
        new(1340, -250, 240, 155, PctQ30(112)),
    ];

    private static readonly GeoLobe[] EarthSeaCarves =
    [
        // Mediterranean Sea (stays west of Levant/Sinai bridge)
        new(135, 355, 165, 45, PctQ30(62)),
        // Gulf of Mexico & Caribbean
        new(-900, 250, 90, 52, PctQ30(62)),
        // Hudson Bay
        new(-840, 590, 95, 62, PctQ30(56)),
        // Red Sea indentation
        new(395, 175, 45, 55, PctQ30(28)),
        // Greenland isolation moats + Bering Strait channel
        new(-615, 670, 70, 60, PctQ30(46)),
        new(-125, 670, 95, 70, PctQ30(48)),
        new(1800, 645, 110, 90, PctQ30(68)),
    ];

    private static readonly GeoLobe[] EarthMountainBelts =
    [
        new(860, 330, 170, 65, PctQ30(100)),   // Himalayas / Tibet
        new(-1130, 440, 75, 170, PctQ30(90)),  // Rockies
        new(-710, -180, 50, 260, PctQ30(92)),  // Andes
        new(120, 465, 75, 30, PctQ30(82)),     // Alps
    ];

    private static readonly GeoLobe[] EarthDesertBelts =
    [
        new(180, 230, 320, 85, PctQ30(100)),   // Sahara
        new(460, 230, 120, 75, PctQ30(90)),    // Arabia
        new(1330, -240, 115, 65, PctQ30(85)),  // Australian Outback
    ];

    private static readonly GeoLobe[] EarthRainforestBelts =
    [
        new(-610, -40, 150, 100, PctQ30(100)), // Amazon
        new(210, 0, 120, 80, PctQ30(95)),      // Congo
        new(1030, 100, 110, 115, PctQ30(90)),  // SE Asia
    ];

    private static bool ShouldUseEarthContinentShaping(
        HexMapDimensions dimensions,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        WorldGenerationVersion generationVersion,
        bool useEarthTemplate) =>
        useEarthTemplate &&
        generationVersion >= WorldGenerationVersion.CurrentV3 &&
        kind == PlanetKind.EarthLike &&
        bodyKind != PlanetBodyKind.Moon &&
        dimensions.TotalTiles > 1200;

    private static long EvaluateEarthContinentElevationQ30(
        int col,
        int row,
        HexMapDimensions dimensions,
        long rawElevQ30,
        long archElevQ30,
        long angleQ30,
        long latNormQ30,
        WorldSeed elevationSeed,
        ref long ridgeQ30,
        ref long moistureQ30)
    {
        long uQ30 = ((2L * col + (row & 1)) * One) / (2L * dimensions.Width);
        int lonDeciDeg = (int)(((uQ30 - (One / 2L)) * 3600L) / One);
        int latDeciDeg = 900 - (int)((1800L * row) / Math.Max(1, dimensions.Height - 1));

        // Subtle seed-driven cylindrical domain warping keeps every seed organic while preserving Earth continents.
        long warpRadiusQ30 = (19L * One) / 10L;
        long warpSampleLon = DeterministicNoise.SampleCylinderFbmQ30(
            elevationSeed.Derive(0x4541_5254_4857_0101UL),
            angleQ30,
            latNormQ30,
            warpRadiusQ30,
            warpRadiusQ30,
            octaves: 2);
        long warpSampleLat = DeterministicNoise.SampleCylinderFbmQ30(
            elevationSeed.Derive(0x4541_5254_4857_0202UL),
            angleQ30,
            latNormQ30,
            warpRadiusQ30,
            warpRadiusQ30,
            octaves: 2);

        int wLonDeciDeg = (int)(((warpSampleLon - (One / 2L)) * 130L) / One);
        int wLatDeciDeg = (int)(((warpSampleLat - (One / 2L)) * 85L) / One);
        int pLon = WrapLonDeciDeg(lonDeciDeg + wLonDeciDeg);
        int pLat = Math.Clamp(latDeciDeg + wLatDeciDeg, -895, 895);

        long landSignalQ30 = EvaluateMaxLobeQ30(pLon, pLat, EarthLandLobes);

        // Antarctica ice continent along southern polar rows (row == Height - 1 remains ocean border).
        if (latDeciDeg <= -660)
        {
            long antStrengthQ30 = Math.Clamp(((-660 - latDeciDeg) * PctQ30(114)) / 80L, 0L, PctQ30(114));
            long rossEmbaymentQ30 = EvaluateLobeQ30(pLon, pLat, new GeoLobe(1720, -690, 130, 40, PctQ30(14)));
            long weddellEmbaymentQ30 = EvaluateLobeQ30(pLon, pLat, new GeoLobe(-440, -690, 130, 40, PctQ30(14)));
            landSignalQ30 = Math.Max(landSignalQ30, antStrengthQ30 - Math.Max(rossEmbaymentQ30, weddellEmbaymentQ30));
        }

        long seaCarveQ30 = EvaluateMaxLobeQ30(pLon, pLat, EarthSeaCarves);

        long rawReliefQ30 = rawElevQ30 - (One / 2L);
        long archReliefQ30 = archElevQ30 - (One / 2L);
        long coastNoiseQ30 = ((rawReliefQ30 * 34L) / 100L) + ((archReliefQ30 * 18L) / 100L);
        long shapedNormQ30 = PctQ30(28) + DeterministicNoise.MulQ30(landSignalQ30 - ((seaCarveQ30 * 72L) / 100L), PctQ30(46)) + coastNoiseQ30;

        ApplyEarthRegionalClimateHintsQ30(pLon, pLat, ref ridgeQ30, ref moistureQ30, ref shapedNormQ30);

        return Math.Clamp(shapedNormQ30, 0L, One);
    }

    private static void ApplyEarthRegionalClimateHintsQ30(
        int lonDeciDeg,
        int latDeciDeg,
        ref long ridgeQ30,
        ref long moistureQ30,
        ref long shapedNormQ30)
    {
        // Widen FBM moisture contrast around 0.5 so Earth continents display rich Plains, Forests, Deserts, and Jungles.
        moistureQ30 = Math.Clamp((One / 2L) + (((moistureQ30 - (One / 2L)) * 165L) / 100L), 0L, One);

        long boostThresholdQ30 = PctQ30(15);
        long mountainBoostQ30 = EvaluateMaxLobeQ30(lonDeciDeg, latDeciDeg, EarthMountainBelts);
        if (mountainBoostQ30 > boostThresholdQ30)
        {
            ridgeQ30 = Math.Min(One, ridgeQ30 + ((mountainBoostQ30 * 28L) / 100L));
            shapedNormQ30 += (mountainBoostQ30 * 12L) / 100L;
        }

        long dryBoostQ30 = EvaluateMaxLobeQ30(lonDeciDeg, latDeciDeg, EarthDesertBelts);
        if (dryBoostQ30 > boostThresholdQ30)
        {
            moistureQ30 = Math.Max(0L, moistureQ30 - ((dryBoostQ30 * 28L) / 100L));
            shapedNormQ30 = Math.Min(shapedNormQ30, PctQ30(68));
        }

        long wetBoostQ30 = EvaluateMaxLobeQ30(lonDeciDeg, latDeciDeg, EarthRainforestBelts);
        if (wetBoostQ30 > boostThresholdQ30)
        {
            moistureQ30 = Math.Min(One, moistureQ30 + ((wetBoostQ30 * 24L) / 100L));
            shapedNormQ30 = Math.Min(shapedNormQ30, PctQ30(66));
        }
    }

    private static long EvaluateMaxLobeQ30(int lonDeciDeg, int latDeciDeg, GeoLobe[] lobes)
    {
        long best = 0L;
        for (int i = 0; i < lobes.Length; i++)
        {
            long val = EvaluateLobeQ30(lonDeciDeg, latDeciDeg, lobes[i]);
            if (val > best)
            {
                best = val;
            }
        }

        return best;
    }

    private static long EvaluateLobeQ30(int lonDeciDeg, int latDeciDeg, GeoLobe lobe)
    {
        long dLon = WrapLonDeciDeg(lonDeciDeg - lobe.LonDeciDeg);
        long dLat = latDeciDeg - lobe.LatDeciDeg;
        long uQ16 = (dLon << 16) / lobe.RadiusLonDeciDeg;
        long vQ16 = (dLat << 16) / lobe.RadiusLatDeciDeg;
        long distSqQ32 = (uQ16 * uQ16) + (vQ16 * vQ16);
        if (distSqQ32 >= (1L << 32))
        {
            return 0L;
        }

        long distQ16 = DeterministicNoise.IntegerSqrt(distSqQ32);
        long falloffQ30 = ((1L << 16) - distQ16) << 14;
        // Smoothstep-like cubic falloff keeps continent interiors broad and coasts organic.
        long smoothQ30 = DeterministicNoise.MulQ30(
            DeterministicNoise.MulQ30(falloffQ30, falloffQ30),
            (3L * One) - (2L * falloffQ30));
        return DeterministicNoise.MulQ30(lobe.WeightQ30, PctQ30(35) + DeterministicNoise.MulQ30(PctQ30(65), smoothQ30));
    }

    private static int WrapLonDeciDeg(int lonDeciDeg)
    {
        int wrapped = (lonDeciDeg + 1800) % 3600;
        if (wrapped < 0)
        {
            wrapped += 3600;
        }

        return wrapped - 1800;
    }
}
