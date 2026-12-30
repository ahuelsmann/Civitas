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
            Assert.That(result.Errors, Has.Some.Contains(".glb, .png, or .jpg"));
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
        TileAssetDescriptor[] manifest5x5 = ShowcaseAssetManifest.CreateCanonical5x5();
        TileAssetDescriptor[] manifest12x12 = ShowcaseAssetManifest.CreateCanonical12x12();
        AssetValidationResult validation5x5 = AssetManifestValidator.Validate(manifest5x5);
        AssetValidationResult validation12x12 = AssetManifestValidator.Validate(manifest12x12);

        WorldMapBlueprint blueprint5x5 = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds() with
        {
            AssetManifest = manifest5x5,
        };
        WorldMapBlueprint blueprint12x12 = WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds() with
        {
            AssetManifest = manifest12x12,
        };

        string json5x5 = WorldBlueprintSerializer.ToJson(blueprint5x5);
        string json12x12 = WorldBlueprintSerializer.ToJson(blueprint12x12);
        WorldMapBlueprint restored5x5 = WorldBlueprintSerializer.FromJson(json5x5);
        WorldMapBlueprint restored12x12 = WorldBlueprintSerializer.FromJson(json12x12);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(validation5x5.IsValid, Is.True);
            Assert.That(validation5x5.Errors, Is.Empty);
            Assert.That(validation12x12.IsValid, Is.True);
            Assert.That(validation12x12.Errors, Is.Empty);
            Assert.That(manifest5x5, Has.Length.GreaterThanOrEqualTo(60));
            Assert.That(manifest12x12, Has.Length.GreaterThanOrEqualTo(60));
            Assert.That(manifest5x5.Any(a => a.RelativePath.Contains("animal_bird.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest5x5.Any(a => a.RelativePath.Contains("animal_duck.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest5x5.Any(a => a.RelativePath.Contains("forest_ground_04/diff.jpg", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("terrain_wegC_12x12.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("animal_bunny.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("tree_acacia_savanna.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("res_diamond_crystal.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("res_tuna_school.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("animal_lion.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("animal_horse.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("animal_whale.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("critter_spider.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("critter_dragonfly.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("critter_scorpion.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("flora_giant_fern.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("flora_exotic_orchids.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.Any(a => a.RelativePath.Contains("flora_liana_canopy.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest12x12.All(a => !a.IsProceduralPlaceholder), Is.True);
            Assert.That(json12x12, Does.Contain("\"assetManifest\""));
            Assert.That(json12x12, Does.Contain("\"isProceduralPlaceholder\": false"));
            Assert.That(restored5x5.AssetManifest, Has.Count.EqualTo(manifest5x5.Length));
            Assert.That(restored12x12.AssetManifest, Has.Count.EqualTo(manifest12x12.Length));
        }

        TileAssetDescriptor[] manifest24x24Earth = ShowcaseAssetManifest.CreateCanonical24x24Earth();
        TileAssetDescriptor[] manifest24x24Kepler = ShowcaseAssetManifest.CreateCanonical24x24Kepler();
        TileAssetDescriptor[] manifest24x24Mars = ShowcaseAssetManifest.CreateCanonical24x24Mars();
        AssetValidationResult validation24x24Earth = AssetManifestValidator.Validate(manifest24x24Earth);
        AssetValidationResult validation24x24Kepler = AssetManifestValidator.Validate(manifest24x24Kepler);
        AssetValidationResult validation24x24Mars = AssetManifestValidator.Validate(manifest24x24Mars);
        WorldMapBlueprint marsBlueprint = WorldBlueprintGenerator.CreateShowcase24x24Mars() with
        {
            AssetManifest = manifest24x24Mars,
        };
        using (Assert.EnterMultipleScope())
        {
            Assert.That(validation24x24Earth.IsValid, Is.True);
            Assert.That(validation24x24Earth.Errors, Is.Empty);
            Assert.That(validation24x24Kepler.IsValid, Is.True);
            Assert.That(validation24x24Kepler.Errors, Is.Empty);
            Assert.That(validation24x24Mars.IsValid, Is.True);
            Assert.That(validation24x24Mars.Errors, Is.Empty);
            Assert.That(manifest24x24Earth.All(static a => !a.IsProceduralPlaceholder), Is.True);
            Assert.That(manifest24x24Kepler.All(static a => !a.IsProceduralPlaceholder), Is.True);
            Assert.That(manifest24x24Mars.All(static a => !a.IsProceduralPlaceholder), Is.True);
            Assert.That(manifest24x24Mars.Any(a => a.RelativePath.Contains("terrain_wegC_24x24_mars.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest24x24Mars.Any(a => a.RelativePath.Contains("mars_olympus_volcano.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest24x24Mars.Any(a => a.RelativePath.Contains("mars_crater_rim.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest24x24Mars.Any(a => a.RelativePath.Contains("mars_canyon_butte.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest24x24Mars.Any(a => a.RelativePath.Contains("mars_ice_spire.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(marsBlueprint.Width, Is.EqualTo(24));
            Assert.That(marsBlueprint.Height, Is.EqualTo(24));
            Assert.That(marsBlueprint.Tiles, Has.Count.EqualTo(576));
            Assert.That(marsBlueprint.Tiles.All(static t => t.Biome != BiomeKind.Ocean), Is.True);
            Assert.That(marsBlueprint.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
        }

        TileAssetDescriptor[] manifest12x12Moon = ShowcaseAssetManifest.CreateCanonical12x12Moon();
        AssetValidationResult validation12x12Moon = AssetManifestValidator.Validate(manifest12x12Moon);
        WorldMapBlueprint moonBlueprint = WorldBlueprintGenerator.CreateShowcase12x12Moon() with
        {
            AssetManifest = manifest12x12Moon,
        };
        using (Assert.EnterMultipleScope())
        {
            Assert.That(validation12x12Moon.IsValid, Is.True);
            Assert.That(validation12x12Moon.Errors, Is.Empty);
            Assert.That(manifest12x12Moon.All(static a => !a.IsProceduralPlaceholder), Is.True);
            Assert.That(manifest12x12Moon.Any(a => a.RelativePath.Contains("terrain_wegC_12x12_moon.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(moonBlueprint.Width, Is.GreaterThanOrEqualTo(12));
            Assert.That(moonBlueprint.Height, Is.GreaterThanOrEqualTo(12));
            Assert.That(moonBlueprint.Tiles, Has.Count.EqualTo(144));
            Assert.That(moonBlueprint.Tiles.All(static t => t.Biome != BiomeKind.Ocean), Is.True);
            Assert.That(moonBlueprint.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(moonBlueprint.RiverPath, Is.Empty);
        }

        TileAssetDescriptor[] manifest32x32Earth = ShowcaseAssetManifest.CreateCanonical32x32Earth();
        AssetValidationResult validation32x32Earth = AssetManifestValidator.Validate(manifest32x32Earth);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(validation32x32Earth.IsValid, Is.True);
            Assert.That(validation32x32Earth.Errors, Is.Empty);
            Assert.That(manifest32x32Earth.All(static a => !a.IsProceduralPlaceholder), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("terrain_wegC_32x32_earth.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("res_tea_terraces.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("res_obsidian_spires.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("wildlife_butterfly.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("wildlife_seagull.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("exo_giant_mushroom.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("exo_crystal_spire.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("europa_cryo_geyser.glb", StringComparison.Ordinal)), Is.True);
            Assert.That(manifest32x32Earth.Any(a => a.RelativePath.Contains("titan_ice_crag.glb", StringComparison.Ordinal)), Is.True);
        }

        TileAssetDescriptor[] manifest12x12Europa = ShowcaseAssetManifest.CreateCanonical12x12Europa();
        TileAssetDescriptor[] manifest12x12Titan = ShowcaseAssetManifest.CreateCanonical12x12Titan();
        AssetValidationResult validationEuropa = AssetManifestValidator.Validate(manifest12x12Europa);
        AssetValidationResult validationTitan = AssetManifestValidator.Validate(manifest12x12Titan);
        WorldMapBlueprint europaBp = WorldBlueprintGenerator.CreateShowcase12x12Europa() with { AssetManifest = manifest12x12Europa };
        WorldMapBlueprint titanBp = WorldBlueprintGenerator.CreateShowcase12x12Titan() with { AssetManifest = manifest12x12Titan };
        Space.GalaxyMapBlueprint solGalaxy = Space.GalaxyBlueprintGenerator.CreateCanonicalCivitasGalaxy();
        Space.StarSystemBlueprint solSystem = solGalaxy.Systems.Single(static s => s.Id == "sol");
        var europaMoon = solSystem.Planets.Single(static p => p.Id == "sol-jupiter").Moons!.Single(static m => m.Id == "sol-europa");
        var titanMoon = solSystem.Planets.Single(static p => p.Id == "sol-saturn").Moons!.Single(static m => m.Id == "sol-titan");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(validationEuropa.IsValid, Is.True);
            Assert.That(validationEuropa.Errors, Is.Empty);
            Assert.That(validationTitan.IsValid, Is.True);
            Assert.That(validationTitan.Errors, Is.Empty);
            Assert.That(europaBp.Width, Is.GreaterThanOrEqualTo(12));
            Assert.That(europaBp.Height, Is.GreaterThanOrEqualTo(12));
            Assert.That(europaBp.Tiles, Has.Count.EqualTo(144));
            Assert.That(europaBp.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(titanBp.Width, Is.GreaterThanOrEqualTo(12));
            Assert.That(titanBp.Height, Is.GreaterThanOrEqualTo(12));
            Assert.That(titanBp.Tiles, Has.Count.EqualTo(144));
            Assert.That(titanBp.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(europaMoon.CanLand, Is.True);
            Assert.That(europaMoon.SurfaceBlueprintId, Is.EqualTo("europa"));
            Assert.That(titanMoon.CanLand, Is.True);
            Assert.That(titanMoon.SurfaceBlueprintId, Is.EqualTo("titan"));
        }
    }
}
