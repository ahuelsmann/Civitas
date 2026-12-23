using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private static void GenerateTileFieldRow(in TileFieldGenerationContext ctx, int row)
    {
        long latNormQ30 = (((2L * row) - ctx.HeightSpan) * One) / ctx.HeightSpan;
        long absLatQ30 = Math.Abs(latNormQ30);
        long polarPenaltyQ30 = DeterministicNoise.MulQ30(
            ctx.Profile.PolarFalloffQ30,
            DeterministicNoise.MulQ30(latNormQ30, latNormQ30));

        for (int col = 0; col < ctx.Dimensions.Width; col++)
        {
            int index = (row * ctx.Dimensions.Width) + col;
            long angleQ30 = (long)(((Int128)DeterministicNoise.TwoPiQ30 * ((2L * col) + (row & 1))) / (2L * ctx.Dimensions.Width));

            long elev = DeterministicNoise.SampleCylinderFbmQ30(
                ctx.ElevationSeed,
                angleQ30,
                latNormQ30,
                ctx.CylinderRadiusQ30,
                ctx.VerticalScaleQ30,
                octaves: 3);
            long archElev = ctx.UseLargeWorldShaping
                ? DeterministicNoise.SampleCylinderFbmQ30(
                    ctx.ArchipelagoSeed,
                    angleQ30,
                    latNormQ30,
                    ctx.ArchipelagoRadiusQ30,
                    ctx.ArchipelagoVerticalQ30,
                    octaves: 2)
                : elev;
            long continentHarmonic = 0L;
            if (ctx.UseLargeWorldShaping)
            {
                long wave5 = DeterministicNoise.CosQ30((angleQ30 * 5L) + ctx.Phase5Q30);
                long wave3 = DeterministicNoise.CosQ30((angleQ30 * 3L) + ctx.Phase4Q30);
                long latEnvelopeQ30 = Math.Max(0L, One - DeterministicNoise.MulQ30(latNormQ30, latNormQ30));
                long combinedWave = ((wave5 * 74L) + (wave3 * 26L)) / 100L;
                continentHarmonic = DeterministicNoise.MulQ30((combinedWave * 105L) / 1000L, latEnvelopeQ30);
            }

            long combinedElev = ctx.UseLargeWorldShaping
                ? (((elev * 68L) + (archElev * 32L)) / 100L) + continentHarmonic
                : elev;
            long ridgeSample = DeterministicNoise.SampleCylinderFbmQ30(
                ctx.RidgeSeed,
                angleQ30,
                latNormQ30,
                ctx.RidgeRadiusQ30,
                ctx.RidgeVerticalQ30,
                octaves: 3);
            long moist = DeterministicNoise.SampleCylinderFbmQ30(
                ctx.MoistureSeed,
                angleQ30,
                latNormQ30,
                ctx.MoistRadiusQ30,
                ctx.MoistVerticalQ30,
                octaves: 3);
            long tempNoise = DeterministicNoise.SampleCylinderFbmQ30(
                ctx.ClimateSeed,
                angleQ30,
                latNormQ30,
                ctx.ClimateRadiusQ30,
                ctx.ClimateVerticalQ30,
                octaves: 3);

            long ridged = One - Math.Abs((2L * ridgeSample) - One);
            long adjustedElev = EvaluateTileElevationQ30(
                ctx.Shaping,
                col,
                row,
                elev,
                archElev,
                combinedElev,
                angleQ30,
                latNormQ30,
                polarPenaltyQ30,
                ref ridged,
                ref moist,
                out long warmthBiasQ30);

            long latWarmth = One - absLatQ30;
            long tempJitter = ((tempNoise - (One / 2L)) * 12L) / 100L;
            long tileWarmth = Math.Clamp(latWarmth + tempJitter + ctx.Profile.TemperatureBiasQ30 + warmthBiasQ30, 0L, One);

            ctx.Elevation[index] = adjustedElev;
            ctx.Ridge[index] = ridged;
            ctx.Moisture[index] = moist;
            ctx.Warmth[index] = tileWarmth;

            if (ctx.IsAirlessLandWorld)
            {
                ctx.IsLand[index] = true;
            }
            else if (ctx.EnforcePolarWater &&
                (row == 0 || (!ctx.Shaping.UseEarthContinents && row == ctx.Dimensions.Height - 1)))
            {
                ctx.IsLand[index] = false;
            }
            else
            {
                ctx.IsLand[index] = adjustedElev >= ctx.Profile.SeaLevelQ30;
            }
        }
    }
}
