using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Universe;

[TestFixture]
internal sealed class TerrainVariantTests
{
    [Test]
    public void TerrainVariantRecordStructIsOpenEndedAndValidated()
    {
        TerrainVariant defaultVariant = default;
        TerrainVariant custom12 = new(12);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(defaultVariant, Is.EqualTo(TerrainVariant.Standard));
            Assert.That(TerrainVariant.Standard.Index, Is.Zero);
            Assert.That(TerrainVariant.AlternateA.Index, Is.EqualTo(1));
            Assert.That(TerrainVariant.AlternateB.Index, Is.EqualTo(2));
            Assert.That(TerrainVariant.AlternateC.Index, Is.EqualTo(3));
            Assert.That(custom12.Index, Is.EqualTo(12));
            Assert.That(custom12.ToString(), Is.EqualTo("Variant#12"));
            Assert.That(TerrainVariant.DefaultEarthVariants, Has.Count.EqualTo(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new TerrainVariant(-1));
        }
    }

    [Test]
    public void PlanetMapAssignsDeterministicWellDistributedTerrainVariantsAcrossAllTiles()
    {
        var dimensions = new HexMapDimensions(40, 28, wrapsEastWest: true);
        WorldSeed seedA = WorldSeed.Default;
        WorldSeed seedB = new(0xCAFE_BABE_1234_5678UL);

        PlanetMap mapA1 = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedA);
        PlanetMap mapA2 = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedA);
        PlanetMap mapB = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedB);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mapA1.TerrainVariants.Length, Is.EqualTo(dimensions.TotalTiles));
            Assert.That(mapA1.ToTerrainVariantArray(), Is.EqualTo(mapA2.ToTerrainVariantArray()));
            Assert.That(mapA1.ToTerrainVariantArray(), Is.Not.EqualTo(mapB.ToTerrainVariantArray()));

            // Defensive copy does not mutate internal variants.
            TerrainVariant[] copy = mapA1.ToTerrainVariantArray();
            TerrainVariant original = mapA1.GetTerrainVariant(0, 0);
            copy[0] = original == TerrainVariant.Standard ? TerrainVariant.AlternateA : TerrainVariant.Standard;
            Assert.That(mapA1.GetTerrainVariant(0, 0), Is.EqualTo(original));

            // Wrapped axial lookup matches canonical offset lookup and direct ComputeTerrainVariant.
            HexCoord sampleCoord = HexCoord.FromOffset(5, 7);
            HexCoord wrappedEast = HexCoord.FromOffset(5 + dimensions.Width, 7);
            Assert.That(mapA1.GetTerrainVariant(wrappedEast), Is.EqualTo(mapA1.GetTerrainVariant(5, 7)));
            Assert.That(mapA1.GetTerrainVariant(sampleCoord), Is.EqualTo(PlanetMapGenerator.ComputeTerrainVariant(seedA, sampleCoord)));

            // All 4 Earth variants appear at healthy proportions (expected ~25% each across 1120 tiles).
            var counts = new int[4];
            for (int i = 0; i < mapA1.TerrainVariants.Length; i++)
            {
                TerrainVariant v = mapA1.TerrainVariants[i];
                Assert.That(v.Index, Is.InRange(0, 3));
                counts[v.Index]++;
            }

            foreach (int count in counts)
            {
                Assert.That(count, Is.InRange(180, 380));
            }

            // Open-ended ComputeTerrainVariant supports arbitrary variant counts (e.g., 10 variants for future alien worlds).
            var seenTen = new HashSet<int>();
            for (int c = 0; c < 40; c++)
            {
                TerrainVariant wide = PlanetMapGenerator.ComputeTerrainVariant(seedA, HexCoord.FromOffset(c, 3), variantCount: 10);
                Assert.That(wide.Index, Is.InRange(0, 9));
                seenTen.Add(wide.Index);
            }

            Assert.That(seenTen.Count, Is.GreaterThanOrEqualTo(7));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlanetMapGenerator.ComputeTerrainVariant(seedA, sampleCoord, variantCount: 0));
        }
    }

    [Test]
    public void TerrainVariantCatalogSupportsEarthMarsMoonIceAndExtendedIndices()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (TerrainKind terrain in Enum.GetValues<TerrainKind>())
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (TerrainVariant variant in TerrainVariant.DefaultEarthVariants)
                {
                    string display = terrain.GetVariantDisplayName(variant);
                    Assert.That(display, Is.Not.Null.And.Not.Empty);
                    Assert.That(names.Add(display), Is.True, $"Duplicate variant name '{display}' for {terrain}.");
                }
            }

            Assert.That(TerrainKind.Mountain.GetVariantDisplayName(TerrainVariant.Standard), Is.EqualTo("Alpine Peak"));
            Assert.That(TerrainKind.Mountain.GetVariantDisplayName(TerrainVariant.AlternateA), Is.EqualTo("Twin Peaks"));
            Assert.That(TerrainKind.Mountain.GetVariantDisplayName(TerrainVariant.AlternateB), Is.EqualTo("Craggy Ridge"));
            Assert.That(TerrainKind.Mountain.GetVariantDisplayName(TerrainVariant.AlternateC), Is.EqualTo("High Mesa"));

            Assert.That(TerrainKind.Forest.GetVariantDisplayName(TerrainVariant.Standard), Is.EqualTo("Dense Pine"));
            Assert.That(TerrainKind.Forest.GetVariantDisplayName(TerrainVariant.AlternateA), Is.EqualTo("Birch Grove"));
            Assert.That(TerrainKind.Forest.GetVariantDisplayName(TerrainVariant.AlternateB), Is.EqualTo("Ancient Canopy"));
            Assert.That(TerrainKind.Forest.GetVariantDisplayName(TerrainVariant.AlternateC), Is.EqualTo("Woodland Clearing"));

            // Planet-specific variant counts & specialized names for Mars, Moon, and IceWorld.
            Assert.That(TerrainVariantCatalog.GetVariantCount(PlanetKind.EarthLike, TerrainKind.Desert), Is.EqualTo(4));
            Assert.That(TerrainVariantCatalog.GetVariantCount(PlanetKind.AridMars, TerrainKind.Desert), Is.EqualTo(5));
            Assert.That(TerrainVariantCatalog.GetVariantCount(PlanetKind.IceWorld, TerrainKind.Glacier), Is.EqualTo(5));
            Assert.That(TerrainVariantCatalog.GetVariantCount(PlanetKind.VolcanicToxic, TerrainKind.Volcano), Is.EqualTo(4));
            Assert.That(TerrainVariantCatalog.GetVariantCount(PlanetBodyKind.Moon, TerrainKind.Desert), Is.EqualTo(5));
            Assert.That(TerrainVariantCatalog.GetVariantCount(PlanetBodyKind.Moon, TerrainKind.Hills), Is.EqualTo(5));

            Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Desert, new TerrainVariant(0), PlanetBodyKind.DesertWorld), Is.EqualTo("Rust Regolith"));
            Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Desert, new TerrainVariant(4), PlanetBodyKind.DesertWorld), Is.EqualTo("Valles Rift"));
            Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Desert, new TerrainVariant(2), PlanetBodyKind.Moon), Is.EqualTo("Basalt Mare"));
            Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.DesertDunes, new TerrainVariant(4), PlanetBodyKind.Moon), Is.EqualTo("Regolith Drift"));
            Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Hills, new TerrainVariant(4), PlanetBodyKind.Moon), Is.EqualTo("Crater Rim"));
            Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Glacier, new TerrainVariant(4), PlanetBodyKind.IceWorld), Is.EqualTo("Cryo-Geyser Ridge"));

            // ResolveEffectiveVariant normalizes post-terraform variants cleanly.
            Assert.That(TerrainVariantCatalog.ResolveEffectiveVariant(PlanetBodyKind.DesertWorld, TerrainKind.Plains, new TerrainVariant(4)), Is.EqualTo(new TerrainVariant(0)));
            Assert.That(TerrainVariantCatalog.ResolveEffectiveVariant(PlanetBodyKind.DesertWorld, TerrainKind.Desert, new TerrainVariant(4)), Is.EqualTo(new TerrainVariant(4)));

            // Extended open-ended variant indices resolve gracefully.
            Assert.That(
                TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Mountain, new TerrainVariant(7)),
                Is.EqualTo("Mountains Variant #8"));

            // Moon-generated maps support Moon-specific 5-variant Hills & DesertDunes.
            Planet moonBody = new(1, "Luna", WorldSeed.Default, new HexCoord(1, 0), PlanetBodyKind.Moon, PlanetKind.AridMars, new HexMapDimensions(40, 28, wrapsEastWest: true));
            Assert.That(moonBody.Map.Fields.Any(static f => f.Terrain == TerrainKind.Hills && f.Variant.Index == 4), Is.True);

            // AridMars map uses extended variant indices (0..4) on Desert/Mountain tiles.
            PlanetMap marsMap = PlanetMapGenerator.Generate(new HexMapDimensions(40, 28, wrapsEastWest: true), PlanetKind.AridMars, WorldSeed.Default);
            bool sawExtendedMarsVariant = false;
            for (int i = 0; i < marsMap.TerrainVariants.Length; i++)
            {
                if (marsMap.TerrainVariants[i].Index == 4)
                {
                    sawExtendedMarsVariant = true;
                    break;
                }
            }

            Assert.That(sawExtendedMarsVariant, Is.True);

            Assert.Throws<ArgumentOutOfRangeException>(() => ((TerrainKind)999).GetVariantDisplayName(TerrainVariant.Standard));
            Assert.Throws<ArgumentOutOfRangeException>(() => TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Mountain, TerrainVariant.Standard, (PlanetBodyKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => TerrainVariantCatalog.GetVariantCount((PlanetBodyKind)99, TerrainKind.Desert));
            Assert.Throws<ArgumentOutOfRangeException>(() => TerrainVariantCatalog.GetVariantCount(PlanetBodyKind.Terrestrial, (TerrainKind)999));
            Assert.Throws<ArgumentOutOfRangeException>(() => TerrainVariantCatalog.GetVariantCount((PlanetKind)99, TerrainKind.Desert));
        }
    }
}
