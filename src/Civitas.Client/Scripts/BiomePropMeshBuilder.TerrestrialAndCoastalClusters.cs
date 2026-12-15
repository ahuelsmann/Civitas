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

        bool hasRiver = planetMap.HasRiver(canonicalCol, row);
        if (terrain == TerrainKind.Mountain)
        {
            if (bodyKind == PlanetBodyKind.Terrestrial &&
                (hasRiver || HasWaterNeighbor(dims, terrainSnapshot, canonicalCol, row)) &&
                (rng % 100u) < 46u)
            {
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                if (field.IsDryLand(wx, wz))
                {
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float s = 0.88f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.30f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    AddClusterEntry(chunks, BiomeClusterKind.MountainWaterfall, chunkX, chunkZ, wx, wy - 0.03f, wz, yaw, s, Colors.White, Colors.White);
                }
            }
            else if ((rng % 100u) < 42u)
            {
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                if (field.IsDryLand(wx, wz))
                {
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float s = 0.86f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.36f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    Color tint = bodyKind == PlanetBodyKind.DesertWorld ? Color.FromHtml("#D88E6E") : Colors.White;
                    AddClusterEntry(chunks, BiomeClusterKind.MountainJaggedPeakCluster, chunkX, chunkZ, wx, wy - 0.04f, wz, yaw, s, tint, Colors.White);
                }
            }

            return;
        }

        if (terrain == TerrainKind.Hills)
        {
            if (bodyKind == PlanetBodyKind.DesertWorld)
            {
                uint roll = rng % 100u;
                BiomeClusterKind kind = roll < 38u
                    ? BiomeClusterKind.DesertSandstoneMesa
                    : roll < 60u
                        ? BiomeClusterKind.DesertRockArch
                        : BiomeClusterKind.TerrestrialBoulderOutcrop;
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                if (field.IsDryLand(wx, wz))
                {
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float s = 0.86f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.34f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    Color tint = kind == BiomeClusterKind.TerrestrialBoulderOutcrop ? Color.FromHtml("#9E5438") : Colors.White;
                    AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, tint, Colors.White);
                }
            }
            else if (hasRiver && (rng % 100u) < 38u)
            {
                (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
                if (field.IsDryLand(wx, wz))
                {
                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float s = 0.85f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.28f);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    AddClusterEntry(chunks, BiomeClusterKind.MountainWaterfall, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, Colors.White, Colors.White);
                }
            }
            else
            {
                int count = leaveCenterClear ? 1 : 2;
                Span<Vector3> hillOccupied = stackalloc Vector3[4];
                int hillOccupiedCount = 0;
                for (int i = 0; i < count; i++)
                {
                    rng = NextHash(rng ^ ((uint)i * 2654435761u));
                    float s = leaveCenterClear
                        ? 0.65f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.18f)
                        : 0.84f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.38f);
                    if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, i, count, leaveCenterClear, 0.25f * s, hillOccupied, ref hillOccupiedCount, out float wx, out float wz))
                    {
                        continue;
                    }
                    if (!field.IsDryLand(wx, wz))
                    {
                        continue;
                    }

                    float wy = field.SampleSurfaceHeight(wx, wz);
                    float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
                    AddClusterEntry(chunks, BiomeClusterKind.TerrestrialBoulderOutcrop, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, Color.FromHtml("#837D73"), Colors.White);
                }
            }

            return;
        }

        if (leaveCenterClear)
        {
            return;
        }

        if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes)
        {
            uint roll = rng % 100u;
            BiomeClusterKind? kind = roll switch
            {
                < 20u => BiomeClusterKind.DesertSandstoneMesa,
                < 32u => BiomeClusterKind.DesertRockArch,
                < 40u => BiomeClusterKind.DesertObeliskRuins,
                < 62u when bodyKind == PlanetBodyKind.Terrestrial => BiomeClusterKind.DesertCactusCluster,
                _ => null,
            };

            if (kind is { } desertKind)
            {
                float s = 0.84f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.36f);
                AddCenterClearedLandmark(chunks, desertKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, Colors.White, Colors.White);
            }

            return;
        }

        if (terrain == TerrainKind.Oasis)
        {
            uint roll = rng % 100u;
            BiomeClusterKind? kind = roll < 74u
                ? BiomeClusterKind.OasisPalmGrove
                : roll < 88u
                    ? BiomeClusterKind.DesertObeliskRuins
                    : null;
            if (kind is { } oasisKind)
            {
                float s = 0.88f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.34f);
                AddCenterClearedLandmark(chunks, oasisKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, Colors.White, Colors.White);
            }

            return;
        }

        if (bodyKind == PlanetBodyKind.Terrestrial && terrain is TerrainKind.Grassland or TerrainKind.Plains)
        {
            uint roll = rng % 100u;
            BiomeClusterKind? kind = roll switch
            {
                < 6u => BiomeClusterKind.WoodenWindmill,
                < 30u => BiomeClusterKind.GrasslandFloweringGrove,
                < 38u => BiomeClusterKind.AncientStoneMonolith,
                _ => null,
            };
            if (kind is { } grassKind)
            {
                float s = grassKind == BiomeClusterKind.WoodenWindmill
                    ? 0.86f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.20f)
                    : 0.82f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.34f);
                Color shadedCol = grassKind == BiomeClusterKind.AncientStoneMonolith
                    ? Color.FromHtml("#9B9587")
                    : Colors.White;
                Color glowCol = grassKind == BiomeClusterKind.AncientStoneMonolith
                    ? Color.FromHtml("#4CE0E8")
                    : Colors.White;
                AddCenterClearedLandmark(chunks, grassKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, shadedCol, glowCol);
            }

            return;
        }

        if (bodyKind == PlanetBodyKind.Terrestrial && terrain is TerrainKind.Tundra or TerrainKind.Snow or TerrainKind.Glacier)
        {
            uint roll = rng % 100u;
            BiomeClusterKind? kind = terrain == TerrainKind.Tundra
                ? (roll < 48u ? BiomeClusterKind.TundraBorealPines : roll < 64u ? BiomeClusterKind.TerrestrialBoulderOutcrop : null)
                : (roll < 20u ? BiomeClusterKind.CryoIceSpireCluster : roll < 32u ? BiomeClusterKind.TundraBorealPines : null);
            if (kind is { } coldKind)
            {
                float s = 0.84f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.36f);
                Color shadedCol = coldKind == BiomeClusterKind.CryoIceSpireCluster
                    ? Color.FromHtml("#CBEFFF")
                    : coldKind == BiomeClusterKind.TerrestrialBoulderOutcrop
                        ? Color.FromHtml("#7F8890")
                        : Colors.White;
                AddCenterClearedLandmark(chunks, coldKind, field, hexCenter, hexRadius, tileBaseAngle, rng, chunkX, chunkZ, s, shadedCol, Color.FromHtml("#70E0FF"));
            }
        }
    }

    private static void AddCenterClearedLandmark(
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
        Color glowCol)
    {
        (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear: true);
        if (!field.IsDryLand(wx, wz))
        {
            return;
        }

        float dx = wx - hexCenter.X;
        float dz = wz - hexCenter.Z;
        float distFromCenter = MathF.Sqrt((dx * dx) + (dz * dz));
        const float settlementClearRadius = 0.50f;
        float maxFootprint = distFromCenter - settlementClearRadius;
        if (maxFootprint <= 0.05f)
        {
            return;
        }

        float baseRadius = kind switch
        {
            BiomeClusterKind.DesertSandstoneMesa => 0.50f,
            BiomeClusterKind.DesertRockArch => 0.54f,
            BiomeClusterKind.DesertObeliskRuins => 0.36f,
            BiomeClusterKind.DesertCactusCluster => 0.34f,
            BiomeClusterKind.OasisPalmGrove => 0.50f,
            BiomeClusterKind.CryoIceSpireCluster => 0.44f,
            BiomeClusterKind.TundraBorealPines => 0.36f,
            BiomeClusterKind.TerrestrialBoulderOutcrop => 0.40f,
            BiomeClusterKind.AncientStoneMonolith => 0.44f,
            BiomeClusterKind.GrasslandFloweringGrove => 0.35f,
            BiomeClusterKind.WoodenWindmill => 0.41f,
            _ => 0.44f,
        };
        float safeScale = MathF.Min(rawScale, maxFootprint / baseRadius);
        if (safeScale < 0.28f)
        {
            return;
        }

        float wy = field.SampleSurfaceHeight(wx, wz);
        float yaw = ((rng >> 8) & 0xFFu) / 255.0f * MathF.Tau;
        AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.015f, wz, yaw, safeScale, shadedCol, glowCol);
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
