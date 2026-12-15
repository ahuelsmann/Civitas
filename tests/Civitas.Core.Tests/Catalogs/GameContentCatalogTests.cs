using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Catalogs;

[TestFixture]
internal sealed partial class GameContentCatalogTests
{
    [Test]
    public void CreateDefaultCoversAllDomainBiomesUnitsSitesTechsAndPlanets()
    {
        GameContentCatalog catalog = GameContentCatalog.CreateDefault();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(catalog.Biomes, Has.Count.EqualTo(Enum.GetValues<TerrainKind>().Length));
            foreach (TerrainKind terrain in Enum.GetValues<TerrainKind>())
            {
                Assert.That(catalog.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biome), Is.True, $"Missing biome for {terrain}");
                Assert.That(biome!.Passable, Is.EqualTo(terrain.IsPassableByLandUnit()));
                Assert.That(biome.BaseYield, Is.EqualTo(PlanetTurnSession.GetTerrainBaseYield(terrain)));
                if (terrain.IsPassableByLandUnit())
                {
                    Assert.That(biome.MovementCost, Is.EqualTo(terrain.GetMovementCost()));
                }
                else
                {
                    Assert.That(biome.MovementCost, Is.EqualTo(0));
                }
            }

            foreach (UnitKind kind in UnitCatalog.AllKinds)
            {
                Assert.That(catalog.TryGetUnitVariant(kind, civilizationId: null, out UnitDefinition? unit), Is.True, $"Missing unit for {kind}");
                UnitSpec expected = UnitCatalog.GetSpec(kind);
                Assert.That(unit!.MovementPoints, Is.EqualTo(expected.MaxMovementPoints));
                Assert.That(unit.ActionPoints, Is.EqualTo(expected.MaxActionPoints));
                Assert.That(unit.SightRange, Is.EqualTo(expected.VisionRadius));
                Assert.That(unit.AttackStrength, Is.EqualTo(expected.CombatStrength));
                Assert.That(unit.DefenseStrength, Is.EqualTo(expected.CombatStrength));
                Assert.That(unit.RecruitmentCost, Is.EqualTo(expected.RecruitmentCost));
                Assert.That(unit.MaxHealth, Is.EqualTo(PlanetaryUnitState.MaxHealth));
            }

            foreach (SpaceUnitKind spaceKind in Enum.GetValues<SpaceUnitKind>())
            {
                UnitDefinition? found = catalog.Units.FirstOrDefault(u => u.SpaceUnitType == spaceKind);
                Assert.That(found, Is.Not.Null, $"Missing space unit for {spaceKind}");
                Assert.That(found!.Domain, Is.EqualTo(UnitDomain.Space));
                Assert.That(found.Layer, Is.EqualTo(MapScale.StarSystem));
                Assert.That(found.MovementPoints, Is.EqualTo(spaceKind.GetDefaultMaxMovementPoints()));
                Assert.That(found.SightRange, Is.EqualTo(spaceKind.GetDefaultVisionRadius()));
                Assert.That(found.RecruitmentCost, Is.EqualTo(spaceKind.GetLaunchCost()));
            }

            foreach (SpecializedSiteKind siteKind in SpecializedSiteKindExtensions.All)
            {
                Assert.That(catalog.TryGetSiteByKind(siteKind, out SiteDefinition? site), Is.True, $"Missing site for {siteKind}");
                SpecializedSiteSpec expected = SpecializedSiteCatalog.GetSpec(siteKind);
                Assert.That(site!.BuildCostMaterials, Is.EqualTo(expected.BuildCost.Materials));
                Assert.That(site.MaintenanceCredits, Is.EqualTo(expected.GarrisonUpkeepCredits));
                Assert.That(site.YieldBonus, Is.EqualTo(expected.BaseYieldPerTurn));
                Assert.That(site.BuildCost, Is.EqualTo(expected.BuildCost));
                Assert.That(site.WorkedTileRadius, Is.EqualTo(expected.WorkedTileRadius));
                Assert.That(site.VisionRadius, Is.EqualTo(expected.VisionRadius));
                Assert.That(site.DefenseBonus, Is.EqualTo(expected.DefenseBonus));
                Assert.That(site.BorderTariffBonus, Is.EqualTo(expected.BorderTariffBonus));
                Assert.That(site.IsConcealed, Is.EqualTo(expected.IsConcealed));
                Assert.That(site.IsRestrictedAccess, Is.EqualTo(expected.IsRestrictedAccess));
            }

            ProgressionGraph progression = DefaultProgressionCatalog.CreateGraph();
            IReadOnlyList<ProgressionNode> defaultTechs = progression.GetNodesInTree(ProgressionTreeKind.Technology);
            Assert.That(catalog.Techs, Has.Count.EqualTo(defaultTechs.Count));
            foreach (ProgressionNode node in defaultTechs)
            {
                Assert.That(catalog.TryGetTech(node.Id, out TechDefinition? tech), Is.True, $"Missing tech '{node.Id}'");
                Assert.That(tech!.Era, Is.EqualTo(node.Era));
                Assert.That(tech.ResearchCost, Is.EqualTo(node.CreditCost));
            }

            foreach (PlanetKind planetKind in Enum.GetValues<PlanetKind>())
            {
                Assert.That(catalog.TryGetPlanetArchetypeByKind(planetKind, out PlanetArchetypeDefinition? planet), Is.True, $"Missing planet for {planetKind}");
                Assert.That(planet!.DefaultWidth, Is.GreaterThan(0));
                Assert.That(planet.DefaultHeight, Is.GreaterThan(0));
                Assert.That(planet.AllowedBiomeIds, Is.Not.Empty);
            }

            Assert.That(catalog.TryGetPlanetArchetype("planet.lunar_moon", out PlanetArchetypeDefinition? moon), Is.True);
            Assert.That(moon!.BodyKind, Is.EqualTo(PlanetBodyKind.Moon));
            Assert.That(moon.HasAtmosphere, Is.False);
            Assert.That(moon.HasOcean, Is.False);
        }
    }

    [Test]
    public void HorizontalCivilizationVariantsResolveAndFallbackCleanly()
    {
        GameContentCatalog defaults = GameContentCatalog.Default;

        IReadOnlyList<UnitDefinition> turkeyUnits = defaults.GetUnitsForCivilization("turkey");
        IReadOnlyList<UnitDefinition> turkeyUnitsCaseInsensitive = defaults.GetUnitsForCivilization("TURKEY");
        IReadOnlyList<UnitDefinition> universalUnits = defaults.GetUnitsForCivilization(null);
        IReadOnlyList<UnitDefinition> unknownCivUnits = defaults.GetUnitsForCivilization("atlantis");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(turkeyUnits, Has.Count.EqualTo(4));
            Assert.That(turkeyUnitsCaseInsensitive, Has.Count.EqualTo(4));
            Assert.That(universalUnits, Has.Count.EqualTo(15));
            Assert.That(unknownCivUnits, Is.Empty);

            Assert.That(defaults.TryGetUnitVariant(UnitKind.Warrior, "turkey", out UnitDefinition? altay), Is.True);
            Assert.That(altay!.Id, Is.EqualTo("unit.turkey.altay_mbt"));
            Assert.That(altay.VariantId, Is.EqualTo("altay_mbt"));
            Assert.That(altay.AttackStrength, Is.EqualTo(16));

            Assert.That(defaults.TryGetUnitVariant(UnitKind.Settler, "turkey", out UnitDefinition? settlerFallback), Is.True);
            Assert.That(settlerFallback!.Id, Is.EqualTo("unit.settler"));

            Assert.That(defaults.TryGetUnitVariant(UnitKind.Warrior, null, out UnitDefinition? baseWarrior), Is.True);
            Assert.That(baseWarrior!.Id, Is.EqualTo("unit.warrior"));

            Assert.That(defaults.TryGetUnit("unit.turkey.tcg_anadolu", out UnitDefinition? anadolu), Is.True);
            Assert.That(anadolu!.Domain, Is.EqualTo(UnitDomain.Naval));
            Assert.That(anadolu.ArchetypeId, Is.EqualTo("drone_carrier"));
            Assert.That(anadolu.ModelKey, Is.EqualTo("showcase.tcg_anadolu"));
            Assert.That(anadolu.EmblemKey, Is.EqualTo("LHD"));

            Assert.That(defaults.TryGetUnit("unit.turkey.tai_kaan", out UnitDefinition? kaan), Is.True);
            Assert.That(kaan!.Domain, Is.EqualTo(UnitDomain.Air));
            Assert.That(defaults.TryGetUnitByArchetype("stealth_fighter", "turkey", out UnitDefinition? kaanByArch), Is.True);
            Assert.That(kaanByArch!.Id, Is.EqualTo("unit.turkey.tai_kaan"));

            Assert.That(defaults.TryGetUnit("unit.turkey.bayraktar_ucav", out UnitDefinition? bayraktar), Is.True);
            Assert.That(bayraktar!.Domain, Is.EqualTo(UnitDomain.Air));
            Assert.That(defaults.TryGetUnitByArchetype("ucav_drone", "turkey", out UnitDefinition? bayraktarByArch), Is.True);
            Assert.That(bayraktarByArch!.Id, Is.EqualTo("unit.turkey.bayraktar_ucav"));

            Assert.That(defaults.TryGetUnitByArchetype("drone_carrier", "turkey", out UnitDefinition? anadoluByArch), Is.True);
            Assert.That(anadoluByArch!.Id, Is.EqualTo("unit.turkey.tcg_anadolu"));

            Assert.That(defaults.TryGetUnitByArchetype("main_battle_tank", "turkey", out UnitDefinition? altayByArch), Is.True);
            Assert.That(altayByArch!.Id, Is.EqualTo("unit.turkey.altay_mbt"));

            Assert.That(defaults.TryGetUnitByArchetype("settler", "turkey", out UnitDefinition? settlerByArch), Is.True);
            Assert.That(settlerByArch!.Id, Is.EqualTo("unit.settler"));

            Assert.That(defaults.GetUnitsByArchetype("main_battle_tank"), Has.Count.EqualTo(1));
            Assert.That(defaults.GetUnitsByArchetype(" "), Is.Empty);
            Assert.That(defaults.GetUnitsByArchetype("nonexistent"), Is.Empty);
            Assert.That(defaults.TryGetUnitByArchetype(" ", "turkey", out _), Is.False);
            Assert.That(defaults.TryGetUnitByArchetype("nonexistent", "turkey", out _), Is.False);
            Assert.That(defaults.TryGetUnitByArchetype("drone_carrier", "germany", out _), Is.False);
        }
    }

    [Test]
    public void CustomCatalogSupportsHorizontalExtensionWithoutCodeChanges()
    {
        var biomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes)
        {
            new("biome.crystal_waste", TerrainKind.Desert, "biome.crystal_waste", 2, 0, 1, 2, 1, true, ["exoplanet", "crystal"]),
        };
        var units = new List<UnitDefinition>(GameContentCatalog.Default.Units)
        {
            new("unit.germany.leopard_2", UnitKind.Warrior, "germany", "leopard_2", "unit.germany.leopard_2", 100, 5, 2, 17, 15, UnitDomain.Land, MapScale.Planet, ["military", "germany", "armor"]),
        };
        var planets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes)
        {
            new("planet.crystal_exoplanet", PlanetKind.VolcanicToxic, "planet.crystal_exoplanet", 120, 80, true, false, ["biome.crystal_waste", "biome.mountain"], ["exoplanet"], PlanetBodyKind.Volcanic),
        };

        var extended = new GameContentCatalog(
            biomes,
            units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            planets);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(extended.TryGetBiome("biome.crystal_waste", out BiomeDefinition? crystal), Is.True);
            Assert.That(crystal!.BaseYield, Is.EqualTo(new ResourceYield(materials: 1, energy: 2, credits: 1)));

            Assert.That(extended.TryGetUnitVariant(UnitKind.Warrior, "germany", out UnitDefinition? leo), Is.True);
            Assert.That(leo!.Id, Is.EqualTo("unit.germany.leopard_2"));

            Assert.That(extended.TryGetPlanetArchetype("planet.crystal_exoplanet", out PlanetArchetypeDefinition? exo), Is.True);
            Assert.That(exo!.AllowedBiomeIds, Is.EquivalentTo(["biome.crystal_waste", "biome.mountain"]));
        }

        // Custom planet + biome IDs (planet.crystal_exoplanet + biome.crystal_waste on Desert) are active in generation and session gameplay (not shadowed).
        PlanetMap crystalMap = PlanetMapGenerator.Generate(
            new HexMapDimensions(10, 8, wrapsEastWest: true),
            PlanetKind.VolcanicToxic,
            WorldSeed.Default,
            includeSampleBorder: false,
            bodyKind: PlanetBodyKind.Volcanic,
            contentCatalog: extended,
            planetArchetypeId: "planet.crystal_exoplanet");
        Assert.That(crystalMap.PlanetArchetypeId, Is.EqualTo("planet.crystal_exoplanet"));
        Assert.That(crystalMap.TerrainTiles[crystalMap.Dimensions.ResolveAxialIndex(crystalMap.StartingSettlerCoord, out _)], Is.EqualTo(TerrainKind.Desert));

        var crystalSession = new PlanetTurnSession(
            crystalMap.Dimensions,
            crystalMap.ToTerrainArray(),
            crystalMap.Borders,
            crystalMap.StartingSettlerCoord,
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            worldSeed: WorldSeed.Default,
            bodyKind: PlanetBodyKind.Volcanic,
            riverTiles: null,
            contentCatalog: extended,
            planetArchetypeId: crystalMap.PlanetArchetypeId);
        Assert.That(crystalSession.CalculateTileYield(crystalMap.StartingSettlerCoord), Is.EqualTo(new ResourceYield(materials: 1, energy: 2, credits: 1)));

        // Home planet session inherits planet.earth_like scoped non-primary biome variant without dropping its archetype ID.
        var earthBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes)
        {
            new("biome.earth_grass_rich", TerrainKind.Grassland, "biome.earth_grass_rich", 2, 3, 1, 2, 1, true, ["earth"]),
        };
        var earthPlanets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int earthArchIdx = earthPlanets.FindIndex(static p => p.Id == "planet.earth_like");
        PlanetArchetypeDefinition origEarthArch = earthPlanets[earthArchIdx];
        var earthAllowed = new List<string>(origEarthArch.AllowedBiomeIds);
        earthAllowed[earthAllowed.IndexOf("biome.grassland")] = "biome.earth_grass_rich";
        earthPlanets[earthArchIdx] = new PlanetArchetypeDefinition(
            origEarthArch.Id, origEarthArch.PlanetType, origEarthArch.DisplayNameKey,
            defaultWidth: 16, defaultHeight: 10, origEarthArch.HasAtmosphere, origEarthArch.HasOcean,
            earthAllowed, origEarthArch.Tags, origEarthArch.BodyKind);
        var earthScopedCatalog = new GameContentCatalog(
            earthBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, earthPlanets);
        var earthCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            new HexMapDimensions(14, 14, wrapsEastWest: false),
            new HexMapDimensions(16, 12, wrapsEastWest: false),
            new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100),
            rivalCount: 0,
            contentCatalog: earthScopedCatalog);
        Assert.That(earthCampaign.HomePlanetSession.PlanetArchetypeId, Is.EqualTo("planet.earth_like"));
        Assert.That(earthCampaign.HomePlanetSession.ContentCatalog.TryGetBiomeByTerrain(TerrainKind.Grassland, out BiomeDefinition? earthGrass), Is.True);
        Assert.That(earthGrass!.Id, Is.EqualTo("biome.earth_grass_rich"));
    }

    [Test]
    public void LookupMissesAndInvalidInputsReturnFalseGracefully()
    {
        var minimal = new GameContentCatalog(
            [new BiomeDefinition("b1", TerrainKind.Grassland, "k1", 1, 1, 0, 0, 0, true)],
            [new UnitDefinition("u1", null, null, null, "k2", 100, 2, 1, 0, 0, UnitDomain.Space, MapScale.StarSystem)],
            [new SiteDefinition("s1", SpecializedSiteKind.Outpost, "k3", 4, 0, ResourceYield.Zero)],
            [new TechDefinition("t1", "k4", ProgressionEra.Ancient, 10)],
            [new PlanetArchetypeDefinition("p1", PlanetKind.EarthLike, "k5", 10, 10, true, true, ["b1"])]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(minimal.TryGetBiome(null!, out _), Is.False);
            Assert.That(minimal.TryGetBiome("   ", out _), Is.False);
            Assert.That(minimal.TryGetBiome("missing", out _), Is.False);
            Assert.That(minimal.TryGetBiomeByTerrain(TerrainKind.Volcano, out _), Is.False);

            Assert.That(minimal.TryGetUnit(null!, out _), Is.False);
            Assert.That(minimal.TryGetUnit("   ", out _), Is.False);
            Assert.That(minimal.TryGetUnit("missing", out _), Is.False);
            Assert.That(minimal.TryGetUnitVariant(UnitKind.Warrior, "turkey", out _), Is.False);

            Assert.That(minimal.TryGetSite(null!, out _), Is.False);
            Assert.That(minimal.TryGetSite("   ", out _), Is.False);
            Assert.That(minimal.TryGetSite("missing", out _), Is.False);
            Assert.That(minimal.TryGetSiteByKind(SpecializedSiteKind.MilitaryZone, out _), Is.False);

            Assert.That(minimal.TryGetTech(null!, out _), Is.False);
            Assert.That(minimal.TryGetTech("   ", out _), Is.False);
            Assert.That(minimal.TryGetTech("missing", out _), Is.False);

            Assert.That(minimal.TryGetPlanetArchetype(null!, out _), Is.False);
            Assert.That(minimal.TryGetPlanetArchetype("   ", out _), Is.False);
            Assert.That(minimal.TryGetPlanetArchetype("missing", out _), Is.False);
            Assert.That(minimal.TryGetPlanetArchetypeByKind(PlanetKind.IceWorld, out _), Is.False);
        }
    }

    [Test]
    public void CatalogConstructorRejectsNullCollections()
    {
        Assert.Throws<ArgumentNullException>(() => new GameContentCatalog(null!, [], [], [], []));
        Assert.Throws<ArgumentNullException>(() => new GameContentCatalog([], null!, [], [], []));
        Assert.Throws<ArgumentNullException>(() => new GameContentCatalog([], [], null!, [], []));
        Assert.Throws<ArgumentNullException>(() => new GameContentCatalog([], [], [], null!, []));
        Assert.Throws<ArgumentNullException>(() => new GameContentCatalog([], [], [], [], null!));
    }

    [Test]
    public void MultiScaleCampaignSessionUsesInjectedOrDefaultContentCatalog()
    {
        var defaultSession = new MultiScaleCampaignSession(
            new WorldSeed(42UL),
            new HexMapDimensions(16, 12, wrapsEastWest: true),
            new HexMapDimensions(11, 11, wrapsEastWest: false),
            new HexMapDimensions(11, 11, wrapsEastWest: false),
            rivalCount: 0);

        Assert.That(defaultSession.ContentCatalog, Is.SameAs(GameContentCatalog.Default));

        GameContentCatalog customCatalog = GameContentCatalog.CreateDefault();
        var customSession = new MultiScaleCampaignSession(
            new WorldSeed(42UL),
            new HexMapDimensions(16, 12, wrapsEastWest: true),
            new HexMapDimensions(11, 11, wrapsEastWest: false),
            new HexMapDimensions(11, 11, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: customCatalog);

        Assert.That(customSession.ContentCatalog, Is.SameAs(customCatalog));
    }

    [Test]
    public void CustomContentCatalogOverridesReachGameplaySimulation()
    {
        var biomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int grassIdx = biomes.FindIndex(static b => b.Id == "biome.grassland");
        BiomeDefinition origGrass = biomes[grassIdx];
        biomes[grassIdx] = new BiomeDefinition(origGrass.Id, origGrass.TerrainType, origGrass.DisplayNameKey, origGrass.MovementCost, 4, origGrass.BaseMaterials, origGrass.BaseEnergy, 2, origGrass.Passable, origGrass.Tags);

        var units = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int warriorIdx = units.FindIndex(static u => u.Id == "unit.warrior");
        UnitDefinition origWarrior = units[warriorIdx];
        units[warriorIdx] = new UnitDefinition(
            origWarrior.Id,
            origWarrior.UnitType,
            origWarrior.CivilizationId,
            origWarrior.VariantId,
            origWarrior.DisplayNameKey,
            origWarrior.MaxHealth,
            movementPoints: 7,
            sightRange: 4,
            origWarrior.AttackStrength,
            origWarrior.DefenseStrength,
            origWarrior.Domain,
            origWarrior.Layer,
            origWarrior.Tags,
            origWarrior.SpaceUnitType,
            actionPoints: 3,
            recruitmentCost: new ResourceYield(materials: 2, credits: 3),
            origWarrior.ArchetypeId,
            origWarrior.ModelKey,
            origWarrior.EmblemKey);

        var sites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        int outpostIdx = sites.FindIndex(static s => s.Id == "site.outpost");
        SiteDefinition origOutpost = sites[outpostIdx];
        sites[outpostIdx] = new SiteDefinition(
            origOutpost.Id,
            origOutpost.SiteKind,
            origOutpost.DisplayNameKey,
            buildCostMaterials: 2,
            maintenanceCredits: 1,
            yieldBonus: new ResourceYield(food: 3, credits: 4),
            origOutpost.UnlockTechId,
            origOutpost.Tags,
            buildCost: new ResourceYield(materials: 2, credits: 2),
            origOutpost.WorkedTileRadius,
            origOutpost.VisionRadius,
            defenseBonus: 9,
            origOutpost.BorderTariffBonus,
            origOutpost.IsConcealed,
            origOutpost.IsRestrictedAccess);

        var techs = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int agriIdx = techs.FindIndex(static t => t.Id == DefaultProgressionCatalog.AgricultureNodeId);
        TechDefinition origAgri = techs[agriIdx];
        techs[agriIdx] = new TechDefinition(origAgri.Id, origAgri.DisplayNameKey, origAgri.Era, 21, origAgri.PrerequisiteTechIds, origAgri.UnlocksUnitIds, origAgri.UnlocksSiteIds, origAgri.Tags);
        techs.Add(new TechDefinition("tech_custom_telemetry", "tech.custom", ProgressionEra.Space, 55, [DefaultProgressionCatalog.AgricultureNodeId]));

        var customCatalog = new GameContentCatalog(
            biomes,
            units,
            sites,
            techs,
            GameContentCatalog.Default.PlanetArchetypes);

        var dims = new HexMapDimensions(6, 6, wrapsEastWest: true);
        var terrain = Enumerable.Repeat(TerrainKind.Grassland, dims.TotalTiles).ToArray();
        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            new HexCoord(1, 1),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100),
            progressionGraph: null,
            worldSeed: new WorldSeed(77UL),
            contentCatalog: customCatalog);

        ResourceYield grassYield = session.CalculateTileYield(new HexCoord(2, 2));
        PlanetaryUnitState? recruitedWarrior = session.RecruitUnit(UnitKind.Warrior, new HexCoord(2, 2));
        bool siteBuilt = session.TryEstablishSpecializedSite(new HexCoord(3, 2), SpecializedSiteKind.Outpost);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(grassYield, Is.EqualTo(new ResourceYield(food: 4, credits: 2)));
            Assert.That(recruitedWarrior, Is.Not.Null);
            Assert.That(recruitedWarrior!.MaxMovementPoints, Is.EqualTo(7));
            Assert.That(recruitedWarrior.MaxActionPoints, Is.EqualTo(3));
            Assert.That(recruitedWarrior.VisionRadius, Is.EqualTo(4));
            Assert.That(siteBuilt, Is.True);
            Assert.That(session.Sites.GetDefenseBonusAt(new HexCoord(3, 2)), Is.EqualTo(9));
            Assert.That(session.Sites.CalculateTotalGarrisonUpkeep(PlanetTurnSession.PlayerCivilizationId), Is.EqualTo(1));
            Assert.That(session.Stockpile.Get(ResourceKind.Materials), Is.EqualTo(46));
            Assert.That(session.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(95));
            Assert.That(session.Progression.Graph.GetNode(DefaultProgressionCatalog.AgricultureNodeId).CreditCost, Is.EqualTo(21));
            Assert.That(session.Progression.Graph.Contains("tech_custom_telemetry"), Is.True);
        }
    }

    [Test]
    public void CatalogBackedProgressionGraphPreservesCrossTreeLawPrerequisitesAndMatchesBaseline()
    {
        ProgressionGraph baseline = DefaultProgressionCatalog.CreateGraph();
        ProgressionGraph fromCatalog = PlanetTurnSession.BuildProgressionGraph(GameContentCatalog.CreateDefault());

        Assert.That(fromCatalog.Nodes, Has.Count.EqualTo(baseline.Nodes.Count));
        using (Assert.EnterMultipleScope())
        {
            for (int i = 0; i < baseline.Nodes.Count; i++)
            {
                ProgressionNode expected = baseline.Nodes[i];
                ProgressionNode actual = fromCatalog.Nodes[i];
                Assert.That(actual.Id, Is.EqualTo(expected.Id));
                Assert.That(actual.Tree, Is.EqualTo(expected.Tree));
                Assert.That(actual.Era, Is.EqualTo(expected.Era));
                Assert.That(actual.CreditCost, Is.EqualTo(expected.CreditCost));
                Assert.That(actual.RequiresNodeIds, Is.EqualTo(expected.RequiresNodeIds));
                Assert.That(actual.ExcludesNodeIds, Is.EqualTo(expected.ExcludesNodeIds));
                Assert.That(actual.ForbiddenByNodeIds, Is.EqualTo(expected.ForbiddenByNodeIds));
            }
        }
    }
}
