using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Improvements;

[TestFixture]
internal sealed class TileImprovementAndTerraformingTests
{
    [Test]
    public void ImprovementCatalogDefinesAllFiveBuildableKindsWithExactYieldsAndEligibility()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(TileImprovementKindExtensions.AllBuildable, Has.Count.EqualTo(5));
            Assert.That(TileImprovementCatalog.All, Has.Count.EqualTo(5));

            Assert.That(TileImprovementKind.None.GetDisplayName(), Is.EqualTo("None"));
            Assert.That(TileImprovementKind.Mine.GetDisplayName(), Is.EqualTo("Mine"));
            Assert.That(TileImprovementKind.Farm.GetDisplayName(), Is.EqualTo("Farm"));
            Assert.That(TileImprovementKind.Plantation.GetDisplayName(), Is.EqualTo("Plantation"));
            Assert.That(TileImprovementKind.OilWell.GetDisplayName(), Is.EqualTo("Oil Well"));
            Assert.That(TileImprovementKind.FishingBoats.GetDisplayName(), Is.EqualTo("Fishing Boats"));

            Assert.That(TileImprovementKind.FishingBoats.IsWaterImprovement(), Is.True);
            Assert.That(TileImprovementKind.Mine.IsWaterImprovement(), Is.False);

            // Mine bonuses & eligibility
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Mine, TerrainKind.Hills, null), Is.True);
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Hills, null), Is.EqualTo(new ResourceYield(materials: 1)));

            var coal = new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal);
            var iron = new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Iron);
            var gold = new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold);
            var gems = new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gems);
            var uranium = new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium);
            var stone = new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Stone);

            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Forest, coal), Is.EqualTo(new ResourceYield(energy: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Hills, iron), Is.EqualTo(new ResourceYield(materials: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Desert, gold), Is.EqualTo(new ResourceYield(credits: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Jungle, gems), Is.EqualTo(new ResourceYield(credits: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Tundra, uranium), Is.EqualTo(new ResourceYield(energy: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Hills, stone), Is.EqualTo(new ResourceYield(materials: 1)));

            // Mine cannot be built on Mountain (impassable) or Ocean
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Mine, TerrainKind.Mountain, iron), Is.False);
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Mine, TerrainKind.Ocean, null), Is.False);
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Mountain, iron), Is.EqualTo(ResourceYield.Zero));

            // Farm bonuses & eligibility
            var wheat = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Wheat);
            var cattle = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Cattle);
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Farm, TerrainKind.Grassland, null), Is.True);
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Farm, TerrainKind.Plains, null), Is.True);
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Farm, TerrainKind.Desert, null), Is.False);
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Farm, TerrainKind.Forest, wheat), Is.True);
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Farm, TerrainKind.Grassland, null), Is.EqualTo(new ResourceYield(food: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Farm, TerrainKind.Plains, wheat), Is.EqualTo(new ResourceYield(food: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Farm, TerrainKind.Grassland, cattle), Is.EqualTo(new ResourceYield(food: 2)));

            // Plantation bonuses & eligibility
            var bananas = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Bananas);
            var dates = new TileResourceDeposit(ResourceKind.Food, 3, flavor: ResourceDepositFlavor.Dates);
            var grapes = new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Grapes);
            var spices = new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices);
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Plantation, TerrainKind.Grassland, null), Is.False);
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Plantation, TerrainKind.Jungle, bananas), Is.EqualTo(new ResourceYield(food: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Plantation, TerrainKind.Oasis, dates), Is.EqualTo(new ResourceYield(food: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Plantation, TerrainKind.Plains, grapes), Is.EqualTo(new ResourceYield(credits: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Plantation, TerrainKind.Marsh, spices), Is.EqualTo(new ResourceYield(credits: 2)));

            // OilWell bonuses & eligibility
            var oil = new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil);
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.OilWell, TerrainKind.Desert, null), Is.False);
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.OilWell, TerrainKind.Desert, oil), Is.EqualTo(new ResourceYield(energy: 3)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.OilWell, TerrainKind.Coast, oil), Is.EqualTo(new ResourceYield(energy: 3)));

            // FishingBoats bonuses & eligibility
            var fish = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Fish);
            var tuna = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools);
            var whales = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Whales, secondaryKind: ResourceKind.Credits, secondaryYieldPerTurn: 1);
            var pearls = new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Pearls);

            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.FishingBoats, TerrainKind.Coast, null), Is.False);
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.FishingBoats, TerrainKind.Grassland, fish), Is.False);
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.FishingBoats, TerrainKind.Coast, fish), Is.EqualTo(new ResourceYield(food: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.FishingBoats, TerrainKind.Ocean, tuna), Is.EqualTo(new ResourceYield(food: 2)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.FishingBoats, TerrainKind.Ocean, whales), Is.EqualTo(new ResourceYield(food: 2, credits: 1)));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.FishingBoats, TerrainKind.CoralReef, pearls), Is.EqualTo(new ResourceYield(food: 2, credits: 1)));

            // None has zero yield bonus and non-zero build costs exist for all buildable kinds.
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.None, TerrainKind.Grassland, null), Is.False);
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.None, TerrainKind.Grassland, null), Is.EqualTo(ResourceYield.Zero));
            foreach (TileImprovementKind kind in TileImprovementKindExtensions.AllBuildable)
            {
                Assert.That(TileImprovementCatalog.GetBuildCost(kind).TotalPlanetary, Is.GreaterThan(0));
            }
        }
    }

    [Test]
    public void ResolveBestAndAvailableImprovementsPrioritizeDepositsOverGenericTerrain()
    {
        var grapes = new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Grapes);
        var oil = new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil);
        var fish = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Fish);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.Hills, grapes), Is.EqualTo(TileImprovementKind.Plantation));
            Assert.That(TileImprovementCatalog.GetAvailableImprovements(TerrainKind.Hills, grapes), Is.EqualTo(new[] { TileImprovementKind.Plantation, TileImprovementKind.Mine }));
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.Plains, grapes), Is.EqualTo(TileImprovementKind.Plantation));
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.Hills, null), Is.EqualTo(TileImprovementKind.Mine));
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.Grassland, null), Is.EqualTo(TileImprovementKind.Farm));
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.DesertDunes, oil), Is.EqualTo(TileImprovementKind.OilWell));
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.Coast, fish), Is.EqualTo(TileImprovementKind.FishingBoats));
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.Desert, null), Is.EqualTo(TileImprovementKind.None));
            Assert.That(TileImprovementCatalog.GetAvailableImprovements(TerrainKind.Ocean, null), Is.Empty);
        }
    }

    [Test]
    public void TerrainTransformationCatalogCoversAllRulesDeterministically()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(TerrainTransformationCatalog.AllRules, Has.Count.EqualTo(8));

            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Marsh).TargetTerrain, Is.EqualTo(TerrainKind.Grassland));
            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Marsh).ActionLabel, Is.EqualTo("Drain Marsh"));

            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Jungle).TargetTerrain, Is.EqualTo(TerrainKind.Grassland));
            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Jungle).ActionLabel, Is.EqualTo("Clear Jungle"));

            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Forest).TargetTerrain, Is.EqualTo(TerrainKind.Grassland));
            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Forest).ActionLabel, Is.EqualTo("Clear Forest"));

            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Grassland).TargetTerrain, Is.EqualTo(TerrainKind.Forest));
            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Grassland).ActionLabel, Is.EqualTo("Plant Forest"));

            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Desert).TargetTerrain, Is.EqualTo(TerrainKind.Plains));
            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Desert).ActionLabel, Is.EqualTo("Irrigate Desert"));

            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.DesertDunes).TargetTerrain, Is.EqualTo(TerrainKind.Plains));
            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.DesertDunes).ActionLabel, Is.EqualTo("Irrigate Desert"));

            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Tundra).TargetTerrain, Is.EqualTo(TerrainKind.Plains));
            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Tundra).ActionLabel, Is.EqualTo("Cultivate Frostland"));

            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Snow).TargetTerrain, Is.EqualTo(TerrainKind.Plains));
            Assert.That(TerrainTransformationCatalog.GetRule(TerrainKind.Snow).ActionLabel, Is.EqualTo("Cultivate Frostland"));

            foreach (TerrainTransformationRule rule in TerrainTransformationCatalog.AllRules)
            {
                Assert.That(TerrainTransformationCatalog.CanTransform(rule.SourceTerrain), Is.True);
                Assert.That(rule.BuildCost.TotalPlanetary, Is.GreaterThan(0));
            }

            Assert.That(TerrainTransformationCatalog.CanTransform(TerrainKind.Mountain), Is.False);
            Assert.That(TerrainTransformationCatalog.CanTransform(TerrainKind.Ocean), Is.False);
            Assert.That(TerrainTransformationCatalog.CanTransform(TerrainKind.Plains), Is.False);
            Assert.That(TerrainTransformationCatalog.TryGetRule(TerrainKind.Hills, out _), Is.False);
        }
    }

    [Test]
    public void ValidationGuardsRejectInvalidArgumentsAndUndefinedEnums()
    {
        TileImprovementSpec mineSpec = TileImprovementCatalog.GetSpec(TileImprovementKind.Mine);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ((TileImprovementKind)99).GetDisplayName());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((TileImprovementKind)99).IsWaterImprovement());
            Assert.Throws<ArgumentOutOfRangeException>(() => TileImprovementCatalog.GetSpec(TileImprovementKind.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => TileImprovementCatalog.GetSpec((TileImprovementKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => TileImprovementCatalog.CanBuild((TileImprovementKind)99, TerrainKind.Grassland, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => TileImprovementCatalog.GetYieldBonus((TileImprovementKind)99, TerrainKind.Grassland, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => mineSpec.CanBuildOn((TerrainKind)99, null));

            Assert.Throws<ArgumentOutOfRangeException>(() => new TileImprovementSpec(
                TileImprovementKind.None, "None", ResourceYield.Zero, ResourceYield.Zero, [], [], new Dictionary<ResourceDepositFlavor, ResourceYield>()));
            Assert.Throws<ArgumentException>(() => new TileImprovementSpec(
                TileImprovementKind.Mine, " ", ResourceYield.Zero, ResourceYield.Zero, [], [], new Dictionary<ResourceDepositFlavor, ResourceYield>()));
            Assert.Throws<ArgumentNullException>(() => new TileImprovementSpec(
                TileImprovementKind.Mine, "Mine", ResourceYield.Zero, ResourceYield.Zero, null!, [], new Dictionary<ResourceDepositFlavor, ResourceYield>()));
            Assert.Throws<ArgumentNullException>(() => new TileImprovementSpec(
                TileImprovementKind.Mine, "Mine", ResourceYield.Zero, ResourceYield.Zero, [], null!, new Dictionary<ResourceDepositFlavor, ResourceYield>()));
            Assert.Throws<ArgumentNullException>(() => new TileImprovementSpec(
                TileImprovementKind.Mine, "Mine", ResourceYield.Zero, ResourceYield.Zero, [], [], null!));

            Assert.Throws<ArgumentOutOfRangeException>(() => TerrainTransformationCatalog.CanTransform((TerrainKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => TerrainTransformationCatalog.TryGetRule((TerrainKind)99, out _));
            Assert.Throws<InvalidOperationException>(() => TerrainTransformationCatalog.GetRule(TerrainKind.Ocean));

            Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainTransformationRule((TerrainKind)99, TerrainKind.Grassland, "x", ResourceYield.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainTransformationRule(TerrainKind.Marsh, (TerrainKind)99, "x", ResourceYield.Zero));
            Assert.Throws<ArgumentException>(() => new TerrainTransformationRule(TerrainKind.Marsh, TerrainKind.Marsh, "x", ResourceYield.Zero));
            Assert.Throws<ArgumentException>(() => new TerrainTransformationRule(TerrainKind.Marsh, TerrainKind.Grassland, " ", ResourceYield.Zero));
        }
    }

    [Test]
    public void CatalogPassabilityGovernsLandAndDepositImprovementEligibilityAndActionExecution()
    {
        var biomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int mtnIdx = biomes.FindIndex(static b => b.TerrainType == TerrainKind.Mountain);
        BiomeDefinition mtn = biomes[mtnIdx];
        biomes[mtnIdx] = new BiomeDefinition(mtn.Id, mtn.TerrainType, mtn.DisplayNameKey, 2, mtn.BaseFood, mtn.BaseMaterials, mtn.BaseEnergy, mtn.BaseCredits, passable: true, mtn.Tags);
        int grassIdx = biomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        BiomeDefinition grass = biomes[grassIdx];
        biomes[grassIdx] = new BiomeDefinition(grass.Id, grass.TerrainType, grass.DisplayNameKey, 0, grass.BaseFood, grass.BaseMaterials, grass.BaseEnergy, grass.BaseCredits, passable: false, grass.Tags);
        var overrideCatalog = new GameContentCatalog(
            biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);

        var iron = new TileResourceDeposit(ResourceKind.Materials, 3, flavor: ResourceDepositFlavor.Iron);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Mine, TerrainKind.Mountain, iron, overrideCatalog), Is.True);
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.Mountain, iron, overrideCatalog), Is.EqualTo(TileImprovementKind.Mine));
            Assert.That(TileImprovementCatalog.GetYieldBonus(TileImprovementKind.Mine, TerrainKind.Mountain, iron, overrideCatalog).Materials, Is.GreaterThan(0));
            Assert.That(TileImprovementCatalog.CanBuild(TileImprovementKind.Farm, TerrainKind.Grassland, null, overrideCatalog), Is.False);
            Assert.That(TileImprovementCatalog.ResolveBestImprovement(TerrainKind.Grassland, null, overrideCatalog), Is.EqualTo(TileImprovementKind.None));
        }

        var dims = new HexMapDimensions(8, 6, wrapsEastWest: true);
        TerrainKind[] terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Plains);
        HexCoord mtnCoord = HexCoord.FromOffset(3, 2);
        terrain[dims.ResolveAxialIndex(mtnCoord, out _)] = TerrainKind.Mountain;
        TileResourceDeposit?[] deposits = new TileResourceDeposit?[dims.TotalTiles];
        deposits[dims.ResolveAxialIndex(mtnCoord, out _)] = iron;
        TileImprovementKind[] improvements = new TileImprovementKind[dims.TotalTiles];
        var fog = new FogGrid(dims);
        var borders = new BorderGrid(dims);
        var engineer = new PlanetaryUnitState(10, UnitKind.RoadBuilder, mtnCoord, PlanetaryUnitState.DefaultPlayerCivId);
        var context = new PlanetaryUnitActionContext(
            dims, terrain, fog, borders, [engineer], new HashSet<HexCoord>(), new Dictionary<int, SettlementStage>(),
            resourceDeposits: deposits, tileImprovements: improvements, stockpile: new ResourceStockpile(materials: 20, credits: 20),
            contentCatalog: overrideCatalog);

        UnitActionResult result = PlanetaryUnitActionResolver.Execute(engineer, UnitActionKind.BuildImprovement, mtnCoord, context);
        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.BuiltImprovementKind, Is.EqualTo(TileImprovementKind.Mine));
    }
}
