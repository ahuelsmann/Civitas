using Civitas.Application.Presentation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class ZoomProgressCalculatorTests
{
    private const float CityMin = 2.2f;
    private const float CityMax = 40.0f;
    private const float PlanetMin = 2.9f;
    private const float PlanetMax = 92.0f;
    private const float StarSystemMin = 5.2f;
    private const float StarSystemMax = 114.0f;
    private const float GalaxyMin = 9.0f;
    private const float GalaxyMax = 260.0f;

    [Test]
    public void GetSegmentIndexMapsScalesInDeepToWideOrder()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ZoomProgressCalculator.GetSegmentIndex(MapScale.City), Is.Zero);
            Assert.That(ZoomProgressCalculator.GetSegmentIndex(MapScale.Planet), Is.EqualTo(1));
            Assert.That(ZoomProgressCalculator.GetSegmentIndex(MapScale.StarSystem), Is.EqualTo(2));
            Assert.That(ZoomProgressCalculator.GetSegmentIndex(MapScale.Galaxy), Is.EqualTo(3));
        }
    }

    [Test]
    public void ComputeNormalizedScaleProgressUsesLogarithmicNormalization()
    {
        float geometricMean = MathF.Sqrt(PlanetMin * PlanetMax);
        float quarterLog = PlanetMin * MathF.Pow(PlanetMax / PlanetMin, 0.25f);
        float threeQuarterLog = PlanetMin * MathF.Pow(PlanetMax / PlanetMin, 0.75f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                ZoomProgressCalculator.ComputeNormalizedScaleProgress(geometricMean, PlanetMin, PlanetMax),
                Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(
                ZoomProgressCalculator.ComputeNormalizedScaleProgress(quarterLog, PlanetMin, PlanetMax),
                Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(
                ZoomProgressCalculator.ComputeNormalizedScaleProgress(threeQuarterLog, PlanetMin, PlanetMax),
                Is.EqualTo(0.75f).Within(1e-5f));
        }
    }

    [Test]
    public void ComputeNormalizedScaleProgressProducesEqualIncrementsForEqualMultiplicativeSteps()
    {
        const float stepFactor = 1.25f;
        float o0 = PlanetMin * stepFactor;
        float o1 = o0 * stepFactor;
        float o2 = o1 * stepFactor;
        float o3 = o2 * stepFactor;

        float p0 = ZoomProgressCalculator.ComputeNormalizedScaleProgress(o0, PlanetMin, PlanetMax);
        float p1 = ZoomProgressCalculator.ComputeNormalizedScaleProgress(o1, PlanetMin, PlanetMax);
        float p2 = ZoomProgressCalculator.ComputeNormalizedScaleProgress(o2, PlanetMin, PlanetMax);
        float p3 = ZoomProgressCalculator.ComputeNormalizedScaleProgress(o3, PlanetMin, PlanetMax);

        float delta01 = p1 - p0;
        float delta12 = p2 - p1;
        float delta23 = p3 - p2;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(delta01, Is.GreaterThan(0.0f));
            Assert.That(delta12, Is.EqualTo(delta01).Within(1e-5f));
            Assert.That(delta23, Is.EqualTo(delta01).Within(1e-5f));
        }
    }

    [TestCase(MapScale.City, CityMin, CityMax)]
    [TestCase(MapScale.Planet, PlanetMin, PlanetMax)]
    [TestCase(MapScale.StarSystem, StarSystemMin, StarSystemMax)]
    [TestCase(MapScale.Galaxy, GalaxyMin, GalaxyMax)]
    public void ComputeGlobalZoomProgressIsStrictlyMonotonicWithinEachScale(MapScale scale, float minOrtho, float maxOrtho)
    {
        const int sampleCount = 25;
        float previousLocal = -1.0f;
        float previousGlobal = -1.0f;

        for (int i = 0; i <= sampleCount; i++)
        {
            float t = i / (float)sampleCount;
            float ortho = minOrtho * MathF.Pow(maxOrtho / minOrtho, t);
            float local = ZoomProgressCalculator.ComputeNormalizedScaleProgress(ortho, minOrtho, maxOrtho);
            float global = ZoomProgressCalculator.ComputeGlobalZoomProgress(scale, ortho, minOrtho, maxOrtho);

            Assert.That(local, Is.GreaterThan(previousLocal), $"Expected local monotonicity at sample {i} for {scale}.");
            Assert.That(global, Is.GreaterThan(previousGlobal), $"Expected global monotonicity at sample {i} for {scale}.");

            previousLocal = local;
            previousGlobal = global;
        }
    }

    [Test]
    public void ComputeGlobalZoomProgressMaintainsExactBoundaryContinuityAcrossAllFourScales()
    {
        float cityMin = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.City, CityMin, CityMin, CityMax);
        float cityMax = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.City, CityMax, CityMin, CityMax);
        float planetMin = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Planet, PlanetMin, PlanetMin, PlanetMax);
        float planetMax = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Planet, PlanetMax, PlanetMin, PlanetMax);
        float systemMin = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.StarSystem, StarSystemMin, StarSystemMin, StarSystemMax);
        float systemMax = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.StarSystem, StarSystemMax, StarSystemMin, StarSystemMax);
        float galaxyMin = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Galaxy, GalaxyMin, GalaxyMin, GalaxyMax);
        float galaxyMax = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Galaxy, GalaxyMax, GalaxyMin, GalaxyMax);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMin, Is.EqualTo(0.00f));
            Assert.That(cityMax, Is.EqualTo(0.25f));
            Assert.That(planetMin, Is.EqualTo(0.25f));
            Assert.That(cityMax, Is.EqualTo(planetMin));
            Assert.That(planetMax, Is.EqualTo(0.50f));
            Assert.That(systemMin, Is.EqualTo(0.50f));
            Assert.That(planetMax, Is.EqualTo(systemMin));
            Assert.That(systemMax, Is.EqualTo(0.75f));
            Assert.That(galaxyMin, Is.EqualTo(0.75f));
            Assert.That(systemMax, Is.EqualTo(galaxyMin));
            Assert.That(galaxyMax, Is.EqualTo(1.00f));
        }
    }

    [Test]
    public void ComputeNormalizedAndGlobalProgressClampOutOfRangeAndNonFiniteInputs()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ZoomProgressCalculator.ComputeNormalizedScaleProgress(0.0f, PlanetMin, PlanetMax), Is.Zero);
            Assert.That(ZoomProgressCalculator.ComputeNormalizedScaleProgress(-10.0f, PlanetMin, PlanetMax), Is.Zero);
            Assert.That(ZoomProgressCalculator.ComputeNormalizedScaleProgress(float.NegativeInfinity, PlanetMin, PlanetMax), Is.Zero);
            Assert.That(ZoomProgressCalculator.ComputeNormalizedScaleProgress(float.NaN, PlanetMin, PlanetMax), Is.Zero);
            Assert.That(ZoomProgressCalculator.ComputeNormalizedScaleProgress(PlanetMin * 0.5f, PlanetMin, PlanetMax), Is.Zero);
            Assert.That(ZoomProgressCalculator.ComputeNormalizedScaleProgress(PlanetMax * 2.0f, PlanetMin, PlanetMax), Is.EqualTo(1.0f));
            Assert.That(ZoomProgressCalculator.ComputeNormalizedScaleProgress(float.PositiveInfinity, PlanetMin, PlanetMax), Is.EqualTo(1.0f));

            Assert.That(ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.City, 0.1f, CityMin, CityMax), Is.Zero);
            Assert.That(ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Planet, 0.1f, PlanetMin, PlanetMax), Is.EqualTo(0.25f));
            Assert.That(ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Planet, 500.0f, PlanetMin, PlanetMax), Is.EqualTo(0.50f));
            Assert.That(ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Galaxy, 5000.0f, GalaxyMin, GalaxyMax), Is.EqualTo(1.00f));
        }
    }

    [Test]
    public void ComputeGlobalZoomProgressPlacesHysteresisLandingsAdjacentToScaleBoundaries()
    {
        float cityExitToPlanet = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Planet, 3.20f, PlanetMin, PlanetMax);
        float planetEnterCity = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.City, 36.5f, CityMin, CityMax);
        float planetExitToSystem = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.StarSystem, 5.75f, StarSystemMin, StarSystemMax);
        float systemEnterPlanet = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Planet, 84.0f, PlanetMin, PlanetMax);
        float systemExitToGalaxy = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.Galaxy, 9.95f, GalaxyMin, GalaxyMax);
        float galaxyEnterSystem = ZoomProgressCalculator.ComputeGlobalZoomProgress(MapScale.StarSystem, 104.0f, StarSystemMin, StarSystemMax);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(planetEnterCity, Is.InRange(0.23f, 0.25f));
            Assert.That(cityExitToPlanet, Is.InRange(0.25f, 0.27f));
            Assert.That(systemEnterPlanet, Is.InRange(0.48f, 0.50f));
            Assert.That(planetExitToSystem, Is.InRange(0.50f, 0.52f));
            Assert.That(galaxyEnterSystem, Is.InRange(0.73f, 0.75f));
            Assert.That(systemExitToGalaxy, Is.InRange(0.75f, 0.77f));
        }
    }

    [Test]
    public void InvalidBoundsOrScaleThrowArgumentOutOfRangeException()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ZoomProgressCalculator.GetSegmentIndex((MapScale)99));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ZoomProgressCalculator.ComputeNormalizedScaleProgress(5.0f, 0.0f, 10.0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ZoomProgressCalculator.ComputeNormalizedScaleProgress(5.0f, -1.0f, 10.0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ZoomProgressCalculator.ComputeNormalizedScaleProgress(5.0f, float.NaN, 10.0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ZoomProgressCalculator.ComputeNormalizedScaleProgress(5.0f, 10.0f, 10.0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ZoomProgressCalculator.ComputeNormalizedScaleProgress(5.0f, 10.0f, 5.0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ZoomProgressCalculator.ComputeNormalizedScaleProgress(5.0f, 2.0f, float.PositiveInfinity));
        }
    }
}
