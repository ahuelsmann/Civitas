using System.Globalization;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Application.Catalogs;

public sealed partial class JsonGameContentCatalogLoader
{
    private static BiomeDefinition? MapBiomeDto(
        BiomeCatalogDto dto,
        int index,
        string fileName,
        BiomeDefinition? existing,
        IReadOnlySet<string> presentFields,
        List<string> errors)
    {
        string context = BuildContext("Biome", dto.Id, index, fileName);
        bool valid = true;
        valid &= RequireNonWhitespace(dto.Id, context, "id", errors);

        string displayNameKey = existing?.DisplayNameKey ?? string.Empty;
        if (existing is null || presentFields.Contains("displayNameKey"))
        {
            valid &= RequireNonWhitespace(dto.DisplayNameKey, context, "displayNameKey", errors);
            displayNameKey = dto.DisplayNameKey ?? string.Empty;
        }

        TerrainKind terrainType = existing?.TerrainType ?? default;
        if (existing is null || presentFields.Contains("terrainType"))
        {
            valid &= TryParseDefinedEnum(dto.TerrainType, context, "terrainType", errors, out terrainType);
        }

        int movementCost = existing?.MovementCost ?? 0;
        if (existing is null || presentFields.Contains("movementCost"))
        {
            valid &= RequireInt(dto.MovementCost, context, "movementCost", errors, out movementCost);
        }

        bool passable = existing?.Passable ?? false;
        if (existing is null || presentFields.Contains("passable"))
        {
            valid &= RequireBool(dto.Passable, context, "passable", errors, out passable);
        }

        int baseFood = existing?.BaseFood ?? 0;
        if (presentFields.Contains("baseFood"))
        {
            valid &= RequireInt(dto.BaseFood, context, "baseFood", errors, out baseFood);
        }

        int baseMaterials = existing?.BaseMaterials ?? 0;
        if (presentFields.Contains("baseMaterials"))
        {
            valid &= RequireInt(dto.BaseMaterials, context, "baseMaterials", errors, out baseMaterials);
        }

        int baseEnergy = existing?.BaseEnergy ?? 0;
        if (presentFields.Contains("baseEnergy"))
        {
            valid &= RequireInt(dto.BaseEnergy, context, "baseEnergy", errors, out baseEnergy);
        }

        int baseCredits = existing?.BaseCredits ?? 0;
        if (presentFields.Contains("baseCredits"))
        {
            valid &= RequireInt(dto.BaseCredits, context, "baseCredits", errors, out baseCredits);
        }

        valid &= TryResolveArrayIfPresent(dto.Tags, existing?.Tags, context, "tags", presentFields, errors, out IReadOnlyList<string>? tags);

        if (!valid)
        {
            return null;
        }

        return new BiomeDefinition(
            dto.Id!,
            terrainType,
            displayNameKey,
            movementCost,
            baseFood,
            baseMaterials,
            baseEnergy,
            baseCredits,
            passable,
            tags);
    }

    private static UnitDefinition? MapUnitDto(
        UnitCatalogDto dto,
        int index,
        string fileName,
        UnitDefinition? existing,
        IReadOnlySet<string> presentFields,
        List<string> errors)
    {
        string context = BuildContext("Unit", dto.Id, index, fileName);
        bool valid = true;
        valid &= RequireNonWhitespace(dto.Id, context, "id", errors);

        string displayNameKey = existing?.DisplayNameKey ?? string.Empty;
        if (existing is null || presentFields.Contains("displayNameKey"))
        {
            valid &= RequireNonWhitespace(dto.DisplayNameKey, context, "displayNameKey", errors);
            displayNameKey = dto.DisplayNameKey ?? string.Empty;
        }

        UnitKind? unitType = existing?.UnitType;
        if (presentFields.Contains("unitType"))
        {
            if (existing?.UnitType is { } && dto.UnitType is null)
            {
                errors.Add($"{context} cannot clear built-in anchor field 'unitType' with null.");
                valid = false;
            }
            else
            {
                valid &= TryParseOptionalDefinedEnum(dto.UnitType, context, "unitType", errors, out unitType);
            }
        }

        SpaceUnitKind? spaceUnitType = existing?.SpaceUnitType;
        if (presentFields.Contains("spaceUnitType"))
        {
            if (existing?.SpaceUnitType is { } && dto.SpaceUnitType is null)
            {
                errors.Add($"{context} cannot clear built-in anchor field 'spaceUnitType' with null.");
                valid = false;
            }
            else
            {
                valid &= TryParseOptionalDefinedEnum(dto.SpaceUnitType, context, "spaceUnitType", errors, out spaceUnitType);
            }
        }

        int maxHealth = existing?.MaxHealth ?? 0;
        if (existing is null || presentFields.Contains("maxHealth"))
        {
            valid &= RequireInt(dto.MaxHealth, context, "maxHealth", errors, out maxHealth);
        }

        int movementPoints = existing?.MovementPoints ?? 0;
        if (existing is null || presentFields.Contains("movementPoints"))
        {
            valid &= RequireInt(dto.MovementPoints, context, "movementPoints", errors, out movementPoints);
        }

        int sightRange = existing?.SightRange ?? 0;
        if (existing is null || presentFields.Contains("sightRange"))
        {
            valid &= RequireInt(dto.SightRange, context, "sightRange", errors, out sightRange);
        }

        int attackStrength = existing?.AttackStrength ?? 0;
        if (existing is null || presentFields.Contains("attackStrength"))
        {
            valid &= RequireInt(dto.AttackStrength, context, "attackStrength", errors, out attackStrength);
        }

        int defenseStrength = existing?.DefenseStrength ?? 0;
        if (existing is null || presentFields.Contains("defenseStrength"))
        {
            valid &= RequireInt(dto.DefenseStrength, context, "defenseStrength", errors, out defenseStrength);
        }

        int actionPoints = existing?.ActionPoints ?? 1;
        if (presentFields.Contains("actionPoints"))
        {
            valid &= RequireInt(dto.ActionPoints, context, "actionPoints", errors, out actionPoints);
        }

        UnitDomain domain = existing?.Domain ?? default;
        if (existing is null || presentFields.Contains("domain"))
        {
            valid &= TryParseDefinedEnum(dto.Domain, context, "domain", errors, out domain);
        }

        MapScale layer = existing?.Layer ?? default;
        if (existing is null || presentFields.Contains("layer"))
        {
            valid &= TryParseDefinedEnum(dto.Layer, context, "layer", errors, out layer);
        }

        ResourceYield recruitmentCost = existing?.RecruitmentCost ?? ResourceYield.Zero;
        if (presentFields.Contains("recruitmentCost"))
        {
            if (dto.RecruitmentCost is null)
            {
                errors.Add($"{context} has null object field 'recruitmentCost'.");
                valid = false;
            }
            else
            {
                valid &= dto.RecruitmentCost.TryToYield($"{context}.recruitmentCost", errors, out recruitmentCost);
            }
        }

        valid &= TryResolveArrayIfPresent(dto.Tags, existing?.Tags, context, "tags", presentFields, errors, out IReadOnlyList<string>? tags);

        if (!valid)
        {
            return null;
        }

        return new UnitDefinition(
            dto.Id!,
            unitType,
            presentFields.Contains("civilizationId") ? dto.CivilizationId : existing?.CivilizationId,
            presentFields.Contains("variantId") ? dto.VariantId : existing?.VariantId,
            displayNameKey,
            maxHealth,
            movementPoints,
            sightRange,
            attackStrength,
            defenseStrength,
            domain,
            layer,
            tags,
            spaceUnitType,
            actionPoints,
            recruitmentCost,
            presentFields.Contains("archetypeId") ? dto.ArchetypeId : existing?.ArchetypeId,
            presentFields.Contains("modelKey") ? dto.ModelKey : existing?.ModelKey,
            presentFields.Contains("emblemKey") ? dto.EmblemKey : existing?.EmblemKey);
    }

    private static SiteDefinition? MapSiteDto(
        SiteCatalogDto dto,
        int index,
        string fileName,
        SiteDefinition? existing,
        IReadOnlySet<string> presentFields,
        List<string> errors)
    {
        string context = BuildContext("Site", dto.Id, index, fileName);
        bool valid = true;
        valid &= RequireNonWhitespace(dto.Id, context, "id", errors);

        string displayNameKey = existing?.DisplayNameKey ?? string.Empty;
        if (existing is null || presentFields.Contains("displayNameKey"))
        {
            valid &= RequireNonWhitespace(dto.DisplayNameKey, context, "displayNameKey", errors);
            displayNameKey = dto.DisplayNameKey ?? string.Empty;
        }

        SpecializedSiteKind siteKind = existing?.SiteKind ?? default;
        if (existing is null || presentFields.Contains("siteKind"))
        {
            valid &= TryParseDefinedEnum(dto.SiteKind, context, "siteKind", errors, out siteKind);
        }

        bool hasMaterialsField = presentFields.Contains("buildCostMaterials");
        int buildCostMaterials = existing?.BuildCostMaterials ?? 0;
        if (existing is null || hasMaterialsField)
        {
            valid &= RequireInt(dto.BuildCostMaterials, context, "buildCostMaterials", errors, out buildCostMaterials);
        }

        int maintenanceCredits = existing?.MaintenanceCredits ?? 0;
        if (existing is null || presentFields.Contains("maintenanceCredits"))
        {
            valid &= RequireInt(dto.MaintenanceCredits, context, "maintenanceCredits", errors, out maintenanceCredits);
        }

        ResourceYield yieldBonus = existing?.YieldBonus ?? ResourceYield.Zero;
        if (existing is null || presentFields.Contains("yieldBonus"))
        {
            if (dto.YieldBonus is null)
            {
                errors.Add($"{context} is missing required field 'yieldBonus'.");
                valid = false;
            }
            else
            {
                valid &= dto.YieldBonus.TryToYield($"{context}.yieldBonus", errors, out yieldBonus);
            }
        }

        bool hasBuildCostField = presentFields.Contains("buildCost");
        ResourceYield buildCost = existing?.BuildCost ?? default;
        if (hasBuildCostField)
        {
            if (dto.BuildCost is null)
            {
                errors.Add($"{context} has null object field 'buildCost'.");
                valid = false;
            }
            else
            {
                valid &= dto.BuildCost.TryToYield($"{context}.buildCost", errors, out buildCost);
            }
        }

        if (valid)
        {
            if (hasBuildCostField && dto.BuildCost is not null)
            {
                if (hasMaterialsField)
                {
                    if (buildCostMaterials != buildCost.Materials)
                    {
                        errors.Add($"{context} has mismatched buildCostMaterials ({buildCostMaterials}) and buildCost.materials ({buildCost.Materials}).");
                        valid = false;
                    }
                }
                else
                {
                    buildCostMaterials = buildCost.Materials;
                }
            }
            else if (hasMaterialsField && existing is not null)
            {
                if (buildCostMaterials < 0)
                {
                    errors.Add($"{context} has negative buildCostMaterials ({buildCostMaterials}).");
                    valid = false;
                }
                else
                {
                    buildCost = new ResourceYield(
                        food: existing.BuildCost.Food,
                        materials: buildCostMaterials,
                        energy: existing.BuildCost.Energy,
                        credits: existing.BuildCost.Credits,
                        spaceMetals: existing.BuildCost.SpaceMetals,
                        fusionFuel: existing.BuildCost.FusionFuel,
                        exotics: existing.BuildCost.Exotics);
                }
            }
        }

        int workedTileRadius = existing?.WorkedTileRadius ?? 0;
        if (presentFields.Contains("workedTileRadius"))
        {
            valid &= RequireInt(dto.WorkedTileRadius, context, "workedTileRadius", errors, out workedTileRadius);
        }

        int visionRadius = existing?.VisionRadius ?? 2;
        if (presentFields.Contains("visionRadius"))
        {
            valid &= RequireInt(dto.VisionRadius, context, "visionRadius", errors, out visionRadius);
        }

        int defenseBonus = existing?.DefenseBonus ?? 0;
        if (presentFields.Contains("defenseBonus"))
        {
            valid &= RequireInt(dto.DefenseBonus, context, "defenseBonus", errors, out defenseBonus);
        }

        int borderTariffBonus = existing?.BorderTariffBonus ?? 0;
        if (presentFields.Contains("borderTariffBonus"))
        {
            valid &= RequireInt(dto.BorderTariffBonus, context, "borderTariffBonus", errors, out borderTariffBonus);
        }

        bool isConcealed = existing?.IsConcealed ?? false;
        if (presentFields.Contains("isConcealed"))
        {
            valid &= RequireBool(dto.IsConcealed, context, "isConcealed", errors, out isConcealed);
        }

        bool isRestrictedAccess = existing?.IsRestrictedAccess ?? false;
        if (presentFields.Contains("isRestrictedAccess"))
        {
            valid &= RequireBool(dto.IsRestrictedAccess, context, "isRestrictedAccess", errors, out isRestrictedAccess);
        }

        valid &= TryResolveArrayIfPresent(dto.Tags, existing?.Tags, context, "tags", presentFields, errors, out IReadOnlyList<string>? tags);

        if (!valid)
        {
            return null;
        }

        return new SiteDefinition(
            dto.Id!,
            siteKind,
            displayNameKey,
            buildCostMaterials,
            maintenanceCredits,
            yieldBonus,
            presentFields.Contains("unlockTechId") ? dto.UnlockTechId : existing?.UnlockTechId,
            tags,
            buildCost,
            workedTileRadius,
            visionRadius,
            defenseBonus,
            borderTariffBonus,
            isConcealed,
            isRestrictedAccess);
    }

    private static TechDefinition? MapTechDto(
        TechCatalogDto dto,
        int index,
        string fileName,
        TechDefinition? existing,
        IReadOnlySet<string> presentFields,
        List<string> errors)
    {
        string context = BuildContext("Tech", dto.Id, index, fileName);
        bool valid = true;
        valid &= RequireNonWhitespace(dto.Id, context, "id", errors);

        string displayNameKey = existing?.DisplayNameKey ?? string.Empty;
        if (existing is null || presentFields.Contains("displayNameKey"))
        {
            valid &= RequireNonWhitespace(dto.DisplayNameKey, context, "displayNameKey", errors);
            displayNameKey = dto.DisplayNameKey ?? string.Empty;
        }

        ProgressionEra era = existing?.Era ?? default;
        if (existing is null || presentFields.Contains("era"))
        {
            valid &= TryParseDefinedEnum(dto.Era, context, "era", errors, out era);
        }

        int researchCost = existing?.ResearchCost ?? 0;
        if (existing is null || presentFields.Contains("researchCost"))
        {
            valid &= RequireInt(dto.ResearchCost, context, "researchCost", errors, out researchCost);
        }

        int researchTurns = existing?.ResearchTurns ?? 0;
        if (presentFields.Contains("researchTurns"))
        {
            valid &= RequireInt(dto.ResearchTurns, context, "researchTurns", errors, out researchTurns);
        }

        bool hasExplicitPrerequisiteTechIds = existing is not null || presentFields.Contains("prerequisiteTechIds");
        valid &= TryResolveArrayIfPresent(dto.PrerequisiteTechIds, existing?.PrerequisiteTechIds, context, "prerequisiteTechIds", presentFields, errors, out IReadOnlyList<string>? prerequisiteTechIds);
        valid &= TryResolveArrayIfPresent(dto.UnlocksUnitIds, existing?.UnlocksUnitIds, context, "unlocksUnitIds", presentFields, errors, out IReadOnlyList<string>? unlocksUnitIds);
        valid &= TryResolveArrayIfPresent(dto.UnlocksSiteIds, existing?.UnlocksSiteIds, context, "unlocksSiteIds", presentFields, errors, out IReadOnlyList<string>? unlocksSiteIds);
        valid &= TryResolveArrayIfPresent(dto.Tags, existing?.Tags, context, "tags", presentFields, errors, out IReadOnlyList<string>? tags);

        if (!valid)
        {
            return null;
        }

        return new TechDefinition(
            dto.Id!,
            displayNameKey,
            era,
            researchCost,
            prerequisiteTechIds,
            unlocksUnitIds,
            unlocksSiteIds,
            tags,
            hasExplicitPrerequisiteTechIds,
            researchTurns);
    }

    private static PlanetArchetypeDefinition? MapPlanetDto(
        PlanetArchetypeCatalogDto dto,
        int index,
        string fileName,
        PlanetArchetypeDefinition? existing,
        IReadOnlySet<string> presentFields,
        List<string> errors)
    {
        string context = BuildContext("PlanetArchetype", dto.Id, index, fileName);
        bool valid = true;
        valid &= RequireNonWhitespace(dto.Id, context, "id", errors);

        string displayNameKey = existing?.DisplayNameKey ?? string.Empty;
        if (existing is null || presentFields.Contains("displayNameKey"))
        {
            valid &= RequireNonWhitespace(dto.DisplayNameKey, context, "displayNameKey", errors);
            displayNameKey = dto.DisplayNameKey ?? string.Empty;
        }

        PlanetKind planetType = existing?.PlanetType ?? default;
        if (existing is null || presentFields.Contains("planetType"))
        {
            valid &= TryParseDefinedEnum(dto.PlanetType, context, "planetType", errors, out planetType);
        }

        PlanetBodyKind? bodyKind = existing?.BodyKind;
        if (presentFields.Contains("bodyKind"))
        {
            valid &= TryParseDefinedEnum(dto.BodyKind, context, "bodyKind", errors, out PlanetBodyKind parsedBodyKind);
            bodyKind = parsedBodyKind;
        }

        int defaultWidth = existing?.DefaultWidth ?? 0;
        if (existing is null || presentFields.Contains("defaultWidth"))
        {
            valid &= RequireInt(dto.DefaultWidth, context, "defaultWidth", errors, out defaultWidth);
        }

        int defaultHeight = existing?.DefaultHeight ?? 0;
        if (existing is null || presentFields.Contains("defaultHeight"))
        {
            valid &= RequireInt(dto.DefaultHeight, context, "defaultHeight", errors, out defaultHeight);
        }

        bool hasAtmosphere = existing?.HasAtmosphere ?? false;
        if (existing is null || presentFields.Contains("hasAtmosphere"))
        {
            valid &= RequireBool(dto.HasAtmosphere, context, "hasAtmosphere", errors, out hasAtmosphere);
        }

        bool hasOcean = existing?.HasOcean ?? false;
        if (existing is null || presentFields.Contains("hasOcean"))
        {
            valid &= RequireBool(dto.HasOcean, context, "hasOcean", errors, out hasOcean);
        }

        IReadOnlyList<string>? allowedBiomeIds = existing?.AllowedBiomeIds;
        if (existing is null || presentFields.Contains("allowedBiomeIds"))
        {
            if (dto.AllowedBiomeIds is null)
            {
                errors.Add($"{context} is missing required field 'allowedBiomeIds'.");
                valid = false;
            }
            else
            {
                allowedBiomeIds = dto.AllowedBiomeIds;
            }
        }

        valid &= TryResolveArrayIfPresent(dto.Tags, existing?.Tags, context, "tags", presentFields, errors, out IReadOnlyList<string>? tags);

        if (!valid)
        {
            return null;
        }

        return new PlanetArchetypeDefinition(
            dto.Id!,
            planetType,
            displayNameKey,
            defaultWidth,
            defaultHeight,
            hasAtmosphere,
            hasOcean,
            allowedBiomeIds,
            tags,
            bodyKind ?? PlanetBodyKind.Terrestrial);
    }

    private static string BuildContext(string category, string? id, int index, string fileName) =>
        string.IsNullOrWhiteSpace(id)
            ? $"{category}[{index}] in '{fileName}'"
            : $"{category} '{id}' in '{fileName}'";

    private static bool RequireNonWhitespace(string? value, string context, string field, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"{context} is missing required non-empty field '{field}'.");
            return false;
        }

        return true;
    }

    private static bool TryResolveArrayIfPresent(
        string[]? dtoValue,
        IReadOnlyList<string>? existingValue,
        string context,
        string field,
        IReadOnlySet<string> presentFields,
        List<string> errors,
        out IReadOnlyList<string>? resolved)
    {
        if (!presentFields.Contains(field))
        {
            resolved = existingValue;
            return true;
        }

        if (dtoValue is null)
        {
            errors.Add($"{context} has null array field '{field}'.");
            resolved = null;
            return false;
        }

        resolved = dtoValue;
        return true;
    }

    private static bool RequireInt(int? value, string context, string field, List<string> errors, out int resolved)
    {
        if (!value.HasValue)
        {
            errors.Add($"{context} is missing required integer field '{field}'.");
            resolved = 0;
            return false;
        }

        resolved = value.Value;
        return true;
    }

    private static bool RequireBool(bool? value, string context, string field, List<string> errors, out bool resolved)
    {
        if (!value.HasValue)
        {
            errors.Add($"{context} is missing required boolean field '{field}'.");
            resolved = false;
            return false;
        }

        resolved = value.Value;
        return true;
    }

    private static bool TryParseDefinedEnum<TEnum>(
        string? raw,
        string context,
        string field,
        List<string> errors,
        out TEnum value)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            errors.Add($"{context} is missing required field '{field}'.");
            value = default;
            return false;
        }

        if (raw.Contains(',', StringComparison.Ordinal) ||
            int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ||
            !Enum.TryParse(raw, ignoreCase: true, out value) ||
            !Enum.IsDefined(value))
        {
            errors.Add($"{context} has invalid {typeof(TEnum).Name} value '{raw}' for '{field}'.");
            value = default;
            return false;
        }

        return true;
    }

    private static bool TryParseOptionalDefinedEnum<TEnum>(
        string? raw,
        string context,
        string field,
        List<string> errors,
        out TEnum? value)
        where TEnum : struct, Enum
    {
        if (raw is null)
        {
            value = null;
            return true;
        }

        if (TryParseDefinedEnum(raw, context, field, errors, out TEnum parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }
}
