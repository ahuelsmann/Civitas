using Civitas.Rendering.Contracts.Space;
using Civitas.Rendering.Contracts.Styles;
using NUnit.Framework;

namespace Civitas.Rendering.Contracts.Tests;

[TestFixture]
internal sealed class GalaxyBlueprintTests
{
    private static readonly string[] ExpectedSolMoons =
        ["Mond", "Phobos", "Io", "Europa", "Ganymed", "Titan", "Titania", "Triton"];

    [Test]
    public void CanonicalGalaxyHas30StarSystemsAnd3WormholesWithSolAndKepler()
    {
        GalaxyMapBlueprint galaxy = GalaxyBlueprintGenerator.CreateCanonicalCivitasGalaxy();

        int starSystemCount = galaxy.Systems.Count(s => s.SpectralKind != StarSpectralKind.Wormhole);
        int wormholeCount = galaxy.Systems.Count(s => s.SpectralKind == StarSpectralKind.Wormhole);
        StarSystemBlueprint? sol = galaxy.Systems.SingleOrDefault(s => s.Id == "sol");
        StarSystemBlueprint? kepler = galaxy.Systems.SingleOrDefault(s => s.Id == "kepler");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(starSystemCount, Is.EqualTo(30));
            Assert.That(wormholeCount, Is.EqualTo(3));
            Assert.That(galaxy.DefaultSystemId, Is.EqualTo("sol"));
            Assert.That(galaxy.StarLanes, Is.Not.Empty);

            Assert.That(sol, Is.Not.Null);
            Assert.That(sol!.Planets, Has.Count.EqualTo(8));
            Assert.That(sol.Planets.Any(p => p.Name == "Erde" && p.CanLand && p.SurfaceBlueprintId == "earth"), Is.True);
            Assert.That(sol.Planets.Any(p => p.Name == "Mars" && p.CanLand && p.SurfaceBlueprintId == "mars"), Is.True);
            Assert.That(sol.Planets.Any(p => p.Name == "Saturn" && p.HasRings), Is.True);
            Assert.That(sol.Planets.Any(p => p.Name == "Uranus" && p.HasRings), Is.True);

            HashSet<string> solMoonNames = [.. sol.Planets
                .Where(p => p.Moons is not null)
                .SelectMany(p => p.Moons!)
                .Select(m => m.Name)];
            Assert.That(solMoonNames, Is.SupersetOf(ExpectedSolMoons));

            Assert.That(kepler, Is.Not.Null);
            Assert.That(kepler!.Planets.Any(p => p.Name == "Kepler-442b" && p.Kind == PlanetKind.ExoplanetLush && p.CanLand && p.SurfaceBlueprintId == "kepler"), Is.True);
            Assert.That(kepler.Planets.Any(p => p.Kind == PlanetKind.GasGiantRinged && p.HasRings), Is.True);
        }
    }

    [Test]
    public void CanonicalGalaxySystemsHaveUniqueIdsAndValidStarLaneReferences()
    {
        GalaxyMapBlueprint galaxy = GalaxyBlueprintGenerator.CreateCanonicalCivitasGalaxy();
        var ids = galaxy.Systems.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ids, Has.Count.EqualTo(galaxy.Systems.Count));
            foreach (StarLaneBlueprint lane in galaxy.StarLanes)
            {
                Assert.That(ids.Contains(lane.FromSystemId), Is.True, $"Unknown lane source '{lane.FromSystemId}'.");
                Assert.That(ids.Contains(lane.ToSystemId), Is.True, $"Unknown lane target '{lane.ToSystemId}'.");
                Assert.That(lane.FromSystemId, Is.Not.EqualTo(lane.ToSystemId));
            }
        }
    }

    [Test]
    public void GalaxySerializerRoundTripsLosslesslyWithCamelCase()
    {
        GalaxyMapBlueprint original = GalaxyBlueprintGenerator.CreateCanonicalCivitasGalaxy();
        string json = GalaxyBlueprintSerializer.ToJson(original);
        GalaxyMapBlueprint restored = GalaxyBlueprintSerializer.FromJson(json);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(json, Does.Contain("\"spectralKind\""));
            Assert.That(json, Does.Contain("\"starLanes\""));
            Assert.That(json, Does.Contain("\"terrestrialEarth\""));
            Assert.That(json, Does.Contain("\"exoplanetLush\""));
            Assert.That(restored.Name, Is.EqualTo(original.Name));
            Assert.That(restored.Seed, Is.EqualTo(original.Seed));
            Assert.That(restored.Systems, Has.Count.EqualTo(original.Systems.Count));
            Assert.That(restored.StarLanes, Has.Count.EqualTo(original.StarLanes.Count));
        }
    }

    [Test]
    public void ExoplanetWegCProfileIsRegisteredAndDistinctFromEarthProfile()
    {
        IGraphicStyleProfile? resolved = GraphicStyleProfiles.FindById("exoplanet-wegc");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(resolved, Is.SameAs(ExoplanetWegCProfile.Instance));
            Assert.That(ExoplanetWegCProfile.Instance.Id, Is.Not.EqualTo(TinyGladeStylizedProfile.Instance.Id));
            Assert.That(ExoplanetWegCProfile.Instance.Water.DeepColor, Is.Not.EqualTo(TinyGladeStylizedProfile.Instance.Water.DeepColor));
        }
    }

    [Test]
    public void MarsWegCProfileIsRegisteredAndDistinctFromEarthProfile()
    {
        IGraphicStyleProfile? resolved = GraphicStyleProfiles.FindById("mars-wegc");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(resolved, Is.SameAs(MarsWegCProfile.Instance));
            Assert.That(MarsWegCProfile.Instance.Id, Is.Not.EqualTo(TinyGladeStylizedProfile.Instance.Id));
            Assert.That(MarsWegCProfile.Instance.Water.EnableCaustics, Is.False);
            Assert.That(MarsWegCProfile.Instance.Water.WaveAmplitude, Is.EqualTo(0.0f));
        }
    }

    [Test]
    public void Cosmos125HasVariedStarsBinarySystemsSpaceResourcesAndLandableMoon()
    {
        GalaxyMapBlueprint galaxy = GalaxyBlueprintGenerator.CreateCanonicalCivitasGalaxy();
        StarSystemBlueprint sol = galaxy.Systems.Single(s => s.Id == "sol");
        StarSystemBlueprint kepler = galaxy.Systems.Single(s => s.Id == "kepler");
        StarSystemBlueprint antares = galaxy.Systems.Single(s => s.Id == "antares");
        StarSystemBlueprint centauri = galaxy.Systems.Single(s => s.Id == "centauri");
        PlanetBodyBlueprint earth = sol.Planets.Single(p => p.Id == "sol-earth");
        MoonBlueprint moon = earth.Moons!.Single(m => m.Id == "sol-moon");

        using (Assert.EnterMultipleScope())
        {
            // Varied star colors, sizes & binary star systems
            Assert.That(antares.SpectralKind, Is.EqualTo(StarSpectralKind.RedSupergiant));
            Assert.That(antares.StarRadius, Is.GreaterThanOrEqualTo(1.9f));
            Assert.That(centauri.SpectralKind, Is.EqualTo(StarSpectralKind.BinaryCyanViolet));
            Assert.That(centauri.IsBinary, Is.True);
            Assert.That(galaxy.Systems.Select(s => s.SpectralKind).Distinct().Count(), Is.GreaterThanOrEqualTo(6));

            // Asteroid belt & calm single comet ("Weniger ist mehr")
            Assert.That(sol.AsteroidBeltInnerRadius, Is.GreaterThan(17.2f));
            Assert.That(sol.AsteroidBeltOuterRadius, Is.LessThan(23.2f));
            Assert.That(sol.CometCount, Is.EqualTo(1));

            // GalCiv IV 3D Space Resources in Sol & Kepler (1-2 tasteful resources per system)
            Assert.That(sol.SpaceResources, Is.Not.Null);
            Assert.That(sol.SpaceResources!, Has.Count.InRange(1, 2));
            Assert.That(sol.SpaceResources!.Any(r => r.Kind == SpaceResourceKind.DurantiumAsteroids), Is.True);
            Assert.That(sol.SpaceResources!.Any(r => r.Kind == SpaceResourceKind.AntimatterCloud), Is.True);
            Assert.That(kepler.SpaceResources, Is.Not.Null);
            Assert.That(kepler.SpaceResources!, Has.Count.InRange(1, 2));
            Assert.That(kepler.SpaceResources!.Any(r => r.Kind == SpaceResourceKind.PromethionNebula), Is.True);

            // Landable Earth Moon
            Assert.That(moon.Name, Is.EqualTo("Mond"));
            Assert.That(moon.CanLand, Is.True);
            Assert.That(moon.SurfaceBlueprintId, Is.EqualTo("moon"));

            // MoonWegCProfile registered
            Assert.That(GraphicStyleProfiles.FindById("moon-wegc"), Is.SameAs(MoonWegCProfile.Instance));
            Assert.That(MoonWegCProfile.Instance.Water.EnableCaustics, Is.False);
            Assert.That(MoonWegCProfile.Instance.Atmosphere.FogDensity, Is.EqualTo(0.0f));
        }
    }
}
