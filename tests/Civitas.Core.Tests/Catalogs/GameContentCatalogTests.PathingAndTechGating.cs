using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Catalogs;

internal sealed partial class GameContentCatalogTests
{
    [Test]
    public void CatalogOverridesForSpaceMovementBiomesTechAndRivalsReachSimulation()
    {
        StarSystemMap systemMap = StarSystemGenerator.Generate(new HexMapDimensions(16, 12, wrapsEastWest: false), WorldSeed.Default);

        // Planet dimensions and space probe launch cost/movement/vision honor catalog overrides.
        var spaceAndPlanetUnits = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int probeIdx = spaceAndPlanetUnits.FindIndex(static u => u.Id == "unit.space_probe");
        UnitDefinition origProbe = spaceAndPlanetUnits[probeIdx];
        spaceAndPlanetUnits[probeIdx] = new UnitDefinition(
            origProbe.Id, origProbe.UnitType, origProbe.CivilizationId, origProbe.VariantId,
            origProbe.DisplayNameKey, origProbe.MaxHealth, movementPoints: 9, sightRange: 4,
            origProbe.AttackStrength, origProbe.DefenseStrength, origProbe.Domain, origProbe.Layer,
            origProbe.Tags, origProbe.SpaceUnitType, origProbe.ActionPoints,
            recruitmentCost: new ResourceYield(credits: 3),
            origProbe.ArchetypeId, origProbe.ModelKey, origProbe.EmblemKey);

        var customPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int earthIdx = customPlanets.FindIndex(static p => p.Id == "planet.earth_like");
        PlanetArchetypeDefinition origEarth = customPlanets[earthIdx];
        customPlanets[earthIdx] = new PlanetArchetypeDefinition(
            origEarth.Id, origEarth.PlanetType, origEarth.DisplayNameKey,
            defaultWidth: 28, defaultHeight: 16, origEarth.HasAtmosphere, origEarth.HasOcean,
            origEarth.AllowedBiomeIds, origEarth.Tags, origEarth.BodyKind);

        var customSites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        int smallCityIdx = customSites.FindIndex(static s => s.SiteKind == SpecializedSiteKind.SmallCity);
        SiteDefinition origSmallCity = customSites[smallCityIdx];
        customSites[smallCityIdx] = new SiteDefinition(
            origSmallCity.Id, origSmallCity.SiteKind, origSmallCity.DisplayNameKey,
            14, origSmallCity.MaintenanceCredits, origSmallCity.YieldBonus,
            origSmallCity.UnlockTechId, origSmallCity.Tags,
            buildCost: new ResourceYield(food: 2, materials: 14, credits: 6),
            origSmallCity.WorkedTileRadius, origSmallCity.VisionRadius, origSmallCity.DefenseBonus,
            origSmallCity.BorderTariffBonus, origSmallCity.IsConcealed, origSmallCity.IsRestrictedAccess);

        var spaceAndPlanetCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, spaceAndPlanetUnits, customSites,
            GameContentCatalog.Default.Techs, customPlanets);

        var customCampaign = new MultiScaleCampaignSession(WorldSeed.Default, rivalCount: 0, contentCatalog: spaceAndPlanetCatalog);
        Assert.That(customCampaign.PlanetDimensions, Is.EqualTo(new HexMapDimensions(28, 16, wrapsEastWest: true)));
        Assert.That(customCampaign.HomePlanetSession.Sites.TryGetUpgradeCost(SpecializedSiteKind.Outpost, out ResourceYield upgradeCost), Is.True);
        Assert.That(upgradeCost.Materials, Is.EqualTo(10));

        var launchStockpile = new ResourceStockpile(credits: 5);
        var customStarSession = new StarSystemTurnSession(systemMap, stockpile: launchStockpile, hasSpaceport: true, contentCatalog: spaceAndPlanetCatalog);
        SpaceUnitState? probe = customStarSession.LaunchSpaceProbe(launchStockpile);
        Assert.That(probe, Is.Not.Null);
        Assert.That(launchStockpile.Get(ResourceKind.Credits), Is.EqualTo(2));
        Assert.That(probe!.MaxMovementPoints, Is.EqualTo(9));
        Assert.That(probe.VisionRadius, Is.EqualTo(4));

        // Planetary movement honors catalog biome Passable and MovementCost overrides.
        var moveBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int moveGrassIdx = moveBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        int moveMountainIdx = moveBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Mountain);
        int movePlainsIdx = moveBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Plains);
        BiomeDefinition origMoveGrass = moveBiomes[moveGrassIdx];
        BiomeDefinition origMoveMountain = moveBiomes[moveMountainIdx];
        BiomeDefinition origMovePlains = moveBiomes[movePlainsIdx];
        moveBiomes[moveGrassIdx] = new BiomeDefinition(
            origMoveGrass.Id, origMoveGrass.TerrainType, origMoveGrass.DisplayNameKey,
            movementCost: 4, baseFood: 5, origMoveGrass.BaseMaterials,
            origMoveGrass.BaseEnergy, origMoveGrass.BaseCredits, passable: true, origMoveGrass.Tags);
        moveBiomes[moveMountainIdx] = new BiomeDefinition(
            origMoveMountain.Id, origMoveMountain.TerrainType, origMoveMountain.DisplayNameKey,
            movementCost: 2, origMoveMountain.BaseFood, origMoveMountain.BaseMaterials,
            origMoveMountain.BaseEnergy, origMoveMountain.BaseCredits, passable: true, origMoveMountain.Tags);
        moveBiomes[movePlainsIdx] = new BiomeDefinition(
            origMovePlains.Id, origMovePlains.TerrainType, origMovePlains.DisplayNameKey,
            movementCost: 0, origMovePlains.BaseFood, origMovePlains.BaseMaterials,
            origMovePlains.BaseEnergy, origMovePlains.BaseCredits, passable: false, origMovePlains.Tags);

        int moonIdx = customPlanets.FindIndex(static p => p.Id == "planet.lunar_moon");
        PlanetArchetypeDefinition origMoon = customPlanets[moonIdx];
        customPlanets[moonIdx] = new PlanetArchetypeDefinition(
            origMoon.Id, origMoon.PlanetType, origMoon.DisplayNameKey,
            defaultWidth: 14, defaultHeight: 10, hasAtmosphere: true, origMoon.HasOcean,
            allowedBiomeIds: ["biome.desert", "biome.mountain"], origMoon.Tags, origMoon.BodyKind);

        var moveAndMoonCatalog = new GameContentCatalog(
            moveBiomes, spaceAndPlanetUnits, customSites,
            GameContentCatalog.Default.Techs, customPlanets);

        var moveDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
        var moveTerrain = Enumerable.Repeat(TerrainKind.Grassland, moveDims.TotalTiles).ToArray();
        moveTerrain[moveDims.ResolveAxialIndex(HexCoord.FromOffset(2, 1), out _)] = TerrainKind.Mountain;
        moveTerrain[moveDims.ResolveAxialIndex(HexCoord.FromOffset(1, 2), out _)] = TerrainKind.Plains;
        var moveSession = new PlanetTurnSession(
            moveDims,
            moveTerrain,
            new BorderGrid(moveDims),
            HexCoord.FromOffset(1, 1),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 50, credits: 100),
            progressionGraph: null,
            worldSeed: new WorldSeed(19UL),
            contentCatalog: moveAndMoonCatalog);
        Assert.That(moveSession.CanMoveSettlerTo(HexCoord.FromOffset(2, 1)), Is.True);
        Assert.That(moveSession.CanMoveSettlerTo(HexCoord.FromOffset(1, 2)), Is.False);
        Assert.That(moveSession.TryMoveSettler(HexCoord.FromOffset(2, 1)), Is.True);
        Assert.That(moveSession.Settler.MovementPoints, Is.EqualTo(SettlerUnit.DefaultMaxMovementPoints - 2));
        Assert.That(moveSession.TryMoveSettler(HexCoord.FromOffset(3, 1)), Is.True);
        Assert.That(moveSession.Settler.MovementPoints, Is.EqualTo(SettlerUnit.DefaultMaxMovementPoints - 6));

        var moonSystemSession = new StarSystemTurnSession(systemMap, stockpile: new ResourceStockpile(credits: 10), hasSpaceport: true, contentCatalog: moveAndMoonCatalog);
        Assert.That(moonSystemSession.TryGetOrCreatePlanetSurface(systemMap.MoonCoord, out ColonizedBody? moonSurface), Is.True);
        Assert.That(moonSurface!.Map.Dimensions, Is.EqualTo(new HexMapDimensions(14, 10, wrapsEastWest: true)));
        Assert.That(moonSurface.Session.HasAtmosphere, Is.True);
        Assert.That(moonSurface.Session.IsWeatherEnabled, Is.True);
        foreach (TerrainKind t in moonSurface.Map.TerrainTiles)
        {
            Assert.That(t, Is.AnyOf(TerrainKind.Desert, TerrainKind.Mountain));
        }

        // Earth-like AllowedBiomeIds override lacking Grassland triggers water/land remapping and PickAnyPassableSettlerCoord.
        var desertEarthPlanets = new List<PlanetArchetypeDefinition>(customPlanets);
        desertEarthPlanets[earthIdx] = new PlanetArchetypeDefinition(
            origEarth.Id, origEarth.PlanetType, origEarth.DisplayNameKey,
            defaultWidth: 12, defaultHeight: 8, origEarth.HasAtmosphere, origEarth.HasOcean,
            allowedBiomeIds: ["biome.ocean", "biome.desert", "biome.desert"], origEarth.Tags, origEarth.BodyKind);
        var civSpaceUnits = new List<UnitDefinition>(spaceAndPlanetUnits)
        {
            new(
                "unit.civ.space_probe",
                null,
                SpaceUnitState.DefaultPlayerCivId,
                "custom_probe",
                "enum.space_unit.SpaceProbe",
                100,
                11,
                5,
                0,
                2,
                UnitDomain.Space,
                MapScale.StarSystem,
                ["space"],
                spaceUnitType: SpaceUnitKind.SpaceProbe,
                actionPoints: 1,
                recruitmentCost: new ResourceYield(credits: 1)),
        };
        var desertEarthCatalog = new GameContentCatalog(
            moveBiomes, civSpaceUnits, customSites,
            GameContentCatalog.Default.Techs, desertEarthPlanets);

        PlanetMap desertEarthMap = PlanetMapGenerator.Generate(
            new HexMapDimensions(12, 8, wrapsEastWest: true),
            PlanetKind.EarthLike,
            WorldSeed.Default,
            includeSampleBorder: false,
            bodyKind: PlanetBodyKind.Terrestrial,
            contentCatalog: desertEarthCatalog);
        Assert.That(GameContentCatalog.IsTerrainPassable(desertEarthCatalog, desertEarthMap.TerrainTiles[desertEarthMap.Dimensions.ResolveAxialIndex(desertEarthMap.StartingSettlerCoord, out _)]), Is.True);

        PlanetMap barrenMap = PlanetMapGenerator.Generate(
            new HexMapDimensions(8, 6, wrapsEastWest: true),
            PlanetKind.VolcanicToxic,
            WorldSeed.Default,
            includeSampleBorder: false,
            bodyKind: PlanetBodyKind.Barren,
            contentCatalog: desertEarthCatalog);
        Assert.That(barrenMap.Dimensions.TotalTiles, Is.EqualTo(48));

        var fallbackDimensions = new HexMapDimensions(20, 14, wrapsEastWest: true);
        var noEarthCatalog = new GameContentCatalog(
            [new BiomeDefinition("b1", TerrainKind.Grassland, "k1", 2, 1, 0, 0, 0, true)],
            [new UnitDefinition("u1", null, null, null, "k2", 100, 2, 1, 0, 0, UnitDomain.Space, MapScale.StarSystem)],
            [new SiteDefinition("s1", SpecializedSiteKind.Outpost, "k3", 4, 0, ResourceYield.Zero)],
            [new TechDefinition("t1", "k4", ProgressionEra.Ancient, 10)],
            [new PlanetArchetypeDefinition("p1", PlanetKind.Mars, "k5", 10, 10, true, false, ["b1"], bodyKind: PlanetBodyKind.DesertWorld)]);
        Assert.That(GameContentCatalog.ResolveEarthPlanetDimensions(noEarthCatalog, fallbackDimensions), Is.EqualTo(fallbackDimensions));
        Assert.That(GameContentCatalog.IsTerrainPassable(null, TerrainKind.Grassland), Is.True);
        Assert.That(GameContentCatalog.GetTerrainMovementCost(null, TerrainKind.Forest), Is.EqualTo(TerrainKind.Forest.GetMovementCost()));
        Assert.That(GameContentCatalog.TryResolveSpaceUnit(desertEarthCatalog, SpaceUnitKind.SpaceProbe, out UnitDefinition? playerProbe), Is.True);
        Assert.That(playerProbe!.MovementPoints, Is.EqualTo(11));
        Assert.That(GameContentCatalog.TryResolveSpaceUnit(desertEarthCatalog, (SpaceUnitKind)999, out _), Is.False);
        Assert.That(HexPathfinder.FindLandPath(moveDims, moveTerrain, HexCoord.FromOffset(1, 1), HexCoord.FromOffset(2, 1), 3, moveAndMoonCatalog).IsReachable, Is.True);
        Assert.That(HexPathfinder.FindLandPath(moveDims, moveTerrain, HexCoord.FromOffset(1, 1), HexCoord.FromOffset(1, 2), 3, moveAndMoonCatalog).IsReachable, Is.False);
        Assert.That(moveSession.FindUnitPath(moveSession.Units[0].Id, HexCoord.FromOffset(4, 1)).IsReachable, Is.True);
        Assert.That(moveSession.GetValidMoveTargets(moveSession.Units[0].Id), Is.Not.Empty);

        // Mars with Desert marked impassable (allowlist unchanged) still spawns Settler on a catalog-passable tile.
        var impassableDesertBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int desertIdx = impassableDesertBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Desert);
        BiomeDefinition origDesert = impassableDesertBiomes[desertIdx];
        impassableDesertBiomes[desertIdx] = new BiomeDefinition(
            origDesert.Id, origDesert.TerrainType, origDesert.DisplayNameKey,
            0, origDesert.BaseFood, origDesert.BaseMaterials, origDesert.BaseEnergy, origDesert.BaseCredits, passable: false, origDesert.Tags);
        var impassableDesertCatalog = new GameContentCatalog(
            impassableDesertBiomes, spaceAndPlanetUnits, customSites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        PlanetMap marsImpassableDesertMap = PlanetMapGenerator.Generate(
            new HexMapDimensions(14, 10, wrapsEastWest: true),
            PlanetKind.Mars,
            WorldSeed.Default,
            includeSampleBorder: false,
            bodyKind: PlanetBodyKind.DesertWorld,
            contentCatalog: impassableDesertCatalog);
        Assert.That(
            GameContentCatalog.IsTerrainPassable(
                impassableDesertCatalog,
                marsImpassableDesertMap.TerrainTiles[marsImpassableDesertMap.Dimensions.ResolveAxialIndex(marsImpassableDesertMap.StartingSettlerCoord, out _)]),
            Is.True);

        // Extreme int.MaxValue MovementCost does not overflow UnitPathfinder or MoveAlongPath after a prior step.
        var maxCostBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int forestIdx = maxCostBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Forest);
        BiomeDefinition origForest = maxCostBiomes[forestIdx];
        maxCostBiomes[forestIdx] = new BiomeDefinition(
            origForest.Id, origForest.TerrainType, origForest.DisplayNameKey,
            movementCost: int.MaxValue, origForest.BaseFood, origForest.BaseMaterials,
            origForest.BaseEnergy, origForest.BaseCredits, passable: true, origForest.Tags);
        var maxCostCatalog = new GameContentCatalog(
            maxCostBiomes, spaceAndPlanetUnits, customSites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        var maxCostDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
        var maxCostTerrain = Enumerable.Repeat(TerrainKind.Grassland, maxCostDims.TotalTiles).ToArray();
        maxCostTerrain[maxCostDims.ResolveAxialIndex(HexCoord.FromOffset(3, 1), out _)] = TerrainKind.Forest;
        var maxCostUnit = new PlanetaryUnitState(1, UnitKind.Warrior, HexCoord.FromOffset(1, 1));
        Assert.That(UnitPathfinder.FindPath(maxCostDims, maxCostTerrain, maxCostUnit, HexCoord.FromOffset(3, 1), contentCatalog: maxCostCatalog).IsReachable, Is.False);
        Assert.That(maxCostUnit.MoveAlongPath(maxCostDims, maxCostTerrain, [HexCoord.FromOffset(2, 1), HexCoord.FromOffset(3, 1)], contentCatalog: maxCostCatalog), Is.False);

        // Catalog-overridden passability on Mountain allows rival nation spawning on an all-Mountain planet.
        var mountainBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int mountainIdx = mountainBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Mountain);
        BiomeDefinition origMountain = mountainBiomes[mountainIdx];
        mountainBiomes[mountainIdx] = new BiomeDefinition(
            origMountain.Id, origMountain.TerrainType, origMountain.DisplayNameKey,
            movementCost: 1, origMountain.BaseFood, origMountain.BaseMaterials,
            origMountain.BaseEnergy, origMountain.BaseCredits, passable: true, origMountain.Tags);
        var mountainCatalog = new GameContentCatalog(
            mountainBiomes, spaceAndPlanetUnits, customSites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        var mountainDims = new HexMapDimensions(16, 10, wrapsEastWest: true);
        var allMountains = Enumerable.Repeat(TerrainKind.Mountain, mountainDims.TotalTiles).ToArray();
        var mountainSession = new PlanetTurnSession(
            mountainDims,
            allMountains,
            new BorderGrid(mountainDims),
            HexCoord.FromOffset(2, 2),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            WorldSeed.Default,
            contentCatalog: mountainCatalog);
        mountainSession.EnableRivalNations(new WorldSeed(555UL), rivalCount: 2);
        Assert.That(mountainSession.RivalNations, Has.Count.EqualTo(2));
        mountainSession.EndTurn();
        Assert.That(mountainSession.TurnNumber, Is.EqualTo(2));

        // Rival FogFilteredPlanetView, TryMoveSettlerAlongPath, and CalculatePerTurnYield honor catalog overrides.
        var rivalPathBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int rGrassIdx = rivalPathBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        int rForestIdx = rivalPathBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Forest);
        int rOceanIdx = rivalPathBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Ocean);
        BiomeDefinition rGrass = rivalPathBiomes[rGrassIdx];
        BiomeDefinition rForest = rivalPathBiomes[rForestIdx];
        BiomeDefinition rOcean = rivalPathBiomes[rOceanIdx];
        rivalPathBiomes[rGrassIdx] = new BiomeDefinition(rGrass.Id, rGrass.TerrainType, rGrass.DisplayNameKey, 1, baseFood: 5, rGrass.BaseMaterials, rGrass.BaseEnergy, rGrass.BaseCredits, passable: true, rGrass.Tags);
        rivalPathBiomes[rForestIdx] = new BiomeDefinition(rForest.Id, rForest.TerrainType, rForest.DisplayNameKey, 0, rForest.BaseFood, rForest.BaseMaterials, rForest.BaseEnergy, rForest.BaseCredits, passable: false, rForest.Tags);
        rivalPathBiomes[rOceanIdx] = new BiomeDefinition(rOcean.Id, rOcean.TerrainType, rOcean.DisplayNameKey, 1, rOcean.BaseFood, rOcean.BaseMaterials, rOcean.BaseEnergy, rOcean.BaseCredits, passable: true, rOcean.Tags);
        var rivalPathCatalog = new GameContentCatalog(rivalPathBiomes, spaceAndPlanetUnits, customSites, GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        var rivalDims = new HexMapDimensions(8, 6, wrapsEastWest: false);
        var rivalTerrain = Enumerable.Repeat(TerrainKind.Ocean, rivalDims.TotalTiles).ToArray();
        HexCoord rivalStart = HexCoord.FromOffset(1, 2);
        HexCoord forestTile = HexCoord.FromOffset(2, 2);
        HexCoord oceanGoal = HexCoord.FromOffset(6, 2);
        rivalTerrain[rivalDims.ResolveAxialIndex(rivalStart, out _)] = TerrainKind.Grassland;
        rivalTerrain[rivalDims.ResolveAxialIndex(forestTile, out _)] = TerrainKind.Forest;
        var rival = new RivalNationState("r1", "Rival 1", "#FF0000", AiStrategyProfile.Expansionist, rivalDims, rivalStart);
        var rivalView = new FogFilteredPlanetView(rivalDims, rival, rivalTerrain, contentCatalog: rivalPathCatalog);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(rivalView.IsRevealedPassableTile(forestTile), Is.False);
            Assert.That(rival.TryMoveSettlerAlongPath(rivalDims, rivalTerrain, [forestTile], rivalPathCatalog), Is.False);
            Assert.That(rivalView.FindRevealedLandPath(rivalStart, oceanGoal, maxSteps: 6).IsReachable, Is.False);
            Assert.That(rival.TryMoveSettlerAlongPath(rivalDims, rivalTerrain, [HexCoord.FromOffset(1, 3)], rivalPathCatalog), Is.True);
        }

        Assert.That(rival.TryFoundCamp(rivalDims), Is.True);
        ResourceYield rivalCatalogYield = rival.CalculatePerTurnYield(rivalDims, rivalTerrain, contentCatalog: rivalPathCatalog);
        Assert.That(rivalCatalogYield.Food, Is.GreaterThanOrEqualTo(6));

        // Moon generation with default AllowedBiomeIds where only Mountain is passable places a passable Settler start; all-impassable throws.
        var mtnMoonBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        for (int i = 0; i < mtnMoonBiomes.Count; i++)
        {
            BiomeDefinition b = mtnMoonBiomes[i];
            if (b.TerrainType is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Hills)
            {
                mtnMoonBiomes[i] = new BiomeDefinition(b.Id, b.TerrainType, b.DisplayNameKey, 0, b.BaseFood, b.BaseMaterials, b.BaseEnergy, b.BaseCredits, passable: false, b.Tags);
            }
            else if (b.TerrainType == TerrainKind.Mountain)
            {
                mtnMoonBiomes[i] = new BiomeDefinition(b.Id, b.TerrainType, b.DisplayNameKey, 1, b.BaseFood, b.BaseMaterials, b.BaseEnergy, b.BaseCredits, passable: true, b.Tags);
            }
        }

        var mtnMoonCatalog = new GameContentCatalog(mtnMoonBiomes, spaceAndPlanetUnits, customSites, GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        PlanetMap mtnMoon = PlanetMapGenerator.Generate(new HexMapDimensions(10, 8, true), PlanetKind.AridMars, WorldSeed.Default, false, PlanetBodyKind.Moon, contentCatalog: mtnMoonCatalog);
        Assert.That(GameContentCatalog.IsTerrainPassable(mtnMoonCatalog, mtnMoon.TerrainTiles[mtnMoon.Dimensions.ResolveAxialIndex(mtnMoon.StartingSettlerCoord, out _)]), Is.True);
        Assert.Throws<InvalidOperationException>(() =>
            PlanetMapGenerator.PickAnyPassableSettlerCoord(new HexMapDimensions(4, 4, false), Enumerable.Repeat(TerrainKind.Ocean, 16).ToArray(), GameContentCatalog.Default));

        // Tech unlock gating (UnlockTechId / UnlocksUnitIds / UnlocksSiteIds) & CanRecruitUnit / RecruitUnitByCatalogId.
        var gatedSites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        int borderIdx = gatedSites.FindIndex(static s => s.Id == "site.border_post");
        SiteDefinition origBorder = gatedSites[borderIdx];
        gatedSites[borderIdx] = new SiteDefinition(
            origBorder.Id, origBorder.SiteKind, origBorder.DisplayNameKey, origBorder.BuildCostMaterials, origBorder.MaintenanceCredits,
            origBorder.YieldBonus, unlockTechId: DefaultProgressionCatalog.AgricultureNodeId, origBorder.Tags, origBorder.BuildCost,
            origBorder.WorkedTileRadius, origBorder.VisionRadius, origBorder.DefenseBonus, origBorder.BorderTariffBonus, origBorder.IsConcealed, origBorder.IsRestrictedAccess);
        var gatedTechs = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int gatedAgriIdx = gatedTechs.FindIndex(static t => t.Id == DefaultProgressionCatalog.AgricultureNodeId);
        TechDefinition gatedOrigAgri = gatedTechs[gatedAgriIdx];
        gatedTechs[gatedAgriIdx] = new TechDefinition(
            gatedOrigAgri.Id, gatedOrigAgri.DisplayNameKey, gatedOrigAgri.Era, 5,
            gatedOrigAgri.PrerequisiteTechIds, ["unit.warrior", "unit.colony_ship"], ["site.outpost"], gatedOrigAgri.Tags);
        var gatedCatalog = new GameContentCatalog(GameContentCatalog.Default.Biomes, civSpaceUnits, gatedSites, gatedTechs, GameContentCatalog.Default.PlanetArchetypes);
        var gatedCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(12, 8, wrapsEastWest: true),
            new HexMapDimensions(12, 12, wrapsEastWest: false),
            new HexMapDimensions(12, 12, wrapsEastWest: false),
            new ResourceStockpile(food: 100, materials: 100, energy: 100, credits: 200, spaceMetals: 20, fusionFuel: 20, exotics: 20),
            rivalCount: 0,
            contentCatalog: gatedCatalog);
        PlanetTurnSession gatedHome = gatedCampaign.HomePlanetSession;
        HexCoord settleTile = gatedHome.Settler.Position;
        Assert.That(gatedHome.Units[0].CatalogUnitId, Is.EqualTo("unit.settler"));
        Assert.That(gatedHome.TrySettle(), Is.True);
        Assert.That(gatedCampaign.TryBuildSpaceport(), Is.True);
        HexCoord openTile = HexCoord.FromOffset((settleTile.ToOffset().Column + 1) % 12, settleTile.ToOffset().Row);
        if (!GameContentCatalog.IsTerrainPassable(gatedCatalog, gatedHome.GetTerrain(openTile)))
        {
            openTile = settleTile;
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(gatedHome.ResolveRecruitSpawnCoord(), Is.EqualTo(settleTile));
            Assert.That(gatedHome.IsUnitUnlocked(UnitKind.Warrior), Is.False);
            Assert.That(gatedHome.CanRecruitUnit(UnitKind.Warrior, settleTile), Is.False);
            Assert.That(gatedHome.RecruitUnit(UnitKind.Warrior, settleTile), Is.Null);
            Assert.That(gatedHome.CanEstablishSpecializedSite(openTile, SpecializedSiteKind.BorderPost), Is.False);
            Assert.That(gatedHome.TryEstablishSpecializedSite(openTile, SpecializedSiteKind.BorderPost), Is.False);
            Assert.That(gatedHome.CanEstablishSpecializedSite(openTile, SpecializedSiteKind.Outpost), Is.False);
            Assert.That(gatedCampaign.CanLaunchSpaceUnit(SpaceUnitKind.ColonyShip), Is.False);
            Assert.That(gatedCampaign.LaunchColonyShip(), Is.Null);
            Assert.That(gatedCampaign.CanLaunchSpaceUnit(SpaceUnitKind.SpaceProbe), Is.True);
            Assert.That(GameContentCatalog.TryResolveSpaceUnit(gatedCatalog, SpaceUnitKind.SpaceProbe, out UnitDefinition? ciProbe, "PLAYER"), Is.True);
            Assert.That(ciProbe!.MovementPoints, Is.EqualTo(11));

            Assert.That(gatedHome.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.True);
            Assert.That(gatedHome.TryUnlockProgressionNode(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
            Assert.That(gatedHome.IsUnitUnlocked(UnitKind.Warrior), Is.True);
            Assert.That(gatedHome.CanRecruitUnit(UnitKind.Warrior, settleTile), Is.True);
            Assert.That(gatedHome.RecruitUnit(UnitKind.Warrior, settleTile), Is.Not.Null);
            PlanetaryUnitState? altay = gatedHome.RecruitUnitByCatalogId("unit.turkey.altay_mbt", settleTile);
            Assert.That(altay, Is.Not.Null);
            Assert.That(altay!.CatalogUnitId, Is.EqualTo("unit.turkey.altay_mbt"));
            Assert.That(altay.MaxMovementPoints, Is.EqualTo(5));
            Assert.That(altay.CloneForUndoSnapshot().CatalogUnitId, Is.EqualTo("unit.turkey.altay_mbt"));
            gatedHome.RestoreState(
                gatedHome.TurnNumber,
                gatedHome.Stockpile.ToYield(),
                terrainOverrides: null,
                gatedHome.Settlements.Select(static kvp => (HexCoord.FromOffset(kvp.Key % 12, kvp.Key / 12), kvp.Value)),
                gatedHome.Sites.AllSites,
                gatedHome.Units.ToArray(),
                [DefaultProgressionCatalog.AgricultureNodeId],
                [],
                gatedHome.RoadTiles,
                gatedHome.Weather.GetActiveCells(),
                gatedHome.HasSpaceport);
            Assert.That(gatedHome.Units.Single(u => u.Id == altay.Id).CatalogUnitId, Is.EqualTo("unit.turkey.altay_mbt"));
            Assert.That(gatedHome.CanEstablishSpecializedSite(openTile, SpecializedSiteKind.BorderPost), Is.True);
            Assert.That(gatedHome.TryEstablishSpecializedSite(openTile, SpecializedSiteKind.BorderPost), Is.True);
            Assert.That(gatedCampaign.CanLaunchSpaceUnit(SpaceUnitKind.ColonyShip), Is.True);
            Assert.That(gatedCampaign.LaunchColonyShip(), Is.Not.Null);
            Assert.Throws<ArgumentOutOfRangeException>(() => gatedCampaign.CanLaunchSpaceUnit((SpaceUnitKind)99));
        }

        // Weighted HexPathfinder detour picks affordable 3-step Grass route (cost 3) over 2-step unaffordable Forest route (cost 6 > MP 5),
        // and TryUpgradeSpecializedSite enforces UpgradeTarget tech unlock.
        var detourBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int dForestIdx = detourBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Forest);
        BiomeDefinition dOrigForest = detourBiomes[dForestIdx];
        detourBiomes[dForestIdx] = new BiomeDefinition(dOrigForest.Id, dOrigForest.TerrainType, dOrigForest.DisplayNameKey, movementCost: 6, dOrigForest.BaseFood, dOrigForest.BaseMaterials, dOrigForest.BaseEnergy, dOrigForest.BaseCredits, passable: true, dOrigForest.Tags);
        var upgradeSites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        int upgradeSmallIdx = upgradeSites.FindIndex(static s => s.Id == "site.small_city");
        SiteDefinition upgradeOrigSmall = upgradeSites[upgradeSmallIdx];
        upgradeSites[upgradeSmallIdx] = new SiteDefinition(
            upgradeOrigSmall.Id, upgradeOrigSmall.SiteKind, upgradeOrigSmall.DisplayNameKey, upgradeOrigSmall.BuildCostMaterials, upgradeOrigSmall.MaintenanceCredits,
            upgradeOrigSmall.YieldBonus, unlockTechId: DefaultProgressionCatalog.AgricultureNodeId, upgradeOrigSmall.Tags, upgradeOrigSmall.BuildCost,
            upgradeOrigSmall.WorkedTileRadius, upgradeOrigSmall.VisionRadius, upgradeOrigSmall.DefenseBonus, upgradeOrigSmall.BorderTariffBonus, upgradeOrigSmall.IsConcealed, upgradeOrigSmall.IsRestrictedAccess);
        var detourCatalog = new GameContentCatalog(detourBiomes, civSpaceUnits, upgradeSites, GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        var detourDims = new HexMapDimensions(6, 5, wrapsEastWest: false);
        var detourTerrain = Enumerable.Repeat(TerrainKind.Grassland, detourDims.TotalTiles).ToArray();
        HexCoord blockedShortcut = HexCoord.FromOffset(2, 2);
        detourTerrain[detourDims.ResolveAxialIndex(blockedShortcut, out _)] = TerrainKind.Forest;
        var detourRival = new RivalNationState("r.detour", "Detour", "#00AAFF", AiStrategyProfile.Mercantile, detourDims, HexCoord.FromOffset(1, 2));
        detourRival.FogGrid.RevealRadius(HexCoord.FromOffset(1, 2), 4);
        var detourView = new FogFilteredPlanetView(detourDims, detourRival, detourTerrain, contentCatalog: detourCatalog);
        HexPathResult detourPath = detourView.FindRevealedLandPath(HexCoord.FromOffset(1, 2), HexCoord.FromOffset(3, 2), maxSteps: 5);
        Assert.That(detourPath.IsReachable, Is.True);
        Assert.That(detourPath.Steps, Has.Count.EqualTo(3));
        Assert.That(detourPath.TotalCost, Is.EqualTo(3));
        Assert.That(detourPath.Steps, Does.Not.Contain(blockedShortcut));
        Assert.That(detourRival.TryMoveSettlerAlongPath(detourDims, detourTerrain, detourPath.Steps, detourCatalog), Is.True);
        Assert.That(detourRival.Settler.MovementPoints, Is.EqualTo(SettlerUnit.DefaultMaxMovementPoints - 3));
        Assert.That(HexPathfinder.FindLandPath(maxCostDims, maxCostTerrain, HexCoord.FromOffset(2, 1), HexCoord.FromOffset(3, 1), maxSteps: int.MaxValue, contentCatalog: maxCostCatalog).IsReachable, Is.True);

        var upgradeSession = new PlanetTurnSession(
            detourDims,
            detourTerrain,
            new BorderGrid(detourDims),
            HexCoord.FromOffset(1, 2),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100),
            progressionGraph: null,
            worldSeed: WorldSeed.Default,
            contentCatalog: detourCatalog);
        HexCoord outpostCoord = HexCoord.FromOffset(2, 2);
        Assert.That(upgradeSession.TryEstablishSpecializedSite(outpostCoord, SpecializedSiteKind.Outpost), Is.True);
        Assert.That(upgradeSession.TryUpgradeSpecializedSite(outpostCoord), Is.False);
        Assert.That(upgradeSession.TryUnlockProgressionNode(DefaultProgressionCatalog.FireNodeId), Is.True);
        Assert.That(upgradeSession.TryUnlockProgressionNode(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
        Assert.That(upgradeSession.TryUpgradeSpecializedSite(outpostCoord), Is.True);

        // Overriding biome.grassland TerrainType without changing planet.earth_like ID list remaps Grassland,
        // and HasOcean=false / HasAtmosphere=false suppress EarthLike oceans and dynamic weather.
        var remappedBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int grassIdx = remappedBiomes.FindIndex(static b => b.Id == "biome.grassland");
        BiomeDefinition origGrass = remappedBiomes[grassIdx];
        remappedBiomes[grassIdx] = new BiomeDefinition(
            origGrass.Id, TerrainKind.Forest, origGrass.DisplayNameKey,
            origGrass.MovementCost, origGrass.BaseFood, origGrass.BaseMaterials,
            origGrass.BaseEnergy, origGrass.BaseCredits, origGrass.Passable, origGrass.Tags);
        var remappedPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int dryEarthIdx = remappedPlanets.FindIndex(static p => p.Id == "planet.earth_like");
        PlanetArchetypeDefinition dryOrigEarth = remappedPlanets[dryEarthIdx];
        remappedPlanets[dryEarthIdx] = new PlanetArchetypeDefinition(
            dryOrigEarth.Id, dryOrigEarth.PlanetType, dryOrigEarth.DisplayNameKey,
            dryOrigEarth.DefaultWidth, dryOrigEarth.DefaultHeight,
            hasAtmosphere: false, hasOcean: false,
            dryOrigEarth.AllowedBiomeIds, dryOrigEarth.Tags, dryOrigEarth.BodyKind);
        remappedPlanets.Add(new PlanetArchetypeDefinition(
            "planet.exo_custom", PlanetKind.VolcanicToxic, "planet.exo_custom",
            16, 12, true, false, ["biome.volcano", "biome.hills"], ["custom"], PlanetBodyKind.Volcanic));
        // StarSystemGenerator cycles deterministically through >= 8 custom planet archetypes and preserves BodyKind.
        for (int extraIdx = 0; extraIdx < 7; extraIdx++)
        {
            remappedPlanets.Add(new PlanetArchetypeDefinition(
                $"planet.exo_custom_{extraIdx}", PlanetKind.VolcanicToxic, $"planet.exo_custom_{extraIdx}",
                16, 12, true, false, ["biome.volcano", "biome.hills"], ["custom"], PlanetBodyKind.Volcanic));
        }

        var dryEarthCatalog = new GameContentCatalog(
            remappedBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, remappedPlanets);

        var discoveredCustomIds = new HashSet<string>(StringComparer.Ordinal);
        for (ulong sysSeed = 1; sysSeed <= 12; sysSeed++)
        {
            StarSystemMap customSystemMap = StarSystemGenerator.Generate(
                new HexMapDimensions(16, 12, wrapsEastWest: false),
                new WorldSeed(sysSeed),
                contentCatalog: dryEarthCatalog);
            foreach (PlanetDescriptor p in customSystemMap.Planets)
            {
                if (p.ArchetypeId is not null && p.ArchetypeId.StartsWith("planet.exo_custom", StringComparison.Ordinal))
                {
                    discoveredCustomIds.Add(p.ArchetypeId);
                    Assert.That(p.BodyKind, Is.EqualTo(PlanetBodyKind.Volcanic));
                }
            }
        }

        Assert.That(discoveredCustomIds, Does.Contain("planet.exo_custom"));
        Assert.That(discoveredCustomIds.Count, Is.GreaterThanOrEqualTo(6));
        Assert.That(discoveredCustomIds.Any(static id => id.EndsWith("_6", StringComparison.Ordinal) || id.EndsWith("_5", StringComparison.Ordinal)), Is.True);

        // RivalNationState.CalculatePerTurnYield + AiSimulationCoordinator saturate at int.MaxValue without overflowing.
        var maxRivalBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int mrGrassIdx = maxRivalBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        BiomeDefinition mrOrig = maxRivalBiomes[mrGrassIdx];
        maxRivalBiomes[mrGrassIdx] = new BiomeDefinition(
            mrOrig.Id, mrOrig.TerrainType, mrOrig.DisplayNameKey,
            1, baseFood: int.MaxValue, mrOrig.BaseMaterials, mrOrig.BaseEnergy, mrOrig.BaseCredits, true, mrOrig.Tags);
        var maxRivalCatalog = new GameContentCatalog(
            maxRivalBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        var maxRivalSession = new PlanetTurnSession(
            detourDims,
            Enumerable.Repeat(TerrainKind.Grassland, detourDims.TotalTiles).ToArray(),
            new BorderGrid(detourDims),
            HexCoord.FromOffset(0, 0),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            WorldSeed.Default,
            contentCatalog: maxRivalCatalog);
        maxRivalSession.EnableRivalNations(WorldSeed.Default, rivalCount: 1);
        Assert.That(maxRivalSession.RivalNations[0].TryFoundCamp(detourDims), Is.True);
        Assert.That(maxRivalSession.RivalNations[0].CalculatePerTurnYield(
            detourDims,
            Enumerable.Repeat(TerrainKind.Grassland, detourDims.TotalTiles).ToArray(),
            contentCatalog: maxRivalCatalog).Food, Is.EqualTo(int.MaxValue));
        maxRivalSession.EndTurn();
        Assert.That(maxRivalSession.RivalNations[0].ResourceStockpile.Get(ResourceKind.Food), Is.GreaterThanOrEqualTo(int.MaxValue - 100));

        // Terraforming Grassland to catalog-impassable Forest fails to prevent stranding, while impassable Forest blocks SpecializedSiteRegistry placement.
        var terraformSession = new PlanetTurnSession(
            rivalDims,
            Enumerable.Repeat(TerrainKind.Grassland, rivalDims.TotalTiles).ToArray(),
            new BorderGrid(rivalDims),
            HexCoord.FromOffset(1, 2),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100),
            progressionGraph: null,
            WorldSeed.Default,
            contentCatalog: rivalPathCatalog);
        HexCoord terraformCoord = HexCoord.FromOffset(2, 2);
        PlanetaryUnitState? engineer = terraformSession.RecruitUnit(UnitKind.RoadBuilder, terraformCoord);
        Assert.That(engineer, Is.Not.Null);
        Assert.That(terraformSession.CanEstablishSpecializedSite(terraformCoord, SpecializedSiteKind.Outpost), Is.True);
        Assert.That(terraformSession.TryExecuteUnitAction(engineer!.Id, UnitActionKind.Terraform), Is.False);
        Assert.That(terraformSession.GetTerrain(terraformCoord), Is.EqualTo(TerrainKind.Grassland));
        terraformSession.RestoreState(
            turnNumber: 1,
            terraformSession.Stockpile.ToYield(),
            terrainOverrides: [(terraformCoord, TerrainKind.Forest)],
            settlements: [],
            sites: [],
            units: [.. terraformSession.Units],
            unlockedProgressionNodeIds: [],
            improvements: [],
            roadTiles: [],
            weatherCells: []);
        Assert.That(terraformSession.GetTerrain(terraformCoord), Is.EqualTo(TerrainKind.Forest));
        Assert.That(terraformSession.CanEstablishSpecializedSite(terraformCoord, SpecializedSiteKind.Outpost), Is.False);

        PlanetMap dryEarthMap = PlanetMapGenerator.Generate(
            new HexMapDimensions(24, 16, wrapsEastWest: true),
            PlanetKind.EarthLike,
            WorldSeed.Default,
            includeSampleBorder: false,
            contentCatalog: dryEarthCatalog);
        foreach (TerrainKind tile in dryEarthMap.TerrainTiles)
        {
            Assert.That(tile, Is.Not.EqualTo(TerrainKind.Grassland));
            Assert.That(tile.IsWaterTerrain(), Is.False);
        }

        var dryEarthSession = new PlanetTurnSession(
            dryEarthMap.Dimensions,
            dryEarthMap.TerrainTiles.ToArray(),
            dryEarthMap.Borders,
            dryEarthMap.StartingSettlerCoord,
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            worldSeed: WorldSeed.Default,
            bodyKind: PlanetBodyKind.Terrestrial,
            riverTiles: dryEarthMap.RiverTiles.ToArray(),
            contentCatalog: dryEarthCatalog,
            planetArchetypeId: dryEarthMap.PlanetArchetypeId);
        dryEarthSession.EnableWeather(WorldSeed.Default);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(dryEarthSession.HasAtmosphere, Is.False);
            Assert.That(dryEarthSession.IsWeatherEnabled, Is.False);
            Assert.That(dryEarthSession.Weather.CountTotalActive(), Is.EqualTo(0));
            dryEarthSession.EndTurn();
            Assert.That(dryEarthSession.IsWeatherEnabled, Is.False);
            Assert.That(dryEarthSession.Weather.CountTotalActive(), Is.EqualTo(0));
        }

        // CanLaunchSpaceUnit returns false without a spaceport.
        var noSpaceportCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(12, 8, wrapsEastWest: true),
            new HexMapDimensions(12, 12, wrapsEastWest: false),
            new HexMapDimensions(12, 12, wrapsEastWest: false),
            new ResourceStockpile(spaceMetals: 20, fusionFuel: 20, exotics: 20),
            rivalCount: 0,
            contentCatalog: gatedCatalog);
        Assert.That(noSpaceportCampaign.CanLaunchSpaceUnit(SpaceUnitKind.SpaceProbe), Is.False);

        // ResolveRecruitSpawnCoord & CanRecruitUnit branch matrix.
        HexCoord siteSpawn = HexCoord.FromOffset(4, 2);
        var spawnSession = new PlanetTurnSession(
            detourDims,
            detourTerrain,
            new BorderGrid(detourDims),
            HexCoord.FromOffset(1, 2),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100),
            progressionGraph: null,
            WorldSeed.Default,
            contentCatalog: GameContentCatalog.Default);
        PlanetaryUnitState? spawnedWarrior = spawnSession.RecruitUnit(UnitKind.Warrior, HexCoord.FromOffset(3, 2));
        PlanetaryUnitState? rivalUnit = spawnSession.SpawnHostileUnit(UnitKind.Warrior, HexCoord.FromOffset(3, 3), "rival-1");
        Assert.That(spawnSession.ResolveRecruitSpawnCoord(selectedUnit: rivalUnit), Is.EqualTo(HexCoord.FromOffset(1, 2)));
        Assert.That(spawnSession.ResolveRecruitSpawnCoord(selectedUnit: spawnedWarrior), Is.EqualTo(HexCoord.FromOffset(3, 2)));
        Assert.That(spawnSession.TryEstablishSpecializedSite(siteSpawn, SpecializedSiteKind.Outpost), Is.True);
        Assert.That(spawnSession.ResolveRecruitSpawnCoord(HexCoord.FromOffset(0, 0), spawnedWarrior), Is.EqualTo(siteSpawn));
        Assert.That(spawnSession.ResolveRecruitSpawnCoord(siteSpawn), Is.EqualTo(siteSpawn));
        Assert.That(spawnSession.TrySettle(), Is.True);
        Assert.That(spawnSession.ResolveRecruitSpawnCoord(HexCoord.FromOffset(1, 2)), Is.EqualTo(HexCoord.FromOffset(1, 2)));

        var brokeSession = new PlanetTurnSession(
            rivalDims,
            rivalTerrain,
            new BorderGrid(rivalDims),
            rivalStart,
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(),
            progressionGraph: null,
            WorldSeed.Default,
            contentCatalog: rivalPathCatalog);
        Assert.That(brokeSession.CanRecruitUnit(UnitKind.Warrior, HexCoord.FromOffset(-1, -1)), Is.False);
        Assert.That(brokeSession.CanRecruitUnit(UnitKind.Warrior, forestTile), Is.False);
        Assert.That(brokeSession.CanRecruitUnit(UnitKind.Warrior, rivalStart, checkCost: true), Is.False);
        Assert.That(brokeSession.CanRecruitUnit(UnitKind.Warrior, rivalStart, checkCost: false), Is.True);
        Assert.That(brokeSession.RecruitUnitByCatalogId("unit.unknown", rivalStart), Is.Null);
        Assert.That(brokeSession.RecruitUnitByCatalogId("unit.space_probe", rivalStart), Is.Null);
        Assert.That(brokeSession.RecruitUnitByCatalogId("unit.warrior", forestTile), Is.Null);
        Assert.That(brokeSession.RecruitUnitByCatalogId("unit.warrior", rivalStart), Is.Null);
        brokeSession.Sites.UpdateTerrainTile(HexCoord.FromOffset(-1, -1), TerrainKind.Grassland);
        brokeSession.Sites.UpdateTerrainTile(-1, TerrainKind.Grassland);

        // TryTerraformTile updates SpecializedSiteRegistry terrain AND undo restores it; Air/Planet unit is rejected by RecruitUnitByCatalogId.
        var marshBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int marshIdx = marshBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Marsh);
        BiomeDefinition origMarsh = marshBiomes[marshIdx];
        marshBiomes[marshIdx] = new BiomeDefinition(
            origMarsh.Id, origMarsh.TerrainType, origMarsh.DisplayNameKey, 0,
            origMarsh.BaseFood, origMarsh.BaseMaterials, origMarsh.BaseEnergy, origMarsh.BaseCredits, passable: false, origMarsh.Tags);
        var marshCatalog = new GameContentCatalog(marshBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        var marshDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
        var marshTerrain = Enumerable.Repeat(TerrainKind.Grassland, marshDims.TotalTiles).ToArray();
        HexCoord marshCoord = HexCoord.FromOffset(2, 2);
        marshTerrain[marshDims.ResolveAxialIndex(marshCoord, out _)] = TerrainKind.Marsh;
        var marshSession = new PlanetTurnSession(
            marshDims,
            marshTerrain,
            new BorderGrid(marshDims),
            HexCoord.FromOffset(1, 2),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100),
            progressionGraph: null,
            WorldSeed.Default,
            contentCatalog: marshCatalog);
        Assert.That(marshSession.RecruitUnitByCatalogId("unit.turkey.tai_kaan", HexCoord.FromOffset(1, 2)), Is.Null);
        Assert.That(marshSession.CanEstablishSpecializedSite(marshCoord, SpecializedSiteKind.Outpost), Is.False);
        PlanetTurnSessionSnapshot beforeDrain = marshSession.CaptureUndoSnapshot();
        Assert.That(marshSession.TryTerraformTile(marshCoord), Is.True);
        Assert.That(marshSession.CanEstablishSpecializedSite(marshCoord, SpecializedSiteKind.Outpost), Is.True);
        marshSession.RestoreUndoSnapshot(beforeDrain);
        Assert.That(marshSession.CanEstablishSpecializedSite(marshCoord, SpecializedSiteKind.Outpost), Is.False);
    }
}
