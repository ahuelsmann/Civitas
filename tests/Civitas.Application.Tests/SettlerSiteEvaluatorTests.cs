using Civitas.Application.Presentation;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class SettlerSiteEvaluatorTests
{
    [Test]
    public void EvaluateTileScoresRiverAndResourceRichGrasslandAbovePlainDesert()
    {
        var dims = new HexMapDimensions(9, 9, wrapsEastWest: false);
        var terrain = Enumerable.Repeat(TerrainKind.Desert, dims.TotalTiles).ToArray();
        var deposits = new TileResourceDeposit?[dims.TotalTiles];
        var rivers = new bool[dims.TotalTiles];

        HexCoord richSite = HexCoord.FromOffset(2, 2);
        HexCoord desertSite = HexCoord.FromOffset(6, 6);

        int richIdx = ToIndex(dims, richSite);
        terrain[richIdx] = TerrainKind.Grassland;
        rivers[richIdx] = true;
        deposits[richIdx] = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Wheat);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dims.TryResolveNeighbor(richSite, dir, out HexCoord n))
            {
                int nIdx = ToIndex(dims, n);
                terrain[nIdx] = TerrainKind.Grassland;
            }
        }

        HexCoord goldNeighbor = richSite.Neighbor(HexDirection.East);
        deposits[ToIndex(dims, goldNeighbor)] =
            new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Gold);

        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            settlerStart: richSite,
            settlerMaxMovementPoints: 2,
            resourceDeposits: deposits,
            initialStockpile: null,
            progressionGraph: null,
            worldSeed: new WorldSeed(42UL),
            riverTiles: rivers);

        SettlerSiteCandidate richEval = SettlerSiteEvaluator.EvaluateTile(session, richSite, respectFogOfWar: false);
        SettlerSiteCandidate desertEval = SettlerSiteEvaluator.EvaluateTile(session, desertSite, respectFogOfWar: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(richEval.IsValidSettleSite, Is.True);
            Assert.That(richEval.HasFreshWater, Is.True);
            Assert.That(richEval.HasRiverOnTile, Is.True);
            Assert.That(richEval.ResourceDepositCount, Is.EqualTo(2));
            Assert.That(richEval.RingYield.Food, Is.GreaterThanOrEqualTo(9));
            Assert.That(richEval.RingYield.Credits, Is.GreaterThanOrEqualTo(2));
            Assert.That(desertEval.IsValidSettleSite, Is.True);
            Assert.That(richEval.Score, Is.GreaterThan(desertEval.Score));
            Assert.That(richEval.FormattedYieldSummary, Does.Contain("F").And.Contain("C"));
        }
    }

    [Test]
    public void EvaluateTileRejectsWaterImpassableAlreadySettledAndUnexploredTiles()
    {
        var dims = new HexMapDimensions(8, 8, wrapsEastWest: false);
        var terrain = Enumerable.Repeat(TerrainKind.Grassland, dims.TotalTiles).ToArray();

        HexCoord waterCoord = HexCoord.FromOffset(1, 1);
        HexCoord coastCoord = HexCoord.FromOffset(2, 1);
        HexCoord mountainCoord = HexCoord.FromOffset(3, 1);
        HexCoord volcanoCoord = HexCoord.FromOffset(4, 1);
        HexCoord settledCoord = HexCoord.FromOffset(1, 3);
        HexCoord siteCoord = HexCoord.FromOffset(5, 3);
        HexCoord unexploredCoord = HexCoord.FromOffset(7, 7);

        terrain[ToIndex(dims, waterCoord)] = TerrainKind.Ocean;
        terrain[ToIndex(dims, coastCoord)] = TerrainKind.Coast;
        terrain[ToIndex(dims, mountainCoord)] = TerrainKind.Mountain;
        terrain[ToIndex(dims, volcanoCoord)] = TerrainKind.Volcano;

        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            settlerStart: settledCoord,
            initialStockpile: new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100));

        Assert.That(session.TrySettle(), Is.True);
        Assert.That(session.TryEstablishSpecializedSite(siteCoord, SpecializedSiteKind.BorderPost), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, waterCoord, respectFogOfWar: false).IsValidSettleSite, Is.False);
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, coastCoord, respectFogOfWar: false).IsValidSettleSite, Is.False);
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, mountainCoord, respectFogOfWar: false).IsValidSettleSite, Is.False);
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, volcanoCoord, respectFogOfWar: false).IsValidSettleSite, Is.False);
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, settledCoord, respectFogOfWar: false).IsValidSettleSite, Is.False);
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, siteCoord, respectFogOfWar: false).IsValidSettleSite, Is.False);
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, new HexCoord(-1, -1), respectFogOfWar: false).IsValidSettleSite, Is.False);
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, unexploredCoord, respectFogOfWar: true).IsValidSettleSite, Is.False);
            Assert.That(SettlerSiteEvaluator.EvaluateTile(session, unexploredCoord, respectFogOfWar: false).IsValidSettleSite, Is.True);
        }
    }

    [Test]
    public void FindTopSitesUsesDeterministicTieBreakingAndRespectsSpacing()
    {
        var dims = new HexMapDimensions(7, 7, wrapsEastWest: false);
        var terrain = Enumerable.Repeat(TerrainKind.Grassland, dims.TotalTiles).ToArray();

        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            settlerStart: HexCoord.FromOffset(3, 3));

        IReadOnlyList<SettlerSiteCandidate> unspacedA = SettlerSiteEvaluator.FindTopSites(
            session,
            maxResults: 6,
            respectFogOfWar: false,
            minSpacingBetweenSites: 0);
        IReadOnlyList<SettlerSiteCandidate> unspacedB = SettlerSiteEvaluator.FindTopSites(
            session,
            maxResults: 6,
            respectFogOfWar: false,
            minSpacingBetweenSites: 0);

        IReadOnlyList<SettlerSiteCandidate> spaced = SettlerSiteEvaluator.FindTopSites(
            session,
            maxResults: 4,
            respectFogOfWar: false,
            minSpacingBetweenSites: 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(unspacedA, Has.Count.EqualTo(6));
            Assert.That(unspacedA, Is.EqualTo(unspacedB));
            // Interior tiles (row 1..5, col 1..5) have 6 neighbors and tie identically, so top spot is (1,1) deterministically.
            Assert.That(unspacedA[0].Coord, Is.EqualTo(HexCoord.FromOffset(1, 1)));
            Assert.That(unspacedA[1].Coord, Is.EqualTo(HexCoord.FromOffset(2, 1)));

            Assert.That(spaced, Has.Count.EqualTo(4));
            for (int i = 0; i < spaced.Count; i++)
            {
                for (int j = i + 1; j < spaced.Count; j++)
                {
                    Assert.That(spaced[i].Coord.DistanceTo(spaced[j].Coord), Is.GreaterThanOrEqualTo(2));
                }
            }
        }
    }

    [Test]
    public void FormatCompactYieldSummaryFormatsNonZeroYieldsAndZeroFallback()
    {
        var mixed = new ResourceYield(food: 4, materials: 2, energy: 1, credits: 3);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(SettlerSiteEvaluator.FormatCompactYieldSummary(mixed), Is.EqualTo("+4F +2M +1E +3C"));
            Assert.That(SettlerSiteEvaluator.FormatCompactYieldSummary(ResourceYield.Zero), Is.EqualTo("0"));
        }
    }

    [Test]
    public void EvaluateTileAndCalculateTileYieldDoNotLeakUnexploredRiversOrVolcanoes()
    {
        var dims = new HexMapDimensions(12, 12, wrapsEastWest: false);
        var terrainNoVolcano = Enumerable.Repeat(TerrainKind.Grassland, dims.TotalTiles).ToArray();
        var terrainWithVolcano = (TerrainKind[])terrainNoVolcano.Clone();
        var riversNone = new bool[dims.TotalTiles];
        var riversHidden = new bool[dims.TotalTiles];

        // Settler at (1,1) has vision radius 2; (4,1) is visible/explored? Wait: distance from (1,1) to (3,1) is 2 (visible),
        // while (4,1) is at distance 3 (unexplored!).
        HexCoord settlerPos = HexCoord.FromOffset(1, 1);
        HexCoord frontierTile = HexCoord.FromOffset(3, 1);
        HexCoord hiddenNeighbor = HexCoord.FromOffset(4, 1);

        int hiddenIdx = ToIndex(dims, hiddenNeighbor);
        terrainWithVolcano[hiddenIdx] = TerrainKind.Volcano;
        riversHidden[hiddenIdx] = true;

        var sessionBaseline = new PlanetTurnSession(
            dims,
            terrainNoVolcano,
            new BorderGrid(dims),
            settlerStart: settlerPos,
            settlerMaxMovementPoints: 2,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            worldSeed: new WorldSeed(77UL),
            riverTiles: riversNone);

        var sessionHiddenHazards = new PlanetTurnSession(
            dims,
            terrainWithVolcano,
            new BorderGrid(dims),
            settlerStart: settlerPos,
            settlerMaxMovementPoints: 2,
            resourceDeposits: null,
            initialStockpile: null,
            progressionGraph: null,
            worldSeed: new WorldSeed(77UL),
            riverTiles: riversHidden);

        SettlerSiteCandidate evalBase = SettlerSiteEvaluator.EvaluateTile(sessionBaseline, frontierTile, respectFogOfWar: true);
        SettlerSiteCandidate evalHidden = SettlerSiteEvaluator.EvaluateTile(sessionHiddenHazards, frontierTile, respectFogOfWar: true);
        ResourceYield yieldBase = SettlerSiteEvaluator.CalculateTileYield(sessionBaseline, frontierTile, respectFogOfWar: true);
        ResourceYield yieldHidden = SettlerSiteEvaluator.CalculateTileYield(sessionHiddenHazards, frontierTile, respectFogOfWar: true);
        ResourceYield yieldRevealed = SettlerSiteEvaluator.CalculateTileYield(sessionHiddenHazards, frontierTile, respectFogOfWar: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sessionHiddenHazards.Fog.GetVisibility(4, 1), Is.EqualTo(VisibilityState.Unexplored));
            Assert.That(evalHidden.HasFreshWater, Is.False);
            Assert.That(evalHidden.Score, Is.EqualTo(evalBase.Score));
            Assert.That(yieldHidden, Is.EqualTo(yieldBase));
            Assert.That(yieldRevealed.Food, Is.EqualTo(yieldBase.Food + 1));
        }
    }

    [Test]
    public void EvaluateTileDeduplicatesCanonicalNeighborsOnTwoColumnWrappedMap()
    {
        var dims = new HexMapDimensions(2, 4, wrapsEastWest: true);
        var terrain = Enumerable.Repeat(TerrainKind.Grassland, dims.TotalTiles).ToArray();
        var deposits = new TileResourceDeposit?[dims.TotalTiles];

        HexCoord candidate = HexCoord.FromOffset(0, 1);
        HexCoord eastNeighbor = HexCoord.FromOffset(1, 1);
        deposits[ToIndex(dims, eastNeighbor)] = new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold);

        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            settlerStart: candidate,
            settlerMaxMovementPoints: 2,
            resourceDeposits: deposits);

        SettlerSiteCandidate eval = SettlerSiteEvaluator.EvaluateTile(session, candidate, respectFogOfWar: false);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(eval.IsValidSettleSite, Is.True);
            Assert.That(eval.ResourceDepositCount, Is.EqualTo(1));
            Assert.That(eval.RingYield.Credits, Is.EqualTo(3));
        }
    }

    [Test]
    public void EvaluateTileHandlesHugeDepositsWithoutOverflow()
    {
        var dims = new HexMapDimensions(5, 5, wrapsEastWest: false);
        var terrain = Enumerable.Repeat(TerrainKind.Grassland, dims.TotalTiles).ToArray();
        var deposits = new TileResourceDeposit?[dims.TotalTiles];

        HexCoord mega = HexCoord.FromOffset(2, 2);
        HexCoord normal = HexCoord.FromOffset(4, 4);
        deposits[ToIndex(dims, mega)] = new TileResourceDeposit(ResourceKind.Credits, int.MaxValue / 2, flavor: ResourceDepositFlavor.Gold);
        deposits[ToIndex(dims, mega.Neighbor(HexDirection.East))] = new TileResourceDeposit(ResourceKind.Credits, int.MaxValue / 2, flavor: ResourceDepositFlavor.Gold);
        deposits[ToIndex(dims, mega.Neighbor(HexDirection.West))] = new TileResourceDeposit(ResourceKind.Credits, int.MaxValue / 2, flavor: ResourceDepositFlavor.Gold);

        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            settlerStart: mega,
            settlerMaxMovementPoints: 2,
            resourceDeposits: deposits);

        SettlerSiteCandidate megaEval = SettlerSiteEvaluator.EvaluateTile(session, mega, respectFogOfWar: false);
        SettlerSiteCandidate normalEval = SettlerSiteEvaluator.EvaluateTile(session, normal, respectFogOfWar: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(megaEval.IsValidSettleSite, Is.True);
            Assert.That(megaEval.RingYield.Credits, Is.EqualTo(int.MaxValue));
            Assert.That(megaEval.Score, Is.EqualTo(int.MaxValue));
            Assert.That(megaEval.Score, Is.GreaterThan(normalEval.Score));
        }
    }

    private static int ToIndex(HexMapDimensions dims, HexCoord coord)
    {
        (int col, int row) = coord.ToOffset();
        return (row * dims.Width) + col;
    }
}
