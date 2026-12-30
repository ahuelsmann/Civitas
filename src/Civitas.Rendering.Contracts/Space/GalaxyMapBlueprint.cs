namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Top-level engine-agnostic galaxy blueprint shared by the .NET core and Godot 4.7 Forward+ host.
/// </summary>
public sealed record GalaxyMapBlueprint(
    string Name,
    int Seed,
    float GalaxyRadius,
    string DefaultSystemId,
    IReadOnlyList<StarSystemBlueprint> Systems,
    IReadOnlyList<StarLaneBlueprint> StarLanes,
    string SchemaVersion = "1.0.0");
