using Civitas.Rendering.Contracts.Assets;
using Civitas.Rendering.Contracts.World;
using NUnit.Framework;

namespace Civitas.Rendering.Contracts.Tests;

[TestFixture]
internal sealed class AssetManifestValidatorTests
{
    [Test]
    public void ValidatePassesVerifiedCc0AndAuthoredAssets()
    {
        TileAssetDescriptor[] manifest =
        [
            new(
                AssetId: "biome-oak-forest-glb",
                Biome: BiomeKind.OakForest,
                RelativePath: "assets/biomes/oak_forest.glb",
                Provenance: new AssetProvenance(
                    SourceName: "Poly Haven / Kenney CC0",
                    Author: "Civitas Art Pipeline",
                    License: AssetLicenseKind.Cc0PublicDomain,
                    SourceReference: "https://creativecommons.org/publicdomain/zero/1.0/"),
                IsProceduralPlaceholder: false),
            new(
                AssetId: "biome-golden-wheat-albedo",
                Biome: BiomeKind.GoldenWheat,
                RelativePath: "assets/textures/golden_wheat_albedo.png",
                Provenance: new AssetProvenance(
                    SourceName: "Civitas Studio Original",
                    Author: "Andreas Huelsmann",
                    License: AssetLicenseKind.AuthoredOriginal),
                IsProceduralPlaceholder: false),
        ];

        AssetValidationResult result = AssetManifestValidator.Validate(manifest);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Errors, Is.Empty);
        }
    }

    [Test]
    public void ValidateRejectsProceduralPlaceholders()
    {
        var placeholder = new TileAssetDescriptor(
            AssetId: "temp-box-hill",
            Biome: BiomeKind.GoldHill,
            RelativePath: "assets/biomes/gold_hill.glb",
            Provenance: new AssetProvenance("Internal", "Generator", AssetLicenseKind.AuthoredOriginal),
            IsProceduralPlaceholder: true);

        AssetValidationResult result = AssetManifestValidator.ValidateSingle(placeholder);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Zero Procedural Placeholders"));
        }
    }

    [Test]
    public void ValidateRejectsUnknownLicenseInvalidExtensionAndPathTraversal()
    {
        TileAssetDescriptor[] invalidManifest =
        [
            new(
                AssetId: "bad-license",
                Biome: BiomeKind.DesertDunes,
                RelativePath: "assets/biomes/dunes.glb",
                Provenance: new AssetProvenance("Unknown Web", "", AssetLicenseKind.Unknown),
                IsProceduralPlaceholder: false),
            new(
                AssetId: "bad-path",
                Biome: BiomeKind.CoastalCove,
                RelativePath: "../outside/cove.obj",
                Provenance: new AssetProvenance("Poly Haven", "Artist", AssetLicenseKind.Cc0PublicDomain),
                IsProceduralPlaceholder: false),
        ];

        AssetValidationResult result = AssetManifestValidator.Validate(invalidManifest);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Has.Some.Contains("Author"));
            Assert.That(result.Errors, Has.Some.Contains("CC0 1.0"));
            Assert.That(result.Errors, Has.Some.Contains(".."));
            Assert.That(result.Errors, Has.Some.Contains(".glb or .png"));
        }
    }

    [Test]
    public void ValidateRejectsDuplicateAssetIdsAndEmptyManifest()
    {
        AssetValidationResult emptyResult = AssetManifestValidator.Validate([]);
        Assert.That(emptyResult.IsValid, Is.False);

        var valid = new TileAssetDescriptor(
            AssetId: "dup-id",
            Biome: BiomeKind.PineTaiga,
            RelativePath: "assets/biomes/taiga.glb",
            Provenance: new AssetProvenance("CC0 Pack", "Artist", AssetLicenseKind.Cc0PublicDomain));

        AssetValidationResult dupResult = AssetManifestValidator.Validate([valid, valid]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(dupResult.IsValid, Is.False);
            Assert.That(dupResult.Errors, Has.Some.Contains("Duplicate AssetId"));
        }
    }

    [Test]
    public void CanonicalShowcaseAssetManifestPassesValidationAndRoundTripsInBlueprint()
    {
        TileAssetDescriptor[] manifest = ShowcaseAssetManifest.CreateCanonical5x5();
        AssetValidationResult validation = AssetManifestValidator.Validate(manifest);

        WorldMapBlueprint blueprint = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds() with
        {
            AssetManifest = manifest,
        };

        string json = WorldBlueprintSerializer.ToJson(blueprint);
        WorldMapBlueprint restored = WorldBlueprintSerializer.FromJson(json);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(validation.IsValid, Is.True);
            Assert.That(validation.Errors, Is.Empty);
            Assert.That(manifest, Has.Length.GreaterThanOrEqualTo(20));
            Assert.That(manifest.All(a => !a.IsProceduralPlaceholder), Is.True);
            Assert.That(json, Does.Contain("\"assetManifest\""));
            Assert.That(json, Does.Contain("\"isProceduralPlaceholder\": false"));
            Assert.That(restored.AssetManifest, Is.Not.Null);
            Assert.That(restored.AssetManifest, Has.Count.EqualTo(manifest.Length));
        }
    }
}
