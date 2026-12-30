namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Immutable, engine-agnostic description of a star system or wormhole node in the galaxy.
/// </summary>
public sealed record StarSystemBlueprint(
    string Id,
    string Name,
    StarSpectralKind SpectralKind,
    float GalaxyX,
    float GalaxyY,
    float GalaxyZ,
    float StarRadius,
    string RingAccent,
    string DescriptionDe,
    string DescriptionEn,
    IReadOnlyList<PlanetBodyBlueprint> Planets);
