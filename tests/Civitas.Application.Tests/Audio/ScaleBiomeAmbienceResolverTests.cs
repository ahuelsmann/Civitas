using Civitas.Application.Audio;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Audio;

[TestFixture]
internal sealed class ScaleBiomeAmbienceResolverTests
{
    [Test]
    public void GalaxyAndStarSystemScalesResolveCosmicPadsWithZoomCrossfades()
    {
        AmbienceProfile galaxyDeep = ScaleBiomeAmbienceResolver.Resolve(MapScale.Galaxy, zoomNormalized: 0.9f);
        AmbienceProfile galaxyClose = ScaleBiomeAmbienceResolver.Resolve(MapScale.Galaxy, zoomNormalized: 0.1f);
        AmbienceProfile systemMid = ScaleBiomeAmbienceResolver.Resolve(MapScale.StarSystem, zoomNormalized: 0.5f);
        AmbienceProfile systemCloseNoBody = ScaleBiomeAmbienceResolver.Resolve(MapScale.StarSystem, zoomNormalized: 0.05f);
        AmbienceProfile systemHigh = ScaleBiomeAmbienceResolver.Resolve(MapScale.StarSystem, zoomNormalized: 0.95f);
        AmbienceProfile systemCloseExotic = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.StarSystem,
            planetArchetypeId: "planet.crystal_world",
            zoomNormalized: 0.05f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(galaxyDeep.Primary, Is.EqualTo(AmbienceKind.GalaxySpace));
            Assert.That(galaxyDeep.Secondary, Is.Null);
            Assert.That(galaxyDeep.PrimaryWeight, Is.EqualTo(1.0f));

            Assert.That(galaxyClose.Primary, Is.EqualTo(AmbienceKind.GalaxySpace));
            Assert.That(galaxyClose.Secondary, Is.EqualTo(AmbienceKind.StarSystemDrone));
            Assert.That(galaxyClose.SecondaryWeight, Is.GreaterThan(0.15f));

            Assert.That(systemMid.Primary, Is.EqualTo(AmbienceKind.StarSystemDrone));
            Assert.That(systemMid.Secondary, Is.Null);

            Assert.That(systemCloseNoBody.Primary, Is.EqualTo(AmbienceKind.StarSystemDrone));
            Assert.That(systemCloseNoBody.Secondary, Is.Null);

            Assert.That(systemHigh.Primary, Is.EqualTo(AmbienceKind.StarSystemDrone));
            Assert.That(systemHigh.Secondary, Is.EqualTo(AmbienceKind.GalaxySpace));
            Assert.That(systemHigh.SecondaryWeight, Is.GreaterThan(0.3f));

            Assert.That(systemCloseExotic.Primary, Is.EqualTo(AmbienceKind.StarSystemDrone));
            Assert.That(systemCloseExotic.Secondary, Is.EqualTo(AmbienceKind.PlanetCrystal));
            Assert.That(systemCloseExotic.SecondaryWeight, Is.GreaterThan(0.15f));
        }
    }

    [TestCase(TerrainKind.Ocean, AmbienceKind.PlanetOcean)]
    [TestCase(TerrainKind.Coast, AmbienceKind.PlanetOcean)]
    [TestCase(TerrainKind.CoralReef, AmbienceKind.PlanetOcean)]
    [TestCase(TerrainKind.Forest, AmbienceKind.PlanetForest)]
    [TestCase(TerrainKind.Jungle, AmbienceKind.PlanetForest)]
    [TestCase(TerrainKind.Grassland, AmbienceKind.PlanetForest)]
    [TestCase(TerrainKind.Plains, AmbienceKind.PlanetForest)]
    [TestCase(TerrainKind.Marsh, AmbienceKind.PlanetForest)]
    [TestCase(TerrainKind.Oasis, AmbienceKind.PlanetForest)]
    [TestCase(TerrainKind.Desert, AmbienceKind.PlanetDesert)]
    [TestCase(TerrainKind.DesertDunes, AmbienceKind.PlanetDesert)]
    [TestCase(TerrainKind.Mountain, AmbienceKind.PlanetArctic)]
    [TestCase(TerrainKind.Tundra, AmbienceKind.PlanetArctic)]
    [TestCase(TerrainKind.Snow, AmbienceKind.PlanetArctic)]
    [TestCase(TerrainKind.Glacier, AmbienceKind.PlanetArctic)]
    [TestCase(TerrainKind.Hills, AmbienceKind.PlanetForest)]
    [TestCase(TerrainKind.Volcano, AmbienceKind.PlanetLava)]
    public void EarthLikePlanetResolvesEveryTerrainKindCleanly(TerrainKind terrain, AmbienceKind expectedPrimary)
    {
        AmbienceProfile profile = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: terrain,
            planetArchetypeId: "planet.earth_like",
            planetKind: PlanetKind.EarthLike,
            bodyKind: PlanetBodyKind.Terrestrial,
            zoomNormalized: 0.25f);

        Assert.That(profile.Primary, Is.EqualTo(expectedPrimary));
        Assert.That(profile.PrimaryWeight, Is.GreaterThan(0.5f));
        Assert.That(profile.TargetGain, Is.GreaterThan(0.85f));
    }

    [TestCase("planet.lava_world", TerrainKind.Desert, AmbienceKind.PlanetLava)]
    [TestCase("planet.volcanic_moon", TerrainKind.Volcano, AmbienceKind.PlanetLava)]
    [TestCase("planet.crystal_world", TerrainKind.Desert, AmbienceKind.PlanetCrystal)]
    [TestCase("planet.bio_alien_world", TerrainKind.Jungle, AmbienceKind.PlanetBioAlien)]
    [TestCase("planet.cryo_world", TerrainKind.Tundra, AmbienceKind.PlanetArctic)]
    [TestCase("planet.ice_moon", TerrainKind.Snow, AmbienceKind.PlanetArctic)]
    [TestCase("planet.ringed_ice_giant", TerrainKind.Glacier, AmbienceKind.PlanetArctic)]
    [TestCase("planet.lunar_moon", TerrainKind.Desert, AmbienceKind.PlanetMoonSilence)]
    [TestCase("planet.barren_rock", TerrainKind.Hills, AmbienceKind.PlanetMoonSilence)]
    [TestCase("planet.ocean_world", TerrainKind.Ocean, AmbienceKind.PlanetOcean)]
    [TestCase("planet.mars", TerrainKind.DesertDunes, AmbienceKind.PlanetDesert)]
    [TestCase("planet.gas_giant", TerrainKind.Plains, AmbienceKind.PlanetDesert)]
    public void ExoticAndCelestialArchetypesResolveDistinctAmbience(
        string archetypeId,
        TerrainKind terrain,
        AmbienceKind expectedPrimary)
    {
        AmbienceProfile profile = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: terrain,
            planetArchetypeId: archetypeId,
            zoomNormalized: 0.2f);

        Assert.That(profile.Primary, Is.EqualTo(expectedPrimary));
    }

    [Test]
    public void PlanetZoomOutBlendsOrbitalStarSystemDroneAndModulatesGain()
    {
        AmbienceProfile low = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: TerrainKind.Forest,
            planetArchetypeId: "planet.earth_like",
            zoomNormalized: 0.1f);
        AmbienceProfile high = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: TerrainKind.Forest,
            planetArchetypeId: "planet.earth_like",
            zoomNormalized: 0.98f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(low.Primary, Is.EqualTo(AmbienceKind.PlanetForest));
            Assert.That(low.Secondary, Is.Null);
            Assert.That(low.TargetGain, Is.GreaterThan(high.TargetGain));

            Assert.That(high.Primary, Is.EqualTo(AmbienceKind.PlanetForest));
            Assert.That(high.Secondary, Is.EqualTo(AmbienceKind.StarSystemDrone));
            Assert.That(high.SecondaryWeight, Is.GreaterThan(0.35f));
        }
    }

    [Test]
    public void CityScaleResolvesSettlementAmbienceAndBlendsOutsideBiomeWhenZoomedOut()
    {
        AmbienceProfile close = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.City,
            focusedTerrain: TerrainKind.Ocean,
            zoomNormalized: 0.2f);
        AmbienceProfile wide = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.City,
            focusedTerrain: TerrainKind.Ocean,
            zoomNormalized: 0.95f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(close.Primary, Is.EqualTo(AmbienceKind.CitySettlement));
            Assert.That(close.Secondary, Is.Null);

            Assert.That(wide.Primary, Is.EqualTo(AmbienceKind.CitySettlement));
            Assert.That(wide.Secondary, Is.EqualTo(AmbienceKind.PlanetOcean));
            Assert.That(wide.SecondaryWeight, Is.GreaterThan(0.25f));
        }
    }

    [Test]
    public void FallbackByBodyKindAndPlanetKindWorksWithoutArchetypeIdAndSanitizesZoom()
    {
        AmbienceProfile moon = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: TerrainKind.Desert,
            planetArchetypeId: null,
            planetKind: PlanetKind.AridMars,
            bodyKind: PlanetBodyKind.Moon,
            zoomNormalized: float.NaN);

        AmbienceProfile volcanic = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: TerrainKind.Hills,
            planetArchetypeId: null,
            planetKind: PlanetKind.VolcanicToxic,
            bodyKind: PlanetBodyKind.Volcanic,
            zoomNormalized: -4.0f);

        AmbienceProfile iceMoon = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: TerrainKind.Snow,
            planetArchetypeId: null,
            planetKind: PlanetKind.IceWorld,
            bodyKind: PlanetBodyKind.Moon,
            zoomNormalized: 0.3f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(moon.Primary, Is.EqualTo(AmbienceKind.PlanetMoonSilence));
            Assert.That(volcanic.Primary, Is.EqualTo(AmbienceKind.PlanetLava));
            Assert.That(iceMoon.Primary, Is.EqualTo(AmbienceKind.PlanetArctic));
            Assert.That(moon.TargetGain, Is.InRange(0.0f, 1.0f));
        }
    }

    [Test]
    public void PlanetZoomTransitionAtOrbitThresholdIsContinuousForDualLayerBiomes()
    {
        AmbienceProfile beforeFade = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: TerrainKind.Plains,
            planetArchetypeId: "planet.gas_giant",
            zoomNormalized: 0.45f);
        AmbienceProfile justBelowThreshold = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: TerrainKind.Plains,
            planetArchetypeId: "planet.gas_giant",
            zoomNormalized: 0.65f);
        AmbienceProfile justAboveThreshold = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            focusedTerrain: TerrainKind.Plains,
            planetArchetypeId: "planet.gas_giant",
            zoomNormalized: 0.66f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(beforeFade.Secondary, Is.EqualTo(AmbienceKind.PlanetArctic));
            Assert.That(beforeFade.SecondaryWeight, Is.EqualTo(0.40f).Within(0.001f));

            Assert.That(justBelowThreshold.Primary, Is.EqualTo(AmbienceKind.PlanetDesert));
            Assert.That(justBelowThreshold.PrimaryWeight, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(justBelowThreshold.Secondary, Is.Null);

            Assert.That(justAboveThreshold.Primary, Is.EqualTo(AmbienceKind.PlanetDesert));
            Assert.That(justAboveThreshold.PrimaryWeight, Is.GreaterThan(0.98f));
            Assert.That(justAboveThreshold.TargetGain, Is.EqualTo(justBelowThreshold.TargetGain).Within(0.01f));
        }
    }

    [Test]
    public void ResolverIsDeterministicAcrossRepeatedCalls()
    {
        AmbienceProfile first = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            TerrainKind.CoralReef,
            "planet.bio_alien_world",
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial,
            0.42f);
        AmbienceProfile second = ScaleBiomeAmbienceResolver.Resolve(
            MapScale.Planet,
            TerrainKind.CoralReef,
            "planet.bio_alien_world",
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial,
            0.42f);

        Assert.That(second, Is.EqualTo(first));
    }
}
