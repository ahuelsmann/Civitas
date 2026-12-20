using Civitas.Application.Presentation;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class AlienPlanetVisualProfileTests
{
    [Test]
    public void EveryCatalogPlanetArchetypeResolvesToValidVisualProfile()
    {
        var exoticSkyColors = new HashSet<RgbColor>();

        foreach (PlanetArchetypeDefinition arch in GameContentCatalog.Default.PlanetArchetypes)
        {
            AlienPlanetVisualProfile profile = AlienPlanetVisualProfileCatalog.Resolve(
                arch.Id,
                arch.PlanetType,
                arch.BodyKind);

            Assert.That(profile, Is.Not.Null);
            Assert.That(profile.ArchetypeKey, Is.Not.Empty);
            Assert.That(profile.Atmosphere.SunDayEnergy, Is.GreaterThan(0.5f));
            Assert.That(profile.Atmosphere.DayAmbientEnergy, Is.GreaterThan(0.1f));

            if (profile.Particles.Kind != AlienParticleKind.None)
            {
                Assert.That(profile.Particles.ParticleCount, Is.GreaterThan(0));
                Assert.That(profile.Particles.MaxSpeed, Is.GreaterThanOrEqualTo(profile.Particles.MinSpeed));
                Assert.That(profile.Particles.MaxScale, Is.GreaterThanOrEqualTo(profile.Particles.MinScale));
                Assert.That(profile.Particles.LifetimeSeconds, Is.GreaterThan(0.0f));
            }

            if (profile.Atmosphere.IsExoticAtmosphere)
            {
                exoticSkyColors.Add(profile.Atmosphere.SkyDayColor);
            }
        }

        Assert.That(exoticSkyColors.Count, Is.GreaterThanOrEqualTo(6));
    }

    [Test]
    public void EarthRemainsNeutralWithoutExoticFogParticlesOrAlienWonders()
    {
        AlienPlanetVisualProfile byId = AlienPlanetVisualProfileCatalog.Resolve(
            "planet.earth_like",
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial);
        AlienPlanetVisualProfile byHomeName = AlienPlanetVisualProfileCatalog.Resolve(
            null,
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial,
            planetName: "Earth",
            isHomeSystem: true);

        foreach (AlienPlanetVisualProfile earth in new[] { byId, byHomeName })
        {
            Assert.That(earth.Atmosphere.IsExoticAtmosphere, Is.False);
            Assert.That(earth.Atmosphere.FogEnabled, Is.False);
            Assert.That(earth.Atmosphere.FogDensity, Is.EqualTo(0.0f));
            Assert.That(earth.Atmosphere.RiverGlowEnergy, Is.EqualTo(0.0f));
            Assert.That(earth.Particles.Kind, Is.EqualTo(AlienParticleKind.None));
            Assert.That(earth.Particles.ParticleCount, Is.EqualTo(0));
            Assert.That(earth.GroundWonders, Is.Empty);
            Assert.That(earth.SkyOrWaterWonders, Is.Empty);
            Assert.That(earth.MacroTerrain.EnableCanyons, Is.False);
            Assert.That(earth.MacroTerrain.EnableImpactCraters, Is.False);
        }
    }

    [Test]
    public void SixCoreAlienIdentitiesHaveDistinctAtmospheresParticlesAndWonders()
    {
        AlienPlanetVisualProfile bio = AlienPlanetVisualProfileCatalog.Resolve("planet.bio_alien_world", PlanetKind.EarthLike, PlanetBodyKind.Terrestrial);
        AlienPlanetVisualProfile crystal = AlienPlanetVisualProfileCatalog.Resolve("planet.crystal_world", PlanetKind.AridMars, PlanetBodyKind.DesertWorld);
        AlienPlanetVisualProfile lava = AlienPlanetVisualProfileCatalog.Resolve("planet.lava_world", PlanetKind.VolcanicToxic, PlanetBodyKind.Volcanic);
        AlienPlanetVisualProfile cryo = AlienPlanetVisualProfileCatalog.Resolve("planet.cryo_world", PlanetKind.IceWorld, PlanetBodyKind.IceWorld);
        AlienPlanetVisualProfile ocean = AlienPlanetVisualProfileCatalog.Resolve("planet.ocean_world", PlanetKind.EarthLike, PlanetBodyKind.Terrestrial);
        AlienPlanetVisualProfile arid = AlienPlanetVisualProfileCatalog.Resolve("planet.arid_mars", PlanetKind.AridMars, PlanetBodyKind.DesertWorld);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bio.Particles.Kind, Is.EqualTo(AlienParticleKind.BioluminescentSpores));
            Assert.That(bio.Atmosphere.RiverGlowEnergy, Is.GreaterThan(0.4f));
            Assert.That(bio.GroundWonders, Does.Contain(AlienWonderKind.BioMegaMushroomSanctuary));
            Assert.That(bio.SkyOrWaterWonders, Does.Contain(AlienWonderKind.BioSkySporeJellyfish));
            Assert.That(bio.SkyOrWaterWonders, Does.Contain(AlienWonderKind.BioSunkenAlienRing));

            Assert.That(crystal.Particles.Kind, Is.EqualTo(AlienParticleKind.CrystalPrismMotes));
            Assert.That(crystal.GroundWonders, Does.Contain(AlienWonderKind.CrystalRainbowGrove));
            Assert.That(crystal.SkyOrWaterWonders, Does.Contain(AlienWonderKind.CrystalFloatingIsland));

            Assert.That(lava.Particles.Kind, Is.EqualTo(AlienParticleKind.VolcanicAshAndEmbers));
            Assert.That(lava.Atmosphere.FogEnabled, Is.True);
            Assert.That(lava.GroundWonders, Does.Contain(AlienWonderKind.LavaObsidianCalderaArch));
            Assert.That(lava.SkyOrWaterWonders, Does.Contain(AlienWonderKind.LavaFloatingEmberMonolith));

            Assert.That(cryo.Particles.Kind, Is.EqualTo(AlienParticleKind.AuroraFrostSnow));
            Assert.That(cryo.Atmosphere.HasAuroraSkyMood, Is.True);
            Assert.That(cryo.GroundWonders, Does.Contain(AlienWonderKind.CryoAuroraIceArch));
            Assert.That(cryo.GroundWonders, Does.Contain(AlienWonderKind.CryoAuroraObelisk));

            Assert.That(ocean.Particles.Kind, Is.EqualTo(AlienParticleKind.OceanSeaMist));
            Assert.That(ocean.GroundWonders, Does.Contain(AlienWonderKind.OceanCoralTitanArch));
            Assert.That(ocean.SkyOrWaterWonders, Does.Contain(AlienWonderKind.OceanSunkenMegastructure));

            Assert.That(arid.Particles.Kind, Is.EqualTo(AlienParticleKind.DesertDustHaze));
            Assert.That(arid.GroundWonders, Does.Contain(AlienWonderKind.DesertSandstoneArch));
            Assert.That(arid.GroundWonders, Does.Contain(AlienWonderKind.DesertWhisperingMonolith));
        }
    }

    [Test]
    public void MacroGeographyProducesDeterministicWrappingReliefAndZeroForEarth()
    {
        AlienPlanetVisualProfile earth = AlienPlanetVisualProfileCatalog.Resolve("planet.earth_like", PlanetKind.EarthLike, PlanetBodyKind.Terrestrial);
        AlienMacroGeographySample earthSample = AlienMacroGeographyCalculator.Evaluate(
            12345UL,
            earth.MacroTerrain,
            lonNormalized: 0.35f,
            latNormalized: 0.10f,
            rollingNoise: 0.55f,
            ridgeNoise: 0.60f,
            hillsWeight: 0.5f,
            mountainWeight: 0.4f);
        Assert.That(earthSample.ElevationDelta, Is.EqualTo(0.0f));
        Assert.That(earthSample.BasinContrastMask, Is.EqualTo(0.0f));

        AlienPlanetVisualProfile crystal = AlienPlanetVisualProfileCatalog.Resolve("planet.crystal_world", PlanetKind.AridMars, PlanetBodyKind.DesertWorld);
        AlienMacroGeographySample s0 = AlienMacroGeographyCalculator.Evaluate(
            9103UL,
            crystal.MacroTerrain,
            lonNormalized: 0.0f,
            latNormalized: 0.05f,
            rollingNoise: 0.5f,
            ridgeNoise: 0.7f,
            hillsWeight: 0.4f,
            mountainWeight: 0.3f);
        AlienMacroGeographySample sWrap = AlienMacroGeographyCalculator.Evaluate(
            9103UL,
            crystal.MacroTerrain,
            lonNormalized: 1.0f,
            latNormalized: 0.05f,
            rollingNoise: 0.5f,
            ridgeNoise: 0.7f,
            hillsWeight: 0.4f,
            mountainWeight: 0.3f);

        Assert.That(sWrap.ElevationDelta, Is.EqualTo(s0.ElevationDelta).Within(1e-4f));

        float minElev = float.MaxValue;
        float maxElev = float.MinValue;
        for (int i = 0; i < 64; i++)
        {
            float lon = i / 64.0f;
            for (int j = -4; j <= 4; j++)
            {
                float lat = j / 5.0f;
                AlienMacroGeographySample sample = AlienMacroGeographyCalculator.Evaluate(
                    9103UL,
                    crystal.MacroTerrain,
                    lon,
                    lat,
                    0.52f,
                    0.75f,
                    0.45f,
                    0.35f);
                minElev = MathF.Min(minElev, sample.ElevationDelta);
                maxElev = MathF.Max(maxElev, sample.ElevationDelta);
            }
        }

        Assert.That(maxElev - minElev, Is.GreaterThan(0.18f));
    }

    [Test]
    public void WonderPlannerIsDeterministicRespectsSpacingAndProtectsStartAndBorders()
    {
        var dims = new HexMapDimensions(48, 32, wrapsEastWest: true);

        PlanetMap earthMap = PlanetMapGenerator.Generate(
            dims,
            PlanetKind.EarthLike,
            new WorldSeed(42UL),
            includeSampleBorder: true,
            bodyKind: PlanetBodyKind.Terrestrial,
            contentCatalog: GameContentCatalog.Default,
            planetArchetypeId: "planet.earth_like");
        Assert.That(AlienWonderPlacementPlanner.PlanWonders(earthMap, PlanetBodyKind.Terrestrial), Is.Empty);

        string[] exoticIds =
        [
            "planet.bio_alien_world",
            "planet.crystal_world",
            "planet.lava_world",
            "planet.cryo_world",
            "planet.ocean_world",
            "planet.gas_giant",
        ];

        foreach (string archetypeId in exoticIds)
        {
            PlanetArchetypeDefinition arch = GameContentCatalog.Default.PlanetArchetypes.First(p => p.Id == archetypeId);
            PlanetMap map = PlanetMapGenerator.Generate(
                dims,
                arch.PlanetType,
                new WorldSeed(777UL),
                includeSampleBorder: true,
                bodyKind: arch.BodyKind,
                contentCatalog: GameContentCatalog.Default,
                planetArchetypeId: archetypeId);

            IReadOnlyList<AlienWonderPlacement> first = AlienWonderPlacementPlanner.PlanWonders(map, arch.BodyKind);
            IReadOnlyList<AlienWonderPlacement> second = AlienWonderPlacementPlanner.PlanWonders(map, arch.BodyKind);

            Assert.That(first, Is.EqualTo(second));
            Assert.That(first.Count, Is.GreaterThan(0), $"Expected wonders on {archetypeId}.");

            for (int i = 0; i < first.Count; i++)
            {
                AlienWonderPlacement w = first[i];
                Assert.That(AlienWonderPlacementPlanner.WrappedDistance(dims, w.Coord, map.StartingSettlerCoord), Is.GreaterThan(2), $"Wonder too close to start on {archetypeId}.");
                Assert.That(map.GetResourceDeposit(w.Coord), Is.Null, $"Wonder placed on deposit on {archetypeId}.");
                Assert.That(map.Borders.TryGetTile(w.Coord, out TileBorderState border) && border.IsBorderTile, Is.False);

                if (w.IsSkyBorne)
                {
                    Assert.That(w.AltitudeOffset, Is.GreaterThan(1.5f));
                }

                if (w.IsWaterBorne)
                {
                    Assert.That(map.GetTerrain(w.Coord).IsWaterTerrain(), Is.True);
                }
                else if (!w.IsSkyBorne)
                {
                    TerrainKind t = map.GetTerrain(w.Coord);
                    Assert.That(t.IsWaterTerrain(), Is.False);
                    Assert.That(t, Is.Not.EqualTo(TerrainKind.Volcano));
                }

                for (int j = i + 1; j < first.Count; j++)
                {
                    Assert.That(AlienWonderPlacementPlanner.WrappedDistance(dims, w.Coord, first[j].Coord), Is.GreaterThanOrEqualTo(3), $"Wonders too close on {archetypeId}.");
                }
            }
        }
    }

    [Test]
    public void WonderPlannerRespectsLiveTerrainSnapshotAfterTerraforming()
    {
        var dims = new HexMapDimensions(48, 32, wrapsEastWest: true);
        PlanetArchetypeDefinition bioArch = GameContentCatalog.Default.PlanetArchetypes.First(p => p.Id == "planet.bio_alien_world");
        PlanetMap map = PlanetMapGenerator.Generate(
            dims,
            bioArch.PlanetType,
            new WorldSeed(777UL),
            includeSampleBorder: true,
            bodyKind: bioArch.BodyKind,
            contentCatalog: GameContentCatalog.Default,
            planetArchetypeId: bioArch.Id);

        IReadOnlyList<AlienWonderPlacement> baseline = AlienWonderPlacementPlanner.PlanWonders(map, bioArch.BodyKind);
        AlienWonderPlacement sanctuary = baseline.First(w => w.Kind == AlienWonderKind.BioMegaMushroomSanctuary);

        var terraformedSnapshot = new TerrainKind[dims.TotalTiles];
        for (int r = 0; r < dims.Height; r++)
        {
            for (int c = 0; c < dims.Width; c++)
            {
                terraformedSnapshot[(r * dims.Width) + c] = map.GetTerrain(c, r);
            }
        }

        (int sCol, int sRow) = sanctuary.Coord.ToOffset();
        terraformedSnapshot[(sRow * dims.Width) + sCol] = TerrainKind.Grassland;

        IReadOnlyList<AlienWonderPlacement> afterDrain = AlienWonderPlacementPlanner.PlanWonders(
            map,
            bioArch.BodyKind,
            terrainSnapshot: terraformedSnapshot);

        Assert.That(
            afterDrain.Any(w => w.Kind == AlienWonderKind.BioMegaMushroomSanctuary && w.Coord == sanctuary.Coord),
            Is.False);
    }

    [Test]
    public void RgbColorHexParsingAndLerpHandleValidAndInvalidInputs()
    {
        RgbColor a = RgbColor.FromHex("#00FF80");
        RgbColor b = RgbColor.FromHex("FF0000");
        RgbColor mid = a.Lerp(b, 0.5f);

        Assert.That(a.R, Is.EqualTo(0.0f).Within(1e-4f));
        Assert.That(a.G, Is.EqualTo(1.0f).Within(1e-4f));
        Assert.That(mid.R, Is.EqualTo(0.5f).Within(1e-3f));
        Assert.That(mid.G, Is.EqualTo(0.5f).Within(1e-3f));
        Assert.That(a.Lerp(b, 2.0f), Is.EqualTo(b));
        Assert.That(a.Lerp(b, -1.0f), Is.EqualTo(a));
        Assert.Throws<FormatException>(() => RgbColor.FromHex("#123"));
    }
}
