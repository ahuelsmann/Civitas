using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class SelectionInspectorPresenterTests
{
    private static MultiScaleCampaignSession CreateCampaign(ulong seed = 777UL) =>
        AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(seed),
                PlanetDimensions: new HexMapDimensions(22, 14, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                RivalCount: 2,
                RevealStartingSlice: true));

    [Test]
    public void InspectPlanetEmptyRevealedTileWithoutUnitReturnsFullTerrainAndYields()
    {
        MultiScaleCampaignSession campaign = CreateCampaign();
        PlanetTurnSession planet = campaign.ActivePlanetSession;
        var presenter = new SelectionInspectorPresenter();

        HexCoord? emptyExplored = null;
        for (int row = 0; row < planet.Dimensions.Height && !emptyExplored.HasValue; row++)
        {
            for (int col = 0; col < planet.Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (planet.Fog.GetVisibility(col, row) != VisibilityState.Unexplored &&
                    coord != planet.Settler.Position &&
                    !planet.Units.Any(u => u.IsAlive && u.Position == coord))
                {
                    emptyExplored = coord;
                    break;
                }
            }
        }

        Assert.That(emptyExplored.HasValue, Is.True);
        HexCoord target = emptyExplored!.Value;
        (int tCol, int tRow) = target.ToOffset();
        TerrainKind expectedTerrain = planet.GetTerrain(tCol, tRow);

        SelectionInspectorSnapshot snapshot = presenter.Inspect(
            campaign,
            MapScale.Planet,
            target,
            isFogEnabled: true,
            selectedPlanetUnitId: null,
            isSettlerSelected: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapshot.Scale, Is.EqualTo(MapScale.Planet));
            Assert.That(snapshot.IsUnexplored, Is.False);
            Assert.That(snapshot.CoordBadge, Is.EqualTo($"({tCol}, {tRow})"));
            Assert.That(snapshot.UnitStats, Is.Null);
            Assert.That(snapshot.Title, Does.StartWith(expectedTerrain.GetDisplayName()));
            Assert.That(snapshot.Subtitle, Is.Not.Empty);
            Assert.That(snapshot.HeaderTooltip, Does.Contain("Terrain:"));
            Assert.That(snapshot.HeaderTooltip, Does.Contain("Climate:"));
            Assert.That(snapshot.HeaderTooltip, Does.Contain("Access:"));
            Assert.That(snapshot.HeaderTooltip, Does.Contain("Weather:"));
            Assert.That(snapshot.HeaderTooltip, Does.Contain("Territory:"));
            Assert.That(snapshot.Properties.Any(p => p.Label == "Terrain"), Is.False);
            Assert.That(snapshot.Properties.Any(p => p.Label == "Climate"), Is.False);
            Assert.That(snapshot.Properties.Any(p => p.Label == "Access"), Is.False);
            Assert.That(snapshot.Properties.Any(p => p.Label == "Yield"), Is.True);
            Assert.That(snapshot.Properties.First(p => p.Label == "Yield").Tooltip, Is.Not.Null.And.Not.Empty);
        }
    }

    [Test]
    public void InspectPlanetUnexploredTileDoesNotLeakHiddenDetails()
    {
        MultiScaleCampaignSession campaign = CreateCampaign();
        PlanetTurnSession planet = campaign.ActivePlanetSession;
        var presenter = new SelectionInspectorPresenter();

        HexCoord? unexploredWithDeposit = null;
        HexCoord? anyUnexplored = null;
        for (int row = 0; row < planet.Dimensions.Height; row++)
        {
            for (int col = 0; col < planet.Dimensions.Width; col++)
            {
                if (planet.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    HexCoord coord = HexCoord.FromOffset(col, row);
                    anyUnexplored ??= coord;
                    if (planet.GetResourceDeposit(col, row).HasValue)
                    {
                        unexploredWithDeposit = coord;
                        break;
                    }
                }
            }

            if (unexploredWithDeposit.HasValue)
            {
                break;
            }
        }

        HexCoord target = unexploredWithDeposit ?? anyUnexplored!.Value;
        TileResourceDeposit? hiddenDeposit = planet.GetResourceDeposit(target);
        TerrainKind hiddenTerrain = planet.GetTerrain(target);

        SelectionInspectorSnapshot snapshot = presenter.Inspect(
            campaign,
            MapScale.Planet,
            target,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapshot.IsUnexplored, Is.True);
            Assert.That(snapshot.Title, Is.EqualTo("Unexplored Territory"));
            Assert.That(snapshot.UnitStats, Is.Null);
            Assert.That(snapshot.Properties.Any(p => p.Label == "Visibility" && p.Value == "Unexplored"), Is.True);
            Assert.That(snapshot.Properties.Any(p => p.Value.Contains(hiddenTerrain.GetDisplayName(), StringComparison.Ordinal)), Is.False);
            if (hiddenDeposit is { } dep)
            {
                Assert.That(snapshot.Properties.Any(p => p.Value.Contains(dep.Flavor.GetDisplayName(), StringComparison.Ordinal)), Is.False);
            }
        }
    }

    [Test]
    public void InspectPlanetTileWithUnitSettlementSiteRoadImprovementAndWeather()
    {
        MultiScaleCampaignSession campaign = CreateCampaign(seed: 1024UL);
        PlanetTurnSession planet = campaign.ActivePlanetSession;
        var presenter = new SelectionInspectorPresenter();

        // 1. Inspect tile with active Settler unit.
        HexCoord settlerCoord = planet.Settler.Position;
        int settlerUnitId = planet.Units[0].Id;

        SelectionInspectorSnapshot unitSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            settlerCoord,
            isFogEnabled: true,
            selectedPlanetUnitId: settlerUnitId,
            isSettlerSelected: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(unitSnap.UnitStats, Is.Not.Null);
            Assert.That(unitSnap.UnitStats!.DisplayName, Is.EqualTo("Settler Family"));
            Assert.That(unitSnap.UnitStats.MovementPoints, Is.EqualTo(planet.Settler.MovementPoints));
            Assert.That(unitSnap.UnitStats.ActionPoints, Is.EqualTo(1));
            Assert.That(unitSnap.UnitStats.Health, Is.EqualTo(100));
            Assert.That(unitSnap.UnitStats.IsSelected, Is.True);
            Assert.That(unitSnap.CanRecruitUnits, Is.True);
        }

        // 2. Settle at Settler position and inspect settlement tile.
        Assert.That(planet.TrySettle(), Is.True);
        SelectionInspectorSnapshot campSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            settlerCoord,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(campSnap.Title, Is.EqualTo("Pioneer Camp"));
            Assert.That(campSnap.Properties.Any(p => p.Label == "Settlement" && p.Value.Contains("Pioneer Camp", StringComparison.Ordinal)), Is.True);
            Assert.That(campSnap.Properties.Any(p => p.Label == "City Yield"), Is.True);
            Assert.That(campSnap.CanRecruitUnits, Is.True);
        }

        // 3. Recruit RoadBuilder on adjacent passable tile, build road + improvement + weather.
        HexCoord? workCoord = null;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (planet.Dimensions.TryResolveNeighbor(settlerCoord, dir, out HexCoord neighbor) &&
                planet.GetTerrain(neighbor).IsPassableByLandUnit() &&
                !planet.Sites.TryGetSiteAt(neighbor, out _))
            {
                workCoord = neighbor;
                break;
            }
        }

        Assert.That(workCoord.HasValue, Is.True);
        HexCoord engineerTile = workCoord!.Value;
        planet.Stockpile.AddYields(new ResourceYield(food: 50, materials: 50, energy: 50, credits: 50));
        PlanetaryUnitState? roadBuilder = planet.RecruitUnit(UnitKind.RoadBuilder, engineerTile);
        Assert.That(roadBuilder, Is.Not.Null);
        Assert.That(planet.TryExecuteUnitAction(roadBuilder!.Id, UnitActionKind.BuildRoad), Is.True);

        // Ensure tile has a valid improvement if possible (or transform/place deposit-free farm on Grassland/Plains).
        TileImprovementKind availImp = planet.ResolveAvailableTileImprovement(engineerTile);
        if (availImp != TileImprovementKind.None)
        {
            _ = planet.TryBuildTileImprovement(engineerTile, availImp);
        }

        planet.Weather.SetWeather(engineerTile, WeatherKind.RainCloud, remainingTurns: 3);

        SelectionInspectorSnapshot engineeredSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            engineerTile,
            isFogEnabled: true,
            selectedPlanetUnitId: roadBuilder.Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(engineeredSnap.CanRecruitUnits, Is.False);
            Assert.That(engineeredSnap.Properties.Any(p => p.Label == "Road" && p.Value.Contains("Paved Road", StringComparison.Ordinal)), Is.True);
            Assert.That(engineeredSnap.Properties.Any(p => p.Label == "Weather" && p.Value.Contains("Rain Cloud", StringComparison.Ordinal)), Is.True);
            if (availImp != TileImprovementKind.None)
            {
                Assert.That(engineeredSnap.Properties.Any(p => p.Label == "Improve" && p.Value.Contains(availImp.GetDisplayName(), StringComparison.Ordinal)), Is.True);
            }
        }

        // 4. Specialized site (Area 51 / SecretResearchFacility) inspection — unconditional.
        HexCoord? siteCoord = null;
        for (int r = 0; r < planet.Dimensions.Height && !siteCoord.HasValue; r++)
        {
            for (int c = 0; c < planet.Dimensions.Width; c++)
            {
                HexCoord candidate = HexCoord.FromOffset(c, r);
                if (candidate != engineerTile &&
                    planet.CanEstablishSpecializedSite(candidate, SpecializedSiteKind.SecretResearchFacility, checkCost: true))
                {
                    siteCoord = candidate;
                    break;
                }
            }
        }

        Assert.That(siteCoord.HasValue, Is.True);
        Assert.That(planet.TryEstablishSpecializedSite(siteCoord!.Value, SpecializedSiteKind.SecretResearchFacility), Is.True);
        SelectionInspectorSnapshot siteSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            siteCoord.Value,
            isFogEnabled: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(siteSnap.Title, Does.Contain("[Classified]"));
            Assert.That(siteSnap.Properties.Any(p => p.Label == "Site"), Is.True);
            Assert.That(siteSnap.Properties.Any(p => p.Label == "Site Stats"), Is.True);
            Assert.That(siteSnap.CanRecruitUnits, Is.True);
        }
    }

    [Test]
    public void InspectMoonAndMarsPlanetsShowAirlessNoWeatherOnMoonAndMartianSurfaceOnMars()
    {
        MultiScaleCampaignSession campaign = CreateCampaign(seed: 2026UL);
        var presenter = new SelectionInspectorPresenter();

        // Enter Luna (Moon).
        HexCoord moonCoord = campaign.HomeStarSystemSession.Map.MoonCoord;
        Assert.That(campaign.TrySelectPlanet(moonCoord), Is.True);
        HexCoord moonSettler = campaign.ActivePlanetSession.Settler.Position;

        SelectionInspectorSnapshot moonSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            moonSettler,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(moonSnap.Subtitle, Does.Contain("Luna"));
            Assert.That(moonSnap.HeaderTooltip, Does.Contain("Lunar"));
            Assert.That(moonSnap.Properties.Any(p => p.Label == "Weather" && p.Value == "Airless / No Weather"), Is.True);
            Assert.That(moonSnap.Properties.Any(p => p.Label == "Climate"), Is.False);
        }

        // Enter Mars.
        HexCoord marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(campaign.TrySelectPlanet(marsCoord), Is.True);
        HexCoord marsSettler = campaign.ActivePlanetSession.Settler.Position;

        SelectionInspectorSnapshot marsSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            marsSettler,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(marsSnap.Subtitle, Does.Contain("Mars"));
            Assert.That(marsSnap.HeaderTooltip, Does.Contain("Martian"));
            Assert.That(marsSnap.Properties.Any(p => p.Label == "Weather" && p.Value == "Airless / No Weather"), Is.False);
        }
    }

    [Test]
    public void InspectStarSystemCoversSunsPlanetsMoonJumpGateEmptySpaceAndMultiSunSystem()
    {
        MultiScaleCampaignSession campaign = CreateCampaign(seed: 555UL);
        var presenter = new SelectionInspectorPresenter();
        StarSystemMap homeSysMap = campaign.HomeStarSystemSession.Map;

        // 1. Primary Sun (Sol).
        SelectionInspectorSnapshot sunSnap = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            homeSysMap.SunCoord,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sunSnap.Title, Is.EqualTo("Sol"));
            Assert.That(sunSnap.Properties.Any(p => p.Label == "Primary" && p.Value == "Primary Sun"), Is.True);
            Assert.That(sunSnap.Properties.Any(p => p.Label == "Class" && p.Value.Contains("Yellow", StringComparison.Ordinal)), Is.True);
        }

        // 2. Earth.
        SelectionInspectorSnapshot earthSnap = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            homeSysMap.EarthCoord,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(earthSnap.Title, Is.EqualTo("Earth"));
            Assert.That(earthSnap.Properties.Any(p => p.Label == "Atmosphere" && p.Value.Contains("Weather Active", StringComparison.Ordinal)), Is.True);
            Assert.That(earthSnap.Properties.Any(p => p.Label == "Colony" && p.Value.Contains("Homeworld", StringComparison.Ordinal)), Is.True);
            Assert.That(earthSnap.Properties.Any(p => p.Label == "Drill-Down"), Is.True);
        }

        // 3. Luna (Moon).
        SelectionInspectorSnapshot lunaSnap = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            homeSysMap.MoonCoord,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(lunaSnap.Title, Is.EqualTo("Luna"));
            Assert.That(lunaSnap.Properties.Any(p => p.Label == "Atmosphere" && p.Value == "Airless / No Weather"), Is.True);
            Assert.That(lunaSnap.Properties.Any(p => p.Label == "Potential"), Is.True);
        }

        // 4. Mars.
        SelectionInspectorSnapshot marsSnap = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            homeSysMap.MarsCoord!.Value,
            isFogEnabled: true);

        Assert.That(marsSnap.Title, Is.EqualTo("Mars"));
        Assert.That(marsSnap.Properties.Any(p => p.Label == "Body Kind" && p.Value == "Desert World"), Is.True);

        // 5. JumpGate (reveal fog off to inspect directly).
        HexCoord? jumpGateCoord = null;
        HexCoord? emptyCoord = null;
        for (int r = 0; r < homeSysMap.Dimensions.Height; r++)
        {
            for (int c = 0; c < homeSysMap.Dimensions.Width; c++)
            {
                SpaceObjectKind obj = homeSysMap.GetObject(c, r);
                if (obj == SpaceObjectKind.JumpGate && !jumpGateCoord.HasValue)
                {
                    jumpGateCoord = HexCoord.FromOffset(c, r);
                }
                else if (obj == SpaceObjectKind.Empty && !emptyCoord.HasValue && homeSysMap.Fog.GetVisibility(c, r) != VisibilityState.Unexplored)
                {
                    emptyCoord = HexCoord.FromOffset(c, r);
                }
            }
        }

        if (jumpGateCoord.HasValue)
        {
            SelectionInspectorSnapshot gateSnap = presenter.Inspect(
                campaign,
                MapScale.StarSystem,
                jumpGateCoord.Value,
                isFogEnabled: false);

            Assert.That(gateSnap.Title, Is.EqualTo("Jump Gate"));
            Assert.That(gateSnap.Properties.Any(p => p.Label == "Transit" && p.Value.Contains("[J]", StringComparison.Ordinal)), Is.True);
        }

        if (emptyCoord.HasValue)
        {
            SelectionInspectorSnapshot emptySnap = presenter.Inspect(
                campaign,
                MapScale.StarSystem,
                emptyCoord.Value,
                isFogEnabled: false);

            Assert.That(emptySnap.Title, Is.EqualTo("Deep Space Sector"));
        }

        // 6. Multi-sun outer star system — deterministically locate a system with >= 2 suns.
        MultiScaleCampaignSession? multiSunCampaign = null;
        StarSystem? multiSunSystem = null;
        for (ulong probeSeed = 1UL; probeSeed <= 25UL; probeSeed++)
        {
            MultiScaleCampaignSession candidateCampaign = CreateCampaign(probeSeed);
            StarSystem? found = candidateCampaign.Universe.StarSystems.FirstOrDefault(s => s.Suns.Count > 1);
            if (found is not null)
            {
                multiSunCampaign = candidateCampaign;
                multiSunSystem = found;
                break;
            }
        }

        Assert.That(multiSunSystem, Is.Not.Null);
        multiSunCampaign!.GalaxySession.Map.Fog.RevealRadius(multiSunSystem!.Coord, 0);
        Assert.That(multiSunCampaign.TrySelectStarSystem(multiSunSystem.Coord), Is.True);
        Sun companion = multiSunSystem.Suns.First(s => s.Coord != multiSunSystem.PrimarySun.Coord);

        SelectionInspectorSnapshot companionSnap = presenter.Inspect(
            multiSunCampaign,
            MapScale.StarSystem,
            companion.Coord,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(companionSnap.Title, Is.EqualTo(companion.Name));
            Assert.That(companionSnap.Properties.Any(p => p.Label == "Primary" && p.Value == "Companion Star"), Is.True);
            Assert.That(companionSnap.Properties.Any(p => p.Label == "System Suns" && p.Value.StartsWith($"{multiSunSystem.Suns.Count}", StringComparison.Ordinal)), Is.True);
        }
    }

    [Test]
    public void InspectGalaxyCoversSolHomeSystemForeignSystemAndEmptyGalacticHex()
    {
        MultiScaleCampaignSession campaign = CreateCampaign(seed: 333UL);
        var presenter = new SelectionInspectorPresenter();
        GalaxyMap galMap = campaign.GalaxySession.Map;

        // 1. Sol home system.
        SelectionInspectorSnapshot solSnap = presenter.Inspect(
            campaign,
            MapScale.Galaxy,
            galMap.HomeSystemCoord,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(solSnap.Title, Is.EqualTo("Sol"));
            Assert.That(solSnap.Properties, Has.Count.LessThanOrEqualTo(5));
            Assert.That(solSnap.HeaderTooltip, Does.Contain("Home"));
            Assert.That(solSnap.Properties.Any(p => p.Label == "Suns"), Is.True);
            Assert.That(solSnap.Properties.Any(p => p.Label == "Planets"), Is.True);
            Assert.That(solSnap.Properties.Any(p => p.Label == "Hyperlanes"), Is.True);
            Assert.That(solSnap.Properties.Any(p => p.Label == "Drill-Down"), Is.True);
        }

        // 2. Foreign star system (Fog off).
        StarSystem foreign = campaign.Universe.StarSystems.First(s => !s.IsHomeSystem);
        SelectionInspectorSnapshot foreignSnap = presenter.Inspect(
            campaign,
            MapScale.Galaxy,
            foreign.Coord,
            isFogEnabled: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(foreignSnap.Title, Is.EqualTo(foreign.Name));
            Assert.That(foreignSnap.Properties, Has.Count.LessThanOrEqualTo(5));
            Assert.That(foreignSnap.Subtitle, Does.Contain("Foreign Star System"));
            Assert.That(foreignSnap.HeaderTooltip, Does.Contain("Foreign Star System"));
            Assert.That(foreignSnap.Properties.Any(p => p.Label == "Suns" && p.Value.Contains(foreign.PrimarySun.SpectralClass.GetDisplayName(), StringComparison.Ordinal)), Is.True);
        }

        // 3. Empty galactic hex (revealed neighbor of HomeSystemCoord or Fog off).
        HexCoord? emptyGalaxyCoord = null;
        for (int r = 0; r < galMap.Dimensions.Height && !emptyGalaxyCoord.HasValue; r++)
        {
            for (int c = 0; c < galMap.Dimensions.Width; c++)
            {
                if (galMap.GetObject(c, r) == SpaceObjectKind.Empty &&
                    galMap.Fog.GetVisibility(c, r) != VisibilityState.Unexplored)
                {
                    emptyGalaxyCoord = HexCoord.FromOffset(c, r);
                    break;
                }
            }
        }

        Assert.That(emptyGalaxyCoord.HasValue, Is.True);
        SelectionInspectorSnapshot emptySnap = presenter.Inspect(
            campaign,
            MapScale.Galaxy,
            emptyGalaxyCoord!.Value,
            isFogEnabled: true);

        Assert.That(emptySnap.Title, Is.EqualTo("Galactic Sector"));
    }

    [Test]
    public void InspectCityCoversTownHallRoadZonesLandmarksAndUnzonedParcels()
    {
        MultiScaleCampaignSession campaign = CreateCampaign(seed: 909UL);
        PlanetTurnSession planet = campaign.ActivePlanetSession;
        HexCoord settlerCoord = planet.Settler.Position;
        Assert.That(planet.TrySettle(), Is.True);

        CityMap cityMap = planet.GetOrCreateCityMap(settlerCoord);
        planet.Stockpile.AddYields(new ResourceYield(food: 50, materials: 100, energy: 50, credits: 200));

        // Find starter road, empty parcels for Residential, Commercial, Industrial, Landmark, and an Unzoned parcel.
        HexCoord? roadCoord = null;
        var emptyCoords = new List<HexCoord>();
        foreach (CityTileState tile in cityMap.Tiles)
        {
            if (tile.HasRoad && tile.Landmark == CityLandmarkKind.None && !roadCoord.HasValue)
            {
                roadCoord = tile.Coord;
            }
            else if (tile.IsEmpty)
            {
                emptyCoords.Add(tile.Coord);
            }
        }

        Assert.That(roadCoord.HasValue, Is.True);
        Assert.That(emptyCoords.Count, Is.GreaterThanOrEqualTo(5));

        // Place adjacent to Town Hall / starter road so connectivity works cleanly.
        HexCoord resCoord = emptyCoords.First(c => cityMap.IsConnectedToTownHall(c));
        Assert.That(cityMap.TryAssignZone(resCoord, CityZoneKind.Residential, planet.Stockpile), Is.True);

        HexCoord comCoord = emptyCoords.First(c => c != resCoord && cityMap.IsConnectedToTownHall(c));
        Assert.That(cityMap.TryAssignZone(comCoord, CityZoneKind.Commercial, planet.Stockpile), Is.True);

        HexCoord indCoord = emptyCoords.First(c => c != resCoord && c != comCoord && cityMap.IsConnectedToTownHall(c));
        Assert.That(cityMap.TryAssignZone(indCoord, CityZoneKind.Industrial, planet.Stockpile), Is.True);

        HexCoord landmarkCoord = emptyCoords.First(c => c != resCoord && c != comCoord && c != indCoord);
        Assert.That(cityMap.TryBuildLandmark(landmarkCoord, CityLandmarkKind.Granary, planet.Stockpile), Is.True);

        HexCoord unzonedCoord = emptyCoords.First(c => c != resCoord && c != comCoord && c != indCoord && c != landmarkCoord);

        // Advance one turn so connected zones grow to Level 1 and generate yield/population/jobs.
        cityMap.AdvanceTurn(externalEnergy: 4);

        var presenter = new SelectionInspectorPresenter();

        using (Assert.EnterMultipleScope())
        {
            SelectionInspectorSnapshot hallSnap = presenter.Inspect(campaign, MapScale.City, cityMap.TownHallCoord, activeCityMap: cityMap);
            Assert.That(hallSnap.Title, Is.EqualTo("Town Hall"));
            Assert.That(hallSnap.Properties.Any(p => p.Label == "Zone" && p.Value == "Civic Landmark"), Is.True);

            SelectionInspectorSnapshot roadSnap = presenter.Inspect(campaign, MapScale.City, roadCoord!.Value, activeCityMap: cityMap);
            Assert.That(roadSnap.Title, Is.EqualTo("Asphalt Road"));
            Assert.That(roadSnap.Properties.Any(p => p.Label == "Zone" && p.Value == "Infrastructure"), Is.True);

            SelectionInspectorSnapshot resSnap = presenter.Inspect(campaign, MapScale.City, resCoord, activeCityMap: cityMap);
            Assert.That(resSnap.Title, Is.EqualTo("Residential Zone"));
            Assert.That(resSnap.Properties.Any(p => p.Label == "Pop / Jobs" && p.Value.Contains("Residents", StringComparison.Ordinal)), Is.True);
            Assert.That(resSnap.Properties.Any(p => p.Label == "Parcel Yield" && p.Value.Contains('F', StringComparison.Ordinal)), Is.True);

            SelectionInspectorSnapshot comSnap = presenter.Inspect(campaign, MapScale.City, comCoord, activeCityMap: cityMap);
            Assert.That(comSnap.Title, Is.EqualTo("Commercial Zone"));
            Assert.That(comSnap.Properties.Any(p => p.Label == "Pop / Jobs" && p.Value.Contains("Commercial Jobs", StringComparison.Ordinal)), Is.True);

            SelectionInspectorSnapshot indSnap = presenter.Inspect(campaign, MapScale.City, indCoord, activeCityMap: cityMap);
            Assert.That(indSnap.Title, Is.EqualTo("Industrial Zone"));
            Assert.That(indSnap.Properties.Any(p => p.Label == "Pop / Jobs" && p.Value.Contains("Industrial Jobs", StringComparison.Ordinal)), Is.True);

            SelectionInspectorSnapshot landmarkSnap = presenter.Inspect(campaign, MapScale.City, landmarkCoord, activeCityMap: cityMap);
            Assert.That(landmarkSnap.Title, Is.EqualTo("Granary"));
            Assert.That(landmarkSnap.Properties.Any(p => p.Label == "Parcel Yield" && p.Value.Contains("+3F", StringComparison.Ordinal)), Is.True);

            SelectionInspectorSnapshot unzonedSnap = presenter.Inspect(campaign, MapScale.City, unzonedCoord, activeCityMap: cityMap);
            Assert.That(unzonedSnap.Title, Is.EqualTo("Unzoned Parcel"));
            Assert.That(unzonedSnap.Properties.Any(p => p.Label == "Zone" && p.Value == "Unzoned"), Is.True);
        }
    }

    [Test]
    public void GuardClausesThrowOnNullCampaignOrInvalidScale()
    {
        MultiScaleCampaignSession campaign = CreateCampaign();
        var presenter = new SelectionInspectorPresenter();

        Assert.Throws<ArgumentNullException>(() => presenter.Inspect(null!, MapScale.Planet, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => presenter.Inspect(campaign, (MapScale)999, null));
    }

    [Test]
    public void InspectPlanetHighlightsRiversAncientPoisAndBlizzardWeather()
    {
        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            planetDimensions: new HexMapDimensions(96, 48, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(24, 24, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(32, 24, wrapsEastWest: false));
        PlanetTurnSession planet = campaign.ActivePlanetSession;
        var presenter = new SelectionInspectorPresenter();

        HexCoord riverCoord = campaign.HomePlanetMap.RiverPaths[0].LandTiles[0];
        planet.Weather.SetWeather(riverCoord, WeatherKind.Blizzard, 3);

        HexCoord? treasureOrRuinsCoord = null;
        for (int row = 0; row < planet.Dimensions.Height && !treasureOrRuinsCoord.HasValue; row++)
        {
            for (int col = 0; col < planet.Dimensions.Width; col++)
            {
                if (planet.GetResourceDeposit(col, row) is { } dep &&
                    dep.Flavor is ResourceDepositFlavor.AncientTreasure or ResourceDepositFlavor.AncientRuins)
                {
                    treasureOrRuinsCoord = HexCoord.FromOffset(col, row);
                    break;
                }
            }
        }

        SelectionInspectorSnapshot riverSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            riverCoord,
            isFogEnabled: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(riverSnap.Properties.Any(p => p.Label == "River" && p.Value.Contains("+1 Food", StringComparison.Ordinal)), Is.True);
            Assert.That(riverSnap.Properties.Any(p => p.Label == "Yield" && p.Tooltip is not null && p.Tooltip.Contains("River", StringComparison.Ordinal)), Is.True);
            Assert.That(riverSnap.Properties.Any(p => p.Label == "Weather" && p.Value.Contains("Polar Blizzard", StringComparison.Ordinal) && p.Tone == InspectorPropertyTone.Warning), Is.True);

            if (treasureOrRuinsCoord is { } poiCoord)
            {
                SelectionInspectorSnapshot poiSnap = presenter.Inspect(campaign, MapScale.Planet, poiCoord, isFogEnabled: false);
                Assert.That(poiSnap.Properties.Any(p => p.Label == "Exploration"), Is.True);
            }

            SelectionInspectorSnapshot galSnap = presenter.Inspect(
                campaign,
                MapScale.Galaxy,
                campaign.Universe.HomeStarSystem.Coord,
                isFogEnabled: false);
            Assert.That(galSnap.Properties.Any(p => p.Label == "Quadrant" && p.Value.EndsWith("Quadrant", StringComparison.Ordinal)), Is.True);
        }

        // Switch to Luna, find a Moon Helium-3 crater deposit, build a Mine, and verify Spaceport gating in inspector.
        HexCoord moonCoord = campaign.HomeStarSystemSession.Map.MoonCoord;
        Assert.That(campaign.TrySelectPlanet(moonCoord), Is.True);
        PlanetTurnSession moon = campaign.ActivePlanetSession;
        moon.Stockpile.AddYields(new ResourceYield(materials: 30, credits: 30));
        HexCoord? moonHelium = null;
        for (int r = 0; r < moon.Dimensions.Height && !moonHelium.HasValue; r++)
        {
            for (int c = 0; c < moon.Dimensions.Width; c++)
            {
                if (moon.GetResourceDeposit(c, r) is { Flavor: ResourceDepositFlavor.Helium3Craters })
                {
                    moonHelium = HexCoord.FromOffset(c, r);
                    break;
                }
            }
        }

        Assert.That(moonHelium.HasValue, Is.True);
        Assert.That(moon.TryBuildTileImprovement(moonHelium!.Value, TileImprovementKind.Mine), Is.True);

        SelectionInspectorSnapshot preSpaceport = presenter.Inspect(campaign, MapScale.Planet, moonHelium.Value, isFogEnabled: false);
        moon.HasSpaceport = true;
        SelectionInspectorSnapshot postSpaceport = presenter.Inspect(campaign, MapScale.Planet, moonHelium.Value, isFogEnabled: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(preSpaceport.Properties.Any(p => p.Label == "Improve" && !p.Value.Contains("FF", StringComparison.Ordinal)), Is.True);
            Assert.That(preSpaceport.Properties.Any(p => p.Label == "Yield" && !p.Value.Contains("FF", StringComparison.Ordinal)), Is.True);
            Assert.That(postSpaceport.Properties.Any(p => p.Label == "Improve" && p.Value.Contains("+2FF", StringComparison.Ordinal)), Is.True);
            Assert.That(postSpaceport.Properties.Any(p => p.Label == "Yield" && p.Value.Contains("+4FF", StringComparison.Ordinal)), Is.True);
        }
    }

    [Test]
    public void InspectPlanetDeclutteredSnapshotOmitsDefaultsAndMovesBreakdownsToTooltips()
    {
        MultiScaleCampaignSession campaign = CreateCampaign(seed: 1024UL);
        PlanetTurnSession session = campaign.ActivePlanetSession;
        var presenter = new SelectionInspectorPresenter();

        HexCoord? depositCoord = null;
        for (int r = 0; r < session.Dimensions.Height && !depositCoord.HasValue; r++)
        {
            for (int c = 0; c < session.Dimensions.Width; c++)
            {
                HexCoord candidate = HexCoord.FromOffset(c, r);
                if (session.GetResourceDeposit(c, r) is { } dep &&
                    !dep.RequiresSpaceport &&
                    !dep.Kind.IsSpace() &&
                    !session.HasRiver(candidate) &&
                    session.Units.All(u => u.Position != candidate) &&
                    !session.BorderGrid.GetTile(c, r).IsBorderTile &&
                    !session.IsRivalBorderTile(candidate))
                {
                    depositCoord = candidate;
                    break;
                }
            }
        }

        Assert.That(depositCoord.HasValue, Is.True);
        HexCoord target = depositCoord!.Value;
        (int tCol, int tRow) = target.ToOffset();
        TileResourceDeposit deposit = session.GetResourceDeposit(tCol, tRow)!.Value;

        session.RestoreState(
            turnNumber: 1,
            new ResourceYield(),
            terrainOverrides: [(target, TerrainKind.Hills)],
            settlements: [],
            sites: [],
            units: [.. session.Units],
            unlockedProgressionNodeIds: [],
            improvements: [],
            roadTiles: [],
            weatherCells: []);
        session.Fog.RevealRadius(target, 1);

        // Plain wild Hills + deposit: no road, clear skies, unclaimed frontier.
        SelectionInspectorSnapshot wildSnap = presenter.Inspect(campaign, MapScale.Planet, target, isFogEnabled: true);
        SelectionInspectorSnapshot settlerSnap = presenter.Inspect(campaign, MapScale.Planet, session.Settler.Position, isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(wildSnap.CanRecruitUnits, Is.False);
            Assert.That(settlerSnap.CanRecruitUnits, Is.True);
            Assert.That(wildSnap.Properties.Any(static p => p.Label is "Terrain" or "Climate" or "Access"), Is.False);
            Assert.That(wildSnap.Properties.Any(static p => p.Label is "Road" or "Weather" or "Territory"), Is.False);

            InspectorPropertyEntry yieldProp = wildSnap.Properties.Single(static p => p.Label == "Yield");
            Assert.That(yieldProp.Value, Does.Contain("+1M"));
            Assert.That(yieldProp.Value, Does.Not.Contain("+0F"));
            Assert.That(yieldProp.Value, Does.Not.Contain("+0E"));
            Assert.That(yieldProp.Tooltip, Does.Contain("Unworked"));
            Assert.That(yieldProp.Tooltip, Does.Contain("Base +1M"));
            Assert.That(yieldProp.Tooltip, Does.Contain("Dep +"));

            InspectorPropertyEntry depositProp = wildSnap.Properties.Single(static p => p.Label == "Deposit");
            Assert.That(depositProp.Value, Does.Contain($"+{deposit.YieldPerTurn}"));
            Assert.That(depositProp.Tooltip, Does.Contain(deposit.Kind.GetDisplayName()));

            Assert.That(wildSnap.HeaderTooltip, Does.Contain("Weather: Clear Skies"));
            Assert.That(wildSnap.HeaderTooltip, Does.Contain("Territory: Unclaimed Frontier"));
            Assert.That(wildSnap.HeaderTooltip, Does.Contain("+3 DEF"));
        }

        // Now add road, active weather, and player territory: conditional badges appear.
        session.RestoreState(
            turnNumber: 1,
            new ResourceYield(),
            terrainOverrides: [(target, TerrainKind.Hills)],
            settlements: [],
            sites: [],
            units: [.. session.Units],
            unlockedProgressionNodeIds: [],
            improvements: [],
            roadTiles: [target],
            weatherCells: [new WeatherCell(target, WeatherKind.RainCloud, 2)]);
        session.BorderGrid.SetTile(tCol, tRow, TileBorderState.ForStructure(BorderTileKind.Fence));
        session.Fog.RevealRadius(target, 1);

        SelectionInspectorSnapshot activeSnap = presenter.Inspect(campaign, MapScale.Planet, target, isFogEnabled: true);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(activeSnap.Properties.Any(static p => p.Label == "Road"), Is.True);
            Assert.That(activeSnap.Properties.Any(static p => p.Label == "Weather" && p.Value.Contains("Rain Cloud", StringComparison.Ordinal)), Is.True);
            Assert.That(activeSnap.Properties.Any(static p => p.Label == "Territory" && p.Value.Contains("Player", StringComparison.Ordinal)), Is.True);
        }
    }
}
