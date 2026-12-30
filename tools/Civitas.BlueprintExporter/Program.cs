using Civitas.Rendering.Contracts.Assets;
using Civitas.Rendering.Contracts.Styles;
using Civitas.Rendering.Contracts.World;

TileAssetDescriptor[] manifest = ShowcaseAssetManifest.CreateCanonical5x5();
AssetValidationResult validation = AssetManifestValidator.Validate(manifest);
if (!validation.IsValid)
{
    Console.Error.WriteLine("Asset manifest validation failed (Zero Procedural Placeholders & Provenance Gate):");
    foreach (string error in validation.Errors)
    {
        Console.Error.WriteLine($"  - {error}");
    }

    return 1;
}

string defaultDataDir = Path.GetFullPath(Path.Combine(
    AppContext.BaseDirectory,
    "..", "..", "..", "..", "..",
    "src", "Civitas.Rendering.Godot", "data"));

string? requestedStyle = null;
string? requestedOutput = null;

foreach (string arg in args)
{
    if (arg.StartsWith("--style=", StringComparison.OrdinalIgnoreCase))
    {
        requestedStyle = arg["--style=".Length..].Trim();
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

if (requestedStyle is null && requestedOutput is null)
{
    ExportBlueprint(
        TinyGladeStylizedProfile.Instance,
        Path.Combine(defaultDataDir, "showcase_5x5_wegC.json"),
        manifest);
    ExportBlueprint(
        MiniatureWorldsLeckerbissenProfile.Instance,
        Path.Combine(defaultDataDir, "showcase_5x5_leckerbissen.json"),
        manifest);
    return 0;
}

IGraphicStyleProfile? resolvedProfile = ResolveProfile(requestedStyle);
if (resolvedProfile is null)
{
    Console.Error.WriteLine($"Unknown style profile '{requestedStyle}'. Valid values: tinyglade, leckerbissen, sunlit-cartographic, painterly-pbr-fusion.");
    return 1;
}

string defaultFileName = ReferenceEquals(resolvedProfile, TinyGladeStylizedProfile.Instance)
    ? "showcase_5x5_wegC.json"
    : "showcase_5x5_leckerbissen.json";
string outputPath = requestedOutput ?? Path.Combine(defaultDataDir, defaultFileName);

ExportBlueprint(resolvedProfile, outputPath, manifest);
return 0;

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
    IGraphicStyleProfile profile,
    string outputPath,
    TileAssetDescriptor[] validatedManifest)
{
    WorldMapBlueprint blueprint = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(profile) with
    {
        AssetManifest = validatedManifest,
    };

    WorldBlueprintSerializer.WriteToFile(blueprint, outputPath);
    Console.WriteLine(
        $"Exported '{blueprint.Name}' ({blueprint.Width}x{blueprint.Height}, {blueprint.Tiles.Count} tiles, " +
        $"river={blueprint.RiverPath.Count}, assets={validatedManifest.Length}, style={blueprint.StyleProfile.Id}) -> {outputPath}");
}
