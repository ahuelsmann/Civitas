using Civitas.Application.Presentation;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class PlanetTransitionCachePolicyTests
{
    [Test]
    public void IsPrewarmAllowedForScale_AllowsOnlyPlanetAndStarSystem()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(PlanetTransitionCachePolicy.IsPrewarmAllowedForScale(MapScale.Planet), Is.True);
            Assert.That(PlanetTransitionCachePolicy.IsPrewarmAllowedForScale(MapScale.StarSystem), Is.True);
            Assert.That(PlanetTransitionCachePolicy.IsPrewarmAllowedForScale(MapScale.City), Is.False);
            Assert.That(PlanetTransitionCachePolicy.IsPrewarmAllowedForScale(MapScale.Galaxy), Is.False);
        }
    }

    [Test]
    public void CanStartPrewarm_RejectsDisallowedScaleOrPendingForegroundTransition()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(PlanetTransitionCachePolicy.CanStartPrewarm(MapScale.Planet, hasPendingForegroundTransition: false), Is.True);
            Assert.That(PlanetTransitionCachePolicy.CanStartPrewarm(MapScale.StarSystem, hasPendingForegroundTransition: false), Is.True);
            Assert.That(PlanetTransitionCachePolicy.CanStartPrewarm(MapScale.Planet, hasPendingForegroundTransition: true), Is.False);
            Assert.That(PlanetTransitionCachePolicy.CanStartPrewarm(MapScale.StarSystem, hasPendingForegroundTransition: true), Is.False);
            Assert.That(PlanetTransitionCachePolicy.CanStartPrewarm(MapScale.City, hasPendingForegroundTransition: false), Is.False);
            Assert.That(PlanetTransitionCachePolicy.CanStartPrewarm(MapScale.Galaxy, hasPendingForegroundTransition: false), Is.False);
        }
    }

    [Test]
    public void ShouldDeferPrewarm_ReturnsRemainingDelayUntilSettleWindowExpires()
    {
        const long freq = 10_000_000L; // 100 ns ticks per second
        var settleDelay = TimeSpan.FromMilliseconds(350);
        long t0 = 1_000_000_000L;

        bool immediateDefer = PlanetTransitionCachePolicy.ShouldDeferPrewarm(
            t0, t0 + 1_000_000L, freq, settleDelay, out TimeSpan remaining100Ms);
        bool exactBoundaryDefer = PlanetTransitionCachePolicy.ShouldDeferPrewarm(
            t0, t0 + 3_500_000L, freq, settleDelay, out TimeSpan remainingAtBoundary);
        bool pastBoundaryDefer = PlanetTransitionCachePolicy.ShouldDeferPrewarm(
            t0, t0 + 5_000_000L, freq, settleDelay, out TimeSpan remainingPastBoundary);
        bool neverTransitionedDefer = PlanetTransitionCachePolicy.ShouldDeferPrewarm(
            0L, t0, freq, settleDelay, out TimeSpan remainingZeroTimestamp);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(immediateDefer, Is.True);
            Assert.That(remaining100Ms.TotalMilliseconds, Is.EqualTo(250.0).Within(0.01));
            Assert.That(exactBoundaryDefer, Is.False);
            Assert.That(remainingAtBoundary, Is.EqualTo(TimeSpan.Zero));
            Assert.That(pastBoundaryDefer, Is.False);
            Assert.That(remainingPastBoundary, Is.EqualTo(TimeSpan.Zero));
            Assert.That(neverTransitionedDefer, Is.False);
            Assert.That(remainingZeroTimestamp, Is.EqualTo(TimeSpan.Zero));
        }
    }

    [Test]
    public void TrySelectEvictionCandidate_EvictsOldestInactiveEntryOnlyWhenOverLimit()
    {
        var underLimit = new[]
        {
            ("Earth", 1L, false),
            ("Mars", 2L, false),
            ("Moon", 3L, true),
        };
        bool underEvicted = PlanetTransitionCachePolicy.TrySelectEvictionCandidate(
            underLimit, totalCount: 3, maxCachedLayers: 3, out string? underKey);

        var overLimitActiveOldest = new[]
        {
            ("Earth", 1L, true),
            ("Mars", 2L, false),
            ("Moon", 3L, false),
            ("Titan", 4L, false),
        };
        bool overEvicted = PlanetTransitionCachePolicy.TrySelectEvictionCandidate(
            overLimitActiveOldest, totalCount: 4, maxCachedLayers: 3, out string? overKey);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(underEvicted, Is.False);
            Assert.That(underKey, Is.Null);
            Assert.That(overEvicted, Is.True);
            Assert.That(overKey, Is.EqualTo("Mars"));
        }
    }

    [Test]
    public void CanBypassOffThreadPreparation_RequiresMaterializedAndCachedLayer()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(PlanetTransitionCachePolicy.CanBypassOffThreadPreparation(true, true), Is.True);
            Assert.That(PlanetTransitionCachePolicy.CanBypassOffThreadPreparation(false, true), Is.False);
            Assert.That(PlanetTransitionCachePolicy.CanBypassOffThreadPreparation(true, false), Is.False);
        }
    }

    [Test]
    public void SignatureHelpers_DetectMutationsAndStayOrderIndependentWhenAccumulated()
    {
        long baseSig = PlanetTransitionCachePolicy.BeginSignature();
        baseSig = PlanetTransitionCachePolicy.MixNullableCoord(baseSig, HexCoord.FromOffset(4, 7));
        baseSig = PlanetTransitionCachePolicy.MixString(baseSig, "settler_wagon");

        long changedCoordSig = PlanetTransitionCachePolicy.BeginSignature();
        changedCoordSig = PlanetTransitionCachePolicy.MixNullableCoord(changedCoordSig, HexCoord.FromOffset(4, 8));
        changedCoordSig = PlanetTransitionCachePolicy.MixString(changedCoordSig, "settler_wagon");

        long nullCoordSig = PlanetTransitionCachePolicy.BeginSignature();
        nullCoordSig = PlanetTransitionCachePolicy.MixNullableCoord(nullCoordSig, null);
        nullCoordSig = PlanetTransitionCachePolicy.MixString(nullCoordSig, "settler_wagon");

        long itemA = PlanetTransitionCachePolicy.MixCoord(PlanetTransitionCachePolicy.BeginSignature(), HexCoord.FromOffset(1, 2));
        long itemB = PlanetTransitionCachePolicy.MixCoord(PlanetTransitionCachePolicy.BeginSignature(), HexCoord.FromOffset(9, 5));
        long orderAB = PlanetTransitionCachePolicy.CombineUnordered(PlanetTransitionCachePolicy.CombineUnordered(0L, itemA), itemB);
        long orderBA = PlanetTransitionCachePolicy.CombineUnordered(PlanetTransitionCachePolicy.CombineUnordered(0L, itemB), itemA);

        long road8 = PlanetTransitionCachePolicy.MixCoord(PlanetTransitionCachePolicy.BeginSignature(), new HexCoord(8, 10));
        long road13 = PlanetTransitionCachePolicy.MixCoord(PlanetTransitionCachePolicy.BeginSignature(), new HexCoord(13, 10));
        long road9 = PlanetTransitionCachePolicy.MixCoord(PlanetTransitionCachePolicy.BeginSignature(), new HexCoord(9, 10));
        long road12 = PlanetTransitionCachePolicy.MixCoord(PlanetTransitionCachePolicy.BeginSignature(), new HexCoord(12, 10));
        long layout8_13 = PlanetTransitionCachePolicy.CombineUnordered(PlanetTransitionCachePolicy.CombineUnordered(0L, road8), road13);
        long layout9_12 = PlanetTransitionCachePolicy.CombineUnordered(PlanetTransitionCachePolicy.CombineUnordered(0L, road9), road12);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(PlanetTransitionCachePolicy.CanReuseDynamicVisuals(baseSig, baseSig), Is.True);
            Assert.That(PlanetTransitionCachePolicy.CanReuseDynamicVisuals(null, baseSig), Is.False);
            Assert.That(PlanetTransitionCachePolicy.CanReuseDynamicVisuals(baseSig, changedCoordSig), Is.False);
            Assert.That(PlanetTransitionCachePolicy.CanReuseDynamicVisuals(baseSig, nullCoordSig), Is.False);
            Assert.That(orderAB, Is.EqualTo(orderBA));
            Assert.That(layout8_13, Is.Not.EqualTo(layout9_12));
        }
    }
}
