namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Immutable, engine-agnostic description of a natural moon orbiting a planet.
/// </summary>
public sealed record MoonBlueprint(
    string Id,
    string Name,
    PlanetKind Kind,
    float OrbitRadius,
    float OrbitSpeed,
    float InitialAngleDegrees,
    float Radius,
    string SummaryDe,
    string SummaryEn,
    bool CanLand = false,
    string? SurfaceBlueprintId = null);
