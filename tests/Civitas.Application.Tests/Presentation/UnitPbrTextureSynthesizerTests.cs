using Civitas.Application.Presentation;
using NUnit.Framework;

namespace Civitas.Application.Tests.Presentation;

[TestFixture]
internal sealed class UnitPbrTextureSynthesizerTests
{
    [Test]
    public void GenerateAllClassesProducesAllEightDistinctMaterialsDeterministically()
    {
        IReadOnlyList<UnitPbrTextureData> first = UnitPbrTextureSynthesizer.GenerateAllClasses(size: 64);
        IReadOnlyList<UnitPbrTextureData> second = UnitPbrTextureSynthesizer.GenerateAllClasses(size: 64);

        Assert.That(first, Has.Count.EqualTo(UnitPbrTextureSynthesizer.MaterialClassCount));
        Assert.That(second, Has.Count.EqualTo(UnitPbrTextureSynthesizer.MaterialClassCount));

        using (Assert.EnterMultipleScope())
        {
            for (int i = 0; i < UnitPbrTextureSynthesizer.MaterialClassCount; i++)
            {
                UnitPbrTextureData a = first[i];
                UnitPbrTextureData b = second[i];
                Assert.That(a.MaterialClass, Is.EqualTo((UnitMaterialClass)i));
                Assert.That(a.Size, Is.EqualTo(64));
                Assert.That(a.AlbedoRgb.Length, Is.EqualTo(64 * 64 * 3));
                Assert.That(a.NormalRgb.Length, Is.EqualTo(64 * 64 * 3));
                Assert.That(a.OrmRgb.Length, Is.EqualTo(64 * 64 * 3));
                Assert.That(a.AlbedoRgb.Span.SequenceEqual(b.AlbedoRgb.Span), Is.True);
                Assert.That(a.NormalRgb.Span.SequenceEqual(b.NormalRgb.Span), Is.True);
                Assert.That(a.OrmRgb.Span.SequenceEqual(b.OrmRgb.Span), Is.True);
            }
        }

        for (int i = 0; i < first.Count; i++)
        {
            for (int j = i + 1; j < first.Count; j++)
            {
                double normalDiff = ComputeMeanAbsoluteDiff(first[i].NormalRgb.Span, first[j].NormalRgb.Span);
                double ormDiff = ComputeMeanAbsoluteDiff(first[i].OrmRgb.Span, first[j].OrmRgb.Span);
                Assert.That(
                    normalDiff + ormDiff,
                    Is.GreaterThan(4.0),
                    $"Material classes {first[i].MaterialClass} and {first[j].MaterialClass} should produce distinct PBR maps.");
            }
        }
    }

    [Test]
    public void NormalMapsAreUnitLengthWithPositiveTangentSpaceZAndTactileRelief()
    {
        IReadOnlyList<UnitPbrTextureData> materials = UnitPbrTextureSynthesizer.GenerateAllClasses(size: 64);

        using (Assert.EnterMultipleScope())
        {
            foreach (UnitPbrTextureData tex in materials)
            {
                ReadOnlySpan<byte> normals = tex.NormalRgb.Span;
                int pixelCount = tex.Size * tex.Size;
                float maxTilt = 0.0f;
                int nonNeutralCount = 0;

                for (int i = 0; i < pixelCount; i++)
                {
                    int idx = i * 3;
                    float nx = ((normals[idx] / 255.0f) * 2.0f) - 1.0f;
                    float ny = ((normals[idx + 1] / 255.0f) * 2.0f) - 1.0f;
                    float nz = ((normals[idx + 2] / 255.0f) * 2.0f) - 1.0f;
                    float len = MathF.Sqrt((nx * nx) + (ny * ny) + (nz * nz));

                    Assert.That(nz, Is.GreaterThan(0.05f), $"{tex.MaterialClass} texel {i} has non-positive Z.");
                    Assert.That(len, Is.InRange(0.95f, 1.05f), $"{tex.MaterialClass} texel {i} is not unit-length.");

                    float tilt = MathF.Sqrt((nx * nx) + (ny * ny));
                    if (tilt > maxTilt)
                    {
                        maxTilt = tilt;
                    }

                    if (tilt > 0.05f)
                    {
                        nonNeutralCount++;
                    }
                }

                Assert.That(maxTilt, Is.GreaterThan(0.14f), $"{tex.MaterialClass} normal relief is too flat.");
                Assert.That(nonNeutralCount, Is.GreaterThan(pixelCount / 5), $"{tex.MaterialClass} lacks tactile normal relief.");
            }
        }
    }

    [TestCase(64)]
    [TestCase(UnitPbrTextureSynthesizer.DefaultTextureSize)]
    public void AllMaterialMapsWrapSeamlesslyAcrossHorizontalAndVerticalEdges(int size)
    {
        IReadOnlyList<UnitPbrTextureData> materials = UnitPbrTextureSynthesizer.GenerateAllClasses(size: size);

        using (Assert.EnterMultipleScope())
        {
            foreach (UnitPbrTextureData tex in materials)
            {
                AssertSeamlessWrap(tex.NormalRgb.Span, tex.Size, $"{tex.MaterialClass}@{size} Normal");
                AssertSeamlessWrap(tex.AlbedoRgb.Span, tex.Size, $"{tex.MaterialClass}@{size} Albedo");
                AssertSeamlessWrap(tex.OrmRgb.Span, tex.Size, $"{tex.MaterialClass}@{size} ORM");
            }
        }
    }

    [Test]
    public void MaterialClassesReflectDistinctMetallicRoughnessAndAoSignatures()
    {
        IReadOnlyList<UnitPbrTextureData> materials = UnitPbrTextureSynthesizer.GenerateAllClasses(size: 64);

        UnitPbrTextureData wood = materials[(int)UnitMaterialClass.WeatheredWood];
        UnitPbrTextureData canvas = materials[(int)UnitMaterialClass.WovenCanvas];
        UnitPbrTextureData steel = materials[(int)UnitMaterialClass.ForgedSteel];
        UnitPbrTextureData armor = materials[(int)UnitMaterialClass.ArmoredHull];
        UnitPbrTextureData stealth = materials[(int)UnitMaterialClass.StealthComposite];
        UnitPbrTextureData cloth = materials[(int)UnitMaterialClass.UniformCloth];
        UnitPbrTextureData brass = materials[(int)UnitMaterialClass.BrushedBrass];
        UnitPbrTextureData stone = materials[(int)UnitMaterialClass.CarvedStone];

        using (Assert.EnterMultipleScope())
        {
            // ORM packing: R(0)=AO, G(1)=Roughness, B(2)=Metallic.
            Assert.That(ComputeMeanChannel(wood.OrmRgb.Span, 2), Is.EqualTo(0.0));
            Assert.That(ComputeMeanChannel(canvas.OrmRgb.Span, 2), Is.EqualTo(0.0));
            Assert.That(ComputeMeanChannel(cloth.OrmRgb.Span, 2), Is.EqualTo(0.0));
            Assert.That(ComputeMeanChannel(stone.OrmRgb.Span, 2), Is.LessThan(10.0));

            Assert.That(ComputeMeanChannel(steel.OrmRgb.Span, 2), Is.GreaterThan(200.0));
            Assert.That(ComputeMeanChannel(brass.OrmRgb.Span, 2), Is.GreaterThan(215.0));
            Assert.That(ComputeMeanChannel(armor.OrmRgb.Span, 2), Is.GreaterThan(140.0));
            Assert.That(ComputeMeanChannel(stealth.OrmRgb.Span, 2), Is.InRange(40.0, 120.0));

            double brassRough = ComputeMeanChannel(brass.OrmRgb.Span, 1);
            double steelRough = ComputeMeanChannel(steel.OrmRgb.Span, 1);
            double stealthRough = ComputeMeanChannel(stealth.OrmRgb.Span, 1);
            double canvasRough = ComputeMeanChannel(canvas.OrmRgb.Span, 1);

            Assert.That(brassRough, Is.LessThan(stealthRough));
            Assert.That(steelRough, Is.LessThan(canvasRough));
            Assert.That(stealthRough, Is.LessThan(canvasRough));

            Assert.That(ComputeChannelRange(armor.OrmRgb.Span, 0), Is.GreaterThan(50), "ArmoredHull should have panel seam AO contrast.");
            Assert.That(ComputeChannelRange(stealth.OrmRgb.Span, 0), Is.GreaterThan(40), "StealthComposite should have panel line AO contrast.");
            Assert.That(ComputeChannelRange(wood.AlbedoRgb.Span, 0), Is.GreaterThan(25), "WeatheredWood should have non-degenerate grain contrast.");
        }
    }

    [Test]
    public void NormalMapReliefRemainsConsistentAcrossHighResolutions()
    {
        foreach (UnitMaterialClass materialClass in Enum.GetValues<UnitMaterialClass>())
        {
            UnitPbrTextureData baseTex = UnitPbrTextureSynthesizer.GenerateMaterial(materialClass, size: 256);
            UnitPbrTextureData hiResTex = UnitPbrTextureSynthesizer.GenerateMaterial(materialClass, size: 512);

            double baseRms = ComputeRmsNormalTilt(baseTex.NormalRgb.Span);
            double hiResRms = ComputeRmsNormalTilt(hiResTex.NormalRgb.Span);
            double relativeDelta = Math.Abs(hiResRms - baseRms) / Math.Max(baseRms, 1e-6);

            Assert.That(
                relativeDelta,
                Is.LessThan(0.03),
                $"{materialClass} RMS normal tilt drifted between 256px ({baseRms:F4}) and 512px ({hiResRms:F4}).");
        }
    }

    [Test]
    public void InvalidArgumentsAndCancellationAreRejected()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => UnitPbrTextureSynthesizer.GenerateAllClasses(size: 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => UnitPbrTextureSynthesizer.GenerateAllClasses(size: 4097));
            Assert.Throws<ArgumentOutOfRangeException>(() => UnitPbrTextureSynthesizer.GenerateMaterial(UnitMaterialClass.ForgedSteel, size: 7));
            Assert.Throws<ArgumentOutOfRangeException>(() => UnitPbrTextureSynthesizer.GenerateMaterial((UnitMaterialClass)99, size: 32));
            Assert.Throws<OperationCanceledException>(() => UnitPbrTextureSynthesizer.GenerateAllClasses(size: 32, cts.Token));
        }
    }

    private static void AssertSeamlessWrap(ReadOnlySpan<byte> rgb, int size, string label)
    {
        double interiorStepX = 0.0;
        double wrapStepX = 0.0;
        for (int y = 0; y < size; y++)
        {
            int midA = ((y * size) + (size / 2)) * 3;
            int midB = ((y * size) + (size / 2) + 1) * 3;
            interiorStepX += PixelDelta(rgb, midA, midB);

            int leftEdge = (y * size) * 3;
            int rightEdge = ((y * size) + (size - 1)) * 3;
            wrapStepX += PixelDelta(rgb, leftEdge, rightEdge);
        }

        double interiorStepY = 0.0;
        double wrapStepY = 0.0;
        for (int x = 0; x < size; x++)
        {
            int midA = (((size / 2) * size) + x) * 3;
            int midB = ((((size / 2) + 1) * size) + x) * 3;
            interiorStepY += PixelDelta(rgb, midA, midB);

            int topEdge = x * 3;
            int bottomEdge = (((size - 1) * size) + x) * 3;
            wrapStepY += PixelDelta(rgb, topEdge, bottomEdge);
        }

        double avgInteriorX = interiorStepX / size;
        double avgWrapX = wrapStepX / size;
        double avgInteriorY = interiorStepY / size;
        double avgWrapY = wrapStepY / size;

        Assert.That(avgWrapX, Is.LessThan((avgInteriorX * 1.70) + 4.0), $"{label} horizontal wrap seam detected.");
        Assert.That(avgWrapY, Is.LessThan((avgInteriorY * 1.70) + 4.0), $"{label} vertical wrap seam detected.");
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

    private static int ComputeChannelRange(ReadOnlySpan<byte> rgb, int channel)
    {
        byte min = 255;
        byte max = 0;
        for (int i = channel; i < rgb.Length; i += 3)
        {
            byte v = rgb[i];
            if (v < min) min = v;
            if (v > max) max = v;
        }

        return max - min;
    }

    private static double ComputeRmsNormalTilt(ReadOnlySpan<byte> normalRgb)
    {
        double sumSq = 0.0;
        int count = normalRgb.Length / 3;
        for (int i = 0; i < normalRgb.Length; i += 3)
        {
            double nx = ((normalRgb[i] / 255.0) * 2.0) - 1.0;
            double ny = ((normalRgb[i + 1] / 255.0) * 2.0) - 1.0;
            sumSq += (nx * nx) + (ny * ny);
        }

        return Math.Sqrt(sumSq / count);
    }
}
