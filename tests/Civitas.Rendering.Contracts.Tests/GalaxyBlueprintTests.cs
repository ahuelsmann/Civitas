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
}
