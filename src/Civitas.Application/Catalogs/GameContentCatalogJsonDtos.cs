using Civitas.Core.Economy;

using System.Text.Json.Serialization;

namespace Civitas.Application.Catalogs;

internal sealed class ResourceYieldDto
{
    public int Food { get; set; }

    public int Materials { get; set; }

    public int Energy { get; set; }

    public int Credits { get; set; }

    public int SpaceMetals { get; set; }

    public int FusionFuel { get; set; }

    public int Exotics { get; set; }

    public static ResourceYieldDto FromYield(ResourceYield yield) =>
        new()
        {
            Food = yield.Food,
            Materials = yield.Materials,
            Energy = yield.Energy,
            Credits = yield.Credits,
            SpaceMetals = yield.SpaceMetals,
            FusionFuel = yield.FusionFuel,
            Exotics = yield.Exotics,
        };

    public bool TryToYield(string context, List<string> errors, out ResourceYield yield)
    {
        bool valid = true;
        valid &= CheckNonNegative(context, nameof(Food), Food, errors);
        valid &= CheckNonNegative(context, nameof(Materials), Materials, errors);
        valid &= CheckNonNegative(context, nameof(Energy), Energy, errors);
        valid &= CheckNonNegative(context, nameof(Credits), Credits, errors);
        valid &= CheckNonNegative(context, nameof(SpaceMetals), SpaceMetals, errors);
        valid &= CheckNonNegative(context, nameof(FusionFuel), FusionFuel, errors);
        valid &= CheckNonNegative(context, nameof(Exotics), Exotics, errors);

        yield = valid
            ? new ResourceYield(Food, Materials, Energy, Credits, SpaceMetals, FusionFuel, Exotics)
            : ResourceYield.Zero;
        return valid;
    }

    private static bool CheckNonNegative(string context, string field, int value, List<string> errors)
    {
        if (value < 0)
        {
            errors.Add($"{context} has negative {field} ({value}).");
            return false;
        }

        return true;
    }
}

internal sealed class BiomeCatalogDto
{
    public string? Id { get; set; }

    public string? TerrainType { get; set; }

    public string? DisplayNameKey { get; set; }

    public int? MovementCost { get; set; }

    public int? BaseFood { get; set; }

    public int? BaseMaterials { get; set; }

    public int? BaseEnergy { get; set; }

    public int? BaseCredits { get; set; }

    public bool? Passable { get; set; }

    public string[]? Tags { get; set; }
}

internal sealed class UnitCatalogDto
{
    public string? Id { get; set; }

    public string? UnitType { get; set; }

    public string? SpaceUnitType { get; set; }

    public string? CivilizationId { get; set; }

    public string? VariantId { get; set; }

    public string? ArchetypeId { get; set; }

    public string? ModelKey { get; set; }

    public string? EmblemKey { get; set; }

    public string? DisplayNameKey { get; set; }

    public int? MaxHealth { get; set; }

    public int? MovementPoints { get; set; }

    public int? ActionPoints { get; set; }

    public int? SightRange { get; set; }

    public int? AttackStrength { get; set; }

    public int? DefenseStrength { get; set; }

    public string? Domain { get; set; }

    public string? Layer { get; set; }

    public ResourceYieldDto? RecruitmentCost { get; set; }

    public string[]? Tags { get; set; }
}

internal sealed class SiteCatalogDto
{
    public string? Id { get; set; }

    public string? SiteKind { get; set; }

    public string? DisplayNameKey { get; set; }

    public int? BuildCostMaterials { get; set; }

    public int? MaintenanceCredits { get; set; }

    public ResourceYieldDto? YieldBonus { get; set; }

    public ResourceYieldDto? BuildCost { get; set; }

    public int? WorkedTileRadius { get; set; }

    public int? VisionRadius { get; set; }

    public int? DefenseBonus { get; set; }

    public int? BorderTariffBonus { get; set; }

    public bool? IsConcealed { get; set; }

    public bool? IsRestrictedAccess { get; set; }

    public string? UnlockTechId { get; set; }

    public string[]? Tags { get; set; }
}

internal sealed class TechCatalogDto
{
    public string? Id { get; set; }

    public string? DisplayNameKey { get; set; }

    public string? Era { get; set; }

    public int? ResearchCost { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ResearchTurns { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? PrerequisiteTechIds { get; set; }

    public string[]? UnlocksUnitIds { get; set; }

    public string[]? UnlocksSiteIds { get; set; }

    public string[]? Tags { get; set; }
}

internal sealed class PlanetArchetypeCatalogDto
{
    public string? Id { get; set; }

    public string? PlanetType { get; set; }

    public string? BodyKind { get; set; }

    public string? DisplayNameKey { get; set; }

    public int? DefaultWidth { get; set; }

    public int? DefaultHeight { get; set; }

    public bool? HasAtmosphere { get; set; }

    public bool? HasOcean { get; set; }

    public string[]? AllowedBiomeIds { get; set; }

    public string[]? Tags { get; set; }
}

internal sealed class CityBuildingCatalogDto
{
    public string? Id { get; set; }

    public string? LandmarkKind { get; set; }

    public string? DisplayNameKey { get; set; }

    public ResourceYieldDto? BuildCost { get; set; }

    public int? BuildTurns { get; set; }

    public ResourceYieldDto? YieldBonus { get; set; }

    public int? PopulationBonus { get; set; }

    public int? DefenseBonus { get; set; }

    public string? UnlockTechId { get; set; }

    public string[]? Tags { get; set; }
}
