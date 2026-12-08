using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Improvements;

[TestFixture]
internal sealed class TileImprovementSessionTests
{
    [Test]
    public void SessionTerraformingAndImprovementsUpdateTerrainYieldsAndMovementCosts()
    {
        var dims = new HexMapDimensions(width: 14, height: 10, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);

        HexCoord startCoord = HexCoord.FromOffset(4, 4);
        HexCoord marshCoord = HexCoord.FromOffset(5, 4);
        HexCoord desertCoord = HexCoord.FromOffset(6, 4);
        HexCoord hillCoord = HexCoord.FromOffset(3, 4);
        HexCoord grapeCoord = HexCoord.FromOffset(4, 5);
        HexCoord coastFishCoord = HexCoord.FromOffset(3, 5);
        HexCoord oilCoord = HexCoord.FromOffset(4, 3);
        HexCoord mountainCoord = HexCoord.FromOffset(2, 2);

        terrain[(4 * dims.Width) + 5] = TerrainKind.Marsh;
        terrain[(4 * dims.Width) + 6] = TerrainKind.DesertDunes;
        terrain[(4 * dims.Width) + 3] = TerrainKind.Hills;
        terrain[(5 * dims.Width) + 4] = TerrainKind.Plains;
        terrain[(5 * dims.Width) + 3] = TerrainKind.Coast;
        terrain[(3 * dims.Width) + 4] = TerrainKind.Desert;
        terrain[(2 * dims.Width) + 2] = TerrainKind.Mountain;

        var deposits = new TileResourceDeposit?[dims.TotalTiles];
        deposits[(5 * dims.Width) + 4] = new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Grapes);
        deposits[(5 * dims.Width) + 3] = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Fish);
        deposits[(3 * dims.Width) + 4] = new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil);
        deposits[(4 * dims.Width) + 3] = new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Iron);

        var stockpile = new ResourceStockpile(food: 20, materials: 40, energy: 10, credits: 80);
        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            startCoord,
            resourceDeposits: deposits,
            initialStockpile: stockpile);

        // Settle Pioneer Camp at (4,4) and Outpost at (1,1) before measuring baseline turn yield.
        Assert.That(session.TrySettle(), Is.True);
        HexCoord siteCoord = HexCoord.FromOffset(1, 1);
        Assert.That(session.TryEstablishSpecializedSite(siteCoord, SpecializedSiteKind.Outpost), Is.True);
        ResourceYield yieldBefore = session.CalculateTurnYield();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.TileImprovements.Length, Is.EqualTo(dims.TotalTiles));
            Assert.That(session.GetTileImprovement(4, 4), Is.EqualTo(TileImprovementKind.None));
            Assert.That(session.GetTileImprovement(marshCoord), Is.EqualTo(TileImprovementKind.None));

            // Cannot build improvement on settlement tile or out of bounds.
            Assert.That(session.ResolveAvailableTileImprovement(startCoord), Is.EqualTo(TileImprovementKind.None));
            Assert.That(session.ResolveAvailableTileImprovement(HexCoord.FromOffset(99, 99)), Is.EqualTo(TileImprovementKind.None));
            Assert.That(session.CanBuildTileImprovement(startCoord, TileImprovementKind.Farm), Is.False);
            Assert.That(session.TryBuildTileImprovement(startCoord, TileImprovementKind.Farm), Is.False);
            Assert.That(session.CanBuildTileImprovement(hillCoord, TileImprovementKind.None), Is.False);
            Assert.That(session.TryBuildTileImprovement(hillCoord, TileImprovementKind.None), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => session.CanBuildTileImprovement(hillCoord, (TileImprovementKind)99));

            // Cannot build on specialized site.
            Assert.That(session.ResolveAvailableTileImprovement(siteCoord), Is.EqualTo(TileImprovementKind.None));
            Assert.That(session.CanBuildTileImprovement(siteCoord, TileImprovementKind.Farm), Is.False);

            // Drain Marsh at (5,4) -> Grassland.
            Assert.That(session.CanTerraformTile(marshCoord), Is.True);
            Assert.That(session.TryTerraformTile(marshCoord), Is.True);
            Assert.That(session.GetTerrain(marshCoord), Is.EqualTo(TerrainKind.Grassland));
            Assert.That(session.GetTerrain(marshCoord).GetMovementCost(), Is.EqualTo(1));

            // Irrigate DesertDunes at (6,4) -> Plains.
            Assert.That(session.TryTerraformTile(desertCoord), Is.True);
            Assert.That(session.GetTerrain(desertCoord), Is.EqualTo(TerrainKind.Plains));

            // Build Farm on drained (5,4), Mine on Iron Hills (4,3)->(3,4), Plantation on Grapes (4,5), OilWell on (4,3), FishingBoats on (5,5).
            Assert.That(session.ResolveAvailableTileImprovement(marshCoord), Is.EqualTo(TileImprovementKind.Farm));
            Assert.That(session.TryBuildTileImprovement(marshCoord, TileImprovementKind.Farm), Is.True);
            Assert.That(session.GetTileImprovement(5, 4), Is.EqualTo(TileImprovementKind.Farm));

            // Cannot plant forest on Grassland with an incompatible Farm!
            Assert.That(session.CanTerraformTile(marshCoord), Is.False);
            Assert.That(session.TryTerraformTile(marshCoord), Is.False);

            // Cannot build duplicate improvement or build on Mountain.
            Assert.That(session.CanBuildTileImprovement(marshCoord, TileImprovementKind.Farm), Is.False);
            Assert.That(session.CanBuildTileImprovement(mountainCoord, TileImprovementKind.Mine), Is.False);
            Assert.That(session.TryTerraformTile(mountainCoord), Is.False);
            Assert.That(session.CanTerraformTile(HexCoord.FromOffset(99, 99)), Is.False);

            Assert.That(session.TryBuildTileImprovement(hillCoord, TileImprovementKind.Mine), Is.True);
            Assert.That(session.TryBuildTileImprovement(grapeCoord, TileImprovementKind.Plantation), Is.True);
            Assert.That(session.TryBuildTileImprovement(oilCoord, TileImprovementKind.OilWell), Is.True);
            Assert.That(session.TryBuildTileImprovement(coastFishCoord, TileImprovementKind.FishingBoats), Is.True);

            // Verify tile yields & total turn yield rolled up!
            // Farm +2F, Mine(Iron) +2M, Plantation(Grapes) +2C, OilWell +3E, FishingBoats(Fish) +2F.
            Assert.That(session.CalculateTileYield(marshCoord), Is.EqualTo(new ResourceYield(food: 3)));
            Assert.That(session.CalculateTileYield(hillCoord), Is.EqualTo(new ResourceYield(materials: 5)));
            Assert.That(session.CalculateTileYield(grapeCoord), Is.EqualTo(new ResourceYield(food: 1, credits: 4)));
            Assert.That(session.CalculateTileYield(oilCoord), Is.EqualTo(new ResourceYield(energy: 6)));
            Assert.That(session.CalculateTileYield(coastFishCoord), Is.EqualTo(new ResourceYield(food: 5)));

            ResourceYield yieldAfter = session.CalculateTurnYield();
            Assert.That(yieldAfter.Food, Is.EqualTo(yieldBefore.Food + 4));
            Assert.That(yieldAfter.Materials, Is.EqualTo(yieldBefore.Materials + 2));
            Assert.That(yieldAfter.Energy, Is.EqualTo(yieldBefore.Energy + 3));
            Assert.That(yieldAfter.Credits, Is.EqualTo(yieldBefore.Credits + 2));
        }
    }

    [Test]
    public void RoadBuilderCanExecuteTerraformAndBuildImprovementViaSession()
    {
        var dims = new HexMapDimensions(width: 14, height: 10, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        HexCoord startCoord = HexCoord.FromOffset(4, 4);
        HexCoord jungleCoord = HexCoord.FromOffset(5, 4);
        HexCoord coastCoord = HexCoord.FromOffset(6, 4);

        terrain[(4 * dims.Width) + 5] = TerrainKind.Jungle;
        terrain[(4 * dims.Width) + 6] = TerrainKind.Coast;

        var deposits = new TileResourceDeposit?[dims.TotalTiles];
        deposits[(4 * dims.Width) + 6] = new TileResourceDeposit(
            ResourceKind.Credits,
            3,
            flavor: ResourceDepositFlavor.Pearls);

        var stockpile = new ResourceStockpile(food: 20, materials: 30, energy: 10, credits: 50);
        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            startCoord,
            resourceDeposits: deposits,
            initialStockpile: stockpile);

        PlanetaryUnitState? builder = session.RecruitUnit(UnitKind.RoadBuilder, startCoord);
        Assert.That(builder, Is.Not.Null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.TryMoveUnit(builder!.Id, jungleCoord), Is.True);

            // Clear Jungle -> Grassland via RoadBuilder.
            Assert.That(session.TryExecuteUnitAction(builder.Id, UnitActionKind.Terraform), Is.True);
            Assert.That(session.LastUnitActionResult?.TerrainTransformed, Is.True);
            Assert.That(session.LastUnitActionResult?.ResultingTerrain, Is.EqualTo(TerrainKind.Grassland));
            Assert.That(session.GetTerrain(jungleCoord), Is.EqualTo(TerrainKind.Grassland));

            // Build Farm on cleared Grassland via RoadBuilder.
            Assert.That(session.TryExecuteUnitAction(builder.Id, UnitActionKind.BuildImprovement), Is.True);
            Assert.That(session.LastUnitActionResult?.ImprovementBuilt, Is.True);
            Assert.That(session.LastUnitActionResult?.BuiltImprovementKind, Is.EqualTo(TileImprovementKind.Farm));
            Assert.That(session.GetTileImprovement(jungleCoord), Is.EqualTo(TileImprovementKind.Farm));

            // Deploy FishingBoats on adjacent Coast Pearls tile.
            builder.ResetTurnPoints();
            Assert.That(session.TryExecuteUnitAction(builder.Id, UnitActionKind.BuildImprovement, coastCoord), Is.True);
            Assert.That(session.GetTileImprovement(coastCoord), Is.EqualTo(TileImprovementKind.FishingBoats));
        }
    }

    [Test]
    public void SessionTerraformingAndBuildingRejectInsufficientStockpile()
    {
        var dims = new HexMapDimensions(width: 10, height: 8, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Marsh);
        terrain[(3 * dims.Width) + 4] = TerrainKind.Hills;
        HexCoord startCoord = HexCoord.FromOffset(3, 3);
        var poorStockpile = new ResourceStockpile(food: 0, materials: 1, energy: 0, credits: 1);
        var session = new PlanetTurnSession(dims, terrain, new BorderGrid(dims), startCoord, initialStockpile: poorStockpile);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.CanTerraformTile(startCoord, checkCost: true), Is.False);
            Assert.That(session.CanTerraformTile(startCoord, checkCost: false), Is.True);
            Assert.That(session.TryTerraformTile(startCoord), Is.False);
            Assert.That(session.GetTerrain(startCoord), Is.EqualTo(TerrainKind.Marsh));

            HexCoord hillCoord = HexCoord.FromOffset(4, 3);
            Assert.That(session.CanBuildTileImprovement(hillCoord, TileImprovementKind.Mine, checkCost: true), Is.False);
            Assert.That(session.CanBuildTileImprovement(hillCoord, TileImprovementKind.Mine, checkCost: false), Is.True);
            Assert.That(session.TryBuildTileImprovement(hillCoord, TileImprovementKind.Mine), Is.False);
            Assert.That(session.GetTileImprovement(hillCoord), Is.EqualTo(TileImprovementKind.None));
        }
    }

    [Test]
    public void SettlingOrEstablishingSiteOnImprovedTileClearsExistingImprovementAndBlocksRivalBorders()
    {
        var dims = new HexMapDimensions(width: 14, height: 10, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        terrain[(4 * dims.Width) + 5] = TerrainKind.Marsh;

        HexCoord startCoord = HexCoord.FromOffset(4, 4);
        HexCoord siteCoord = HexCoord.FromOffset(6, 4);
        HexCoord rivalCoord = HexCoord.FromOffset(5, 4);
        var borderGrid = new BorderGrid(dims);
        var stockpile = new ResourceStockpile(food: 40, materials: 50, energy: 20, credits: 100);
        var session = new PlanetTurnSession(dims, terrain, borderGrid, startCoord, initialStockpile: stockpile);
        session.EnableRivalNations(WorldSeed.Default, rivalCount: 1);
        session.RivalNations[0].AddOwnedBorderCoord(rivalCoord);

        // Build Farm on startCoord and siteCoord before founding settlements/sites.
        Assert.That(session.TryBuildTileImprovement(startCoord, TileImprovementKind.Farm), Is.True);
        Assert.That(session.TryBuildTileImprovement(siteCoord, TileImprovementKind.Farm), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.GetTileImprovement(startCoord), Is.EqualTo(TileImprovementKind.Farm));
            Assert.That(session.GetTileImprovement(siteCoord), Is.EqualTo(TileImprovementKind.Farm));

            // Rival border tile cannot be terraformed or improved.
            Assert.That(session.CanTerraformTile(rivalCoord), Is.False);
            Assert.That(session.TryTerraformTile(rivalCoord), Is.False);
            Assert.That(session.ResolveAvailableTileImprovement(rivalCoord), Is.EqualTo(TileImprovementKind.None));
            Assert.That(session.CanBuildTileImprovement(rivalCoord, TileImprovementKind.Farm), Is.False);

            // Founding Pioneer Camp via TrySettle clears pre-existing improvement on startCoord.
            Assert.That(session.TrySettle(), Is.True);
            Assert.That(session.GetTileImprovement(startCoord), Is.EqualTo(TileImprovementKind.None));

            // Establishing SpecializedSite clears pre-existing improvement on siteCoord.
            Assert.That(session.TryEstablishSpecializedSite(siteCoord, SpecializedSiteKind.Outpost), Is.True);
            Assert.That(session.GetTileImprovement(siteCoord), Is.EqualTo(TileImprovementKind.None));
        }
    }
}
