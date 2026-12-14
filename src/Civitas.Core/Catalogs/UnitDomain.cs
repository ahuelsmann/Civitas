namespace Civitas.Core.Catalogs;

/// <summary>
/// Operational movement and combat domain for a cataloged <see cref="UnitDefinition"/>.
/// </summary>
public enum UnitDomain
{
    /// <summary>Surface terrestrial unit operating on passable land tiles.</summary>
    Land = 0,

    /// <summary>Maritime vessel operating on coastal and deep ocean water tiles.</summary>
    Naval = 1,

    /// <summary>Atmospheric aircraft or unmanned aerial vehicle operating across terrain.</summary>
    Air = 2,

    /// <summary>Orbital and deep-space craft operating on Star System and Galaxy scales.</summary>
    Space = 3,
}
