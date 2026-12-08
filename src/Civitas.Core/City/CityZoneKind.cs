namespace Civitas.Core.City;

/// <summary>
/// Urban zoning classification assigned to an open hex tile inside a <see cref="CityMap"/>.
/// </summary>
public enum CityZoneKind
{
    /// <summary>Unzoned land.</summary>
    None = 0,

    /// <summary>Green residential zone supporting population growth and Food output.</summary>
    Residential = 1,

    /// <summary>Blue commercial zone generating Credits and trade output.</summary>
    Commercial = 2,

    /// <summary>Yellow industrial zone generating Materials output.</summary>
    Industrial = 3,
}

/// <summary>
/// Extension helpers for <see cref="CityZoneKind"/>.
/// </summary>
public static class CityZoneKindExtensions
{
    /// <summary>
    /// Gets the human-readable display name for <paramref name="zone"/>.
    /// </summary>
    public static string GetDisplayName(this CityZoneKind zone) =>
        zone switch
        {
            CityZoneKind.None => "Unzoned",
            CityZoneKind.Residential => "Residential",
            CityZoneKind.Commercial => "Commercial",
            CityZoneKind.Industrial => "Industrial",
            _ => throw new ArgumentOutOfRangeException(nameof(zone), zone, "CityZoneKind must be a defined enum value."),
        };
}
