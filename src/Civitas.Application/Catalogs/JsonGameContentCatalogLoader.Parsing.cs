using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;

namespace Civitas.Application.Catalogs;

public sealed partial class JsonGameContentCatalogLoader
{
    private static GameContentCatalog FinalizeAndValidate(
        IReadOnlyList<BiomeDefinition> biomes,
        IReadOnlyList<UnitDefinition> units,
        IReadOnlyList<SiteDefinition> sites,
        IReadOnlyList<TechDefinition> techs,
        IReadOnlyList<PlanetArchetypeDefinition> planets,
        IReadOnlyList<CityBuildingDefinition> cityBuildings,
        List<string> parseErrors)
    {
        var candidate = new UnvalidatedCatalogView(biomes, units, sites, techs, planets, cityBuildings);
        IReadOnlyList<string> validationErrors = GameContentCatalogValidator.Validate(candidate);
        if (parseErrors.Count > 0 || validationErrors.Count > 0)
        {
            var combined = new List<string>(parseErrors.Count + validationErrors.Count);
            combined.AddRange(parseErrors);
            combined.AddRange(validationErrors);
            throw new GameContentCatalogValidationException(combined);
        }

        return new GameContentCatalog(biomes, units, sites, techs, planets, cityBuildings);
    }

    private static List<T> MergeEntries<T>(
        IReadOnlyList<T> defaults,
        List<T> overrides,
        Func<T, string> getId)
    {
        var merged = new List<T>(defaults.Count + overrides.Count);
        var indexById = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (T entry in defaults)
        {
            string id = getId(entry);
            indexById[id] = merged.Count;
            merged.Add(entry);
        }

        foreach (T overrideEntry in overrides)
        {
            string id = getId(overrideEntry);
            if (!string.IsNullOrWhiteSpace(id) && indexById.TryGetValue(id, out int existingIndex))
            {
                merged[existingIndex] = overrideEntry;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    indexById[id] = merged.Count;
                }

                merged.Add(overrideEntry);
            }
        }

        return merged;
    }

    private static List<TDomain> ParseArray<TDto, TDomain>(
        string json,
        string fileName,
        string categoryLabel,
        IReadOnlyDictionary<string, TDomain>? existingById,
        Func<TDto, string?> getDtoId,
        Func<TDto, int, string, TDomain?, IReadOnlySet<string>, List<string>, TDomain?> mapDto,
        List<string> errors)
        where TDto : class
        where TDomain : class
    {
        var results = new List<TDomain>();
        List<JsonElement>? elements;
        try
        {
            elements = JsonSerializer.Deserialize<List<JsonElement>>(json, SerializerOptions);
        }
        catch (JsonException ex)
        {
            errors.Add($"Malformed JSON in '{fileName}': {ex.Message}");
            return results;
        }

        if (elements is null)
        {
            errors.Add($"Catalog file '{fileName}' must contain a JSON array of {categoryLabel} definitions.");
            return results;
        }

        var seenFileIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < elements.Count; i++)
        {
            JsonElement element = elements[i];
            if (element.ValueKind == JsonValueKind.Null)
            {
                errors.Add($"{categoryLabel} entry at index {i} in '{fileName}' must not be null.");
                continue;
            }

            if (element.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{categoryLabel} entry at index {i} in '{fileName}' must be a JSON object.");
                continue;
            }

            var presentFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty prop in element.EnumerateObject())
            {
                _ = presentFields.Add(prop.Name);
            }

            TDto? dto;
            try
            {
                dto = element.Deserialize<TDto>(SerializerOptions);
            }
            catch (JsonException ex)
            {
                errors.Add($"Malformed JSON in '{fileName}' ({categoryLabel}[{i}]): {ex.Message}");
                continue;
            }

            if (dto is null)
            {
                errors.Add($"{categoryLabel} entry at index {i} in '{fileName}' must not be null.");
                continue;
            }

            string? dtoId = getDtoId(dto);
            bool isDuplicate = !string.IsNullOrWhiteSpace(dtoId) && !seenFileIds.Add(dtoId);
            if (isDuplicate)
            {
                errors.Add($"Duplicate {categoryLabel} Id '{dtoId}' in '{fileName}'.");
            }

            TDomain? existing = null;
            if (existingById is not null && !string.IsNullOrWhiteSpace(dtoId))
            {
                _ = existingById.TryGetValue(dtoId, out existing);
            }

            TDomain? mapped = mapDto(dto, i, fileName, existing, presentFields, errors);
            if (mapped is not null && !isDuplicate)
            {
                results.Add(mapped);
            }
        }

        return results;
    }

    private static List<BiomeCatalogDto> MapBiomesToDtos(IReadOnlyList<BiomeDefinition> biomes) =>
        [
            .. biomes.Select(static b => new BiomeCatalogDto
            {
                Id = b.Id,
                TerrainType = b.TerrainType.ToString(),
                DisplayNameKey = b.DisplayNameKey,
                MovementCost = b.MovementCost,
                BaseFood = b.BaseFood,
                BaseMaterials = b.BaseMaterials,
                BaseEnergy = b.BaseEnergy,
                BaseCredits = b.BaseCredits,
                Passable = b.Passable,
                Tags = [.. b.Tags],
            }),
        ];

    private static List<UnitCatalogDto> MapUnitsToDtos(IReadOnlyList<UnitDefinition> units) =>
        [
            .. units.Select(static u => new UnitCatalogDto
            {
                Id = u.Id,
                UnitType = u.UnitType?.ToString(),
                SpaceUnitType = u.SpaceUnitType?.ToString(),
                CivilizationId = u.CivilizationId,
                VariantId = u.VariantId,
                ArchetypeId = u.ArchetypeId,
                ModelKey = u.ModelKey,
                EmblemKey = u.EmblemKey,
                DisplayNameKey = u.DisplayNameKey,
                MaxHealth = u.MaxHealth,
                MovementPoints = u.MovementPoints,
                ActionPoints = u.ActionPoints,
                SightRange = u.SightRange,
                AttackStrength = u.AttackStrength,
                DefenseStrength = u.DefenseStrength,
                Domain = u.Domain.ToString(),
                Layer = u.Layer.ToString(),
                RecruitmentCost = ResourceYieldDto.FromYield(u.RecruitmentCost),
                Tags = [.. u.Tags],
            }),
        ];

    private static List<SiteCatalogDto> MapSitesToDtos(IReadOnlyList<SiteDefinition> sites) =>
        [
            .. sites.Select(static s => new SiteCatalogDto
            {
                Id = s.Id,
                SiteKind = s.SiteKind.ToString(),
                DisplayNameKey = s.DisplayNameKey,
                BuildCostMaterials = s.BuildCostMaterials,
                MaintenanceCredits = s.MaintenanceCredits,
                YieldBonus = ResourceYieldDto.FromYield(s.YieldBonus),
                BuildCost = ResourceYieldDto.FromYield(s.BuildCost),
                WorkedTileRadius = s.WorkedTileRadius,
                VisionRadius = s.VisionRadius,
                DefenseBonus = s.DefenseBonus,
                BorderTariffBonus = s.BorderTariffBonus,
                IsConcealed = s.IsConcealed,
                IsRestrictedAccess = s.IsRestrictedAccess,
                UnlockTechId = s.UnlockTechId,
                Tags = [.. s.Tags],
            }),
        ];

    private static List<TechCatalogDto> MapTechsToDtos(IReadOnlyList<TechDefinition> techs) =>
        [
            .. techs.Select(static t => new TechCatalogDto
            {
                Id = t.Id,
                DisplayNameKey = t.DisplayNameKey,
                Era = t.Era.ToString(),
                ResearchCost = t.ResearchCost,
                ResearchTurns = t.ResearchTurns > 0 ? t.ResearchTurns : null,
                PrerequisiteTechIds = t.HasExplicitPrerequisiteTechIds || t.PrerequisiteTechIds.Count > 0
                    ? [.. t.PrerequisiteTechIds]
                    : null,
                UnlocksUnitIds = [.. t.UnlocksUnitIds],
                UnlocksSiteIds = [.. t.UnlocksSiteIds],
                Tags = [.. t.Tags],
            }),
        ];

    private static List<PlanetArchetypeCatalogDto> MapPlanetsToDtos(IReadOnlyList<PlanetArchetypeDefinition> planets) =>
        [
            .. planets.Select(static p => new PlanetArchetypeCatalogDto
            {
                Id = p.Id,
                PlanetType = p.PlanetType.ToString(),
                BodyKind = p.BodyKind.ToString(),
                DisplayNameKey = p.DisplayNameKey,
                DefaultWidth = p.DefaultWidth,
                DefaultHeight = p.DefaultHeight,
                HasAtmosphere = p.HasAtmosphere,
                HasOcean = p.HasOcean,
                AllowedBiomeIds = [.. p.AllowedBiomeIds],
                Tags = [.. p.Tags],
            }),
        ];

    private static List<CityBuildingCatalogDto> MapCityBuildingsToDtos(IReadOnlyList<CityBuildingDefinition> buildings) =>
        [
            .. buildings.Select(static b => new CityBuildingCatalogDto
            {
                Id = b.Id,
                LandmarkKind = b.LandmarkKind.ToString(),
                DisplayNameKey = b.DisplayNameKey,
                BuildCost = ResourceYieldDto.FromYield(b.BuildCost),
                BuildTurns = b.BuildTurns,
                YieldBonus = ResourceYieldDto.FromYield(b.YieldBonus),
                PopulationBonus = b.PopulationBonus,
                DefenseBonus = b.DefenseBonus,
                UnlockTechId = b.UnlockTechId,
                Tags = [.. b.Tags],
            }),
        ];

    private sealed class UnvalidatedCatalogView(
        IReadOnlyList<BiomeDefinition> biomes,
        IReadOnlyList<UnitDefinition> units,
        IReadOnlyList<SiteDefinition> sites,
        IReadOnlyList<TechDefinition> techs,
        IReadOnlyList<PlanetArchetypeDefinition> planetArchetypes,
        IReadOnlyList<CityBuildingDefinition> cityBuildings) : IGameContentCatalog
    {
        public IReadOnlyList<BiomeDefinition> Biomes { get; } = biomes;
        public IReadOnlyList<UnitDefinition> Units { get; } = units;
        public IReadOnlyList<SiteDefinition> Sites { get; } = sites;
        public IReadOnlyList<TechDefinition> Techs { get; } = techs;
        public IReadOnlyList<PlanetArchetypeDefinition> PlanetArchetypes { get; } = planetArchetypes;
        public IReadOnlyList<CityBuildingDefinition> CityBuildings { get; } = cityBuildings;

        public bool TryGetBiome(string id, [NotNullWhen(true)] out BiomeDefinition? biome) { biome = null; return false; }
        public bool TryGetBiomeByTerrain(TerrainKind terrainType, [NotNullWhen(true)] out BiomeDefinition? biome) { biome = null; return false; }
        public bool TryGetUnit(string id, [NotNullWhen(true)] out UnitDefinition? unit) { unit = null; return false; }
        public IReadOnlyList<UnitDefinition> GetUnitsForCivilization(string? civilizationId) => Array.Empty<UnitDefinition>();
        public bool TryGetUnitVariant(UnitKind unitType, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit) { unit = null; return false; }
        public IReadOnlyList<UnitDefinition> GetUnitsByArchetype(string archetypeId) => Array.Empty<UnitDefinition>();
        public bool TryGetUnitByArchetype(string archetypeId, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit) { unit = null; return false; }
        public bool TryGetSite(string id, [NotNullWhen(true)] out SiteDefinition? site) { site = null; return false; }
        public bool TryGetSiteByKind(SpecializedSiteKind siteKind, [NotNullWhen(true)] out SiteDefinition? site) { site = null; return false; }
        public bool TryGetTech(string id, [NotNullWhen(true)] out TechDefinition? tech) { tech = null; return false; }
        public bool TryGetPlanetArchetype(string id, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) { planet = null; return false; }
        public bool TryGetPlanetArchetypeByKind(PlanetKind planetType, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) { planet = null; return false; }
        public bool TryGetCityBuilding(string id, [NotNullWhen(true)] out CityBuildingDefinition? building) { building = null; return false; }
        public bool TryGetCityBuildingByLandmark(CityLandmarkKind landmarkKind, [NotNullWhen(true)] out CityBuildingDefinition? building) { building = null; return false; }
    }
}
