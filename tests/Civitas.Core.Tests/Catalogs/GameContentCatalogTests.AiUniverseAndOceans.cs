using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Catalogs;

internal sealed partial class GameContentCatalogTests
{
    [Test]
    public void DryBarrenOverrideAndWetMarsCustomArchetypeHonorHasOceanFlags()
    {
        var planets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int barrenIdx = planets.FindIndex(static p => p.Id == "planet.barren_rock");
        PlanetArchetypeDefinition origBarren = planets[barrenIdx];
        planets[barrenIdx] = new PlanetArchetypeDefinition(
            origBarren.Id,
            origBarren.PlanetType,
            origBarren.DisplayNameKey,
            origBarren.DefaultWidth,
            origBarren.DefaultHeight,
            hasAtmosphere: false,
            hasOcean: false,
            ["biome.ocean", "biome.desert", "biome.hills"],
            origBarren.Tags,
            origBarren.BodyKind);
        planets.Add(new PlanetArchetypeDefinition(
            "planet.terraformed_mars",
            PlanetKind.Mars,
            "enum.planet_kind.Mars",
            16,
            12,
            hasAtmosphere: true,
            hasOcean: true,
            ["biome.ocean", "biome.coast", "biome.desert", "biome.hills"],
            ["wet_mars"],
            PlanetBodyKind.DesertWorld));

        var catalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            planets);

        PlanetMap dryBarren = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 12, wrapsEastWest: true),
            PlanetKind.VolcanicToxic,
            new WorldSeed(42UL),
            bodyKind: PlanetBodyKind.Barren,
            contentCatalog: catalog,
            planetArchetypeId: "planet.barren_rock");

        PlanetMap wetMars = PlanetMapGenerator.Generate(
            new HexMapDimensions(20, 14, wrapsEastWest: true),
            PlanetKind.Mars,
            new WorldSeed(42UL),
            bodyKind: PlanetBodyKind.DesertWorld,
            contentCatalog: catalog,
            planetArchetypeId: "planet.terraformed_mars");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(dryBarren.ToTerrainArray().Any(static t => t.IsWaterTerrain()), Is.False);
            Assert.That(wetMars.ToTerrainArray().Any(static t => t.IsWaterTerrain()), Is.True);
        }
    }

    [Test]
    public void UniverseAndStarSystemStaySynchronizedAndRivalAiRespectsCatalogYieldsAndSettlerStats()
    {
        var biomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int desertIdx = biomes.FindIndex(static b => b.TerrainType == TerrainKind.Desert);
        BiomeDefinition origDesert = biomes[desertIdx];
        biomes[desertIdx] = new BiomeDefinition(
            origDesert.Id, origDesert.TerrainType, origDesert.DisplayNameKey, origDesert.MovementCost,
            baseFood: 9, baseMaterials: 9, baseEnergy: 0, baseCredits: 9, origDesert.Passable, origDesert.Tags);
        int mountainIdx = biomes.FindIndex(static b => b.TerrainType == TerrainKind.Mountain);
        BiomeDefinition origMountain = biomes[mountainIdx];
        biomes[mountainIdx] = new BiomeDefinition(
            origMountain.Id, origMountain.TerrainType, origMountain.DisplayNameKey, 0,
            0, 0, 0, 0, passable: false, origMountain.Tags);

        var units = new List<UnitDefinition>(GameContentCatalog.Default.Units)
        {
            new("unit.rival_fast_settler", UnitKind.Settler, "rival-aurelia", "fast_settler", "enum.unit.Settler", 100, movementPoints: 6, sightRange: 4, attackStrength: 0, defenseStrength: 0, UnitDomain.Land, MapScale.Planet),
        };
        int marsArchIdx = GameContentCatalog.Default.PlanetArchetypes.ToList().FindIndex(static p => p.Id == "planet.mars");
        var planets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        PlanetArchetypeDefinition origMars = planets[marsArchIdx];
        planets[marsArchIdx] = new PlanetArchetypeDefinition(
            origMars.Id, origMars.PlanetType, origMars.DisplayNameKey,
            defaultWidth: 18, defaultHeight: 12,
            origMars.HasAtmosphere, origMars.HasOcean, origMars.AllowedBiomeIds, origMars.Tags, origMars.BodyKind);
        planets.Add(new PlanetArchetypeDefinition(
            "planet.custom_archon",
            PlanetKind.EarthLike,
            "enum.planet_kind.EarthLike",
            defaultWidth: 20,
            defaultHeight: 14,
            hasAtmosphere: true,
            hasOcean: true,
            ["biome.ocean", "biome.grassland", "biome.hills"],
            ["custom"]));

        var catalog = new GameContentCatalog(biomes, units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, planets);

        var campaign = new MultiScaleCampaignSession(
            new WorldSeed(777UL),
            planetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: catalog);

        HexCoord marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        Planet universeMars = campaign.Universe.HomeStarSystem.FindPlanetAt(marsCoord)!;
        Assert.That(universeMars.MapDimensions, Is.EqualTo(new HexMapDimensions(18, 12, wrapsEastWest: true)));
        Assert.That(universeMars.IsMapMaterialized, Is.True);

        // AI coordinator applies catalog Settler MovementPoints & SightRange, and planner uses catalog biome yields.
        var aiDims = new HexMapDimensions(10, 8, wrapsEastWest: false);
        var aiTerrain = Enumerable.Repeat(TerrainKind.Desert, aiDims.TotalTiles).ToArray();
        var ai = AiSimulationCoordinator.CreateForPlanet(aiDims, aiTerrain, new BorderGrid(aiDims), HexCoord.FromOffset(0, 0), new WorldSeed(55UL), rivalCount: 4, contentCatalog: catalog);
        RivalNationState? aureliaRival = ai.Rivals.FirstOrDefault(static r => r.CivilizationId == "rival-aurelia");
        Assert.That(aureliaRival, Is.Not.Null);
        Assert.That(aureliaRival!.Settler.MaxMovementPoints, Is.EqualTo(6));
        Assert.That(aureliaRival.SettlerVisionRadius, Is.EqualTo(4));

        var desertRival = new RivalNationState("rival-aurelia", "Aurelia", "#118833", AiStrategyProfile.Mercantile, aiDims, HexCoord.FromOffset(4, 3));
        var viewWithCatalog = new FogFilteredPlanetView(aiDims, desertRival, aiTerrain, contentCatalog: catalog);
        AiTurnDecision settleWithDesertYield = ExpansionAndEconomyPlanner.PlanPlanet(viewWithCatalog)
            .First(static d => d.ActionKind == AiActionKind.FoundCamp);
        Assert.That(settleWithDesertYield.Reason, Does.Contain("local yield 189"));

        // TrySettle enforces catalog passability when Settler stands on catalog-impassable terrain, and TryResolveUnit rejects incompatible CatalogUnitId.
        var mountainSession = new PlanetTurnSession(
            aiDims,
            Enumerable.Repeat(TerrainKind.Grassland, aiDims.TotalTiles).ToArray(),
            new BorderGrid(aiDims),
            HexCoord.FromOffset(2, 2),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            WorldSeed.Default,
            contentCatalog: catalog);
        mountainSession.RestoreState(
            turnNumber: 1,
            new ResourceYield(),
            terrainOverrides: [(HexCoord.FromOffset(2, 2), TerrainKind.Mountain)],
            settlements: [],
            sites: [],
            units: [mountainSession.Units[0]],
            unlockedProgressionNodeIds: [],
            improvements: [],
            roadTiles: [],
            weatherCells: []);
        Assert.That(mountainSession.TrySettle(), Is.False);

        var tamperedWarrior = new PlanetaryUnitState(
            99, UnitKind.Warrior, HexCoord.FromOffset(1, 1), PlanetaryUnitState.DefaultPlayerCivId,
            4, 4, 2, 2, 100, isFortified: false, isStealthed: false, catalogUnitId: "unit.space_probe");
        Assert.That(GameContentCatalog.TryResolveUnit(catalog, tamperedWarrior, out UnitDefinition? resolvedWarrior), Is.True);
        Assert.That(resolvedWarrior!.Id, Is.EqualTo("unit.warrior"));

        // TryResolveSpaceUnit filters to StarSystem layer; custom 160x128 archetype retains 160x128; BodyKind override takes effect.
        var spaceAndBodyUnits = new List<UnitDefinition>(GameContentCatalog.Default.Units)
        {
            new("unit.galaxy_probe", null, PlanetaryUnitState.DefaultPlayerCivId, "gal_probe", "enum.space_unit.SpaceProbe", 100, 99, 9, 0, 1, UnitDomain.Space, MapScale.Galaxy, spaceUnitType: SpaceUnitKind.SpaceProbe),
        };
        var bodyOverridePlanets = new List<PlanetArchetypeDefinition>(planets);
        int marsOverrideIdx = bodyOverridePlanets.FindIndex(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition origMarsOverride = bodyOverridePlanets[marsOverrideIdx];
        bodyOverridePlanets[marsOverrideIdx] = new PlanetArchetypeDefinition(
            origMarsOverride.Id, origMarsOverride.PlanetType, origMarsOverride.DisplayNameKey,
            origMarsOverride.DefaultWidth, origMarsOverride.DefaultHeight,
            origMarsOverride.HasAtmosphere, origMarsOverride.HasOcean, origMarsOverride.AllowedBiomeIds,
            origMarsOverride.Tags, PlanetBodyKind.Volcanic);
        bodyOverridePlanets.Add(new PlanetArchetypeDefinition(
            "planet.custom_160_128", PlanetKind.EarthLike, "enum.planet_kind.EarthLike",
            160, 128, true, true, ["biome.ocean", "biome.grassland", "biome.hills"]));
        var layerCatalog = new GameContentCatalog(biomes, spaceAndBodyUnits, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, bodyOverridePlanets);

        Assert.That(GameContentCatalog.TryResolveSpaceUnit(layerCatalog, SpaceUnitKind.SpaceProbe, out UnitDefinition? starProbe), Is.True);
        Assert.That(starProbe!.Id, Is.EqualTo("unit.space_probe"));
        Assert.That(GameContentCatalog.ResolveBodyPlanetDimensions(layerCatalog, PlanetKind.EarthLike, PlanetBodyKind.Terrestrial, "planet.custom_160_128", new HexMapDimensions(16, 10, wrapsEastWest: true)), Is.EqualTo(new HexMapDimensions(160, 128, wrapsEastWest: true)));
        Assert.That(GameContentCatalog.ResolveArchetypeAndBodyKind(layerCatalog, PlanetKind.Mars, PlanetBodyKind.DesertWorld, "planet.mars", out string? resolvedMarsId), Is.EqualTo(PlanetBodyKind.Volcanic));
        Assert.That(resolvedMarsId, Is.EqualTo("planet.mars"));

        // EnterUnitFromJumpGate applies Galaxy-layer movement/sight overrides, and PlanetDescriptor.GenerateMap fails closed on unknown custom archetype without catalog.
        var galaxyMap = GalaxyGenerator.Generate(new HexMapDimensions(11, 9, wrapsEastWest: false), WorldSeed.Default);
        var galaxySession = new GalaxyTurnSession(galaxyMap, contentCatalog: layerCatalog);
        var sourceProbe = new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, PlanetaryUnitState.DefaultPlayerCivId, galaxyMap.HomeSystemCoord, 6, 6, 2, MapScale.StarSystem);
        SpaceUnitState enteredGalaxyProbe = galaxySession.EnterUnitFromJumpGate(sourceProbe);
        Assert.That(enteredGalaxyProbe.MaxMovementPoints, Is.EqualTo(99));
        Assert.That(enteredGalaxyProbe.VisionRadius, Is.EqualTo(9));

        var customDescriptor = new PlanetDescriptor(9, "Custom", PlanetKind.EarthLike, HexCoord.FromOffset(1, 1), new WorldSeed(19UL), ArchetypeId: "planet.custom_160_128");
        Assert.Throws<InvalidOperationException>(() => _ = customDescriptor.GenerateMap(new HexMapDimensions(16, 10, wrapsEastWest: true), includeSampleBorder: false));
        Assert.Throws<InvalidOperationException>(() => _ = customDescriptor.GenerateMap(new HexMapDimensions(16, 10, wrapsEastWest: true), includeSampleBorder: false, PlanetBodyKind.Terrestrial, contentCatalog: null));

        // Unmodified built-in catalog preserves Mercury (AridMars + Barren) legacy seed parity identically in direct generation and campaign/universe.
        var mercuryDims = new HexMapDimensions(16, 10, wrapsEastWest: true);
        PlanetMap legacyMercury = PlanetMapGenerator.Generate(mercuryDims, PlanetKind.AridMars, new WorldSeed(17UL), bodyKind: PlanetBodyKind.Barren, contentCatalog: null);
        PlanetMap catalogMercury = PlanetMapGenerator.Generate(mercuryDims, PlanetKind.AridMars, new WorldSeed(17UL), bodyKind: PlanetBodyKind.Barren, contentCatalog: GameContentCatalog.Default);
        Assert.That(catalogMercury.ToTerrainArray(), Is.EqualTo(legacyMercury.ToTerrainArray()));

        var solCampaign = new MultiScaleCampaignSession(
            new WorldSeed(778UL),
            planetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(24, 20, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: GameContentCatalog.Default);
        PlanetDescriptor mercuryDesc = solCampaign.HomeStarSystemSession.Map.Planets.First(static p => p.Name == "Mercury");
        PlanetMap legacyCampaignMercury = mercuryDesc.GenerateMap(solCampaign.HomePlanetSession.Dimensions, includeSampleBorder: false, PlanetBodyKind.Barren, contentCatalog: null);
        Planet universeMercury = solCampaign.Universe.HomeStarSystem.FindPlanetAt(mercuryDesc.SystemCoord)!;
        Assert.That(universeMercury.IsMapMaterialized, Is.False);
        Assert.That(universeMercury.Map.UnderlyingMap.ToTerrainArray(), Is.EqualTo(legacyCampaignMercury.ToTerrainArray()));
        solCampaign.HomeStarSystemSession.Fog.RevealRadius(mercuryDesc.SystemCoord, 0);
        Assert.That(solCampaign.HomeStarSystemSession.TryGetOrCreatePlanetSurface(mercuryDesc.SystemCoord, out ColonizedBody? mercurySurface), Is.True);
        Assert.That(mercurySurface!.Map.ToTerrainArray(), Is.EqualTo(legacyCampaignMercury.ToTerrainArray()));

        // Built-in archetype ID via PlanetDescriptor.GenerateMap without explicit catalog preserves PlanetArchetypeId cleanly.
        var builtInMarsDesc = new PlanetDescriptor(10, "MarsClone", PlanetKind.Mars, HexCoord.FromOffset(2, 2), new WorldSeed(23UL), ArchetypeId: "planet.mars");
        Assert.That(builtInMarsDesc.GenerateMap(mercuryDims, false).PlanetArchetypeId, Is.EqualTo("planet.mars"));
        Assert.That(builtInMarsDesc.GenerateMap(mercuryDims, false, PlanetBodyKind.DesertWorld, contentCatalog: null).PlanetArchetypeId, Is.EqualTo("planet.mars"));

        // Overriding planet.mars without an exact (Mars, DesertWorld) competitor keeps it reachable for Sol Mars descriptors,
        // whereas an exact (PlanetType, BodyKind) match takes precedence over a mismatched-BodyKind canonical override.
        var retypedMarsPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int retypedMarsIdx = retypedMarsPlanets.FindIndex(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition origRetypedMars = retypedMarsPlanets[retypedMarsIdx];
        retypedMarsPlanets[retypedMarsIdx] = new PlanetArchetypeDefinition(
            origRetypedMars.Id, PlanetKind.IceWorld, origRetypedMars.DisplayNameKey, origRetypedMars.DefaultWidth, origRetypedMars.DefaultHeight,
            origRetypedMars.HasAtmosphere, origRetypedMars.HasOcean, origRetypedMars.AllowedBiomeIds, origRetypedMars.Tags, PlanetBodyKind.IceWorld);
        var retypedMarsCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, retypedMarsPlanets);
        Assert.That(GameContentCatalog.ResolvePlanetArchetype(retypedMarsCatalog, PlanetKind.Mars, PlanetBodyKind.DesertWorld, null)?.Id, Is.EqualTo("planet.mars"));

        var swappedPlanets = new List<PlanetArchetypeDefinition>(retypedMarsPlanets);
        int iceWorldIdx = swappedPlanets.FindIndex(static p => p.Id == "planet.ice_world");
        PlanetArchetypeDefinition origIceWorld = swappedPlanets[iceWorldIdx];
        swappedPlanets[iceWorldIdx] = new PlanetArchetypeDefinition(
            origIceWorld.Id, PlanetKind.Mars, origIceWorld.DisplayNameKey, origIceWorld.DefaultWidth, origIceWorld.DefaultHeight,
            origIceWorld.HasAtmosphere, origIceWorld.HasOcean, origIceWorld.AllowedBiomeIds, origIceWorld.Tags, PlanetBodyKind.DesertWorld);
        var swappedCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, swappedPlanets);
        Assert.That(GameContentCatalog.ResolvePlanetArchetype(swappedCatalog, PlanetKind.Mars, PlanetBodyKind.DesertWorld, null)?.Id, Is.EqualTo("planet.ice_world"));

        var barrenMarsPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int bmIdx = barrenMarsPlanets.FindIndex(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition origBm = barrenMarsPlanets[bmIdx];
        barrenMarsPlanets[bmIdx] = new PlanetArchetypeDefinition(
            origBm.Id, origBm.PlanetType, origBm.DisplayNameKey, 18, 12,
            hasAtmosphere: true, hasOcean: false, ["biome.desert", "biome.hills", "biome.mountain"], origBm.Tags, PlanetBodyKind.Barren);
        var barrenMarsCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, barrenMarsPlanets);
        var barrenMarsSol = new MultiScaleCampaignSession(
            new WorldSeed(779UL),
            planetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(24, 20, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: barrenMarsCatalog);
        HexCoord bmCoord = barrenMarsSol.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(barrenMarsSol.Universe.HomeStarSystem.FindPlanetAt(bmCoord)!.Map.UnderlyingMap.PlanetArchetypeId, Is.EqualTo("planet.mars"));
        barrenMarsSol.HomeStarSystemSession.Fog.RevealRadius(bmCoord, 0);
        Assert.That(barrenMarsSol.HomeStarSystemSession.TryGetOrCreatePlanetSurface(bmCoord, out ColonizedBody? bmSurface), Is.True);
        Assert.That(bmSurface!.Map.PlanetArchetypeId, Is.EqualTo("planet.mars"));
        Assert.That(bmSurface.Session.HasAtmosphere, Is.True);

        var lunarImplicitDesc = new PlanetDescriptor(11, "LunaClone", PlanetKind.AridMars, HexCoord.FromOffset(3, 3), new WorldSeed(29UL), BodyKind: null, ArchetypeId: "planet.lunar_moon");
        Assert.That(lunarImplicitDesc.GenerateMap(mercuryDims, false, bodyKind: null, contentCatalog: GameContentCatalog.Default).PlanetArchetypeId, Is.EqualTo("planet.lunar_moon"));

        // CanRecruitUnitByCatalogId supports Turkish Altay MBT variant cleanly.
        Assert.That(mountainSession.CanRecruitUnitByCatalogId("unit.turkey.altay_mbt", HexCoord.FromOffset(1, 1), checkCost: false), Is.True);

        // PlanetMapGenerator fails closed on unknown explicit archetype ID and honors PlanetType override before biome profile lookup.
        Assert.Throws<ArgumentException>(() => _ = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            PlanetKind.Mars,
            new WorldSeed(91UL),
            contentCatalog: layerCatalog,
            planetArchetypeId: "planet.does_not_exist"));

        var marsAsEarthPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int marsEarthIdx = marsAsEarthPlanets.FindIndex(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition origMarsArch = marsAsEarthPlanets[marsEarthIdx];
        marsAsEarthPlanets[marsEarthIdx] = new PlanetArchetypeDefinition(
            origMarsArch.Id,
            PlanetKind.EarthLike,
            origMarsArch.DisplayNameKey,
            origMarsArch.DefaultWidth,
            origMarsArch.DefaultHeight,
            hasAtmosphere: true,
            hasOcean: true,
            ["biome.ocean", "biome.coast", "biome.grassland", "biome.forest", "biome.hills", "biome.plains"],
            origMarsArch.Tags,
            PlanetBodyKind.Terrestrial);
        var marsAsEarthCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            marsAsEarthPlanets);
        PlanetMap marsTransformed = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            PlanetKind.Mars,
            new WorldSeed(42UL),
            contentCatalog: marsAsEarthCatalog,
            planetArchetypeId: "planet.mars");
        Assert.That(marsTransformed.ToTerrainArray().Any(static t => t == TerrainKind.Grassland || t == TerrainKind.Forest), Is.True);

        // Changing only PlanetType on planet.mars while keeping its built-in AllowedBiomeIds still filters out unallowed biomes.
        var marsOnlyTypePlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        marsOnlyTypePlanets[marsEarthIdx] = new PlanetArchetypeDefinition(
            origMarsArch.Id,
            PlanetKind.EarthLike,
            origMarsArch.DisplayNameKey,
            origMarsArch.DefaultWidth,
            origMarsArch.DefaultHeight,
            origMarsArch.HasAtmosphere,
            origMarsArch.HasOcean,
            origMarsArch.AllowedBiomeIds,
            origMarsArch.Tags,
            PlanetBodyKind.Terrestrial);
        var marsOnlyTypeCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            marsOnlyTypePlanets);
        PlanetMap marsFiltered = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            PlanetKind.Mars,
            new WorldSeed(42UL),
            contentCatalog: marsOnlyTypeCatalog,
            planetArchetypeId: "planet.mars");
        Assert.That(marsFiltered.ToTerrainArray().Any(static t => t is TerrainKind.Grassland or TerrainKind.Forest or TerrainKind.Plains or TerrainKind.Tundra), Is.False);

        // Changing planet.earth_like to PlanetType = Mars while retaining HasOcean = true still produces water oceans.
        var earthAsMarsPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int eIdx = earthAsMarsPlanets.FindIndex(static p => p.Id == "planet.earth_like");
        PlanetArchetypeDefinition origEarthArch = earthAsMarsPlanets[eIdx];
        earthAsMarsPlanets[eIdx] = new PlanetArchetypeDefinition(
            origEarthArch.Id, PlanetKind.Mars, origEarthArch.DisplayNameKey, origEarthArch.DefaultWidth, origEarthArch.DefaultHeight,
            origEarthArch.HasAtmosphere, hasOcean: true, origEarthArch.AllowedBiomeIds, origEarthArch.Tags, origEarthArch.BodyKind);
        var earthAsMarsCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, earthAsMarsPlanets);
        PlanetMap earthAsMars = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true), PlanetKind.Mars, new WorldSeed(42UL),
            contentCatalog: earthAsMarsCatalog, planetArchetypeId: "planet.earth_like");
        Assert.That(earthAsMars.ToTerrainArray().Any(static t => t.IsWaterTerrain()), Is.True);

        // Changing only planet.lunar_moon BodyKind to Volcanic strictly filters out Snow and Glacier outside lunar allowlist.
        var volcanicMoonPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int moonIdx = volcanicMoonPlanets.FindIndex(static p => p.Id == "planet.lunar_moon");
        PlanetArchetypeDefinition origMoon = volcanicMoonPlanets[moonIdx];
        volcanicMoonPlanets[moonIdx] = new PlanetArchetypeDefinition(
            origMoon.Id, origMoon.PlanetType, origMoon.DisplayNameKey, origMoon.DefaultWidth, origMoon.DefaultHeight,
            hasAtmosphere: true, origMoon.HasOcean, origMoon.AllowedBiomeIds, origMoon.Tags, PlanetBodyKind.Volcanic);
        var volcanicMoonCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, volcanicMoonPlanets);
        PlanetMap volcanicMoon = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true), PlanetKind.AridMars, new WorldSeed(42UL),
            contentCatalog: volcanicMoonCatalog, planetArchetypeId: "planet.lunar_moon");
        Assert.That(volcanicMoon.ToTerrainArray().Any(static t => t is TerrainKind.Snow or TerrainKind.Glacier), Is.False);

        // RoadBuilder cannot terraform Grassland into Forest when biome.forest is catalog-impassable.
        var impassableForestBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int fIdx = impassableForestBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Forest);
        BiomeDefinition origForest = impassableForestBiomes[fIdx];
        impassableForestBiomes[fIdx] = new BiomeDefinition(
            origForest.Id, origForest.TerrainType, origForest.DisplayNameKey, 0, 0, 0, 0, 0, passable: false, origForest.Tags);
        var impassableForestCatalog = new GameContentCatalog(
            impassableForestBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        var smallDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
        var tfSession = new PlanetTurnSession(
            smallDims, Enumerable.Repeat(TerrainKind.Grassland, smallDims.TotalTiles).ToArray(),
            new BorderGrid(smallDims), HexCoord.FromOffset(1, 1), SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null, initialStockpile: new ResourceStockpile(materials: 20, credits: 20),
            progressionGraph: null, WorldSeed.Default, contentCatalog: impassableForestCatalog);
        PlanetaryUnitState? rb = tfSession.RecruitUnit(UnitKind.RoadBuilder, HexCoord.FromOffset(2, 1));
        Assert.That(rb, Is.Not.Null);
        Assert.That(tfSession.CanTerraformTile(HexCoord.FromOffset(2, 1)), Is.False);
        Assert.That(tfSession.TryTerraformTile(HexCoord.FromOffset(2, 1)), Is.False);
        Assert.That(tfSession.TryExecuteUnitAction(rb!.Id, UnitActionKind.Terraform, HexCoord.FromOffset(2, 1)), Is.False);
        Assert.That(tfSession.GetTerrain(HexCoord.FromOffset(2, 1)), Is.EqualTo(TerrainKind.Grassland));

        // BodyKind = Moon override on planet.earth_like retains oceans when HasOcean = true.
        var moonEarthPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        moonEarthPlanets[eIdx] = new PlanetArchetypeDefinition(
            origEarthArch.Id, origEarthArch.PlanetType, origEarthArch.DisplayNameKey, origEarthArch.DefaultWidth, origEarthArch.DefaultHeight,
            origEarthArch.HasAtmosphere, hasOcean: true, origEarthArch.AllowedBiomeIds, origEarthArch.Tags, PlanetBodyKind.Moon);
        var moonEarthCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, moonEarthPlanets);
        PlanetMap moonEarth = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true), PlanetKind.EarthLike, new WorldSeed(42UL),
            contentCatalog: moonEarthCatalog, planetArchetypeId: "planet.earth_like");
        Assert.That(moonEarth.ToTerrainArray().Any(static t => t.IsWaterTerrain()), Is.True);

        // Replacing a default biome ID with a same-terrain custom ID on planet.ice_world still enforces strict allowlist filtering.
        var customSnowBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes)
        {
            new("biome.custom_snow", TerrainKind.Snow, "enum.terrain.Snow", 2, 0, 0, 0, 0, true),
        };
        var customIcePlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int iIdx = customIcePlanets.FindIndex(static p => p.Id == "planet.ice_world");
        PlanetArchetypeDefinition origIce = customIcePlanets[iIdx];
        customIcePlanets[iIdx] = new PlanetArchetypeDefinition(
            origIce.Id, origIce.PlanetType, origIce.DisplayNameKey, origIce.DefaultWidth, origIce.DefaultHeight,
            origIce.HasAtmosphere, origIce.HasOcean,
            [.. origIce.AllowedBiomeIds.Select(static id => id == "biome.snow" ? "biome.custom_snow" : id)],
            origIce.Tags, origIce.BodyKind);
        var customIceCatalog = new GameContentCatalog(
            customSnowBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, customIcePlanets);
        PlanetMap customIceMap = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true), PlanetKind.IceWorld, new WorldSeed(42UL),
            contentCatalog: customIceCatalog, planetArchetypeId: "planet.ice_world");
        Assert.That(customIceMap.ToTerrainArray().Any(static t => t == TerrainKind.Grassland), Is.False);

        // Proportional StarSystem <-> Galaxy jump-gate transfer preserves spent MP without restoring spent movement on round trips.
        var damagedStarProbe = new SpaceUnitState(2, SpaceUnitKind.SpaceProbe, PlanetaryUnitState.DefaultPlayerCivId, galaxyMap.HomeSystemCoord, movementPoints: 4, maxMovementPoints: 6, visionRadius: 2, MapScale.StarSystem);
        SpaceUnitState jumpedOut = galaxySession.EnterUnitFromJumpGate(damagedStarProbe);
        Assert.That(jumpedOut.MaxMovementPoints, Is.EqualTo(99));
        Assert.That(jumpedOut.MovementPoints, Is.EqualTo(66));

        var starMap = StarSystemGenerator.Generate(new HexMapDimensions(12, 10, wrapsEastWest: false), WorldSeed.Default);
        var starSession = new StarSystemTurnSession(starMap, contentCatalog: layerCatalog);
        SpaceUnitState returnedIn = starSession.ReceiveTransferredUnit(jumpedOut, starMap.EarthCoord);
        Assert.That(returnedIn.MaxMovementPoints, Is.EqualTo(6));
        Assert.That(returnedIn.MovementPoints, Is.EqualTo(4));
        Assert.That(returnedIn.VisionRadius, Is.EqualTo(2));

        // Exhausted or heavily spent unit moving through a lower-cap layer stays bounded and never recovers spent MP on return.
        var capUnits = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int gProbeIdx = capUnits.FindIndex(static u => u.Id == "unit.space_probe");
        capUnits[gProbeIdx] = new UnitDefinition("unit.space_probe", null, null, null, "enum.space_unit.SpaceProbe", 100, 10, 2, 0, 1, UnitDomain.Space, MapScale.StarSystem, spaceUnitType: SpaceUnitKind.SpaceProbe);
        capUnits.Add(new UnitDefinition("unit.galaxy_probe_tight", null, null, null, "enum.space_unit.SpaceProbe", 100, 3, 2, 0, 1, UnitDomain.Space, MapScale.Galaxy, spaceUnitType: SpaceUnitKind.SpaceProbe));
        var tightCapCatalog = new GameContentCatalog(GameContentCatalog.Default.Biomes, capUnits, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        var tightGalaxy = new GalaxyTurnSession(galaxyMap, contentCatalog: tightCapCatalog);
        var tightStar = new StarSystemTurnSession(starMap, contentCatalog: tightCapCatalog);
        var nearlySpent = new SpaceUnitState(3, SpaceUnitKind.SpaceProbe, PlanetaryUnitState.DefaultPlayerCivId, galaxyMap.HomeSystemCoord, movementPoints: 3, maxMovementPoints: 10, visionRadius: 2, MapScale.StarSystem);
        SpaceUnitState enteredTight = tightGalaxy.EnterUnitFromJumpGate(nearlySpent);
        Assert.That(enteredTight.MovementPoints, Is.EqualTo(0));
        SpaceUnitState returnedTight = tightStar.ReceiveTransferredUnit(enteredTight, starMap.EarthCoord);
        Assert.That(returnedTight.MovementPoints, Is.EqualTo(0));

        // Transfer fallback when destination catalog lacks a matching layer SpaceUnitDefinition preserves source stats.
        var emptyUnitsCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            [new("unit.settler", UnitKind.Settler, null, null, "enum.unit.Settler", 100, 24, 2, 0, 0, UnitDomain.Land, MapScale.Planet)],
            [],
            [],
            []);
        var fallbackStarSession = new StarSystemTurnSession(starMap, contentCatalog: emptyUnitsCatalog);
        SpaceUnitState fallbackTransferred = fallbackStarSession.ReceiveTransferredUnit(jumpedOut, starMap.EarthCoord);
        Assert.That(fallbackTransferred.MaxMovementPoints, Is.EqualTo(99));
        Assert.That(fallbackTransferred.VisionRadius, Is.EqualTo(9));

        // Helper fallback & null/empty branch coverage.
        Assert.That(GameContentCatalog.IsTerrainPassable(null, TerrainKind.Grassland), Is.True);
        Assert.That(GameContentCatalog.GetTerrainMovementCost(null, TerrainKind.Hills), Is.EqualTo(TerrainKind.Hills.GetMovementCost()));
        var fallbackDims = new HexMapDimensions(16, 10, wrapsEastWest: true);
        Assert.That(GameContentCatalog.ResolveBodyPlanetDimensions(null, PlanetKind.Mars, null, null, fallbackDims), Is.EqualTo(fallbackDims));
        Assert.That(GameContentCatalog.ResolveBodyPlanetDimensions(emptyUnitsCatalog, PlanetKind.Mars, null, null, fallbackDims), Is.EqualTo(fallbackDims));
        Assert.That(GameContentCatalog.ResolveArchetypeAndBodyKind(emptyUnitsCatalog, PlanetKind.Mars, PlanetBodyKind.DesertWorld, null, out string? missingArchId), Is.EqualTo(PlanetBodyKind.DesertWorld));
        Assert.That(missingArchId, Is.Null);
        Assert.That(GameContentCatalog.Default.TryGetUnitByArchetype("infantry", "  ", out UnitDefinition? defaultInfantry), Is.True);
        Assert.That(defaultInfantry!.Id, Is.EqualTo("unit.warrior"));

        // Validator + ValidationException edge branches (blank id+displayNameKey, dry planet with only impassable land).
        GameContentCatalogValidationException ex = Assert.Throws<GameContentCatalogValidationException>(() => _ = new GameContentCatalog(
            [new("biome.mtn", TerrainKind.Mountain, "enum.terrain.Mountain", 0, 0, 0, 0, 0, passable: false)],
            [],
            [],
            [],
            [
                new("", PlanetKind.EarthLike, " ", 16, 10, true, true, ["biome.mtn"]),
                new("planet.dry_impassable", PlanetKind.Mars, "enum.planet_kind.Mars", 16, 10, false, false, ["biome.mtn"]),
            ]))!;
        Assert.That(ex.Errors.Any(static e => e.Contains("Dry planets require passable land", StringComparison.Ordinal)), Is.True);
        Assert.That(new GameContentCatalogValidationException(" ").Errors, Is.Empty);
        Assert.That(new GameContentCatalogValidationException([]).Message, Does.Contain("validation failed"));

        // Minimal Complete catalog lacking planet.lunar_moon or AridMars (or having an atmospheric AridMars DesertWorld)
        // still opens Luna cleanly AND keeps Luna airless without inheriting EarthLike/AridMars weather.
        var minimalMoonlessCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            [
                GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.earth_like"),
                GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.arid_mars"),
            ]);
        var minimalStarSession = new StarSystemTurnSession(starMap, contentCatalog: minimalMoonlessCatalog);
        minimalStarSession.Fog.RevealRadius(starMap.MoonCoord, 0);
        Assert.That(minimalStarSession.TryGetOrCreatePlanetSurface(starMap.MoonCoord, out ColonizedBody? moonBody), Is.True);
        Assert.That(moonBody!.Session.IsWeatherEnabled, Is.False);
        Assert.That(moonBody.Session.HasAtmosphere, Is.False);
        Assert.That(GameContentCatalog.ResolvePlanetArchetype(minimalMoonlessCatalog, PlanetKind.AridMars, PlanetBodyKind.Moon, null), Is.Null);

        // Even when planet.arid_mars overrides its BodyKind to IceWorld (with planet.lunar_moon absent), Luna does not inherit it.
        PlanetArchetypeDefinition origAridMars = GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.arid_mars");
        var overriddenAridMoonlessCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            [
                new(
                    origAridMars.Id,
                    origAridMars.PlanetType,
                    origAridMars.DisplayNameKey,
                    origAridMars.DefaultWidth,
                    origAridMars.DefaultHeight,
                    hasAtmosphere: true,
                    origAridMars.HasOcean,
                    origAridMars.AllowedBiomeIds,
                    origAridMars.Tags,
                    PlanetBodyKind.IceWorld),
            ]);
        Assert.That(GameContentCatalog.ResolvePlanetArchetype(overriddenAridMoonlessCatalog, PlanetKind.AridMars, PlanetBodyKind.Moon, null), Is.Null);

        // Overriding planet.barren_rock to Volcanic does not allow implicit Barren lookups to return Volcanic instead of Barren.
        PlanetArchetypeDefinition origBarrenRock = GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.barren_rock");
        var overriddenBarrenCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            [
                new(
                    origBarrenRock.Id,
                    origBarrenRock.PlanetType,
                    origBarrenRock.DisplayNameKey,
                    origBarrenRock.DefaultWidth,
                    origBarrenRock.DefaultHeight,
                    hasAtmosphere: true,
                    origBarrenRock.HasOcean,
                    origBarrenRock.AllowedBiomeIds,
                    origBarrenRock.Tags,
                    PlanetBodyKind.Volcanic),
            ]);
        Assert.That(GameContentCatalog.ResolvePlanetArchetype(overriddenBarrenCatalog, PlanetKind.AridMars, PlanetBodyKind.Barren, null), Is.Null);

        // Exploration POI placement obeys catalog passability (blocks Grassland POIs when Grassland is impassable, allows passable Mountains).
        var poiBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int poiMtnIdx = poiBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Mountain);
        BiomeDefinition poiOrigMtn = poiBiomes[poiMtnIdx];
        poiBiomes[poiMtnIdx] = new BiomeDefinition(poiOrigMtn.Id, poiOrigMtn.TerrainType, poiOrigMtn.DisplayNameKey, 2, poiOrigMtn.BaseFood, poiOrigMtn.BaseMaterials, poiOrigMtn.BaseEnergy, poiOrigMtn.BaseCredits, passable: true, poiOrigMtn.Tags);
        int poiGrassIdx = poiBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        BiomeDefinition poiOrigGrass = poiBiomes[poiGrassIdx];
        poiBiomes[poiGrassIdx] = new BiomeDefinition(poiOrigGrass.Id, poiOrigGrass.TerrainType, poiOrigGrass.DisplayNameKey, 0, poiOrigGrass.BaseFood, poiOrigGrass.BaseMaterials, poiOrigGrass.BaseEnergy, poiOrigGrass.BaseCredits, passable: false, poiOrigGrass.Tags);
        var poiCatalog = new GameContentCatalog(poiBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        PlanetMap poiMap = PlanetMapGenerator.Generate(new HexMapDimensions(24, 18, wrapsEastWest: true), PlanetKind.EarthLike, new WorldSeed(91UL), contentCatalog: poiCatalog);
        for (int r = 0; r < poiMap.Dimensions.Height; r++)
        {
            for (int c = 0; c < poiMap.Dimensions.Width; c++)
            {
                if (poiMap.GetResourceDeposit(c, r) is { Flavor: ResourceDepositFlavor.AncientRuins or ResourceDepositFlavor.AncientTreasure })
                {
                    Assert.That(poiMap.GetTerrain(c, r), Is.Not.EqualTo(TerrainKind.Grassland));
                }
            }
        }

        // StarSystemTurnSession keeps Luna airless Moon when planet.lunar_moon was overridden to Volcanic.
        var volcanicLunaStar = new StarSystemTurnSession(starMap, contentCatalog: volcanicMoonCatalog);
        volcanicLunaStar.Fog.RevealRadius(starMap.MoonCoord, 0);
        Assert.That(volcanicLunaStar.TryGetOrCreatePlanetSurface(starMap.MoonCoord, out ColonizedBody? volcanicGuardMoon), Is.True);
        Assert.That(volcanicGuardMoon!.Session.BodyKind, Is.EqualTo(PlanetBodyKind.Moon));
        Assert.That(volcanicGuardMoon.Session.IsWeatherEnabled, Is.False);

        // Typed TechDefinition omitting prerequisiteTechIds preserves baseline tech_agriculture, whereas [] clears it.
        var omittedTechList = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int wIdx = omittedTechList.FindIndex(static t => t.Id == DefaultProgressionCatalog.WritingNodeId);
        omittedTechList[wIdx] = new TechDefinition(DefaultProgressionCatalog.WritingNodeId, "tech.writing", ProgressionEra.Ancient, 25);
        Assert.That(omittedTechList[wIdx].HasExplicitPrerequisiteTechIds, Is.False);
        var omittedTypedCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            omittedTechList, GameContentCatalog.Default.PlanetArchetypes);
        var omittedProg = new ProgressionState(PlanetTurnSession.BuildProgressionGraph(omittedTypedCatalog), new ResourceStockpile(credits: 100));
        Assert.That(omittedProg.EvaluateNode(DefaultProgressionCatalog.WritingNodeId), Is.EqualTo(ProgressionNodeStatus.LockedMissingPrerequisites));

        omittedTechList[wIdx] = new TechDefinition(DefaultProgressionCatalog.WritingNodeId, "tech.writing", ProgressionEra.Ancient, 25, []);
        Assert.That(omittedTechList[wIdx].HasExplicitPrerequisiteTechIds, Is.True);
        var clearedTypedCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            omittedTechList, GameContentCatalog.Default.PlanetArchetypes);
        var clearedProg = new ProgressionState(PlanetTurnSession.BuildProgressionGraph(clearedTypedCatalog), new ResourceStockpile(credits: 100));
        Assert.That(clearedProg.EvaluateNode(DefaultProgressionCatalog.WritingNodeId), Is.EqualTo(ProgressionNodeStatus.Available));

        // Overriding planet.arid_mars to Volcanic does not reclassify Jupiter/Saturn GasGiant planets.
        var volcanicAridPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int aridIdx = volcanicAridPlanets.FindIndex(static p => p.Id == "planet.arid_mars");
        PlanetArchetypeDefinition origArid = volcanicAridPlanets[aridIdx];
        volcanicAridPlanets[aridIdx] = new PlanetArchetypeDefinition(
            origArid.Id, origArid.PlanetType, origArid.DisplayNameKey, origArid.DefaultWidth, origArid.DefaultHeight,
            origArid.HasAtmosphere, origArid.HasOcean, origArid.AllowedBiomeIds, origArid.Tags, PlanetBodyKind.Volcanic);
        var volcanicAridCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, volcanicAridPlanets);
        Assert.That(GameContentCatalog.ResolvePlanetArchetype(volcanicAridCatalog, PlanetKind.AridMars, PlanetBodyKind.GasGiant, null), Is.Null);
        var gasCampaign = new MultiScaleCampaignSession(
            new WorldSeed(780UL),
            planetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(24, 20, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: volcanicAridCatalog);
        PlanetDescriptor jupiterDesc = gasCampaign.HomeStarSystemSession.Map.Planets.First(static p => p.Name == "Jupiter");
        Assert.That(gasCampaign.Universe.HomeStarSystem.FindPlanetAt(jupiterDesc.SystemCoord)!.BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));

        // Validator cycle check aligns with BuildMergedTechPrerequisites when omitted prerequisites inherit baseline edges.
        var cyclicOmittedTechs = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int agCycIdx = cyclicOmittedTechs.FindIndex(static t => t.Id == DefaultProgressionCatalog.AgricultureNodeId);
        int wrCycIdx = cyclicOmittedTechs.FindIndex(static t => t.Id == DefaultProgressionCatalog.WritingNodeId);
        cyclicOmittedTechs[agCycIdx] = new TechDefinition(DefaultProgressionCatalog.AgricultureNodeId, "tech.agriculture", ProgressionEra.Ancient, 8, [DefaultProgressionCatalog.WritingNodeId]);
        cyclicOmittedTechs[wrCycIdx] = new TechDefinition(DefaultProgressionCatalog.WritingNodeId, "tech.writing", ProgressionEra.Ancient, 12);
        GameContentCatalogValidationException cycEx = Assert.Throws<GameContentCatalogValidationException>(() => _ = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            cyclicOmittedTechs, GameContentCatalog.Default.PlanetArchetypes))!;
        Assert.That(cycEx.Errors, Has.Some.Contains("Cyclic technology prerequisite detected"));

        // HexField.IsPassableForCatalog mirrors catalog passability.
        var mtnField = new HexField(HexCoord.FromOffset(0, 0), TerrainKind.Mountain, TerrainVariant.Standard);
        Assert.That(mtnField.IsPassableForCatalog(poiCatalog), Is.True);
        Assert.That(mtnField.IsPassableForCatalog(GameContentCatalog.Default), Is.False);

        // MergeWithDefaults custom GasGiant archetype (matching PlanetKind.AridMars + BodyKind.GasGiant) is resolved for Jupiter/Saturn.
        var gasGiantPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes)
        {
            new(
                "planet.sol_gas_giant",
                PlanetKind.AridMars,
                "Gas Giant",
                120,
                80,
                hasAtmosphere: true,
                hasOcean: false,
                ["biome.desert", "biome.hills", "biome.mountain"],
                ["gas_giant"],
                PlanetBodyKind.GasGiant),
        };
        var gasGiantCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, gasGiantPlanets);
        PlanetArchetypeDefinition? resolvedGas = GameContentCatalog.ResolvePlanetArchetype(
            gasGiantCatalog, PlanetKind.AridMars, PlanetBodyKind.GasGiant, null);
        Assert.That(resolvedGas, Is.Not.Null);
        Assert.That(resolvedGas!.Id, Is.EqualTo("planet.sol_gas_giant"));
        Assert.That(resolvedGas.DefaultWidth, Is.EqualTo(120));

        // Overriding planet.arid_mars to GasGiant while adding a separate AridMars/DesertWorld archetype routes each body kind accurately.
        var splitAridPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int splitAridIdx = splitAridPlanets.FindIndex(static p => p.Id == "planet.arid_mars");
        PlanetArchetypeDefinition origSplitArid = splitAridPlanets[splitAridIdx];
        splitAridPlanets[splitAridIdx] = new PlanetArchetypeDefinition(
            origSplitArid.Id, PlanetKind.AridMars, origSplitArid.DisplayNameKey, origSplitArid.DefaultWidth, origSplitArid.DefaultHeight,
            origSplitArid.HasAtmosphere, origSplitArid.HasOcean, origSplitArid.AllowedBiomeIds, origSplitArid.Tags, PlanetBodyKind.GasGiant);
        splitAridPlanets.Add(new PlanetArchetypeDefinition(
            "planet.custom_arid_desert",
            PlanetKind.AridMars,
            "Custom Arid Desert",
            28,
            18,
            hasAtmosphere: true,
            hasOcean: false,
            ["biome.desert", "biome.hills", "biome.mountain"],
            ["desert"],
            PlanetBodyKind.DesertWorld));
        var splitAridCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, splitAridPlanets);
        Assert.That(GameContentCatalog.ResolvePlanetArchetype(splitAridCatalog, PlanetKind.AridMars, PlanetBodyKind.DesertWorld, null)?.Id, Is.EqualTo("planet.custom_arid_desert"));
        Assert.That(GameContentCatalog.ResolvePlanetArchetype(splitAridCatalog, PlanetKind.AridMars, PlanetBodyKind.GasGiant, null)?.Id, Is.EqualTo("planet.arid_mars"));

        // Opening Jupiter (GasGiant) without a GasGiant archetype succeeds even when all AridMars terrains are globally impassable
        // as long as another global land biome (e.g., Grassland) remains passable.
        var restrictedGlobalBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        for (int i = 0; i < restrictedGlobalBiomes.Count; i++)
        {
            BiomeDefinition b = restrictedGlobalBiomes[i];
            if (b.TerrainType is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Oasis or TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.Snow or TerrainKind.Glacier or TerrainKind.Volcano)
            {
                restrictedGlobalBiomes[i] = new BiomeDefinition(b.Id, b.TerrainType, b.DisplayNameKey, 0, b.BaseFood, b.BaseMaterials, b.BaseEnergy, b.BaseCredits, passable: false, b.Tags);
            }
        }

        var restrictedGasPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        restrictedGlobalBiomes.Add(new BiomeDefinition("biome.desert_open", TerrainKind.Desert, "k.do", 1, 0, 1, 0, 0, passable: true));
        for (int i = 0; i < restrictedGasPlanets.Count; i++)
        {
            PlanetArchetypeDefinition p = restrictedGasPlanets[i];
            if (p.Id is "planet.arid_mars" or "planet.mars" or "planet.lunar_moon" or "planet.barren_rock"
                or "planet.lava_world" or "planet.volcanic_moon" or "planet.basalt_moon" or "planet.desert_moon")
            {
                restrictedGasPlanets[i] = new PlanetArchetypeDefinition(
                    p.Id, p.PlanetType, p.DisplayNameKey, p.DefaultWidth, p.DefaultHeight,
                    p.HasAtmosphere, p.HasOcean, ["biome.desert_open"], p.Tags, p.BodyKind);
            }
        }
        var restrictedGasCatalog = new GameContentCatalog(
            restrictedGlobalBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, restrictedGasPlanets);
        var restrictedGasCampaign = new MultiScaleCampaignSession(
            new WorldSeed(781UL),
            planetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(24, 20, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: restrictedGasCatalog);
        PlanetDescriptor restrictedJup = restrictedGasCampaign.HomeStarSystemSession.Map.Planets.First(static p => p.Name == "Jupiter");
        restrictedGasCampaign.HomeStarSystemSession.Fog.RevealRadius(restrictedJup.SystemCoord, 0);
        Assert.That(restrictedGasCampaign.HomeStarSystemSession.TryGetOrCreatePlanetSurface(restrictedJup.SystemCoord, out ColonizedBody? jupSurface), Is.True);
        Assert.That(
            GameContentCatalog.IsTerrainPassable(
                restrictedGasCatalog,
                jupSurface!.Map.GetTerrain(jupSurface.Map.StartingSettlerCoord)),
            Is.True);

        // Passable Ocean/Coast never suppress unscoped land fallback on Jupiter when only Jungle is globally passable.
        var oceanJungleBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        for (int i = 0; i < oceanJungleBiomes.Count; i++)
        {
            BiomeDefinition b = oceanJungleBiomes[i];
            if (b.TerrainType is TerrainKind.Ocean or TerrainKind.Coast or TerrainKind.Jungle)
            {
                oceanJungleBiomes[i] = new BiomeDefinition(b.Id, b.TerrainType, b.DisplayNameKey, 1, b.BaseFood, b.BaseMaterials, b.BaseEnergy, b.BaseCredits, passable: true, b.Tags);
            }
            else if (!b.TerrainType.IsWaterTerrain())
            {
                oceanJungleBiomes[i] = new BiomeDefinition(b.Id, b.TerrainType, b.DisplayNameKey, 0, b.BaseFood, b.BaseMaterials, b.BaseEnergy, b.BaseCredits, passable: false, b.Tags);
            }
        }

        oceanJungleBiomes.Add(new BiomeDefinition("biome.desert_land_open", TerrainKind.Desert, "k.dlo", 1, 0, 1, 0, 0, passable: true));
        var oceanJunglePlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        for (int i = 0; i < oceanJunglePlanets.Count; i++)
        {
            PlanetArchetypeDefinition p = oceanJunglePlanets[i];
            if (p.Id is "planet.arid_mars" or "planet.mars" or "planet.lunar_moon" or "planet.barren_rock" or "planet.ice_world" or "planet.volcanic_toxic"
                or "planet.lava_world" or "planet.crystal_world" or "planet.cryo_world" or "planet.gas_giant" or "planet.ringed_ice_giant"
                or "planet.ice_moon" or "planet.volcanic_moon" or "planet.basalt_moon" or "planet.desert_moon")
            {
                oceanJunglePlanets[i] = new PlanetArchetypeDefinition(
                    p.Id, p.PlanetType, p.DisplayNameKey, p.DefaultWidth, p.DefaultHeight,
                    p.HasAtmosphere, p.HasOcean, ["biome.desert_land_open"], p.Tags, p.BodyKind);
            }
        }

        var oceanJungleCatalog = new GameContentCatalog(
            oceanJungleBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, oceanJunglePlanets);
        PlanetMap oceanJungleJupiter = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            PlanetKind.AridMars,
            new WorldSeed(782UL),
            bodyKind: PlanetBodyKind.GasGiant,
            contentCatalog: oceanJungleCatalog);
        TerrainKind jupSettlerTerrain = oceanJungleJupiter.GetTerrain(oceanJungleJupiter.StartingSettlerCoord);
        Assert.That(jupSettlerTerrain.IsWaterTerrain(), Is.False);
        Assert.That(GameContentCatalog.IsTerrainPassable(oceanJungleCatalog, jupSettlerTerrain), Is.True);

        // ResolveEarthPlanetDimensions resolves exact (EarthLike, Terrestrial) dimensions when planet.earth_like changes BodyKind.
        var splitEarthPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int earthDimIdx = splitEarthPlanets.FindIndex(static p => p.Id == "planet.earth_like");
        PlanetArchetypeDefinition origEarthDim = splitEarthPlanets[earthDimIdx];
        splitEarthPlanets[earthDimIdx] = new PlanetArchetypeDefinition(
            origEarthDim.Id, PlanetKind.EarthLike, origEarthDim.DisplayNameKey, 120, 100,
            origEarthDim.HasAtmosphere, origEarthDim.HasOcean, origEarthDim.AllowedBiomeIds, origEarthDim.Tags, PlanetBodyKind.Volcanic);
        splitEarthPlanets.Add(new PlanetArchetypeDefinition(
            "planet.custom_earth", PlanetKind.EarthLike, "Custom Earth", 80, 64,
            hasAtmosphere: true, hasOcean: true, origEarthDim.AllowedBiomeIds, origEarthDim.Tags, PlanetBodyKind.Terrestrial));
        var splitEarthCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, splitEarthPlanets);
        HexMapDimensions resolvedEarthDims = GameContentCatalog.ResolveEarthPlanetDimensions(
            splitEarthCatalog, new HexMapDimensions(30, 18, wrapsEastWest: true), overrideOnlyWhenCustom: true);
        Assert.That(resolvedEarthDims.Width, Is.EqualTo(80));
        Assert.That(resolvedEarthDims.Height, Is.EqualTo(64));

        // Wet Moon archetype with passable Ocean + Volcano places Settler on Volcano land even when Moon's default land tiles are impassable.
        var wetMoonBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        for (int i = 0; i < wetMoonBiomes.Count; i++)
        {
            BiomeDefinition b = wetMoonBiomes[i];
            if (b.TerrainType == TerrainKind.Ocean)
            {
                wetMoonBiomes[i] = new BiomeDefinition(b.Id, b.TerrainType, b.DisplayNameKey, 1, b.BaseFood, b.BaseMaterials, b.BaseEnergy, b.BaseCredits, passable: true, b.Tags);
            }
            else if (b.TerrainType == TerrainKind.Volcano)
            {
                wetMoonBiomes[i] = new BiomeDefinition(b.Id, b.TerrainType, b.DisplayNameKey, 1, b.BaseFood, b.BaseMaterials, b.BaseEnergy, b.BaseCredits, passable: true, b.Tags);
            }
            else if (b.TerrainType is TerrainKind.Desert or TerrainKind.Plains or TerrainKind.Hills or TerrainKind.Mountain)
            {
                wetMoonBiomes[i] = new BiomeDefinition(b.Id, b.TerrainType, b.DisplayNameKey, 0, b.BaseFood, b.BaseMaterials, b.BaseEnergy, b.BaseCredits, passable: false, b.Tags);
            }
        }

        var wetMoonPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int wmIdx = wetMoonPlanets.FindIndex(static p => p.Id == "planet.lunar_moon");
        PlanetArchetypeDefinition origWm = wetMoonPlanets[wmIdx];
        wetMoonPlanets[wmIdx] = new PlanetArchetypeDefinition(
            origWm.Id, origWm.PlanetType, origWm.DisplayNameKey, origWm.DefaultWidth, origWm.DefaultHeight,
            origWm.HasAtmosphere, hasOcean: true,
            ["biome.ocean", "biome.desert", "biome.plains", "biome.hills", "biome.mountain", "biome.volcano"],
            origWm.Tags, origWm.BodyKind);
        var wetMoonCatalog = new GameContentCatalog(
            wetMoonBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, wetMoonPlanets);
        PlanetMap wetMoonMap = PlanetMapGenerator.Generate(
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            PlanetKind.AridMars,
            new WorldSeed(783UL),
            bodyKind: PlanetBodyKind.Moon,
            contentCatalog: wetMoonCatalog);
        Assert.That(wetMoonMap.GetTerrain(wetMoonMap.StartingSettlerCoord), Is.EqualTo(TerrainKind.Volcano));

        // Outer system preview Planet and StarSystemTurnSession playable surface agree when planet.lunar_moon is reclassified as GasGiant.
        var lunarGasPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int lgIdx = lunarGasPlanets.FindIndex(static p => p.Id == "planet.lunar_moon");
        PlanetArchetypeDefinition origLg = lunarGasPlanets[lgIdx];
        lunarGasPlanets[lgIdx] = new PlanetArchetypeDefinition(
            origLg.Id, PlanetKind.EarthLike, origLg.DisplayNameKey, origLg.DefaultWidth, origLg.DefaultHeight,
            hasAtmosphere: true, hasOcean: true, origLg.AllowedBiomeIds, origLg.Tags, PlanetBodyKind.GasGiant);
        var lunarGasCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, lunarGasPlanets);
        var lunarGasCampaign = new MultiScaleCampaignSession(
            new WorldSeed(784UL),
            planetDimensions: new HexMapDimensions(16, 10, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(24, 20, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(12, 10, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: lunarGasCatalog);
        StarSystem outerLunarGasSys = lunarGasCampaign.Universe.StarSystems.First(
            static s => !s.IsHomeSystem && s.Planets.Any(static p => p.BodyKind == PlanetBodyKind.GasGiant));
        lunarGasCampaign.GalaxySession.Fog.RevealRadius(outerLunarGasSys.Coord, 0);
        Assert.That(lunarGasCampaign.GalaxySession.TryGetOrMaterializeStarSystem(outerLunarGasSys.Coord, out StarSystemTurnSession? outerSession), Is.True);
        Assert.That(outerSession, Is.Not.Null);
        Planet previewPlanet = outerLunarGasSys.Planets.First(static p => p.BodyKind == PlanetBodyKind.GasGiant);
        TerrainKind[] previewTerrains = previewPlanet.Map.UnderlyingMap.ToTerrainArray();
        outerSession!.Fog.RevealRadius(previewPlanet.Coord, 0);
        Assert.That(outerSession.TryGetOrCreatePlanetSurface(previewPlanet.Coord, out ColonizedBody? liveGas), Is.True);
        Assert.That(liveGas!.Map.ToTerrainArray(), Is.EqualTo(previewTerrains));
    }
}
