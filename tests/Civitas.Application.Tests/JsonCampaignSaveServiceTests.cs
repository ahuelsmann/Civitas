using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class JsonCampaignSaveServiceTests
{
    [Test]
    public async Task SaveAndLoadAsyncRoundTripsFullCampaignSnapshotAtomically()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(777888999UL),
                PlanetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 80, materials: 80, energy: 40, credits: 200),
                RivalCount: 1,
                RevealStartingSlice: true));

        PlanetTurnSession planet = campaign.ActivePlanetSession;
        HexCoord startCoord = planet.Settler.Position;
        Assert.That(planet.TrySettle(), Is.True);

        PlanetaryUnitState? roadBuilder = planet.RecruitUnit(UnitKind.RoadBuilder, startCoord);
        Assert.That(roadBuilder, Is.Not.Null);

        HexCoord roadTarget = FindAdjacentPassableTile(planet, startCoord);
        Assert.That(planet.TryMoveUnit(roadBuilder!.Id, roadTarget), Is.True);
        Assert.That(planet.TryExecuteUnitAction(roadBuilder.Id, UnitActionKind.BuildRoad), Is.True);

        TileImprovementKind availableImprovement = planet.ResolveAvailableTileImprovement(roadTarget);
        if (availableImprovement != TileImprovementKind.None)
        {
            _ = planet.TryBuildTileImprovement(roadTarget, availableImprovement);
        }

        HexCoord siteTarget = FindAdjacentUnoccupiedPassableTile(planet, roadTarget, startCoord);
        _ = planet.TryEstablishSpecializedSite(siteTarget, SpecializedSiteKind.Outpost, "Forward Post");

        foreach (ProgressionNode node in planet.Progression.Graph.Nodes)
        {
            if (planet.Progression.EvaluateNode(node.Id) == ProgressionNodeStatus.Available)
            {
                _ = planet.TryUnlockProgressionNode(node.Id);
                break;
            }
        }

        campaign.EndTurn();
        CampaignSaveSnapshot original = CampaignSaveSnapshot.FromCampaign(campaign);

        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasSaveTests", Guid.NewGuid().ToString("N"));
        string savePath = Path.Combine(tempDir, "campaign-save.json");
        var saveService = new JsonCampaignSaveService();

        try
        {
            await saveService.SaveAsync(original, savePath).ConfigureAwait(false);
            CampaignSaveSnapshot loaded = await saveService.LoadAsync(savePath).ConfigureAwait(false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(File.Exists(savePath), Is.True);
                Assert.That(Directory.GetFiles(tempDir, "*.tmp"), Is.Empty);
                Assert.That(loaded.FormatVersion, Is.EqualTo(CampaignSaveSnapshot.CurrentFormatVersion));
                Assert.That(loaded.SeedValue, Is.EqualTo(original.SeedValue));
                Assert.That(loaded.TurnNumber, Is.EqualTo(original.TurnNumber));
                Assert.That(loaded.ActiveScale, Is.EqualTo(original.ActiveScale));
                Assert.That(loaded.Stockpile, Is.EqualTo(original.Stockpile));
                Assert.That(loaded.Settlements, Is.EqualTo(original.Settlements));
                Assert.That(loaded.SpecializedSites, Is.EqualTo(original.SpecializedSites));
                Assert.That(loaded.Units, Is.EqualTo(original.Units));
                Assert.That(loaded.UnlockedProgressionNodeIds, Is.EqualTo(original.UnlockedProgressionNodeIds));
                Assert.That(loaded.Improvements, Is.EqualTo(original.Improvements));
                Assert.That(loaded.RoadTiles, Is.EqualTo(original.RoadTiles));
                Assert.That(loaded.ActiveWeather, Is.EqualTo(original.ActiveWeather));
            }

            // Verify overwrite semantics leave zero stray temp files.
            CampaignSaveSnapshot updated = original with { TurnNumber = original.TurnNumber + 1 };
            await saveService.SaveAsync(updated, savePath).ConfigureAwait(false);
            CampaignSaveSnapshot reloaded = await saveService.LoadAsync(savePath).ConfigureAwait(false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(reloaded.TurnNumber, Is.EqualTo(updated.TurnNumber));
                Assert.That(Directory.GetFiles(tempDir, "*.tmp"), Is.Empty);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Test]
    public async Task SaveAndLoadAsyncValidateArgumentsMissingFilesAndCancellation()
    {
        var saveService = new JsonCampaignSaveService();
        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(
            AsyncCampaignGeneratorService.GenerateSynchronously(new CampaignGenerationRequest(WorldSeed.Default, RivalCount: 0)));

        string missingPath = Path.Combine(Path.GetTempPath(), "CivitasSaveTests", $"missing-{Guid.NewGuid():N}.json");
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await saveService.SaveAsync(null!, missingPath).ConfigureAwait(false));
        _ = Assert.ThrowsAsync<ArgumentException>(async () => await saveService.SaveAsync(snapshot, "   ").ConfigureAwait(false));
        _ = Assert.ThrowsAsync<ArgumentException>(async () => await saveService.LoadAsync(" ").ConfigureAwait(false));
        _ = Assert.ThrowsAsync<FileNotFoundException>(async () => await saveService.LoadAsync(missingPath).ConfigureAwait(false));
        _ = Assert.CatchAsync<OperationCanceledException>(async () => await saveService.SaveAsync(snapshot, missingPath, cts.Token).ConfigureAwait(false));
        _ = Assert.CatchAsync<OperationCanceledException>(async () => await saveService.LoadAsync(missingPath, cts.Token).ConfigureAwait(false));
    }

    private static HexCoord FindAdjacentPassableTile(PlanetTurnSession planet, HexCoord center)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (planet.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                planet.GetTerrain(neighbor).IsPassableByLandUnit())
            {
                return neighbor;
            }
        }

        throw new InvalidOperationException("Expected at least one passable neighbor around settler start.");
    }

    private static HexCoord FindAdjacentUnoccupiedPassableTile(
        PlanetTurnSession planet,
        HexCoord center,
        HexCoord excludedCoord)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (planet.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                neighbor != excludedCoord &&
                planet.GetTerrain(neighbor).IsPassableByLandUnit() &&
                planet.GetSettlementStage(neighbor) == SettlementStage.None)
            {
                return neighbor;
            }
        }

        return center;
    }

    [Test]
    public async Task SaveAndLoadPreservesOptionalShowcaseFigurePlacementsAsync()
    {
        var campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(918273645UL),
                PlanetDimensions: new HexMapDimensions(20, 12, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: true));

        ShowcaseFigureSaveEntry[] showcases =
        [
            new ShowcaseFigureSaveEntry(3, 4, ShowcaseFigureKind.AltayMbt),
            new ShowcaseFigureSaveEntry(5, 6, ShowcaseFigureKind.TaiKaan),
        ];

        CampaignSaveSnapshot original = CampaignSaveSnapshot.FromCampaign(campaign) with
        {
            ShowcaseFigures = showcases,
        };

        string savePath = Path.Combine(Path.GetTempPath(), $"civitas-showcase-{Guid.NewGuid():N}.json");
        try
        {
            var service = new JsonCampaignSaveService();
            await service.SaveAsync(original, savePath).ConfigureAwait(false);
            CampaignSaveSnapshot? loaded = await service.LoadAsync(savePath).ConfigureAwait(false);

            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded!.ShowcaseFigures, Is.EqualTo(showcases));
        }
        finally
        {
            if (File.Exists(savePath))
            {
                File.Delete(savePath);
            }
        }
    }
}
