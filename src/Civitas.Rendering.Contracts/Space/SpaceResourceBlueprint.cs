namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Immutable, engine-agnostic description of a clickable 3D strategic space resource node
/// orbiting inside a star system.
/// </summary>
public sealed record SpaceResourceBlueprint(
    string Id,
    SpaceResourceKind Kind,
    string NameDe,
    string NameEn,
    string CategoryDe,
    string CategoryEn,
    float OrbitRadius,
    float OrbitSpeed,
    float InitialAngleDegrees,
    float OrbitInclination,
    int StrategicYield,
    int ResearchYield,
    int EnergyYield,
    string DescriptionDe,
    string DescriptionEn);
