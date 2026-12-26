using Civitas.Core.City;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Strict fail-closed validator verifying ID uniqueness, non-negative costs/stats, enum validity,
/// cross-catalog reference integrity, and acyclic technology prerequisite graphs.
/// </summary>
public static partial class GameContentCatalogValidator
{
    /// <summary>Maximum permitted tile count for a single planet archetype (bounds terrain generation memory).</summary>
    public const long MaxPlanetTotalTiles = 4_194_304;

    /// <summary>Maximum permitted technology entries in a catalog (bounds progression graph work).</summary>
    public const int MaxTechCount = 512;

    /// <summary>
    /// Validates <paramref name="catalog"/> and returns all detected validation errors (empty when valid).
    /// </summary>
    public static IReadOnlyList<string> Validate(IGameContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var errors = new List<string>();
        HashSet<string> biomeIds = ValidateBiomes(
            catalog.Biomes,
            errors,
            out Dictionary<string, BiomeDefinition> biomesById);
        HashSet<string> unitIds = ValidateUnits(catalog.Units, errors);
        HashSet<string> siteIds = ValidateSites(catalog.Sites, errors);

        int beforeTechs = errors.Count;
        HashSet<string> techIds = ValidateTechs(catalog.Techs, errors);
        bool techsValid = errors.Count == beforeTechs;

        ValidateSiteTechReferences(catalog.Sites, techIds, errors);

        int beforeTechRefs = errors.Count;
        ValidateTechReferencesAndCycles(catalog.Techs, techIds, unitIds, siteIds, errors);
        bool techRefsValid = errors.Count == beforeTechRefs;

        if (techsValid && techRefsValid)
        {
            if (catalog.Techs.Count > MaxTechCount)
            {
                errors.Add($"Catalog Techs count ({catalog.Techs.Count}) exceeds maximum allowed ({MaxTechCount}).");
            }
            else
            {
                try
                {
                    _ = PlanetTurnSession.BuildProgressionGraph(catalog);
                }
                catch (ArgumentException ex)
                {
                    errors.Add($"Technology progression graph constraint violated: {ex.Message}");
                }
            }
        }

        ValidatePlanets(catalog.PlanetArchetypes, catalog.Biomes, biomeIds, biomesById, errors);
        ValidateCityBuildings(catalog.CityBuildings, techIds, errors);

        return errors.Count == 0 ? Array.Empty<string>() : errors.AsReadOnly();
    }

    /// <summary>
    /// Validates <paramref name="catalog"/> and throws <see cref="GameContentCatalogValidationException"/>
    /// containing all errors if any check fails.
    /// </summary>
    public static void ValidateAndThrow(IGameContentCatalog catalog)
    {
        IReadOnlyList<string> errors = Validate(catalog);
        if (errors.Count > 0)
        {
            throw new GameContentCatalogValidationException(errors);
        }
    }

    private static HashSet<string> ValidateBiomes(
        IReadOnlyList<BiomeDefinition> biomes,
        List<string> errors,
        out Dictionary<string, BiomeDefinition> biomesById)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        biomesById = new Dictionary<string, BiomeDefinition>(StringComparer.Ordinal);
        if (biomes is null)
        {
            errors.Add("Catalog Biomes collection must not be null.");
            return ids;
        }

        for (int i = 0; i < biomes.Count; i++)
        {
            BiomeDefinition? biome = biomes[i];
            if (biome is null)
            {
                errors.Add($"Biome entry at index {i} must not be null.");
                continue;
            }

            RegisterEntryId("Biome", i, biome.Id, biome.DisplayNameKey, ids, errors);
            if (!Enum.IsDefined(biome.TerrainType))
            {
                errors.Add($"Biome '{biome.Id}' has undefined TerrainType '{biome.TerrainType}'.");
            }
            else if (!string.IsNullOrWhiteSpace(biome.Id))
            {
                biomesById.TryAdd(biome.Id, biome);
            }

            ValidateNonNegative("Biome", biome.Id, nameof(biome.MovementCost), biome.MovementCost, errors);
            if (biome.Passable && biome.MovementCost < 1)
            {
                errors.Add($"Passable biome '{biome.Id}' must have MovementCost >= 1 (got {biome.MovementCost}).");
            }

            ValidateNonNegative("Biome", biome.Id, nameof(biome.BaseFood), biome.BaseFood, errors);
            ValidateNonNegative("Biome", biome.Id, nameof(biome.BaseMaterials), biome.BaseMaterials, errors);
            ValidateNonNegative("Biome", biome.Id, nameof(biome.BaseEnergy), biome.BaseEnergy, errors);
            ValidateNonNegative("Biome", biome.Id, nameof(biome.BaseCredits), biome.BaseCredits, errors);
            ValidateTags("Biome", biome.Id, biome.Tags, errors);
        }

        return ids;
    }

    private static HashSet<string> ValidateUnits(IReadOnlyList<UnitDefinition> units, List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var civVariants = new HashSet<(string CivilizationId, string VariantId, string ArchetypeId)>();
        if (units is null)
        {
            errors.Add("Catalog Units collection must not be null.");
            return ids;
        }

        for (int i = 0; i < units.Count; i++)
        {
            UnitDefinition? unit = units[i];
            if (unit is null)
            {
                errors.Add($"Unit entry at index {i} must not be null.");
                continue;
            }

            RegisterEntryId("Unit", i, unit.Id, unit.DisplayNameKey, ids, errors);

            if (unit.UnitType.HasValue && !Enum.IsDefined(unit.UnitType.Value))
            {
                errors.Add($"Unit '{unit.Id}' has undefined UnitType '{unit.UnitType.Value}'.");
            }

            if (unit.SpaceUnitType.HasValue && !Enum.IsDefined(unit.SpaceUnitType.Value))
            {
                errors.Add($"Unit '{unit.Id}' has undefined SpaceUnitType '{unit.SpaceUnitType.Value}'.");
            }

            if (!Enum.IsDefined(unit.Domain))
            {
                errors.Add($"Unit '{unit.Id}' has undefined Domain '{unit.Domain}'.");
            }

            if (!Enum.IsDefined(unit.Layer))
            {
                errors.Add($"Unit '{unit.Id}' has undefined Layer '{unit.Layer}'.");
            }

            bool isSpaceLayer = unit.Layer is MapScale.StarSystem or MapScale.Galaxy;
            if (unit.Domain == UnitDomain.Space && !isSpaceLayer)
            {
                errors.Add($"Unit '{unit.Id}' with Domain 'Space' must use Layer 'StarSystem' or 'Galaxy'.");
            }

            if (unit.Domain != UnitDomain.Space && isSpaceLayer)
            {
                errors.Add($"Unit '{unit.Id}' with Layer '{unit.Layer}' must use Domain 'Space'.");
            }

            if (unit.Layer == MapScale.Planet && unit.Domain == UnitDomain.Land && !unit.UnitType.HasValue)
            {
                errors.Add($"Unit '{unit.Id}' with Domain 'Land' and Layer 'Planet' must specify UnitType.");
            }

            if (unit.UnitType.HasValue)
            {
                UnitDomain expectedDomain = Enum.IsDefined(unit.UnitType.Value)
                    ? unit.UnitType.Value.GetDomain()
                    : UnitDomain.Land;
                if (unit.Layer != MapScale.Planet || unit.Domain != expectedDomain)
                {
                    errors.Add($"Unit '{unit.Id}' with planetary UnitType '{unit.UnitType.Value}' must use Domain '{expectedDomain}' and Layer 'Planet'.");
                }
            }

            if (unit.SpaceUnitType.HasValue && (!isSpaceLayer || unit.Domain != UnitDomain.Space))
            {
                errors.Add($"Unit '{unit.Id}' with SpaceUnitType '{unit.SpaceUnitType.Value}' must use Domain 'Space' and a space Layer.");
            }

            if (TryGetRequiredBuiltInSpaceUnitType(unit.Id) is { } requiredSpaceUnitType &&
                (unit.SpaceUnitType != requiredSpaceUnitType ||
                 unit.Layer != MapScale.StarSystem ||
                 unit.CivilizationId is not null))
            {
                errors.Add($"Built-in space unit '{unit.Id}' must preserve CivilizationId null, SpaceUnitType '{requiredSpaceUnitType}', and Layer 'StarSystem'.");
            }

            if (unit.CivilizationId is not null && string.IsNullOrWhiteSpace(unit.CivilizationId))
            {
                errors.Add($"Unit '{unit.Id}' CivilizationId must be null or a non-whitespace identifier.");
            }

            if (unit.VariantId is not null && string.IsNullOrWhiteSpace(unit.VariantId))
            {
                errors.Add($"Unit '{unit.Id}' VariantId must be null or a non-whitespace identifier.");
            }

            if (unit.ArchetypeId is not null && string.IsNullOrWhiteSpace(unit.ArchetypeId))
            {
                errors.Add($"Unit '{unit.Id}' ArchetypeId must be null or a non-whitespace identifier.");
            }

            if (unit.ModelKey is not null && string.IsNullOrWhiteSpace(unit.ModelKey))
            {
                errors.Add($"Unit '{unit.Id}' ModelKey must be null or a non-whitespace identifier.");
            }

            if (unit.EmblemKey is not null && string.IsNullOrWhiteSpace(unit.EmblemKey))
            {
                errors.Add($"Unit '{unit.Id}' EmblemKey must be null or a non-whitespace identifier.");
            }

            if (!string.IsNullOrWhiteSpace(unit.VariantId))
            {
                (string, string, string) variantKey = (
                    (unit.CivilizationId ?? string.Empty).ToUpperInvariant(),
                    unit.VariantId.ToUpperInvariant(),
                    (unit.ArchetypeId ?? string.Empty).ToUpperInvariant());
                if (!civVariants.Add(variantKey))
                {
                    errors.Add($"Duplicate civilization unit variant '{unit.CivilizationId ?? "*"}:{unit.VariantId}:{unit.ArchetypeId ?? "*"}' on unit '{unit.Id}'.");
                }
            }

            ValidatePositive("Unit", unit.Id, nameof(unit.MaxHealth), unit.MaxHealth, errors);
            ValidatePositive("Unit", unit.Id, nameof(unit.MovementPoints), unit.MovementPoints, errors);
            ValidatePositive("Unit", unit.Id, nameof(unit.ActionPoints), unit.ActionPoints, errors);
            ValidateNonNegative("Unit", unit.Id, nameof(unit.SightRange), unit.SightRange, errors);
            ValidateNonNegative("Unit", unit.Id, nameof(unit.AttackStrength), unit.AttackStrength, errors);
            ValidateNonNegative("Unit", unit.Id, nameof(unit.DefenseStrength), unit.DefenseStrength, errors);
            ValidateTags("Unit", unit.Id, unit.Tags, errors);
        }

        return ids;
    }

    private static Space.SpaceUnitKind? TryGetRequiredBuiltInSpaceUnitType(string unitId) =>
        unitId switch
        {
            "unit.space_probe" => Space.SpaceUnitKind.SpaceProbe,
            "unit.colony_ship" => Space.SpaceUnitKind.ColonyShip,
            "unit.freighter" => Space.SpaceUnitKind.Freighter,
            "unit.sensor_buoy" => Space.SpaceUnitKind.SensorBuoy,
            "unit.mining_vessel" => Space.SpaceUnitKind.MiningVessel,
            _ => null,
        };

    private static HashSet<string> ValidateSites(IReadOnlyList<SiteDefinition> sites, List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var siteKinds = new HashSet<Civitas.Core.Sites.SpecializedSiteKind>();
        if (sites is null)
        {
            errors.Add("Catalog Sites collection must not be null.");
            return ids;
        }

        for (int i = 0; i < sites.Count; i++)
        {
            SiteDefinition? site = sites[i];
            if (site is null)
            {
                errors.Add($"Site entry at index {i} must not be null.");
                continue;
            }

            RegisterEntryId("Site", i, site.Id, site.DisplayNameKey, ids, errors);
            if (!Enum.IsDefined(site.SiteKind))
            {
                errors.Add($"Site '{site.Id}' has undefined SiteKind '{site.SiteKind}'.");
            }
            else if (!siteKinds.Add(site.SiteKind))
            {
                errors.Add($"Duplicate SiteKind '{site.SiteKind}' on site '{site.Id}'; each SpecializedSiteKind can only be registered once.");
            }

            ValidateNonNegative("Site", site.Id, nameof(site.BuildCostMaterials), site.BuildCostMaterials, errors);
            if (site.BuildCost != default && site.BuildCostMaterials != site.BuildCost.Materials)
            {
                errors.Add($"Site '{site.Id}' has mismatched BuildCostMaterials ({site.BuildCostMaterials}) and BuildCost.Materials ({site.BuildCost.Materials}).");
            }

            ValidateNonNegative("Site", site.Id, nameof(site.MaintenanceCredits), site.MaintenanceCredits, errors);
            ValidateNonNegative("Site", site.Id, nameof(site.WorkedTileRadius), site.WorkedTileRadius, errors);
            ValidateNonNegative("Site", site.Id, nameof(site.VisionRadius), site.VisionRadius, errors);
            ValidateNonNegative("Site", site.Id, nameof(site.DefenseBonus), site.DefenseBonus, errors);
            ValidateNonNegative("Site", site.Id, nameof(site.BorderTariffBonus), site.BorderTariffBonus, errors);
            ValidateTags("Site", site.Id, site.Tags, errors);
        }

        return ids;
    }

    private static HashSet<string> ValidateTechs(IReadOnlyList<TechDefinition> techs, List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (techs is null)
        {
            errors.Add("Catalog Techs collection must not be null.");
            return ids;
        }

        for (int i = 0; i < techs.Count; i++)
        {
            TechDefinition? tech = techs[i];
            if (tech is null)
            {
                errors.Add($"Tech entry at index {i} must not be null.");
                continue;
            }

            RegisterEntryId("Tech", i, tech.Id, tech.DisplayNameKey, ids, errors);
            if (!Enum.IsDefined(tech.Era))
            {
                errors.Add($"Tech '{tech.Id}' has undefined Era '{tech.Era}'.");
            }

            ValidateNonNegative("Tech", tech.Id, nameof(tech.ResearchCost), tech.ResearchCost, errors);
            ValidateNonNegative("Tech", tech.Id, nameof(tech.ResearchTurns), tech.ResearchTurns, errors);
            ValidateTags("Tech", tech.Id, tech.Tags, errors);
        }

        return ids;
    }

    private static void ValidateSiteTechReferences(
        IReadOnlyList<SiteDefinition>? sites,
        HashSet<string> techIds,
        List<string> errors)
    {
        if (sites is null)
        {
            return;
        }

        foreach (SiteDefinition? site in sites)
        {
            if (site is null || site.UnlockTechId is null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(site.UnlockTechId))
            {
                errors.Add($"Site '{site.Id}' UnlockTechId must be null or a non-whitespace technology ID.");
            }
            else if (!techIds.Contains(site.UnlockTechId))
            {
                errors.Add($"Site '{site.Id}' references unknown UnlockTechId '{site.UnlockTechId}'.");
            }
        }
    }

    private static void ValidateCityBuildings(
        IReadOnlyList<CityBuildingDefinition> buildings,
        HashSet<string> techIds,
        List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var landmarks = new HashSet<CityLandmarkKind>();
        if (buildings is null)
        {
            errors.Add("Catalog CityBuildings collection must not be null.");
            return;
        }

        for (int i = 0; i < buildings.Count; i++)
        {
            CityBuildingDefinition? building = buildings[i];
            if (building is null)
            {
                errors.Add($"CityBuilding entry at index {i} must not be null.");
                continue;
            }

            RegisterEntryId("CityBuilding", i, building.Id, building.DisplayNameKey, ids, errors);
            if (!Enum.IsDefined(building.LandmarkKind) ||
                building.LandmarkKind is CityLandmarkKind.None or CityLandmarkKind.TownHall)
            {
                errors.Add($"CityBuilding '{building.Id}' has invalid LandmarkKind '{building.LandmarkKind}'.");
            }
            else if (!landmarks.Add(building.LandmarkKind))
            {
                errors.Add($"Duplicate LandmarkKind '{building.LandmarkKind}' on city building '{building.Id}'.");
            }

            ValidatePositive("CityBuilding", building.Id, nameof(building.BuildTurns), building.BuildTurns, errors);
            ValidateNonNegative("CityBuilding", building.Id, nameof(building.PopulationBonus), building.PopulationBonus, errors);
            ValidateNonNegative("CityBuilding", building.Id, nameof(building.DefenseBonus), building.DefenseBonus, errors);
            if (building.UnlockTechId is not null)
            {
                if (string.IsNullOrWhiteSpace(building.UnlockTechId))
                {
                    errors.Add($"CityBuilding '{building.Id}' UnlockTechId must be null or a non-whitespace technology ID.");
                }
                else if (!techIds.Contains(building.UnlockTechId))
                {
                    errors.Add($"CityBuilding '{building.Id}' references unknown UnlockTechId '{building.UnlockTechId}'.");
                }
            }

            ValidateTags("CityBuilding", building.Id, building.Tags, errors);
        }
    }

    private static void ValidateTechReferencesAndCycles(
        IReadOnlyList<TechDefinition>? techs,
        HashSet<string> techIds,
        HashSet<string> unitIds,
        HashSet<string> siteIds,
        List<string> errors)
    {
        if (techs is null)
        {
            return;
        }

        var techMap = new Dictionary<string, TechDefinition>(StringComparer.Ordinal);
        foreach (TechDefinition? tech in techs)
        {
            if (tech is null || string.IsNullOrWhiteSpace(tech.Id))
            {
                continue;
            }

            techMap.TryAdd(tech.Id, tech);
            ValidateReferenceIds("Tech", tech.Id, nameof(tech.PrerequisiteTechIds), tech.PrerequisiteTechIds, techIds, errors, disallowSelfId: tech.Id);
            ValidateReferenceIds("Tech", tech.Id, nameof(tech.UnlocksUnitIds), tech.UnlocksUnitIds, unitIds, errors);
            ValidateReferenceIds("Tech", tech.Id, nameof(tech.UnlocksSiteIds), tech.UnlocksSiteIds, siteIds, errors);
        }

        ProgressionGraph baseline = DefaultProgressionCatalog.CreateGraph();
        var mergedPrereqMap = new Dictionary<string, IReadOnlyList<string>>(
            Math.Max(baseline.Nodes.Count, techMap.Count),
            StringComparer.Ordinal);
        foreach (ProgressionNode node in baseline.Nodes)
        {
            if (node.Tree != ProgressionTreeKind.Technology && techMap.ContainsKey(node.Id))
            {
                errors.Add($"Tech '{node.Id}' collides with built-in {node.Tree} progression node.");
            }

            if (node.Tree == ProgressionTreeKind.Technology &&
                techMap.TryGetValue(node.Id, out TechDefinition? techDef))
            {
                mergedPrereqMap[node.Id] = BuildMergedTechPrerequisites(baseline, node, techDef);
            }
            else
            {
                mergedPrereqMap[node.Id] = node.RequiresNodeIds;
            }
        }

        foreach (TechDefinition tech in techMap.Values)
        {
            mergedPrereqMap.TryAdd(tech.Id, tech.PrerequisiteTechIds);
        }

        var visitState = new Dictionary<string, int>(mergedPrereqMap.Count, StringComparer.Ordinal);
        foreach (string nodeId in mergedPrereqMap.Keys)
        {
            if (visitState.GetValueOrDefault(nodeId) == 0)
            {
                DetectCycle(nodeId, mergedPrereqMap, visitState, errors);
            }
        }
    }

    internal static List<string> BuildMergedTechPrerequisites(
        ProgressionGraph baseline,
        ProgressionNode node,
        TechDefinition techDef)
    {
        var mergedPrerequisites = new List<string>(techDef.PrerequisiteTechIds.Count + node.RequiresNodeIds.Count);
        if (techDef.HasExplicitPrerequisiteTechIds)
        {
            mergedPrerequisites.AddRange(techDef.PrerequisiteTechIds);
        }

        foreach (string reqId in node.RequiresNodeIds)
        {
            if (!baseline.TryGetNode(reqId, out ProgressionNode? reqNode) ||
                !techDef.HasExplicitPrerequisiteTechIds ||
                reqNode.Tree != ProgressionTreeKind.Technology)
            {
                mergedPrerequisites.Add(reqId);
            }
        }

        return mergedPrerequisites;
    }

    private static void DetectCycle(
        string rootId,
        Dictionary<string, IReadOnlyList<string>> prereqMap,
        Dictionary<string, int> visitState,
        List<string> errors)
    {
        var stack = new Stack<(string NodeId, int NextPrereqIndex)>();
        visitState[rootId] = 1;
        stack.Push((rootId, 0));

        while (stack.Count > 0)
        {
            (string nodeId, int index) = stack.Pop();
            IReadOnlyList<string> prereqs = prereqMap[nodeId];
            if (index >= prereqs.Count)
            {
                visitState[nodeId] = 2;
                continue;
            }

            stack.Push((nodeId, index + 1));

            string prereqId = prereqs[index];
            if (string.IsNullOrWhiteSpace(prereqId) ||
                string.Equals(prereqId, nodeId, StringComparison.Ordinal) ||
                !prereqMap.ContainsKey(prereqId))
            {
                continue;
            }

            int state = visitState.GetValueOrDefault(prereqId);
            if (state == 1)
            {
                errors.Add($"Cyclic technology prerequisite detected involving '{nodeId}' and '{prereqId}'.");
            }
            else if (state == 0)
            {
                visitState[prereqId] = 1;
                stack.Push((prereqId, 0));
            }
        }
    }

    private static void RegisterEntryId(
        string category,
        int index,
        string id,
        string displayNameKey,
        HashSet<string> seenIds,
        List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            errors.Add($"{category} entry at index {index} has an empty or whitespace Id.");
        }
        else if (!seenIds.Add(id))
        {
            errors.Add($"Duplicate {category} Id '{id}'.");
        }

        if (string.IsNullOrWhiteSpace(displayNameKey))
        {
            string label = string.IsNullOrWhiteSpace(id) ? $"index {index}" : $"'{id}'";
            errors.Add($"{category} {label} has an empty or whitespace DisplayNameKey.");
        }
    }

    private static void ValidateNonNegative(string category, string id, string field, int value, List<string> errors)
    {
        if (value < 0)
        {
            errors.Add($"{category} '{id}' has negative {field} ({value}).");
        }
    }

    private static void ValidatePositive(string category, string id, string field, int value, List<string> errors)
    {
        if (value < 1)
        {
            errors.Add($"{category} '{id}' must have {field} >= 1 (got {value}).");
        }
    }

    private static void ValidateRange(
        string category,
        string id,
        string field,
        int value,
        int minInclusive,
        int maxInclusive,
        List<string> errors)
    {
        if (value < minInclusive || value > maxInclusive)
        {
            errors.Add($"{category} '{id}' must have {field} in [{minInclusive}, {maxInclusive}] (got {value}).");
        }
    }

    private static void ValidateReferenceIds(
        string category,
        string ownerId,
        string field,
        IReadOnlyList<string> references,
        HashSet<string> validIds,
        List<string> errors,
        string? disallowSelfId = null)
    {
        foreach (string refId in references)
        {
            if (string.IsNullOrWhiteSpace(refId))
            {
                errors.Add($"{category} '{ownerId}' contains an empty reference in {field}.");
            }
            else if (disallowSelfId is not null && string.Equals(refId, disallowSelfId, StringComparison.Ordinal))
            {
                errors.Add($"{category} '{ownerId}' cannot reference itself in {field}.");
            }
            else if (!validIds.Contains(refId))
            {
                errors.Add($"{category} '{ownerId}' references unknown ID '{refId}' in {field}.");
            }
        }
    }

    private static void ValidateTags(string category, string ownerId, IReadOnlyList<string> tags, List<string> errors)
    {
        for (int i = 0; i < tags.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(tags[i]))
            {
                errors.Add($"{category} '{ownerId}' contains an empty or whitespace tag at index {i}.");
            }
        }
    }
}
