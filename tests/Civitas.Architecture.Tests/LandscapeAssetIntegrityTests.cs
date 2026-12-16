using NUnit.Framework;

namespace Civitas.Architecture.Tests;

[TestFixture]
internal sealed class LandscapeAssetIntegrityTests
{
    private const long MaxIssue73AddedAssetBytes = 12L * 1024L * 1024L;

    private static readonly string[] ExpectedPropTextureSlugs =
    [
        "granite_rock",
        "red_sandstone",
        "tree_bark",
        "lush_foliage",
        "thatch_straw",
        "weathered_wood",
        "antique_limestone",
        "mossy_boulder",
        "fertile_soil",
    ];

    private static readonly string[] ExpectedFoliageCardFiles =
    [
        "grass_tuft_card.png",
        "wildflower_card.png",
        "fern_frond_card.png",
        "desert_scrub_card.png",
    ];

    private static readonly string[] ExpectedPropGlbPacks =
    [
        "stoneage_trees.glb",
        "stoneage_desert.glb",
        "stoneage_highlands.glb",
        "stoneage_antiquity_sites.glb",
        "stoneage_wildlife.glb",
    ];

    [Test]
    public void StoneAgeAntiquityPropTexturesFoliageCardsAndGlbsExistAndRemainUnderBudget()
    {
        string repoRoot = LocateRepositoryRoot();
        string clientAssets = Path.Combine(repoRoot, "src", "Civitas.Client", "assets");
        string propTexDir = Path.Combine(clientAssets, "textures", "props");
        string foliageDir = Path.Combine(clientAssets, "textures", "foliage");
        string propGlbDir = Path.Combine(clientAssets, "models", "props");
        string thirdPartyDoc = Path.Combine(repoRoot, "docs", "THIRD_PARTY_ASSETS.md");

        long totalBytes = 0;

        foreach (string slug in ExpectedPropTextureSlugs)
        {
            foreach (string suffix in new[] { "_albedo.webp", "_normal.webp", "_props.webp" })
            {
                string path = Path.Combine(propTexDir, slug + suffix);
                Assert.That(File.Exists(path), Is.True, $"Missing CC0 prop texture '{path}'.");
                long len = new FileInfo(path).Length;
                Assert.That(len, Is.GreaterThan(0), $"Empty CC0 prop texture '{path}'.");
                totalBytes += len;
            }
        }

        foreach (string card in ExpectedFoliageCardFiles)
        {
            string path = Path.Combine(foliageDir, card);
            Assert.That(File.Exists(path), Is.True, $"Missing foliage card '{path}'.");
            long len = new FileInfo(path).Length;
            Assert.That(len, Is.GreaterThan(0), $"Empty foliage card '{path}'.");
            totalBytes += len;
        }

        foreach (string pack in ExpectedPropGlbPacks)
        {
            string path = Path.Combine(propGlbDir, pack);
            Assert.That(File.Exists(path), Is.True, $"Missing prop GLB pack '{path}'.");
            byte[] header = new byte[12];
            using (FileStream fs = File.OpenRead(path))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.That(read, Is.EqualTo(12), $"Truncated glTF header in '{path}'.");
                totalBytes += fs.Length;
            }

            uint magic = BitConverter.ToUInt32(header, 0);
            uint version = BitConverter.ToUInt32(header, 4);
            Assert.That(magic, Is.EqualTo(0x46546C67u), $"Invalid glTF magic in '{path}'.");
            Assert.That(version, Is.EqualTo(2u), $"Expected glTF 2.0 in '{path}'.");
        }

        Assert.That(totalBytes, Is.LessThan(MaxIssue73AddedAssetBytes), $"Added asset footprint {totalBytes} bytes exceeds 12 MB budget.");

        string docText = File.ReadAllText(thirdPartyDoc);
        foreach (string slug in ExpectedPropTextureSlugs)
        {
            Assert.That(docText, Does.Contain(slug), $"docs/THIRD_PARTY_ASSETS.md should document '{slug}'.");
        }

        foreach (string pack in ExpectedPropGlbPacks)
        {
            Assert.That(docText, Does.Contain(pack), $"docs/THIRD_PARTY_ASSETS.md should document '{pack}'.");
        }
    }

    private static string LocateRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Civitas.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate Civitas.slnx walking upward from '{AppContext.BaseDirectory}'.");
    }
}
