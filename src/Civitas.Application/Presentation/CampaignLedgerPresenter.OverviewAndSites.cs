using System.Globalization;
using System.Text;
using Civitas.Application.Localization;
using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class CampaignLedgerPresenter
{
    private List<LedgerRowViewModel> BuildOverviewRows(
        MultiScaleCampaignSession campaign,
        MapScale activeScale,
        bool isGridVisible,
        bool isFogEnabled,
        HexCoord? selectedCoord,
        CityMap? activeCityMap)
    {
        PlanetTurnSession session = campaign.ActivePlanetSession;
        StarSystemTurnSession starSystemSession = campaign.ActiveStarSystemSession;
        GalaxyTurnSession galaxySession = campaign.GalaxySession;
        StarSystemMap starSystemMap = starSystemSession.Map;
        GalaxyMap galaxyMap = galaxySession.Map;
        BorderGrid borderGrid = session.BorderGrid;
        HexMapDimensions planetDimensions = session.Dimensions;
        HexMapDimensions starDimensions = campaign.StarSystemDimensions;
        HexMapDimensions galaxyDimensions = campaign.GalaxyDimensions;

        var entries = new List<LedgerRowViewModel>();

        bool isHomeSystem = ReferenceEquals(starSystemSession, campaign.HomeStarSystemSession);
        string systemLabel = isHomeSystem ? "Sol System" : "Outer Star System";
        string scaleInfo = activeScale switch
        {
            MapScale.City => activeCityMap is { } city
                ? string.Create(CultureInfo.InvariantCulture, $"City Map ({city.Dimensions.Width}x{city.Dimensions.Height}) | Pop {city.Population} | Turn {session.TurnNumber}")
                : "City Map (No active settlement)",
            MapScale.Planet => string.Create(CultureInfo.InvariantCulture, $"{campaign.ActivePlanetDescriptor.Name} ({planetDimensions.Width}x{planetDimensions.Height}, E-W Wrap) | Seed {campaign.WorldSeed} | Turn {session.TurnNumber}"),
            MapScale.StarSystem => string.Create(CultureInfo.InvariantCulture, $"{systemLabel} ({starDimensions.Width}x{starDimensions.Height}, {starSystemMap.Fog.CountStates(VisibilityState.Visible)} Visible, {starSystemSession.Units.Count} Ship(s))"),
            MapScale.Galaxy => string.Create(CultureInfo.InvariantCulture, $"Home Sector ({galaxyDimensions.Width}x{galaxyDimensions.Height}, {galaxyMap.Fog.CountStates(VisibilityState.Visible)} Visible, {galaxySession.Units.Count} Ship(s))"),
            _ => activeScale.ToString(),
        };
        entries.Add(new LedgerRowViewModel("Map Scale", activeScale.ToString(), "Active Theater", scaleInfo));

        entries.Add(new LedgerRowViewModel(
            "Cartography",
            "Grid (G) / Fog (O)",
            string.Create(CultureInfo.InvariantCulture, $"Grid {(isGridVisible ? "ON" : "OFF")} · Fog {(isFogEnabled ? "ON" : "OFF")}"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Actual Fog: {session.Fog.CountStates(VisibilityState.Visible)} Visible / {session.Fog.CountStates(VisibilityState.Explored)} Explored / {session.Fog.CountStates(VisibilityState.Unexplored)} Unexplored")));

        bool hasActivePlayerUnit = false;
        foreach (PlanetaryUnitState unit in session.Units)
        {
            if (!unit.IsAlive || !string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                continue;
            }

            hasActivePlayerUnit = true;
            (int uCol, int uRow) = unit.Position.ToOffset();
            var tags = new List<string>(3);
            if (unit.IsFortified)
            {
                tags.Add("Fortified");
            }

            if (unit.IsStealthed)
            {
                tags.Add("Stealthed");
            }

            if (unit.BorderDefenseBonus > 0)
            {
                tags.Add(string.Create(CultureInfo.InvariantCulture, $"Border +{unit.BorderDefenseBonus} DEF"));
            }

            string unitDisplayName =
                GameContentCatalog.TryResolveUnit(session.ContentCatalog, unit, out UnitDefinition? unitDef) &&
                (!string.IsNullOrWhiteSpace(unit.CatalogUnitId) ||
                 !string.Equals(unitDef.DisplayNameKey, $"enum.unit.{unit.Kind}", StringComparison.Ordinal))
                    ? (_localization.TryGet(unitDef.DisplayNameKey, out string localizedUnitName) ? localizedUnitName : unitDef.DisplayNameKey)
                    : unit.Spec.DisplayName;
            string tagSuffix = tags.Count > 0 ? string.Create(CultureInfo.InvariantCulture, $" [{string.Join(", ", tags)}]") : string.Empty;
            entries.Add(new LedgerRowViewModel(
                "Unit",
                string.Create(CultureInfo.InvariantCulture, $"#{unit.Id} {unitDisplayName}{tagSuffix}"),
                FormatOffset(uCol, uRow),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"MP {unit.MovementPoints}/{unit.MaxMovementPoints}  |  AP {unit.ActionPoints}/{unit.MaxActionPoints}  |  HP {unit.Health}/{unit.MaxUnitHealth}  |  Action: {unit.Spec.PrimaryActionKind.GetDisplayName()}")));
        }

        if (!hasActivePlayerUnit)
        {
            entries.Add(new LedgerRowViewModel(
                "Unit",
                "Ancient Settler",
                "Consumed",
                "No active units — recruit specialized units from the Planetary HUD."));
        }

        foreach ((int tileIndex, SettlementStage stage) in session.Settlements)
        {
            int col = tileIndex % planetDimensions.Width;
            int row = tileIndex / planetDimensions.Width;
            string detail = stage switch
            {
                SettlementStage.City => "Upgraded City — Vision Radius 3",
                SettlementStage.Outpost => "Tent Outpost — Vision Radius 2 (Press U to Upgrade)",
                _ => "Pioneer Camp — Vision Radius 2 (Press U to Upgrade)",
            };
            entries.Add(new LedgerRowViewModel("Settlement", stage.ToString(), FormatOffset(col, row), detail));
        }

        if (selectedCoord.HasValue)
        {
            (int selCol, int selRow) = selectedCoord.Value.ToOffset();
            if (planetDimensions.IsOffsetInBounds(selCol, selRow))
            {
                if (GetVisualVisibility(session.Fog, selCol, selRow, isFogEnabled) == VisibilityState.Unexplored)
                {
                    entries.Add(new LedgerRowViewModel("Selected Hex", "Unexplored", FormatOffset(selCol, selRow), "Shrouded in Cloud Fog"));
                }
                else
                {
                    TerrainKind selTerrain = session.GetTerrain(selCol, selRow);
                    string passInfo = GameContentCatalog.IsTerrainPassable(session.ContentCatalog, selTerrain)
                        ? string.Create(CultureInfo.InvariantCulture, $"Passable (Cost {GameContentCatalog.GetTerrainMovementCost(session.ContentCatalog, selTerrain)} MP)")
                        : "Impassable to Land Units";
                    entries.Add(new LedgerRowViewModel("Selected Hex", FormatLedgerBiomeName(session.ContentCatalog, selTerrain), FormatOffset(selCol, selRow), passInfo));
                }
            }
        }

        if (activeScale == MapScale.StarSystem)
        {
            string celestialCategory = _localization.Get("ledger.starsys.category_celestial");
            (int sunC, int sunR) = starSystemMap.SunCoord.ToOffset();
            (int eC, int eR) = starSystemMap.EarthCoord.ToOffset();
            (int mC, int mR) = starSystemMap.MoonCoord.ToOffset();
            entries.Add(new LedgerRowViewModel(
                celestialCategory,
                isHomeSystem ? _localization.Format("ledger.starsys.star_entry", "Sol") : _localization.Get("ledger.starsys.central_star"),
                FormatOffset(sunC, sunR),
                _localization.Get(isHomeSystem ? "ledger.starsys.visible_home_star" : "ledger.starsys.visible_system_star")));
            entries.Add(new LedgerRowViewModel(
                celestialCategory,
                isHomeSystem
                    ? _localization.Format("ledger.starsys.planet_entry", _localization.GetCelestialBodyName("Earth"))
                    : _localization.Get("ledger.starsys.inner_world"),
                FormatOffset(eC, eR),
                _localization.Get(isHomeSystem ? "ledger.starsys.visible_homeworld" : "ledger.starsys.visible_surveyed_world")));
            entries.Add(new LedgerRowViewModel(
                celestialCategory,
                isHomeSystem
                    ? _localization.Format("ledger.starsys.moon_entry", _localization.GetCelestialBodyName("Luna"))
                    : _localization.Get("ledger.starsys.satellite_moon"),
                FormatOffset(mC, mR),
                _localization.Get("ledger.starsys.visible_satellite")));
            if (starSystemMap.MarsCoord is { } marsC)
            {
                (int marsCol, int marsRow) = marsC.ToOffset();
                entries.Add(new LedgerRowViewModel(
                    celestialCategory,
                    _localization.Format("ledger.starsys.planet_entry", _localization.GetCelestialBodyName("Mars")),
                    FormatOffset(marsCol, marsRow),
                    _localization.Get("ledger.starsys.visible_mars")));
            }

            foreach (PlanetDescriptor planet in starSystemMap.Planets)
            {
                if (planet.SystemCoord == starSystemMap.EarthCoord || planet.SystemCoord == starSystemMap.MarsCoord)
                {
                    continue;
                }

                (int pCol, int pRow) = planet.SystemCoord.ToOffset();
                if (GetVisualVisibility(starSystemMap.Fog, pCol, pRow, isFogEnabled) != VisibilityState.Unexplored)
                {
                    string localizedName = _localization.GetCelestialBodyName(planet.Name);
                    string itemLabel = _localization.Format("ledger.starsys.planet_entry", localizedName);
                    string statusText = _localization.Get(planet.HasRings ? "ledger.starsys.surveyed_ringed" : "ledger.starsys.surveyed_planet");
                    entries.Add(new LedgerRowViewModel(celestialCategory, itemLabel, FormatOffset(pCol, pRow), statusText));
                }
            }

            foreach (PlanetDescriptor moon in starSystemMap.Moons)
            {
                if (moon.SystemCoord == starSystemMap.MoonCoord)
                {
                    continue;
                }

                (int mCol, int mRow) = moon.SystemCoord.ToOffset();
                if (GetVisualVisibility(starSystemMap.Fog, mCol, mRow, isFogEnabled) != VisibilityState.Unexplored)
                {
                    string localizedName = _localization.GetCelestialBodyName(moon.Name);
                    string itemLabel = _localization.Format("ledger.starsys.moon_entry", localizedName);
                    entries.Add(new LedgerRowViewModel(celestialCategory, itemLabel, FormatOffset(mCol, mRow), _localization.Get("ledger.starsys.surveyed_moon")));
                }
            }
            foreach (SpaceUnitState unit in starSystemSession.Units)
            {
                (int uC, int uR) = unit.Position.ToOffset();
                string craftName = _localization.GetSpaceUnitName(starSystemSession.ContentCatalog, unit.Kind, unit.OwnerCivId, unit.Scale);
                entries.Add(new LedgerRowViewModel("Spacecraft", craftName, FormatOffset(uC, uR), string.Create(CultureInfo.InvariantCulture, $"MP {unit.MovementPoints}/{unit.MaxMovementPoints}  |  AutoExplore: {(unit.AutoExplore ? "ON" : "OFF")}")));
            }
        }
        else if (activeScale == MapScale.Galaxy)
        {
            (int hC, int hR) = galaxyMap.HomeSystemCoord.ToOffset();
            entries.Add(new LedgerRowViewModel("Sector", "Sol System Beacon", FormatOffset(hC, hR), string.Create(CultureInfo.InvariantCulture, $"Visited Systems: {galaxySession.VisitedStarSystems.Count}")));
            foreach (SpaceUnitState unit in galaxySession.Units)
            {
                (int uC, int uR) = unit.Position.ToOffset();
                string shipName = _localization.GetSpaceUnitName(galaxySession.ContentCatalog, unit.Kind, unit.OwnerCivId, unit.Scale);
                entries.Add(new LedgerRowViewModel("Starship", shipName, FormatOffset(uC, uR), string.Create(CultureInfo.InvariantCulture, $"MP {unit.MovementPoints}/{unit.MaxMovementPoints}  |  AutoExplore: {(unit.AutoExplore ? "ON" : "OFF")}")));
            }
        }

        for (int row = 0; row < planetDimensions.Height; row++)
        {
            for (int col = 0; col < planetDimensions.Width; col++)
            {
                if (session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                TileBorderState borderState = borderGrid.GetTile(col, row);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                HexEdgeMask mask = borderGrid.GetConnectionMask(col, row);
                int visibleLinks = CountVisibleBorderLinks(planetDimensions, session.Fog, coord, mask);
                if (borderState.IsCrossing)
                {
                    string regime = borderState.CrossingRegime?.ToString() ?? "Unknown";
                    entries.Add(new LedgerRowViewModel(
                        "Checkpoint",
                        "Jump Gate / Border Crossing",
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"Regime: {regime} | Visible Links: {visibleLinks}")));
                }
                else
                {
                    entries.Add(new LedgerRowViewModel(
                        "Border Line",
                        borderState.Kind.ToString(),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"Cyan Frontier | Visible Links: {visibleLinks}")));
                }
            }
        }

        return entries;
    }

    private List<LedgerRowViewModel> BuildSitesRows(MultiScaleCampaignSession campaign, bool isFogEnabled)
    {
        PlanetTurnSession session = campaign.ActivePlanetSession;
        PlanetMap planetMap = campaign.ActivePlanetMap;
        StarSystemTurnSession starSystemSession = campaign.ActiveStarSystemSession;
        StarSystemMap starSystemMap = starSystemSession.Map;
        GalaxyTurnSession galaxySession = campaign.GalaxySession;
        GalaxyMap galaxyMap = galaxySession.Map;
        HexMapDimensions planetDimensions = session.Dimensions;

        var entries = new List<LedgerRowViewModel>();

        if (session.Settler.IsAlive)
        {
            (int sCol, int sRow) = session.Settler.Position.ToOffset();
            int validTargets = session.GetValidMoveTargets().Count;
            entries.Add(new LedgerRowViewModel(
                "Mobile Unit",
                "Settler Wagon",
                FormatOffset(sCol, sRow),
                string.Create(CultureInfo.InvariantCulture, $"MP {session.Settler.MovementPoints}/{session.Settler.MaxMovementPoints}  |  {validTargets} Adjacent Move Targets")));
        }

        foreach ((int tileIndex, SettlementStage stage) in session.Settlements)
        {
            int col = tileIndex % planetDimensions.Width;
            int row = tileIndex / planetDimensions.Width;
            HexCoord coord = HexCoord.FromOffset(col, row);
            ResourceYield siteYield = session.CalculateSettlementYield(coord);
            string detail = stage switch
            {
                SettlementStage.City => string.Create(CultureInfo.InvariantCulture, $"Ancient City  |  +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C  |  Def +4  |  Vision 3  |  Max Tier"),
                SettlementStage.Outpost => string.Create(CultureInfo.InvariantCulture, $"Tent Outpost  |  +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C  |  Def +2  |  Vision 2  |  Upgrade Ready [U]"),
                _ => string.Create(CultureInfo.InvariantCulture, $"Pioneer Camp  |  +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C  |  Def +2  |  Vision 2  |  Upgrade Ready [U]"),
            };
            entries.Add(new LedgerRowViewModel("Settlement", stage.ToString(), FormatOffset(col, row), detail));
        }

        foreach (SpecializedSiteState site in session.Sites.GetSitesVisibleTo(
                     PlanetTurnSession.PlayerCivilizationId,
                     session.Fog,
                     session.HasPlayerCounterIntelligence))
        {
            (int sCol, int sRow) = site.Position.ToOffset();
            SpecializedSiteSpec spec = session.Sites.GetSiteSpec(site.Kind);
            ResourceYield siteYield = session.CalculateSpecializedSiteYield(site.Position);
            bool isPlayerOwned = string.Equals(site.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal);

            string category = !isPlayerOwned
                ? "Rival Site"
                : site.IsConcealed
                    ? "Classified Site"
                    : "Specialized Site";
            string concealBadge = site.IsConcealed
                ? " [Classified / Area 51]"
                : spec.IsRestrictedAccess
                    ? " [Restricted]"
                    : string.Empty;
            string siteDisplayName = _localization.GetSiteName(session.ContentCatalog, site.Kind);
            string itemLabel = string.Create(CultureInfo.InvariantCulture, $"{site.Name} ({siteDisplayName}){concealBadge}");

            var status = new StringBuilder();
            status.Append(string.Create(
                CultureInfo.InvariantCulture,
                $"Yield +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C"));
            if (siteYield.SpaceMetals > 0)
            {
                status.Append(string.Create(CultureInfo.InvariantCulture, $" +{siteYield.SpaceMetals}SM"));
            }

            if (siteYield.FusionFuel > 0)
            {
                status.Append(string.Create(CultureInfo.InvariantCulture, $" +{siteYield.FusionFuel}FF"));
            }

            if (siteYield.Exotics > 0)
            {
                status.Append(string.Create(CultureInfo.InvariantCulture, $" +{siteYield.Exotics} Exotics"));
            }

            status.Append(string.Create(CultureInfo.InvariantCulture, $"  |  Def +{spec.DefenseBonus}  |  Vis {spec.VisionRadius}"));
            if (spec.BorderTariffBonus > 0)
            {
                status.Append(string.Create(CultureInfo.InvariantCulture, $"  |  Tariff +{spec.BorderTariffBonus}C"));
            }

            if (spec.GarrisonUpkeepCredits > 0)
            {
                status.Append(string.Create(CultureInfo.InvariantCulture, $"  |  Upkeep -{spec.GarrisonUpkeepCredits}C"));
            }

            if (site.IsConcealed)
            {
                status.Append(site.IsRevealedToRivals ? "  |  Classified / Area 51 (Exposed)" : "  |  Classified / Area 51 (Hidden)");
            }

            if (isPlayerOwned &&
                spec.UpgradeTarget is { } nextKind &&
                session.Sites.TryGetUpgradeCost(site.Kind, out ResourceYield upgCost))
            {
                string nextDisplayName = _localization.GetSiteName(session.ContentCatalog, nextKind);
                status.Append(string.Create(
                    CultureInfo.InvariantCulture,
                    $"  |  Upgrade -> {nextDisplayName} ({upgCost.Food}F {upgCost.Materials}M {upgCost.Energy}E {upgCost.Credits}C"));
                if (upgCost.SpaceMetals > 0)
                {
                    status.Append(string.Create(CultureInfo.InvariantCulture, $" {upgCost.SpaceMetals}SM"));
                }

                if (upgCost.FusionFuel > 0)
                {
                    status.Append(string.Create(CultureInfo.InvariantCulture, $" {upgCost.FusionFuel}FF"));
                }

                if (upgCost.Exotics > 0)
                {
                    status.Append(string.Create(CultureInfo.InvariantCulture, $" {upgCost.Exotics}EX"));
                }

                status.Append(") [U]");
            }
            else if (spec.UpgradeTarget is null)
            {
                status.Append("  |  Specialized / Max Tier");
            }

            entries.Add(new LedgerRowViewModel(category, itemLabel, FormatOffset(sCol, sRow), status.ToString()));
        }

        (int startCol, int startRow) = planetMap.StartingSettlerCoord.ToOffset();
        entries.Add(new LedgerRowViewModel("Landing Site", "Origin Grassland", FormatOffset(startCol, startRow), "Guaranteed passable campaign starting hex"));

        if (planetMap.SampleCrossingCoord is { } crossingCoord)
        {
            (int cCol, int cRow) = crossingCoord.ToOffset();
            VisibilityState vis = GetVisualVisibility(session.Fog, cCol, cRow, isFogEnabled);
            if (vis == VisibilityState.Unexplored)
            {
                entries.Add(new LedgerRowViewModel("Transit Node", "Border Crossing", "Unexplored", "Shrouded in Cloud Fog — Scout toward frontier border"));
            }
            else
            {
                entries.Add(new LedgerRowViewModel("Transit Node", "Border Crossing", FormatOffset(cCol, cRow), "Active Jump Gate / Border Crossing"));
            }
        }

        (int sunC, int sunR) = starSystemMap.SunCoord.ToOffset();
        (int eC, int eR) = starSystemMap.EarthCoord.ToOffset();
        (int mC, int mR) = starSystemMap.MoonCoord.ToOffset();
        (int gC, int gR) = galaxyMap.HomeSystemCoord.ToOffset();
        entries.Add(new LedgerRowViewModel("Star System", "Sol (Home Star)", FormatOffset(sunC, sunR), "Star System Scale — Central Star"));
        entries.Add(new LedgerRowViewModel("Star System", "Earth (Homeworld)", FormatOffset(eC, eR), string.Create(CultureInfo.InvariantCulture, $"Star System Scale — {starSystemMap.Planets.Count} Mapped Planetary Bodies")));
        entries.Add(new LedgerRowViewModel("Star System", "Luna (Moon)", FormatOffset(mC, mR), "Star System Scale — Natural Satellite"));
        entries.Add(new LedgerRowViewModel("Galaxy", "Sol Sector Beacon", FormatOffset(gC, gR), "Galaxy Scale — Home System Origin"));

        foreach (ColonizedBody colony in starSystemSession.ColonizedPlanets.Values)
        {
            (int colC, int colR) = colony.Descriptor.SystemCoord.ToOffset();
            entries.Add(new LedgerRowViewModel(
                "Colony",
                colony.Descriptor.Name,
                FormatOffset(colC, colR),
                string.Create(CultureInfo.InvariantCulture, $"{colony.Descriptor.Kind}  |  Turn {colony.Session.TurnNumber}  |  Settlements: {colony.Session.Settlements.Count}")));
        }

        foreach (SpaceUnitState unit in starSystemSession.Units)
        {
            (int uC, int uR) = unit.Position.ToOffset();
            string craftName = _localization.GetSpaceUnitName(starSystemSession.ContentCatalog, unit.Kind, unit.OwnerCivId, unit.Scale);
            entries.Add(new LedgerRowViewModel(
                "Space Unit",
                craftName,
                FormatOffset(uC, uR),
                string.Create(CultureInfo.InvariantCulture, $"Star System  |  MP {unit.MovementPoints}/{unit.MaxMovementPoints}")));
        }

        foreach (SpaceUnitState unit in galaxySession.Units)
        {
            (int uC, int uR) = unit.Position.ToOffset();
            string shipName = _localization.GetSpaceUnitName(galaxySession.ContentCatalog, unit.Kind, unit.OwnerCivId, unit.Scale);
            entries.Add(new LedgerRowViewModel(
                "Galactic Unit",
                shipName,
                FormatOffset(uC, uR),
                string.Create(CultureInfo.InvariantCulture, $"Galaxy  |  MP {unit.MovementPoints}/{unit.MaxMovementPoints}")));
        }

        foreach (RivalNationLedgerSnapshot rival in session.GetRivalLedgerSnapshots())
        {
            if (!rival.IsContacted)
            {
                continue;
            }

            if (rival.VisibleSettlerCoord is { } rSettler)
            {
                (int rsCol, int rsRow) = rSettler.ToOffset();
                entries.Add(new LedgerRowViewModel(
                    "Rival Unit",
                    string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Settler"),
                    FormatOffset(rsCol, rsRow),
                    string.Create(CultureInfo.InvariantCulture, $"{rival.Strategy.GetDisplayName()}  |  Stance: {rival.RelationWithPlayer.Stance.GetDisplayName()}")));
            }

            foreach (HexCoord campCoord in rival.RevealedCampCoords)
            {
                (int rcCol, int rcRow) = campCoord.ToOffset();
                entries.Add(new LedgerRowViewModel(
                    "Rival Settlement",
                    string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Pioneer Camp"),
                    FormatOffset(rcCol, rcRow),
                    string.Create(CultureInfo.InvariantCulture, $"Revealed Frontier Site  |  {rival.RelationWithPlayer.Stance.GetDisplayName()}")));
            }

            foreach (HexCoord cityCoord in rival.RevealedCityCoords)
            {
                (int rciCol, int rciRow) = cityCoord.ToOffset();
                entries.Add(new LedgerRowViewModel(
                    "Rival Settlement",
                    string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Ancient City"),
                    FormatOffset(rciCol, rciRow),
                    string.Create(CultureInfo.InvariantCulture, $"Revealed Urban Center  |  {rival.RelationWithPlayer.Stance.GetDisplayName()}")));
            }
        }

        return entries;
    }
}
