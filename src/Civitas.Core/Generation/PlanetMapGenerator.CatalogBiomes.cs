using Civitas.Core.Catalogs;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private static bool ApplyCatalogAllowedBiomesIfOverridden(
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed placementSeed,
        IGameContentCatalog contentCatalog,
        PlanetArchetypeDefinition? resolvedArchetype = null)
    {
        PlanetArchetypeDefinition? archetype = resolvedArchetype ?? GameContentCatalog.ResolvePlanetArchetype(contentCatalog, kind, bodyKind);
        if (archetype is null)
        {
            return false;
        }

        bool hasDefaultArchetype = GameContentCatalog.Default.TryGetPlanetArchetype(archetype.Id, out PlanetArchetypeDefinition? defaultArch);
        bool isDefaultAllowlist = hasDefaultArchetype &&
            archetype.PlanetType == defaultArch!.PlanetType &&
            archetype.BodyKind == defaultArch.BodyKind &&
            HasSameResolvedTerrains(defaultArch.AllowedBiomeIds, archetype.AllowedBiomeIds, contentCatalog);
        bool enforceDryLand = !archetype.HasOcean;

        var allowedSet = new HashSet<TerrainKind>();
        var allowedAll = new List<TerrainKind>(archetype.AllowedBiomeIds.Count);
        var allowedLandAll = new List<TerrainKind>(archetype.AllowedBiomeIds.Count);
        var passableLand = new List<TerrainKind>(archetype.AllowedBiomeIds.Count);
        var passableAny = new List<TerrainKind>(archetype.AllowedBiomeIds.Count);
        var allowedWater = new List<TerrainKind>(2);

        foreach (string biomeId in archetype.AllowedBiomeIds)
        {
            if (!contentCatalog.TryGetBiome(biomeId, out BiomeDefinition? biome))
            {
                continue;
            }

            if (allowedSet.Add(biome.TerrainType))
            {
                allowedAll.Add(biome.TerrainType);
                bool effectivelyPassable = GameContentCatalog.IsTerrainPassable(contentCatalog, biome.TerrainType);
                bool skipWaterFallback = !archetype.HasOcean && biome.TerrainType.IsWaterTerrain();
                if (effectivelyPassable && !skipWaterFallback)
                {
                    passableAny.Add(biome.TerrainType);
                }

                if (biome.TerrainType.IsWaterTerrain())
                {
                    if (archetype.HasOcean)
                    {
                        allowedWater.Add(biome.TerrainType);
                    }
                }
                else
                {
                    allowedLandAll.Add(biome.TerrainType);
                    if (effectivelyPassable)
                    {
                        passableLand.Add(biome.TerrainType);
                    }
                }
            }
        }

        if (allowedAll.Count == 0)
        {
            return false;
        }

        List<TerrainKind> passableFallback = passableLand.Count > 0 ? passableLand : passableAny;
        List<TerrainKind> landFallback = passableFallback.Count > 0
            ? passableFallback
            : (!archetype.HasOcean && allowedLandAll.Count > 0 ? allowedLandAll : allowedAll);
        bool hasPassableLand = false;
        bool hasPassableAny = false;
        bool modified = false;
        for (int i = 0; i < terrain.Length; i++)
        {
            TerrainKind current = terrain[i];
            bool disallowedWater = enforceDryLand && current.IsWaterTerrain();
            if (disallowedWater || (!isDefaultAllowlist && !allowedSet.Contains(current)))
            {
                List<TerrainKind> pool = !enforceDryLand && current.IsWaterTerrain() && allowedWater.Count > 0
                    ? allowedWater
                    : landFallback;
                current = pool[placementSeed.NextInt((ulong)i + 777UL, pool.Count)];
                terrain[i] = current;
                isLand[i] = !current.IsWaterTerrain();
                modified = true;
            }

            if (GameContentCatalog.IsTerrainPassable(contentCatalog, current))
            {
                hasPassableAny = true;
                if (!current.IsWaterTerrain())
                {
                    hasPassableLand = true;
                }
            }
        }

        if (!hasPassableLand && passableLand.Count > 0)
        {
            int fallbackIdx = terrain.Length / 2;
            terrain[fallbackIdx] = passableLand[0];
            isLand[fallbackIdx] = true;
            return true;
        }

        if (!hasPassableAny && passableFallback.Count > 0)
        {
            int fallbackIdx = terrain.Length / 2;
            terrain[fallbackIdx] = passableFallback[0];
            isLand[fallbackIdx] = !passableFallback[0].IsWaterTerrain();
            return true;
        }

        return modified || !isDefaultAllowlist;
    }

    internal static bool HasSameResolvedTerrains(
        IReadOnlyList<string> defaultBiomeIds,
        IReadOnlyList<string> candidateBiomeIds,
        IGameContentCatalog candidateCatalog)
    {
        if (defaultBiomeIds.Count != candidateBiomeIds.Count)
        {
            return false;
        }

        for (int i = 0; i < defaultBiomeIds.Count; i++)
        {
            if (!string.Equals(defaultBiomeIds[i], candidateBiomeIds[i], StringComparison.Ordinal) ||
                !GameContentCatalog.Default.TryGetBiome(defaultBiomeIds[i], out BiomeDefinition? defaultBiome) ||
                !candidateCatalog.TryGetBiome(candidateBiomeIds[i], out BiomeDefinition? candidateBiome) ||
                defaultBiome.TerrainType != candidateBiome.TerrainType)
            {
                return false;
            }
        }

        return true;
    }

    internal static bool HasAnyPassableLandTile(TerrainKind[] terrain, IGameContentCatalog? contentCatalog)
    {
        for (int i = 0; i < terrain.Length; i++)
        {
            if (!terrain[i].IsWaterTerrain() && GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[i]))
            {
                return true;
            }
        }

        return false;
    }

    internal static HexCoord PickAnyPassableSettlerCoord(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        IGameContentCatalog? contentCatalog)
    {
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (!terrain[index].IsWaterTerrain() && GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[index]))
                {
                    return HexCoord.FromOffset(col, row);
                }
            }
        }

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[index]))
                {
                    return HexCoord.FromOffset(col, row);
                }
            }
        }

        throw new InvalidOperationException("No catalog-passable terrain tile is available for Settler placement.");
    }

    private static readonly TerrainKind[] GlobalFallbackPassableTerrainOrder =
    [
        TerrainKind.Desert,
        TerrainKind.DesertDunes,
        TerrainKind.Oasis,
        TerrainKind.Hills,
        TerrainKind.Plains,
        TerrainKind.Grassland,
        TerrainKind.Forest,
        TerrainKind.Tundra,
        TerrainKind.Jungle,
        TerrainKind.Marsh,
        TerrainKind.Snow,
        TerrainKind.Mountain,
        TerrainKind.Glacier,
        TerrainKind.Volcano,
    ];

    internal static void EnsureAtLeastOnePassableTileForUnscopedCatalog(
        HexMapDimensions dimensions,
        bool[] isLand,
        TerrainKind[] terrain,
        IGameContentCatalog contentCatalog)
    {
        if (HasAnyPassableLandTile(terrain, contentCatalog))
        {
            return;
        }

        foreach (TerrainKind candidate in GlobalFallbackPassableTerrainOrder)
        {
            if (GameContentCatalog.IsTerrainPassable(contentCatalog, candidate))
            {
                int centerRow = dimensions.Height / 2;
                int centerCol = dimensions.Width / 2;
                int centerIdx = (centerRow * dimensions.Width) + centerCol;
                isLand[centerIdx] = true;
                terrain[centerIdx] = candidate;
                return;
            }
        }
    }
}
