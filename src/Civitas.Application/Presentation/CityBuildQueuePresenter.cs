using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Read-only presentation model for a single entry inside a city's classic build queue,
/// shared between the HUD build queue panel and the city selection inspector.
/// </summary>
public sealed record CityBuildQueueEntryPresentation(
    int Index,
    CityLandmarkKind Landmark,
    string DisplayName,
    HexCoord TargetCoord,
    int TotalTurns,
    int RemainingTurns,
    int CompletedTurns,
    ResourceYield PaidCost,
    string CostText,
    ResourceYield BonusYield,
    int DefenseBonus,
    int PopulationBonus,
    bool GrantsSpaceport,
    string EffectsText,
    string RowSummaryText,
    string RowDetailText,
    string TooltipText);

/// <summary>
/// Builds localized, catalog-aware presentation data for city build queues and city building tools.
/// </summary>
public static class CityBuildQueuePresenter
{
    /// <summary>
    /// Materializes localized presentation entries for every item in <paramref name="cityMap"/>'s build queue.
    /// </summary>
    public static IReadOnlyList<CityBuildQueueEntryPresentation> BuildEntries(
        CityMap cityMap,
        IGameContentCatalog? contentCatalog,
        ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(cityMap);
        ArgumentNullException.ThrowIfNull(localization);

        if (cityMap.BuildQueue.Count == 0)
        {
            return [];
        }

        var entries = new List<CityBuildQueueEntryPresentation>(cityMap.BuildQueue.Count);
        for (int i = 0; i < cityMap.BuildQueue.Count; i++)
        {
            CityBuildQueueItem item = cityMap.BuildQueue[i];
            (int col, int row) = item.TargetCoord.ToOffset();
            string name = localization.GetCityLandmarkName(item.Landmark);
            string costText = FormatCostVector(item.PaidCost, localization);
            ResourceYield bonusYield = CityMap.GetLandmarkBonusYield(item.Landmark, contentCatalog);
            int defenseBonus = CityMap.GetLandmarkDefenseBonus(item.Landmark, contentCatalog);
            int populationBonus = CityMap.GetLandmarkPopulationBonus(item.Landmark, contentCatalog);
            bool grantsSpaceport = item.Landmark == CityLandmarkKind.Spaceport;
            string effectsText = FormatEffects(bonusYield, defenseBonus, populationBonus, grantsSpaceport, localization);

            string progressLine = i == 0
                ? localization.Format("hud.city.queue_item_active", name, col, row, item.CompletedTurns, item.TotalTurns)
                : localization.Format("hud.city.queue_item_waiting", name, col, row, item.RemainingTurns);
            string rowSummary = string.Create(CultureInfo.InvariantCulture, $"#{i + 1} {progressLine}");
            string rowDetail = localization.Format("hud.city.queue_row_detail", costText, effectsText);
            string tooltip = localization.Format(
                "hud.city.queue_row_tooltip",
                name,
                col,
                row,
                item.RemainingTurns,
                item.TotalTurns,
                costText,
                effectsText);

            entries.Add(new CityBuildQueueEntryPresentation(
                i,
                item.Landmark,
                name,
                item.TargetCoord,
                item.TotalTurns,
                item.RemainingTurns,
                item.CompletedTurns,
                item.PaidCost,
                costText,
                bonusYield,
                defenseBonus,
                populationBonus,
                grantsSpaceport,
                effectsText,
                rowSummary,
                rowDetail,
                tooltip));
        }

        return entries.AsReadOnly();
    }

    /// <summary>
    /// Formats a localized tooltip for a city landmark construction tool using the live <paramref name="contentCatalog"/>.
    /// </summary>
    public static string FormatLandmarkToolTooltip(
        CityLandmarkKind landmark,
        string keycap,
        IGameContentCatalog? contentCatalog,
        ILocalizationService localization,
        string? lockedTechName = null)
    {
        ArgumentNullException.ThrowIfNull(localization);

        string name = localization.GetCityLandmarkName(landmark);
        ResourceYield cost = CityMap.GetLandmarkCost(landmark, contentCatalog);
        int turns = CityMap.GetLandmarkBuildTurns(landmark, contentCatalog);
        ResourceYield bonusYield = CityMap.GetLandmarkBonusYield(landmark, contentCatalog);
        int defenseBonus = CityMap.GetLandmarkDefenseBonus(landmark, contentCatalog);
        int populationBonus = CityMap.GetLandmarkPopulationBonus(landmark, contentCatalog);

        string costText = FormatCostVector(cost, localization);
        string effectsText = FormatEffects(
            bonusYield,
            defenseBonus,
            populationBonus,
            grantsSpaceport: landmark == CityLandmarkKind.Spaceport,
            localization);

        string baseTooltip = localization.Format(
            "hud.city.landmark_tooltip_format",
            name,
            costText,
            turns,
            effectsText,
            keycap);

        if (!string.IsNullOrWhiteSpace(lockedTechName))
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{baseTooltip}{localization.Format("hud.city.landmark_tooltip_locked_suffix", lockedTechName)}");
        }

        return baseTooltip;
    }

    /// <summary>Formats all non-zero resource cost components in a localized readable string.</summary>
    public static string FormatCostVector(ResourceYield cost, ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);

        var parts = new List<string>(7);
        if (cost.Food > 0) parts.Add(localization.Format("hud.sites.cost_food", cost.Food));
        if (cost.Materials > 0) parts.Add(localization.Format("hud.sites.cost_mat", cost.Materials));
        if (cost.Energy > 0) parts.Add(localization.Format("hud.sites.cost_eng", cost.Energy));
        if (cost.SpaceMetals > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.SpaceMetals} {localization.GetResourceName(ResourceKind.SpaceMetals)}"));
        if (cost.FusionFuel > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.FusionFuel} {localization.GetResourceName(ResourceKind.FusionFuel)}"));
        if (cost.Exotics > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Exotics} {localization.GetResourceName(ResourceKind.Exotics)}"));
        if (cost.Credits > 0) parts.Add(localization.Format("hud.sites.cost_cr", cost.Credits));
        return parts.Count > 0 ? string.Join(", ", parts) : "0";
    }

    /// <summary>Formats a landmark's yield, defense, population, and spaceport effects into one localized line.</summary>
    public static string FormatEffects(
        ResourceYield bonusYield,
        int defenseBonus,
        int populationBonus,
        bool grantsSpaceport,
        ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);

        var parts = new List<string>(10);
        if (bonusYield.Food > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonusYield.Food} {localization.GetResourceName(ResourceKind.Food)}"));
        if (bonusYield.Materials > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonusYield.Materials} {localization.GetResourceName(ResourceKind.Materials)}"));
        if (bonusYield.Energy > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonusYield.Energy} {localization.GetResourceName(ResourceKind.Energy)}"));
        if (bonusYield.Credits > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonusYield.Credits} {localization.GetResourceName(ResourceKind.Credits)}"));
        if (bonusYield.SpaceMetals > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonusYield.SpaceMetals} {localization.GetResourceName(ResourceKind.SpaceMetals)}"));
        if (bonusYield.FusionFuel > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonusYield.FusionFuel} {localization.GetResourceName(ResourceKind.FusionFuel)}"));
        if (bonusYield.Exotics > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonusYield.Exotics} {localization.GetResourceName(ResourceKind.Exotics)}"));
        if (defenseBonus > 0) parts.Add(localization.Format("hud.city.queue_effect_defense", defenseBonus));
        if (populationBonus > 0) parts.Add(localization.Format("hud.city.queue_effect_population", populationBonus));
        if (grantsSpaceport) parts.Add(localization.Get("hud.city.queue_effect_spaceport"));
        return parts.Count > 0 ? string.Join(", ", parts) : "+0";
    }
}
