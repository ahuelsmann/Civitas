using Civitas.Rendering.Contracts.Assets;
using Civitas.Rendering.Contracts.Space;
using Civitas.Rendering.Contracts.Styles;
using Civitas.Rendering.Contracts.World;

TileAssetDescriptor[] manifest5x5 = ShowcaseAssetManifest.CreateCanonical5x5();
TileAssetDescriptor[] manifest12x12 = ShowcaseAssetManifest.CreateCanonical12x12();

if (!ValidateManifest("5x5", manifest5x5) || !ValidateManifest("12x12", manifest12x12))
{
    return 1;
}

string defaultDataDir = Path.GetFullPath(Path.Combine(
    AppContext.BaseDirectory,
    "..", "..", "..", "..", "..",
    "src", "Civitas.Rendering.Godot", "data"));

string? requestedStyle = null;
string? requestedOutput = null;
string? requestedSize = null;

foreach (string arg in args)
{
    if (arg.StartsWith("--style=", StringComparison.OrdinalIgnoreCase))
    {
        requestedStyle = arg["--style=".Length..].Trim();
    }
    else if (arg.StartsWith("--size=", StringComparison.OrdinalIgnoreCase))
    {
        requestedSize = arg["--size=".Length..].Trim();
    }
    else if (arg.StartsWith("--output=", StringComparison.OrdinalIgnoreCase))
    {
        requestedOutput = Path.GetFullPath(arg["--output=".Length..].Trim());
    }
    else if (!arg.StartsWith("--", StringComparison.Ordinal) && requestedOutput is null)
    {
        requestedOutput = Path.GetFullPath(arg);
    }
}

if (requestedStyle is null && requestedOutput is null && requestedSize is null)
{
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds(TinyGladeStylizedProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_12x12_wegC.json"),
        manifest12x12);
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds(ExoplanetWegCProfile.Instance) with
        {
            Name = "Kepler-442b — 12x12 Exoplanet (Weg C)",
        },
        Path.Combine(defaultDataDir, "exoplanet_12x12_wegC.json"),
        manifest12x12);
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds(MiniatureWorldsLeckerbissenProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_12x12_leckerbissen.json"),
        manifest12x12);
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(TinyGladeStylizedProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_5x5_wegC.json"),
        manifest5x5);
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(MiniatureWorldsLeckerbissenProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_5x5_leckerbissen.json"),
        manifest5x5);

    GalaxyMapBlueprint galaxy = GalaxyBlueprintGenerator.CreateCanonicalCivitasGalaxy();
    string galaxyPath = Path.Combine(defaultDataDir, "galaxy_blueprint.json");
    GalaxyBlueprintSerializer.WriteToFile(galaxy, galaxyPath);
    Console.WriteLine(
        $"Exported '{galaxy.Name}' ({galaxy.Systems.Count} nodes, {galaxy.StarLanes.Count} star lanes) -> {galaxyPath}");
    return 0;
}

IGraphicStyleProfile? resolvedProfile = ResolveProfile(requestedStyle);
if (resolvedProfile is null)
{
    Console.Error.WriteLine($"Unknown style profile '{requestedStyle}'. Valid values: tinyglade, leckerbissen, sunlit-cartographic, painterly-pbr-fusion.");
    return 1;
}

bool use5x5 = string.Equals(requestedSize, "5x5", StringComparison.OrdinalIgnoreCase);
string styleSuffix = ReferenceEquals(resolvedProfile, TinyGladeStylizedProfile.Instance) ? "wegC" : "leckerbissen";
string sizePrefix = use5x5 ? "5x5" : "12x12";
string outputPath = requestedOutput ?? Path.Combine(defaultDataDir, $"showcase_{sizePrefix}_{styleSuffix}.json");

WorldMapBlueprint bp = use5x5
    ? WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(resolvedProfile)
    : WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds(resolvedProfile);
ExportBlueprint(bp, outputPath, use5x5 ? manifest5x5 : manifest12x12);
return 0;

static bool ValidateManifest(string label, TileAssetDescriptor[] manifest)
{
    AssetValidationResult validation = AssetManifestValidator.Validate(manifest);
    if (!validation.IsValid)
    {
        Console.Error.WriteLine($"Asset manifest ({label}) validation failed (Zero Procedural Placeholders & Provenance Gate):");
        foreach (string error in validation.Errors)
        {
            Console.Error.WriteLine($"  - {error}");
        }

        return false;
    }

    return true;
}

static IGraphicStyleProfile? ResolveProfile(string? styleArg)
{
    if (string.IsNullOrWhiteSpace(styleArg) ||
        string.Equals(styleArg, "tinyglade", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(styleArg, "wegc", StringComparison.OrdinalIgnoreCase))
    {
        return TinyGladeStylizedProfile.Instance;
    }

    if (string.Equals(styleArg, "leckerbissen", StringComparison.OrdinalIgnoreCase))
    {
        return MiniatureWorldsLeckerbissenProfile.Instance;
    }

    return GraphicStyleProfiles.FindById(styleArg);
}

static void ExportBlueprint(
    WorldMapBlueprint blueprint,
    string outputPath,
    TileAssetDescriptor[] validatedManifest)
{
    WorldMapBlueprint enriched = blueprint with
    {
        AssetManifest = validatedManifest,
    };

    WorldBlueprintSerializer.WriteToFile(enriched, outputPath);
    Console.WriteLine(
        $"Exported '{enriched.Name}' ({enriched.Width}x{enriched.Height}, {enriched.Tiles.Count} tiles, " +
        $"river={enriched.RiverPath.Count}, tributaries={enriched.TributaryRivers?.Count ?? 0}, " +
        $"assets={validatedManifest.Length}, style={enriched.StyleProfile.Id}) -> {outputPath}");
}
