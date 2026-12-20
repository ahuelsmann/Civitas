using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Generation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class ScalePresentationTests
{
    [Test]
    public void ScaleFocusCalculatorCentersZoomOutOnExactExitedPlanetAndStarSystem()
    {
        var planetDims = new HexMapDimensions(96, 48, wrapsEastWest: true);
        var starDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        var galaxyDims = new HexMapDimensions(32, 24, wrapsEastWest: false);
        const float planetRadius = 1.0f;
        const float spaceRadius = 1.15f;
        const float starScale = 2.2f;
        const float galaxyScale = 4.8f;

        HexCoord earthCoord = HexCoord.FromOffset(17, 11);
        HexCoord marsCoord = HexCoord.FromOffset(19, 10);
        HexCoord solCoord = HexCoord.FromOffset(24, 9);

        (float sysOffX, float sysOffZ) = ScaleFocusCalculator.GetLayerOffsetXZ(planetDims, planetRadius, starDims, spaceRadius, starScale);
        (float earthLocalX, float earthLocalZ) = ScaleFocusCalculator.GetHexCenterXZ(earthCoord, spaceRadius);
        (float earthWorldX, float earthWorldZ) = ScaleFocusCalculator.GetWorldSpaceCoordCenterXZ(planetDims, planetRadius, starDims, spaceRadius, starScale, earthCoord);
        (float marsWorldX, float marsWorldZ) = ScaleFocusCalculator.GetWorldSpaceCoordCenterXZ(planetDims, planetRadius, starDims, spaceRadius, starScale, marsCoord);

        (float galOffX, float galOffZ) = ScaleFocusCalculator.GetLayerOffsetXZ(planetDims, planetRadius, galaxyDims, spaceRadius, galaxyScale);
        (float solLocalX, float solLocalZ) = ScaleFocusCalculator.GetHexCenterXZ(solCoord, spaceRadius);
        (float solWorldX, float solWorldZ) = ScaleFocusCalculator.GetWorldSpaceCoordCenterXZ(planetDims, planetRadius, galaxyDims, spaceRadius, galaxyScale, solCoord);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(earthWorldX, Is.EqualTo(sysOffX + (earthLocalX * starScale)).Within(1e-4f));
            Assert.That(earthWorldZ, Is.EqualTo(sysOffZ + (earthLocalZ * starScale)).Within(1e-4f));
            Assert.That(marsWorldX, Is.Not.EqualTo(earthWorldX));
            Assert.That(solWorldX, Is.EqualTo(galOffX + (solLocalX * galaxyScale)).Within(1e-4f));
            Assert.That(solWorldZ, Is.EqualTo(galOffZ + (solLocalZ * galaxyScale)).Within(1e-4f));
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.City, MapScale.Planet), Is.EqualTo(MapScale.City));
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.Planet, MapScale.StarSystem), Is.EqualTo(MapScale.Planet));
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.City, MapScale.StarSystem), Is.EqualTo(MapScale.Planet));
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.StarSystem, MapScale.Galaxy), Is.EqualTo(MapScale.StarSystem));
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.Planet, MapScale.Galaxy), Is.EqualTo(MapScale.StarSystem));
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.City, MapScale.Galaxy), Is.EqualTo(MapScale.StarSystem));
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.Galaxy, MapScale.StarSystem), Is.Null);
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.StarSystem, MapScale.Planet), Is.Null);
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.Planet, MapScale.City), Is.Null);
            Assert.That(ScaleFocusCalculator.ResolveZoomOutParentSource(MapScale.Planet, MapScale.Planet), Is.Null);
            Assert.Throws<ArgumentNullException>(() => ScaleFocusCalculator.GetMapCenterXZ(null!, 1.0f));
        }
    }

    [Test]
    public void SelectionInspectorLocalizesAllEightSolPlanetsInEnglishAndGerman()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                WorldSeed.Default,
                PlanetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(28, 28, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(32, 24, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: true));

        var localization = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var presenter = new SelectionInspectorPresenter(localization);

        StarSystem sol = campaign.Universe.HomeStarSystem;
        Planet mercury = sol.Planets.Single(p => p.Name == "Mercury");
        Planet venus = sol.Planets.Single(p => p.Name == "Venus");
        Planet saturn = sol.Planets.Single(p => p.Name == "Saturn");
        Planet neptune = sol.Planets.Single(p => p.Name == "Neptune");

        // Unrevealed planet inspected with Fog visual off shows localized title + locked summary, never leaking Sol lore.
        SelectionInspectorSnapshot enLockedVenus = presenter.Inspect(campaign, MapScale.StarSystem, venus.Coord, isFogEnabled: false);

        // Reveal Venus, Saturn, Neptune via Fog so Sol rich summaries render cleanly in EN and DE.
        campaign.HomeStarSystemSession.Fog.RevealRadius(venus.Coord, 0);
        campaign.HomeStarSystemSession.Fog.RevealRadius(saturn.Coord, 0);
        campaign.HomeStarSystemSession.Fog.RevealRadius(neptune.Coord, 0);

        SelectionInspectorSnapshot enMercury = presenter.Inspect(campaign, MapScale.StarSystem, mercury.Coord, isFogEnabled: false);
        SelectionInspectorSnapshot enVenus = presenter.Inspect(campaign, MapScale.StarSystem, venus.Coord, isFogEnabled: false);
        SelectionInspectorSnapshot enSaturn = presenter.Inspect(campaign, MapScale.StarSystem, saturn.Coord, isFogEnabled: false);

        localization.SetLanguage(CivitasLanguage.German);
        SelectionInspectorSnapshot deMercury = presenter.Inspect(campaign, MapScale.StarSystem, mercury.Coord, isFogEnabled: false);
        SelectionInspectorSnapshot deNeptune = presenter.Inspect(campaign, MapScale.StarSystem, neptune.Coord, isFogEnabled: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(enLockedVenus.Title, Is.EqualTo("Venus"));
            Assert.That(enLockedVenus.SummaryLine, Does.Not.Contain("amber"));
            Assert.That(enMercury.Title, Is.EqualTo("Mercury"));
            Assert.That(enVenus.Title, Is.EqualTo("Venus"));
            Assert.That(enVenus.SummaryLine, Does.Contain("amber"));
            Assert.That(enSaturn.Title, Is.EqualTo("Saturn"));
            Assert.That(enSaturn.SummaryLine, Does.Contain("ringed"));
            Assert.That(deMercury.Title, Is.EqualTo("Merkur"));
            Assert.That(deNeptune.Title, Is.EqualTo("Neptun"));
            Assert.That(deNeptune.SummaryLine, Does.Contain("kobaltblauer"));
            Assert.That(localization.TryGet("enum.celestial_body.Mercury", out string deMercuryLoc), Is.True);
            Assert.That(deMercuryLoc, Is.EqualTo("Merkur"));
            Assert.That(localization.TryGet("inspector.starsys.sol_summary.NonExistent", out _), Is.False);
            Assert.That(localization.TryGet(string.Empty, out _), Is.False);
        }

        // Verify ALL 8 Sol planets and ALL 7 iconic moons localize cleanly in English & German
        // and appear in StarSystem Overview ledger only when revealed.
        localization.SetLanguage(CivitasLanguage.English);
        var ledger = new CampaignLedgerPresenter(localization);
        IReadOnlyList<LedgerRowViewModel> turn1Rows = ledger.BuildLedgerRows(
            campaign,
            LedgerTabKind.Overview,
            MapScale.StarSystem,
            isGridVisible: false,
            isFogEnabled: true,
            selectedCoord: null);
        Assert.That(turn1Rows.Any(static r => r.Item.Contains("Titan", StringComparison.Ordinal)), Is.False);

        MultiScaleCampaignSession.RevealAllBodiesInSystem(campaign.HomeStarSystemSession);
        IReadOnlyList<LedgerRowViewModel> revealedRowsEn = ledger.BuildLedgerRows(
            campaign,
            LedgerTabKind.Overview,
            MapScale.StarSystem,
            isGridVisible: false,
            isFogEnabled: true,
            selectedCoord: null);
        Assert.That(revealedRowsEn.Any(static r => r.Item == "Saturn (Planet)" && r.Status.Contains("Ringed", StringComparison.Ordinal)), Is.True);
        Assert.That(revealedRowsEn.Any(static r => r.Item == "Uranus (Planet)" && r.Status.Contains("Ringed", StringComparison.Ordinal)), Is.True);
        Assert.That(revealedRowsEn.Any(static r => r.Item == "Titan (Moon)"), Is.True);
        Assert.That(revealedRowsEn.Any(static r => r.Item == "Europa (Moon)"), Is.True);

        localization.SetLanguage(CivitasLanguage.German);
        IReadOnlyList<LedgerRowViewModel> revealedRowsDe = ledger.BuildLedgerRows(
            campaign,
            LedgerTabKind.Overview,
            MapScale.StarSystem,
            isGridVisible: false,
            isFogEnabled: true,
            selectedCoord: null);
        Assert.That(revealedRowsDe.Any(static r => r.Category == "Himmelskörper" && r.Item == "Erde (Planet)" && r.Status == "Sichtbar — Heimatwelt"), Is.True);
        Assert.That(revealedRowsDe.Any(static r => r.Category == "Himmelskörper" && r.Item == "Merkur (Planet)" && r.Status == "Erkundet"), Is.True);
        Assert.That(revealedRowsDe.Any(static r => r.Category == "Himmelskörper" && r.Item == "Saturn (Planet)" && r.Status.Contains("Beringt", StringComparison.Ordinal)), Is.True);
        Assert.That(revealedRowsDe.Any(static r => r.Category == "Himmelskörper" && r.Item == "Ganymed (Mond)" && r.Status.Contains("Begleitmond", StringComparison.Ordinal)), Is.True);

        string[] allSolBodies =
        [
            "Mercury", "Venus", "Earth", "Luna", "Mars",
            "Jupiter", "Io", "Europa", "Ganymede",
            "Saturn", "Titan", "Enceladus",
            "Uranus", "Neptune", "Triton",
        ];

        foreach (CivitasLanguage lang in new[] { CivitasLanguage.English, CivitasLanguage.German })
        {
            localization.SetLanguage(lang);
            foreach (string bodyName in allSolBodies)
            {
                Planet body = sol.Planets.Single(p => p.Name == bodyName);
                SelectionInspectorSnapshot snap = presenter.Inspect(campaign, MapScale.StarSystem, body.Coord, isFogEnabled: true);
                Assert.That(snap.SummaryLine, Is.Not.Empty, $"Empty summary for {bodyName} ({lang}).");
                Assert.That(snap.SummaryLine, Does.Not.StartWith("["), $"Missing summary localization for {bodyName} ({lang}).");
                Assert.That(localization.TryGet($"enum.celestial_body.{bodyName}", out string localizedName) && !string.IsNullOrWhiteSpace(localizedName), Is.True);
                Assert.That(snap.Title, Is.EqualTo(localizedName));
            }
        }
    }
}
