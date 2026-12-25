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

        bool isSolMars = archetype == PlanetVisualArchetype.Mars;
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
            else if ((rng % 100u) < (isSolMars ? 22u : 34u))
            {
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                float s = isSolMars
                    ? 0.96f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.34f)
                    : bodyKind == PlanetBodyKind.DesertWorld
                        ? 1.02f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.42f)
                        : 0.84f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.30f);
                float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                if (field.IsDryLand(wx, wz) &&
                    TryResolveGroundedElevation(field, wx, wz, 0.72f * s, yaw, 0.48f, out float wy))
                {
                    BiomeClusterKind cragKind = ((rng >> 4) & 3u) switch
                    {
                        0u => BiomeClusterKind.MountainJaggedPeakCluster,
                        1u => BiomeClusterKind.MountainTwinPeak,
                        2u => BiomeClusterKind.MountainCliffRidge,
                        _ => BiomeClusterKind.MountainCliffRidge,
                    };
                    Color tint = isSolMars
                        ? Color.FromHtml("#C98C6B")
                        : bodyKind == PlanetBodyKind.DesertWorld
                            ? Color.FromHtml("#C8A894")
                            : Colors.White;
                    AddClusterEntry(chunks, cragKind, chunkX, chunkZ, wx, wy - 0.05f, wz, yaw, s, tint, Colors.White);
                    tileOccupied[tileOccupiedCount++] = new Vector3(wx, wz, 0.42f * s);
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount, archetype);
            return;
        }

        if (terrain == TerrainKind.Hills)
        {
            if (isSolMars)
            {
                uint roll = rng % 100u;
                if (roll < 34u)
                {
                    BiomeClusterKind kind = roll switch
                    {
                        < 14u => BiomeClusterKind.DesertSandstoneMesa,
                        < 23u => BiomeClusterKind.DesertRockArch,
                        < 30u => BiomeClusterKind.TerrestrialBoulderSlab,
                        _ => BiomeClusterKind.TerrestrialBoulderOutcrop,
                    };
                    (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                    float s = 0.94f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.36f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    (float probeR, float slopeLimit, float inset) = ResolveClusterGroundingSpec(kind, s);
                    if (field.IsDryLand(wx, wz) &&
                        TryResolveGroundedElevation(field, wx, wz, probeR, yaw, slopeLimit, out float wy))
                    {
                        Color tint = kind is BiomeClusterKind.TerrestrialBoulderSlab or BiomeClusterKind.TerrestrialBoulderOutcrop
                            ? Color.FromHtml("#E2BA9E")
                            : Color.FromHtml("#EED0BA");
                        AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - inset, wz, yaw, s, tint, Colors.White);
                        tileOccupied[tileOccupiedCount++] = new Vector3(wx, wz, 0.36f * s);
                    }
                }
            }
            else if (bodyKind == PlanetBodyKind.DesertWorld)
            {
                uint roll = rng % 100u;
                BiomeClusterKind kind = roll switch
                {
                    < 24u => BiomeClusterKind.DesertSandstoneMesa,
                    < 44u => BiomeClusterKind.DesertSandstoneTwinSpire,
                    < 62u => BiomeClusterKind.DesertSandstoneHogback,
                    < 76u => BiomeClusterKind.DesertRockArch,
                    < 90u => BiomeClusterKind.TerrestrialBoulderSlab,
                    _ => BiomeClusterKind.TerrestrialBoulderOutcrop,
                };
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                float s = 0.96f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.46f);
                float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                (float probeR, float slopeLimit, float inset) = ResolveClusterGroundingSpec(kind, s);
                if (field.IsDryLand(wx, wz) &&
                    TryResolveGroundedElevation(field, wx, wz, probeR, yaw, slopeLimit, out float wy))
                {
                    Color tint = kind is BiomeClusterKind.TerrestrialBoulderSlab or BiomeClusterKind.TerrestrialBoulderOutcrop
                        ? Color.FromHtml("#B88F76")
                        : Color.FromHtml("#D4B8A4");
                    AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - inset, wz, yaw, s, tint, Colors.White);
                    tileOccupied[tileOccupiedCount++] = new Vector3(wx, wz, 0.36f * s);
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
                    int prevOccupiedCount = tileOccupiedCount;
                    if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, hHill, i, count, leaveCenterClear, 0.26f * s, tileOccupied, ref tileOccupiedCount, out float wx, out float wz) ||
                        !field.IsDryLand(wx, wz))
                    {
                        tileOccupiedCount = prevOccupiedCount;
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
                    float yaw = ((hHill >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    (float hillProbeR, float hillSlopeLimit, float hillInset) = ResolveClusterGroundingSpec(hillKind, s);
                    if (TryResolveGroundedElevation(field, wx, wz, hillProbeR, yaw, maxSlopeDelta: hillSlopeLimit, out float wy))
                    {
                        AddClusterEntry(chunks, hillKind, chunkX, chunkZ, wx, wy - hillInset, wz, yaw, s, Colors.White, Colors.White);
                    }
                    else
                    {
                        tileOccupiedCount = prevOccupiedCount;
                    }
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount, archetype);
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
                if (isSolMars)
                {
                    // Keep Mars dune seas & plains calm and breathable; place only sparse, well-spaced mesas/arches on rocky desert pockets.
                    bool allowFormation = terrain == TerrainKind.Desert && patch > 0.80f && roll < 18u;
                    kind = !allowFormation ? null : (roll < 11u ? BiomeClusterKind.DesertSandstoneMesa : BiomeClusterKind.DesertRockArch);
                }
                else if (isDesertWorld)
                {
                    bool allowFormation = terrain == TerrainKind.Desert ? patch > 0.56f : patch > 0.72f;
                    kind = !allowFormation ? null : roll switch
                    {
                        < 32u => BiomeClusterKind.DesertSandstoneMesa,
                        < 56u => BiomeClusterKind.DesertSandstoneTwinSpire,
                        < 78u => BiomeClusterKind.DesertSandstoneHogback,
                        < 94u => BiomeClusterKind.DesertRockArch,
                        _ => null,
                    };
                }
                else
                {
                    float hamada = ContinuousTerrainField.EvaluateEarthDesertPlateauFactor(hexCenter.X, hexCenter.Z, field.WrapPeriodX);
                    if (hamada > 0.34f)
                    {
                        kind = roll switch
                        {
                            < 26u => BiomeClusterKind.DesertSandstoneMesa,
                            < 48u => BiomeClusterKind.DesertSandstoneTwinSpire,
                            < 68u => BiomeClusterKind.DesertSandstoneHogback,
                            < 82u => BiomeClusterKind.DesertRockArch,
                            < 92u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                            _ => null,
                        };
                    }
                    else
                    {
                        kind = roll switch
                        {
                            < 6u => BiomeClusterKind.DesertObeliskRuins,
                            < 11u => BiomeClusterKind.DesertRuinsColumns,
                            < 26u => BiomeClusterKind.DesertCactusCluster,
                            < 38u => BiomeClusterKind.DesertCactusClump,
                            _ => null,
                        };
                    }
                }

                if (kind is { } desertKind)
                {
                    float s = isDesertWorld
                        ? 1.02f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.50f)
                        : 0.86f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.52f);
                    Color tint = isSolMars
                        ? (desertKind is BiomeClusterKind.TerrestrialBoulderOutcrop or BiomeClusterKind.TerrestrialBoulderSlab
                            ? Color.FromHtml("#E2BA9E")
                            : Color.FromHtml("#EED0BA"))
                        : isDesertWorld
                            ? (desertKind is BiomeClusterKind.TerrestrialBoulderOutcrop or BiomeClusterKind.TerrestrialBoulderSlab
                                ? Color.FromHtml("#B88F76")
                                : Color.FromHtml("#D4B8A4"))
                            : (desertKind is BiomeClusterKind.DesertSandstoneMesa or BiomeClusterKind.DesertSandstoneHogback or BiomeClusterKind.DesertSandstoneTwinSpire or BiomeClusterKind.DesertRockArch or BiomeClusterKind.TerrestrialBoulderOutcrop
                                ? Color.FromHtml("#DB9E78")
                                : Colors.White);
                    if (TryAddCenterClearedLandmark(chunks, desertKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, tint, Colors.White, out float lx, out float lz))
                    {
                        tileOccupied[tileOccupiedCount++] = new Vector3(lx, lz, 0.36f * s);
                    }
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount, archetype);
            return;
        }

        if (terrain == TerrainKind.Oasis)
        {
            if (!leaveCenterClear)
            {
                uint roll = rng % 100u;
                BiomeClusterKind? kind = isSolMars
                    ? roll switch
                    {
                        < 22u => BiomeClusterKind.DesertRockArch,
                        < 38u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        _ => null,
                    }
                    : bodyKind == PlanetBodyKind.DesertWorld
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
                    Color tint = isSolMars
                        ? Color.FromHtml("#EED0BA")
                        : bodyKind == PlanetBodyKind.DesertWorld
                            ? Color.FromHtml("#D89E78")
                            : Colors.White;
                    if (TryAddCenterClearedLandmark(chunks, oasisKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, tint, Colors.White, out float lx, out float lz))
                    {
                        tileOccupied[tileOccupiedCount++] = new Vector3(lx, lz, 0.36f * s);
                    }
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount, archetype);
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

        float baseRadius = ResolveClusterBaseRadius(kind);
        float safeScale = MathF.Min(rawScale, maxFootprint / baseRadius);
        if (safeScale < 0.30f)
        {
            return false;
        }

        float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
        (float footprintProbeR, float slopeLimit, float inset) = ResolveClusterGroundingSpec(kind, safeScale);
        if (!TryResolveGroundedElevation(field, wx, wz, footprintProbeR, yaw, slopeLimit, out float groundedY))
        {
            return false;
        }

        AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, groundedY - inset, wz, yaw, safeScale, shadedCol, glowCol);
        return true;
    }

    private static float ResolveClusterBaseRadius(BiomeClusterKind kind) => kind switch
    {
        BiomeClusterKind.DesertSandstoneMesa => 0.74f,
        BiomeClusterKind.DesertSandstoneHogback => 0.61f,
        BiomeClusterKind.DesertRockArch => 0.54f,
        BiomeClusterKind.DesertSandstoneTwinSpire => 0.44f,
        BiomeClusterKind.DesertObeliskRuins or BiomeClusterKind.DesertRuinsColumns => 0.36f,
        BiomeClusterKind.DesertCactusCluster or BiomeClusterKind.DesertCactusClump => 0.34f,
        BiomeClusterKind.OasisPalmGrove => 0.52f,
        BiomeClusterKind.CryoIceSpireCluster => 0.46f,
        BiomeClusterKind.TundraBorealPines or BiomeClusterKind.AlpinePine => 0.38f,
        BiomeClusterKind.TerrestrialBoulderOutcrop or BiomeClusterKind.TerrestrialBoulderSlab or BiomeClusterKind.TerrestrialBoulderErratic => 0.38f,
        BiomeClusterKind.StoneAgeStoneCircle or BiomeClusterKind.StoneAgeDolmen => 0.38f,
        BiomeClusterKind.AncientStoneMonolith or BiomeClusterKind.AntiqueTempleRuins or BiomeClusterKind.AntiqueBrokenColumns => 0.42f,
        _ => 0.42f,
    };

    private static (float ProbeRadius, float MaxSlopeDelta, float Inset) ResolveClusterGroundingSpec(
        BiomeClusterKind kind,
        float scale)
    {
        float baseRadius = ResolveClusterBaseRadius(kind);
        return kind switch
        {
            BiomeClusterKind.StoneAgeStoneCircle or BiomeClusterKind.StoneAgeDolmen =>
                (baseRadius * scale, 0.028f * scale, 0.015f * scale),
            BiomeClusterKind.TerrestrialBoulderOutcrop or BiomeClusterKind.TerrestrialBoulderSlab or BiomeClusterKind.TerrestrialBoulderErratic or BiomeClusterKind.AlpinePine or BiomeClusterKind.TundraBorealPines =>
                (baseRadius * scale, 0.065f * scale, 0.022f * scale),
            _ => (baseRadius * scale, 0.32f * scale, 0.030f * scale),
        };
    }

    private static bool TryResolveGroundedElevation(
        ContinuousTerrainField field,
        float wx,
        float wz,
        float probeRadius,
        float yaw,
        float maxSlopeDelta,
        out float groundedY)
    {
        float minY = field.SampleSurfaceHeight(wx, wz);
        float maxY = minY;
        if (probeRadius > 0.02f)
        {
            // Match Godot Basis.Identity.Rotated(Vector3.Up, yaw) on XZ:
            // rotated = (lx * cos + lz * sin, -lx * sin + lz * cos).
            const int probeCount = 8;
            for (int ring = 1; ring <= 2; ring++)
            {
                float r = probeRadius * (ring * 0.5f);
                for (int i = 0; i < probeCount; i++)
                {
                    float localAngle = i * (MathF.Tau / probeCount);
                    float lx = MathF.Cos(localAngle) * r;
                    float lz = MathF.Sin(localAngle) * r;
                    float cosY = MathF.Cos(yaw);
                    float sinY = MathF.Sin(yaw);
                    float px = wx + (lx * cosY) + (lz * sinY);
                    float pz = wz - (lx * sinY) + (lz * cosY);
                    if (!field.IsDryLand(px, pz))
                    {
                        groundedY = minY;
                        return false;
                    }

                    float py = field.SampleSurfaceHeight(px, pz);
                    if (py < minY) minY = py;
                    if (py > maxY) maxY = py;
                }
            }
        }

        groundedY = minY;
        return (maxY - minY) <= maxSlopeDelta;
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
