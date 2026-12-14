using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Catalogs;

public static partial class GameContentCatalogValidator
{
    private static readonly (PlanetKind Kind, PlanetBodyKind BodyKind)[] GeneratedPlanetCombinations =
    [
        (PlanetKind.EarthLike, PlanetBodyKind.Terrestrial),
        (PlanetKind.Mars, PlanetBodyKind.DesertWorld),
        (PlanetKind.AridMars, PlanetBodyKind.DesertWorld),
        (PlanetKind.IceWorld, PlanetBodyKind.IceWorld),
        (PlanetKind.VolcanicToxic, PlanetBodyKind.Volcanic),
        (PlanetKind.AridMars, PlanetBodyKind.Barren),
        (PlanetKind.AridMars, PlanetBodyKind.Moon),
        (PlanetKind.AridMars, PlanetBodyKind.GasGiant),
    ];

    private static void ValidatePlanets(
        IReadOnlyList<PlanetArchetypeDefinition>? planets,
        IReadOnlyList<BiomeDefinition>? biomes,
        HashSet<string> biomeIds,
        Dictionary<string, BiomeDefinition> biomesById,
        List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (planets is null)
        {
            errors.Add("Catalog PlanetArchetypes collection must not be null.");
            return;
        }

        var validPlanets = new List<PlanetArchetypeDefinition>(planets.Count);
        for (int i = 0; i < planets.Count; i++)
        {
            PlanetArchetypeDefinition? planet = planets[i];
            if (planet is null)
            {
                errors.Add($"PlanetArchetype entry at index {i} must not be null.");
                continue;
            }

            validPlanets.Add(planet);

            RegisterEntryId("PlanetArchetype", i, planet.Id, planet.DisplayNameKey, ids, errors);
            if (!Enum.IsDefined(planet.PlanetType))
            {
                errors.Add($"PlanetArchetype '{planet.Id}' has undefined PlanetType '{planet.PlanetType}'.");
            }

            if (!Enum.IsDefined(planet.BodyKind))
            {
                errors.Add($"PlanetArchetype '{planet.Id}' has undefined BodyKind '{planet.BodyKind}'.");
            }

            ValidateRange("PlanetArchetype", planet.Id, nameof(planet.DefaultWidth), planet.DefaultWidth, HexMapDimensions.MinDimension, HexMapDimensions.MaxDimension, errors);
            ValidateRange("PlanetArchetype", planet.Id, nameof(planet.DefaultHeight), planet.DefaultHeight, HexMapDimensions.MinDimension, HexMapDimensions.MaxDimension, errors);
            long totalTiles = (long)planet.DefaultWidth * planet.DefaultHeight;
            if (planet.DefaultWidth >= HexMapDimensions.MinDimension &&
                planet.DefaultHeight >= HexMapDimensions.MinDimension &&
                totalTiles > MaxPlanetTotalTiles)
            {
                errors.Add($"PlanetArchetype '{planet.Id}' total tile count ({totalTiles}) exceeds maximum allowed ({MaxPlanetTotalTiles}).");
            }

            if (planet.AllowedBiomeIds.Count == 0)
            {
                errors.Add($"PlanetArchetype '{planet.Id}' must declare at least one AllowedBiomeId.");
            }
            else
            {
                ValidateReferenceIds("PlanetArchetype", planet.Id, nameof(planet.AllowedBiomeIds), planet.AllowedBiomeIds, biomeIds, errors);
                // Match runtime ScopeToPlanet: first biome registered in AllowedBiomeIds per TerrainKind governs passability.
                var scopedPassableByTerrain = new Dictionary<TerrainKind, bool>();
                bool hasValidBiomeRef = false;
                foreach (string biomeId in planet.AllowedBiomeIds)
                {
                    if (!string.IsNullOrWhiteSpace(biomeId) && biomeIds.Contains(biomeId))
                    {
                        hasValidBiomeRef = true;
                        if (biomesById.TryGetValue(biomeId, out BiomeDefinition? biome))
                        {
                            scopedPassableByTerrain.TryAdd(biome.TerrainType, biome.Passable);
                        }
                    }
                }

                bool hasPassableBiome = false;
                foreach (KeyValuePair<TerrainKind, bool> kvp in scopedPassableByTerrain)
                {
                    if (kvp.Value && (planet.HasOcean || !kvp.Key.IsWaterTerrain()))
                    {
                        hasPassableBiome = true;
                        break;
                    }
                }

                if (hasValidBiomeRef && !hasPassableBiome)
                {
                    errors.Add(planet.HasOcean
                        ? $"PlanetArchetype '{planet.Id}' must allow at least one passable biome."
                        : $"PlanetArchetype '{planet.Id}' must allow at least one passable biome. Dry planets require passable land.");
                }
            }

            ValidateTags("PlanetArchetype", planet.Id, planet.Tags, errors);
        }

        if (biomes is not null)
        {
            var missingCombinations = new List<string>();
            foreach ((PlanetKind kind, PlanetBodyKind bodyKind) in GeneratedPlanetCombinations)
            {
                if (!GameContentCatalog.HasPlanetArchetypeCoverage(validPlanets, kind, bodyKind))
                {
                    missingCombinations.Add($"{kind}/{bodyKind}");
                }
            }

            if (missingCombinations.Count > 0)
            {
                var globalPassable = new Dictionary<TerrainKind, bool>();
                foreach (BiomeDefinition? biome in biomes)
                {
                    if (biome is not null && Enum.IsDefined(biome.TerrainType))
                    {
                        globalPassable.TryAdd(biome.TerrainType, biome.Passable);
                    }
                }

                bool hasPassableLand = Enum.GetValues<TerrainKind>().Any(t =>
                    !t.IsWaterTerrain() && (globalPassable.TryGetValue(t, out bool p) ? p : t.IsPassableByLandUnit()));
                if (!hasPassableLand)
                {
                    errors.Add($"Catalog with no globally passable land biome must declare PlanetArchetype coverage for missing pair(s): {string.Join(", ", missingCombinations)}.");
                }
            }
        }
    }
}
