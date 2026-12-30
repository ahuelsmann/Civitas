using Civitas.Rendering.Contracts.Styles;
using Civitas.Rendering.Contracts.World;

string outputPath = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..", "..",
        "src", "Civitas.Rendering.Godot", "data", "showcase_5x5_leckerbissen.json"));

WorldMapBlueprint blueprint = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds(
    MiniatureWorldsLeckerbissenProfile.Instance);

WorldBlueprintSerializer.WriteToFile(blueprint, outputPath);
Console.WriteLine($"Exported '{blueprint.Name}' ({blueprint.Width}x{blueprint.Height}, {blueprint.Tiles.Count} tiles, river={blueprint.RiverPath.Count}, style={blueprint.StyleProfile.Id}) -> {outputPath}");
