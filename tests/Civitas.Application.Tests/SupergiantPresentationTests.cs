using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class SupergiantPresentationTests
{
    [Test]
    public void ScaleFocusCalculatorComputesExactFootprintCentroidInLocalAndWorldSpace()
    {
        HexCoord[] fourTiles =
        [
            HexCoord.FromOffset(10, 10),
            HexCoord.FromOffset(11, 10),
            HexCoord.FromOffset(10, 11),
            HexCoord.FromOffset(11, 11),
        ];

        (float cx, float cz) = ScaleFocusCalculator.GetFootprintCenterXZ(fourTiles, 1.15f);
        (float x0, float z0) = ScaleFocusCalculator.GetHexCenterXZ(fourTiles[0], 1.15f);
        (float x1, float z1) = ScaleFocusCalculator.GetHexCenterXZ(fourTiles[1], 1.15f);
        (float x2, float z2) = ScaleFocusCalculator.GetHexCenterXZ(fourTiles[2], 1.15f);
        (float x3, float z3) = ScaleFocusCalculator.GetHexCenterXZ(fourTiles[3], 1.15f);

        var planetDims = new HexMapDimensions(160, 128, wrapsEastWest: true);
        var galDims = new HexMapDimensions(64, 48, wrapsEastWest: false);
        (float offX, float offZ) = ScaleFocusCalculator.GetLayerOffsetXZ(planetDims, 1.0f, galDims, 1.15f, 4.8f);
        (float wx, float wz) = ScaleFocusCalculator.GetWorldSpaceFootprintCenterXZ(planetDims, 1.0f, galDims, 1.15f, 4.8f, fourTiles);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => ScaleFocusCalculator.GetFootprintCenterXZ(null!, 1.15f));
            Assert.That(ScaleFocusCalculator.GetFootprintCenterXZ([], 1.15f), Is.EqualTo((0.0f, 0.0f)));
            Assert.That(cx, Is.EqualTo((x0 + x1 + x2 + x3) * 0.25f).Within(1e-4f));
            Assert.That(cz, Is.EqualTo((z0 + z1 + z2 + z3) * 0.25f).Within(1e-4f));
            Assert.That(wx, Is.EqualTo(offX + (cx * 4.8f)).Within(1e-4f));
            Assert.That(wz, Is.EqualTo(offZ + (cz * 4.8f)).Within(1e-4f));
        }
    }

    [Test]
    public void GalaxyInspectorAndLocalizationResolveAllFootprintTilesAndNewSpectralClasses()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                WorldSeed.Default,
                PlanetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(28, 28, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(32, 24, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: true));

        StarSystem supergiant = campaign.Universe.StarSystems.First(static s => s.IsMultiTile);
        // Reveal ONLY the 4th corner tile (not anchor) so anchor inspection must resolve best footprint visibility.
        campaign.GalaxySession.Fog.RevealRadius(supergiant.FootprintTiles[3], 0);

        var enLoc = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var deLoc = new EmbeddedJsonLocalizationService(CivitasLanguage.German);
        var enPresenter = new SelectionInspectorPresenter(enLoc);

        SelectionInspectorSnapshot snapPartialAnchor = enPresenter.Inspect(campaign, MapScale.Galaxy, supergiant.FootprintTiles[0], isFogEnabled: true);

        // Place a player unit on tile[2] so inspecting tile[0] finds the fleet on the supergiant footprint too.
        var probe = new SpaceUnitState(10, SpaceUnitKind.SpaceProbe, PlanetTurnSession.PlayerCivilizationId, HexCoord.Origin, 6, 6, 2, MapScale.StarSystem);
        _ = campaign.GalaxySession.EnterUnitFromJumpGate(probe, supergiant.FootprintTiles[2]);

        SelectionInspectorSnapshot snapAnchor = enPresenter.Inspect(campaign, MapScale.Galaxy, supergiant.FootprintTiles[0], isFogEnabled: true);
        SelectionInspectorSnapshot snapFourth = enPresenter.Inspect(campaign, MapScale.Galaxy, supergiant.FootprintTiles[3], isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapPartialAnchor.IsUnexplored, Is.False);
            Assert.That(snapPartialAnchor.Title, Is.EqualTo(supergiant.Name));
            Assert.That(snapAnchor.IsUnexplored, Is.False);
            Assert.That(snapAnchor.Title, Is.EqualTo(supergiant.Name));
            Assert.That(snapFourth.Title, Is.EqualTo(supergiant.Name));
            Assert.That(snapAnchor.Subtitle, Does.Contain("Supergiant"));
            Assert.That(snapFourth.Subtitle, Does.Contain("Supergiant"));
            Assert.That(snapAnchor.UnitStats, Is.Not.Null);
            Assert.That(snapFourth.UnitStats, Is.Not.Null);
            Assert.That(snapFourth.Properties.Single(static p => p.Label == "Hyperlanes").Value, Does.Not.Contain($"{supergiant.Name}, {supergiant.Name}"));

            foreach (SunSpectralClass spectral in Enum.GetValues<SunSpectralClass>())
            {
                Assert.That(enLoc.GetSpectralClassName(spectral), Is.Not.Empty);
                Assert.That(deLoc.GetSpectralClassName(spectral), Is.Not.Empty);
            }

            foreach (StarColor color in Enum.GetValues<StarColor>())
            {
                Assert.That(enLoc.GetStarColorName(color), Is.Not.Empty);
                Assert.That(deLoc.GetStarColorName(color), Is.Not.Empty);
            }

            foreach (StarSize size in Enum.GetValues<StarSize>())
            {
                Assert.That(enLoc.GetStarSizeName(size), Is.Not.Empty);
                Assert.That(deLoc.GetStarSizeName(size), Is.Not.Empty);
            }
        }
    }
}
