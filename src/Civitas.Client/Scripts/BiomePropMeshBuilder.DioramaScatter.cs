using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static void AddCompanionMicroScatter(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        TerrainKind terrain,
        PlanetBodyKind bodyKind,
        int chunkX,
        int chunkZ,
        Span<Vector3> occupied,
        ref int occupiedCount)
    {
        if (bodyKind is not (PlanetBodyKind.Terrestrial or PlanetBodyKind.DesertWorld))
        {
            return;
        }

        int scatterCount = ResolveScatterCount(terrain, leaveCenterClear, rng);
        for (int i = 0; i < scatterCount; i++)
        {
            uint s = NextHash(rng ^ ((uint)(i + 7) * 0x9E3779B9u));
            BiomeClusterKind? scatterKind = ResolveCompanionScatterKind(terrain, bodyKind, s, out Color tint, out float baseScale);
            if (scatterKind is not { } kind)
            {
                continue;
            }

            float scale = baseScale * (0.78f + (((s >> 16) & 0x3Fu) / 63.0f * 0.44f));
            float footprint = 0.14f * scale;
            if (!TrySampleScatterCoords(hexCenter, hexRadius, tileBaseAngle, s, i, scatterCount, leaveCenterClear, footprint, occupied, ref occupiedCount, out float wx, out float wz))
            {
                continue;
            }

            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            if (wy > 0.92f)
            {
                continue;
            }

            float yaw = ((s >> 8) & 0xFFu) / 255.0f * MathF.Tau;
            AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.012f, wz, yaw, scale, tint, Colors.White);
        }
    }

    private static int ResolveScatterCount(TerrainKind terrain, bool leaveCenterClear, uint rng)
    {
        int maxCount = terrain switch
        {
            TerrainKind.Oasis => 2,
            TerrainKind.Desert => 2,
            TerrainKind.DesertDunes => 1,
            TerrainKind.Mountain => 2,
            TerrainKind.Marsh => 2,
            _ => 0,
        };

        if (maxCount == 0)
        {
            return 0;
        }

        if (leaveCenterClear)
        {
            return Math.Min(2, maxCount);
        }

        return Math.Max(1, maxCount - (int)(rng % 2u));
    }

    private static BiomeClusterKind? ResolveCompanionScatterKind(
        TerrainKind terrain,
        PlanetBodyKind bodyKind,
        uint hash,
        out Color tint,
        out float baseScale)
    {
        uint roll = hash % 100u;
        float shade = 0.90f + (((hash >> 12) & 0x1Fu) / 31.0f * 0.18f);
        tint = new Color(shade, shade * 1.02f, shade * 0.96f);
        baseScale = 0.95f;

        if (bodyKind == PlanetBodyKind.DesertWorld)
        {
            return null;
        }

        switch (terrain)
        {
            case TerrainKind.Desert:
            case TerrainKind.DesertDunes:
                tint = new Color(shade * 1.04f, shade * 0.96f, shade * 0.88f);
                baseScale = 0.92f;
                return roll < 50u ? BiomeClusterKind.DesertScrubScatter : null;

            case TerrainKind.Oasis:
                baseScale = 1.05f;
                return roll < 65u ? BiomeClusterKind.OasisReedsScatter : null;

            case TerrainKind.Mountain:
                baseScale = 0.85f;
                return roll < 38u ? BiomeClusterKind.AlpinePine : null;

            case TerrainKind.Marsh:
                baseScale = 1.02f;
                return roll < 60u ? BiomeClusterKind.OasisReedsScatter : BiomeClusterKind.ForestFernScatter;

            default:
                return null;
        }
    }

    private static bool TrySampleScatterCoords(
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        int index,
        int total,
        bool leaveCenterClear,
        float footprintRadius,
        Span<Vector3> occupied,
        ref int occupiedCount,
        out float wx,
        out float wz)
    {
        if (leaveCenterClear)
        {
            int cornerStart = (int)((rng >> 2) % 6u);
            int cornerIdx = (cornerStart + (index * 2)) % 6;
            float cornerAngle = (-MathF.PI * 0.5f) + (cornerIdx * (MathF.Tau / 6.0f));
            float cornerJitter = ((((rng >> 14) & 0xFFu) / 255.0f) - 0.5f) * 0.22f;
            float cornerR = hexRadius * (0.64f + ((((rng >> 8) & 0x3Fu) / 63.0f) * 0.14f));
            wx = hexCenter.X + (MathF.Cos(cornerAngle + cornerJitter) * cornerR);
            wz = hexCenter.Z + (MathF.Sin(cornerAngle + cornerJitter) * cornerR);
        }
        else
        {
            float jitter = ((((rng >> 14) & 0xFFu) / 255.0f) - 0.5f) * (MathF.Tau / Math.Max(4, total * 2));
            float angle = tileBaseAngle + (index * 2.3999632f) + jitter;
            float r = hexRadius * (0.24f + ((((rng >> 8) & 0x3Fu) / 63.0f) * 0.54f));
            wx = hexCenter.X + (MathF.Cos(angle) * r);
            wz = hexCenter.Z + (MathF.Sin(angle) * r);
        }

        for (int k = 0; k < occupiedCount; k++)
        {
            float dx = wx - occupied[k].X;
            float dz = wz - occupied[k].Y;
            float minDist = occupied[k].Z + footprintRadius + 0.05f;
            if ((dx * dx) + (dz * dz) < (minDist * minDist))
            {
                return false;
            }
        }

        if (occupiedCount < occupied.Length)
        {
            occupied[occupiedCount++] = new Vector3(wx, wz, footprintRadius);
        }

        return true;
    }
}
