using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class ContinuousTerrainField
{
    private struct BiomeWeightAccumulator
    {
        public float Grassland;
        public float Plains;
        public float Desert;
        public float JungleFloor;
        public float SnowIce;
        public float Rocky;
        public float MarsRegolith;
        public float LunarRegolith;
        public float LunarMare;

        public void AddTileWeight(
            TerrainKind kind,
            PlanetBodyKind bodyKind,
            bool isRiverFloodplain,
            float weight)
        {
            if (weight <= 0.0f)
            {
                return;
            }

            if (bodyKind == PlanetBodyKind.Volcanic)
            {
                if (kind is TerrainKind.Snow or TerrainKind.Glacier)
                {
                    SnowIce += weight;
                }
                else if (kind is TerrainKind.Desert or TerrainKind.DesertDunes)
                {
                    Rocky += weight * 0.55f;
                    MarsRegolith += weight * 0.45f;
                }
                else
                {
                    Rocky += weight;
                }

                return;
            }

            if (bodyKind == PlanetBodyKind.Barren)
            {
                if (kind is TerrainKind.Snow or TerrainKind.Glacier)
                {
                    SnowIce += weight;
                }
                else if (kind is TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.Volcano)
                {
                    Rocky += weight * 0.65f;
                    LunarRegolith += weight * 0.35f;
                }
                else
                {
                    LunarRegolith += weight * 0.65f;
                    Rocky += weight * 0.35f;
                }

                return;
            }

            float floodplainBoost = 0.0f;
            switch (kind)
            {
                case TerrainKind.Grassland:
                    Grassland += weight;
                    break;
                case TerrainKind.Oasis:
                    Grassland += weight * 0.78f;
                    Desert += weight * 0.22f;
                    break;
                case TerrainKind.Plains:
                    if (isRiverFloodplain)
                    {
                        Grassland += weight * 0.58f;
                        Plains += weight * 0.42f;
                    }
                    else
                    {
                        Plains += weight;
                    }

                    break;
                case TerrainKind.Desert:
                case TerrainKind.DesertDunes:
                    floodplainBoost = isRiverFloodplain ? 0.30f : 0.0f;
                    Grassland += weight * floodplainBoost;
                    Desert += weight * (1.0f - floodplainBoost);
                    break;
                case TerrainKind.Forest:
                case TerrainKind.Jungle:
                    JungleFloor += weight;
                    break;
                case TerrainKind.Marsh:
                    JungleFloor += weight * 0.60f;
                    Grassland += weight * 0.40f;
                    break;
                case TerrainKind.Tundra:
                    SnowIce += weight * 0.45f;
                    Plains += weight * 0.35f;
                    Rocky += weight * 0.20f;
                    break;
                case TerrainKind.Snow:
                case TerrainKind.Glacier:
                    SnowIce += weight;
                    break;
                case TerrainKind.Hills:
                    floodplainBoost = isRiverFloodplain ? 0.22f : 0.0f;
                    Rocky += weight * (0.62f - (floodplainBoost * 0.5f));
                    Grassland += weight * (0.22f + floodplainBoost);
                    Plains += weight * (0.16f - (floodplainBoost * 0.5f));
                    break;
                case TerrainKind.Mountain:
                    Rocky += weight * 0.88f;
                    Grassland += weight * 0.12f;
                    break;
                case TerrainKind.Volcano:
                    Rocky += weight;
                    break;
                default:
                    Grassland += weight;
                    break;
            }
        }

        public void BlendTowards(BiomePbrLayer target, float amount)
        {
            float t = Math.Clamp(amount, 0.0f, 1.0f);
            if (t <= 1e-5f)
            {
                return;
            }

            float sum = Total();
            float baseTotal = sum > 1e-5f ? sum : 1.0f;
            float keep = 1.0f - t;

            Grassland *= keep;
            Plains *= keep;
            Desert *= keep;
            JungleFloor *= keep;
            SnowIce *= keep;
            Rocky *= keep;
            MarsRegolith *= keep;
            LunarRegolith *= keep;
            LunarMare *= keep;

            float add = baseTotal * t;
            switch (target)
            {
                case BiomePbrLayer.Grassland: Grassland += add; break;
                case BiomePbrLayer.Plains: Plains += add; break;
                case BiomePbrLayer.Desert: Desert += add; break;
                case BiomePbrLayer.JungleFloor: JungleFloor += add; break;
                case BiomePbrLayer.SnowIce: SnowIce += add; break;
                case BiomePbrLayer.Rocky: Rocky += add; break;
                case BiomePbrLayer.MarsRegolith: MarsRegolith += add; break;
                case BiomePbrLayer.LunarRegolith: LunarRegolith += add; break;
                case BiomePbrLayer.LunarMare: LunarMare += add; break;
            }
        }

        public readonly (Color Weights0, Color Weights1, Color Weights2) ToNormalizedColors()
        {
            float sum = Total();
            if (sum <= 1e-5f)
            {
                return (
                    new Color(1.0f, 0.0f, 0.0f, 0.0f),
                    new Color(0.0f, 0.0f, 0.0f, 0.0f),
                    new Color(0.0f, 0.0f, 0.0f, 0.0f));
            }

            float inv = 1.0f / sum;
            return (
                new Color(Grassland * inv, Plains * inv, Desert * inv, JungleFloor * inv),
                new Color(SnowIce * inv, Rocky * inv, MarsRegolith * inv, LunarRegolith * inv),
                new Color(LunarMare * inv, 0.0f, 0.0f, 0.0f));
        }

        private readonly float Total() =>
            Grassland + Plains + Desert + JungleFloor + SnowIce + Rocky + MarsRegolith + LunarRegolith + LunarMare;
    }

    private static (Color Weights0, Color Weights1, Color Weights2) BuildLunarBiomeWeights(
        float hillsN,
        float mareMask,
        float craterTint)
    {
        var acc = new BiomeWeightAccumulator { LunarRegolith = 1.0f };
        float craterRimMask = Math.Clamp(craterTint * 12.0f, 0.0f, 1.0f);
        float mareBasaltBlend = Math.Clamp(mareMask * 0.88f, 0.0f, 0.88f);
        acc.BlendTowards(BiomePbrLayer.LunarMare, mareBasaltBlend);

        float uplandRockBlend = Math.Clamp((hillsN * 0.45f) + (craterRimMask * 0.28f), 0.0f, 0.58f);
        acc.BlendTowards(BiomePbrLayer.Rocky, uplandRockBlend);
        return acc.ToNormalizedColors();
    }

    private static (Color Weights0, Color Weights1, Color Weights2) BuildMarsBiomeWeights(
        float dunesN,
        float mesaMask,
        float canyonWallMask,
        float volcanoN,
        float shieldLift,
        float snowN)
    {
        var acc = new BiomeWeightAccumulator { MarsRegolith = 1.0f };
        acc.BlendTowards(BiomePbrLayer.Desert, Math.Clamp(dunesN * 0.72f, 0.0f, 0.76f));

        float rockyBlend = Math.Clamp(
            (mesaMask * 0.48f) + (canyonWallMask * 0.80f) + MathF.Max(volcanoN * 0.70f, shieldLift * 0.85f),
            0.0f,
            0.86f);
        acc.BlendTowards(BiomePbrLayer.Rocky, rockyBlend);

        if (snowN > 0.20f)
        {
            acc.BlendTowards(BiomePbrLayer.SnowIce, SmoothStep(0.20f, 0.72f, snowN));
        }

        return acc.ToNormalizedColors();
    }

    private static HashSet<HexCoord>? BuildRiverFloodplainTileSet(PlanetMap planetMap, PlanetBodyKind bodyKind)
    {
        if (!bodyKind.SupportsRivers(planetMap.Kind) || planetMap.RiverPaths.Count == 0)
        {
            return null;
        }

        var tiles = new HashSet<HexCoord>();
        foreach (RiverPath river in planetMap.RiverPaths)
        {
            foreach (HexCoord coord in river.LandTiles)
            {
                tiles.Add(coord);
            }
        }

        return tiles;
    }
}
