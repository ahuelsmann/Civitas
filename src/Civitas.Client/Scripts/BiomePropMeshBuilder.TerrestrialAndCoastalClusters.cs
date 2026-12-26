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
                else if (roll < 58u && bodyKind != PlanetBodyKind.Terrestrial)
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
                else if (roll < 24u && bodyKind != PlanetBodyKind.Terrestrial)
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
            else if (terrain == TerrainKind.Ocean && bodyKind != PlanetBodyKind.Terrestrial && (rng % 100u) < 3u)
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
                    float s = 0.86f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.34f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    Color tint = kind is BiomeClusterKind.TerrestrialBoulderSlab or BiomeClusterKind.TerrestrialBoulderOutcrop
                        ? Color.FromHtml("#B86B4A")
                        : Colors.White;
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
                        < 28u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        < 48u => BiomeClusterKind.TerrestrialBoulderSlab,
                        < 64u => BiomeClusterKind.TerrestrialBoulderErratic,
                        < 86u => BiomeClusterKind.AlpinePine,
                        < 94u => BiomeClusterKind.StoneAgeStoneCircle,
                        _ => BiomeClusterKind.StoneAgeDolmen,
                    };
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float yaw = ((hHill >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    Color hillTint = hillKind switch
                    {
                        BiomeClusterKind.AlpinePine => Color.FromHtml("#4A5C48"),
                        BiomeClusterKind.StoneAgeStoneCircle or BiomeClusterKind.StoneAgeDolmen => Color.FromHtml("#6E746C"),
                        _ => Color.FromHtml("#7B827C"),
                    };
                    AddClusterEntry(chunks, hillKind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, hillTint, Colors.White);
                }

                if (bodyKind == PlanetBodyKind.Terrestrial)
                {
                    TryAddNordicWildlifeCluster(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng ^ 0x57415634u, leaveCenterClear, terrain, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            return;
        }

        if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes)
        {
            if (!leaveCenterClear)
            {
                uint roll = rng % 100u;
                BiomeClusterKind? kind = bodyKind == PlanetBodyKind.Terrestrial
                    ? roll switch
                    {
                        < 10u => BiomeClusterKind.DesertSandstoneMesa,
                        < 16u => BiomeClusterKind.DesertRockArch,
                        < 28u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        _ => null,
                    }
                    : roll switch
                    {
                        < 14u => BiomeClusterKind.DesertSandstoneMesa,
                        < 26u => BiomeClusterKind.DesertSandstoneTwinSpire,
                        < 37u => BiomeClusterKind.DesertSandstoneHogback,
                        < 47u => BiomeClusterKind.DesertRockArch,
                        < 53u => BiomeClusterKind.DesertObeliskRuins,
                        < 58u => BiomeClusterKind.DesertRuinsColumns,
                        _ => null,
                    };

                if (kind is { } desertKind)
                {
                    float s = 0.88f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.38f);
                    if (TryAddCenterClearedLandmark(chunks, desertKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, Colors.White, Colors.White, out float lx, out float lz))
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
                BiomeClusterKind? kind = bodyKind == PlanetBodyKind.Terrestrial
                    ? (roll < 72u ? BiomeClusterKind.OasisPalmGrove : null)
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
                    if (TryAddCenterClearedLandmark(chunks, oasisKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, Colors.White, Colors.White, out float lx, out float lz))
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
                        < 3u => BiomeClusterKind.StoneAgeCampfire,
                        < 5u => BiomeClusterKind.StoneAgeHut,
                        < 7u => BiomeClusterKind.StoneAgeTent,
                        < 14u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        < 30u => BiomeClusterKind.AlpinePine,
                        _ => null,
                    }
                    : roll switch
                    {
                        < 3u => BiomeClusterKind.StoneAgeCampfire,
                        < 5u => BiomeClusterKind.StoneAgeTent,
                        < 7u => BiomeClusterKind.StoneAgeHut,
                        < 14u => BiomeClusterKind.TerrestrialBoulderOutcrop,
                        < 26u => BiomeClusterKind.AlpinePine,
                        _ => null,
                    };
                if (kind is { } grassKind)
                {
                    float s = 0.88f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.34f);
                    Color grassPropTint = grassKind switch
                    {
                        BiomeClusterKind.AlpinePine => Color.FromHtml("#4A5C48"),
                        BiomeClusterKind.StoneAgeHut or BiomeClusterKind.StoneAgeTent or BiomeClusterKind.StoneAgeCampfire => Color.FromHtml("#5B634E"),
                        _ => Color.FromHtml("#787E74"),
                    };
                    if (TryAddCenterClearedLandmark(chunks, grassKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, grassPropTint, Colors.White, out float lx, out float lz))
                    {
                        tileOccupied[tileOccupiedCount++] = new Vector3(lx, lz, 0.34f * s);
                    }
                }
            }

            TryAddNordicWildlifeCluster(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng ^ 0x57415634u, leaveCenterClear, terrain, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            return;
        }

        if (bodyKind == PlanetBodyKind.Terrestrial && terrain == TerrainKind.Forest)
        {
            TryAddNordicWildlifeCluster(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng ^ 0x57415634u, leaveCenterClear, terrain, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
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
                    : (roll < 16u ? BiomeClusterKind.AlpinePine : null);
                if (kind is { } coldKind)
                {
                    float s = 0.84f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.36f);
                    Color coldTint = coldKind is BiomeClusterKind.TundraBorealPines or BiomeClusterKind.AlpinePine
                        ? Color.FromHtml("#4A5C48")
                        : Color.FromHtml("#78807D");
                    if (TryAddCenterClearedLandmark(chunks, coldKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, coldTint, Colors.White, out float lx, out float lz))
                    {
                        tileOccupied[tileOccupiedCount++] = new Vector3(lx, lz, 0.34f * s);
                    }
                }
            }

            AddCompanionMicroScatter(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, terrain, bodyKind, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            if (terrain == TerrainKind.Tundra)
            {
                TryAddNordicWildlifeCluster(chunks, field, hexCenter, hexRadius, tileBaseAngle, rng ^ 0x57415634u, leaveCenterClear, terrain, chunkX, chunkZ, tileOccupied, ref tileOccupiedCount);
            }
        }
    }

    private static void TryAddNordicWildlifeCluster(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        TerrainKind terrain,
        int chunkX,
        int chunkZ,
        Span<Vector3> tileOccupied,
        ref int tileOccupiedCount)
    {
        if (leaveCenterClear)
        {
            return;
        }

        uint roll = (rng >> 5) % 100u;
        (BiomeClusterKind Kind, int Count)? pick = terrain switch
        {
            TerrainKind.Forest => roll switch
            {
                < 11u => (BiomeClusterKind.NordicWildlifeStag, (rng & 1u) == 0u ? 2 : 1),
                < 18u => (BiomeClusterKind.NordicWildlifeWolf, (rng & 1u) == 0u ? 2 : 1),
                < 24u => (BiomeClusterKind.NordicWildlifeBear, 1),
                _ => null,
            },
            TerrainKind.Hills => roll switch
            {
                < 8u => (BiomeClusterKind.NordicWildlifeBear, 1),
                < 14u => (BiomeClusterKind.NordicWildlifeWolf, (rng & 1u) == 0u ? 2 : 1),
                < 19u => (BiomeClusterKind.NordicWildlifeStag, 1),
                _ => null,
            },
            TerrainKind.Grassland or TerrainKind.Plains => roll switch
            {
                < 7u => (BiomeClusterKind.NordicWildlifeStag, (rng & 1u) == 0u ? 2 : 1),
                < 11u => (BiomeClusterKind.NordicWildlifeWolf, 1),
                _ => null,
            },
            TerrainKind.Tundra => roll switch
            {
                < 9u => (BiomeClusterKind.NordicWildlifeWolf, (rng & 1u) == 0u ? 2 : 1),
                < 15u => (BiomeClusterKind.NordicWildlifeBear, 1),
                _ => null,
            },
            _ => null,
        };

        if (pick is not { } wildlife)
        {
            return;
        }

        for (int i = 0; i < wildlife.Count; i++)
        {
            uint h = NextHash(rng ^ ((uint)(i + 7) * 2654435761u));
            float s = 0.90f + (((h >> 16) & 0x3Fu) / 63.0f * 0.22f);
            if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, h, i, wildlife.Count, leaveCenterClear: false, 0.24f * s, tileOccupied, ref tileOccupiedCount, out float wx, out float wz) ||
                !field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            float yaw = ((h >> 8) & 0xFFu) / 255.0f * MathF.Tau;
            AddClusterEntry(chunks, wildlife.Kind, chunkX, chunkZ, wx, wy - 0.008f, wz, yaw, s, Colors.White, Colors.White);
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
