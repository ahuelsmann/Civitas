using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Economy;

[TestFixture]
internal sealed class PlanetAndSystemResourceTests
{
    [Test]
    public void PlanetMapPlacesDeterministicTerrainMatchedDepositsAndStartingAreaFood()
    {
        var dimensions = new HexMapDimensions(22, 14, wrapsEastWest: true);
        var seedA = new WorldSeed(1001UL);
        var seedB = new WorldSeed(2002UL);

        PlanetMap mapA1 = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedA);
        PlanetMap mapA2 = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedA);
        PlanetMap mapB = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedB);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mapA1.ResourceDeposits.Length, Is.EqualTo(dimensions.TotalTiles));
            Assert.That(mapA1.ToResourceDepositArray(), Is.EqualTo(mapA2.ToResourceDepositArray()));
            Assert.That(mapA1.ToResourceDepositArray(), Is.Not.EqualTo(mapB.ToResourceDepositArray()));

            Assert.That(mapA1.CountResourceDeposits(), Is.GreaterThan(0));
            Assert.That(mapA1.CountResourceDeposits(ResourceKind.Food), Is.GreaterThan(0));
            Assert.That(mapA1.CountResourceDeposits(ResourceKind.Materials), Is.GreaterThan(0));
            Assert.That(mapA1.CountResourceDeposits(ResourceKind.Energy), Is.GreaterThan(0));
            Assert.That(mapA1.CountResourceDeposits(ResourceKind.Credits), Is.GreaterThan(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => mapA1.CountResourceDeposits((ResourceKind)99));

            // Defensive copy must not mutate internal map deposits.
            TileResourceDeposit?[] copy = mapA1.ToResourceDepositArray();
            TileResourceDeposit? original0 = mapA1.GetResourceDeposit(0, 0);
            copy[0] = new TileResourceDeposit(ResourceKind.Exotics, 9, requiresSpaceport: true);
            Assert.That(mapA1.GetResourceDeposit(0, 0), Is.EqualTo(original0));
            Assert.That(mapA1.GetResourceDeposit(HexCoord.FromOffset(0, 0)), Is.EqualTo(original0));

            // Every placed deposit matches terrain, flavor, and border rules.
            for (int row = 0; row < dimensions.Height; row++)
            {
                for (int col = 0; col < dimensions.Width; col++)
                {
                    TileResourceDeposit? deposit = mapA1.GetResourceDeposit(col, row);
                    if (!deposit.HasValue)
                    {
                        continue;
                    }

                    Assert.That(mapA1.Borders.GetTile(col, row).IsBorderTile, Is.False);
                    if (deposit.Value.Kind.IsSpace())
                    {
                        Assert.That(deposit.Value.RequiresSpaceport, Is.True);
                    }
                    else
                    {
                        Assert.That(deposit.Value.RequiresSpaceport, Is.False);
                    }

                    TerrainKind terrain = mapA1.GetTerrain(col, row);
                    Assert.That(deposit.Value.Kind, Is.EqualTo(deposit.Value.Flavor.GetPrimaryResourceKind()));
                    switch (deposit.Value.Kind)
                    {
                        case ResourceKind.Food:
                            Assert.That(
                                terrain,
                                Is.AnyOf(
                                    TerrainKind.Grassland,
                                    TerrainKind.Plains,
                                    TerrainKind.Forest,
                                    TerrainKind.Jungle,
                                    TerrainKind.Marsh,
                                    TerrainKind.Oasis,
                                    TerrainKind.Tundra,
                                    TerrainKind.Snow,
                                    TerrainKind.Glacier,
                                    TerrainKind.Coast,
                                    TerrainKind.CoralReef,
                                    TerrainKind.Ocean));
                            if (deposit.Value.Flavor == ResourceDepositFlavor.Whales)
                            {
                                Assert.That(terrain, Is.EqualTo(TerrainKind.Ocean));
                                Assert.That(deposit.Value.SecondaryKind, Is.EqualTo(ResourceKind.Credits));
                                Assert.That(deposit.Value.SecondaryYieldPerTurn, Is.EqualTo(1));
                            }

                            break;
                        case ResourceKind.Materials:
                            Assert.That(
                                terrain,
                                Is.AnyOf(
                                    TerrainKind.Grassland,
                                    TerrainKind.Plains,
                                    TerrainKind.Forest,
                                    TerrainKind.Jungle,
                                    TerrainKind.Hills,
                                    TerrainKind.Mountain,
                                    TerrainKind.Tundra,
                                    TerrainKind.Snow,
                                    TerrainKind.Glacier));
                            break;
                        case ResourceKind.Energy:
                            Assert.That(
                                terrain,
                                Is.AnyOf(
                                    TerrainKind.Forest,
                                    TerrainKind.Marsh,
                                    TerrainKind.Desert,
                                    TerrainKind.DesertDunes,
                                    TerrainKind.Hills,
                                    TerrainKind.Mountain,
                                    TerrainKind.Tundra,
                                    TerrainKind.Snow,
                                    TerrainKind.Coast));
                            break;
                        case ResourceKind.Credits:
                            Assert.That(
                                terrain,
                                Is.AnyOf(
                                    TerrainKind.Grassland,
                                    TerrainKind.Plains,
                                    TerrainKind.Forest,
                                    TerrainKind.Jungle,
                                    TerrainKind.Marsh,
                                    TerrainKind.Desert,
                                    TerrainKind.DesertDunes,
                                    TerrainKind.Oasis,
                                    TerrainKind.Hills,
                                    TerrainKind.Mountain,
                                    TerrainKind.Tundra,
                                    TerrainKind.Snow,
                                    TerrainKind.CoralReef));
                            break;
                        default:
                            Assert.Fail($"Unexpected planetary deposit kind {deposit.Value.Kind}.");
                            break;
                    }
                }
            }

            // Large EarthLike planet includes diverse land & sea flavors (Whales, TunaSchools, Sharks, Bananas, Grapes, Iron, Coal, Oil, Gold, Uranium).
            PlanetMap largeMap = PlanetMapGenerator.Generate(new HexMapDimensions(64, 32, wrapsEastWest: true), PlanetKind.EarthLike, seedA);
            var presentFlavors = new HashSet<ResourceDepositFlavor>();
            foreach (TileResourceDeposit? dep in largeMap.ResourceDeposits)
            {
                if (dep.HasValue)
                {
                    presentFlavors.Add(dep.Value.Flavor);
                }
            }

            ResourceDepositFlavor[] expectedFlavors =
            [
                ResourceDepositFlavor.Wheat,
                ResourceDepositFlavor.Cattle,
                ResourceDepositFlavor.Bananas,
                ResourceDepositFlavor.Dates,
                ResourceDepositFlavor.Fish,
                ResourceDepositFlavor.TunaSchools,
                ResourceDepositFlavor.Whales,
                ResourceDepositFlavor.Sharks,
                ResourceDepositFlavor.Grapes,
                ResourceDepositFlavor.Gold,
                ResourceDepositFlavor.Gems,
                ResourceDepositFlavor.Spices,
                ResourceDepositFlavor.Pearls,
                ResourceDepositFlavor.AncientRuins,
                ResourceDepositFlavor.Stone,
                ResourceDepositFlavor.Iron,
                ResourceDepositFlavor.Hardwood,
                ResourceDepositFlavor.Coal,
                ResourceDepositFlavor.Oil,
                ResourceDepositFlavor.Uranium,
            ];
            foreach (ResourceDepositFlavor expected in expectedFlavors)
            {
                Assert.That(presentFlavors, Does.Contain(expected), $"Expected flavor {expected} on 64x32 EarthLike map.");
            }

            // Starting area (Settler tile or radius-1 neighbor) always guarantees >= 1 deposit across seeds.
            for (ulong offset = 0; offset < 10; offset++)
            {
                PlanetMap candidate = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedA.Derive(offset + 10UL));
                bool hasNearDeposit = candidate.GetResourceDeposit(candidate.StartingSettlerCoord).HasValue;
                if (!hasNearDeposit)
                {
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (dimensions.TryResolveNeighbor(candidate.StartingSettlerCoord, dir, out HexCoord neighbor) &&
                            candidate.GetResourceDeposit(neighbor).HasValue)
                        {
                            hasNearDeposit = true;
                            break;
                        }
                    }
                }

                Assert.That(hasNearDeposit, Is.True, $"Missing starting-area deposit for offset {offset}.");
            }

            // Tiny 2x2 map also triggers starting-area guarantee cleanly.
            var tiny = new HexMapDimensions(2, 2, wrapsEastWest: true);
            PlanetMap tinyMap = PlanetMapGenerator.Generate(tiny, PlanetKind.IceWorld, new WorldSeed(1UL));
            Assert.That(tinyMap.CountResourceDeposits(), Is.GreaterThanOrEqualTo(1));

            // AridMars preserves Dates/Spices oases, while Mars uses IronOxide/IceCraters/Quartz tables.
            PlanetMap aridMars = PlanetMapGenerator.Generate(new HexMapDimensions(48, 28, wrapsEastWest: true), PlanetKind.AridMars, seedA, bodyKind: PlanetBodyKind.DesertWorld);
            PlanetMap mars = PlanetMapGenerator.Generate(new HexMapDimensions(48, 28, wrapsEastWest: true), PlanetKind.Mars, seedA, bodyKind: PlanetBodyKind.DesertWorld);
            Assert.That(aridMars.ResourceDeposits.ToArray().Any(d => d is { Flavor: ResourceDepositFlavor.Dates or ResourceDepositFlavor.Spices }), Is.True);
            Assert.That(mars.ResourceDeposits.ToArray().Any(d => d is { Flavor: ResourceDepositFlavor.IronOxide }), Is.True);
            Assert.That(mars.ResourceDeposits.ToArray().Any(d => d is { Flavor: ResourceDepositFlavor.IceCraters or ResourceDepositFlavor.WaterIce }), Is.True);
        }
    }

    [Test]
    public void StarSystemMapPlacesSpaceDepositsOnMoonAsteroidsPlanetsNebulaeAndJumpGates()
    {
        var dimensions = new HexMapDimensions(15, 11, wrapsEastWest: false);
        WorldSeed seed = new(12345UL);

        StarSystemMap sys1 = StarSystemGenerator.Generate(dimensions, seed);
        StarSystemMap sys2 = StarSystemGenerator.Generate(dimensions, seed);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sys1.ResourceDeposits.Length, Is.EqualTo(dimensions.TotalTiles));
            Assert.That(sys1.ToResourceDepositArray(), Is.EqualTo(sys2.ToResourceDepositArray()));

            Assert.That(sys1.CountResourceDeposits(ResourceKind.FusionFuel), Is.EqualTo(1));
            Assert.That(sys1.CountResourceDeposits(ResourceKind.SpaceMetals), Is.GreaterThan(0));
            Assert.That(sys1.CountResourceDeposits(ResourceKind.Exotics), Is.GreaterThan(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => sys1.CountResourceDeposits((ResourceKind)99));

            TileResourceDeposit? moonDeposit = sys1.GetResourceDeposit(sys1.MoonCoord);
            Assert.That(moonDeposit, Is.Not.Null);
            Assert.That(moonDeposit!.Value.Kind, Is.EqualTo(ResourceKind.FusionFuel));
            Assert.That(moonDeposit.Value.YieldPerTurn, Is.EqualTo(2));
            Assert.That(moonDeposit.Value.RequiresSpaceport, Is.True);

            (int mCol, int mRow) = sys1.MoonCoord.ToOffset();
            Assert.That(sys1.GetResourceDeposit(mCol, mRow), Is.EqualTo(moonDeposit));
            Assert.That(sys1.GetResourceDeposit(sys1.SunCoord), Is.Null);
            Assert.That(sys1.GetResourceDeposit(sys1.EarthCoord), Is.Null);

            for (int row = 0; row < dimensions.Height; row++)
            {
                for (int col = 0; col < dimensions.Width; col++)
                {
                    SpaceObjectKind obj = sys1.GetObject(col, row);
                    TileResourceDeposit? deposit = sys1.GetResourceDeposit(col, row);
                    switch (obj)
                    {
                        case SpaceObjectKind.Moon:
                            Assert.That(deposit, Is.EqualTo(new TileResourceDeposit(ResourceKind.FusionFuel, 2, requiresSpaceport: true)));
                            break;
                        case SpaceObjectKind.AsteroidBelt:
                            Assert.That(deposit, Is.EqualTo(new TileResourceDeposit(ResourceKind.SpaceMetals, 3, requiresSpaceport: true)));
                            break;
                        case SpaceObjectKind.Planet:
                            Assert.That(deposit, Is.EqualTo(new TileResourceDeposit(ResourceKind.SpaceMetals, 2, requiresSpaceport: true)));
                            break;
                        case SpaceObjectKind.Nebula:
                            Assert.That(deposit, Is.EqualTo(new TileResourceDeposit(ResourceKind.Exotics, 2, requiresSpaceport: true)));
                            break;
                        case SpaceObjectKind.JumpGate:
                            Assert.That(deposit, Is.EqualTo(new TileResourceDeposit(ResourceKind.Exotics, 3, requiresSpaceport: true)));
                            break;
                        default:
                            Assert.That(deposit, Is.Null);
                            break;
                    }
                }
            }
        }
    }

    [Test]
    public void PlanetTurnSessionCalculatesSettlementDepositAndCrossingYieldsAndAccumulatesOnEndTurn()
    {
        var dimensions = new HexMapDimensions(10, 8, wrapsEastWest: true);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Ocean);

        // Center (5, 4) Grassland + 6 neighbors covering all terrain kinds.
        // For even row 4 in odd-r:
        // E=(6,4), W=(4,4), NE=(5,3), NW=(4,3), SE=(5,5), SW=(4,5)
        HexCoord site = HexCoord.FromOffset(5, 4);
        terrain[(4 * dimensions.Width) + 5] = TerrainKind.Grassland; // center (+1 Food)
        terrain[(4 * dimensions.Width) + 6] = TerrainKind.Forest;    // E (+1 Materials)
        terrain[(4 * dimensions.Width) + 4] = TerrainKind.Hills;     // W (+1 Materials)
        terrain[(3 * dimensions.Width) + 5] = TerrainKind.Coast;     // NE (+1 Food)
        terrain[(3 * dimensions.Width) + 4] = TerrainKind.Mountain;  // NW (+0)
        terrain[(5 * dimensions.Width) + 5] = TerrainKind.Ocean;     // SE (+0)
        terrain[(5 * dimensions.Width) + 4] = TerrainKind.Grassland; // SW (+1 Food)

        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        deposits[(4 * dimensions.Width) + 5] = new TileResourceDeposit(ResourceKind.Food, 2);
        deposits[(4 * dimensions.Width) + 6] = new TileResourceDeposit(ResourceKind.Materials, 3);
        deposits[(4 * dimensions.Width) + 4] = new TileResourceDeposit(ResourceKind.Energy, 2);
        deposits[(5 * dimensions.Width) + 4] = new TileResourceDeposit(ResourceKind.Exotics, 4, requiresSpaceport: true);
        deposits[(3 * dimensions.Width) + 4] = new TileResourceDeposit(ResourceKind.SpaceMetals, 2);

        var borderGrid = new BorderGrid(dimensions);
        borderGrid.SetTile(1, 1, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));    // +3 Credits
        borderGrid.SetTile(2, 1, TileBorderState.ForCrossing(BorderCrossingRegime.Open));       // +1 Credit
        borderGrid.SetTile(3, 1, TileBorderState.ForCrossing(BorderCrossingRegime.Restricted)); // +0
        borderGrid.SetTile(4, 1, TileBorderState.ForCrossing(BorderCrossingRegime.Closed));     // +0
        borderGrid.SetTile(0, 1, TileBorderState.ForStructure(BorderTileKind.Wall));          // +0

        var initial = new ResourceStockpile(food: 10, credits: 5);
        var session = new PlanetTurnSession(
            dimensions,
            terrain,
            borderGrid,
            site,
            resourceDeposits: deposits,
            initialStockpile: initial);

        // Mutating caller inputs must not affect session state.
        initial.Add(ResourceKind.Food, 50);
        deposits[(4 * dimensions.Width) + 5] = null;

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => new PlanetTurnSession(
                dimensions,
                terrain,
                borderGrid,
                site,
                resourceDeposits: [null]));

            var invalidDefaultDeposits = new TileResourceDeposit?[dimensions.TotalTiles];
            invalidDefaultDeposits[0] = default(TileResourceDeposit);
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanetTurnSession(
                dimensions,
                terrain,
                borderGrid,
                site,
                resourceDeposits: invalidDefaultDeposits));

            Assert.That(session.Stockpile.Get(ResourceKind.Food), Is.EqualTo(10));
            Assert.That(session.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(5));
            Assert.That(session.GetResourceDeposit(5, 4), Is.EqualTo(new TileResourceDeposit(ResourceKind.Food, 2)));
            Assert.That(session.GetResourceDeposit(site), Is.EqualTo(new TileResourceDeposit(ResourceKind.Food, 2)));
            Assert.That(session.HasSpaceport, Is.False);

            // Before settling: only crossing tariffs (+4 Credits).
            Assert.That(session.CalculateBorderTariffYield(), Is.EqualTo(new ResourceYield(credits: 4)));
            Assert.That(session.CalculateTurnYield(), Is.EqualTo(new ResourceYield(credits: 4)));
            Assert.That(session.CalculateSettlementYield(site), Is.EqualTo(ResourceYield.Zero));
            Assert.That(session.CalculateSettlementYield(HexCoord.FromOffset(0, -1)), Is.EqualTo(ResourceYield.Zero));

            // Worked tile yields:
            // center: Grassland (+1F) + deposit (+2F) = 3F
            // E: Forest (+1M) + deposit (+3M) = 4M
            // W: Hills (+1M) + deposit (+2E) = 1M, 2E
            // NE: Coast (+1F) = 1F
            // NW: Mountain = 0
            // SE: Ocean = 0
            // SW: Grassland (+1F) (+ Exotics ignored without spaceport) = 1F
            // Total worked tiles = 5F, 5M, 2E, 0C
            Assert.That(session.CalculateTileYield(site), Is.EqualTo(new ResourceYield(food: 3)));
            Assert.That(session.CalculateTileYield(HexCoord.FromOffset(4, 5)), Is.EqualTo(new ResourceYield(food: 1)));
            Assert.That(session.CalculateTileYield(HexCoord.FromOffset(4, 3)), Is.EqualTo(ResourceYield.Zero));

            // Settle -> PioneerCamp (base +2F, +1M, +1C) + worked tiles (5F, 5M, 2E) = 7F, 6M, 2E, 1C (+4C tariffs = 5C).
            Assert.That(session.TrySettle(), Is.True);
            ResourceYield expectedCampSite = new(food: 7, materials: 6, energy: 2, credits: 1);
            ResourceYield expectedCampTotal = new(food: 7, materials: 6, energy: 2, credits: 5);
            Assert.That(session.CalculateSettlementYield(site), Is.EqualTo(expectedCampSite));
            Assert.That(session.CalculateTurnYield(), Is.EqualTo(expectedCampTotal));

            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(2));
            Assert.That(session.Stockpile.ToYield(), Is.EqualTo(new ResourceYield(food: 17, materials: 6, energy: 2, credits: 10)));

            // Upgrade -> City (base +4F, +2M, +2E, +4C) + worked tiles (5F, 5M, 2E) = 9F, 7M, 4E, 4C (+4C tariffs = 8C).
            Assert.That(session.TryUpgradeCampToCity(site), Is.True);
            ResourceYield expectedCityTotal = new(food: 9, materials: 7, energy: 4, credits: 8);
            Assert.That(session.CalculateTurnYield(), Is.EqualTo(expectedCityTotal));

            // Enabling Spaceport unlocks Exotics and SpaceMetals deposits (+4 Exotics, +2 SpaceMetals).
            session.HasSpaceport = true;
            Assert.That(session.CalculateTileYield(HexCoord.FromOffset(4, 5)), Is.EqualTo(new ResourceYield(food: 1, exotics: 4)));
            Assert.That(session.CalculateTileYield(HexCoord.FromOffset(4, 3)), Is.EqualTo(new ResourceYield(spaceMetals: 2)));
            Assert.That(session.CalculateTurnYield(), Is.EqualTo(new ResourceYield(food: 9, materials: 7, energy: 4, credits: 8, spaceMetals: 2, exotics: 4)));

            session.EndTurn();
            Assert.That(session.TurnNumber, Is.EqualTo(3));
            Assert.That(session.Stockpile.ToYield(), Is.EqualTo(new ResourceYield(food: 26, materials: 13, energy: 6, credits: 18, spaceMetals: 2, exotics: 4)));

            Assert.That(PlanetTurnSession.CalculateSettlementBaseYield(SettlementStage.None), Is.EqualTo(ResourceYield.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlanetTurnSession.CalculateSettlementBaseYield((SettlementStage)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlanetTurnSession.GetTerrainBaseYield((TerrainKind)99));
        }
    }

    [Test]
    public void OverlappingSettlementsDeduplicateWorkedTileYields()
    {
        var dimensions = new HexMapDimensions(6, 4, wrapsEastWest: false);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);

        var session = new PlanetTurnSession(dimensions, terrain, new BorderGrid(dimensions), HexCoord.FromOffset(1, 1));
        Assert.That(session.TrySettle(), Is.True);

        ResourceYield oneCampYield = session.CalculateTurnYield();
        // Verify narrow 2-tile map wraps neighbor deduplication cleanly.
        var narrowDims = new HexMapDimensions(2, 2, wrapsEastWest: true);
        var narrowTerrain = new TerrainKind[narrowDims.TotalTiles];
        Array.Fill(narrowTerrain, TerrainKind.Grassland);
        var narrowSession = new PlanetTurnSession(narrowDims, narrowTerrain, new BorderGrid(narrowDims), HexCoord.FromOffset(0, 0));
        Assert.That(narrowSession.TrySettle(), Is.True);

        // 2x2 map has only 4 unique tiles even though a hex has 6 neighbor directions.
        // PioneerCamp base (2F, 1M, 1C) + 4 Grassland tiles (4F) = 6F, 1M, 1C.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(oneCampYield.Food, Is.EqualTo(2 + 7));
            Assert.That(narrowSession.CalculateTurnYield(), Is.EqualTo(new ResourceYield(food: 6, materials: 1, credits: 1)));
        }
    }

    [Test]
    public void VolcanoGrantsFertileAshBonusToAdjacentPassableTilesAndAllTerrainYieldsAreDefined()
    {
        var dimensions = new HexMapDimensions(6, 6, wrapsEastWest: false);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);

        // Place Volcano at (2, 2); adjacent tiles include passable Plains (3, 2) and impassable Coast (1, 2).
        HexCoord volcanoCoord = HexCoord.FromOffset(2, 2);
        HexCoord plainsNearVolcano = HexCoord.FromOffset(3, 2);
        HexCoord coastNearVolcano = HexCoord.FromOffset(1, 2);
        HexCoord farGrassland = HexCoord.FromOffset(5, 5);

        terrain[(2 * dimensions.Width) + 2] = TerrainKind.Volcano;
        terrain[(2 * dimensions.Width) + 3] = TerrainKind.Plains;
        terrain[(2 * dimensions.Width) + 1] = TerrainKind.Coast;

        var session = new PlanetTurnSession(dimensions, terrain, new BorderGrid(dimensions), farGrassland);

        using (Assert.EnterMultipleScope())
        {
            // All 17 TerrainKind values produce valid base yields.
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Grassland), Is.EqualTo(new ResourceYield(food: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Plains), Is.EqualTo(new ResourceYield(food: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Forest), Is.EqualTo(new ResourceYield(materials: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Hills), Is.EqualTo(new ResourceYield(materials: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Coast), Is.EqualTo(new ResourceYield(food: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Marsh), Is.EqualTo(new ResourceYield(food: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Jungle), Is.EqualTo(new ResourceYield(food: 1, materials: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Oasis), Is.EqualTo(new ResourceYield(food: 2, credits: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.CoralReef), Is.EqualTo(new ResourceYield(food: 1, credits: 1)));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Ocean), Is.EqualTo(ResourceYield.Zero));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Mountain), Is.EqualTo(ResourceYield.Zero));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Desert), Is.EqualTo(ResourceYield.Zero));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.DesertDunes), Is.EqualTo(ResourceYield.Zero));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Tundra), Is.EqualTo(ResourceYield.Zero));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Snow), Is.EqualTo(ResourceYield.Zero));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Glacier), Is.EqualTo(ResourceYield.Zero));
            Assert.That(PlanetTurnSession.GetTerrainBaseYield(TerrainKind.Volcano), Is.EqualTo(ResourceYield.Zero));

            // Volcano itself yields 0; adjacent passable Plains gains +1 Food ash bonus; Coast does not gain land ash bonus.
            Assert.That(session.CalculateTileYield(volcanoCoord), Is.EqualTo(ResourceYield.Zero));
            Assert.That(session.CalculateTileYield(plainsNearVolcano), Is.EqualTo(new ResourceYield(food: 2)));
            Assert.That(session.CalculateTileYield(coastNearVolcano), Is.EqualTo(new ResourceYield(food: 1)));
            Assert.That(session.CalculateTileYield(farGrassland), Is.EqualTo(new ResourceYield(food: 1)));
        }
    }
}
