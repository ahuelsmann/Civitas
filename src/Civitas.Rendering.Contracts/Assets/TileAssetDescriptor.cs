using Civitas.Rendering.Contracts.World;

namespace Civitas.Rendering.Contracts.Assets;

/// <summary>
/// Descriptor for a registered biome visual asset (.glb mesh or .png texture).
/// </summary>
public sealed record TileAssetDescriptor(
    string AssetId,
    BiomeKind Biome,
    string RelativePath,
    AssetProvenance Provenance,
    bool IsProceduralPlaceholder = false);
