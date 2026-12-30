using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Civitas.Rendering.Contracts.Assets;
using Civitas.Rendering.Contracts.World;

namespace Civitas.Rendering.Contracts.Catalog;

public sealed record LandscapeArchetypeCatalogDocument(
    int SchemaVersion,
    int Count,
    IReadOnlyList<LandscapeArchetypeDefinition> Archetypes);

/// <summary>
/// Data-driven catalog of validated natural landscape archetypes (105+ seeded, architecture scales to 1,000+).
/// </summary>
public static partial class LandscapeArchetypeCatalog
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();

    private static readonly Lazy<IReadOnlyList<LandscapeArchetypeDefinition>> AllLazy =
        new(BuildDefaultArchetypes);

    private static readonly Lazy<IReadOnlyDictionary<string, LandscapeArchetypeDefinition>> ByIdLazy =
        new(() => AllLazy.Value.ToDictionary(static a => a.Id, StringComparer.OrdinalIgnoreCase));

    private static readonly Lazy<IReadOnlyDictionary<BiomeKind, IReadOnlyList<LandscapeArchetypeDefinition>>> CustomByBiomeLazy =
        new(BuildCustomByBiomeIndex);

    public static IReadOnlyList<LandscapeArchetypeDefinition> All => AllLazy.Value;

    public static IReadOnlyDictionary<string, LandscapeArchetypeDefinition> ById => ByIdLazy.Value;

    public static bool TryGet(string? id, out LandscapeArchetypeDefinition? definition)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            definition = null;
            return false;
        }

        return ById.TryGetValue(id.Trim(), out definition);
    }

    public static IReadOnlyList<LandscapeArchetypeDefinition> GetCustomArchetypesForBiome(BiomeKind biome)
    {
        return CustomByBiomeLazy.Value.TryGetValue(biome, out IReadOnlyList<LandscapeArchetypeDefinition>? list)
            ? list
            : Array.Empty<LandscapeArchetypeDefinition>();
    }

    public static LandscapeArchetypeCatalogDocument CreateDocument()
    {
        IReadOnlyList<LandscapeArchetypeDefinition> all = All;
        return new LandscapeArchetypeCatalogDocument(CurrentSchemaVersion, all.Count, all);
    }

    public static string ToJson(LandscapeArchetypeCatalogDocument? document = null)
    {
        LandscapeArchetypeCatalogDocument doc = document ?? CreateDocument();
        return JsonSerializer.Serialize(doc, SerializerOptions);
    }

    public static LandscapeArchetypeCatalogDocument FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        LandscapeArchetypeCatalogDocument? doc =
            JsonSerializer.Deserialize<LandscapeArchetypeCatalogDocument>(json, SerializerOptions);
        if (doc is null)
        {
            throw new JsonException("Deserialized LandscapeArchetypeCatalogDocument was null.");
        }

        if (doc.SchemaVersion != CurrentSchemaVersion)
        {
            throw new JsonException(
                $"Unsupported LandscapeArchetypeCatalog schemaVersion '{doc.SchemaVersion}'. Expected {CurrentSchemaVersion}.");
        }

        return doc;
    }

    public static void WriteToFile(string filePath, LandscapeArchetypeCatalogDocument? document = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, ToJson(document), Encoding.UTF8);
    }

    /// <summary>
    /// Validates every archetype's prop rules against a verified <see cref="ShowcaseAssetManifest"/>.
    /// Enforces the permanent Zero Procedural Placeholders gate across all 100->1,000+ archetypes.
    /// </summary>
    public static IReadOnlyList<string> ValidateAgainstManifest(IEnumerable<TileAssetDescriptor> manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var errors = new List<string>();
        AssetValidationResult manifestResult = AssetManifestValidator.Validate(manifest);
        if (!manifestResult.IsValid)
        {
            errors.AddRange(manifestResult.Errors);
        }

        var validIds = new HashSet<string>(
            manifest.Select(static d => d.AssetId),
            StringComparer.OrdinalIgnoreCase);

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (LandscapeArchetypeDefinition archetype in All)
        {
            if (string.IsNullOrWhiteSpace(archetype.Id))
            {
                errors.Add("Archetype has empty Id.");
                continue;
            }

            if (!seenIds.Add(archetype.Id))
            {
                errors.Add($"Duplicate archetype Id '{archetype.Id}'.");
            }

            if (string.IsNullOrWhiteSpace(archetype.DisplayNameDe) || string.IsNullOrWhiteSpace(archetype.DisplayNameEn))
            {
                errors.Add($"Archetype '{archetype.Id}' must provide both DisplayNameDe and DisplayNameEn.");
            }

            foreach (LandscapePropRule rule in archetype.PropRules)
            {
                if (string.IsNullOrWhiteSpace(rule.AssetId) || !validIds.Contains(rule.AssetId))
                {
                    errors.Add($"Archetype '{archetype.Id}' references unverified AssetId '{rule.AssetId}'.");
                }

                if (rule.MinCount < 0 || rule.MaxCount < rule.MinCount)
                {
                    errors.Add($"Archetype '{archetype.Id}' rule '{rule.AssetId}' has invalid count range [{rule.MinCount}, {rule.MaxCount}].");
                }

                if (rule.ScaleMin <= 0f || rule.ScaleMax < rule.ScaleMin)
                {
                    errors.Add($"Archetype '{archetype.Id}' rule '{rule.AssetId}' has invalid scale range [{rule.ScaleMin}, {rule.ScaleMax}].");
                }

                if (rule.TargetHeightMeters <= 0f)
                {
                    errors.Add($"Archetype '{archetype.Id}' rule '{rule.AssetId}' must have positive TargetHeightMeters.");
                }
            }
        }

        return errors;
    }

    private static Dictionary<BiomeKind, IReadOnlyList<LandscapeArchetypeDefinition>> BuildCustomByBiomeIndex()
    {
        var map = new Dictionary<BiomeKind, List<LandscapeArchetypeDefinition>>();
        foreach (LandscapeArchetypeDefinition def in AllLazy.Value)
        {
            if (string.Equals(def.ClimateZone, "Exoplanet", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(def.ClimateZone, "Europa", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(def.ClimateZone, "Titan", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string baseCamelId = ToCamelCase(def.BaseBiomeFallback.ToString());
            if (string.Equals(def.Id, baseCamelId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!map.TryGetValue(def.BaseBiomeFallback, out List<LandscapeArchetypeDefinition>? list))
            {
                list = [];
                map[def.BaseBiomeFallback] = list;
            }

            list.Add(def);
        }

        return map.ToDictionary(
            static kv => kv.Key,
            static kv => (IReadOnlyList<LandscapeArchetypeDefinition>)kv.Value);
    }

    private static string ToCamelCase(string pascal)
    {
        if (string.IsNullOrEmpty(pascal))
        {
            return pascal;
        }

        return char.ToLowerInvariant(pascal[0]) + pascal[1..];
    }

    private static JsonSerializerOptions CreateSerializerOptions()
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
