using Civitas.Rendering.Contracts.World;

namespace Civitas.Rendering.Contracts.Catalog;

/// <summary>
/// Engine-agnostic definition of a single natural landscape archetype, scaling cleanly to 1,000+ entries.
/// </summary>
public sealed record LandscapeArchetypeDefinition(
    string Id,
    string DisplayNameDe,
    string DisplayNameEn,
    string ClimateZone,
    BiomeKind BaseBiomeFallback,
    ElevationTier Elevation,
    string SoilTintHex,
    bool IsForestOrJungle,
    IReadOnlyList<LandscapePropRule> PropRules,
    IReadOnlyList<ResourceKind> PreferredResources);
