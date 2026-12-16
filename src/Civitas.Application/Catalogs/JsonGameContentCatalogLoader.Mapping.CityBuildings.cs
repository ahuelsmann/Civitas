using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;

namespace Civitas.Application.Catalogs;

public sealed partial class JsonGameContentCatalogLoader
{
    private static CityBuildingDefinition? MapCityBuildingDto(
        CityBuildingCatalogDto dto,
        int index,
        string fileName,
        CityBuildingDefinition? existing,
        IReadOnlySet<string> presentFields,
        List<string> errors)
    {
        string context = BuildContext("CityBuilding", dto.Id, index, fileName);
        bool valid = true;
        valid &= RequireNonWhitespace(dto.Id, context, "id", errors);

        string displayNameKey = existing?.DisplayNameKey ?? string.Empty;
        if (existing is null || presentFields.Contains("displayNameKey"))
        {
            valid &= RequireNonWhitespace(dto.DisplayNameKey, context, "displayNameKey", errors);
            displayNameKey = dto.DisplayNameKey ?? string.Empty;
        }

        CityLandmarkKind landmarkKind = existing?.LandmarkKind ?? default;
        if (existing is null || presentFields.Contains("landmarkKind"))
        {
            valid &= TryParseDefinedEnum(dto.LandmarkKind, context, "landmarkKind", errors, out landmarkKind);
        }

        ResourceYield buildCost = existing?.BuildCost ?? ResourceYield.Zero;
        if (existing is null || presentFields.Contains("buildCost"))
        {
            if (dto.BuildCost is null)
            {
                errors.Add($"{context} is missing required field 'buildCost'.");
                valid = false;
            }
            else
            {
                valid &= dto.BuildCost.TryToYield($"{context}.buildCost", errors, out buildCost);
            }
        }

        int buildTurns = existing?.BuildTurns ?? 1;
        if (existing is null || presentFields.Contains("buildTurns"))
        {
            valid &= RequireInt(dto.BuildTurns, context, "buildTurns", errors, out buildTurns);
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

        int populationBonus = existing?.PopulationBonus ?? 0;
        if (presentFields.Contains("populationBonus"))
        {
            valid &= RequireInt(dto.PopulationBonus, context, "populationBonus", errors, out populationBonus);
        }

        int defenseBonus = existing?.DefenseBonus ?? 0;
        if (presentFields.Contains("defenseBonus"))
        {
            valid &= RequireInt(dto.DefenseBonus, context, "defenseBonus", errors, out defenseBonus);
        }

        valid &= TryResolveArrayIfPresent(dto.Tags, existing?.Tags, context, "tags", presentFields, errors, out IReadOnlyList<string>? tags);

        if (!valid)
        {
            return null;
        }

        return new CityBuildingDefinition(
            dto.Id!,
            landmarkKind,
            displayNameKey,
            buildCost,
            buildTurns,
            yieldBonus,
            populationBonus,
            defenseBonus,
            presentFields.Contains("unlockTechId") ? dto.UnlockTechId : existing?.UnlockTechId,
            tags);
    }
}
