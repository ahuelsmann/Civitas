using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Engine-agnostic camelCase JSON serializer for <see cref="GalaxyMapBlueprint"/>.
/// </summary>
public static class GalaxyBlueprintSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = CreateOptions();

    public static string ToJson(GalaxyMapBlueprint blueprint)
    {
        ArgumentNullException.ThrowIfNull(blueprint);
        return JsonSerializer.Serialize(blueprint, SerializerOptions);
    }

    public static GalaxyMapBlueprint FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        GalaxyMapBlueprint? blueprint = JsonSerializer.Deserialize<GalaxyMapBlueprint>(json, SerializerOptions);
        return blueprint ?? throw new JsonException("Deserialized GalaxyMapBlueprint was null.");
    }

    public static void WriteToFile(GalaxyMapBlueprint blueprint, string filePath)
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
