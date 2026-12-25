using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static void CollectTerrestrialAndCoastalClusters(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        PlanetMap planetMap,
        TerrainKind[] terrainSnapshot,
        PlanetVisualArchetype archetype,
        PlanetBodyKind bodyKind,
        TerrainKind terrain,
        ContinuousTerrainField field,
        int canonicalCol,
        int row,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        int chunkX,
        int chunkZ)
    {
        HexMapDimensions dims = planetMap.Dimensions;
        if (terrain.IsWaterTerrain())
        {
            if (archetype is PlanetVisualArchetype.LavaWorld or PlanetVisualArchetype.VolcanicMoon ||
                leaveCenterClear ||
                bodyKind == PlanetBodyKind.DesertWorld)
            {
                return;
            }

            if (terrain == TerrainKind.CoralReef)
            {
                uint roll = rng % 100u;
                if (roll < 45u)
                {
                    float s = 0.85f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.35f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear: false);
                    if (IsRenderedWaterFootprintClear(field, wx, wz, 0.36f * s))
                    {
                        AddClusterEntry(chunks, BiomeClusterKind.CoralReefAtoll, chunkX, chunkZ, wx, ContinuousTerrainField.WaterLevel, wz, yaw, s, Colors.White, Colors.White);
                    }
                }
                else if (roll < 58u)
                {
                    float s = 0.72f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.32f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear: false);
                    if (IsRenderedWaterFootprintClear(field, wx, wz, 0.40f * s))
                    {
                        AddClusterEntry(chunks, BiomeClusterKind.CoastalSeaStack, chunkX, chunkZ, wx, ContinuousTerrainField.WaterLevel, wz, yaw, s, Colors.White, Colors.White);
                    }
                }
            }
            else if (terrain == TerrainKind.Coast)
            {
                bool hasLandNeighbor = HasDryLandNeighbor(terrainSnapshot, dims, canonicalCol, row);
                uint roll = rng % 100u;
                if (hasLandNeighbor && roll < 9u)
                {
                    float s = 0.90f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.24f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear: false);
                    if (IsRenderedWaterFootprintClear(field, wx, wz, 0.44f * s))
                    {
                        AddClusterEntry(chunks, BiomeClusterKind.CoastalLighthouse, chunkX, chunkZ, wx, ContinuousTerrainField.WaterLevel, wz, yaw, s, Colors.White, Colors.White);
                    }
                }
                else if (roll < 24u)
                {
                    float s = 0.78f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.38f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear: false);
                    if (IsRenderedWaterFootprintClear(field, wx, wz, 0.40f * s))
                    {
                        AddClusterEntry(chunks, BiomeClusterKind.CoastalSeaStack, chunkX, chunkZ, wx, ContinuousTerrainField.WaterLevel, wz, yaw, s, Colors.White, Colors.White);
                    }
                }
            }
            else if (terrain == TerrainKind.Ocean && (rng % 100u) < 3u)
            {
                float s = 0.84f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.40f);
                float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear: false);
                if (IsRenderedWaterFootprintClear(field, wx, wz, 0.40f * s))
                {
                    AddClusterEntry(chunks, BiomeClusterKind.CoastalSeaStack, chunkX, chunkZ, wx, ContinuousTerrainField.WaterLevel, wz, yaw, s, Colors.White, Colors.White);
                }
            }

            return;
        }

        if (bodyKind is not (PlanetBodyKind.Terrestrial or PlanetBodyKind.DesertWorld))
        {
            return;
        }

        Span<Vector3> tileOccupied = stackalloc Vector3[10];
        int tileOccupiedCount = 0;

        bool hasRiver = planetMap.HasRiver(canonicalCol, row);
        if (terrain == TerrainKind.Mountain)
        {
            if (bodyKind == PlanetBodyKind.Terrestrial &&
                (hasRiver || HasWaterNeighbor(dims, terrainSnapshot, canonicalCol, row)) &&
                (rng % 100u) < 42u)
            {
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                if (field.IsDryLand(wx, wz))
                {
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float s = 0.88f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.30f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    AddClusterEntry(chunks, BiomeClusterKind.MountainWaterfall, chunkX, chunkZ, wx, wy - 0.03f, wz, yaw, s, Colors.White, Colors.White);
                    tileOccupied[tileOccupiedCount++] = new Vector3(wx, wz, 0.36f * s);
                }
            }
            else if ((rng % 100u) < 48u)
            {
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                if (field.IsDryLand(wx, wz))
                {
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float s = 0.86f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.36f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    BiomeClusterKind cragKind = ((rng >> 4) & 3u) switch
                    {
                        0u => BiomeClusterKind.MountainJaggedPeakCluster,
                        1u => BiomeClusterKind.MountainTwinPeak,
                        2u => BiomeClusterKind.MountainHornSpire,
                        _ => BiomeClusterKind.MountainCliffRidge,
                    };
                    Color tint = bodyKind == PlanetBodyKind.DesertWorld ? Color.FromHtml("#D88E6E") : Colors.White;
                    AddClusterEntry(chunks, cragKind, chunkX, chunkZ, wx, wy - 0.04f, wz, yaw, s, tint, Colors.White);
                    tileOccupied[tileOccupiedCount++] = new Vector3(wx, wz, 0.40f * s);
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            return;
        }

        if (terrain == TerrainKind.Hills)
        {
            if (bodyKind == PlanetBodyKind.DesertWorld)
            {
                uint roll = rng % 100u;
                BiomeClusterKind kind = roll switch
                {
                    < 22u => BiomeClusterKind.DesertSandstoneMesa,
                    < 40u => BiomeClusterKind.DesertSandstoneTwinSpire,
                    < 56u => BiomeClusterKind.DesertSandstoneHogback,
                    < 70u => BiomeClusterKind.DesertRockArch,
                    < 86u => BiomeClusterKind.TerrestrialBoulderSlab,
                    _ => BiomeClusterKind.TerrestrialBoulderOutcrop,
                };
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                if (field.IsDryLand(wx, wz))
                {
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float s = 0.84f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.42f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    Color tint = kind is BiomeClusterKind.TerrestrialBoulderSlab or BiomeClusterKind.TerrestrialBoulderOutcrop
                        ? Color.FromHtml("#FFD8B8")
                        : Color.FromHtml("#F5C8A4");
                    AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, tint, Colors.White);
                    tileOccupied[tileOccupiedCount++] = new Vector3(wx, wz, 0.34f * s);
                }
            }
            else if (hasRiver && (rng % 100u) < 34u)
            {
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                if (field.IsDryLand(wx, wz))
                {
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float s = 0.85f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.28f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    AddClusterEntry(chunks, BiomeClusterKind.MountainWaterfall, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, Colors.White, Colors.White);
                    tileOccupied[tileOccupiedCount++] = new Vector3(wx, wz, 0.34f * s);
                }
            }
            else
            {
                int count = leaveCenterClear ? 1 : 2;
                for (int i = 0; i < count; i++)
                {
                    uint hHill = NextHash(rng ^ ((uint)i * 2654435761u));
                    float s = leaveCenterClear
                        ? 0.72f + (((hHill >> 16) & 0x3Fu) / 63.0f * 0.20f)
                        : 0.90f + (((hHill >> 16) & 0x3Fu) / 63.0f * 0.36f);
                    if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, hHill, i, count, leaveCenterClear, 0.26f * s, tileOccupied, ref tileOccupiedCount, out float wx, out float wz) ||
                        !field.IsDryLand(wx, wz))
                    {
                        continue;
                    }

                    uint hillRoll = (hHill >> 4) % 100u;
                    BiomeClusterKind hillKind = hillRoll switch
                    {
                        < 30u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        < 56u => BiomeClusterKind.TerrestrialBoulderSlab,
                        < 76u => BiomeClusterKind.TerrestrialBoulderErratic,
                        < 86u => BiomeClusterKind.AlpinePine,
                        < 94u => BiomeClusterKind.StoneAgeStoneCircle,
                        _ => BiomeClusterKind.StoneAgeDolmen,
                    };
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float yaw = ((hHill >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    AddClusterEntry(chunks, hillKind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, Colors.White, Colors.White);
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            return;
        }

        if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes)
        {
            if (!leaveCenterClear)
            {
                float patch = EvaluateClusterPatchDensity(hexCenter, field.WrapPeriodX, 0x44535254u);
                bool isDesertWorld = bodyKind == PlanetBodyKind.DesertWorld;
                uint roll = rng % 100u;
                BiomeClusterKind? kind;
                if (isDesertWorld)
                {
                    // On alien desert planets (Mars / AridFrontier), keep wide dune seas sweeping and cluster rocky mesas/outcrops organically (no Earth obelisks/ruins).
                    bool allowFormation = terrain == TerrainKind.Desert ? patch > 0.34f : patch > 0.56f;
                    kind = !allowFormation ? null : roll switch
                    {
                        < 18u => BiomeClusterKind.DesertSandstoneMesa,
                        < 32u => BiomeClusterKind.DesertSandstoneTwinSpire,
                        < 46u => BiomeClusterKind.DesertSandstoneHogback,
                        < 58u => BiomeClusterKind.DesertRockArch,
                        < 72u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        < 84u => BiomeClusterKind.TerrestrialBoulderSlab,
                        _ => null,
                    };
                }
                else
                {
                    kind = roll switch
                    {
                        < 14u => BiomeClusterKind.DesertSandstoneMesa,
                        < 26u => BiomeClusterKind.DesertSandstoneTwinSpire,
                        < 37u => BiomeClusterKind.DesertSandstoneHogback,
                        < 47u => BiomeClusterKind.DesertRockArch,
                        < 53u => BiomeClusterKind.DesertObeliskRuins,
                        < 58u => BiomeClusterKind.DesertRuinsColumns,
                        < 70u => BiomeClusterKind.DesertCactusCluster,
                        < 80u => BiomeClusterKind.DesertCactusClump,
                        _ => null,
                    };
                }

                if (kind is { } desertKind)
                {
                    float s = 0.80f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.48f);
                    Color tint = isDesertWorld
                        ? (desertKind is BiomeClusterKind.TerrestrialBoulderOutcrop or BiomeClusterKind.TerrestrialBoulderSlab
                            ? Color.FromHtml("#FFD8B8")
                            : Color.FromHtml("#F5C8A4"))
                        : Colors.White;
                    if (TryAddCenterClearedLandmark(chunks, desertKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, tint, Colors.White, out float lx, out float lz))
                    {
                        tileOccupied[tileOccupiedCount++] = new Vector3(lx, lz, 0.36f * s);
                    }
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            return;
        }

        if (terrain == TerrainKind.Oasis)
        {
            if (!leaveCenterClear)
            {
                uint roll = rng % 100u;
                BiomeClusterKind? kind = bodyKind == PlanetBodyKind.DesertWorld
                    ? roll switch
                    {
                        < 48u => BiomeClusterKind.DesertRockArch,
                        < 78u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        _ => null,
                    }
                    : roll switch
                    {
                        < 70u => BiomeClusterKind.OasisPalmGrove,
                        < 84u => BiomeClusterKind.DesertObeliskRuins,
                        < 92u => BiomeClusterKind.DesertRuinsColumns,
                        _ => null,
                    };
                if (kind is { } oasisKind)
                {
                    float s = 0.88f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.34f);
                    Color tint = bodyKind == PlanetBodyKind.DesertWorld ? Color.FromHtml("#D89E78") : Colors.White;
                    if (TryAddCenterClearedLandmark(chunks, oasisKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, tint, Colors.White, out float lx, out float lz))
                    {
                        tileOccupied[tileOccupiedCount++] = new Vector3(lx, lz, 0.36f * s);
                    }
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            return;
        }

        if (bodyKind == PlanetBodyKind.Terrestrial && terrain is TerrainKind.Grassland or TerrainKind.Plains)
        {
            if (!leaveCenterClear)
            {
                uint roll = rng % 100u;
                BiomeClusterKind? kind = terrain == TerrainKind.Grassland
                    ? roll switch
                    {
                        < 10u => BiomeClusterKind.GrasslandOakBroad1,
                        < 19u => BiomeClusterKind.GrasslandOakBroad2,
                        < 27u => BiomeClusterKind.GrasslandBirchOlive,
                        < 34u => BiomeClusterKind.GrasslandCypress,
                        < 39u => BiomeClusterKind.StoneAgeCampfire,
                        < 43u => BiomeClusterKind.StoneAgeHut,
                        < 46u => BiomeClusterKind.StoneAgeTent,
                        < 50u => BiomeClusterKind.AntiqueTempleRuins,
                        < 53u => BiomeClusterKind.AntiqueBrokenColumns,
                        < 56u => BiomeClusterKind.StoneAgeStoneCircle,
                        < 60u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        _ => null,
                    }
                    : roll switch
                    {
                        < 14u => BiomeClusterKind.SavannaAcacia,
                        < 22u => BiomeClusterKind.GrasslandBirchOlive,
                        < 28u => BiomeClusterKind.GrasslandOakBroad2,
                        < 33u => BiomeClusterKind.StoneAgeCampfire,
                        < 37u => BiomeClusterKind.StoneAgeTent,
                        < 41u => BiomeClusterKind.StoneAgeHut,
                        < 45u => BiomeClusterKind.AntiqueBrokenColumns,
                        < 48u => BiomeClusterKind.StoneAgeDolmen,
                        < 54u => BiomeClusterKind.TerrestrialBoulderSlab,
                        _ => null,
                    };
                if (kind is { } grassKind)
                {
                    float s = 0.88f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.34f);
                    if (TryAddCenterClearedLandmark(chunks, grassKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, Colors.White, Colors.White, out float lx, out float lz))
                    {
                        tileOccupied[tileOccupiedCount++] = new Vector3(lx, lz, 0.34f * s);
                    }
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            return;
        }

        if (bodyKind == PlanetBodyKind.Terrestrial && terrain == TerrainKind.Marsh)
        {
            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            return;
        }

        if (bodyKind == PlanetBodyKind.Terrestrial && terrain is TerrainKind.Tundra or TerrainKind.Snow or TerrainKind.Glacier)
        {
            if (!leaveCenterClear)
            {
                uint roll = rng % 100u;
                BiomeClusterKind? kind = terrain == TerrainKind.Tundra
                    ? roll switch
                    {
                        < 30u => BiomeClusterKind.TundraBorealPines,
                        < 46u => BiomeClusterKind.AlpinePine,
                        < 60u => BiomeClusterKind.TerrestrialBoulderErratic,
                        < 66u => BiomeClusterKind.StoneAgeStoneCircle,
                        _ => null,
                    }
                    : (roll < 20u ? BiomeClusterKind.CryoIceSpireCluster : roll < 34u ? BiomeClusterKind.AlpinePine : null);
                if (kind is { } coldKind)
                {
                    float s = 0.84f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.36f);
                    Color shadedCol = coldKind == BiomeClusterKind.CryoIceSpireCluster
                        ? Color.FromHtml("#CBEFFF")
                        : Colors.White;
                    if (TryAddCenterClearedLandmark(chunks, coldKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, shadedCol, Color.FromHtml("#70E0FF"), out float lx, out float lz))
                    {
                        tileOccupied[tileOccupiedCount++] = new Vector3(lx, lz, 0.34f * s);
                    }
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
        }
    }

    private static bool TryAddCenterClearedLandmark(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        BiomeClusterKind kind,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        int chunkX,
        int chunkZ,
        float rawScale,
        Color shadedCol,
        Color glowCol,
        out float outWx,
        out float outWz)
    {
        (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear: true);
        outWx = wx;
        outWz = wz;
        if (!field.IsDryLand(wx, wz))
        {
            return false;
        }

        float dx = wx - hexCenter.X;
        float dz = wz - hexCenter.Z;
        float distFromCenter = MathF.Sqrt((dx * dx) + (dz * dz));
        const float settlementClearRadius = 0.50f;
        float maxFootprint = distFromCenter - settlementClearRadius;
        if (maxFootprint <= 0.05f)
        {
            return false;
        }

        float baseRadius = kind switch
        {
            BiomeClusterKind.DesertSandstoneMesa or BiomeClusterKind.DesertSandstoneTwinSpire or BiomeClusterKind.DesertSandstoneHogback => 0.46f,
            BiomeClusterKind.DesertRockArch => 0.50f,
            BiomeClusterKind.DesertObeliskRuins or BiomeClusterKind.DesertRuinsColumns => 0.34f,
            BiomeClusterKind.DesertCactusCluster or BiomeClusterKind.DesertCactusClump => 0.32f,
            BiomeClusterKind.OasisPalmGrove => 0.50f,
            BiomeClusterKind.CryoIceSpireCluster => 0.44f,
            BiomeClusterKind.TundraBorealPines or BiomeClusterKind.AlpinePine => 0.34f,
            BiomeClusterKind.TerrestrialBoulderOutcrop or BiomeClusterKind.TerrestrialBoulderSlab or BiomeClusterKind.TerrestrialBoulderErratic => 0.36f,
            BiomeClusterKind.AncientStoneMonolith or BiomeClusterKind.StoneAgeStoneCircle or BiomeClusterKind.StoneAgeDolmen or BiomeClusterKind.AntiqueTempleRuins or BiomeClusterKind.AntiqueBrokenColumns => 0.38f,
            _ => 0.36f,
        };
        float safeScale = MathF.Min(rawScale, maxFootprint / baseRadius);
        if (safeScale < 0.30f)
        {
            return false;
        }

        float wy = field.SampleSurfaceHeight(wx, wz);
        float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
        AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.015f, wz, yaw, safeScale, shadedCol, glowCol);
        return true;
    }

    private static bool IsRenderedWaterFootprintClear(ContinuousTerrainField field, float wx, float wz, float radius)
    {
        if (field.IsDryLand(wx, wz))
        {
            return false;
        }

        const int probes = 8;
        for (int i = 0; i < probes; i++)
        {
            float a = MathF.Tau * i / probes;
            if (field.IsDryLand(wx + (MathF.Cos(a) * radius), wz + (MathF.Sin(a) * radius)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasDryLandNeighbor(
        TerrainKind[] terrainSnapshot,
        HexMapDimensions dims,
        int col,
        int row)
    {
        HexCoord coord = HexCoord.FromOffset(col, row);
        for (int d = 0; d < 6; d++)
        {
            if (dims.TryResolveNeighbor(coord, (HexDirection)d, out HexCoord neighbor))
            {
                (int nCol, int nRow) = neighbor.ToOffset();
                if (!terrainSnapshot[(nRow * dims.Width) + nCol].IsWaterTerrain())
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasWaterNeighbor(
        HexMapDimensions dims,
        TerrainKind[] terrainSnapshot,
        int col,
        int row)
    {
        HexCoord coord = HexCoord.FromOffset(col, row);
        for (int d = 0; d < 6; d++)
        {
            if (dims.TryResolveNeighbor(coord, (HexDirection)d, out HexCoord neighbor))
            {
                (int nCol, int nRow) = neighbor.ToOffset();
                if (terrainSnapshot[(nRow * dims.Width) + nCol].IsWaterTerrain())
                {
                    return true;
                }
            }
        }

        return false;
    }
}
