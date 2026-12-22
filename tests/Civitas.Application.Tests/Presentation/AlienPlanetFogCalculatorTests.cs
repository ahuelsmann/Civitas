using Civitas.Application.Presentation;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Universe;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class AlienPlanetFogCalculatorTests
{
    [Test]
    public void CameraArmDistanceMatchesOrthoMultiplierPastBaseDistance()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(AlienPlanetFogCalculator.ComputeCameraArmDistance(3.0f), Is.EqualTo(60.0f));
            Assert.That(AlienPlanetFogCalculator.ComputeCameraArmDistance(13.0f), Is.EqualTo(60.0f));
            Assert.That(AlienPlanetFogCalculator.ComputeCameraArmDistance(24.0f), Is.EqualTo(60.0f));
            Assert.That(AlienPlanetFogCalculator.ComputeCameraArmDistance(96.0f), Is.EqualTo(240.0f));
            Assert.That(AlienPlanetFogCalculator.ComputeCameraArmDistance(192.0f), Is.EqualTo(480.0f));
        }
    }

    [Test]
    public void ZoomScaledFogMaintainsConsistentTransmittanceAtOrtho13And96And192()
    {
        AlienPlanetVisualProfile lava = AlienPlanetVisualProfileCatalog.Resolve(
            "planet.lava_world",
            PlanetKind.VolcanicToxic,
            PlanetBodyKind.Volcanic);
        AlienPlanetVisualProfile ocean = AlienPlanetVisualProfileCatalog.Resolve(
            "planet.ocean_world",
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial);

        float lavaBaseDensity = lava.Atmosphere.FogDensity;
        float oceanBaseDensity = ocean.Atmosphere.FogDensity;

        float expectedLavaTransmittance = MathF.Exp(-lavaBaseDensity * 60.0f);
        float expectedOceanTransmittance = MathF.Exp(-oceanBaseDensity * 60.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogDensity(lavaBaseDensity, 13.0f),
                Is.EqualTo(lavaBaseDensity).Within(1e-6f));
            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogDensity(lavaBaseDensity, 96.0f),
                Is.EqualTo(lavaBaseDensity * 0.25f).Within(1e-6f));
            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogDensity(lavaBaseDensity, 192.0f),
                Is.EqualTo(lavaBaseDensity * 0.125f).Within(1e-6f));

            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogTransmittance(lavaBaseDensity, 13.0f),
                Is.EqualTo(expectedLavaTransmittance).Within(1e-5f));
            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogTransmittance(lavaBaseDensity, 96.0f),
                Is.EqualTo(expectedLavaTransmittance).Within(1e-5f));
            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogTransmittance(lavaBaseDensity, 192.0f),
                Is.EqualTo(expectedLavaTransmittance).Within(1e-5f));

            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogTransmittance(oceanBaseDensity, 13.0f),
                Is.EqualTo(expectedOceanTransmittance).Within(1e-5f));
            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogTransmittance(oceanBaseDensity, 96.0f),
                Is.EqualTo(expectedOceanTransmittance).Within(1e-5f));
            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogTransmittance(oceanBaseDensity, 192.0f),
                Is.EqualTo(expectedOceanTransmittance).Within(1e-5f));

            // Verify contrast is preserved vs unscaled fixed density at ortho 96 and 192.
            Assert.That(
                AlienPlanetFogCalculator.ComputeZoomScaledFogTransmittance(lavaBaseDensity, 192.0f),
                Is.GreaterThan(0.65f));
        }
    }

    [Test]
    public void ZeroDensityAndInvalidArgumentsAreHandledPredictably()
    {
        AlienPlanetVisualProfile earth = AlienPlanetVisualProfileCatalog.Resolve(
            "planet.earth_like",
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(AlienPlanetFogCalculator.ComputeZoomScaledFogDensity(earth.Atmosphere.FogDensity, 192.0f), Is.EqualTo(0.0f));
            Assert.That(AlienPlanetFogCalculator.ComputeZoomScaledFogTransmittance(0.0f, 192.0f), Is.EqualTo(1.0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AlienPlanetFogCalculator.ComputeCameraArmDistance(0.0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AlienPlanetFogCalculator.ComputeCameraArmDistance(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => AlienPlanetFogCalculator.ComputeCameraArmDistance(13.0f, 0.0f));
        }
    }
}
