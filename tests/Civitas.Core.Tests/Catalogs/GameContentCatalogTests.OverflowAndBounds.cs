using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Catalogs;

internal sealed partial class GameContentCatalogTests
{
    [Test]
    public void OffWorldPlanetsAndCombatStrengthConsumeInjectedContentCatalog()
    {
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
            origWarrior.MovementPoints,
            origWarrior.SightRange,
            attackStrength: 35,
            defenseStrength: 2,
            origWarrior.Domain,
            origWarrior.Layer,
            origWarrior.Tags,
            origWarrior.SpaceUnitType,
            origWarrior.ActionPoints,
            origWarrior.RecruitmentCost,
            origWarrior.ArchetypeId,
            origWarrior.ModelKey,
            origWarrior.EmblemKey);

        int borderGuardIdx = units.FindIndex(static u => u.Id == "unit.border_guard");
        UnitDefinition origGuard = units[borderGuardIdx];
        units[borderGuardIdx] = new UnitDefinition(
            origGuard.Id,
            origGuard.UnitType,
            origGuard.CivilizationId,
            origGuard.VariantId,
            origGuard.DisplayNameKey,
            origGuard.MaxHealth,
            origGuard.MovementPoints,
            origGuard.SightRange,
            origGuard.AttackStrength,
            defenseStrength: 2_000_000_000,
            origGuard.Domain,
            origGuard.Layer,
            origGuard.Tags,
            origGuard.SpaceUnitType,
            origGuard.ActionPoints,
            origGuard.RecruitmentCost,
            origGuard.ArchetypeId,
            origGuard.ModelKey,
            origGuard.EmblemKey);

        var customCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            GameContentCatalog.Default.PlanetArchetypes);

        var session = new MultiScaleCampaignSession(
            new WorldSeed(42UL),
            new HexMapDimensions(16, 12, wrapsEastWest: true),
            new HexMapDimensions(11, 11, wrapsEastWest: false),
            new HexMapDimensions(11, 11, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: customCatalog);

        HexCoord marsCoord = session.HomeStarSystemSession.Map.MarsCoord!.Value;
        session.HomeStarSystemSession.Fog.RevealRadius(marsCoord, 0);
        Assert.That(session.TrySelectPlanet(marsCoord), Is.True);
        Assert.That(session.ActivePlanetSession.ContentCatalog, Is.SameAs(customCatalog));

        var dims = new HexMapDimensions(6, 6, wrapsEastWest: true);
        var terrain = Enumerable.Repeat(TerrainKind.Grassland, dims.TotalTiles).ToArray();
        var combatSession = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            new HexCoord(1, 1),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(materials: 50, credits: 50),
            progressionGraph: null,
            worldSeed: new WorldSeed(7UL),
            contentCatalog: customCatalog);

        PlanetaryUnitState? attacker = combatSession.RecruitUnit(UnitKind.Warrior, new HexCoord(2, 2));
        PlanetaryUnitState? weakWarrior = combatSession.SpawnHostileUnit(UnitKind.Warrior, new HexCoord(3, 2), "rival-1");
        PlanetaryUnitState? strongGuard = combatSession.SpawnHostileUnit(UnitKind.BorderGuard, new HexCoord(3, 2), "rival-1");
        Assert.That(attacker, Is.Not.Null);
        Assert.That(weakWarrior, Is.Not.Null);
        Assert.That(strongGuard, Is.Not.Null);
        Assert.That(combatSession.TryExecuteUnitAction(attacker!.Id, UnitActionKind.Attack, new HexCoord(3, 2)), Is.True);
        // Strong BorderGuard (catalog DefenseStrength 2B) was selected to defend instead of Warrior, and did not overflow.
        Assert.That(weakWarrior!.Health, Is.EqualTo(PlanetaryUnitState.MaxHealth));
        Assert.That(strongGuard!.Health, Is.EqualTo(90));

        var highAtkUnits = new List<UnitDefinition>(customCatalog.Units);
        int highIdx = highAtkUnits.FindIndex(static u => u.Id == "unit.warrior");
        UnitDefinition origHigh = highAtkUnits[highIdx];
        highAtkUnits[highIdx] = new UnitDefinition(
            origHigh.Id, origHigh.UnitType, origHigh.CivilizationId, origHigh.VariantId,
            origHigh.DisplayNameKey, origHigh.MaxHealth, origHigh.MovementPoints, origHigh.SightRange,
            attackStrength: 1_500_000_000, defenseStrength: origHigh.DefenseStrength,
            origHigh.Domain, origHigh.Layer, origHigh.Tags, origHigh.SpaceUnitType,
            origHigh.ActionPoints, origHigh.RecruitmentCost, origHigh.ArchetypeId, origHigh.ModelKey, origHigh.EmblemKey);
        var highAtkCatalog = new GameContentCatalog(
            customCatalog.Biomes, highAtkUnits, customCatalog.Sites, customCatalog.Techs, customCatalog.PlanetArchetypes);

        var outpostDims = new HexMapDimensions(16, 12, wrapsEastWest: true);
        var outpostTerrain = Enumerable.Repeat(TerrainKind.Grassland, outpostDims.TotalTiles).ToArray();
        var outpostBorders = new BorderGrid(outpostDims);
        var outpostSession = new PlanetTurnSession(
            outpostDims,
            outpostTerrain,
            outpostBorders,
            new HexCoord(1, 1),
            SettlerUnit.DefaultMaxMovementPoints,
            worldSeed: new WorldSeed(9UL),
            progressionGraph: null,
            resourceDeposits: null,
            initialStockpile: null,
            contentCatalog: highAtkCatalog);
        outpostSession.EnableRivalNations(new WorldSeed(9UL), rivalCount: 1);
        HexCoord rivalTile = HexCoord.FromOffset(10, 6);
        outpostBorders.SetTile(rivalTile, TileBorderState.ForStructure(BorderTileKind.FortifiedLine));
        outpostSession.RivalNations[0].AddOwnedBorderCoord(rivalTile);

        HexCoord attackerCoord = HexCoord.FromOffset(9, 6);
        Assert.That(outpostSession.TryPlaceOrReplaceUnit(attackerCoord, UnitKind.Warrior, out PlanetaryUnitState? outpostAttacker, out _), Is.True);
        Assert.That(outpostSession.TryExecuteUnitAction(outpostAttacker!.Id, UnitActionKind.Attack, rivalTile), Is.True);
        Assert.That(outpostSession.LastUnitActionResult!.DamageDealt, Is.EqualTo(100));
        Assert.That(outpostSession.LastUnitActionResult.CounterDamageTaken, Is.EqualTo(4));
        Assert.That(outpostSession.LastUnitActionResult.TargetDefeated, Is.True);

        // Huge WorkedTileRadius and SightRange values from custom catalogs stay bounded by map size and never overflow.
        var largeRadiusSites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        int outpostSiteIdx = largeRadiusSites.FindIndex(static s => s.SiteKind == SpecializedSiteKind.Outpost);
        SiteDefinition origOutpost = largeRadiusSites[outpostSiteIdx];
        largeRadiusSites[outpostSiteIdx] = new SiteDefinition(
            origOutpost.Id, origOutpost.SiteKind, origOutpost.DisplayNameKey,
            origOutpost.BuildCostMaterials, origOutpost.MaintenanceCredits, origOutpost.YieldBonus,
            origOutpost.UnlockTechId, origOutpost.Tags, origOutpost.BuildCost,
            workedTileRadius: int.MaxValue, visionRadius: 2, origOutpost.DefenseBonus,
            origOutpost.BorderTariffBonus, origOutpost.IsConcealed, origOutpost.IsRestrictedAccess);

        var largeSightUnits = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int agentIdx = largeSightUnits.FindIndex(static u => u.Id == "unit.secret_agent");
        UnitDefinition origAgent = largeSightUnits[agentIdx];
        largeSightUnits[agentIdx] = new UnitDefinition(
            origAgent.Id, origAgent.UnitType, origAgent.CivilizationId, origAgent.VariantId,
            origAgent.DisplayNameKey, origAgent.MaxHealth, origAgent.MovementPoints, sightRange: int.MaxValue,
            origAgent.AttackStrength, origAgent.DefenseStrength, origAgent.Domain, origAgent.Layer,
            origAgent.Tags, origAgent.SpaceUnitType, origAgent.ActionPoints, origAgent.RecruitmentCost,
            origAgent.ArchetypeId, origAgent.ModelKey, origAgent.EmblemKey);

        var boundedCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, largeSightUnits, largeRadiusSites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);

        var smallDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
        var smallTerrain = Enumerable.Repeat(TerrainKind.Grassland, smallDims.TotalTiles).ToArray();
        var boundedSession = new PlanetTurnSession(
            smallDims,
            smallTerrain,
            new BorderGrid(smallDims),
            new HexCoord(1, 1),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 50, credits: 100),
            progressionGraph: null,
            worldSeed: new WorldSeed(11UL),
            contentCatalog: boundedCatalog);

        var siteCoord = HexCoord.FromOffset(3, 2);
        Assert.That(boundedSession.TryEstablishSpecializedSite(siteCoord, SpecializedSiteKind.Outpost), Is.True);
        _ = boundedSession.GetOrCreateCityMap(siteCoord);
        ResourceYield expectedOutpostBase = boundedSession.Sites.CalculateSiteBonusYield(siteCoord);
        Assert.That(boundedSession.CalculateSpecializedSiteYield(siteCoord).Food, Is.EqualTo(expectedOutpostBase.Food + smallDims.TotalTiles));
        boundedSession.EndTurn();

        PlanetaryUnitState? reconAgent = boundedSession.RecruitUnit(UnitKind.SecretAgent, HexCoord.FromOffset(2, 2));
        Assert.That(reconAgent, Is.Not.Null);
        Assert.That(boundedSession.TryExecuteUnitAction(reconAgent!.Id, UnitActionKind.ReconEspionage, HexCoord.FromOffset(4, 2)), Is.True);

        // Verify ReconEspionage itself reveals an unexplored FogGrid without overflowing VisionRadius + 2.
        var reconFog = new FogGrid(smallDims);
        var reconUnits = new List<PlanetaryUnitState>();
        var isolatedAgent = new PlanetaryUnitState(
            id: 99,
            UnitKind.SecretAgent,
            HexCoord.FromOffset(2, 2),
            ownerCivId: "player",
            visionRadius: int.MaxValue);
        reconUnits.Add(isolatedAgent);
        var reconContext = new PlanetaryUnitActionContext(
            smallDims,
            smallTerrain,
            reconFog,
            new BorderGrid(smallDims),
            reconUnits,
            new HashSet<HexCoord>(),
            new Dictionary<int, SettlementStage>(),
            contentCatalog: boundedCatalog);
        Assert.That(reconFog.CountStates(VisibilityState.Visible), Is.Zero);
        UnitActionResult reconResult = PlanetaryUnitActionResolver.Execute(isolatedAgent, UnitActionKind.ReconEspionage, HexCoord.FromOffset(4, 2), reconContext);
        Assert.That(reconResult.Succeeded, Is.True);
        Assert.That(reconFog.CountStates(VisibilityState.Visible), Is.EqualTo(smallDims.TotalTiles));

        // Radius just below Width + Height on a 2x16384 map (wrapped & bounded) visits every tile without omission or duplication.
        var narrowRadiusSites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        narrowRadiusSites[outpostSiteIdx] = new SiteDefinition(
            origOutpost.Id, origOutpost.SiteKind, origOutpost.DisplayNameKey,
            origOutpost.BuildCostMaterials, origOutpost.MaintenanceCredits, origOutpost.YieldBonus,
            origOutpost.UnlockTechId, origOutpost.Tags, origOutpost.BuildCost,
            workedTileRadius: HexMapDimensions.MaxDimension + 1, visionRadius: 2, origOutpost.DefenseBonus,
            origOutpost.BorderTariffBonus, origOutpost.IsConcealed, origOutpost.IsRestrictedAccess);

        var narrowCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, largeSightUnits, narrowRadiusSites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);

        for (int wrapMode = 0; wrapMode < 2; wrapMode++)
        {
            bool wraps = wrapMode == 0;
            var narrowDims = new HexMapDimensions(HexMapDimensions.MinDimension, HexMapDimensions.MaxDimension, wrapsEastWest: wraps);
            var narrowTerrain = Enumerable.Repeat(TerrainKind.Grassland, narrowDims.TotalTiles).ToArray();
            var narrowSession = new PlanetTurnSession(
                narrowDims,
                narrowTerrain,
                new BorderGrid(narrowDims),
                HexCoord.FromOffset(0, 0),
                SettlerUnit.DefaultMaxMovementPoints,
                resourceDeposits: null,
                initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 50, credits: 100),
                progressionGraph: null,
                worldSeed: new WorldSeed(12UL),
                contentCatalog: narrowCatalog);

            var narrowSiteCoord = HexCoord.FromOffset(0, 1);
            Assert.That(narrowSession.TryEstablishSpecializedSite(narrowSiteCoord, SpecializedSiteKind.Outpost), Is.True);
            ResourceYield expectedNarrowBase = narrowSession.Sites.CalculateSiteBonusYield(narrowSiteCoord);
            Assert.That(narrowSession.CalculateSpecializedSiteYield(narrowSiteCoord).Food, Is.EqualTo(expectedNarrowBase.Food + narrowDims.TotalTiles));
        }

        // Extreme int.MaxValue catalog yields/credits/upkeep/weather/city energy saturate cleanly without OverflowException.
        var maxYieldBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int grassBiomeIdx = maxYieldBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        BiomeDefinition origGrassBiome = maxYieldBiomes[grassBiomeIdx];
        maxYieldBiomes[grassBiomeIdx] = new BiomeDefinition(
            origGrassBiome.Id, origGrassBiome.TerrainType, origGrassBiome.DisplayNameKey,
            origGrassBiome.MovementCost, baseFood: int.MaxValue, origGrassBiome.BaseMaterials,
            baseEnergy: int.MaxValue, origGrassBiome.BaseCredits, origGrassBiome.Passable, origGrassBiome.Tags);

        var maxCreditSites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        maxCreditSites[outpostSiteIdx] = new SiteDefinition(
            origOutpost.Id, origOutpost.SiteKind, origOutpost.DisplayNameKey,
            buildCostMaterials: 1, maintenanceCredits: 1, new ResourceYield(credits: int.MaxValue),
            origOutpost.UnlockTechId, origOutpost.Tags, new ResourceYield(materials: 1),
            workedTileRadius: 1, visionRadius: 2, origOutpost.DefenseBonus,
            borderTariffBonus: 1, origOutpost.IsConcealed, origOutpost.IsRestrictedAccess);

        var saturatedCatalog = new GameContentCatalog(
            maxYieldBiomes, largeSightUnits, maxCreditSites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);

        var satDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
        var satTerrain = Enumerable.Repeat(TerrainKind.Grassland, satDims.TotalTiles).ToArray();
        satTerrain[satDims.ResolveAxialIndex(HexCoord.FromOffset(0, 1), out _)] = TerrainKind.Volcano;
        var satRivers = new bool[satDims.TotalTiles];
        satRivers[satDims.ResolveAxialIndex(HexCoord.FromOffset(2, 1), out _)] = true;
        var satSession = new PlanetTurnSession(
            satDims,
            satTerrain,
            new BorderGrid(satDims),
            HexCoord.FromOffset(1, 1),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 50, credits: 100),
            progressionGraph: null,
            worldSeed: new WorldSeed(13UL),
            riverTiles: satRivers,
            contentCatalog: saturatedCatalog);
        satSession.HasSpaceport = true;
        Assert.That(satSession.TrySettle(), Is.True);
        var satSiteCoord = HexCoord.FromOffset(4, 2);
        Assert.That(satSession.TryEstablishSpecializedSite(satSiteCoord, SpecializedSiteKind.Outpost), Is.True);
        CityMap satCityMap = satSession.GetOrCreateCityMap(satSiteCoord);
        satCityMap.AdvanceTurn(externalEnergy: int.MaxValue);

        Assert.That(satSession.Sites.CalculateSiteBonusYield(satSiteCoord).Credits, Is.EqualTo(int.MaxValue));
        ResourceYield satTurnYield = satSession.CalculateTurnYield();
        Assert.That(satTurnYield.Food, Is.EqualTo(int.MaxValue));
        Assert.That(satTurnYield.Energy, Is.EqualTo(int.MaxValue));
        Assert.That(satTurnYield.Credits, Is.EqualTo(int.MaxValue));
        satSession.EndTurn();
        Assert.That(satSession.Stockpile.Get(ResourceKind.Food), Is.EqualTo(int.MaxValue));
        Assert.That(satSession.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(int.MaxValue));

        ResourceYield maxWeatherInput = new(food: int.MaxValue, materials: 1, energy: int.MaxValue, credits: 1);
        Assert.That(WeatherSimulation.ApplyWeatherToTileYield(maxWeatherInput, WeatherKind.RainCloud).Food, Is.EqualTo(int.MaxValue));
        Assert.That(WeatherSimulation.ApplyWeatherToTileYield(maxWeatherInput, WeatherKind.StormCloud, hasSpaceEraEnergyBonus: true).Energy, Is.EqualTo(int.MaxValue));

        // Tile with BaseCredits = int.MaxValue and a +1 Credits deposit retains +1 net Credits after int.MaxValue upkeep.
        var maxTileCreditsBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        maxTileCreditsBiomes[grassBiomeIdx] = new BiomeDefinition(
            origGrassBiome.Id, origGrassBiome.TerrainType, origGrassBiome.DisplayNameKey,
            origGrassBiome.MovementCost, origGrassBiome.BaseFood, origGrassBiome.BaseMaterials,
            origGrassBiome.BaseEnergy, baseCredits: int.MaxValue, origGrassBiome.Passable, origGrassBiome.Tags);
        var maxUpkeepSites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        maxUpkeepSites[outpostSiteIdx] = new SiteDefinition(
            origOutpost.Id, origOutpost.SiteKind, origOutpost.DisplayNameKey,
            buildCostMaterials: 1, maintenanceCredits: int.MaxValue, ResourceYield.Zero,
            origOutpost.UnlockTechId, origOutpost.Tags, new ResourceYield(materials: 1),
            workedTileRadius: 0, visionRadius: 2, origOutpost.DefenseBonus,
            borderTariffBonus: 0, origOutpost.IsConcealed, origOutpost.IsRestrictedAccess);
        var lowHpUnits = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int warriorUnitIdx = lowHpUnits.FindIndex(static u => u.Id == "unit.warrior");
        UnitDefinition origWarriorUnit = lowHpUnits[warriorUnitIdx];
        lowHpUnits[warriorUnitIdx] = new UnitDefinition(
            origWarriorUnit.Id, origWarriorUnit.UnitType, origWarriorUnit.CivilizationId, origWarriorUnit.VariantId,
            origWarriorUnit.DisplayNameKey, maxHealth: 1, origWarriorUnit.MovementPoints, origWarriorUnit.SightRange,
            origWarriorUnit.AttackStrength, origWarriorUnit.DefenseStrength, origWarriorUnit.Domain, origWarriorUnit.Layer,
            origWarriorUnit.Tags, origWarriorUnit.SpaceUnitType, origWarriorUnit.ActionPoints, origWarriorUnit.RecruitmentCost,
            origWarriorUnit.ArchetypeId, origWarriorUnit.ModelKey, origWarriorUnit.EmblemKey);

        var creditTestCatalog = new GameContentCatalog(
            maxTileCreditsBiomes, lowHpUnits, maxUpkeepSites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);

        var creditDims = new HexMapDimensions(6, 4, wrapsEastWest: false);
        var creditTerrain = Enumerable.Repeat(TerrainKind.Grassland, creditDims.TotalTiles).ToArray();
        var creditDeposits = new TileResourceDeposit?[creditDims.TotalTiles];
        creditDeposits[creditDims.ResolveAxialIndex(HexCoord.FromOffset(1, 1), out _)] = new TileResourceDeposit(ResourceKind.Credits, 1);
        var creditSession = new PlanetTurnSession(
            creditDims,
            creditTerrain,
            new BorderGrid(creditDims),
            HexCoord.FromOffset(1, 1),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: creditDeposits,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 50, credits: 100),
            progressionGraph: null,
            worldSeed: new WorldSeed(14UL),
            contentCatalog: creditTestCatalog);
        Assert.That(creditSession.TrySettle(), Is.True);
        Assert.That(creditSession.TryEstablishSpecializedSite(HexCoord.FromOffset(4, 2), SpecializedSiteKind.Outpost), Is.True);

        var tinyDims = new HexMapDimensions(2, 2, wrapsEastWest: false);
        var tinyTerrain = new[] { TerrainKind.Grassland, TerrainKind.Desert, TerrainKind.Desert, TerrainKind.Desert };
        var tinyDeposits = new TileResourceDeposit?[tinyDims.TotalTiles];
        tinyDeposits[0] = new TileResourceDeposit(ResourceKind.Credits, 1);
        var tinySession = new PlanetTurnSession(
            tinyDims,
            tinyTerrain,
            new BorderGrid(tinyDims),
            HexCoord.FromOffset(0, 0),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: tinyDeposits,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 50, credits: 100),
            progressionGraph: null,
            worldSeed: new WorldSeed(15UL),
            contentCatalog: creditTestCatalog);
        Assert.That(tinySession.TrySettle(), Is.True);
        Assert.That(tinySession.TryEstablishSpecializedSite(HexCoord.FromOffset(1, 1), SpecializedSiteKind.Outpost), Is.True);
        Assert.That(tinySession.CalculateTurnYield().Credits, Is.EqualTo(2));

        PlanetaryUnitState? fragileWarrior = creditSession.RecruitUnit(UnitKind.Warrior, HexCoord.FromOffset(2, 1));
        Assert.That(fragileWarrior, Is.Not.Null);
        Assert.That(fragileWarrior!.MaxUnitHealth, Is.EqualTo(1));
        Assert.That(fragileWarrior.Health, Is.EqualTo(1));
        Assert.That(fragileWarrior.CloneForUndoSnapshot().MaxUnitHealth, Is.EqualTo(1));

        StarSystemMap systemMap = StarSystemGenerator.Generate(new HexMapDimensions(16, 12, wrapsEastWest: false), WorldSeed.Default);
        systemMap.Fog.RevealRadius(systemMap.MoonCoord, 1);
        var starStockpile = new ResourceStockpile(fusionFuel: int.MaxValue);
        var starSession = new StarSystemTurnSession(systemMap, stockpile: starStockpile, hasSpaceport: true, contentCatalog: creditTestCatalog);
        starSession.EndTurn();
        Assert.That(starStockpile.Get(ResourceKind.FusionFuel), Is.EqualTo(int.MaxValue));
    }
}
