using Civitas.Application.Services;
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
        _ = Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.GenerateCampaignAsync(
                new CampaignGenerationRequest(WorldSeed.Default, GenerationVersion: WorldGenerationVersion.None)).ConfigureAwait(false));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() =>
            AsyncCampaignGeneratorService.GenerateSynchronously(
                new CampaignGenerationRequest(WorldSeed.Default, GenerationVersion: WorldGenerationVersion.None)));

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
        MultiScaleCampaignSession v3Campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, GenerationVersion: WorldGenerationVersion.CurrentV3));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.PlanetDimensions, Is.EqualTo(new HexMapDimensions(160, 128, wrapsEastWest: true)));
            Assert.That(campaign.GenerationVersion, Is.EqualTo(WorldGenerationVersion.CurrentV4));
            Assert.That(campaign.HomePlanetMap.RiverPaths.Count, Is.GreaterThanOrEqualTo(8));
            Assert.That(
                campaign.HomePlanetSession.HasRiver(campaign.HomePlanetMap.RiverPaths[0].LandTiles[0]),
                Is.True);
            Assert.That(v3Campaign.PlanetDimensions, Is.EqualTo(new HexMapDimensions(96, 48, wrapsEastWest: true)));
            Assert.That(v3Campaign.GenerationVersion, Is.EqualTo(WorldGenerationVersion.CurrentV3));
        }
    }
}
