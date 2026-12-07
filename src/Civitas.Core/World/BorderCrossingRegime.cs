namespace Civitas.Core.World;

/// <summary>
/// Defines the transit and customs policy enforced at a <see cref="BorderTileKind.BorderCrossing"/> tile.
/// </summary>
public enum BorderCrossingRegime
{
    /// <summary>
    /// Unimpeded movement for authorized civilian, trade, and treaty traffic.
    /// </summary>
    Open = 0,

    /// <summary>
    /// Controlled transit with customs inspection, tariffs, and trade accounting.
    /// </summary>
    Customs = 1,

    /// <summary>
    /// Strictly limited passage requiring explicit diplomatic permits or military clearance.
    /// </summary>
    Restricted = 2,

    /// <summary>
    /// Sealed checkpoint blocking all overt cross-border transit.
    /// </summary>
    Closed = 3,
}
