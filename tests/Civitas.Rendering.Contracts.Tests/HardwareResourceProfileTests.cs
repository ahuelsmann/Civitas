using Civitas.Rendering.Contracts.Space;
using NUnit.Framework;

namespace Civitas.Rendering.Contracts.Tests;

[TestFixture]
internal sealed class HardwareResourceProfileTests
{
    [Test]
    public void TierScalingIsStrictlyMonotonicFromCompactToEpic()
    {
        HardwareResourceProfile compact = HardwareResourceProfile.ForTier(HardwareTier.Compact);
        HardwareResourceProfile standard = HardwareResourceProfile.ForTier(HardwareTier.Standard);
        HardwareResourceProfile grand = HardwareResourceProfile.ForTier(HardwareTier.Grand);
        HardwareResourceProfile epic = HardwareResourceProfile.ForTier(HardwareTier.Epic);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(compact.TargetStarSystemCount, Is.EqualTo(24));
            Assert.That(standard.TargetStarSystemCount, Is.EqualTo(36));
            Assert.That(grand.TargetStarSystemCount, Is.EqualTo(54));
            Assert.That(epic.TargetStarSystemCount, Is.EqualTo(72));

            Assert.That(compact.TargetStarSystemCount, Is.LessThan(standard.TargetStarSystemCount));
            Assert.That(standard.TargetStarSystemCount, Is.LessThan(grand.TargetStarSystemCount));
            Assert.That(grand.TargetStarSystemCount, Is.LessThan(epic.TargetStarSystemCount));

            Assert.That(compact.PreGeneratedSurfaceBlueprintCount, Is.LessThan(standard.PreGeneratedSurfaceBlueprintCount));
            Assert.That(standard.PreGeneratedSurfaceBlueprintCount, Is.LessThan(grand.PreGeneratedSurfaceBlueprintCount));
            Assert.That(grand.PreGeneratedSurfaceBlueprintCount, Is.LessThan(epic.PreGeneratedSurfaceBlueprintCount));

            Assert.That(compact.MaxExoplanetMapSize, Is.EqualTo(12));
            Assert.That(standard.MaxExoplanetMapSize, Is.EqualTo(12));
            Assert.That(grand.MaxExoplanetMapSize, Is.EqualTo(24));
            Assert.That(epic.MaxExoplanetMapSize, Is.EqualTo(24));
        }
    }

    [Test]
    public void WorldMapSizesVaryAcrossMoonsDwarfMediumAndSuperEarthWorldsWithHardwareCap()
    {
        using (Assert.EnterMultipleScope())
        {
            // Playable moons and small worlds NEVER use 5x5 — minimum playable world size is 12x12 (144 hexes)!
            Assert.That(HardwareResourceProfile.ResolveWorldMapSize(0.24f, true, HardwareTier.Epic), Is.EqualTo(12));
            Assert.That(HardwareResourceProfile.ResolveWorldMapSize(0.50f, false, HardwareTier.Grand), Is.EqualTo(12));
            Assert.That(HardwareResourceProfile.ResolveWorldMapSize(0.72f, false, HardwareTier.Grand), Is.EqualTo(24));
            Assert.That(HardwareResourceProfile.ResolveWorldMapSize(0.96f, false, HardwareTier.Grand), Is.EqualTo(24));
            Assert.That(HardwareResourceProfile.ResolveWorldMapSize(0.96f, false, HardwareTier.Compact), Is.EqualTo(12));
        }
    }

    [Test]
    public void ClassifyDistinguishesIntegratedAndDiscreteHardwareProfiles()
    {
        HardwareResourceProfile compact = HardwareResourceProfile.Classify(4, 8, "Intel(R) UHD Graphics 620");
        HardwareResourceProfile standard = HardwareResourceProfile.Classify(8, 8, "Intel(R) Iris(R) Xe Graphics");
        HardwareResourceProfile grand = HardwareResourceProfile.Classify(12, 16, "NVIDIA GeForce RTX 3060");
        HardwareResourceProfile epic = HardwareResourceProfile.Classify(16, 32, "NVIDIA GeForce RTX 4080");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(compact.Tier, Is.EqualTo(HardwareTier.Compact));
            Assert.That(compact.IsDiscreteGpu, Is.False);

            Assert.That(standard.Tier, Is.EqualTo(HardwareTier.Standard));
            Assert.That(standard.IsDiscreteGpu, Is.False);

            Assert.That(grand.Tier, Is.EqualTo(HardwareTier.Grand));
            Assert.That(grand.IsDiscreteGpu, Is.True);

            Assert.That(epic.Tier, Is.EqualTo(HardwareTier.Epic));
            Assert.That(epic.IsDiscreteGpu, Is.True);
        }
    }

    [TestCase(HardwareTier.Compact, 24)]
    [TestCase(HardwareTier.Standard, 36)]
    [TestCase(HardwareTier.Grand, 54)]
    [TestCase(HardwareTier.Epic, 72)]
    public void ScaledGalaxyMatchesTierCountAndIsDeterministicWithLandableSystems(HardwareTier tier, int expectedSystems)
    {
        GalaxyMapBlueprint first = GalaxyBlueprintGenerator.CreateScaledCivitasGalaxy(tier);
        GalaxyMapBlueprint second = GalaxyBlueprintGenerator.CreateScaledCivitasGalaxy(tier);

        int starCount = first.Systems.Count(s => s.SpectralKind != StarSpectralKind.Wormhole);
        int wormholeCount = first.Systems.Count(s => s.SpectralKind == StarSpectralKind.Wormhole);
        var ids = first.Systems.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(starCount, Is.EqualTo(expectedSystems));
            Assert.That(wormholeCount, Is.EqualTo(3));
            Assert.That(ids, Has.Count.EqualTo(first.Systems.Count));
            Assert.That(ids.Contains("sol"), Is.True);
            Assert.That(ids.Contains("kepler"), Is.True);
            Assert.That(first.StarLanes, Is.Not.Empty);

            // Deterministic generation across calls
            Assert.That(second.Systems, Has.Count.EqualTo(first.Systems.Count));
            Assert.That(second.StarLanes, Has.Count.EqualTo(first.StarLanes.Count));
            for (int i = 0; i < first.Systems.Count; i++)
            {
                Assert.That(second.Systems[i].Id, Is.EqualTo(first.Systems[i].Id));
                Assert.That(second.Systems[i].GalaxyX, Is.EqualTo(first.Systems[i].GalaxyX));
                Assert.That(second.Systems[i].GalaxyZ, Is.EqualTo(first.Systems[i].GalaxyZ));
            }

            // Every non-wormhole system has at least one landable planet
            foreach (StarSystemBlueprint sys in first.Systems.Where(s => s.SpectralKind != StarSpectralKind.Wormhole))
            {
                Assert.That(
                    sys.Planets.Any(p => p.CanLand && !string.IsNullOrWhiteSpace(p.SurfaceBlueprintId)),
                    Is.True,
                    $"System '{sys.Id}' should contain at least one landable planet.");
            }
        }
    }
}
