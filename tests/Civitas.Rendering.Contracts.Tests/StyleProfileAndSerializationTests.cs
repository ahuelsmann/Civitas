using System.Text.Json;
using Civitas.Rendering.Contracts.Styles;
using Civitas.Rendering.Contracts.World;
using NUnit.Framework;

namespace Civitas.Rendering.Contracts.Tests;

[TestFixture]
internal sealed class StyleProfileAndSerializationTests
{
    [Test]
    public void AllBuiltInStyleProfilesAreRegisteredAndSwappable()
    {
        Assert.That(GraphicStyleProfiles.All, Has.Count.EqualTo(9));
        Assert.That(GraphicStyleProfiles.Default, Is.SameAs(TinyGladeStylizedProfile.Instance));

        WorldMapBlueprint tinyGlade = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(
            TinyGladeStylizedProfile.Instance);
        WorldMapBlueprint leckerbissen = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(
            MiniatureWorldsLeckerbissenProfile.Instance);
        WorldMapBlueprint cartographic = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(
            SunlitCartographicProfile.Instance);
        WorldMapBlueprint painterly = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(
            PainterlyPbrFusionProfile.Instance);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(GraphicStyleProfiles.FindById("tinyglade-stylized"), Is.SameAs(TinyGladeStylizedProfile.Instance));
            Assert.That(GraphicStyleProfiles.FindById("miniature-worlds-leckerbissen"), Is.SameAs(MiniatureWorldsLeckerbissenProfile.Instance));
            Assert.That(GraphicStyleProfiles.FindById("sunlit-cartographic"), Is.SameAs(SunlitCartographicProfile.Instance));
            Assert.That(GraphicStyleProfiles.FindById("painterly-pbr-fusion"), Is.SameAs(PainterlyPbrFusionProfile.Instance));
            Assert.That(GraphicStyleProfiles.FindById("europa-wegc"), Is.SameAs(EuropaWegCProfile.Instance));
            Assert.That(GraphicStyleProfiles.FindById("titan-wegc"), Is.SameAs(TitanWegCProfile.Instance));
            Assert.That(GraphicStyleProfiles.FindById("non-existent"), Is.Null);

            Assert.That(tinyGlade.StyleProfile.Id, Is.EqualTo("tinyglade-stylized"));
            Assert.That(tinyGlade.StyleProfile.Lighting.SunElevationDegrees, Is.EqualTo(-32.0f));
            Assert.That(tinyGlade.StyleProfile.Water.EnableCaustics, Is.True);
            Assert.That(tinyGlade.StyleProfile.Atmosphere.BloomIntensity, Is.EqualTo(0.16f));

            Assert.That(tinyGlade.StyleProfile.Id, Is.Not.EqualTo(leckerbissen.StyleProfile.Id));
            Assert.That(leckerbissen.StyleProfile.Id, Is.Not.EqualTo(cartographic.StyleProfile.Id));
            Assert.That(cartographic.StyleProfile.Id, Is.Not.EqualTo(painterly.StyleProfile.Id));

            // Swapping style profile preserves world geometry & river topology identically
            Assert.That(tinyGlade.Tiles, Is.EqualTo(leckerbissen.Tiles));
            Assert.That(leckerbissen.Tiles, Is.EqualTo(cartographic.Tiles));
            Assert.That(cartographic.Tiles, Is.EqualTo(painterly.Tiles));
            Assert.That(tinyGlade.RiverPath, Is.EqualTo(painterly.RiverPath));
        }
    }

    [Test]
    public void JsonSerializerRoundTripsWorldBlueprintLosslesslyWithCamelCase()
    {
        WorldMapBlueprint original = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(
            PainterlyPbrFusionProfile.Instance);

        string json = WorldBlueprintSerializer.ToJson(original);
        WorldMapBlueprint roundTripped = WorldBlueprintSerializer.FromJson(json);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(json, Does.Contain("\"styleProfile\""));
            Assert.That(json, Does.Contain("\"riverPath\""));
            Assert.That(json, Does.Contain("\"miniatureWorldPerHex\""));
            Assert.That(roundTripped.Name, Is.EqualTo(original.Name));
            Assert.That(roundTripped.Width, Is.EqualTo(original.Width));
            Assert.That(roundTripped.Height, Is.EqualTo(original.Height));
            Assert.That(roundTripped.Seed, Is.EqualTo(original.Seed));
            Assert.That(roundTripped.ScaleMode, Is.EqualTo(original.ScaleMode));
            Assert.That(roundTripped.StyleProfile, Is.EqualTo(original.StyleProfile));
            Assert.That(roundTripped.Tiles, Is.EqualTo(original.Tiles));
            Assert.That(roundTripped.RiverPath, Is.EqualTo(original.RiverPath));
            Assert.That(roundTripped.SchemaVersion, Is.EqualTo(original.SchemaVersion));
        }
    }

    [Test]
    public void WriteToFilePersistsValidBlueprintJson()
    {
        WorldMapBlueprint original = WorldBlueprintGenerator.CreateProceduralContinent(
            12,
            12,
            9001,
            ScaleMode.MacroContinent,
            SunlitCartographicProfile.Instance);

        string tempPath = Path.Combine(Path.GetTempPath(), $"civitas-blueprint-{Guid.NewGuid():N}.json");
        try
        {
            WorldBlueprintSerializer.WriteToFile(original, tempPath);
            string diskJson = File.ReadAllText(tempPath);
            WorldMapBlueprint restored = WorldBlueprintSerializer.FromJson(diskJson);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(File.Exists(tempPath), Is.True);
                Assert.That(restored.Tiles, Is.EqualTo(original.Tiles));
                Assert.That(restored.StyleProfile, Is.EqualTo(original.StyleProfile));
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    [Test]
    public void JsonSerializerRejectsUnsupportedSchemaVersionAndPreservesPackageFiles()
    {
        WorldMapBlueprint original = WorldBlueprintGenerator.CreateShowcase24x24MiniatureWorlds() with
        {
            HeightmapFile = "data/terrain_heightmap_24x24_earth.bin",
            CoastSdfFile = "data/coast_sdf_24x24_earth.bin",
        };

        string json = WorldBlueprintSerializer.ToJson(original);
        WorldMapBlueprint restored = WorldBlueprintSerializer.FromJson(json);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(restored.HeightmapFile, Is.EqualTo("data/terrain_heightmap_24x24_earth.bin"));
            Assert.That(restored.CoastSdfFile, Is.EqualTo("data/coast_sdf_24x24_earth.bin"));
            Assert.That(restored.SchemaVersion, Is.EqualTo(WorldMapBlueprint.CurrentSchemaVersion));
        }

        WorldMapBlueprint invalidVersion = original with { SchemaVersion = 99 };
        string invalidJson = WorldBlueprintSerializer.ToJson(invalidVersion);

        Assert.That(
            () => WorldBlueprintSerializer.FromJson(invalidJson),
            Throws.TypeOf<JsonException>().With.Message.Contains("schemaVersion"));
    }
}
