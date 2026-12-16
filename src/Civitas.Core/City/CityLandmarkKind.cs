namespace Civitas.Core.City;

/// <summary>
/// Unique civic, economic, scientific, or orbital landmark built on a <see cref="CityMap"/> hex tile.
/// </summary>
public enum CityLandmarkKind
{
    /// <summary>No landmark present.</summary>
    None = 0,

    /// <summary>Immutable central civic hub anchoring the city's road network.</summary>
    TownHall = 1,

    /// <summary>Grain storage landmark boosting Food production and urban population capacity.</summary>
    Granary = 2,

    /// <summary>Central bazaar boosting Credits and Commercial district output.</summary>
    Marketplace = 3,

    /// <summary>Civic garrison landmark contributing Materials and defensive readiness.</summary>
    Barracks = 4,

    /// <summary>Research institution boosting Credits and technological output.</summary>
    University = 5,

    /// <summary>Power generation station boosting Energy and Industrial district output.</summary>
    PowerPlant = 6,

    /// <summary>Orbital launch complex enabling planet-wide Spaceport status and space resource extraction.</summary>
    Spaceport = 7,

    /// <summary>Civic archive and scholar hall boosting Credits and Commercial district output.</summary>
    Library = 8,

    /// <summary>Artisan forge and workshop boosting Materials and Industrial district output.</summary>
    Workshop = 9,

    /// <summary>Fortified stone perimeter wall and gatehouse boosting city defense and Materials output.</summary>
    CityWall = 10,
}

/// <summary>
/// Extension helpers for <see cref="CityLandmarkKind"/>.
/// </summary>
public static class CityLandmarkKindExtensions
{
    /// <summary>
    /// Gets the human-readable display name for <paramref name="landmark"/>.
    /// </summary>
    public static string GetDisplayName(this CityLandmarkKind landmark) =>
        landmark switch
        {
            CityLandmarkKind.None => "None",
            CityLandmarkKind.TownHall => "Town Hall",
            CityLandmarkKind.Granary => "Granary",
            CityLandmarkKind.Marketplace => "Marketplace",
            CityLandmarkKind.Barracks => "Barracks",
            CityLandmarkKind.University => "University",
            CityLandmarkKind.PowerPlant => "Power Plant",
            CityLandmarkKind.Spaceport => "Spaceport",
            CityLandmarkKind.Library => "Library",
            CityLandmarkKind.Workshop => "Workshop",
            CityLandmarkKind.CityWall => "City Wall",
            _ => throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value."),
        };
}
