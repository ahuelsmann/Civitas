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
internal sealed class ScaleFocusAndBarrierTests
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
    public void ScaleZoomBarrierDetentStopsAtBoundaryAndRequiresExtraScrollNotchToBreak()
    {
        var barrier = new ScaleZoomBarrier(1.5);
        const float minOrtho = 3.0f;
        const float maxOrtho = 58.0f;
        const float drillBreak = 2.6f;
        const float exitBreak = 64.0f;

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new ScaleZoomBarrier(0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new ScaleZoomBarrier(1.0, 1.0));
            Assert.That(barrier.IdleTimeoutSeconds, Is.EqualTo(1.5));
            Assert.That(barrier.MinimumArmSeconds, Is.EqualTo(ScaleZoomBarrier.DefaultMinimumArmSeconds));

            // 1. Mid-range zoom-in moves smoothly without arming.
            ScaleZoomStepResult midIn = barrier.EvaluateScrollStep(10.0f, 0.88f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(midIn.NextTargetOrthoSize, Is.EqualTo(8.8f).Within(1e-4f));
            Assert.That(midIn.ArmedBarrier, Is.False);
            Assert.That(midIn.BrokeBarrier, Is.False);
            Assert.That(barrier.PendingDirection, Is.Zero);

            // 2. Scroll notch reaching inner boundary stops at minOrtho and arms barrier (-1).
            ScaleZoomStepResult hitInner = barrier.EvaluateScrollStep(3.2f, 0.88f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(hitInner.NextTargetOrthoSize, Is.EqualTo(minOrtho));
            Assert.That(hitInner.ArmedBarrier, Is.True);
            Assert.That(hitInner.BrokeBarrier, Is.False);
            Assert.That(barrier.PendingDirection, Is.EqualTo(-1));

            // 3. Reversing direction disarms barrier immediately.
            ScaleZoomStepResult reverse = barrier.EvaluateScrollStep(minOrtho, 1.136f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(reverse.ArmedBarrier, Is.False);
            Assert.That(barrier.PendingDirection, Is.Zero);

            // 4. Arm inner again; continuous 50ms rapid wheel bursts stay blocked without breaking until a >= 0.14s pause + extra notch,
            // and another scroll while already past the boundary never cancels the transition back to minOrtho.
            ScaleZoomStepResult rearmInner = barrier.EvaluateScrollStep(minOrtho, 0.88f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(rearmInner.ArmedBarrier, Is.True);
            for (int tick = 0; tick < 4; tick++)
            {
                barrier.AdvanceTime(0.05);
                ScaleZoomStepResult burst = barrier.EvaluateScrollStep(minOrtho, 0.88f, minOrtho, maxOrtho, drillBreak, exitBreak);
                Assert.That(burst.ArmedBarrier, Is.True);
                Assert.That(burst.BrokeBarrier, Is.False);
                Assert.That(burst.NextTargetOrthoSize, Is.EqualTo(minOrtho));
            }

            barrier.AdvanceTime(0.15);
            ScaleZoomStepResult breakInner = barrier.EvaluateScrollStep(minOrtho, 0.88f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(breakInner.BrokeBarrier, Is.True);
            Assert.That(breakInner.NextTargetOrthoSize, Is.EqualTo(drillBreak));
            Assert.That(barrier.PendingDirection, Is.Zero);
            ScaleZoomStepResult followThroughInner = barrier.EvaluateScrollStep(drillBreak, 0.88f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(followThroughInner.NextTargetOrthoSize, Is.EqualTo(drillBreak));

            // 5. Outer boundary stops at maxOrtho, resets if idle >= 1.5s, breaks on deliberate extra notch, and never reverts on extra out-scroll.
            ScaleZoomStepResult hitOuter = barrier.EvaluateScrollStep(54.0f, 1.136f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(hitOuter.NextTargetOrthoSize, Is.EqualTo(maxOrtho));
            Assert.That(hitOuter.ArmedBarrier, Is.True);
            Assert.That(barrier.PendingDirection, Is.EqualTo(1));

            barrier.AdvanceTime(1.6);
            Assert.That(barrier.PendingDirection, Is.Zero);

            ScaleZoomStepResult rearmOuter = barrier.EvaluateScrollStep(maxOrtho, 1.136f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(rearmOuter.ArmedBarrier, Is.True);
            barrier.AdvanceTime(0.20);
            ScaleZoomStepResult breakOuter = barrier.EvaluateScrollStep(maxOrtho, 1.136f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(breakOuter.BrokeBarrier, Is.True);
            Assert.That(breakOuter.NextTargetOrthoSize, Is.EqualTo(exitBreak));
            ScaleZoomStepResult followThroughOuter = barrier.EvaluateScrollStep(exitBreak, 1.136f, minOrtho, maxOrtho, drillBreak, exitBreak);
            Assert.That(followThroughOuter.NextTargetOrthoSize, Is.EqualTo(exitBreak));

            // 6. Clamps cleanly when transition target is null.
            ScaleZoomStepResult noDrill = barrier.EvaluateScrollStep(3.1f, 0.88f, minOrtho, maxOrtho, drillDownBreakOrtho: null, exitBreak);
            Assert.That(noDrill.NextTargetOrthoSize, Is.EqualTo(minOrtho));
            Assert.That(noDrill.ArmedBarrier, Is.False);
            ScaleZoomStepResult noExit = barrier.EvaluateScrollStep(56.0f, 1.136f, minOrtho, maxOrtho, drillBreak, exitUpBreakOrtho: null);
            Assert.That(noExit.NextTargetOrthoSize, Is.EqualTo(maxOrtho));
            Assert.That(noExit.ArmedBarrier, Is.False);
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
    }
}
