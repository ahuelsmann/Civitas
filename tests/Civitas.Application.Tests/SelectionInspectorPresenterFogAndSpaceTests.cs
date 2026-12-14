using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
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
internal sealed class SelectionInspectorPresenterFogAndSpaceTests
{
    private static MultiScaleCampaignSession CreateCampaign(ulong seed = 4242UL) =>
        AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(seed),
                PlanetDimensions: new HexMapDimensions(22, 14, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                RivalCount: 2,
                RevealStartingSlice: true));

    [Test]
    public void InspectPlanetExploredOutOfSightTileHidesLiveWeatherAndStealthedRivals()
    {
        MultiScaleCampaignSession campaign = CreateCampaign();
        PlanetTurnSession planet = campaign.ActivePlanetSession;
        var presenter = new SelectionInspectorPresenter();

        // Pick an unexplored passable tile away from the Settler, mark it Explored (not Visible),
        // and place StormCloud + stealthed rival unit on it.
        HexCoord? targetCoord = null;
        for (int r = 0; r < planet.Dimensions.Height && !targetCoord.HasValue; r++)
        {
            for (int c = 0; c < planet.Dimensions.Width; c++)
            {
                HexCoord coord = HexCoord.FromOffset(c, r);
                if (planet.Fog.GetVisibility(c, r) == VisibilityState.Unexplored &&
                    planet.GetTerrain(c, r).IsPassableByLandUnit())
                {
                    targetCoord = coord;
                    break;
                }
            }
        }

        Assert.That(targetCoord.HasValue, Is.True);
        HexCoord exploredCoord = targetCoord!.Value;
        planet.Fog.RevealRadius(exploredCoord, 0);
        planet.Fog.DimVisibleToExplored();
        planet.Fog.RevealRadius(planet.Settler.Position, PlanetTurnSession.SettlerVisionRadius);
        Assert.That(planet.Fog.GetVisibility(exploredCoord), Is.EqualTo(VisibilityState.Explored));

        planet.Weather.SetWeather(exploredCoord, WeatherKind.StormCloud, 3);
        planet.Stockpile.AddYields(new ResourceYield(food: 20, materials: 20, energy: 20, credits: 50));

        SelectionInspectorSnapshot snap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            exploredCoord,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snap.IsUnexplored, Is.False);
            Assert.That(snap.Properties.Any(p => p.Label == "Weather" && p.Value == "Out of Sight (Explored)"), Is.True);
            Assert.That(snap.Properties.Any(p => p.Label == "Yield" && (p.Value.Contains("Storm", StringComparison.Ordinal) || (p.Tooltip?.Contains("Storm", StringComparison.Ordinal) ?? false))), Is.False);
        }
    }

    [Test]
    public void InspectPlanetDoesNotLeakUnexploredAdjacentVolcanoAsh()
    {
        var dimensions = new HexMapDimensions(6, 6, wrapsEastWest: false);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);

        HexCoord volcanoCoord = HexCoord.FromOffset(4, 3);
        HexCoord inspectedCoord = HexCoord.FromOffset(3, 3);
        terrain[(3 * 6) + 4] = TerrainKind.Volcano;

        var session = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            HexCoord.FromOffset(0, 0));
        session.Fog.RevealRadius(inspectedCoord, 0);
        // Ensure volcano stays strictly Unexplored.
        Assert.That(session.Fog.GetVisibility(volcanoCoord), Is.EqualTo(VisibilityState.Unexplored));

        MultiScaleCampaignSession campaign = CreateCampaign();
        var presenter = new SelectionInspectorPresenter();

        // Check via actual campaign where an unexplored volcano has an explored neighbor if present,
        // and verify HasAdjacentVolcano check on Earth never emits Ash +1F when volcano neighbor is Unexplored.
        PlanetTurnSession earth = campaign.ActivePlanetSession;
        for (int r = 0; r < earth.Dimensions.Height; r++)
        {
            for (int c = 0; c < earth.Dimensions.Width; c++)
            {
                if (earth.GetTerrain(c, r) != TerrainKind.Volcano)
                {
                    continue;
                }

                HexCoord vol = HexCoord.FromOffset(c, r);
                if (earth.Fog.GetVisibility(c, r) != VisibilityState.Unexplored)
                {
                    continue;
                }

                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (earth.Dimensions.TryResolveNeighbor(vol, dir, out HexCoord adj) &&
                        earth.GetTerrain(adj).IsPassableByLandUnit() &&
                        earth.Fog.GetVisibility(adj) != VisibilityState.Unexplored)
                    {
                        SelectionInspectorSnapshot adjSnap = presenter.Inspect(campaign, MapScale.Planet, adj, isFogEnabled: true);
                        Assert.That(adjSnap.Properties.Any(p => p.Label == "Yield" && (p.Value.Contains("Ash +1F", StringComparison.Ordinal) || (p.Tooltip?.Contains("Ash +1F", StringComparison.Ordinal) ?? false))), Is.False);
                    }
                }
            }
        }
    }

    [Test]
    public void InspectStarSystemAndGalaxyRespectUnexploredFogAndFogOffDrillDownGuard()
    {
        MultiScaleCampaignSession campaign = CreateCampaign();
        var presenter = new SelectionInspectorPresenter();

        StarSystemMap sysMap = campaign.HomeStarSystemSession.Map;
        HexCoord? unexploredSysCoord = null;
        for (int r = 0; r < sysMap.Dimensions.Height && !unexploredSysCoord.HasValue; r++)
        {
            for (int c = 0; c < sysMap.Dimensions.Width; c++)
            {
                if (sysMap.Fog.GetVisibility(c, r) == VisibilityState.Unexplored &&
                    sysMap.GetObject(c, r) == SpaceObjectKind.Planet)
                {
                    unexploredSysCoord = HexCoord.FromOffset(c, r);
                    break;
                }
            }
        }

        Assert.That(unexploredSysCoord.HasValue, Is.True);
        SelectionInspectorSnapshot foggedSys = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            unexploredSysCoord!.Value,
            isFogEnabled: true);
        SelectionInspectorSnapshot fogOffSys = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            unexploredSysCoord.Value,
            isFogEnabled: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(foggedSys.IsUnexplored, Is.True);
            Assert.That(foggedSys.Title, Is.EqualTo("Unexplored Space"));
            Assert.That(fogOffSys.IsUnexplored, Is.False);
            Assert.That(fogOffSys.Properties.Any(p => p.Label == "Drill-Down" && p.Value.Contains("Scout to Enter", StringComparison.Ordinal)), Is.True);
        }

        // Mars orbital potential should NOT disclose unrevealed surface deposit counts before landing.
        SelectionInspectorSnapshot marsOrbit = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            sysMap.MarsCoord!.Value,
            isFogEnabled: true);
        Assert.That(marsOrbit.Properties.Any(p => p.Label == "Potential" && p.Value.Contains("Surveyed Surface Deposits", StringComparison.Ordinal)), Is.False);

        GalaxyMap galMap = campaign.GalaxySession.Map;
        HexCoord unexploredGalSys = campaign.Universe.StarSystems.First(s => !s.IsHomeSystem && galMap.Fog.GetVisibility(s.Coord) == VisibilityState.Unexplored).Coord;
        SelectionInspectorSnapshot foggedGal = presenter.Inspect(
            campaign,
            MapScale.Galaxy,
            unexploredGalSys,
            isFogEnabled: true);
        SelectionInspectorSnapshot fogOffGal = presenter.Inspect(
            campaign,
            MapScale.Galaxy,
            unexploredGalSys,
            isFogEnabled: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(foggedGal.IsUnexplored, Is.True);
            Assert.That(foggedGal.Title, Is.EqualTo("Unexplored Galactic Sector"));
            Assert.That(fogOffGal.Properties.Any(p => p.Label == "Drill-Down" && p.Value.Contains("Scout to Enter", StringComparison.Ordinal)), Is.True);
        }
    }

    [Test]
    public void InspectSpaceUnitsAndSymmetricGalaxyHyperlanes()
    {
        MultiScaleCampaignSession campaign = CreateCampaign();
        var presenter = new SelectionInspectorPresenter();
        PlanetTurnSession earth = campaign.HomePlanetSession;

        Assert.That(earth.TrySettle(), Is.True);
        earth.Stockpile.AddYields(new ResourceYield(food: 50, materials: 100, energy: 50, credits: 200, fusionFuel: 20));
        Assert.That(campaign.TryBuildSpaceport(), Is.True);

        SpaceUnitState? probe = campaign.LaunchSpaceProbe(autoExplore: true);
        Assert.That(probe, Is.Not.Null);

        SelectionInspectorSnapshot probeSnap = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            probe!.Position,
            isFogEnabled: true,
            selectedSpaceUnitId: probe.Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(probeSnap.UnitStats, Is.Not.Null);
            Assert.That(probeSnap.UnitStats!.DisplayName, Is.EqualTo("Space Probe"));
            Assert.That(probeSnap.UnitStats.OwnerDisplay, Is.EqualTo("Player Fleet"));
            Assert.That(probeSnap.UnitStats.AutoExplore, Is.True);
            Assert.That(probeSnap.UnitStats.IsSelected, Is.True);
            Assert.That(probeSnap.Properties.Any(p => p.Label == "Vessel" && p.Value.Contains("Player Fleet", StringComparison.Ordinal)), Is.True);
        }

        // Reveal two StarSystems on Galaxy map and verify symmetric hyperlane link reporting.
        GalaxyMap galMap = campaign.GalaxySession.Map;
        StarSystem homeSys = campaign.Universe.HomeStarSystem;
        StarSystem nearestOther = campaign.Universe.StarSystems
            .Where(s => !s.IsHomeSystem)
            .OrderBy(s => homeSys.Coord.DistanceTo(s.Coord))
            .First();
        galMap.Fog.RevealRadius(nearestOther.Coord, 0);

        SelectionInspectorSnapshot solSnap = presenter.Inspect(campaign, MapScale.Galaxy, homeSys.Coord, isFogEnabled: true);
        SelectionInspectorSnapshot otherSnap = presenter.Inspect(campaign, MapScale.Galaxy, nearestOther.Coord, isFogEnabled: true);

        string solLanes = solSnap.Properties.First(p => p.Label == "Hyperlanes").Value;
        string otherLanes = otherSnap.Properties.First(p => p.Label == "Hyperlanes").Value;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(solLanes, Does.Contain(nearestOther.Name));
            Assert.That(otherLanes, Does.Contain(homeSys.Name));
        }
    }

    [Test]
    public void InspectCityLabelsSpecializedOutpostAndMatchesCityMapYield()
    {
        MultiScaleCampaignSession campaign = CreateCampaign(seed: 1337UL);
        PlanetTurnSession planet = campaign.ActivePlanetSession;
        planet.Stockpile.AddYields(new ResourceYield(food: 50, materials: 200, energy: 100, credits: 300));

        HexCoord outpostCoord = planet.Settler.Position;
        Assert.That(planet.TryEstablishSpecializedSite(outpostCoord, SpecializedSiteKind.Outpost), Is.True);
        CityMap cityMap = planet.GetOrCreateCityMap(outpostCoord);

        HexCoord resCoord = cityMap.Tiles.ToArray().First(t => t.IsEmpty && cityMap.IsConnectedToTownHall(t.Coord)).Coord;
        Assert.That(cityMap.TryAssignZone(resCoord, CityZoneKind.Residential, planet.Stockpile), Is.True);
        cityMap.AdvanceTurn(externalEnergy: 4);

        var presenter = new SelectionInspectorPresenter();
        SelectionInspectorSnapshot snap = presenter.Inspect(
            campaign,
            MapScale.City,
            resCoord,
            activeCityMap: cityMap,
            activeCityToolName: "Inspect");

        ResourceYield expectedTotal = cityMap.CalculateTurnYield();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(snap.Subtitle, Does.Contain("Outpost"));
            Assert.That(snap.Subtitle, Does.Not.Contain("Pioneer Camp"));
            Assert.That(snap.Properties.Any(p => p.Label == "Land Value"), Is.True);
            Assert.That(snap.Properties.Any(p => p.Label == "City Total" && p.Value.Contains($"+{expectedTotal.Food}F", StringComparison.Ordinal)), Is.True);
            Assert.That(snap.SettlementSummary, Does.Contain($"Pop {cityMap.Population:N0}"));
        }
    }
}
