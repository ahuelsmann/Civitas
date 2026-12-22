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
    public void OccupancyPolicyHidesGroundWondersOnOccupiedTilesWhilePreservingSkyWonders()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: false, isSkyBorne: false, isTileOccupied: false), Is.False);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: false, isSkyBorne: true, isTileOccupied: false), Is.False);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: true, isSkyBorne: false, isTileOccupied: false), Is.True);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: true, isSkyBorne: false, isTileOccupied: true), Is.False);
            Assert.That(AlienWonderOccupancyPolicy.ShouldRenderWonder(isVisibleByFog: true, isSkyBorne: true, isTileOccupied: true), Is.True);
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
