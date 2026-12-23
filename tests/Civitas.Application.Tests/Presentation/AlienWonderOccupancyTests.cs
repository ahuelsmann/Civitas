using Civitas.Application.Presentation;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class AlienWonderOccupancyTests
{
    [Test]
    public void OccupancyPolicyHidesGroundWondersOnOwnOrNeighboringReachTilesWhilePreservingSkyWonders()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: false, isSkyBorne: false, isTileOccupied: false), Is.False);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: false, isSkyBorne: true, isTileOccupied: false), Is.False);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: true, isSkyBorne: false, isTileOccupied: false), Is.True);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: true, isSkyBorne: false, isTileOccupied: true), Is.False);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: true, isSkyBorne: false, isTileOccupied: false, hasOccupiedNeighborInReach: true), Is.False);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: true, isSkyBorne: true, isTileOccupied: true, hasOccupiedNeighborInReach: true), Is.True);
        }
    }

    [Test]
    public void EveryWonderKindHasBoundedGroundExtentOrSafeSkyClearance()
    {
        float hexInradius = AlienWonderOccupancyPolicy.ComputeHexInradius();
        float hexSpacing = AlienWonderOccupancyPolicy.ComputeHexCenterSpacing();
        float maxGroundScale = AlienWonderExtentCatalog.GroundMinScale + AlienWonderExtentCatalog.GroundScaleSpan;
        float maxSkyScale = AlienWonderExtentCatalog.SkyMinScale + AlienWonderExtentCatalog.SkyScaleSpan;

        IReadOnlyList<AlienWonderKind> allKinds = AlienWonderExtentCatalog.AllKinds;
        Assert.That(allKinds.Count, Is.EqualTo(15));

        foreach (AlienWonderKind kind in allKinds)
        {
            AlienWonderExtentSpec spec = AlienWonderExtentCatalog.GetSpec(kind);
            if (!spec.IsSkyBorne)
            {
                float maxWorldRadius = AlienWonderExtentCatalog.ComputeWorldHorizontalRadius(kind, maxGroundScale);
                float neighborCityGap = hexSpacing - maxWorldRadius - AlienWonderOccupancyPolicy.MaxNeighborOccupantRadius;
                Assert.That(
                    maxWorldRadius,
                    Is.LessThanOrEqualTo(AlienWonderExtentCatalog.MaxGroundWorldHorizontalRadius),
                    $"Ground/water wonder {kind} max world radius {maxWorldRadius:F3} exceeds 0.82.");
                Assert.That(
                    maxWorldRadius,
                    Is.LessThan(hexInradius),
                    $"Ground/water wonder {kind} max world radius {maxWorldRadius:F3} exceeds hex inradius {hexInradius:F3}.");
                Assert.That(
                    neighborCityGap,
                    Is.GreaterThan(0.25f),
                    $"Ground/water wonder {kind} leaves insufficient neighbor-city clearance ({neighborCityGap:F3}).");
            }
            else
            {
                foreach (float scale in new[] { AlienWonderExtentCatalog.SkyMinScale, maxSkyScale })
                {
                    float minBaseAlt = AlienWonderExtentCatalog.ComputeMinimumSkyBaseAltitude(kind, scale);
                    float lowestSolidY = AlienWonderExtentCatalog.ComputeLowestSolidAltitudeAboveGround(kind, minBaseAlt, scale);
                    float lowestTotalY = minBaseAlt - (spec.LocalTotalDepth * scale * spec.VerticalStretchMax) - spec.VerticalBobAmplitude;

                    Assert.That(
                        lowestSolidY,
                        Is.GreaterThanOrEqualTo(1.60f),
                        $"Sky wonder {kind} at scale {scale:F2} dips to {lowestSolidY:F3} above ground (must stay >= 1.60).");
                    Assert.That(
                        lowestSolidY,
                        Is.GreaterThan(AlienWonderExtentCatalog.LargeCityReferenceHeight),
                        $"Sky wonder {kind} at scale {scale:F2} must clear LargeCity height.");
                    Assert.That(
                        lowestTotalY,
                        Is.GreaterThan(0.0f),
                        $"Sky wonder {kind} tether/total bottom at scale {scale:F2} must remain above ground.");
                }
            }
        }
    }

    [Test]
    public void AllArchetypesAndSeedsRespectNeighborHexExtentAndSkyAltitudeClearance()
    {
        var dims = new HexMapDimensions(48, 32, wrapsEastWest: true);
        float hexInradius = AlienWonderOccupancyPolicy.ComputeHexInradius();
        float hexSpacing = AlienWonderOccupancyPolicy.ComputeHexCenterSpacing();

        int totalGroundAndWaterChecked = 0;
        int totalSkyChecked = 0;
        int jellyfishChecked = 0;
        float maxObservedGroundRadius = 0.0f;
        float minObservedSkyLowestY = float.MaxValue;
        float minObservedJellyfishLowestY = float.MaxValue;

        foreach (PlanetArchetypeDefinition arch in GameContentCatalog.Default.PlanetArchetypes)
        {
            for (ulong seed = 1UL; seed <= 12UL; seed++)
            {
                PlanetMap map = PlanetMapGenerator.Generate(
                    dims,
                    arch.PlanetType,
                    new WorldSeed(seed),
                    includeSampleBorder: true,
                    bodyKind: arch.BodyKind,
                    contentCatalog: GameContentCatalog.Default,
                    planetArchetypeId: arch.Id);

                IReadOnlyList<AlienWonderPlacement> placements = AlienWonderPlacementPlanner.PlanWonders(map, arch.BodyKind);
                foreach (AlienWonderPlacement placement in placements)
                {
                    if (!placement.IsSkyBorne)
                    {
                        totalGroundAndWaterChecked++;
                        float worldRadius = AlienWonderExtentCatalog.ComputeWorldHorizontalRadius(placement.Kind, placement.Scale);
                        maxObservedGroundRadius = MathF.Max(maxObservedGroundRadius, worldRadius);

                        Assert.That(
                            worldRadius,
                            Is.LessThanOrEqualTo(AlienWonderExtentCatalog.MaxGroundWorldHorizontalRadius),
                            $"{arch.Id} seed={seed} {placement.Kind} exceeds 0.82 radius ({worldRadius:F3}).");
                        Assert.That(
                            worldRadius,
                            Is.LessThan(hexInradius),
                            $"{arch.Id} seed={seed} {placement.Kind} crosses own hex boundary ({worldRadius:F3} >= {hexInradius:F3}).");
                        Assert.That(
                            worldRadius + AlienWonderOccupancyPolicy.MaxNeighborOccupantRadius,
                            Is.LessThan(hexSpacing),
                            $"{arch.Id} seed={seed} {placement.Kind} overlaps neighbor city footprint.");
                    }
                    else
                    {
                        totalSkyChecked++;
                        AlienWonderExtentSpec spec = AlienWonderExtentCatalog.GetSpec(placement.Kind);
                        float worstCaseLowestY = AlienWonderExtentCatalog.ComputeLowestSolidAltitudeAboveGround(
                            placement.Kind,
                            placement.AltitudeOffset,
                            placement.Scale);

                        // Sample across 16 bobbing/pulse phases to verify dynamic motion clearance as well.
                        for (int step = 0; step < 16; step++)
                        {
                            float phase = MathF.Tau * step / 16.0f;
                            float bobY = MathF.Sin(phase) * spec.VerticalBobAmplitude;
                            float stretch = 1.0f + ((spec.VerticalStretchMax - 1.0f) * MathF.Max(0.0f, -MathF.Sin(phase)));
                            float dynamicLowestY = placement.AltitudeOffset + bobY - (spec.LocalSolidDepth * placement.Scale * stretch);

                            Assert.That(
                                dynamicLowestY,
                                Is.GreaterThan(1.20f),
                                $"{arch.Id} seed={seed} {placement.Kind} dipped to {dynamicLowestY:F3} at phase {phase:F2}.");
                            Assert.That(
                                dynamicLowestY,
                                Is.GreaterThanOrEqualTo(1.60f),
                                $"{arch.Id} seed={seed} {placement.Kind} dipped below 1.60 ({dynamicLowestY:F3}).");
                        }

                        minObservedSkyLowestY = MathF.Min(minObservedSkyLowestY, worstCaseLowestY);
                        if (placement.Kind == AlienWonderKind.BioSkySporeJellyfish)
                        {
                            jellyfishChecked++;
                            minObservedJellyfishLowestY = MathF.Min(minObservedJellyfishLowestY, worstCaseLowestY);
                        }
                    }
                }
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(totalGroundAndWaterChecked, Is.GreaterThan(100));
            Assert.That(totalSkyChecked, Is.GreaterThan(100));
            Assert.That(jellyfishChecked, Is.GreaterThan(10));
            Assert.That(maxObservedGroundRadius, Is.LessThanOrEqualTo(AlienWonderExtentCatalog.MaxGroundWorldHorizontalRadius));
            Assert.That(minObservedSkyLowestY, Is.GreaterThanOrEqualTo(1.60f));
            Assert.That(minObservedJellyfishLowestY, Is.GreaterThanOrEqualTo(1.60f));
        }
    }

    [Test]
    public void NeighborOccupancyPolicyBlocksMultiHexReachIncludingAcrossEastWestSeam()
    {
        var dims = new HexMapDimensions(48, 32, wrapsEastWest: true);
        HexCoord seamWonderCoord = HexCoord.FromOffset(0, 10);
        Assert.That(dims.TryResolveNeighbor(seamWonderCoord, HexDirection.West, out HexCoord wrappedNeighbor), Is.True);
        var neighborOccupied = new HashSet<HexCoord> { wrappedNeighbor };

        using (Assert.EnterMultipleScope())
        {
            // Normal ground wonder at planned max scale fits within its own hex, so neighbor occupancy does not block it.
            Assert.That(
                AlienWonderOccupancyPolicy.HasOccupiedNeighborInReach(
                    dims,
                    seamWonderCoord,
                    AlienWonderKind.LavaObsidianCalderaArch,
                    AlienWonderExtentCatalog.GroundMinScale + AlienWonderExtentCatalog.GroundScaleSpan,
                    neighborOccupied),
                Is.False);

            // Hypothetical oversized multi-hex scale exceeding hex inradius triggers wrapped neighbor blocking.
            Assert.That(
                AlienWonderOccupancyPolicy.HasOccupiedNeighborInReach(
                    dims,
                    seamWonderCoord,
                    AlienWonderKind.LavaObsidianCalderaArch,
                    scale: 2.0f,
                    neighborOccupied),
                Is.True);
            Assert.That(
                AlienWonderOccupancyPolicy.IsFootprintBlockedByOccupancy(
                    dims,
                    seamWonderCoord,
                    AlienWonderKind.LavaObsidianCalderaArch,
                    scale: 2.0f,
                    neighborOccupied),
                Is.True);

            // Sky-borne wonders are never blocked by own or neighbor ground occupancy.
            Assert.That(
                AlienWonderOccupancyPolicy.IsFootprintBlockedByOccupancy(
                    dims,
                    seamWonderCoord,
                    AlienWonderKind.BioSkySporeJellyfish,
                    scale: 2.0f,
                    neighborOccupied),
                Is.False);
        }
    }

    [Test]
    public void WonderPlannerAvoidsOccupiedTilesForGroundAndWaterWonders()
    {
        var dims = new HexMapDimensions(48, 32, wrapsEastWest: true);
        PlanetArchetypeDefinition lavaArch = GameContentCatalog.Default.PlanetArchetypes.First(p => p.Id == "planet.lava_world");
        PlanetMap map = PlanetMapGenerator.Generate(
            dims,
            lavaArch.PlanetType,
            new WorldSeed(777UL),
            includeSampleBorder: true,
            bodyKind: lavaArch.BodyKind,
            contentCatalog: GameContentCatalog.Default,
            planetArchetypeId: lavaArch.Id);

        IReadOnlyList<AlienWonderPlacement> baseline = AlienWonderPlacementPlanner.PlanWonders(map, lavaArch.BodyKind);
        var groundCoords = baseline.Where(w => !w.IsSkyBorne).Select(w => w.Coord).ToHashSet();
        Assert.That(groundCoords, Is.Not.Empty);

        IReadOnlyList<AlienWonderPlacement> filtered = AlienWonderPlacementPlanner.PlanWonders(
            map,
            lavaArch.BodyKind,
            occupiedCoords: groundCoords);

        foreach (AlienWonderPlacement wonder in filtered)
        {
            if (!wonder.IsSkyBorne)
            {
                Assert.That(groundCoords.Contains(wonder.Coord), Is.False, $"Non-sky wonder {wonder.Kind} placed on occupied tile {wonder.Coord}.");
            }
        }
    }
}
