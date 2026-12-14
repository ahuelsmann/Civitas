using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Engine-free presenter translating <see cref="MultiScaleCampaignSession"/> state into
/// <c>F1</c>–<c>F7</c> <see cref="LedgerRowViewModel"/> rows and <see cref="CampaignEconomySnapshot"/> rollups.
/// </summary>
[CLSCompliant(false)]
public sealed partial class CampaignLedgerPresenter : ICampaignLedgerPresenter
{
    private static readonly TerrainKind[] AllTerrains = Enum.GetValues<TerrainKind>();
    private readonly ILocalizationService _localization;

    /// <summary>
    /// Initializes a new presenter defaulting to English (<c>en-US</c>).
    /// </summary>
    public CampaignLedgerPresenter()
        : this(new EmbeddedJsonLocalizationService(CivitasLanguage.English))
    {
    }

    /// <summary>
    /// Initializes a new presenter using <paramref name="localizationService"/>.
    /// </summary>
    public CampaignLedgerPresenter(ILocalizationService localizationService)
    {
        ArgumentNullException.ThrowIfNull(localizationService);
        _localization = localizationService;
    }

    /// <summary>
    /// Computes the combined empire stockpile and per-turn yield across all scales.
    /// </summary>
    public CampaignEconomySnapshot ComputeEconomy(MultiScaleCampaignSession campaign)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        return new CampaignEconomySnapshot(
            campaign.EmpireStockpile.ToYield(),
            campaign.CalculateCombinedTurnYield());
    }

    /// <summary>
    /// Builds the ordered <see cref="LedgerRowViewModel"/> entries for <paramref name="tab"/>.
    /// </summary>
    public IReadOnlyList<LedgerRowViewModel> BuildLedgerRows(
        MultiScaleCampaignSession campaign,
        LedgerTabKind tab,
        MapScale activeScale,
        bool isGridVisible,
        bool isFogEnabled,
        HexCoord? selectedCoord,
        CityMap? activeCityMap = null)
    {
        ArgumentNullException.ThrowIfNull(campaign);

        return tab switch
        {
            LedgerTabKind.Economy => BuildEconomyRows(campaign, isFogEnabled),
            LedgerTabKind.Sites => BuildSitesRows(campaign, isFogEnabled),
            LedgerTabKind.Borders => BuildBordersRows(campaign),
            LedgerTabKind.Diplomacy => BuildDiplomacyRows(campaign),
            LedgerTabKind.Trees => BuildTreesRows(campaign),
            LedgerTabKind.Rankings => BuildRankingsRows(campaign),
            _ => BuildOverviewRows(campaign, activeScale, isGridVisible, isFogEnabled, selectedCoord, activeCityMap),
        };
    }

    private string FormatLedgerBiomeName(IGameContentCatalog contentCatalog, TerrainKind terrain)
    {
        if (contentCatalog.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biomeDef) &&
            !string.Equals(biomeDef.DisplayNameKey, $"enum.terrain.{terrain}", StringComparison.Ordinal))
        {
            return _localization.TryGet(biomeDef.DisplayNameKey, out string localizedBiome)
                ? localizedBiome
                : biomeDef.DisplayNameKey;
        }

        return terrain.GetDisplayName();
    }

    private static VisibilityState GetVisualVisibility(FogGrid fog, int col, int row, bool isFogEnabled) =>
        isFogEnabled ? fog.GetVisibility(col, row) : VisibilityState.Visible;

    private static string FormatOffset(int col, int row) =>
        string.Create(CultureInfo.InvariantCulture, $"({col}, {row})");

    private static string FormatBonusYieldSummary(ResourceYield bonus)
    {
        var parts = new List<string>(7);
        if (bonus.Food > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Food} Food"));
        if (bonus.Materials > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Materials} Materials"));
        if (bonus.Energy > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Energy} Energy"));
        if (bonus.Credits > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Credits} Credits"));
        if (bonus.SpaceMetals > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.SpaceMetals} Space Metals"));
        if (bonus.FusionFuel > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.FusionFuel} Fusion Fuel"));
        if (bonus.Exotics > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Exotics} Exotics"));
        return parts.Count > 0 ? string.Join(", ", parts) : "+0";
    }

    private static int CountVisibleBorderLinks(
        HexMapDimensions dimensions,
        FogGrid fog,
        HexCoord coord,
        HexEdgeMask mask)
    {
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (mask.HasEdge(dir) &&
                dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                fog.TryGetVisibility(neighbor, out VisibilityState vis) &&
                vis != VisibilityState.Unexplored)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountRevealedBorderTiles(
        HexMapDimensions dimensions,
        FogGrid fog,
        BorderGrid borderGrid)
    {
        int count = 0;
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                if (fog.GetVisibility(col, row) != VisibilityState.Unexplored &&
                    borderGrid.GetTile(col, row).IsBorderTile)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
