using Civitas.Application.Presentation;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class BiomePbrTextureSynthesizerTests
{
    [Test]
    public void GenerateAllLayersProducesAllTwelveDistinctBiomesDeterministically()
    {
        IReadOnlyList<BiomePbrTextureData> first = BiomePbrTextureSynthesizer.GenerateAllLayers(size: 64);
        IReadOnlyList<BiomePbrTextureData> second = BiomePbrTextureSynthesizer.GenerateAllLayers(size: 64);

        Assert.That(first, Has.Count.EqualTo(BiomePbrTextureSynthesizer.LayerCount));
        Assert.That(second, Has.Count.EqualTo(BiomePbrTextureSynthesizer.LayerCount));

        using (Assert.EnterMultipleScope())
        {
            for (int i = 0; i < BiomePbrTextureSynthesizer.LayerCount; i++)
            {
                BiomePbrTextureData a = first[i];
                BiomePbrTextureData b = second[i];
                Assert.That(a.Layer, Is.EqualTo((BiomePbrLayer)i));
                Assert.That(a.Size, Is.EqualTo(64));
                Assert.That(a.AlbedoRgb.Length, Is.EqualTo(64 * 64 * 3));
                Assert.That(a.NormalRgb.Length, Is.EqualTo(64 * 64 * 3));
                Assert.That(a.SurfacePropsRgb.Length, Is.EqualTo(64 * 64 * 3));
                Assert.That(a.AlbedoRgb.Span.SequenceEqual(b.AlbedoRgb.Span), Is.True);
                Assert.That(a.NormalRgb.Span.SequenceEqual(b.NormalRgb.Span), Is.True);
                Assert.That(a.SurfacePropsRgb.Span.SequenceEqual(b.SurfacePropsRgb.Span), Is.True);
            }
        }

        // Every biome pair must differ meaningfully in normal and surface property buffers.
        for (int i = 0; i < first.Count; i++)
        {
            for (int j = i + 1; j < first.Count; j++)
            {
                double meanNormalDiff = ComputeMeanAbsoluteDiff(first[i].NormalRgb.Span, first[j].NormalRgb.Span);
                double meanPropsDiff = ComputeMeanAbsoluteDiff(first[i].SurfacePropsRgb.Span, first[j].SurfacePropsRgb.Span);
                Assert.That(
                    meanNormalDiff + meanPropsDiff,
                    Is.GreaterThan(3.0),
                    $"Biomes {first[i].Layer} and {first[j].Layer} should have distinct PBR maps.");
            }
        }
    }

    [Test]
    public void NormalMapsAreUnitLengthWithPositiveTangentSpaceZAndNonZeroRelief()
    {
        IReadOnlyList<BiomePbrTextureData> layers = BiomePbrTextureSynthesizer.GenerateAllLayers(size: 64);

        using (Assert.EnterMultipleScope())
        {
            foreach (BiomePbrTextureData tex in layers)
            {
                ReadOnlySpan<byte> normals = tex.NormalRgb.Span;
                float maxTilt = 0.0f;
                int nonNeutralCount = 0;
                int pixelCount = tex.Size * tex.Size;

                for (int i = 0; i < pixelCount; i++)
                {
                    int idx = i * 3;
                    float nx = ((normals[idx] / 255.0f) * 2.0f) - 1.0f;
                    float ny = ((normals[idx + 1] / 255.0f) * 2.0f) - 1.0f;
                    float nz = ((normals[idx + 2] / 255.0f) * 2.0f) - 1.0f;
                    float len = MathF.Sqrt((nx * nx) + (ny * ny) + (nz * nz));

                    Assert.That(nz, Is.GreaterThan(0.05f), $"{tex.Layer} texel {i} has non-positive normal Z.");
                    Assert.That(len, Is.InRange(0.95f, 1.05f), $"{tex.Layer} texel {i} normal is not unit-length.");

                    float tilt = MathF.Sqrt((nx * nx) + (ny * ny));
                    if (tilt > maxTilt)
                    {
                        maxTilt = tilt;
                    }

                    if (tilt > 0.08f)
                    {
                        nonNeutralCount++;
                    }
                }

                Assert.That(maxTilt, Is.GreaterThan(0.18f), $"{tex.Layer} normal relief is too flat.");
                Assert.That(nonNeutralCount, Is.GreaterThan(pixelCount / 4), $"{tex.Layer} lacks tactile normal coverage.");
            }
        }
    }

    [Test]
    public void AllBiomeNormalMapsWrapSeamlesslyAcrossHorizontalAndVerticalEdges()
    {
        IReadOnlyList<BiomePbrTextureData> layers = BiomePbrTextureSynthesizer.GenerateAllLayers(size: 64);

        using (Assert.EnterMultipleScope())
        {
            foreach (BiomePbrTextureData tex in layers)
            {
                ReadOnlySpan<byte> normals = tex.NormalRgb.Span;
                int size = tex.Size;

                double interiorStepX = 0.0;
                double wrapStepX = 0.0;
                for (int y = 0; y < size; y++)
                {
                    int midA = ((y * size) + (size / 2)) * 3;
                    int midB = ((y * size) + (size / 2) + 1) * 3;
                    interiorStepX += PixelDelta(normals, midA, midB);

                    int leftEdge = (y * size) * 3;
                    int rightEdge = ((y * size) + (size - 1)) * 3;
                    wrapStepX += PixelDelta(normals, leftEdge, rightEdge);
                }

                double interiorStepY = 0.0;
                double wrapStepY = 0.0;
                for (int x = 0; x < size; x++)
                {
                    int midA = (((size / 2) * size) + x) * 3;
                    int midB = ((((size / 2) + 1) * size) + x) * 3;
                    interiorStepY += PixelDelta(normals, midA, midB);

                    int topEdge = x * 3;
                    int bottomEdge = (((size - 1) * size) + x) * 3;
                    wrapStepY += PixelDelta(normals, topEdge, bottomEdge);
                }

                double avgInteriorX = interiorStepX / size;
                double avgWrapX = wrapStepX / size;
                double avgInteriorY = interiorStepY / size;
                double avgWrapY = wrapStepY / size;

                // Seamless toroidal wrap means edge-to-edge transitions match interior adjacent-texel gradients.
                Assert.That(avgWrapX, Is.LessThan((avgInteriorX * 1.65) + 4.0), $"{tex.Layer} horizontal wrap seam detected.");
                Assert.That(avgWrapY, Is.LessThan((avgInteriorY * 1.65) + 4.0), $"{tex.Layer} vertical wrap seam detected.");
            }
        }
    }

    [Test]
    public void BiomeMaterialSignaturesMatchExpectedPhysicalProperties()
    {
        IReadOnlyList<BiomePbrTextureData> layers = BiomePbrTextureSynthesizer.GenerateAllLayers(size: 64);

        BiomePbrTextureData desert = layers[(int)BiomePbrLayer.Desert];
        BiomePbrTextureData snow = layers[(int)BiomePbrLayer.SnowIce];
        BiomePbrTextureData jungle = layers[(int)BiomePbrLayer.JungleFloor];
        BiomePbrTextureData plains = layers[(int)BiomePbrLayer.Plains];
        BiomePbrTextureData lunar = layers[(int)BiomePbrLayer.LunarRegolith];
        BiomePbrTextureData mare = layers[(int)BiomePbrLayer.LunarMare];
        BiomePbrTextureData lava = layers[(int)BiomePbrLayer.VolcanicLava];
        BiomePbrTextureData crystal = layers[(int)BiomePbrLayer.CrystalTerrain];
        BiomePbrTextureData bio = layers[(int)BiomePbrLayer.BioAlienFloor];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CountSparkleTexels(desert.SurfacePropsRgb.Span), Is.GreaterThan(20), "Desert should include subtle quartz sparkle texels.");
            Assert.That(CountSparkleTexels(snow.SurfacePropsRgb.Span), Is.GreaterThan(30), "Snow/Ice should include icy specular sparkle texels.");
            Assert.That(CountSparkleTexels(lunar.SurfacePropsRgb.Span), Is.EqualTo(0), "Lunar regolith should stay powdery matte without crystal glints.");
            Assert.That(CountSparkleTexels(mare.SurfacePropsRgb.Span), Is.EqualTo(0), "Lunar mare basalt should stay non-sparkling.");
            Assert.That(CountSparkleTexels(lava.SurfacePropsRgb.Span), Is.GreaterThan(40), "VolcanicLava should expose glowing magma fissure texels.");
            Assert.That(CountSparkleTexels(crystal.SurfacePropsRgb.Span), Is.GreaterThan(150), "CrystalTerrain should exhibit high crystal facet sparkle.");
            Assert.That(CountSparkleTexels(bio.SurfacePropsRgb.Span), Is.GreaterThan(100), "BioAlienFloor should carry bioluminescent pore highlights.");

            double jungleRough = ComputeMeanChannel(jungle.SurfacePropsRgb.Span, channel: 0);
            double plainsRough = ComputeMeanChannel(plains.SurfacePropsRgb.Span, channel: 0);
            double lunarRough = ComputeMeanChannel(lunar.SurfacePropsRgb.Span, channel: 0);
            double mareRough = ComputeMeanChannel(mare.SurfacePropsRgb.Span, channel: 0);
            double crystalRough = ComputeMeanChannel(crystal.SurfacePropsRgb.Span, channel: 0);

            Assert.That(jungleRough, Is.LessThan(plainsRough), "Damp jungle floor should have a richer sheen (lower roughness) than dry plains.");
            Assert.That(lunarRough, Is.GreaterThan(210.0), "Lunar regolith should maintain high matte roughness.");
            Assert.That(mareRough, Is.LessThan(lunarRough), "Flood-basalt lunar maria should be smoother than powdery highland regolith.");
            Assert.That(crystalRough, Is.LessThan(plainsRough), "CrystalTerrain should be noticeably glossier than dry plains.");
        }
    }

    [Test]
    public void InvalidArgumentsThrowArgumentOutOfRangeException()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => BiomePbrTextureSynthesizer.GenerateAllLayers(size: 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => BiomePbrTextureSynthesizer.GenerateAllLayers(size: 4097));
            Assert.Throws<ArgumentOutOfRangeException>(() => BiomePbrTextureSynthesizer.GenerateLayer(BiomePbrLayer.Grassland, size: 7));
            Assert.Throws<ArgumentOutOfRangeException>(() => BiomePbrTextureSynthesizer.GenerateLayer(BiomePbrLayer.Grassland, size: 65536));
            Assert.Throws<ArgumentOutOfRangeException>(() => BiomePbrTextureSynthesizer.GenerateLayer((BiomePbrLayer)99, size: 32));
        }
    }

    private static double ComputeMeanAbsoluteDiff(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += Math.Abs(a[i] - b[i]);
        }

        return sum / (double)a.Length;
    }

    private static double PixelDelta(ReadOnlySpan<byte> rgb, int idxA, int idxB) =>
        (Math.Abs(rgb[idxA] - rgb[idxB]) +
         Math.Abs(rgb[idxA + 1] - rgb[idxB + 1]) +
         Math.Abs(rgb[idxA + 2] - rgb[idxB + 2])) / 3.0;

    private static int CountSparkleTexels(ReadOnlySpan<byte> propsRgb)
    {
        int count = 0;
        for (int i = 1; i < propsRgb.Length; i += 3)
        {
            if (propsRgb[i] >= 120)
            {
                count++;
            }
        }

        return count;
    }

    private static double ComputeMeanChannel(ReadOnlySpan<byte> rgb, int channel)
    {
        long sum = 0;
        int count = 0;
        for (int i = channel; i < rgb.Length; i += 3)
        {
            sum += rgb[i];
            count++;
        }

        return sum / (double)count;
    }
}
