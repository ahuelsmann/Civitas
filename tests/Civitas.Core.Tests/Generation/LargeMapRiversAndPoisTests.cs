using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;
using UniverseModel = Civitas.Core.Universe.Universe;

namespace Civitas.Core.Tests.Generation;

[TestFixture]
internal sealed class LargeMapRiversAndPoisTests
{
    [Test]
    public void Large96x48EarthLikeGeneratesMultipleContinentsBiomesPolesJunglesRiversAndPoisDeterministically()
    {
        var dimensions = new HexMapDimensions(width: 96, height: 48, wrapsEastWest: true);
        PlanetMap mapA = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, WorldSeed.Default);
        PlanetMap mapB = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, WorldSeed.Default);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mapA.Dimensions, Is.EqualTo(dimensions));
            Assert.That(mapA.ToTerrainArray(), Is.EqualTo(mapB.ToTerrainArray()));
            Assert.That(mapA.ToRiverArray(), Is.EqualTo(mapB.ToRiverArray()));
            Assert.That(mapA.RiverPaths.Count, Is.GreaterThanOrEqualTo(5));
            Assert.That(mapA.RiverTiles.Length, Is.EqualTo(dimensions.TotalTiles));
            int majorContinents = CountLargeContinents(dimensions, mapA, minTileCount: 30);
            Assert.That(majorContinents, Is.InRange(4, 6));

            // Defensive copy of ToRiverArray must not mutate PlanetMap.
            bool[] riverCopy = mapA.ToRiverArray();
            bool orig0 = mapA.HasRiver(0, 0);
            riverCopy[0] = !orig0;
            Assert.That(mapA.HasRiver(0, 0), Is.EqualTo(orig0));
            Assert.Throws<ArgumentException>(() => _ = new PlanetMap(
                dimensions,
                PlanetKind.EarthLike,
                WorldSeed.Default,
                mapA.ToTerrainArray(),
                mapA.ToTerrainVariantArray(),
                mapA.Borders,
                mapA.ToResourceDepositArray(),
                mapA.StartingSettlerCoord,
                mapA.SampleCrossingCoord,
                riverTiles: [true]));

            bool hasNorthSnowOrTundra = false;
            bool hasSouthSnowOrTundra = false;
            bool hasEquatorialJungle = false;
            bool hasDesertOrDunes = false;
            bool hasPlains = false;
            int poiCount = 0;

            for (int row = 0; row < dimensions.Height; row++)
            {
                for (int col = 0; col < dimensions.Width; col++)
                {
                    TerrainKind terrain = mapA.GetTerrain(col, row);
                    if (row < dimensions.Height / 4 && terrain is TerrainKind.Snow or TerrainKind.Glacier or TerrainKind.Tundra)
                    {
                        hasNorthSnowOrTundra = true;
                    }

                    if (row >= (dimensions.Height * 3) / 4 && terrain is TerrainKind.Snow or TerrainKind.Glacier or TerrainKind.Tundra)
                    {
                        hasSouthSnowOrTundra = true;
                    }

                    if (Math.Abs(row - (dimensions.Height / 2)) <= 10 && terrain == TerrainKind.Jungle)
                    {
                        hasEquatorialJungle = true;
                    }

                    if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes)
                    {
                        hasDesertOrDunes = true;
                    }

                    if (terrain == TerrainKind.Plains)
                    {
                        hasPlains = true;
                    }

                    if (mapA.GetResourceDeposit(col, row) is { } dep &&
                        dep.Flavor is ResourceDepositFlavor.AncientRuins or ResourceDepositFlavor.AncientTreasure)
                    {
                        poiCount++;
                        Assert.That(terrain.IsPassableByLandUnit(), Is.True);
                        Assert.That(mapA.Borders.GetTile(col, row).IsBorderTile, Is.False);
                        Assert.That(
                            HexCoord.FromOffset(col, row).DistanceTo(mapA.StartingSettlerCoord),
                            Is.GreaterThanOrEqualTo(3));
                    }
                }
            }

            Assert.That(hasNorthSnowOrTundra, Is.True);
            Assert.That(hasSouthSnowOrTundra, Is.True);
            Assert.That(hasEquatorialJungle, Is.True);
            Assert.That(hasDesertOrDunes, Is.True);
            Assert.That(hasPlains, Is.True);
            Assert.That(poiCount, Is.GreaterThanOrEqualTo(3));

            bool[] oceanConnectedA = BuildOceanConnectedMask(dimensions, mapA);

            // Every river path flows cleanly over non-water land into ocean-connected water.
            foreach (RiverPath river in mapA.RiverPaths)
            {
                Assert.That(river.LandTiles.Count, Is.GreaterThanOrEqualTo(1));
                foreach (HexCoord tile in river.LandTiles)
                {
                    Assert.That(mapA.GetTerrain(tile).IsWaterTerrain(), Is.False);
                    Assert.That(mapA.HasRiver(tile), Is.True);
                }

                HexCoord lastLand = river.LandTiles[^1];
                Assert.That(mapA.GetTerrain(river.MouthWaterCoord).IsWaterTerrain(), Is.True);
                Assert.That(oceanConnectedA[dimensions.ResolveAxialIndex(river.MouthWaterCoord, out _)], Is.True);
                bool mouthAdjacent = false;
                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (dimensions.TryResolveNeighbor(lastLand, dir, out HexCoord n) && n == river.MouthWaterCoord)
                    {
                        mouthAdjacent = true;
                        break;
                    }
                }

                Assert.That(mouthAdjacent, Is.True);
            }

            // Moon, Mars, Barren, AridMars, and tiny worlds must never spawn rivers or living deposits on Barren.
            var compactBodyDims = new HexMapDimensions(28, 18, wrapsEastWest: true);
            PlanetMap moonMap = PlanetMapGenerator.Generate(
                compactBodyDims,
                PlanetKind.AridMars,
                WorldSeed.Default,
                bodyKind: PlanetBodyKind.Moon);
            PlanetMap marsMap = PlanetMapGenerator.Generate(
                compactBodyDims,
                PlanetKind.Mars,
                WorldSeed.Default,
                bodyKind: PlanetBodyKind.DesertWorld);
            PlanetMap aridMarsMap = PlanetMapGenerator.Generate(
                compactBodyDims,
                PlanetKind.AridMars,
                WorldSeed.Default,
                bodyKind: PlanetBodyKind.DesertWorld);
            PlanetMap barrenMap = PlanetMapGenerator.Generate(
                compactBodyDims,
                PlanetKind.VolcanicToxic,
                WorldSeed.Default,
                bodyKind: PlanetBodyKind.Barren);
            PlanetMap tinyMap = PlanetMapGenerator.Generate(
                new HexMapDimensions(10, 8, wrapsEastWest: true),
                PlanetKind.EarthLike,
                WorldSeed.Default);

            Assert.That(moonMap.RiverPaths, Is.Empty);
            Assert.That(marsMap.RiverPaths, Is.Empty);
            Assert.That(aridMarsMap.RiverPaths, Is.Empty);
            Assert.That(barrenMap.RiverPaths, Is.Empty);
            Assert.That(tinyMap.RiverPaths, Is.Empty);

            ResourceDepositFlavor[] livingFlavors =
            [
                ResourceDepositFlavor.Wheat,
                ResourceDepositFlavor.Cattle,
                ResourceDepositFlavor.Horses,
                ResourceDepositFlavor.Deer,
                ResourceDepositFlavor.Bananas,
                ResourceDepositFlavor.Dates,
                ResourceDepositFlavor.Grapes,
                ResourceDepositFlavor.Spices,
                ResourceDepositFlavor.Cacao,
                ResourceDepositFlavor.Fish,
                ResourceDepositFlavor.TunaSchools,
                ResourceDepositFlavor.Whales,
                ResourceDepositFlavor.Sharks,
                ResourceDepositFlavor.Pearls,
                ResourceDepositFlavor.Crabs,
            ];
            foreach (TileResourceDeposit? dep in barrenMap.ResourceDeposits)
            {
                if (dep.HasValue)
                {
                    Assert.That(livingFlavors, Does.Not.Contain(dep.Value.Flavor));
                }
            }
        }
    }

    [Test]
    public void MultiSeed96x48CampaignSweepReliablyProducesFourToSixLargeContinentsAndOceanMouthRivers()
    {
        var dimensions = new HexMapDimensions(width: 96, height: 48, wrapsEastWest: true);
        ulong[] seeds = [WorldSeed.Default.Value, 2026120938UL, 9UL, 11UL, 14UL];

        using (Assert.EnterMultipleScope())
        {
            foreach (ulong seedVal in seeds)
            {
                PlanetMap map = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, new WorldSeed(seedVal));
                int majorContinents = CountLargeContinents(dimensions, map, minTileCount: 30);
                Assert.That(majorContinents, Is.InRange(4, 6), $"Expected 4-6 large continents for seed {seedVal}, got {majorContinents}.");
                Assert.That(map.RiverPaths.Count, Is.GreaterThanOrEqualTo(4), $"Expected rivers for seed {seedVal}.");
                bool[] oceanConnected = BuildOceanConnectedMask(dimensions, map);
                foreach (RiverPath river in map.RiverPaths)
                {
                    Assert.That(oceanConnected[dimensions.ResolveAxialIndex(river.MouthWaterCoord, out _)], Is.True);
                }
            }
        }
    }

    [Test]
    public void RiverSettlementFreshWaterBonusMoonSpaceportGateAndStarSystemQuadrantValidation()
    {
        // Settlement adjacent to river across wrapped E-W seam receives +1 Food fresh-water bonus.
        var dims = new HexMapDimensions(14, 10, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        var riverTiles = new bool[dims.TotalTiles];
        HexCoord eastEdgeRiver = HexCoord.FromOffset(13, 4);
        HexCoord westEdgeSite = HexCoord.FromOffset(0, 4);
        riverTiles[dims.ResolveAxialIndex(eastEdgeRiver, out _)] = true;

        var riverSettledSession = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            westEdgeSite,
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            worldSeed: WorldSeed.Default,
            riverTiles: riverTiles);

        var drySettledSession = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            westEdgeSite);

        // Moon Helium-3 Mine must NOT bypass HasSpaceport gate.
        var moonDeposits = new TileResourceDeposit?[dims.TotalTiles];
        HexCoord hillHelium = HexCoord.FromOffset(4, 4);
        terrain[dims.ResolveAxialIndex(hillHelium, out _)] = TerrainKind.Hills;
        moonDeposits[dims.ResolveAxialIndex(hillHelium, out _)] =
            new TileResourceDeposit(ResourceKind.FusionFuel, 2, requiresSpaceport: true, flavor: ResourceDepositFlavor.Helium3Craters);
        var moonSession = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            HexCoord.FromOffset(3, 4),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: moonDeposits,
            initialStockpile: new ResourceStockpile(materials: 20, credits: 20),
            progressionGraph: null,
            worldSeed: WorldSeed.Default,
            bodyKind: PlanetBodyKind.Moon);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(riverSettledSession.HasFreshWaterAccess(westEdgeSite), Is.True);
            Assert.That(drySettledSession.HasFreshWaterAccess(westEdgeSite), Is.False);
            Assert.That(riverSettledSession.TrySettle(), Is.True);
            Assert.That(drySettledSession.TrySettle(), Is.True);

            // Fresh-water access grants +1 Food on the settlement tile itself on top of adjacent river tile bonus.
            Assert.That(riverSettledSession.CalculateTileYield(westEdgeSite).Food, Is.EqualTo(drySettledSession.CalculateTileYield(westEdgeSite).Food + 1));

            // Rival settlements also receive +1 Food from river and adjacent freshwater access (order-independent across overlapping camps).
            var rivalRiver = new Civitas.Core.AI.RivalNationState(
                "rival-river",
                "Riveria",
                "#33AA88",
                Civitas.Core.AI.AiStrategyProfile.Mercantile,
                dims,
                westEdgeSite);
            Assert.That(rivalRiver.TryFoundCamp(dims), Is.True);
            ResourceYield rivalWithRiver = rivalRiver.CalculatePerTurnYield(dims, terrain, riverTiles: riverTiles);
            ResourceYield rivalDry = rivalRiver.CalculatePerTurnYield(dims, terrain);
            Assert.That(rivalWithRiver.Food, Is.EqualTo(rivalDry.Food + 2));

            // Overlapping rival camp on (0,1) before (1,1) must STILL preserve freshwater +1 Food on (1,1).
            var combinedDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
            var combinedTerrain = new TerrainKind[combinedDims.TotalTiles];
            Array.Fill(combinedTerrain, TerrainKind.Grassland);
            var combinedRivers = new bool[combinedDims.TotalTiles];
            combinedRivers[(1 * combinedDims.Width) + 2] = true; // river at (2,1)
            var overlappingRival = new Civitas.Core.AI.RivalNationState(
                "rival-overlap",
                "Overlapia",
                "#33AA88",
                Civitas.Core.AI.AiStrategyProfile.Mercantile,
                combinedDims,
                HexCoord.FromOffset(0, 1));
            Assert.That(overlappingRival.TryFoundCamp(combinedDims), Is.True);
            overlappingRival.SpawnSettler(combinedDims, HexCoord.FromOffset(1, 1));
            Assert.That(overlappingRival.TryFoundCamp(combinedDims), Is.True);
            ResourceYield overlapWithRiver = overlappingRival.CalculatePerTurnYield(combinedDims, combinedTerrain, riverTiles: combinedRivers);
            ResourceYield overlapDry = overlappingRival.CalculatePerTurnYield(combinedDims, combinedTerrain);
            // Worked tiles include river (2,1) (+1 Food) AND settlement (1,1) adjacent freshwater (+1 Food) even though (0,1) visited (1,1) first.
            Assert.That(overlapWithRiver.Food, Is.EqualTo(overlapDry.Food + 2));

            // LegacyV1 2x2 Mars starting deposit fallback keeps origin/main Iron instead of V2 IronOxide.
            PlanetMap legacyMarsTiny = PlanetMapGenerator.Generate(
                new HexMapDimensions(2, 2, wrapsEastWest: true),
                PlanetKind.Mars,
                new WorldSeed(21UL),
                includeSampleBorder: false,
                bodyKind: PlanetBodyKind.DesertWorld,
                generationVersion: WorldGenerationVersion.LegacyV1);
            Assert.That(legacyMarsTiny.ResourceDeposits.ToArray().Any(d => d is { Flavor: ResourceDepositFlavor.IronOxide }), Is.False);

            // LegacyV1 lazy planets (including Luna & outer systems) and star counts match origin/main parity.
            var legacyCampaign = new MultiScaleCampaignSession(
                new WorldSeed(2026120938UL),
                planetDimensions: new HexMapDimensions(40, 28, wrapsEastWest: true),
                starSystemDimensions: new HexMapDimensions(24, 24, wrapsEastWest: false),
                galaxyDimensions: new HexMapDimensions(32, 24, wrapsEastWest: false),
                generationVersion: WorldGenerationVersion.LegacyV1);
            Planet legacyLuna = legacyCampaign.Universe.HomeStarSystem.Planets[^1];
            Assert.That(legacyLuna.GenerationVersion, Is.EqualTo(WorldGenerationVersion.LegacyV1));
            Assert.That(legacyLuna.Map.UnderlyingMap.ResourceDeposits.ToArray().Count(d => d is { Flavor: ResourceDepositFlavor.Helium3Craters }), Is.Zero);
            var sysDims = new HexMapDimensions(24, 24, wrapsEastWest: false);
            WorldSeed? roll6Seed = null;
            for (ulong v = 1UL; v < 200UL; v++)
            {
                var cand = new WorldSeed(v);
                if (cand.NextInt(101UL, 10) == 6)
                {
                    roll6Seed = cand;
                    break;
                }
            }

            Assert.That(roll6Seed.HasValue, Is.True);
            Assert.That(UniverseBuilder.BuildOuterSunCoords(roll6Seed!.Value, sysDims, WorldGenerationVersion.LegacyV1), Has.Length.EqualTo(2));

            // LegacyV1 72x46 suppresses V2 large-world rivers cleanly.
            PlanetMap legacyLarge = PlanetMapGenerator.Generate(
                new HexMapDimensions(72, 46, wrapsEastWest: true),
                PlanetKind.EarthLike,
                new WorldSeed(2026120938UL),
                generationVersion: WorldGenerationVersion.LegacyV1);
            Assert.That(legacyLarge.RiverPaths, Is.Empty);

            Assert.That(moonSession.TryBuildTileImprovement(hillHelium, TileImprovementKind.Mine), Is.True);
            Assert.That(moonSession.HasSpaceport, Is.False);
            Assert.That(moonSession.CalculateTileYield(hillHelium).FusionFuel, Is.EqualTo(0));
            moonSession.HasSpaceport = true;
            Assert.That(moonSession.CalculateTileYield(hillHelium).FusionFuel, Is.EqualTo(4));

            Assert.That(
                TileImprovementCatalog.ResolveBestImprovement(
                    TerrainKind.Jungle,
                    new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Cacao)),
                Is.EqualTo(TileImprovementKind.Plantation));
            Assert.That(
                TileImprovementCatalog.ResolveBestImprovement(
                    TerrainKind.Coast,
                    new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Crabs)),
                Is.EqualTo(TileImprovementKind.FishingBoats));
            Assert.That(
                TileImprovementCatalog.ResolveBestImprovement(
                    TerrainKind.Hills,
                    new TileResourceDeposit(ResourceKind.FusionFuel, 2, requiresSpaceport: true, flavor: ResourceDepositFlavor.Helium3Craters)),
                Is.EqualTo(TileImprovementKind.Mine));

            var invalidSun = new Sun(0, "Test", SunSpectralClass.ClassG, HexCoord.FromOffset(4, 4), 1.0, 1.0);
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new StarSystem(
                0,
                "InvalidQuad",
                WorldSeed.Default,
                HexCoord.FromOffset(2, 2),
                [invalidSun],
                [],
                quadrant: (GalacticQuadrant)99));
            var validSys = new StarSystem(
                1,
                "DeltaGate",
                WorldSeed.Default,
                HexCoord.FromOffset(10, 4),
                [invalidSun],
                [],
                quadrant: GalacticQuadrant.Delta);
            Assert.That(validSys.Quadrant, Is.EqualTo(GalacticQuadrant.Delta));
        }
    }

    [Test]
    public void RiverPathPlanetWorldMapAndSessionYieldBonusWorkEndToEnd()
    {
        Assert.Throws<ArgumentNullException>(() => _ = new RiverPath(null!, HexCoord.FromOffset(0, 0)));
        Assert.Throws<ArgumentException>(() => _ = new RiverPath(Array.Empty<HexCoord>(), HexCoord.FromOffset(0, 0)));

        var path = new RiverPath([HexCoord.FromOffset(2, 2), HexCoord.FromOffset(2, 3)], HexCoord.FromOffset(3, 3));
        Assert.That(path.LandTiles, Has.Count.EqualTo(2));
        Assert.That(path.MouthWaterCoord, Is.EqualTo(HexCoord.FromOffset(3, 3)));

        var dims = new HexMapDimensions(14, 10, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        terrain[(4 * dims.Width) + 6] = TerrainKind.Coast;

        var borders = new BorderGrid(dims);
        var riverFlags = new bool[dims.TotalTiles];
        riverFlags[(4 * dims.Width) + 5] = true; // Land river tile
        riverFlags[(4 * dims.Width) + 6] = true; // Water tile must NOT receive land river bonus

        var sessionNoRiver = new PlanetTurnSession(dims, terrain, borders, HexCoord.FromOffset(2, 2));
        var sessionWithRiver = new PlanetTurnSession(
            dims,
            terrain,
            borders,
            HexCoord.FromOffset(2, 2),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            worldSeed: WorldSeed.Default,
            riverTiles: riverFlags);

        PlanetMap generatedWithRivers = PlanetMapGenerator.Generate(
            new HexMapDimensions(36, 24, wrapsEastWest: true),
            PlanetKind.EarthLike,
            new WorldSeed(42UL));
        var riverWorld = new PlanetWorldMap(generatedWithRivers);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => _ = new PlanetTurnSession(
                dims,
                terrain,
                borders,
                HexCoord.FromOffset(2, 2),
                SettlerUnit.DefaultMaxMovementPoints,
                resourceDeposits: null,
                initialStockpile: null,
                progressionGraph: null,
                worldSeed: WorldSeed.Default,
                riverTiles: [true]));
            Assert.Throws<ArgumentNullException>(() => _ = new PlanetWorldMap(null!));

            HexCoord riverLand = HexCoord.FromOffset(5, 4);
            HexCoord riverWater = HexCoord.FromOffset(6, 4);
            HexCoord dryLand = HexCoord.FromOffset(4, 4);

            Assert.That(sessionWithRiver.HasRiver(5, 4), Is.True);
            Assert.That(sessionWithRiver.HasRiver(riverLand), Is.True);
            Assert.That(sessionWithRiver.HasRiver(dryLand), Is.False);
            HexCoord worldRiverCoord = riverWorld.RiverPaths[0].LandTiles[0];
            Assert.That(riverWorld.HasRiver(worldRiverCoord), Is.True);
            Assert.That(riverWorld.GetField(worldRiverCoord).HasRiver, Is.True);
            Assert.That(riverWorld.GetField(generatedWithRivers.StartingSettlerCoord).HasRiver, Is.False);

            ResourceYield dryYield = sessionNoRiver.CalculateTileYield(riverLand);
            ResourceYield riverYield = sessionWithRiver.CalculateTileYield(riverLand);
            Assert.That(riverYield.Food, Is.EqualTo(dryYield.Food + 1));
            Assert.That(riverYield.Materials, Is.EqualTo(dryYield.Materials));

            ResourceYield waterNoRiver = sessionNoRiver.CalculateTileYield(riverWater);
            ResourceYield waterWithRiverFlag = sessionWithRiver.CalculateTileYield(riverWater);
            Assert.That(waterWithRiverFlag, Is.EqualTo(waterNoRiver));

            // MultiScaleCampaignSession propagates HomePlanetMap rivers to HomePlanetSession.
            var campaign = new MultiScaleCampaignSession(
                WorldSeed.Default,
                planetDimensions: new HexMapDimensions(28, 18, wrapsEastWest: true),
                starSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
                galaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false));
            Assert.That(campaign.HomePlanetMap.RiverPaths.Count, Is.GreaterThanOrEqualTo(1));
            HexCoord campRiverCoord = campaign.HomePlanetMap.RiverPaths[0].LandTiles[0];
            Assert.That(campaign.HomePlanetSession.HasRiver(campRiverCoord), Is.True);
        }
    }

    [Test]
    public void ExpandedResourceDepositFlavorsAndGalaxySpiralVarietyAreValidAndDiverse()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (ResourceDepositFlavor flavor in Enum.GetValues<ResourceDepositFlavor>())
            {
                ResourceKind primary = flavor.GetPrimaryResourceKind();
                string name = flavor.GetDisplayName();
                Assert.That(Enum.IsDefined(primary), Is.True);
                Assert.That(name, Is.Not.Null.And.Not.Empty);
                TerrainKind matchTerrain = primary == ResourceKind.Food && flavor is ResourceDepositFlavor.Crabs or ResourceDepositFlavor.Fish
                    ? TerrainKind.Coast
                    : TerrainKind.Hills;
                _ = TileImprovementCatalog.ResolveBestImprovement(matchTerrain, new TileResourceDeposit(primary, 1, flavor: flavor));
            }

            static ResourceYield Bonus(ResourceDepositFlavor f, TerrainKind t, TileImprovementKind imp) =>
                TileImprovementCatalog.GetYieldBonus(imp, t, new TileResourceDeposit(f.GetPrimaryResourceKind(), 1, flavor: f));

            Assert.That(Bonus(ResourceDepositFlavor.Copper, TerrainKind.Hills, TileImprovementKind.Mine).Materials, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.Salt, TerrainKind.Desert, TileImprovementKind.Mine).Credits, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.Quartz, TerrainKind.Desert, TileImprovementKind.Mine).Energy, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.RareEarths, TerrainKind.Hills, TileImprovementKind.Mine).Materials, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.IronOxide, TerrainKind.Hills, TileImprovementKind.Mine).Materials, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.Helium3Craters, TerrainKind.Hills, TileImprovementKind.Mine).FusionFuel, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.Horses, TerrainKind.Plains, TileImprovementKind.Farm).Materials, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.Deer, TerrainKind.Forest, TileImprovementKind.Farm).Food, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.Cacao, TerrainKind.Jungle, TileImprovementKind.Plantation).Credits, Is.GreaterThanOrEqualTo(1));
            Assert.That(Bonus(ResourceDepositFlavor.Crabs, TerrainKind.Coast, TileImprovementKind.FishingBoats).Food, Is.GreaterThanOrEqualTo(1));

            // 32x24 Galaxy produces rich spiral-arm star systems including multi-sun systems.
            var galaxyCampaign = new MultiScaleCampaignSession(
                WorldSeed.Default,
                planetDimensions: new HexMapDimensions(22, 14, wrapsEastWest: true),
                starSystemDimensions: new HexMapDimensions(24, 24, wrapsEastWest: false),
                galaxyDimensions: new HexMapDimensions(32, 24, wrapsEastWest: false));
            UniverseModel universe = galaxyCampaign.Universe;
            Assert.That(universe.StarSystems.Count, Is.GreaterThanOrEqualTo(16));
            Assert.That(universe.StarSystems.Any(s => s.Suns.Count >= 2), Is.True);
            Assert.That(universe.StarSystems.Any(s => s.Planets.Count >= 4), Is.True);

            // GalacticQuadrant spatial division and validation.
            var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);
            Assert.That(GalacticQuadrant.Alpha.GetDisplayName(), Is.EqualTo("Alpha Quadrant"));
            Assert.That(GalacticQuadrant.Beta.GetDisplayName(), Is.EqualTo("Beta Quadrant"));
            Assert.That(GalacticQuadrant.Gamma.GetDisplayName(), Is.EqualTo("Gamma Quadrant"));
            Assert.That(GalacticQuadrant.Delta.GetDisplayName(), Is.EqualTo("Delta Quadrant"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((GalacticQuadrant)99).GetDisplayName());
            Assert.Throws<ArgumentNullException>(() => GalacticQuadrantExtensions.FromGalaxyCoord(null!, HexCoord.FromOffset(0, 0)));
            Assert.Throws<ArgumentNullException>(() => GalacticQuadrantExtensions.FromOffset(null!, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => GalacticQuadrantExtensions.FromGalaxyCoord(galDims, HexCoord.FromOffset(-1, 0)));
            Assert.Throws<ArgumentOutOfRangeException>(() => GalacticQuadrantExtensions.FromOffset(galDims, 32, 0));

            Assert.That(universe.GalaxyMap.GetQuadrant(HexCoord.FromOffset(4, 18)), Is.EqualTo(GalacticQuadrant.Alpha));
            Assert.That(universe.GalaxyMap.GetQuadrant(HexCoord.FromOffset(26, 18)), Is.EqualTo(GalacticQuadrant.Beta));
            Assert.That(universe.GalaxyMap.GetQuadrant(HexCoord.FromOffset(4, 4)), Is.EqualTo(GalacticQuadrant.Gamma));
            Assert.That(universe.GalaxyMap.GetQuadrant(HexCoord.FromOffset(26, 4)), Is.EqualTo(GalacticQuadrant.Delta));
            Assert.That(universe.StarSystems.Select(s => s.Quadrant).Distinct().Count(), Is.GreaterThanOrEqualTo(3));
            foreach (StarSystem sys in universe.StarSystems)
            {
                Assert.That(sys.Quadrant, Is.EqualTo(universe.GalaxyMap.GetQuadrant(sys.Coord)));
            }
        }
    }

    private static int CountLargeContinents(HexMapDimensions dimensions, PlanetMap map, int minTileCount)
    {
        var visited = new bool[dimensions.TotalTiles];
        var queue = new Queue<HexCoord>();
        int continentCount = 0;

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int idx = (row * dimensions.Width) + col;
                if (visited[idx] || map.GetTerrain(col, row).IsWaterTerrain())
                {
                    continue;
                }

                int size = 0;
                HexCoord start = HexCoord.FromOffset(col, row);
                visited[idx] = true;
                queue.Enqueue(start);

                while (queue.Count > 0)
                {
                    HexCoord cur = queue.Dequeue();
                    size++;
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (dimensions.TryResolveNeighbor(cur, dir, out HexCoord next))
                        {
                            int nextIdx = dimensions.ResolveAxialIndex(next, out _);
                            if (!visited[nextIdx] && !map.GetTerrain(next).IsWaterTerrain())
                            {
                                visited[nextIdx] = true;
                                queue.Enqueue(next);
                            }
                        }
                    }
                }

                if (size >= minTileCount)
                {
                    continentCount++;
                }
            }
        }

        return continentCount;
    }

    private static bool[] BuildOceanConnectedMask(HexMapDimensions dimensions, PlanetMap map)
    {
        var connected = new bool[dimensions.TotalTiles];
        var queue = new Queue<int>();

        for (int col = 0; col < dimensions.Width; col++)
        {
            int topIdx = col;
            if (map.GetTerrain(col, 0).IsWaterTerrain() && !connected[topIdx])
            {
                connected[topIdx] = true;
                queue.Enqueue(topIdx);
            }

            int botRow = dimensions.Height - 1;
            int botIdx = (botRow * dimensions.Width) + col;
            if (map.GetTerrain(col, botRow).IsWaterTerrain() && !connected[botIdx])
            {
                connected[botIdx] = true;
                queue.Enqueue(botIdx);
            }
        }

        if (queue.Count == 0)
        {
            for (int row = 0; row < dimensions.Height; row++)
            {
                for (int col = 0; col < dimensions.Width; col++)
                {
                    if (map.GetTerrain(col, row) == TerrainKind.Ocean)
                    {
                        int idx = (row * dimensions.Width) + col;
                        connected[idx] = true;
                        queue.Enqueue(idx);
                    }
                }
            }
        }

        while (queue.Count > 0)
        {
            int curIdx = queue.Dequeue();
            HexCoord curCoord = HexCoord.FromOffset(curIdx % dimensions.Width, curIdx / dimensions.Width);
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (dimensions.TryResolveNeighbor(curCoord, dir, out HexCoord nextCoord))
                {
                    int nextIdx = dimensions.ResolveAxialIndex(nextCoord, out _);
                    if (!connected[nextIdx] && map.GetTerrain(nextCoord).IsWaterTerrain())
                    {
                        connected[nextIdx] = true;
                        queue.Enqueue(nextIdx);
                    }
                }
            }
        }

        return connected;
    }
}
