using Civitas.Rendering.Contracts.Hex;

namespace Civitas.Rendering.Contracts.World;

/// <summary>
/// Engine-agnostic visual blueprint for a single hex tile.
/// </summary>
public sealed record HexTileBlueprint(
    HexCoord Coord,
    BiomeKind Biome,
    ElevationTier Elevation,
    ResourceKind Resource,
    bool HasRiver,
    int HumanStructureCount,
    float HeightOffset,
    float RotationDegrees,
    string? ArchetypeId = null);
