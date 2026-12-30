using Civitas.Rendering.Contracts.Assets;
using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

/// <summary>
/// Complete engine-agnostic 4X world blueprint consumable by any renderer (Godot, Blender, web).
/// </summary>
public sealed record WorldMapBlueprint(
    string Name,
    int Width,
    int Height,
    int Seed,
    ScaleMode ScaleMode,
    GraphicStyleProfileSnapshot StyleProfile,
    IReadOnlyList<HexTileBlueprint> Tiles,
    IReadOnlyList<HexCoord> RiverPath,
    int SchemaVersion = WorldMapBlueprint.CurrentSchemaVersion,
    IReadOnlyList<TileAssetDescriptor>? AssetManifest = null,
    IReadOnlyList<IReadOnlyList<HexCoord>>? TributaryRivers = null,
    string? HeightmapFile = null,
    string? CoastSdfFile = null)
{
    public const int CurrentSchemaVersion = 1;
}
