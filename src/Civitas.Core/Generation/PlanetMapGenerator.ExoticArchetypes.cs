using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    internal enum ExoticSurfaceProfile
    {
        None = 0,
        LavaWorld = 1,
        OceanWorld = 2,
        CrystalWorld = 3,
        BioAlienWorld = 4,
        GasGiant = 5,
        RingedIceGiant = 6,
        IceMoon = 7,
        VolcanicMoon = 8,
        BasaltMoon = 9,
        DesertMoon = 10,
        IceWorld = 11,
    }

    internal static ExoticSurfaceProfile ResolveExoticSurfaceProfile(string? planetArchetypeId) =>
        planetArchetypeId switch
        {
            "planet.lava_world" => ExoticSurfaceProfile.LavaWorld,
            "planet.ocean_world" => ExoticSurfaceProfile.OceanWorld,
            "planet.crystal_world" => ExoticSurfaceProfile.CrystalWorld,
            "planet.bio_alien_world" => ExoticSurfaceProfile.BioAlienWorld,
            "planet.gas_giant" => ExoticSurfaceProfile.GasGiant,
            "planet.ringed_ice_giant" => ExoticSurfaceProfile.RingedIceGiant,
            "planet.ice_moon" => ExoticSurfaceProfile.IceMoon,
            "planet.volcanic_moon" => ExoticSurfaceProfile.VolcanicMoon,
            "planet.basalt_moon" => ExoticSurfaceProfile.BasaltMoon,
            "planet.desert_moon" => ExoticSurfaceProfile.DesertMoon,
            "planet.cryo_world" => ExoticSurfaceProfile.IceWorld,
            _ => ExoticSurfaceProfile.None,
        };

    private static BiomeProfile GetExoticBiomeProfile(PlanetKind kind, ExoticSurfaceProfile exotic) =>
        exotic switch
        {
            ExoticSurfaceProfile.LavaWorld => new BiomeProfile(
                SeaLevelQ30: PctQ30(43),
                PolarFalloffQ30: PctQ30(8),
                MountainRidgeThresholdQ30: PctQ30(72),
                MountainElevationThresholdQ30: PctQ30(45),
                HillThresholdQ30: PctQ30(50),
                ForestMoistureThresholdQ30: PctQ30(90),
                ForestElevationCeilingQ30: PctQ30(45),
                TemperatureBiasQ30: PctQ30(45),
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 66),
            ExoticSurfaceProfile.OceanWorld => new BiomeProfile(
                SeaLevelQ30: PctQ30(62),
                PolarFalloffQ30: PctQ30(12),
                MountainRidgeThresholdQ30: PctQ30(84),
                MountainElevationThresholdQ30: PctQ30(62),
                HillThresholdQ30: PctQ30(68),
                ForestMoistureThresholdQ30: PctQ30(48),
                ForestElevationCeilingQ30: PctQ30(70),
                TemperatureBiasQ30: PctQ30(10),
                CoralReefPercent: 26,
                VolcanoThresholdPercent: 84),
            ExoticSurfaceProfile.CrystalWorld => new BiomeProfile(
                SeaLevelQ30: 0L,
                PolarFalloffQ30: PctQ30(6),
                MountainRidgeThresholdQ30: PctQ30(78),
                MountainElevationThresholdQ30: PctQ30(48),
                HillThresholdQ30: PctQ30(56),
                ForestMoistureThresholdQ30: PctQ30(92),
                ForestElevationCeilingQ30: PctQ30(45),
                TemperatureBiasQ30: 0L,
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 86),
            ExoticSurfaceProfile.BioAlienWorld => new BiomeProfile(
                SeaLevelQ30: PctQ30(45),
                PolarFalloffQ30: PctQ30(10),
                MountainRidgeThresholdQ30: PctQ30(86),
                MountainElevationThresholdQ30: PctQ30(58),
                HillThresholdQ30: PctQ30(68),
                ForestMoistureThresholdQ30: PctQ30(42),
                ForestElevationCeilingQ30: PctQ30(74),
                TemperatureBiasQ30: PctQ30(16),
                CoralReefPercent: 18,
                VolcanoThresholdPercent: 92),
            ExoticSurfaceProfile.GasGiant => new BiomeProfile(
                SeaLevelQ30: 0L,
                PolarFalloffQ30: PctQ30(4),
                MountainRidgeThresholdQ30: PctQ30(80),
                MountainElevationThresholdQ30: PctQ30(54),
                HillThresholdQ30: PctQ30(60),
                ForestMoistureThresholdQ30: PctQ30(90),
                ForestElevationCeilingQ30: PctQ30(40),
                TemperatureBiasQ30: 0L,
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 84),
            ExoticSurfaceProfile.RingedIceGiant => new BiomeProfile(
                SeaLevelQ30: 0L,
                PolarFalloffQ30: PctQ30(6),
                MountainRidgeThresholdQ30: PctQ30(80),
                MountainElevationThresholdQ30: PctQ30(54),
                HillThresholdQ30: PctQ30(60),
                ForestMoistureThresholdQ30: PctQ30(90),
                ForestElevationCeilingQ30: PctQ30(40),
                TemperatureBiasQ30: 0L,
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 96),
            ExoticSurfaceProfile.IceMoon => new BiomeProfile(
                SeaLevelQ30: 0L,
                PolarFalloffQ30: PctQ30(4),
                MountainRidgeThresholdQ30: PctQ30(86),
                MountainElevationThresholdQ30: PctQ30(60),
                HillThresholdQ30: PctQ30(64),
                ForestMoistureThresholdQ30: PctQ30(90),
                ForestElevationCeilingQ30: PctQ30(40),
                TemperatureBiasQ30: 0L,
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 98),
            ExoticSurfaceProfile.VolcanicMoon => new BiomeProfile(
                SeaLevelQ30: PctQ30(35),
                PolarFalloffQ30: PctQ30(4),
                MountainRidgeThresholdQ30: PctQ30(74),
                MountainElevationThresholdQ30: PctQ30(48),
                HillThresholdQ30: PctQ30(54),
                ForestMoistureThresholdQ30: PctQ30(90),
                ForestElevationCeilingQ30: PctQ30(40),
                TemperatureBiasQ30: PctQ30(42),
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 68),
            ExoticSurfaceProfile.BasaltMoon or ExoticSurfaceProfile.DesertMoon => new BiomeProfile(
                SeaLevelQ30: 0L,
                PolarFalloffQ30: PctQ30(4),
                MountainRidgeThresholdQ30: PctQ30(82),
                MountainElevationThresholdQ30: PctQ30(54),
                HillThresholdQ30: PctQ30(63),
                ForestMoistureThresholdQ30: PctQ30(90),
                ForestElevationCeilingQ30: PctQ30(40),
                TemperatureBiasQ30: 0L,
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 98),
            _ => GetBiomeProfile(kind),
        };

    private static long EvaluateExoticElevationQ30(
        ExoticSurfaceProfile exotic,
        long elev,
        long archElev,
        long combinedElev,
        long angleQ30,
        long latNormQ30,
        long polarPenaltyQ30,
        long ridged) =>
        exotic switch
        {
            ExoticSurfaceProfile.LavaWorld or ExoticSurfaceProfile.VolcanicMoon =>
                // Carve glowing magma rift channels where ridged crest approaches zero.
                ridged < PctQ30(28)
                    ? Math.Max(0L, combinedElev - PctQ30(22))
                    : combinedElev - (polarPenaltyQ30 / 2L),
            ExoticSurfaceProfile.OceanWorld =>
                (((elev * 42L) + (archElev * 58L)) / 100L) - polarPenaltyQ30,
            ExoticSurfaceProfile.GasGiant or ExoticSurfaceProfile.RingedIceGiant =>
                Math.Clamp(
                    ((combinedElev * 65L) + (((One + DeterministicNoise.SinQ30(latNormQ30 * 5L)) / 2L) * 35L)) / 100L,
                    0L,
                    One),
            ExoticSurfaceProfile.IceMoon =>
                // Carve intersecting Europa-like cryo-rift trenches across smooth ice plates.
                Math.Abs(DeterministicNoise.SinQ30((angleQ30 * 2L) + (latNormQ30 * 3L))) < PctQ30(18)
                    ? PctQ30(28)
                    : combinedElev,
            _ => combinedElev - polarPenaltyQ30,
        };

    private static TerrainKind ClassifyExoticLandTile(
        ExoticSurfaceProfile exotic,
        BiomeProfile profile,
        long elev,
        long ridge,
        long moisture,
        long absLat,
        int roll,
        int index,
        List<(int Index, long Score)> volcanoCandidates)
    {
        switch (exotic)
        {
            case ExoticSurfaceProfile.LavaWorld:
                if (ridge >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                {
                    if (roll < 48)
                    {
                        volcanoCandidates.Add((index, ridge + elev));
                    }

                    return TerrainKind.Mountain;
                }

                if (elev >= profile.HillThresholdQ30)
                {
                    return TerrainKind.Hills;
                }

                return ridge >= PctQ30(54) || moisture < PctQ30(40) ? TerrainKind.DesertDunes : TerrainKind.Desert;

            case ExoticSurfaceProfile.OceanWorld:
                if (absLat >= PctQ30(82))
                {
                    return elev >= profile.HillThresholdQ30 ? TerrainKind.Glacier : TerrainKind.Snow;
                }

                if (ridge >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                {
                    if (roll < 30)
                    {
                        volcanoCandidates.Add((index, ridge + elev));
                    }

                    return TerrainKind.Mountain;
                }

                if (elev >= profile.HillThresholdQ30)
                {
                    return TerrainKind.Hills;
                }

                if (moisture >= PctQ30(72))
                {
                    return elev <= PctQ30(66) ? TerrainKind.Marsh : TerrainKind.Jungle;
                }

                if (moisture >= profile.ForestMoistureThresholdQ30)
                {
                    return absLat <= PctQ30(32) ? TerrainKind.Jungle : TerrainKind.Forest;
                }

                return TerrainKind.Grassland;

            case ExoticSurfaceProfile.CrystalWorld:
                if (ridge >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                {
                    if (roll < 18)
                    {
                        volcanoCandidates.Add((index, ridge + elev));
                    }

                    return TerrainKind.Mountain;
                }

                if (elev >= profile.HillThresholdQ30)
                {
                    return TerrainKind.Hills;
                }

                if (roll < 10)
                {
                    return TerrainKind.Oasis;
                }

                if (absLat >= PctQ30(78))
                {
                    return TerrainKind.Tundra;
                }

                return ridge >= PctQ30(56) || moisture < PctQ30(44) ? TerrainKind.DesertDunes : TerrainKind.Desert;

            case ExoticSurfaceProfile.BioAlienWorld:
                if (ridge >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                {
                    return TerrainKind.Mountain;
                }

                if (elev >= profile.HillThresholdQ30)
                {
                    return TerrainKind.Hills;
                }

                if (moisture >= PctQ30(68))
                {
                    return elev <= PctQ30(52) ? TerrainKind.Marsh : TerrainKind.Jungle;
                }

                if (moisture >= PctQ30(48))
                {
                    return roll < 14 ? TerrainKind.Oasis : TerrainKind.Forest;
                }

                return TerrainKind.Grassland;

            case ExoticSurfaceProfile.GasGiant:
                if (ridge >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                {
                    if (roll < 26)
                    {
                        volcanoCandidates.Add((index, ridge + elev));
                    }

                    return TerrainKind.Mountain;
                }

                if (elev >= profile.HillThresholdQ30)
                {
                    return TerrainKind.Hills;
                }

                if (elev >= PctQ30(50))
                {
                    return TerrainKind.DesertDunes;
                }

                return (roll & 1) == 0 ? TerrainKind.Plains : TerrainKind.Desert;

            case ExoticSurfaceProfile.RingedIceGiant:
                if (ridge >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                {
                    return TerrainKind.Mountain;
                }

                if (elev >= profile.HillThresholdQ30)
                {
                    return TerrainKind.Hills;
                }

                if (elev >= PctQ30(52))
                {
                    return TerrainKind.Glacier;
                }

                return elev <= PctQ30(36) ? TerrainKind.Tundra : (roll < 35 ? TerrainKind.Plains : TerrainKind.Snow);

            case ExoticSurfaceProfile.IceMoon:
                if (elev <= PctQ30(34))
                {
                    return TerrainKind.Tundra;
                }

                if (elev >= PctQ30(68))
                {
                    return TerrainKind.Hills;
                }

                return ridge >= PctQ30(64) || elev >= PctQ30(58) ? TerrainKind.Glacier : TerrainKind.Snow;

            case ExoticSurfaceProfile.VolcanicMoon:
                if (elev >= PctQ30(62))
                {
                    if (roll < 42)
                    {
                        volcanoCandidates.Add((index, ridge + elev));
                        return TerrainKind.Mountain;
                    }

                    return TerrainKind.Hills;
                }

                return elev < PctQ30(46) ? TerrainKind.DesertDunes : TerrainKind.Desert;

            case ExoticSurfaceProfile.BasaltMoon:
                if (elev >= PctQ30(72) && ridge >= PctQ30(78))
                {
                    return TerrainKind.Mountain;
                }

                if (elev >= PctQ30(60))
                {
                    return TerrainKind.Hills;
                }

                return elev < PctQ30(49) ? TerrainKind.DesertDunes : TerrainKind.Desert;

            case ExoticSurfaceProfile.IceWorld:
                if (ridge >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                {
                    return TerrainKind.Mountain;
                }

                if (elev >= profile.HillThresholdQ30)
                {
                    return TerrainKind.Hills;
                }

                if (absLat >= PctQ30(44))
                {
                    return elev >= PctQ30(56) ? TerrainKind.Glacier : TerrainKind.Snow;
                }

                return elev <= PctQ30(53) ? TerrainKind.Tundra : TerrainKind.Snow;

            case ExoticSurfaceProfile.DesertMoon:
            default:
                if (elev >= PctQ30(64))
                {
                    return TerrainKind.Hills;
                }

                if (roll < 6)
                {
                    return TerrainKind.Oasis;
                }

                return ridge >= PctQ30(52) || elev < PctQ30(45) ? TerrainKind.DesertDunes : TerrainKind.Desert;
        }
    }

    private static TerrainKind ResolveExoticStartTerrain(ExoticSurfaceProfile exotic, PlanetKind kind, PlanetBodyKind? bodyKind) =>
        exotic switch
        {
            ExoticSurfaceProfile.IceMoon or ExoticSurfaceProfile.RingedIceGiant or ExoticSurfaceProfile.IceWorld => TerrainKind.Tundra,
            ExoticSurfaceProfile.LavaWorld or ExoticSurfaceProfile.VolcanicMoon or ExoticSurfaceProfile.CrystalWorld or ExoticSurfaceProfile.GasGiant or ExoticSurfaceProfile.BasaltMoon or ExoticSurfaceProfile.DesertMoon => TerrainKind.Desert,
            ExoticSurfaceProfile.OceanWorld or ExoticSurfaceProfile.BioAlienWorld => TerrainKind.Grassland,
            _ => kind == PlanetKind.Mars || bodyKind == PlanetBodyKind.Moon ? TerrainKind.Desert : TerrainKind.Grassland,
        };

    private static readonly DepositEntry[] ExoticLavaDepositTable =
    [
        new(TerrainKind.Desert, 42, ResourceKind.Materials, 3, ResourceDepositFlavor.RareEarths),
        new(TerrainKind.Desert, 78, ResourceKind.Energy, 3, ResourceDepositFlavor.Uranium),
        new(TerrainKind.DesertDunes, 46, ResourceKind.Materials, 2, ResourceDepositFlavor.Iron),
        new(TerrainKind.DesertDunes, 82, ResourceKind.Energy, 2, ResourceDepositFlavor.Quartz),
        new(TerrainKind.Hills, 48, ResourceKind.Energy, 3, ResourceDepositFlavor.GeothermalVent),
        new(TerrainKind.Hills, 84, ResourceKind.SpaceMetals, 2, ResourceDepositFlavor.TitaniumAsteroids),
        new(TerrainKind.Mountain, 52, ResourceKind.Materials, 3, ResourceDepositFlavor.RareEarths),
        new(TerrainKind.Mountain, 90, ResourceKind.Credits, 3, ResourceDepositFlavor.Gems),
    ];

    private static readonly DepositEntry[] ExoticCrystalDepositTable =
    [
        new(TerrainKind.Desert, 48, ResourceKind.Energy, 2, ResourceDepositFlavor.Quartz),
        new(TerrainKind.Desert, 86, ResourceKind.Credits, 3, ResourceDepositFlavor.Gems),
        new(TerrainKind.DesertDunes, 52, ResourceKind.Energy, 2, ResourceDepositFlavor.Quartz),
        new(TerrainKind.DesertDunes, 88, ResourceKind.Materials, 3, ResourceDepositFlavor.RareEarths),
        new(TerrainKind.Hills, 50, ResourceKind.Credits, 3, ResourceDepositFlavor.Gold),
        new(TerrainKind.Hills, 88, ResourceKind.Materials, 3, ResourceDepositFlavor.Copper),
        new(TerrainKind.Mountain, 54, ResourceKind.Credits, 3, ResourceDepositFlavor.Gems),
        new(TerrainKind.Mountain, 92, ResourceKind.Energy, 3, ResourceDepositFlavor.Uranium),
        new(TerrainKind.Oasis, 420, ResourceKind.Food, 2, ResourceDepositFlavor.WaterIce),
    ];

    private static readonly DepositEntry[] ExoticCryoDepositTable =
    [
        new(TerrainKind.Snow, 46, ResourceKind.Food, 2, ResourceDepositFlavor.WaterIce),
        new(TerrainKind.Snow, 84, ResourceKind.FusionFuel, 2, ResourceDepositFlavor.Helium3Craters),
        new(TerrainKind.Tundra, 50, ResourceKind.Materials, 3, ResourceDepositFlavor.RareEarths),
        new(TerrainKind.Tundra, 88, ResourceKind.Energy, 3, ResourceDepositFlavor.Uranium),
        new(TerrainKind.Glacier, 56, ResourceKind.Food, 2, ResourceDepositFlavor.IceCraters, ResourceKind.Energy, 1),
        new(TerrainKind.Glacier, 94, ResourceKind.SpaceMetals, 2, ResourceDepositFlavor.TitaniumAsteroids),
        new(TerrainKind.Hills, 60, ResourceKind.Materials, 3, ResourceDepositFlavor.RareEarths),
        new(TerrainKind.Plains, 56, ResourceKind.FusionFuel, 2, ResourceDepositFlavor.Helium3Craters),
    ];

    private static readonly DepositEntry[] ExoticGasGiantDepositTable =
    [
        new(TerrainKind.Plains, 48, ResourceKind.FusionFuel, 2, ResourceDepositFlavor.Helium3Craters),
        new(TerrainKind.Plains, 82, ResourceKind.Energy, 3, ResourceDepositFlavor.Uranium),
        new(TerrainKind.Desert, 48, ResourceKind.FusionFuel, 2, ResourceDepositFlavor.Helium3Craters),
        new(TerrainKind.Desert, 84, ResourceKind.Exotics, 1, ResourceDepositFlavor.AnomalyCrystals),
        new(TerrainKind.DesertDunes, 52, ResourceKind.Energy, 3, ResourceDepositFlavor.Oil),
        new(TerrainKind.Hills, 60, ResourceKind.SpaceMetals, 2, ResourceDepositFlavor.TitaniumAsteroids),
        new(TerrainKind.Mountain, 64, ResourceKind.Exotics, 2, ResourceDepositFlavor.AnomalyCrystals),
    ];

    private static TileResourceDeposit? ResolveExoticDeposit(
        ExoticSurfaceProfile exotic,
        TerrainKind terrain,
        int roll)
    {
        return exotic switch
        {
            ExoticSurfaceProfile.LavaWorld or ExoticSurfaceProfile.VolcanicMoon =>
                MatchDepositFromTable(ExoticLavaDepositTable, terrain, roll),
            ExoticSurfaceProfile.CrystalWorld =>
                MatchDepositFromTable(ExoticCrystalDepositTable, terrain, roll),
            ExoticSurfaceProfile.IceMoon or ExoticSurfaceProfile.RingedIceGiant or ExoticSurfaceProfile.IceWorld =>
                MatchDepositFromTable(ExoticCryoDepositTable, terrain, roll),
            ExoticSurfaceProfile.GasGiant =>
                MatchDepositFromTable(ExoticGasGiantDepositTable, terrain, roll),
            _ => MatchDepositFromTable(MoonDepositTable, terrain, roll),
        };
    }
}
