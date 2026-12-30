namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Immutable, engine-agnostic description of a single planet orbiting a star.
/// </summary>
public sealed record PlanetBodyBlueprint(
    string Id,
    string Name,
    PlanetKind Kind,
    float OrbitRadius,
    float OrbitSpeed,
    float InitialAngleDegrees,
    float Radius,
    bool HasRings,
    bool CanLand,
    string? SurfaceBlueprintId,
    string SummaryDe,
    string SummaryEn,
    IReadOnlyList<MoonBlueprint>? Moons = null);
