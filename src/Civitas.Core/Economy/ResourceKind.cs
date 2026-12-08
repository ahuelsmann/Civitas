namespace Civitas.Core.Economy;

/// <summary>
/// Streamlined strategic resource types spanning planetary and space scales without multi-step production chains.
/// </summary>
public enum ResourceKind
{
    /// <summary>
    /// Planetary food supporting settlement growth and population sustenance.
    /// </summary>
    Food = 0,

    /// <summary>
    /// Planetary construction materials and metals for cities, roads, borders, crossings, and spaceports.
    /// </summary>
    Materials = 1,

    /// <summary>
    /// Planetary energy and fuel powering infrastructure, vehicles, and early spaceflight.
    /// </summary>
    Energy = 2,

    /// <summary>
    /// State treasury credits collected via settlements and border crossing customs tariffs.
    /// </summary>
    Credits = 3,

    /// <summary>
    /// Rare spaceborne metals mined from asteroid belts and outer worlds for starships and jump gates.
    /// </summary>
    SpaceMetals = 4,

    /// <summary>
    /// Fusion fuel (such as Helium-3) harvested on moons for space fleets and interstellar drives.
    /// </summary>
    FusionFuel = 5,

    /// <summary>
    /// Rare exotic matter discovered in distant deep-space sectors for jump gates and top-tier projects.
    /// </summary>
    Exotics = 6,
}

/// <summary>
/// Domain metadata and layer classification helpers for <see cref="ResourceKind"/>.
/// </summary>
public static class ResourceKindExtensions
{
    /// <summary>
    /// Gets the ordered list of all defined <see cref="ResourceKind"/> values.
    /// </summary>
    public static IReadOnlyList<ResourceKind> All { get; } =
    [
        ResourceKind.Food,
        ResourceKind.Materials,
        ResourceKind.Energy,
        ResourceKind.Credits,
        ResourceKind.SpaceMetals,
        ResourceKind.FusionFuel,
        ResourceKind.Exotics,
    ];

    /// <summary>
    /// Returns the <see cref="ResourceLayer"/> (<see cref="ResourceLayer.Planet"/> or <see cref="ResourceLayer.Space"/>)
    /// to which <paramref name="kind"/> belongs.
    /// </summary>
    public static ResourceLayer GetLayer(this ResourceKind kind) =>
        kind switch
        {
            ResourceKind.Food or ResourceKind.Materials or ResourceKind.Energy or ResourceKind.Credits => ResourceLayer.Planet,
            ResourceKind.SpaceMetals or ResourceKind.FusionFuel or ResourceKind.Exotics => ResourceLayer.Space,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value."),
        };

    /// <summary>
    /// Returns whether <paramref name="kind"/> is a planetary surface resource.
    /// </summary>
    public static bool IsPlanetary(this ResourceKind kind) =>
        kind.GetLayer() == ResourceLayer.Planet;

    /// <summary>
    /// Returns whether <paramref name="kind"/> is a space or galactic resource.
    /// </summary>
    public static bool IsSpace(this ResourceKind kind) =>
        kind.GetLayer() == ResourceLayer.Space;

    /// <summary>
    /// Returns a human-readable display label for <paramref name="kind"/>.
    /// </summary>
    public static string GetDisplayName(this ResourceKind kind) =>
        kind switch
        {
            ResourceKind.Food => "Food",
            ResourceKind.Materials => "Materials",
            ResourceKind.Energy => "Energy",
            ResourceKind.Credits => "Credits",
            ResourceKind.SpaceMetals => "Space Metals",
            ResourceKind.FusionFuel => "Fusion Fuel",
            ResourceKind.Exotics => "Exotics",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value."),
        };
}
