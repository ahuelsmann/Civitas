using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Weather;

[TestFixture]
internal sealed class WeatherSimulationTests
{
    [Test]
    public void WeatherKindAndCellValidationCoverAllEnumsAndBounds()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(WeatherKindExtensions.ActiveKinds, Is.EqualTo(new[]
            {
                WeatherKind.RainCloud,
                WeatherKind.StormCloud,
                WeatherKind.Tornado,
                WeatherKind.Blizzard,
            }));

            Assert.That(WeatherKind.Clear.GetDisplayName(), Is.EqualTo("Clear Skies"));
            Assert.That(WeatherKind.RainCloud.GetDisplayName(), Is.EqualTo("Rain Cloud"));
            Assert.That(WeatherKind.StormCloud.GetDisplayName(), Is.EqualTo("Storm Cloud"));
            Assert.That(WeatherKind.Tornado.GetDisplayName(), Is.EqualTo("Tornado"));
            Assert.That(WeatherKind.Blizzard.GetDisplayName(), Is.EqualTo("Polar Blizzard"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((WeatherKind)99).GetDisplayName());

            Assert.That(WeatherKind.Clear.GetEffectSummary(), Is.EqualTo("Normal Yield"));
            Assert.That(WeatherKind.RainCloud.GetEffectSummary(), Is.EqualTo("+1 Food"));
            Assert.That(WeatherKind.StormCloud.GetEffectSummary(hasSpaceEraEnergyBonus: false), Is.EqualTo("-1 Mat, -1 Cr"));
            Assert.That(WeatherKind.StormCloud.GetEffectSummary(hasSpaceEraEnergyBonus: true), Is.EqualTo("-1 Mat, -1 Cr, +1 Eng"));
            Assert.That(WeatherKind.Tornado.GetEffectSummary(), Is.EqualTo("-2 Food, -2 Mat"));
            Assert.That(WeatherKind.Blizzard.GetEffectSummary(), Is.EqualTo("-1 Food, -1 Mat"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((WeatherKind)99).GetEffectSummary());

            HexCoord coord = HexCoord.FromOffset(3, 4);
            WeatherCell clear = WeatherCell.Clear(coord);
            Assert.That(clear.Coord, Is.EqualTo(coord));
            Assert.That(clear.Kind, Is.EqualTo(WeatherKind.Clear));
            Assert.That(clear.RemainingTurns, Is.Zero);
            Assert.That(clear.IsActive, Is.False);

            var rain = new WeatherCell(coord, WeatherKind.RainCloud, 3);
            Assert.That(rain.IsActive, Is.True);
            Assert.That(rain.RemainingTurns, Is.EqualTo(3));

            var expired = new WeatherCell(coord, WeatherKind.RainCloud, 0);
            Assert.That(expired.IsActive, Is.False);

            Assert.Throws<ArgumentOutOfRangeException>(() => new WeatherCell(coord, (WeatherKind)42, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WeatherCell(coord, WeatherKind.StormCloud, -1));
            Assert.Throws<ArgumentException>(() => new WeatherCell(coord, WeatherKind.Clear, 2));
        }
    }

    [Test]
    public void WeatherGridSupportsWrappedAccessMutationCountingAndClearAll()
    {
        var dimensions = new HexMapDimensions(width: 10, height: 6, wrapsEastWest: true);
        var grid = new WeatherGrid(dimensions);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => new WeatherGrid(null!));
            Assert.That(grid.Dimensions, Is.SameAs(dimensions));
            Assert.That(grid.Cells.Length, Is.EqualTo(dimensions.TotalTiles));
            Assert.That(grid.CountTotalActive(), Is.Zero);
            Assert.That(grid.CountActive(WeatherKind.Clear), Is.EqualTo(dimensions.TotalTiles));
            Assert.That(grid.GetActiveCells(), Is.Empty);

            HexCoord wrappedCoord = HexCoord.FromOffset(12, 2);
            HexCoord canonicalCoord = HexCoord.FromOffset(2, 2);
            grid.SetWeather(wrappedCoord, WeatherKind.StormCloud, 4);

            Assert.That(grid.GetWeatherAt(2, 2), Is.EqualTo(WeatherKind.StormCloud));
            Assert.That(grid.GetWeatherAt(canonicalCoord), Is.EqualTo(WeatherKind.StormCloud));
            Assert.That(grid.GetWeatherAt(wrappedCoord), Is.EqualTo(WeatherKind.StormCloud));
            Assert.That(grid.TryGetWeatherAt(wrappedCoord, out WeatherKind queriedKind), Is.True);
            Assert.That(queriedKind, Is.EqualTo(WeatherKind.StormCloud));

            WeatherCell cell = grid.GetCell(2, 2);
            Assert.That(cell, Is.EqualTo(new WeatherCell(canonicalCoord, WeatherKind.StormCloud, 4)));
            Assert.That(grid.GetCell(wrappedCoord), Is.EqualTo(cell));
            Assert.That(grid.TryGetCell(wrappedCoord, out WeatherCell tryCell), Is.True);
            Assert.That(tryCell, Is.EqualTo(cell));

            HexCoord outOfBounds = HexCoord.FromOffset(2, -1);
            Assert.That(grid.TryGetWeatherAt(outOfBounds, out WeatherKind oobKind), Is.False);
            Assert.That(oobKind, Is.EqualTo(WeatherKind.Clear));
            Assert.That(grid.TryGetCell(outOfBounds, out WeatherCell oobCell), Is.False);
            Assert.That(oobCell, Is.EqualTo(default(WeatherCell)));

            grid.SetWeather(HexCoord.FromOffset(4, 3), WeatherKind.Tornado, 2);
            Assert.That(grid.CountTotalActive(), Is.EqualTo(2));
            Assert.That(grid.CountActive(WeatherKind.StormCloud), Is.EqualTo(1));
            Assert.That(grid.CountActive(WeatherKind.Tornado), Is.EqualTo(1));
            Assert.That(grid.GetActiveCells(), Has.Count.EqualTo(2));

            // Setting remainingTurns == 0 or WeatherKind.Clear clears the cell.
            grid.SetWeather(canonicalCoord, WeatherKind.StormCloud, 0);
            Assert.That(grid.GetWeatherAt(canonicalCoord), Is.EqualTo(WeatherKind.Clear));
            grid.SetWeather(HexCoord.FromOffset(4, 3), WeatherKind.Clear, 0);
            Assert.That(grid.CountTotalActive(), Is.Zero);

            grid.SetWeather(HexCoord.FromOffset(1, 1), WeatherKind.RainCloud, 3);
            Assert.That(grid.CountTotalActive(), Is.EqualTo(1));
            grid.ClearAll();
            Assert.That(grid.CountTotalActive(), Is.Zero);

            Assert.Throws<ArgumentOutOfRangeException>(() => grid.SetWeather(canonicalCoord, (WeatherKind)77, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.SetWeather(canonicalCoord, WeatherKind.RainCloud, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.CountActive((WeatherKind)77));
        }
    }

    [Test]
    public void ApplyWeatherToTileYieldAppliesBonusesMalusesClampingAndSpaceEnergy()
    {
        var richBase = new ResourceYield(
            food: 3,
            materials: 4,
            energy: 2,
            credits: 5,
            spaceMetals: 2,
            fusionFuel: 1,
            exotics: 3);
        var lowBase = new ResourceYield(food: 1, materials: 0, energy: 0, credits: 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(WeatherSimulation.ApplyWeatherToTileYield(richBase, WeatherKind.Clear), Is.EqualTo(richBase));

            Assert.That(
                WeatherSimulation.ApplyWeatherToTileYield(richBase, WeatherKind.RainCloud),
                Is.EqualTo(new ResourceYield(food: 4, materials: 4, energy: 2, credits: 5, spaceMetals: 2, fusionFuel: 1, exotics: 3)));

            Assert.That(
                WeatherSimulation.ApplyWeatherToTileYield(richBase, WeatherKind.StormCloud, hasSpaceEraEnergyBonus: false),
                Is.EqualTo(new ResourceYield(food: 3, materials: 3, energy: 2, credits: 4, spaceMetals: 2, fusionFuel: 1, exotics: 3)));

            Assert.That(
                WeatherSimulation.ApplyWeatherToTileYield(richBase, WeatherKind.StormCloud, hasSpaceEraEnergyBonus: true),
                Is.EqualTo(new ResourceYield(food: 3, materials: 3, energy: 3, credits: 4, spaceMetals: 2, fusionFuel: 1, exotics: 3)));

            Assert.That(
                WeatherSimulation.ApplyWeatherToTileYield(lowBase, WeatherKind.StormCloud, hasSpaceEraEnergyBonus: false),
                Is.EqualTo(new ResourceYield(food: 1, materials: 0, energy: 0, credits: 0)));

            Assert.That(
                WeatherSimulation.ApplyWeatherToTileYield(richBase, WeatherKind.Tornado),
                Is.EqualTo(new ResourceYield(food: 1, materials: 2, energy: 2, credits: 5, spaceMetals: 2, fusionFuel: 1, exotics: 3)));

            Assert.That(
                WeatherSimulation.ApplyWeatherToTileYield(lowBase, WeatherKind.Tornado),
                Is.EqualTo(ResourceYield.Zero));

            Assert.That(
                WeatherSimulation.ApplyWeatherToTileYield(richBase, WeatherKind.Blizzard),
                Is.EqualTo(new ResourceYield(food: 2, materials: 3, energy: 2, credits: 5, spaceMetals: 2, fusionFuel: 1, exotics: 3)));

            Assert.That(
                WeatherSimulation.ApplyWeatherToTileYield(lowBase, WeatherKind.Blizzard),
                Is.EqualTo(ResourceYield.Zero));

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                WeatherSimulation.ApplyWeatherToTileYield(richBase, (WeatherKind)99));
        }
    }

    [Test]
    public void SeedingAndPerTurnDriftAreDeterministicAndRespectBiomeAffinities()
    {
        var dimensions = new HexMapDimensions(width: 24, height: 16, wrapsEastWest: true);
        PlanetMap planet = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, WorldSeed.Default);
        TerrainKind[] terrain = planet.ToTerrainArray();

        var gridA = new WeatherGrid(dimensions);
        var gridB = new WeatherGrid(dimensions);

        WeatherSimulation.SeedInitialWeather(gridA, terrain, WorldSeed.Default, turnNumber: 1);
        WeatherSimulation.SeedInitialWeather(gridB, terrain, WorldSeed.Default, turnNumber: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(gridA.GetActiveCells(), Is.EqualTo(gridB.GetActiveCells()));
            Assert.That(gridA.CountActive(WeatherKind.RainCloud), Is.GreaterThanOrEqualTo(1));
            Assert.That(gridA.CountActive(WeatherKind.StormCloud), Is.GreaterThanOrEqualTo(1));
            Assert.That(gridA.CountActive(WeatherKind.Tornado), Is.GreaterThanOrEqualTo(1));

            for (int turn = 2; turn <= 6; turn++)
            {
                WeatherSimulation.AdvanceTurn(gridA, terrain, WorldSeed.Default, turn);
                WeatherSimulation.AdvanceTurn(gridB, terrain, WorldSeed.Default, turn);
                Assert.That(gridA.GetActiveCells(), Is.EqualTo(gridB.GetActiveCells()));
            }

            // Different seed produces distinct weather layout.
            var gridOtherSeed = new WeatherGrid(dimensions);
            WeatherSimulation.SeedInitialWeather(gridOtherSeed, terrain, new WorldSeed(0x1122_3344_5566_7788UL), turnNumber: 1);
            Assert.That(gridOtherSeed.GetActiveCells(), Is.Not.EqualTo(gridA.GetActiveCells()));

            // 40x28 standard planet caps active weather cells cleanly to 2-4 total fronts.
            var planet40x28 = new HexMapDimensions(width: 40, height: 28, wrapsEastWest: true);
            PlanetMap fullPlanet = PlanetMapGenerator.Generate(planet40x28, PlanetKind.EarthLike, WorldSeed.Default);
            var weather40x28 = new WeatherGrid(planet40x28);
            WeatherSimulation.SeedInitialWeather(weather40x28, fullPlanet.ToTerrainArray(), WorldSeed.Default);
            Assert.That(weather40x28.CountTotalActive(), Is.InRange(2, 4));
            Assert.That(weather40x28.CountActive(WeatherKind.Blizzard), Is.EqualTo(1));

            // 72x46 large EarthLike world scales up to 2 blizzards, 2 storms, 2 rains, 1 tornado (7 fronts).
            var planet72x46 = new HexMapDimensions(width: 72, height: 46, wrapsEastWest: true);
            PlanetMap largePlanet = PlanetMapGenerator.Generate(planet72x46, PlanetKind.EarthLike, WorldSeed.Default);
            var weather72x46 = new WeatherGrid(planet72x46);
            WeatherSimulation.SeedInitialWeather(weather72x46, largePlanet.ToTerrainArray(), WorldSeed.Default);
            Assert.That(weather72x46.CountActive(WeatherKind.Blizzard), Is.EqualTo(2));
            Assert.That(weather72x46.CountTotalActive(), Is.EqualTo(7));
            foreach (WeatherCell cell in weather72x46.GetActiveCells())
            {
                if (cell.Kind != WeatherKind.Blizzard)
                {
                    continue;
                }

                TerrainKind blizzardTerrain = largePlanet.GetTerrain(cell.Coord);
                Assert.That(blizzardTerrain, Is.AnyOf(TerrainKind.Snow, TerrainKind.Glacier, TerrainKind.Tundra));
            }

            // Fallback polar-latitude blizzard spawn works when no Snow/Glacier/Tundra exists, excluding Volcano.
            var warmPolarDims = new HexMapDimensions(width: 15, height: 10, wrapsEastWest: true);
            var warmPolarTerrain = new TerrainKind[warmPolarDims.TotalTiles];
            Array.Fill(warmPolarTerrain, TerrainKind.Grassland);
            for (int c = 0; c < warmPolarDims.Width; c++)
            {
                warmPolarTerrain[c] = TerrainKind.Volcano;
            }

            var warmPolarWeather = new WeatherGrid(warmPolarDims);
            WeatherSimulation.SeedInitialWeather(warmPolarWeather, warmPolarTerrain, WorldSeed.Default);
            Assert.That(warmPolarWeather.CountActive(WeatherKind.Blizzard), Is.EqualTo(1));
            foreach (WeatherCell cell in warmPolarWeather.GetActiveCells())
            {
                if (cell.Kind == WeatherKind.Blizzard)
                {
                    (_, int bRow) = cell.Coord.ToOffset();
                    Assert.That(warmPolarTerrain[(bRow * warmPolarDims.Width) + cell.Coord.ToOffset().Column], Is.Not.EqualTo(TerrainKind.Volcano));
                    double lat = Math.Abs(((bRow / (double)(warmPolarDims.Height - 1)) * 2.0) - 1.0);
                    Assert.That(lat, Is.GreaterThanOrEqualTo(0.77));
                }
            }

            // Tiny map under 12 tiles spawns 0 cells gracefully.
            var tinyDims = new HexMapDimensions(3, 3, wrapsEastWest: false);
            var tinyTerrain = new TerrainKind[tinyDims.TotalTiles];
            Array.Fill(tinyTerrain, TerrainKind.Grassland);
            var tinyGrid = new WeatherGrid(tinyDims);
            WeatherSimulation.SeedInitialWeather(tinyGrid, tinyTerrain, WorldSeed.Default);
            Assert.That(tinyGrid.CountTotalActive(), Is.Zero);

            // Validation errors.
            Assert.Throws<ArgumentNullException>(() => WeatherSimulation.SeedInitialWeather(null!, terrain, WorldSeed.Default));
            Assert.Throws<ArgumentNullException>(() => WeatherSimulation.AdvanceTurn(null!, terrain, WorldSeed.Default, 2));
            Assert.Throws<ArgumentException>(() => WeatherSimulation.SeedInitialWeather(gridA, [TerrainKind.Grassland], WorldSeed.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() => WeatherSimulation.SeedInitialWeather(gridA, terrain, WorldSeed.Default, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => WeatherSimulation.AdvanceTurn(gridA, terrain, WorldSeed.Default, 0));
        }
    }

    [Test]
    public void AdvanceTurnDriftsCellsOneHexDissipatesExpiredAndHandlesCrowdedNeighbors()
    {
        var dimensions = new HexMapDimensions(width: 8, height: 6, wrapsEastWest: false);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Desert);

        var grid = new WeatherGrid(dimensions);
        HexCoord origin = HexCoord.FromOffset(3, 3);
        grid.SetWeather(origin, WeatherKind.RainCloud, remainingTurns: 2);
        grid.SetWeather(HexCoord.FromOffset(1, 1), WeatherKind.Tornado, remainingTurns: 1);

        WeatherSimulation.AdvanceTurn(grid, terrain, WorldSeed.Default, nextTurnNumber: 2, allowSpawning: false);

        using (Assert.EnterMultipleScope())
        {
            // Tornado had 1 remaining turn -> dissipated; RainCloud drifted 1 hex and has 1 turn left.
            Assert.That(grid.CountActive(WeatherKind.Tornado), Is.Zero);
            IReadOnlyList<WeatherCell> active = grid.GetActiveCells();
            Assert.That(active, Has.Count.EqualTo(1));
            Assert.That(active[0].Kind, Is.EqualTo(WeatherKind.RainCloud));
            Assert.That(active[0].RemainingTurns, Is.EqualTo(1));
            Assert.That(origin.DistanceTo(active[0].Coord), Is.EqualTo(1));

            // Next turn: RainCloud also expires.
            WeatherSimulation.AdvanceTurn(grid, terrain, WorldSeed.Default, nextTurnNumber: 3, allowSpawning: false);
            Assert.That(grid.CountTotalActive(), Is.Zero);

            // Fallback spawn pool on all-Mountain map still handles Tornado land-passability exclusion cleanly.
            var mountainTerrain = new TerrainKind[dimensions.TotalTiles];
            Array.Fill(mountainTerrain, TerrainKind.Mountain);
            WeatherSimulation.SeedInitialWeather(grid, mountainTerrain, WorldSeed.Default);
            Assert.That(grid.CountActive(WeatherKind.Tornado), Is.Zero);
            Assert.That(grid.CountActive(WeatherKind.StormCloud), Is.GreaterThanOrEqualTo(1));

            // Fully surrounded cell stays in place if all 6 neighbors are blocked by other cells.
            grid.ClearAll();
            HexCoord center = HexCoord.FromOffset(4, 3);
            grid.SetWeather(center, WeatherKind.StormCloud, 3);
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (dimensions.TryResolveNeighbor(center, dir, out HexCoord n))
                {
                    grid.SetWeather(n, WeatherKind.RainCloud, 3);
                }
            }

            WeatherSimulation.AdvanceTurn(grid, terrain, WorldSeed.Default, nextTurnNumber: 4, allowSpawning: false);
            Assert.That(grid.CountTotalActive(), Is.EqualTo(7));

            // 100%-saturated 3x3 grid never crashes or overwrites surviving cells when all neighbors are occupied.
            var fullDims = new HexMapDimensions(3, 3, wrapsEastWest: false);
            var fullTerrain = new TerrainKind[fullDims.TotalTiles];
            Array.Fill(fullTerrain, TerrainKind.Grassland);
            var fullGrid = new WeatherGrid(fullDims);
            for (int r = 0; r < fullDims.Height; r++)
            {
                for (int c = 0; c < fullDims.Width; c++)
                {
                    fullGrid.SetWeather(HexCoord.FromOffset(c, r), WeatherKind.RainCloud, 3);
                }
            }

            WeatherSimulation.AdvanceTurn(fullGrid, fullTerrain, WorldSeed.Default, nextTurnNumber: 2, allowSpawning: false);
            Assert.That(fullGrid.CountTotalActive(), Is.GreaterThanOrEqualTo(1));
        }
    }

    [Test]
    public void PlanetTurnSessionAppliesWeatherYieldsSpaceEraBonusAndAdvancesWeatherOnEndTurn()
    {
        var dimensions = new HexMapDimensions(width: 16, height: 12, wrapsEastWest: true);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        terrain[(6 * dimensions.Width) + 5] = TerrainKind.Ocean; // W/SW water tile
        terrain[(5 * dimensions.Width) + 6] = TerrainKind.Hills; // adjacent hills

        HexCoord start = HexCoord.FromOffset(7, 5);
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        deposits[(5 * dimensions.Width) + 6] = new TileResourceDeposit(ResourceKind.Materials, 2);

        var stockpile = new ResourceStockpile(food: 20, materials: 40, energy: 20, credits: 100);
        var session = new PlanetTurnSession(
            dimensions,
            terrain,
            new BorderGrid(dimensions),
            start,
            SettlerUnit.DefaultMaxMovementPoints,
            deposits,
            stockpile,
            DefaultProgressionCatalog.CreateGraph(),
            WorldSeed.Default);

        HexCoord hillsTile = HexCoord.FromOffset(6, 5);
        HexCoord waterTile = HexCoord.FromOffset(5, 6);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.IsWeatherEnabled, Is.False);
            Assert.That(session.GetWeatherAt(start), Is.EqualTo(WeatherKind.Clear));

            // RainCloud gives +1 Food on passable land, NOT on Ocean.
            session.Weather.SetWeather(start, WeatherKind.RainCloud, 2);
            session.Weather.SetWeather(waterTile, WeatherKind.RainCloud, 2);
            Assert.That(session.GetWeatherCellAt(start), Is.EqualTo(new WeatherCell(start, WeatherKind.RainCloud, 2)));
            Assert.That(session.CalculateTileYield(start), Is.EqualTo(new ResourceYield(food: 2)));
            Assert.That(session.CalculateTileYield(waterTile), Is.EqualTo(ResourceYield.Zero));

            // StormCloud reduces Materials & Credits, and grants +1 Energy once Space Era is unlocked.
            session.Weather.SetWeather(hillsTile, WeatherKind.StormCloud, 3);
            Assert.That(session.HasSpaceEraUnlocked(), Is.False);
            Assert.That(session.CalculateTileYield(hillsTile), Is.EqualTo(new ResourceYield(materials: 2)));

            // Unlock PowerPlant in CityMap -> Space Era energy bonus activates!
            Assert.That(session.TrySettle(), Is.True);
            CityMap cityMap = session.GetOrCreateCityMap(start);
            Assert.That(cityMap.TryBuildLandmark(HexCoord.FromOffset(0, 0), CityLandmarkKind.PowerPlant, session.Stockpile), Is.True);
            Assert.That(session.HasSpaceEraUnlocked(), Is.True);
            Assert.That(session.CalculateTileYield(hillsTile), Is.EqualTo(new ResourceYield(materials: 2, energy: 1)));

            // Tornado malus reduces Food by 2 clamped >= 0.
            session.Weather.SetWeather(start, WeatherKind.Tornado, 2);
            Assert.That(session.CalculateTileYield(start), Is.EqualTo(ResourceYield.Zero));

            // EndTurn ticks manual weather even before EnableWeather, and EnableWeather seeds deterministic weather.
            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(2));

            session.EnableWeather(WorldSeed.Default);
            Assert.That(session.IsWeatherEnabled, Is.True);
            int activeTurn2 = session.Weather.CountTotalActive();
            Assert.That(activeTurn2, Is.GreaterThanOrEqualTo(1));

            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(3));
            Assert.That(session.Weather.CountTotalActive(), Is.GreaterThanOrEqualTo(1));

            // Progression Space-Era tech also satisfies HasSpaceEraUnlocked.
            var techSession = new PlanetTurnSession(
                dimensions,
                terrain,
                new BorderGrid(dimensions),
                start,
                initialStockpile: new ResourceStockpile(credits: 500));
            Assert.That(techSession.TrySettle(), Is.True);
            Assert.That(techSession.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.True);
            Assert.That(techSession.TryUnlockProgressionNode(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
            Assert.That(techSession.TryUnlockProgressionNode(DefaultProgressionCatalog.CartographyNodeId), Is.True);
            Assert.That(techSession.TryUnlockProgressionNode(DefaultProgressionCatalog.WritingNodeId), Is.True);
            Assert.That(techSession.TryUnlockProgressionNode(DefaultProgressionCatalog.AstronomyNodeId), Is.True);
            Assert.That(techSession.TryUnlockProgressionNode(DefaultProgressionCatalog.OrbitalMechanicsNodeId), Is.True);
            Assert.That(techSession.HasSpaceEraUnlocked(), Is.True);

            // MultiScaleCampaignSession enables weather automatically on homeworld and colonized bodies.
            var campaign = new MultiScaleCampaignSession(WorldSeed.Default, rivalCount: 0);
            Assert.That(campaign.HomePlanetSession.IsWeatherEnabled, Is.True);
            Assert.That(campaign.HomePlanetSession.Weather.CountTotalActive(), Is.GreaterThan(0));
            campaign.EndTurn();
            Assert.That(campaign.HomePlanetSession.Weather.CountTotalActive(), Is.GreaterThan(0));
        }
    }

    [Test]
    public void AirlessMoonsAndBarrenBodiesDisableWeatherAcrossSimulationAndRestore()
    {
        var dimensions = new HexMapDimensions(width: 16, height: 12, wrapsEastWest: true);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Desert);
        HexCoord start = HexCoord.FromOffset(4, 4);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(PlanetBodyKind.Moon.SupportsWeather(), Is.False);
            Assert.That(PlanetBodyKind.Barren.SupportsWeather(), Is.False);
            Assert.That(PlanetBodyKind.Terrestrial.SupportsWeather(), Is.True);
            Assert.That(PlanetBodyKind.DesertWorld.SupportsWeather(), Is.True);
            Assert.That(PlanetBodyKind.IceWorld.SupportsWeather(), Is.True);

            foreach (PlanetBodyKind airless in new[] { PlanetBodyKind.Moon, PlanetBodyKind.Barren })
            {
                var session = new PlanetTurnSession(
                    dimensions,
                    terrain,
                    new BorderGrid(dimensions),
                    start,
                    SettlerUnit.DefaultMaxMovementPoints,
                    resourceDeposits: new TileResourceDeposit?[dimensions.TotalTiles],
                    new ResourceStockpile(credits: 100),
                    DefaultProgressionCatalog.CreateGraph(),
                    WorldSeed.Default,
                    bodyKind: airless);

                session.EnableWeather(WorldSeed.Default);
                Assert.That(session.IsWeatherEnabled, Is.False);
                Assert.That(session.Weather.CountTotalActive(), Is.Zero);

                // Direct weather mutations must neither change tile yields nor survive EndTurn.
                ResourceYield baseYield = session.CalculateTileYield(start);
                session.Weather.SetWeather(start, WeatherKind.StormCloud, 3);
                Assert.That(session.CalculateTileYield(start), Is.EqualTo(baseYield));
                session.EndTurn();
                Assert.That(session.Weather.CountTotalActive(), Is.Zero);

                session.RestoreState(
                    turnNumber: 3,
                    stockpileBalances: session.Stockpile.ToYield(),
                    terrainOverrides: null,
                    settlements: Array.Empty<(HexCoord, SettlementStage)>(),
                    sites: Array.Empty<SpecializedSiteState>(),
                    units: session.Units,
                    unlockedProgressionNodeIds: Array.Empty<string>(),
                    improvements: Array.Empty<(HexCoord, TileImprovementKind)>(),
                    roadTiles: Array.Empty<HexCoord>(),
                    weatherCells: [new WeatherCell(start, WeatherKind.Tornado, 2)]);
                Assert.That(session.Weather.CountTotalActive(), Is.Zero);
            }

            // Selecting Luna in MultiScaleCampaignSession keeps weather disabled on the Moon.
            var campaign = new MultiScaleCampaignSession(
                WorldSeed.Default,
                planetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
                starSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
                galaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
                initialStockpile: new ResourceStockpile(food: 200, materials: 200, energy: 100, credits: 500, spaceMetals: 50, fusionFuel: 20),
                rivalCount: 0);
            Assert.That(campaign.TrySelectPlanet(campaign.HomeStarSystemSession.Map.MoonCoord), Is.True);
            Assert.That(campaign.ActivePlanetSession.BodyKind, Is.EqualTo(PlanetBodyKind.Moon));
            Assert.That(campaign.ActivePlanetSession.IsWeatherEnabled, Is.False);
            Assert.That(campaign.ActivePlanetSession.Weather.CountTotalActive(), Is.Zero);
            campaign.EndTurn();
            Assert.That(campaign.ActivePlanetSession.Weather.CountTotalActive(), Is.Zero);

            // Mars (DesertWorld) supports non-blizzard weather, never spawns/drifts/restores Blizzards.
            PlanetMap marsMap = PlanetMapGenerator.Generate(dimensions, PlanetKind.Mars, WorldSeed.Default, includeSampleBorder: false, bodyKind: PlanetBodyKind.DesertWorld);
            var marsSession = new PlanetTurnSession(
                dimensions,
                marsMap.ToTerrainArray(),
                marsMap.Borders,
                marsMap.StartingSettlerCoord,
                SettlerUnit.DefaultMaxMovementPoints,
                marsMap.ToResourceDepositArray(),
                new ResourceStockpile(credits: 100),
                DefaultProgressionCatalog.CreateGraph(),
                WorldSeed.Default,
                bodyKind: PlanetBodyKind.DesertWorld);
            marsSession.EnableWeather(WorldSeed.Default);
            Assert.That(marsSession.IsWeatherEnabled, Is.True);
            Assert.That(marsSession.Weather.CountActive(WeatherKind.Blizzard), Is.Zero);
            marsSession.RestoreState(
                turnNumber: 2,
                stockpileBalances: marsSession.Stockpile.ToYield(),
                terrainOverrides: null,
                settlements: Array.Empty<(HexCoord, SettlementStage)>(),
                sites: Array.Empty<SpecializedSiteState>(),
                units: marsSession.Units,
                unlockedProgressionNodeIds: Array.Empty<string>(),
                improvements: Array.Empty<(HexCoord, TileImprovementKind)>(),
                roadTiles: Array.Empty<HexCoord>(),
                weatherCells: [new WeatherCell(marsMap.StartingSettlerCoord, WeatherKind.Blizzard, 3)]);
            Assert.That(marsSession.Weather.CountActive(WeatherKind.Blizzard), Is.Zero);

            // Blizzards never drift into warm non-polar desert or polar grassland tiles; they stay on cold tile or dissipate if warm.
            var midDims = new HexMapDimensions(20, 14, wrapsEastWest: true);
            var desertTerrain = new TerrainKind[midDims.TotalTiles];
            Array.Fill(desertTerrain, TerrainKind.Desert);
            for (int c = 0; c < midDims.Width; c++)
            {
                desertTerrain[c] = TerrainKind.Grassland;
            }

            HexCoord midWarm = HexCoord.FromOffset(10, 7);
            desertTerrain[(7 * midDims.Width) + 10] = TerrainKind.Tundra;
            var blizzardTrapGrid = new WeatherGrid(midDims);
            blizzardTrapGrid.SetWeather(midWarm, WeatherKind.Blizzard, 3);
            WeatherSimulation.AdvanceTurn(blizzardTrapGrid, desertTerrain, WorldSeed.Default, 2, allowSpawning: false);
            Assert.That(blizzardTrapGrid.CountActive(WeatherKind.Blizzard), Is.EqualTo(1));
            Assert.That(blizzardTrapGrid.GetActiveCells()[0].Coord, Is.EqualTo(midWarm));

            HexCoord polarTundra = HexCoord.FromOffset(10, 1);
            desertTerrain[(1 * midDims.Width) + 10] = TerrainKind.Tundra;
            desertTerrain[(1 * midDims.Width) + 9] = TerrainKind.Grassland;
            desertTerrain[(1 * midDims.Width) + 11] = TerrainKind.Grassland;
            desertTerrain[(2 * midDims.Width) + 10] = TerrainKind.Grassland;
            blizzardTrapGrid.ClearAll();
            blizzardTrapGrid.SetWeather(polarTundra, WeatherKind.Blizzard, 3);
            WeatherSimulation.AdvanceTurn(blizzardTrapGrid, desertTerrain, WorldSeed.Default, 2, allowSpawning: false);
            Assert.That(blizzardTrapGrid.CountActive(WeatherKind.Blizzard), Is.EqualTo(1));
            Assert.That(blizzardTrapGrid.GetActiveCells()[0].Coord, Is.EqualTo(polarTundra));

            desertTerrain[(1 * midDims.Width) + 10] = TerrainKind.Desert;
            WeatherSimulation.AdvanceTurn(blizzardTrapGrid, desertTerrain, WorldSeed.Default, 2, allowSpawning: false);
            Assert.That(blizzardTrapGrid.CountActive(WeatherKind.Blizzard), Is.Zero);

            // Blizzards DO drift onto neighboring polar Snow/Tundra tiles.
            desertTerrain[(7 * midDims.Width) + 11] = TerrainKind.Snow;
            blizzardTrapGrid.SetWeather(midWarm, WeatherKind.Blizzard, 3);
            WeatherSimulation.AdvanceTurn(blizzardTrapGrid, desertTerrain, WorldSeed.Default, 2, allowSpawning: false);
            Assert.That(blizzardTrapGrid.CountActive(WeatherKind.Blizzard), Is.EqualTo(1));
            Assert.That(blizzardTrapGrid.GetActiveCells()[0].Coord, Is.EqualTo(HexCoord.FromOffset(11, 7)));

            Assert.That(WeatherSimulation.ComputeTargetCounts(1120, allowBlizzards: true), Is.EqualTo((1, 1, 1, 1)));
            Assert.That(PlanetBodyKind.Terrestrial.SupportsBlizzards(), Is.True);
            Assert.That(PlanetBodyKind.IceWorld.SupportsBlizzards(), Is.True);
            Assert.That(PlanetBodyKind.DesertWorld.SupportsBlizzards(), Is.False);
            Assert.That(PlanetBodyKind.Moon.SupportsBlizzards(), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => ((PlanetBodyKind)99).SupportsBlizzards());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((PlanetBodyKind)99).SupportsRivers(PlanetKind.EarthLike));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((PlanetBodyKind)99).SupportsLivingDeposits(PlanetKind.EarthLike));
        }
    }
}
