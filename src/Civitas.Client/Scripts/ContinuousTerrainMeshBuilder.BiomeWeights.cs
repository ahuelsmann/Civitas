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
        public float VolcanicLava;
        public float CrystalTerrain;
        public float BioAlienFloor;

        public void AddTileWeight(
            TerrainKind kind,
            PlanetBodyKind bodyKind,
            bool isRiverFloodplain,
            float weight,
            PlanetVisualArchetype archetype = PlanetVisualArchetype.Earth)
        {
            if (weight <= 0.0f)
            {
                return;
            }

            if (archetype is PlanetVisualArchetype.LavaWorld or PlanetVisualArchetype.VolcanicMoon ||
                bodyKind == PlanetBodyKind.Volcanic)
            {
                if (kind is TerrainKind.Snow or TerrainKind.Glacier)
                {
                    SnowIce += weight;
                }
                else if (kind == TerrainKind.Volcano)
                {
                    VolcanicLava += weight * 0.78f;
                    LunarMare += weight * 0.22f;
                }
                else if (kind is TerrainKind.Hills or TerrainKind.Mountain)
                {
                    LunarMare += weight * 0.55f;
                    Rocky += weight * 0.30f;
                    VolcanicLava += weight * 0.15f;
                }
                else if (kind is TerrainKind.Desert or TerrainKind.DesertDunes)
                {
                    if (archetype == PlanetVisualArchetype.VolcanicMoon)
                    {
                        Desert += weight * 0.50f;
                        VolcanicLava += weight * 0.28f;
                        LunarMare += weight * 0.22f;
                    }
                    else
                    {
                        LunarMare += weight * 0.52f;
                        VolcanicLava += weight * 0.28f;
                        Rocky += weight * 0.20f;
                    }
                }
                else
                {
                    LunarMare += weight * 0.65f;
                    Rocky += weight * 0.35f;
                }

                return;
            }

            if (archetype == PlanetVisualArchetype.BioAlienWorld)
            {
                if (kind is TerrainKind.Mountain or TerrainKind.Hills)
                {
                    Rocky += weight * 0.52f;
                    BioAlienFloor += weight * 0.48f;
                }
                else if (kind is TerrainKind.Jungle or TerrainKind.Forest or TerrainKind.Marsh or TerrainKind.Oasis)
                {
                    BioAlienFloor += weight * 0.74f;
                    JungleFloor += weight * 0.26f;
                }
                else
                {
                    BioAlienFloor += weight * 0.58f;
                    Grassland += weight * 0.42f;
                }

                return;
            }

            if (archetype == PlanetVisualArchetype.BasaltMoon)
            {
                LunarMare += weight * 0.68f;
                LunarRegolith += weight * 0.20f;
                Rocky += weight * 0.12f;
                return;
            }

            if (archetype == PlanetVisualArchetype.DesertMoon)
            {
                MarsRegolith += weight * 0.58f;
                Desert += weight * 0.30f;
                Rocky += weight * 0.12f;
                return;
            }

            if (archetype is PlanetVisualArchetype.CryoWorld or PlanetVisualArchetype.IceWorld)
            {
                if (kind is TerrainKind.Hills or TerrainKind.Mountain)
                {
                    SnowIce += weight * 0.58f;
                    Rocky += weight * 0.42f;
                }
                else if (kind == TerrainKind.Tundra)
                {
                    SnowIce += weight * 0.74f;
                    Rocky += weight * 0.26f;
                }
                else
                {
                    SnowIce += weight * 0.90f;
                    CrystalTerrain += weight * 0.10f;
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
            VolcanicLava *= keep;
            CrystalTerrain *= keep;
            BioAlienFloor *= keep;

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
                case BiomePbrLayer.VolcanicLava: VolcanicLava += add; break;
                case BiomePbrLayer.CrystalTerrain: CrystalTerrain += add; break;
                case BiomePbrLayer.BioAlienFloor: BioAlienFloor += add; break;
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
                new Color(LunarMare * inv, VolcanicLava * inv, CrystalTerrain * inv, BioAlienFloor * inv));
        }

        private readonly float Total() =>
            Grassland + Plains + Desert + JungleFloor + SnowIce + Rocky + MarsRegolith + LunarRegolith +
            LunarMare + VolcanicLava + CrystalTerrain + BioAlienFloor;
    }

    private static (Color Weights0, Color Weights1, Color Weights2) BuildLunarBiomeWeights(
        PlanetVisualArchetype archetype,
        float hillsN,
        float mareMask,
        float craterTint)
    {
        float craterRimMask = Math.Clamp(craterTint * 12.0f, 0.0f, 1.0f);
        if (archetype == PlanetVisualArchetype.DesertMoon)
        {
            var desertAcc = new BiomeWeightAccumulator
            {
                MarsRegolith = 0.62f,
                Desert = 0.38f,
            };
            desertAcc.BlendTowards(BiomePbrLayer.Desert, Math.Clamp(mareMask * 0.72f, 0.0f, 0.72f));
            float desertRockBlend = Math.Clamp((hillsN * 0.50f) + (craterRimMask * 0.32f), 0.0f, 0.62f);
            desertAcc.BlendTowards(BiomePbrLayer.Rocky, desertRockBlend);
            return desertAcc.ToNormalizedColors();
        }

        if (archetype == PlanetVisualArchetype.BasaltMoon)
        {
            var basaltAcc = new BiomeWeightAccumulator
            {
                LunarMare = 0.74f,
                LunarRegolith = 0.26f,
            };
            basaltAcc.BlendTowards(BiomePbrLayer.LunarMare, Math.Clamp(mareMask * 0.85f, 0.0f, 0.88f));
            float basaltFissureBlend = Math.Clamp((craterRimMask * 0.22f) + (hillsN * 0.14f), 0.0f, 0.28f);
            basaltAcc.BlendTowards(BiomePbrLayer.VolcanicLava, basaltFissureBlend);
            float basaltRockBlend = Math.Clamp((hillsN * 0.48f) + (craterRimMask * 0.30f), 0.0f, 0.58f);
            basaltAcc.BlendTowards(BiomePbrLayer.Rocky, basaltRockBlend);
            return basaltAcc.ToNormalizedColors();
        }

        var acc = new BiomeWeightAccumulator { LunarRegolith = 1.0f };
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
        float snowN,
        float basaltMariaMask = 0.0f,
        bool isSolMars = true)
    {
        var acc = new BiomeWeightAccumulator { MarsRegolith = 1.0f };
        acc.BlendTowards(BiomePbrLayer.Desert, Math.Clamp(dunesN * (isSolMars ? 0.72f : 0.74f), 0.0f, isSolMars ? 0.76f : 0.78f));

        if (basaltMariaMask > 0.01f)
        {
            acc.BlendTowards(BiomePbrLayer.LunarMare, Math.Clamp(basaltMariaMask * 0.86f, 0.0f, 0.88f));
        }

        float rockyBlend = isSolMars
            ? Math.Clamp((mesaMask * 0.44f) + (canyonWallMask * 0.65f) + MathF.Max(volcanoN * 0.58f, shieldLift * 0.64f), 0.0f, 0.76f)
            : Math.Clamp((mesaMask * 0.52f) + (canyonWallMask * 0.84f) + MathF.Max(volcanoN * 0.72f, shieldLift * 0.85f), 0.0f, 0.88f);
        acc.BlendTowards(BiomePbrLayer.Rocky, rockyBlend);

        if (snowN > 0.18f)
        {
            acc.BlendTowards(BiomePbrLayer.SnowIce, SmoothStep(0.18f, 0.70f, snowN));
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
