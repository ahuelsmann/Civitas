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
        ref int occupiedCount,
        PlanetVisualArchetype archetype = PlanetVisualArchetype.Earth)
    {
        if (bodyKind is not (PlanetBodyKind.Terrestrial or PlanetBodyKind.DesertWorld))
        {
            return;
        }

        bool isSolMars = archetype == PlanetVisualArchetype.Mars;
        if (isSolMars)
        {
            if (terrain != TerrainKind.Hills || ((rng >> 2) % 4u) != 0u)
            {
                return;
            }
        }
        else if (bodyKind == PlanetBodyKind.DesertWorld &&
            terrain is not (TerrainKind.Hills or TerrainKind.Mountain))
        {
            return;
        }

        int scatterCount = isSolMars ? 1 : ResolveScatterCount(terrain, leaveCenterClear, rng);
        float maxScatterY = bodyKind == PlanetBodyKind.DesertWorld ? 2.15f : 1.18f;
        for (int i = 0; i < scatterCount; i++)
        {
            uint s = NextHash(rng ^ ((uint)(i + 7) * 0x9E3779B9u));
            BiomeClusterKind? scatterKind = ResolveCompanionScatterKind(terrain, bodyKind, s, out Color tint, out float baseScale, archetype);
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
            if (wy > maxScatterY)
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
            TerrainKind.Grassland => 4,
            TerrainKind.Plains => 4,
            TerrainKind.Oasis => 4,
            TerrainKind.Hills => 3,
            TerrainKind.Desert => 3,
            TerrainKind.DesertDunes => 2,
            TerrainKind.Mountain => 3,
            TerrainKind.Tundra => 2,
            TerrainKind.Marsh => 3,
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

        return Math.Max(2, maxCount - (int)(rng % 2u));
    }

    private static BiomeClusterKind? ResolveCompanionScatterKind(
        TerrainKind terrain,
        PlanetBodyKind bodyKind,
        uint hash,
        out Color tint,
        out float baseScale,
        PlanetVisualArchetype archetype = PlanetVisualArchetype.Earth)
    {
        uint roll = hash % 100u;
        float shade = 0.90f + (((hash >> 12) & 0x1Fu) / 31.0f * 0.18f);
        tint = new Color(shade, shade * 1.02f, shade * 0.96f);
        baseScale = 0.95f;

        if (archetype == PlanetVisualArchetype.Mars)
        {
            tint = new Color(0.76f * shade, 0.44f * shade, 0.32f * shade);
            baseScale = 0.82f;
            return terrain == TerrainKind.Hills
                ? BiomeClusterKind.ScreePebbleScatter
                : null;
        }

        if (bodyKind == PlanetBodyKind.DesertWorld)
        {
            tint = new Color(1.00f * shade, 0.84f * shade, 0.70f * shade);
            baseScale = 0.88f;
            return terrain is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Hills or TerrainKind.Mountain
                ? BiomeClusterKind.ScreePebbleScatter
                : null;
        }

        switch (terrain)
        {
            case TerrainKind.Grassland:
                return roll switch
                {
                    < 36u => BiomeClusterKind.GrassTuftScatter,
                    < 62u => BiomeClusterKind.WildflowerPatchScatter,
                    < 80u => BiomeClusterKind.GrasslandBushScatter1,
                    < 92u => BiomeClusterKind.GrasslandBushScatter2,
                    _ => BiomeClusterKind.FallenLogScatter,
                };

            case TerrainKind.Plains:
                tint = new Color(shade * 1.04f, shade * 0.98f, shade * 0.84f);
                return roll switch
                {
                    < 44u => BiomeClusterKind.GrassTuftScatter,
                    < 68u => BiomeClusterKind.WildflowerPatchScatter,
                    < 86u => BiomeClusterKind.GrasslandBushScatter2,
                    _ => BiomeClusterKind.ScreePebbleScatter,
                };

            case TerrainKind.Desert:
            case TerrainKind.DesertDunes:
                tint = new Color(shade * 1.04f, shade * 0.96f, shade * 0.88f);
                baseScale = 0.92f;
                return roll < 58u
                    ? BiomeClusterKind.DesertScrubScatter
                    : BiomeClusterKind.ScreePebbleScatter;

            case TerrainKind.Oasis:
                baseScale = 1.05f;
                return roll switch
                {
                    < 56u => BiomeClusterKind.OasisReedsScatter,
                    < 80u => BiomeClusterKind.GrassTuftScatter,
                    < 93u => BiomeClusterKind.ScreePebbleScatter,
                    _ => BiomeClusterKind.TerrestrialBoulderOutcrop,
                };

            case TerrainKind.Hills:
                baseScale = 0.96f;
                return roll switch
                {
                    < 54u => BiomeClusterKind.ScreePebbleScatter,
                    < 80u => BiomeClusterKind.GrasslandBushScatter2,
                    _ => BiomeClusterKind.GrassTuftScatter,
                };

            case TerrainKind.Mountain:
                baseScale = 0.85f;
                return roll < 38u
                    ? BiomeClusterKind.AlpinePine
                    : BiomeClusterKind.ScreePebbleScatter;

            case TerrainKind.Tundra:
                tint = new Color(shade * 0.88f, shade * 0.92f, shade * 0.98f);
                baseScale = 0.90f;
                return roll < 60u
                    ? BiomeClusterKind.ScreePebbleScatter
                    : BiomeClusterKind.GrasslandBushScatter2;

            case TerrainKind.Marsh:
                baseScale = 1.02f;
                return roll switch
                {
                    < 50u => BiomeClusterKind.OasisReedsScatter,
                    < 80u => BiomeClusterKind.ForestFernScatter,
                    _ => BiomeClusterKind.FallenLogScatter,
                };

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
