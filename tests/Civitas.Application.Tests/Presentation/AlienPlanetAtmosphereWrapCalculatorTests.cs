using Civitas.Application.Presentation;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class AlienPlanetAtmosphereWrapCalculatorTests
{
    private const float WrapPeriodX = 277.128129f;
    private const float WorldCenterX = 138.13101f;

    [Test]
    public void WrappedRenderTargetXAlignsAcrossEastAndWestSeams()
    {
        float minX = WorldCenterX - (WrapPeriodX * 0.5f);
        float maxX = WorldCenterX + (WrapPeriodX * 0.5f);

        float eastOverflow = maxX + 4.5f;
        float westUnderflow = minX - 4.5f;

        float wrappedFromEast = AlienPlanetAtmosphereWrapCalculator.ComputeWrappedRenderTargetX(eastOverflow, WorldCenterX, WrapPeriodX);
        float wrappedFromWest = AlienPlanetAtmosphereWrapCalculator.ComputeWrappedRenderTargetX(westUnderflow, WorldCenterX, WrapPeriodX);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(wrappedFromEast, Is.InRange(minX, maxX));
            Assert.That(wrappedFromEast, Is.EqualTo(minX + 4.5f).Within(1e-3f));
            Assert.That(wrappedFromWest, Is.InRange(minX, maxX));
            Assert.That(wrappedFromWest, Is.EqualTo(maxX - 4.5f).Within(1e-3f));
            Assert.That(
                AlienPlanetAtmosphereWrapCalculator.ComputeWrappedRenderTargetX(eastOverflow, WorldCenterX, wrapPeriodX: 0.0f),
                Is.EqualTo(eastOverflow));
        }
    }

    [Test]
    public void EmitterPlacementSignalsRestartOnWrapJumpAndStaysContinuousDuringNormalPan()
    {
        float minX = WorldCenterX - (WrapPeriodX * 0.5f);
        float maxX = WorldCenterX + (WrapPeriodX * 0.5f);

        AtmosphereEmitterPlacement nearEastSeam = AlienPlanetAtmosphereWrapCalculator.ComputeEmitterPlacement(
            rawTargetX: maxX - 0.5f,
            targetZ: 24.0f,
            WorldCenterX,
            WrapPeriodX,
            orthoSize: 13.0f,
            previousEmitterX: null);

        AtmosphereEmitterPlacement smoothEastStep = AlienPlanetAtmosphereWrapCalculator.ComputeEmitterPlacement(
            rawTargetX: maxX - 0.2f,
            targetZ: 24.0f,
            WorldCenterX,
            WrapPeriodX,
            orthoSize: 13.0f,
            previousEmitterX: nearEastSeam.X);

        AtmosphereEmitterPlacement crossedEastToWest = AlienPlanetAtmosphereWrapCalculator.ComputeEmitterPlacement(
            rawTargetX: maxX + 0.3f,
            targetZ: 24.0f,
            WorldCenterX,
            WrapPeriodX,
            orthoSize: 96.0f,
            previousEmitterX: smoothEastStep.X);

        AtmosphereEmitterPlacement crossedWestToEast = AlienPlanetAtmosphereWrapCalculator.ComputeEmitterPlacement(
            rawTargetX: minX - 0.4f,
            targetZ: 24.0f,
            WorldCenterX,
            WrapPeriodX,
            orthoSize: 192.0f,
            previousEmitterX: crossedEastToWest.X);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(nearEastSeam.ShouldRestartEmitter, Is.False);
            Assert.That(nearEastSeam.Y, Is.EqualTo(4.2f).Within(1e-4f));

            Assert.That(smoothEastStep.ShouldRestartEmitter, Is.False);
            Assert.That(smoothEastStep.X, Is.EqualTo(maxX - 0.2f).Within(1e-3f));

            Assert.That(crossedEastToWest.ShouldRestartEmitter, Is.True);
            Assert.That(crossedEastToWest.X, Is.EqualTo(minX + 0.3f).Within(1e-3f));
            Assert.That(crossedEastToWest.Y, Is.EqualTo(9.2f).Within(1e-4f));

            Assert.That(crossedWestToEast.ShouldRestartEmitter, Is.True);
            Assert.That(crossedWestToEast.X, Is.EqualTo(maxX - 0.4f).Within(1e-3f));
            Assert.That(crossedWestToEast.Y, Is.EqualTo(9.2f).Within(1e-4f));
        }
    }
}
