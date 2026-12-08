namespace Civitas.Core.Generation;

/// <summary>
/// Celestial and spatial hex occupants across <c>StarSystem</c> and <c>Galaxy</c> maps.
/// </summary>
public enum SpaceObjectKind
{
    Empty = 0,
    Sun = 1,
    Earth = 2,
    Moon = 3,
    Planet = 4,
    AsteroidBelt = 5,
    Nebula = 6,
    JumpGate = 7,
    StarSystem = 8,
}
