using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class AsyncCampaignGeneratorServiceTests
{
    [Test]
    public async Task GenerateCampaignAsyncProducesDeterministicStartingStateForIdenticalSeed()
    {
        var service = new AsyncCampaignGeneratorService();
        var request = new CampaignGenerationRequest(
            new WorldSeed(987654321UL),
            PlanetDimensions: new HexMapDimensions(20, 14, wrapsEastWest: true),
            StarSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
            GalaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
            InitialStockpile: new ResourceStockpile(food: 30, materials: 25, energy: 12, credits: 55),
            RivalCount: 1,
            RevealStartingSlice: true);

        MultiScaleCampaignSession first = await service.GenerateCampaignAsync(request).ConfigureAwait(false);
        MultiScaleCampaignSession second = await service.GenerateCampaignAsync(request).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.WorldSeed, Is.EqualTo(new WorldSeed(987654321UL)));
            Assert.That(second.HomePlanetMap.StartingSettlerCoord, Is.EqualTo(first.HomePlanetMap.StartingSettlerCoord));
            Assert.That(second.HomePlanetSession.Units.Count, Is.EqualTo(first.HomePlanetSession.Units.Count));
            Assert.That(first.EmpireStockpile.Get(ResourceKind.Credits), Is.EqualTo(55));
            Assert.That(
                first.HomePlanetSession.Fog.GetVisibility(first.HomePlanetMap.StartingSettlerCoord),
                Is.EqualTo(VisibilityState.Visible));
        }
    }

    [Test]
    public async Task GenerateCampaignAsyncSkipsSliceRevealWhenRevealStartingSliceIsFalse()
    {
        var service = new AsyncCampaignGeneratorService();
        var request = new CampaignGenerationRequest(
            new WorldSeed(12345UL),
            PlanetDimensions: new HexMapDimensions(20, 14, wrapsEastWest: true),
            StarSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
            GalaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
            RivalCount: 0,
            RevealStartingSlice: false);

        MultiScaleCampaignSession campaign = await service.GenerateCampaignAsync(request).ConfigureAwait(false);
        HexCoord start = campaign.HomePlanetMap.StartingSettlerCoord;
        HexCoord farTile = HexCoord.FromOffset(
            (start.ToOffset().Column + 10) % campaign.PlanetDimensions.Width,
            start.ToOffset().Row);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.HomePlanetSession.Fog.GetVisibility(start), Is.EqualTo(VisibilityState.Visible));
            Assert.That(campaign.HomePlanetSession.Fog.GetVisibility(farTile), Is.EqualTo(VisibilityState.Unexplored));
        }
    }

    [Test]
    public async Task GenerateCampaignAsyncValidatesArgumentsAndHonorsCancellation()
    {
        var service = new AsyncCampaignGeneratorService();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        _ = Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await service.GenerateCampaignAsync(null!).ConfigureAwait(false));

        _ = Assert.CatchAsync<OperationCanceledException>(async () =>
            await service.GenerateCampaignAsync(
                new CampaignGenerationRequest(WorldSeed.Default),
                cts.Token).ConfigureAwait(false));
    }

    [Test]
    public async Task GenerateCampaignAsyncDefaultsToGiant160x128PlanetWithRiversAndPois()
    {
        var service = new AsyncCampaignGeneratorService();
        MultiScaleCampaignSession campaign = await service
            .GenerateCampaignAsync(new CampaignGenerationRequest(WorldSeed.Default))
            .ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.PlanetDimensions, Is.EqualTo(new HexMapDimensions(160, 128, wrapsEastWest: true)));
            Assert.That(campaign.OuterPlanetDimensions, Is.EqualTo(new HexMapDimensions(48, 32, wrapsEastWest: true)));
            Assert.That(campaign.StarSystemDimensions, Is.EqualTo(new HexMapDimensions(28, 28, wrapsEastWest: false)));
            Assert.That(campaign.GalaxyDimensions, Is.EqualTo(new HexMapDimensions(32, 24, wrapsEastWest: false)));
            Assert.That(campaign.HomePlanetMap.RiverPaths.Count, Is.GreaterThanOrEqualTo(8));
            Assert.That(
                campaign.HomePlanetSession.HasRiver(campaign.HomePlanetMap.RiverPaths[0].LandTiles[0]),
                Is.True);
        }
    }

    [Test]
    public async Task GenerateCampaignAsyncUsesCatalogSettlerSightRangeWhenRevealingStartingSlice()
    {
        var units = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int settlerIdx = units.FindIndex(static u => u.Id == "unit.settler");
        UnitDefinition origSettler = units[settlerIdx];
        units[settlerIdx] = new UnitDefinition(
            origSettler.Id,
            origSettler.UnitType,
            origSettler.CivilizationId,
            origSettler.VariantId,
            origSettler.DisplayNameKey,
            origSettler.MaxHealth,
            origSettler.MovementPoints,
            sightRange: 6,
            origSettler.AttackStrength,
            origSettler.DefenseStrength,
            origSettler.Domain,
            origSettler.Layer,
            origSettler.Tags,
            origSettler.SpaceUnitType,
            origSettler.ActionPoints,
            origSettler.RecruitmentCost,
            origSettler.ArchetypeId);
        var catalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            GameContentCatalog.Default.PlanetArchetypes);

        var service = new AsyncCampaignGeneratorService(catalog);
        MultiScaleCampaignSession campaign = await service.GenerateCampaignAsync(
            new CampaignGenerationRequest(
                WorldSeed.Default,
                PlanetDimensions: new HexMapDimensions(20, 14, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: true,
                ContentCatalog: catalog)).ConfigureAwait(false);

        HexCoord start = campaign.HomePlanetMap.StartingSettlerCoord;
        (int startCol, int startRow) = start.ToOffset();
        HexCoord sixAway = HexCoord.FromOffset((startCol + 6) % 20, startRow);
        Assert.That(campaign.HomePlanetSession.Fog.GetVisibility(sixAway), Is.EqualTo(VisibilityState.Visible));
    }

    [Test]
    public async Task CompactOuterPlanetWorldsPresentAccurateLedgerDimensions()
    {
        var service = new AsyncCampaignGeneratorService();
        MultiScaleCampaignSession campaign = await service
            .GenerateCampaignAsync(new CampaignGenerationRequest(
                WorldSeed.Default,
                OuterPlanetDimensions: new HexMapDimensions(48, 32, wrapsEastWest: true),
                RivalCount: 0))
            .ConfigureAwait(false);

        campaign.RevealAllSystemsAndBodiesForDemo();
        var outerSystem = campaign.Universe.StarSystems.First(static s => !s.IsHomeSystem);
        Assert.That(campaign.TrySelectStarSystem(outerSystem.Coord, allowUnexplored: false), Is.True);
        MultiScaleCampaignSession.RevealAllBodiesInSystem(campaign.ActiveStarSystemSession);
        Assert.That(campaign.TrySelectPlanet(outerSystem.Planets[0].Coord, allowUnexplored: false), Is.True);

        var presenter = new CampaignLedgerPresenter();
        IReadOnlyList<LedgerRowViewModel> overview = presenter.BuildLedgerRows(
            campaign,
            LedgerTabKind.Overview,
            MapScale.Planet,
            isGridVisible: false,
            isFogEnabled: true,
            selectedCoord: null);
        IReadOnlyList<LedgerRowViewModel> rankings = presenter.BuildLedgerRows(
            campaign,
            LedgerTabKind.Rankings,
            MapScale.Planet,
            isGridVisible: false,
            isFogEnabled: true,
            selectedCoord: null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.ActivePlanetMap.Dimensions, Is.EqualTo(new HexMapDimensions(48, 32, wrapsEastWest: true)));
            Assert.That(overview.Any(static r => r.Status.Contains("48x32", StringComparison.Ordinal)), Is.True);
            Assert.That(rankings.Any(static r => r.Location.Contains("/1536 Hexes", StringComparison.Ordinal)), Is.True);
        }
    }

    [Test]
    public async Task SaveAndRestorePreservesExplicitOuterPlanetDimensionsOnOuterWorld()
    {
        var explicitOuterDims = new HexMapDimensions(160, 128, wrapsEastWest: true);
        var service = new AsyncCampaignGeneratorService();
        MultiScaleCampaignSession campaign = await service
            .GenerateCampaignAsync(new CampaignGenerationRequest(
                WorldSeed.Default,
                OuterPlanetDimensions: explicitOuterDims,
                RivalCount: 0))
            .ConfigureAwait(false);

        campaign.RevealAllSystemsAndBodiesForDemo();
        var outerSystem = campaign.Universe.StarSystems.First(static s => !s.IsHomeSystem);
        Assert.That(campaign.TrySelectStarSystem(outerSystem.Coord, allowUnexplored: false), Is.True);
        Assert.That(campaign.TrySelectPlanet(outerSystem.Planets[0].Coord, allowUnexplored: false), Is.True);

        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(campaign);
        var restoreService = new CampaignRestoreService();
        MultiScaleCampaignSession restored = restoreService.RestoreSession(snapshot);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(restored.OuterPlanetDimensions, Is.EqualTo(explicitOuterDims));
            Assert.That(restored.ActivePlanetMap.Dimensions, Is.EqualTo(explicitOuterDims));
        }
    }
}
