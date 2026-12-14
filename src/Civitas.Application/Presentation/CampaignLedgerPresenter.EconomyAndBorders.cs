using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class CampaignLedgerPresenter
{
    private List<LedgerRowViewModel> BuildEconomyRows(MultiScaleCampaignSession campaign, bool isFogEnabled)
    {
        PlanetTurnSession session = campaign.ActivePlanetSession;
        StarSystemTurnSession starSystemSession = campaign.ActiveStarSystemSession;
        StarSystemMap starSystemMap = starSystemSession.Map;
        BorderGrid borderGrid = session.BorderGrid;
        HexMapDimensions planetDimensions = session.Dimensions;
        HexMapDimensions starDimensions = campaign.StarSystemDimensions;

        CampaignEconomySnapshot eco = ComputeEconomy(campaign);
        ResourceYield stock = eco.Stockpile;
        ResourceYield yield = eco.YieldPerTurn;
        ResourceYield tariffYield = session.CalculateBorderTariffYield();

        var entries = new List<LedgerRowViewModel>
        {
            new("Planetary Resource", "Food", string.Create(CultureInfo.InvariantCulture, $"{stock.Food} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Food} / Turn  |  Granary & settlement sustenance")),
            new("Planetary Resource", "Materials", string.Create(CultureInfo.InvariantCulture, $"{stock.Materials} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Materials} / Turn  |  Construction, borders & spaceports")),
            new("Planetary Resource", "Energy", string.Create(CultureInfo.InvariantCulture, $"{stock.Energy} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Energy} / Turn  |  Infrastructure, fleets & early spaceflight")),
            new("Planetary Resource", "Credits", string.Create(CultureInfo.InvariantCulture, $"{stock.Credits} Treasury"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Credits} / Turn  |  Settlement tax & crossing customs (+{tariffYield.Credits})")),
            new("Space Resource", "Space Metals", string.Create(CultureInfo.InvariantCulture, $"{stock.SpaceMetals} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.SpaceMetals} / Turn  |  Asteroid belts & outer worlds (Spaceport)")),
            new("Space Resource", "Fusion Fuel", string.Create(CultureInfo.InvariantCulture, $"{stock.FusionFuel} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.FusionFuel} / Turn  |  Lunar Helium-3 extraction (Spaceport)")),
            new("Space Resource", "Exotics", string.Create(CultureInfo.InvariantCulture, $"{stock.Exotics} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Exotics} / Turn  |  Deep-space nebulae & jump gates (Spaceport)")),
        };

        foreach ((int tileIndex, SettlementStage stage) in session.Settlements)
        {
            int col = tileIndex % planetDimensions.Width;
            int row = tileIndex / planetDimensions.Width;
            HexCoord coord = HexCoord.FromOffset(col, row);
            ResourceYield siteYield = session.CalculateSettlementYield(coord);
            string yieldText = string.Create(
                CultureInfo.InvariantCulture,
                $"+{siteYield.Food} Food  |  +{siteYield.Materials} Materials  |  +{siteYield.Energy} Energy  |  +{siteYield.Credits} Credits");
            entries.Add(new LedgerRowViewModel("Settlement Yield", stage.ToString(), FormatOffset(col, row), yieldText));
        }

        for (int row = 0; row < planetDimensions.Height; row++)
        {
            for (int col = 0; col < planetDimensions.Width; col++)
            {
                if (session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                HexCoord tileCoord = HexCoord.FromOffset(col, row);
                TileBorderState borderState = borderGrid.GetTile(col, row);
                if (borderState.IsCrossing && !session.IsRivalBorderTile(tileCoord))
                {
                    int crossingCredits = borderState.CrossingRegime switch
                    {
                        BorderCrossingRegime.Customs => 3,
                        BorderCrossingRegime.Open => 1,
                        _ => 0,
                    };
                    string regime = borderState.CrossingRegime?.ToString() ?? "Standard";
                    entries.Add(new LedgerRowViewModel(
                        "Border Tariff",
                        string.Create(CultureInfo.InvariantCulture, $"Crossing ({regime})"),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"+{crossingCredits} Credits / Turn")));
                }

                TileImprovementKind tileImprovement = session.GetTileImprovement(col, row);
                if (tileImprovement != TileImprovementKind.None)
                {
                    TerrainKind impTerrain = session.GetTerrain(col, row);
                    TileResourceDeposit? impDeposit = session.GetResourceDeposit(col, row);
                    TileResourceDeposit? effectiveImpDeposit =
                        impDeposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !session.HasSpaceport
                            ? null
                            : impDeposit;
                    ResourceYield bonus = TileImprovementCatalog.GetYieldBonus(tileImprovement, impTerrain, effectiveImpDeposit, session.ContentCatalog);
                    bool isWorked = session.IsTileWorked(tileCoord);
                    string statusLabel = isWorked ? "Worked" : "Unworked";
                    entries.Add(new LedgerRowViewModel(
                        "Tile Improvement",
                        tileImprovement.GetDisplayName(),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"{FormatBonusYieldSummary(bonus)} / Turn on {FormatLedgerBiomeName(session.ContentCatalog, impTerrain)} ({statusLabel})")));
                }

                if (session.GetResourceDeposit(col, row) is { } deposit)
                {
                    TerrainKind terrain = session.GetTerrain(col, row);
                    bool isWorked = session.IsTileWorked(tileCoord);
                    string statusLabel = isWorked ? "Worked" : "Unworked";
                    string improvementNote = tileImprovement != TileImprovementKind.None
                        ? string.Create(CultureInfo.InvariantCulture, $" [{tileImprovement.GetDisplayName()}]")
                        : string.Empty;
                    string spaceportNote = deposit.RequiresSpaceport || deposit.Kind.IsSpace() ? ", Requires Spaceport" : string.Empty;
                    string secondaryNote = deposit.SecondaryKind is { } secKind && deposit.SecondaryYieldPerTurn > 0
                        ? string.Create(CultureInfo.InvariantCulture, $" +{deposit.SecondaryYieldPerTurn} {secKind.GetDisplayName()}")
                        : string.Empty;
                    entries.Add(new LedgerRowViewModel(
                        "Planetary Deposit",
                        string.Create(CultureInfo.InvariantCulture, $"{deposit.Flavor.GetDisplayName()} ({deposit.Kind.GetDisplayName()})"),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"+{deposit.YieldPerTurn} {deposit.Kind.GetDisplayName()}{secondaryNote} / Turn on {FormatLedgerBiomeName(session.ContentCatalog, terrain)} ({statusLabel}{improvementNote}{spaceportNote})")));
                }
            }
        }

        for (int row = 0; row < starDimensions.Height; row++)
        {
            for (int col = 0; col < starDimensions.Width; col++)
            {
                if (starSystemMap.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                if (starSystemMap.GetResourceDeposit(col, row) is { } deposit)
                {
                    SpaceObjectKind spaceObject = starSystemMap.GetObject(col, row);
                    string sysPrefix = ReferenceEquals(starSystemSession, campaign.HomeStarSystemSession) ? "Sol" : "Outer";
                    entries.Add(new LedgerRowViewModel(
                        "Space Deposit",
                        string.Create(CultureInfo.InvariantCulture, $"{deposit.Flavor.GetDisplayName()} ({deposit.Kind.GetDisplayName()})"),
                        string.Create(CultureInfo.InvariantCulture, $"{sysPrefix} {FormatOffset(col, row)}"),
                        string.Create(CultureInfo.InvariantCulture, $"+{deposit.YieldPerTurn} / Turn on {spaceObject} (Spaceport Required)")));
                }
            }
        }

        Span<int> terrainCounts = stackalloc int[AllTerrains.Length];
        terrainCounts.Clear();
        for (int row = 0; row < planetDimensions.Height; row++)
        {
            for (int col = 0; col < planetDimensions.Width; col++)
            {
                if (session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                int kindIndex = (int)session.GetTerrain(col, row);
                if ((uint)kindIndex < (uint)terrainCounts.Length)
                {
                    terrainCounts[kindIndex]++;
                }
            }
        }

        foreach (TerrainKind kind in AllTerrains)
        {
            int kindIndex = (int)kind;
            int count = (uint)kindIndex < (uint)terrainCounts.Length ? terrainCounts[kindIndex] : 0;
            if (count == 0)
            {
                continue;
            }

            string biomeLabel = FormatLedgerBiomeName(session.ContentCatalog, kind);
            string note = GameContentCatalog.IsTerrainPassable(session.ContentCatalog, kind)
                ? string.Create(CultureInfo.InvariantCulture, $"Passable ({GameContentCatalog.GetTerrainMovementCost(session.ContentCatalog, kind)} MP)")
                : "Impassable to standard land units";
            entries.Add(new LedgerRowViewModel("Surveyed Biome", biomeLabel, string.Create(CultureInfo.InvariantCulture, $"{count} Tiles"), note));
        }

        AppendVisibleWeatherRows(session, isFogEnabled, entries);
        return entries;
    }

    private void AppendVisibleWeatherRows(
        PlanetTurnSession session,
        bool isFogEnabled,
        List<LedgerRowViewModel> entries)
    {
        bool hasSpaceBonus = session.HasSpaceEraUnlocked();
        int visibleRainCount = 0;
        int visibleStormCount = 0;
        int visibleTornadoCount = 0;
        int visibleBlizzardCount = 0;
        var weatherRows = new List<LedgerRowViewModel>();

        foreach (WeatherCell cell in session.Weather.GetActiveCells())
        {
            (int wCol, int wRow) = cell.Coord.ToOffset();
            if (GetVisualVisibility(session.Fog, wCol, wRow, isFogEnabled) != VisibilityState.Visible)
            {
                continue;
            }

            switch (cell.Kind)
            {
                case WeatherKind.RainCloud:
                    visibleRainCount++;
                    break;
                case WeatherKind.StormCloud:
                    visibleStormCount++;
                    break;
                case WeatherKind.Tornado:
                    visibleTornadoCount++;
                    break;
                case WeatherKind.Blizzard:
                    visibleBlizzardCount++;
                    break;
            }

            TerrainKind wTerrain = session.GetTerrain(wCol, wRow);
            string effectText = cell.Kind == WeatherKind.RainCloud && !GameContentCatalog.IsTerrainPassable(session.ContentCatalog, wTerrain)
                ? (wTerrain.IsWaterTerrain() ? "No irrigation on water" : "No irrigation on impassable terrain")
                : cell.Kind.GetEffectSummary(hasSpaceBonus);
            string workedTag = session.IsTileWorked(cell.Coord) ? "Worked" : "Unworked";
            weatherRows.Add(new LedgerRowViewModel(
                "Weather",
                cell.Kind.GetDisplayName(),
                FormatOffset(wCol, wRow),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{effectText}  |  {cell.RemainingTurns} Turn(s) left  |  {FormatLedgerBiomeName(session.ContentCatalog, wTerrain)} ({workedTag})")));
        }

        string stormEraStatus = hasSpaceBonus
            ? "Space Era Active: Storms grant +1 Energy"
            : "Ancient Era: Rain +1 Food · Storms -1 Mat/-1 Cr · Tornado -2 Food/-2 Mat · Blizzard -1 Food/-1 Mat";
        entries.Add(new LedgerRowViewModel(
            "Weather Summary",
            "Dynamic Tile Weather",
            string.Create(CultureInfo.InvariantCulture, $"{weatherRows.Count} Visible"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Rain {visibleRainCount}  |  Storm {visibleStormCount}  |  Tornado {visibleTornadoCount}  |  Blizzard {visibleBlizzardCount}  |  {stormEraStatus}")));
        entries.AddRange(weatherRows);
    }

    private static List<LedgerRowViewModel> BuildBordersRows(MultiScaleCampaignSession campaign)
    {
        PlanetTurnSession session = campaign.ActivePlanetSession;
        HexMapDimensions planetDimensions = session.Dimensions;
        BorderGrid borderGrid = session.BorderGrid;

        int visibleBorders = 0;
        int visibleCrossings = 0;

        var tileRows = new List<LedgerRowViewModel>();
        for (int row = 0; row < planetDimensions.Height; row++)
        {
            for (int col = 0; col < planetDimensions.Width; col++)
            {
                TileBorderState borderState = borderGrid.GetTile(col, row);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                if (session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                visibleBorders++;
                HexCoord coord = HexCoord.FromOffset(col, row);
                HexEdgeMask mask = borderGrid.GetConnectionMask(col, row);
                int visibleLinks = CountVisibleBorderLinks(planetDimensions, session.Fog, coord, mask);
                bool isRivalBorder = session.IsRivalBorderTile(coord);
                string ownerLabel = isRivalBorder ? "Rival Frontier" : "Player Cyan Ribbon";

                if (borderState.IsCrossing)
                {
                    visibleCrossings++;
                    string regime = borderState.CrossingRegime?.ToString() ?? "Standard";
                    tileRows.Add(new LedgerRowViewModel(
                        isRivalBorder ? "Rival Checkpoint" : "Checkpoint",
                        "Border Crossing",
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"Regime: {regime}  |  Visible Links: {visibleLinks}")));
                }
                else
                {
                    tileRows.Add(new LedgerRowViewModel(
                        "Frontier Tile",
                        borderState.Kind.ToString(),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"{ownerLabel}  |  Visible Links: {visibleLinks}")));
                }
            }
        }

        var entries = new List<LedgerRowViewModel>(tileRows.Count + 2)
        {
            new(
                "Summary",
                "Tile-Owned Border Network",
                string.Create(CultureInfo.InvariantCulture, $"{visibleBorders} Revealed"),
                string.Create(CultureInfo.InvariantCulture, $"{visibleCrossings} Revealed Crossing(s)  |  E-W Cylindrical Wrap: {(planetDimensions.WrapsEastWest ? "Enabled" : "Disabled")}")),
        };

        if (tileRows.Count == 0)
        {
            entries.Add(new LedgerRowViewModel(
                "Reconnaissance",
                "Frontier Shrouded",
                "Unexplored",
                "Move the Settler or expand settlements to reveal tile-owned civilization borders."));
        }
        else
        {
            entries.AddRange(tileRows);
        }

        return entries;
    }
}
