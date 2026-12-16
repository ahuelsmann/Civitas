using Civitas.Application.Audio;
using Civitas.Application.Events;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.City;

[TestFixture]
internal sealed class CityBuildQueueApplicationTests
{
    private sealed class RecordingAudioService : IAudioService
    {
        public bool IsMuted { get; private set; }
        public List<AudioCue> PlayedCues { get; } = [];
        public void PlayCue(AudioCue cue) => PlayedCues.Add(cue);
        public void UpdateAmbience(AmbienceProfile profile) { }
        public void ApplySettings(Application.Settings.UserSettings settings) { }
        public void SetMuted(bool muted) => IsMuted = muted;
    }

    [Test]
    public async Task SaveAndLoadRoundTripsCityMapsAndBuildQueueDeterministically()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(50505050UL),
                PlanetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 100, materials: 150, energy: 60, credits: 300),
                RivalCount: 0,
                RevealStartingSlice: true));

        PlanetTurnSession planet = campaign.ActivePlanetSession;
        HexCoord cityCoord = planet.Settler.Position;
        Assert.That(planet.TrySettle(), Is.True);
        CityMap cityMap = planet.GetOrCreateCityMap(cityCoord);

        HexCoord roadLot = FindOpenCityLot(cityMap, requireConnected: true);
        Assert.That(cityMap.TryBuildRoad(roadLot, planet.Stockpile), Is.True);
        HexCoord resLot = FindOpenCityLot(cityMap, requireConnected: true);
        Assert.That(cityMap.TryAssignZone(resLot, CityZoneKind.Residential, planet.Stockpile), Is.True);

        HexCoord workshopLot = FindOpenCityLot(cityMap);
        Assert.That(planet.TryEnqueueCityBuilding(cityCoord, workshopLot, CityLandmarkKind.Workshop), Is.True);
        HexCoord libraryLot = FindOpenCityLot(cityMap);
        Assert.That(planet.TryEnqueueCityBuilding(cityCoord, libraryLot, CityLandmarkKind.Library), Is.True);

        // Advance 1 turn so Workshop has 1/2 turns remaining, and Residential grows to Lv1.
        campaign.EndTurn();
        Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(2));
        Assert.That(cityMap.BuildQueue[0].RemainingTurns, Is.EqualTo(1));

        CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(campaign);
        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasCitySaveTests", Guid.NewGuid().ToString("N"));
        string savePath = Path.Combine(tempDir, "city-save.json");
        var saveService = new JsonCampaignSaveService();

        try
        {
            await saveService.SaveAsync(snapshot, savePath).ConfigureAwait(false);
            CampaignSaveSnapshot loaded = await saveService.LoadAsync(savePath).ConfigureAwait(false);
            var restoreService = new CampaignRestoreService();
            MultiScaleCampaignSession restored = restoreService.RestoreSession(loaded);

            Assert.That(restored.ActivePlanetSession.TryGetCityMap(cityCoord, out CityMap? restoredCity), Is.True);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(restoredCity!.Population, Is.EqualTo(cityMap.Population));
                Assert.That(restoredCity.GetTile(roadLot).HasRoad, Is.True);
                Assert.That(restoredCity.GetTile(resLot).Zone, Is.EqualTo(CityZoneKind.Residential));
                Assert.That(restoredCity.GetTile(resLot).DevelopmentLevel, Is.EqualTo(1));
                Assert.That(restoredCity.BuildQueue, Has.Count.EqualTo(2));
                Assert.That(restoredCity.BuildQueue[0].Landmark, Is.EqualTo(CityLandmarkKind.Workshop));
                Assert.That(restoredCity.BuildQueue[0].RemainingTurns, Is.EqualTo(1));
                Assert.That(restoredCity.BuildQueue[0].TargetCoord, Is.EqualTo(workshopLot));
                Assert.That(restoredCity.BuildQueue[1].Landmark, Is.EqualTo(CityLandmarkKind.Library));
                Assert.That(restoredCity.BuildQueue[1].TargetCoord, Is.EqualTo(libraryLot));
            }

            // Next turn after load completes Workshop!
            restored.EndTurn();
            Assert.That(restoredCity.HasLandmark(CityLandmarkKind.Workshop), Is.True);
            Assert.That(restoredCity.BuildQueue, Has.Count.EqualTo(1));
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
    public void UndoRedoEventsAudioAndInspectorSupportCityBuildQueueAndNewBuildings()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(11223344UL),
                PlanetDimensions: new HexMapDimensions(16, 12, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(11, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(11, 11, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 40, credits: 200),
                RivalCount: 0,
                RevealStartingSlice: true));

        PlanetTurnSession session = campaign.ActivePlanetSession;
        HexCoord cityCoord = session.Settler.Position;
        Assert.That(session.TrySettle(), Is.True);
        CityMap cityMap = session.GetOrCreateCityMap(cityCoord);

        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var bus = new DomainEventBus();
        using var eventLog = new CampaignEventLogService(loc, bus);
        var audio = new RecordingAudioService();
        using var dispatcher = new AudioCueDispatcher(bus, audio);
        var undoRedo = new UndoRedoService(loc) { ClearOnFogReveal = false };
        var inspector = new SelectionInspectorPresenter(loc);

        HexCoord lotA = HexCoord.FromOffset(0, 0);
        HexCoord lotB = HexCoord.FromOffset(0, 1);

        int matStart = session.Stockpile.Get(ResourceKind.Materials);
        Assert.That(undoRedo.Execute(CityEditCommand.EnqueueBuilding(session, cityCoord, lotA, CityLandmarkKind.Library)), Is.True);
        Assert.That(undoRedo.Execute(CityEditCommand.EnqueueBuilding(session, cityCoord, lotB, CityLandmarkKind.CityWall)), Is.True);
        Assert.That(undoRedo.Execute(CityEditCommand.MoveQueuedBuilding(session, cityCoord, 1, 0, CityLandmarkKind.CityWall, lotB)), Is.True);

        IReadOnlyList<CampaignEventLogEntry> drained = eventLog.DrainAndPublish(campaign);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(drained.Count(e => e.DomainEvent is CityBuildingQueuedEvent), Is.EqualTo(2));
            Assert.That(audio.PlayedCues.Count(c => c == AudioCue.Build), Is.EqualTo(2));
            Assert.That(cityMap.BuildQueue[0].Landmark, Is.EqualTo(CityLandmarkKind.CityWall));
            string queuedEn = drained.First(e => e.DomainEvent is CityBuildingQueuedEvent).Message;
            Assert.That(queuedEn, Does.Contain("Library"));
            Assert.That(queuedEn, Does.Contain("parcel"));
            Assert.That(queuedEn, Does.Contain("city"));
        }

        // Inspector & shared presenter show queued construction site, paid cost, effects, and BuildQueue summary in EN and DE.
        IReadOnlyList<CityBuildQueueEntryPresentation> presentedEn = CityBuildQueuePresenter.BuildEntries(cityMap, session.ContentCatalog, loc);
        Assert.That(presentedEn, Has.Count.EqualTo(2));
        Assert.That(presentedEn[0].PaidCost, Is.EqualTo(new ResourceYield(materials: 8, credits: 10)));
        Assert.That(presentedEn[0].EffectsText, Does.Contain("+5 Def"));

        SelectionInspectorSnapshot siteEn = inspector.Inspect(campaign, MapScale.City, lotB, isFogEnabled: true, activeCityMap: cityMap);
        Assert.That(siteEn.Title, Is.EqualTo("City Wall"));
        Assert.That(siteEn.Properties.Any(p => p.Label == "Paid Cost" && p.Value.Contains("8 Mat", StringComparison.Ordinal)), Is.True);
        Assert.That(siteEn.Properties.Any(p => p.Label == "Build Queue" && p.Value.Contains("City Wall", StringComparison.Ordinal) && p.Value.Contains("Library", StringComparison.Ordinal)), Is.True);

        loc.SetLanguage(CivitasLanguage.German);
        SelectionInspectorSnapshot siteDe = inspector.Inspect(campaign, MapScale.City, lotB, isFogEnabled: true, activeCityMap: cityMap);
        Assert.That(siteDe.Title, Is.EqualTo("Stadtmauer"));
        Assert.That(siteDe.Properties.Any(p => p.Label == "Baukosten" && p.Value.Contains("8 Mat", StringComparison.Ordinal)), Is.True);
        Assert.That(siteDe.Properties.Any(p => p.Label == "Bauliste" && p.Value.Contains("Stadtmauer", StringComparison.Ordinal) && p.Value.Contains("Bibliothek", StringComparison.Ordinal)), Is.True);

        // Stale identity cancel fails cleanly without touching queue index 0.
        Assert.That(CityEditCommand.CancelQueuedBuilding(session, cityCoord, 0, CityLandmarkKind.Library, lotA).Execute(), Is.False);

        // Cancel CityWall, then Undo Cancel, Move, Enqueue x2 -> balances return to exact start.
        Assert.That(undoRedo.Execute(CityEditCommand.CancelQueuedBuilding(session, cityCoord, 0, CityLandmarkKind.CityWall, lotB)), Is.True);
        Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(1));

        // Intervening unrelated resource change must NOT be erased by Undo!
        session.Stockpile.Add(ResourceKind.Credits, 50);
        int creditsWithBonus = session.Stockpile.Get(ResourceKind.Credits);
        Assert.That(undoRedo.Undo(), Is.True);
        Assert.That(session.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(creditsWithBonus - 10));
        Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(2));
        Assert.That(cityMap.BuildQueue[0].Landmark, Is.EqualTo(CityLandmarkKind.CityWall));

        Assert.That(undoRedo.Undo(), Is.True);
        Assert.That(cityMap.BuildQueue[0].Landmark, Is.EqualTo(CityLandmarkKind.Library));

        Assert.That(undoRedo.Undo(), Is.True);
        Assert.That(undoRedo.Undo(), Is.True);
        Assert.That(cityMap.BuildQueue, Is.Empty);
        Assert.That(session.Stockpile.Get(ResourceKind.Materials), Is.EqualTo(matStart));

        // Redo re-enqueues Library and finish via EndTurn -> CityBuildingCompletedEvent triggers Build cue,
        // planetary yield increases by Library (+3C), and DE/EN chronicle text includes parcel, city, and planet.
        ResourceYield planetaryBeforeLibrary = session.CalculateTurnYield();
        Assert.That(undoRedo.Redo(), Is.True);
        campaign.EndTurn();
        campaign.EndTurn();
        ResourceYield planetaryAfterLibrary = session.CalculateTurnYield();
        Assert.That(planetaryAfterLibrary.Credits, Is.EqualTo(planetaryBeforeLibrary.Credits + 3));

        IReadOnlyList<CampaignEventLogEntry> completedEntries = eventLog.DrainAndPublish(campaign);
        CampaignEventLogEntry? completedDe = completedEntries.FirstOrDefault(e => e.DomainEvent is CityBuildingCompletedEvent);
        Assert.That(completedDe, Is.Not.Null);
        Assert.That(completedDe!.Message, Does.Contain("Bibliothek"));
        Assert.That(completedDe.Message, Does.Contain("Parzelle"));
        Assert.That(completedDe.Message, Does.Contain("Stadt"));
        loc.SetLanguage(CivitasLanguage.English);
        string completedEn = eventLog.FormatEvent(completedDe.DomainEvent);
        Assert.That(completedEn, Does.Contain("Library"));
        Assert.That(completedEn, Does.Contain("parcel"));
        Assert.That(completedEn, Does.Contain("city"));
        Assert.That(audio.PlayedCues.Count(c => c == AudioCue.Build), Is.GreaterThanOrEqualTo(3));

        // Stale Undo check: after EndTurn mutates city, Undo throws InvalidOperationException instead of clobbering.
        Assert.Throws<InvalidOperationException>(() => undoRedo.Undo());

        // Stockpile cap guard: if Undo refund would exceed int.MaxValue, Undo throws without mutating city.
        var capCityUndo = new UndoRedoService(loc) { ClearOnFogReveal = false };
        Assert.That(capCityUndo.Execute(CityEditCommand.EnqueueBuilding(session, cityCoord, HexCoord.FromOffset(0, 2), CityLandmarkKind.Workshop)), Is.True);
        session.Stockpile.SetBalances(new ResourceYield(credits: int.MaxValue - 2));
        Assert.Throws<InvalidOperationException>(() => capCityUndo.Undo());
    }

    [Test]
    public void OffWorldAndInactiveColonySaveRestoreAndSpaceportDemolitionPreserveCityMapsAndQueues()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(90909090UL),
                PlanetDimensions: new HexMapDimensions(20, 14, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(16, 16, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(18, 14, wrapsEastWest: false),
                InitialStockpile: new ResourceStockpile(food: 200, materials: 200, energy: 200, credits: 500),
                RivalCount: 0,
                RevealStartingSlice: true));

        // 1. Settle on HomeWorld and enqueue City Spaceport (5t) + Workshop (2t).
        HexCoord homeSettlement = campaign.HomePlanetSession.Settler.Position;
        Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
        HexCoord spaceportLot = HexCoord.FromOffset(0, 0);
        HexCoord homeWorkshopLot = HexCoord.FromOffset(0, 1);
        Assert.That(campaign.HomePlanetSession.TryEnqueueCityBuilding(homeSettlement, spaceportLot, CityLandmarkKind.Spaceport), Is.True);
        Assert.That(campaign.HomePlanetSession.TryEnqueueCityBuilding(homeSettlement, homeWorkshopLot, CityLandmarkKind.Workshop), Is.True);
        for (int t = 0; t < 5; t++)
        {
            campaign.EndTurn();
        }

        Assert.That(campaign.HomePlanetSession.HasSpaceport, Is.True);
        Assert.That(campaign.HomePlanetSession.HasManualSpaceport, Is.False);

        // 2. Colonize / open Mars (an off-world colony), found a colony city and enqueue Library.
        HexCoord marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(campaign.TrySelectPlanet(marsCoord, allowUnexplored: true), Is.True);
        Assert.That(campaign.HomeStarSystemSession.TryMarkPlanetColonized(marsCoord), Is.True);
        HexCoord marsSettlement = campaign.ActivePlanetSession.Settler.Position;
        Assert.That(campaign.ActivePlanetSession.TrySettle(), Is.True);
        HexCoord marsLibraryLot = HexCoord.FromOffset(1, 0);
        Assert.That(campaign.ActivePlanetSession.TryEnqueueCityBuilding(marsSettlement, marsLibraryLot, CityLandmarkKind.Library), Is.True);
        ResourceYield yieldBeforeSwitch = campaign.ActivePlanetSession.CalculateTurnYield();

        // 3. Switch back to HomeWorld so Mars is now an INACTIVE colony, then save & restore!
        campaign.SwitchToHomePlanet();
        CampaignSaveSnapshot homeActiveSnapshot = CampaignSaveSnapshot.FromCampaign(campaign);
        MultiScaleCampaignSession restoredHomeActive = new CampaignRestoreService().RestoreSession(homeActiveSnapshot);

        Assert.That(restoredHomeActive.TrySelectPlanet(marsCoord, allowUnexplored: true), Is.True);
        Assert.That(restoredHomeActive.ActivePlanetSession.TryGetCityMap(marsSettlement, out CityMap? restoredMarsCity), Is.True);
        Assert.That(restoredMarsCity!.BuildQueue, Has.Count.EqualTo(1));
        Assert.That(restoredMarsCity.BuildQueue[0].Landmark, Is.EqualTo(CityLandmarkKind.Library));
        Assert.That(restoredHomeActive.ActivePlanetSession.CalculateTurnYield(), Is.EqualTo(yieldBeforeSwitch));

        // 4. Switch to Mars so Mars is ACTIVE (off-world save), save & restore via JSON, then return to HomeWorld!
        CampaignSaveSnapshot offWorldSnapshot = CampaignSaveSnapshot.FromCampaign(restoredHomeActive);
        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasOffWorldSaveTests", Guid.NewGuid().ToString("N"));
        string jsonPath = Path.Combine(tempDir, "offworld.json");
        MultiScaleCampaignSession restoredOffWorld;
        try
        {
            var jsonSave = new JsonCampaignSaveService();
            jsonSave.SaveAsync(offWorldSnapshot, jsonPath).GetAwaiter().GetResult();
            CampaignSaveSnapshot jsonLoaded = jsonSave.LoadAsync(jsonPath).GetAwaiter().GetResult();
            restoredOffWorld = new CampaignRestoreService().RestoreSession(jsonLoaded);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }

        Assert.That(restoredOffWorld.IsOnHomePlanet, Is.False);
        restoredOffWorld.SwitchToHomePlanet();
        Assert.That(restoredOffWorld.HomePlanetSession.TryGetCityMap(homeSettlement, out CityMap? restoredHomeCity), Is.True);
        Assert.That(restoredHomeCity!.HasSpaceport, Is.True);
        Assert.That(restoredHomeCity.BuildQueue, Has.Count.EqualTo(1));
        Assert.That(restoredHomeCity.BuildQueue[0].Landmark, Is.EqualTo(CityLandmarkKind.Workshop));

        // Refund queued Workshop AFTER JSON reload restores exact PaidCost.
        int homeMatBeforeCancel = restoredOffWorld.HomePlanetSession.Stockpile.Get(ResourceKind.Materials);
        Assert.That(restoredOffWorld.HomePlanetSession.TryCancelQueuedCityBuilding(homeSettlement, 0, CityLandmarkKind.Workshop, homeWorkshopLot), Is.True);
        Assert.That(restoredOffWorld.HomePlanetSession.Stockpile.Get(ResourceKind.Materials), Is.EqualTo(homeMatBeforeCancel + 5));

        // 5. Demolish city Spaceport after reload -> BOTH planet and star-system HasSpaceport and launch eligibility become false!
        Assert.That(restoredOffWorld.HomePlanetSession.TryUnlockProgressionNode(Core.Progression.DefaultProgressionCatalog.AgricultureNodeId), Is.True);
        Assert.That(restoredOffWorld.HomePlanetSession.TryUnlockProgressionNode(Core.Progression.DefaultProgressionCatalog.CartographyNodeId), Is.True);
        Assert.That(restoredOffWorld.HomePlanetSession.TryUnlockProgressionNode(Core.Progression.DefaultProgressionCatalog.WritingNodeId), Is.True);
        Assert.That(restoredOffWorld.HomePlanetSession.TryUnlockProgressionNode(Core.Progression.DefaultProgressionCatalog.AstronomyNodeId), Is.True);
        Assert.That(restoredOffWorld.HomePlanetSession.TryUnlockProgressionNode(Core.Progression.DefaultProgressionCatalog.OrbitalMechanicsNodeId), Is.True);
        restoredOffWorld.EmpireStockpile.AddYields(new ResourceYield(materials: 30, energy: 30, credits: 100));
        Assert.That(restoredOffWorld.CanLaunchSpaceUnit(SpaceUnitKind.SpaceProbe), Is.True);

        Assert.That(restoredHomeCity.TryClearTile(spaceportLot), Is.True);
        Assert.That(restoredHomeCity.HasSpaceport, Is.False);
        Assert.That(restoredOffWorld.HomePlanetSession.HasSpaceport, Is.False);
        Assert.That(restoredOffWorld.CanLaunchSpaceUnit(SpaceUnitKind.SpaceProbe), Is.False);
        Assert.That(restoredOffWorld.HomeStarSystemSession.HasSpaceport, Is.False);

        // 6. Malformed null tile, null unit, and duplicate/active NonActivePlanetSurfaces throw InvalidDataException cleanly.
        CampaignSaveSnapshot badTileSnapshot = homeActiveSnapshot with
        {
            CityMaps =
            [
                new CityMapSaveEntry(homeSettlement.Q, homeSettlement.R, 100, false, [null!], []),
            ],
        };
        Assert.Throws<InvalidDataException>(() => new CampaignRestoreService().RestoreSession(badTileSnapshot));

        PlanetSurfaceSaveEntry validOther = homeActiveSnapshot.NonActivePlanetSurfaces![0];
        CampaignSaveSnapshot badUnitSurface = homeActiveSnapshot with
        {
            NonActivePlanetSurfaces = [validOther with { Units = [null!] }],
        };
        Assert.Throws<InvalidDataException>(() => new CampaignRestoreService().RestoreSession(badUnitSurface));

        CampaignSaveSnapshot dupSurface = homeActiveSnapshot with
        {
            NonActivePlanetSurfaces = [validOther, validOther],
        };
        Assert.Throws<InvalidDataException>(() => new CampaignRestoreService().RestoreSession(dupSurface));

        CampaignSaveSnapshot activeInOther = offWorldSnapshot with
        {
            NonActivePlanetSurfaces =
            [
                validOther with
                {
                    SystemQ = offWorldSnapshot.ActiveStarSystemCoord!.Q,
                    SystemR = offWorldSnapshot.ActiveStarSystemCoord!.R,
                    PlanetQ = offWorldSnapshot.ActivePlanetCoord!.Q,
                    PlanetR = offWorldSnapshot.ActivePlanetCoord!.R,
                },
            ],
        };
        Assert.Throws<InvalidDataException>(() => new CampaignRestoreService().RestoreSession(activeInOther));

        // Red Supergiant 2x2 multi-tile regression: two distinct footprint tiles of the same supergiant system
        // resolve to one StarSystemTurnSession and must be rejected as a duplicate NonActivePlanetSurfaces entry.
        MultiScaleCampaignSession sgCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(777777UL),
                PlanetDimensions: new HexMapDimensions(16, 12, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(12, 12, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(32, 24, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: true));
        Core.Universe.StarSystem supergiant = sgCampaign.Universe.StarSystems.First(static s => s.IsMultiTile);
        Assert.That(supergiant.FootprintTiles, Has.Count.GreaterThanOrEqualTo(2));
        Assert.That(sgCampaign.GalaxySession.TryGetOrMaterializeStarSystem(supergiant.Coord, out StarSystemTurnSession? sgSession, allowUnexplored: true), Is.True);
        HexCoord sgPlanetCoord = sgSession!.Map.Planets[0].SystemCoord;
        Assert.That(sgSession.TryGetOrCreatePlanetSurface(sgPlanetCoord, out ColonizedBody? sgBody, allowUnexplored: true), Is.True);
        _ = sgBody!;
        CampaignSaveSnapshot sgCaptured = CampaignSaveSnapshot.FromCampaign(sgCampaign);
        PlanetSurfaceSaveEntry sgValidEntry = sgCaptured.NonActivePlanetSurfaces!.First(s =>
            s.SystemQ == supergiant.Coord.Q && s.SystemR == supergiant.Coord.R &&
            s.PlanetQ == sgPlanetCoord.Q && s.PlanetR == sgPlanetCoord.R);

        HexCoord tile0 = supergiant.FootprintTiles[0];
        HexCoord tile1 = supergiant.FootprintTiles[1];
        PlanetSurfaceSaveEntry sgEntry0 = sgValidEntry with { SystemQ = tile0.Q, SystemR = tile0.R };
        PlanetSurfaceSaveEntry sgEntry1 = sgValidEntry with { SystemQ = tile1.Q, SystemR = tile1.R };

        // Each footprint tile resolves cleanly on its own before rejecting the colliding pair.
        Assert.DoesNotThrow(() => new CampaignRestoreService().RestoreSession(sgCaptured with
        {
            NonActivePlanetSurfaces = [sgEntry0],
        }));
        Assert.DoesNotThrow(() => new CampaignRestoreService().RestoreSession(sgCaptured with
        {
            NonActivePlanetSurfaces = [sgEntry1],
        }));
        InvalidDataException? dupEx = Assert.Throws<InvalidDataException>(() => new CampaignRestoreService().RestoreSession(sgCaptured with
        {
            NonActivePlanetSurfaces = [sgEntry0, sgEntry1],
        }));
        Assert.That(dupEx!.Message, Does.Contain("Duplicate saved planet surface"));
    }

    private static HexCoord FindOpenCityLot(CityMap cityMap, bool requireConnected = false)
    {
        foreach (CityTileState tile in cityMap.Tiles)
        {
            if (tile.IsEmpty &&
                !cityMap.HasQueuedItemAt(tile.Coord) &&
                (!requireConnected || cityMap.IsConnectedToTownHall(tile.Coord)))
            {
                return tile.Coord;
            }
        }

        throw new InvalidOperationException("No open city lot found.");
    }
}
