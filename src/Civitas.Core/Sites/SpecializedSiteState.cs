using Civitas.Core.World;

namespace Civitas.Core.Sites;

/// <summary>
/// Immutable, validated runtime snapshot of an established specialized site on a planetary hex tile.
/// </summary>
public sealed record SpecializedSiteState
{
    /// <summary>
    /// Initializes a validated <see cref="SpecializedSiteState"/>.
    /// </summary>
    public SpecializedSiteState(
        int id,
        SpecializedSiteKind kind,
        string ownerCivId,
        HexCoord position,
        string name,
        int foundedTurn,
        bool isConcealed,
        bool isRevealedToRivals = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(id, 1);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "SpecializedSiteKind must be a defined enum value.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(foundedTurn, 1);

        Id = id;
        Kind = kind;
        OwnerCivId = ownerCivId;
        Position = position;
        Name = name;
        FoundedTurn = foundedTurn;
        IsConcealed = isConcealed;
        IsRevealedToRivals = isRevealedToRivals;
    }

    /// <summary>Gets the unique positive site identifier within its <see cref="SpecializedSiteRegistry"/>.</summary>
    public int Id { get; init; }

    /// <summary>Gets the active <see cref="SpecializedSiteKind"/> of this site.</summary>
    public SpecializedSiteKind Kind { get; init; }

    /// <summary>Gets the owning civilization identifier.</summary>
    public string OwnerCivId { get; init; }

    /// <summary>Gets the canonical planetary hex coordinate hosting this site.</summary>
    public HexCoord Position { get; init; }

    /// <summary>Gets the display name of this site.</summary>
    public string Name { get; init; }

    /// <summary>Gets the 1-based turn number on which this site was established.</summary>
    public int FoundedTurn { get; init; }

    /// <summary>Gets whether this site operates under concealment (e.g., Area 51).</summary>
    public bool IsConcealed { get; init; }

    /// <summary>Gets whether a concealed site has been exposed to rival observation.</summary>
    public bool IsRevealedToRivals { get; init; }
}
