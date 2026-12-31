using Civitas.Rendering.Contracts.Assets;
using Civitas.Rendering.Contracts.Catalog;
using Civitas.Rendering.Contracts.Space;
using Civitas.Rendering.Contracts.Styles;
using Civitas.Rendering.Contracts.World;

TileAssetDescriptor[] manifest5x5 = ShowcaseAssetManifest.CreateCanonical5x5();
TileAssetDescriptor[] manifest12x12 = ShowcaseAssetManifest.CreateCanonical12x12();
TileAssetDescriptor[] manifest24x24Earth = ShowcaseAssetManifest.CreateCanonical24x24Earth();
TileAssetDescriptor[] manifest32x32Earth = ShowcaseAssetManifest.CreateCanonical32x32Earth();
TileAssetDescriptor[] manifest40x40Earth = ShowcaseAssetManifest.CreateCanonical40x40Earth();
TileAssetDescriptor[] manifest24x24Kepler = ShowcaseAssetManifest.CreateCanonical24x24Kepler();
TileAssetDescriptor[] manifest24x24Mars = ShowcaseAssetManifest.CreateCanonical24x24Mars();
TileAssetDescriptor[] manifest12x12Moon = ShowcaseAssetManifest.CreateCanonical12x12Moon();
TileAssetDescriptor[] manifest12x12Europa = ShowcaseAssetManifest.CreateCanonical12x12Europa();
TileAssetDescriptor[] manifest12x12Titan = ShowcaseAssetManifest.CreateCanonical12x12Titan();

if (!ValidateManifest("5x5", manifest5x5) ||
    !ValidateManifest("12x12", manifest12x12) ||
    !ValidateManifest("24x24-earth", manifest24x24Earth) ||
    !ValidateManifest("32x32-earth", manifest32x32Earth) ||
    !ValidateManifest("40x40-earth", manifest40x40Earth) ||
    !ValidateManifest("24x24-kepler", manifest24x24Kepler) ||
    !ValidateManifest("24x24-mars", manifest24x24Mars) ||
    !ValidateManifest("12x12-moon", manifest12x12Moon) ||
    !ValidateManifest("12x12-europa", manifest12x12Europa) ||
    !ValidateManifest("12x12-titan", manifest12x12Titan))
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
        WorldBlueprintGenerator.CreateShowcase40x40GrandContinent(TinyGladeStylizedProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_40x40_wegC.json"),
        manifest40x40Earth,
        heightmapFile: "data/terrain_heightmap_40x40_earth.bin",
        coastSdfFile: "data/coast_sdf_40x40_earth.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase40x40GrandContinent(MiniatureWorldsLeckerbissenProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_40x40_leckerbissen.json"),
        manifest40x40Earth,
        heightmapFile: "data/terrain_heightmap_40x40_earth.bin",
        coastSdfFile: "data/coast_sdf_40x40_earth.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase32x32MiniatureWorlds(TinyGladeStylizedProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_32x32_wegC.json"),
        manifest32x32Earth,
        heightmapFile: "data/terrain_heightmap_32x32_earth.bin",
        coastSdfFile: "data/coast_sdf_32x32_earth.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase32x32MiniatureWorlds(MiniatureWorldsLeckerbissenProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_32x32_leckerbissen.json"),
        manifest32x32Earth,
        heightmapFile: "data/terrain_heightmap_32x32_earth.bin",
        coastSdfFile: "data/coast_sdf_32x32_earth.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase24x24MiniatureWorlds(TinyGladeStylizedProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_24x24_wegC.json"),
        manifest24x24Earth,
        heightmapFile: "data/terrain_heightmap_24x24_earth.bin",
        coastSdfFile: "data/coast_sdf_24x24_earth.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase24x24Exoplanet(ExoplanetWegCProfile.Instance),
        Path.Combine(defaultDataDir, "exoplanet_24x24_wegC.json"),
        manifest24x24Kepler,
        heightmapFile: "data/terrain_heightmap_24x24_kepler.bin",
        coastSdfFile: "data/coast_sdf_24x24_kepler.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase24x24Mars(MarsWegCProfile.Instance),
        Path.Combine(defaultDataDir, "mars_24x24_wegC.json"),
        manifest24x24Mars,
        heightmapFile: "data/terrain_heightmap_24x24_mars.bin",
        coastSdfFile: "data/coast_sdf_24x24_mars.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12Moon(MoonWegCProfile.Instance),
        Path.Combine(defaultDataDir, "moon_12x12_wegC.json"),
        manifest12x12Moon,
        heightmapFile: "data/terrain_heightmap_12x12_moon.bin",
        coastSdfFile: "data/coast_sdf_12x12_moon.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12Europa(EuropaWegCProfile.Instance),
        Path.Combine(defaultDataDir, "europa_12x12_wegC.json"),
        manifest12x12Europa,
        heightmapFile: "data/terrain_heightmap_12x12_moon.bin",
        coastSdfFile: "data/coast_sdf_12x12_moon.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12Titan(TitanWegCProfile.Instance),
        Path.Combine(defaultDataDir, "titan_12x12_wegC.json"),
        manifest12x12Titan,
        heightmapFile: "data/terrain_heightmap_12x12.bin",
        coastSdfFile: "data/coast_sdf_12x12.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase24x24MiniatureWorlds(MiniatureWorldsLeckerbissenProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_24x24_leckerbissen.json"),
        manifest24x24Earth,
        heightmapFile: "data/terrain_heightmap_24x24_earth.bin",
        coastSdfFile: "data/coast_sdf_24x24_earth.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds(TinyGladeStylizedProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_12x12_wegC.json"),
        manifest12x12,
        heightmapFile: "data/terrain_heightmap_12x12.bin",
        coastSdfFile: "data/coast_sdf_12x12.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds(ExoplanetWegCProfile.Instance) with
        {
            Name = "Kepler-442b — 12x12 Exoplanet (Weg C)",
        },
        Path.Combine(defaultDataDir, "exoplanet_12x12_wegC.json"),
        manifest12x12,
        heightmapFile: "data/terrain_heightmap_12x12.bin",
        coastSdfFile: "data/coast_sdf_12x12.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds(MiniatureWorldsLeckerbissenProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_12x12_leckerbissen.json"),
        manifest12x12,
        heightmapFile: "data/terrain_heightmap_12x12.bin",
        coastSdfFile: "data/coast_sdf_12x12.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(TinyGladeStylizedProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_5x5_wegC.json"),
        manifest5x5,
        heightmapFile: "data/terrain_heightmap.bin",
        coastSdfFile: "data/coast_sdf.bin");
    ExportBlueprint(
        WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(MiniatureWorldsLeckerbissenProfile.Instance),
        Path.Combine(defaultDataDir, "showcase_5x5_leckerbissen.json"),
        manifest5x5,
        heightmapFile: "data/terrain_heightmap.bin",
        coastSdfFile: "data/coast_sdf.bin");

    GalaxyMapBlueprint galaxy = GalaxyBlueprintGenerator.CreateCanonicalCivitasGalaxy();
    string galaxyPath = Path.Combine(defaultDataDir, "galaxy_blueprint.json");
    GalaxyBlueprintSerializer.WriteToFile(galaxy, galaxyPath);
    Console.WriteLine(
        $"Exported '{galaxy.Name}' ({galaxy.Systems.Count} nodes, {galaxy.StarLanes.Count} star lanes) -> {galaxyPath}");

    IReadOnlyList<string> catalogErrors = LandscapeArchetypeCatalog.ValidateAgainstManifest(manifest32x32Earth);
    if (catalogErrors.Count > 0)
    {
        Console.Error.WriteLine("LandscapeArchetypeCatalog validation failed:");
        foreach (string err in catalogErrors)
        {
            Console.Error.WriteLine($"  - {err}");
        }

        return 1;
    }

    string catalogPath = Path.Combine(defaultDataDir, "landscape_archetypes.json");
    LandscapeArchetypeCatalog.WriteToFile(catalogPath);
    Console.WriteLine(
        $"Exported LandscapeArchetypeCatalog ({LandscapeArchetypeCatalog.All.Count} validated archetypes) -> {catalogPath}");
    return 0;
}

IGraphicStyleProfile? resolvedProfile = ResolveProfile(requestedStyle);
if (resolvedProfile is null)
{
    Console.Error.WriteLine($"Unknown style profile '{requestedStyle}'. Valid values: tinyglade, leckerbissen, sunlit-cartographic, painterly-pbr-fusion.");
    return 1;
}

bool use5x5 = string.Equals(requestedSize, "5x5", StringComparison.OrdinalIgnoreCase);
bool use12x12 = string.Equals(requestedSize, "12x12", StringComparison.OrdinalIgnoreCase);
string styleSuffix = ReferenceEquals(resolvedProfile, TinyGladeStylizedProfile.Instance) ? "wegC" : "leckerbissen";
string sizePrefix = use5x5 ? "5x5" : (use12x12 ? "12x12" : "24x24");
string outputPath = requestedOutput ?? Path.Combine(defaultDataDir, $"showcase_{sizePrefix}_{styleSuffix}.json");

WorldMapBlueprint bp = use5x5
    ? WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(resolvedProfile)
    : (use12x12
        ? WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds(resolvedProfile)
        : WorldBlueprintGenerator.CreateShowcase24x24MiniatureWorlds(resolvedProfile));
TileAssetDescriptor[] selectedManifest = use5x5 ? manifest5x5 : (use12x12 ? manifest12x12 : manifest24x24Earth);
string hmFile = use5x5 ? "data/terrain_heightmap.bin" : (use12x12 ? "data/terrain_heightmap_12x12.bin" : "data/terrain_heightmap_24x24_earth.bin");
string sdfFile = use5x5 ? "data/coast_sdf.bin" : (use12x12 ? "data/coast_sdf_12x12.bin" : "data/coast_sdf_24x24_earth.bin");
ExportBlueprint(bp, outputPath, selectedManifest, hmFile, sdfFile);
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
    TileAssetDescriptor[] validatedManifest,
    string heightmapFile,
    string coastSdfFile)
{
    WorldMapBlueprint enriched = blueprint with
    {
        AssetManifest = validatedManifest,
        HeightmapFile = heightmapFile,
        CoastSdfFile = coastSdfFile,
    };

    WorldBlueprintSerializer.WriteToFile(enriched, outputPath);
    Console.WriteLine(
        $"Exported '{enriched.Name}' ({enriched.Width}x{enriched.Height}, {enriched.Tiles.Count} tiles, " +
        $"river={enriched.RiverPath.Count}, tributaries={enriched.TributaryRivers?.Count ?? 0}, " +
        $"assets={validatedManifest.Length}, style={enriched.StyleProfile.Id}, hm={heightmapFile}) -> {outputPath}");
}
