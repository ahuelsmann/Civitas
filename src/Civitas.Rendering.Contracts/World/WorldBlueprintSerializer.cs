using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Civitas.Rendering.Contracts.World;

/// <summary>
/// Engine-agnostic camelCase JSON serializer for <see cref="WorldMapBlueprint"/>.
/// </summary>
public static class WorldBlueprintSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = CreateOptions();

    public static string ToJson(WorldMapBlueprint blueprint)
    {
        ArgumentNullException.ThrowIfNull(blueprint);
        return JsonSerializer.Serialize(blueprint, SerializerOptions);
    }

    public static WorldMapBlueprint FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        WorldMapBlueprint? blueprint = JsonSerializer.Deserialize<WorldMapBlueprint>(json, SerializerOptions);
        if (blueprint is null)
        {
            throw new JsonException("Deserialized WorldMapBlueprint was null.");
        }

        if (blueprint.SchemaVersion != WorldMapBlueprint.CurrentSchemaVersion)
        {
            throw new JsonException(
                $"Unsupported WorldMapBlueprint schemaVersion '{blueprint.SchemaVersion}'. Expected {WorldMapBlueprint.CurrentSchemaVersion}.");
        }

        return blueprint;
    }

    public static void WriteToFile(WorldMapBlueprint blueprint, string filePath)
    {
        ArgumentNullException.ThrowIfNull(blueprint);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = ToJson(blueprint);
        File.WriteAllText(filePath, json, Encoding.UTF8);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
