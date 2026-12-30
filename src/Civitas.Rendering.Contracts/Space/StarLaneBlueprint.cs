namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Directed or undirected star-lane connection between two star systems in the galaxy map.
/// </summary>
public sealed record StarLaneBlueprint(
    string FromSystemId,
    string ToSystemId,
    bool IsWormholeLink,
    string AccentColor);
