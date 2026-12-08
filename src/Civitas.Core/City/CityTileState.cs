using Civitas.Core.World;

namespace Civitas.Core.City;

/// <summary>
/// Immutable, domain-validated state of a single hex tile inside a <see cref="CityMap"/>.
/// </summary>
public readonly record struct CityTileState
{
    /// <summary>
    /// Maximum development level achievable by a road-connected city zone (<c>0..3</c>).
    /// </summary>
    public const int MaxDevelopmentLevel = 3;

    /// <summary>
    /// Initializes a validated <see cref="CityTileState"/>.
    /// </summary>
    public CityTileState(
        HexCoord coord,
        bool hasRoad = false,
        CityZoneKind zone = CityZoneKind.None,
        CityLandmarkKind landmark = CityLandmarkKind.None,
        int developmentLevel = 0)
    {
        if (!Enum.IsDefined(zone))
        {
            throw new ArgumentOutOfRangeException(nameof(zone), zone, "CityZoneKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (developmentLevel is < 0 or > MaxDevelopmentLevel)
        {
            throw new ArgumentOutOfRangeException(
                nameof(developmentLevel),
                developmentLevel,
                $"DevelopmentLevel must be between 0 and {MaxDevelopmentLevel}.");
        }

        if (zone != CityZoneKind.None && landmark != CityLandmarkKind.None)
        {
            throw new ArgumentException("A city tile cannot hold both a zone and a landmark.", nameof(landmark));
        }

        if (zone != CityZoneKind.None && hasRoad)
        {
            throw new ArgumentException("A city tile cannot hold both a road and a zone.", nameof(hasRoad));
        }

        if (landmark != CityLandmarkKind.None && developmentLevel != 0)
        {
            throw new ArgumentException("Landmark tiles must have DevelopmentLevel 0.", nameof(developmentLevel));
        }

        if (landmark == CityLandmarkKind.None && zone == CityZoneKind.None && developmentLevel != 0)
        {
            throw new ArgumentException("Unzoned tiles must have DevelopmentLevel 0.", nameof(developmentLevel));
        }

        if (landmark is not CityLandmarkKind.None and not CityLandmarkKind.TownHall && hasRoad)
        {
            throw new ArgumentException("Non-TownHall landmarks cannot share a tile with a road.", nameof(hasRoad));
        }

        Coord = coord;
        HasRoad = hasRoad;
        Zone = zone;
        Landmark = landmark;
        DevelopmentLevel = developmentLevel;
    }

    /// <summary>Gets the local city hex coordinate of this tile.</summary>
    public HexCoord Coord { get; }

    /// <summary>Gets whether this tile carries a road segment (or the central Town Hall road hub).</summary>
    public bool HasRoad { get; }

    /// <summary>Gets the assigned <see cref="CityZoneKind"/>, or <see cref="CityZoneKind.None"/>.</summary>
    public CityZoneKind Zone { get; }

    /// <summary>Gets the built <see cref="CityLandmarkKind"/>, or <see cref="CityLandmarkKind.None"/>.</summary>
    public CityLandmarkKind Landmark { get; }

    /// <summary>Gets the current zone development density level (<c>0..3</c>).</summary>
    public int DevelopmentLevel { get; }

    /// <summary>Gets whether this tile is open and unoccupied by roads, zones, or landmarks.</summary>
    public bool IsEmpty => !HasRoad && Zone == CityZoneKind.None && Landmark == CityLandmarkKind.None;

    internal CityTileState WithDevelopmentLevel(int nextLevel) =>
        new(Coord, HasRoad, Zone, Landmark, nextLevel);
}
