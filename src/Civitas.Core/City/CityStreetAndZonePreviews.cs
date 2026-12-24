using Civitas.Core.Economy;
using Civitas.Core.World;

namespace Civitas.Core.City;

/// <summary>
/// Immutable preview of a connected city street segment before confirmation.
/// </summary>
public sealed class CityRoadPreview
{
    internal CityRoadPreview(
        HexCoord startCoord,
        HexCoord endCoord,
        IReadOnlyList<HexCoord> pathCoords,
        IReadOnlyList<HexCoord> plannedCoords,
        IReadOnlyList<HexCoord> existingRoadCoords,
        IReadOnlyList<HexCoord> blockedCoords,
        ResourceYield totalCost,
        bool canAfford,
        bool formsJunction,
        bool connectsToTownHall)
    {
        StartCoord = startCoord;
        EndCoord = endCoord;
        PathCoords = pathCoords;
        PlannedCoords = plannedCoords;
        ExistingRoadCoords = existingRoadCoords;
        BlockedCoords = blockedCoords;
        TotalCost = totalCost;
        CanAfford = canAfford;
        FormsJunction = formsJunction;
        ConnectsToTownHall = connectsToTownHall;
    }

    /// <summary>Gets the starting hex coordinate of the road segment.</summary>
    public HexCoord StartCoord { get; }

    /// <summary>Gets the ending hex coordinate of the road segment.</summary>
    public HexCoord EndCoord { get; }

    /// <summary>Gets the full ordered connected hex path from start to end.</summary>
    public IReadOnlyList<HexCoord> PathCoords { get; }

    /// <summary>Gets the open hexes in <see cref="PathCoords"/> that will be newly paved on confirmation.</summary>
    public IReadOnlyList<HexCoord> PlannedCoords { get; }

    /// <summary>Gets the already-paved road hexes traversed or connected along <see cref="PathCoords"/>.</summary>
    public IReadOnlyList<HexCoord> ExistingRoadCoords { get; }

    /// <summary>Gets invalid, occupied, or non-adjoining hexes that prevented or constrained the preview.</summary>
    public IReadOnlyList<HexCoord> BlockedCoords { get; }

    /// <summary>Gets the total resource cost required to pave <see cref="PlannedCoords"/>.</summary>
    public ResourceYield TotalCost { get; }

    /// <summary>Gets whether the evaluated stockpile can afford <see cref="TotalCost"/>.</summary>
    public bool CanAfford { get; }

    /// <summary>Gets whether confirming this road segment creates or extends a 3-way (or larger) road junction.</summary>
    public bool FormsJunction { get; }

    /// <summary>Gets whether this road segment connects to the central Town Hall road network.</summary>
    public bool ConnectsToTownHall { get; }

    /// <summary>Gets whether the preview defines a valid non-empty connected road placement.</summary>
    public bool IsValid => PlannedCoords.Count > 0 && BlockedCoords.Count == 0;

    /// <summary>Gets whether the preview is both valid and affordable to confirm.</summary>
    public bool CanConfirm => IsValid && CanAfford;
}

/// <summary>
/// Immutable preview of a contiguous city district zoning parcel before confirmation.
/// </summary>
public sealed class CityZonePreview
{
    internal CityZonePreview(
        CityZoneKind zone,
        HexCoord anchorCoord,
        HexCoord cornerCoord,
        IReadOnlyList<HexCoord> plannedCoords,
        IReadOnlyList<HexCoord> blockedCoords,
        IReadOnlyList<HexCoord> connectedToRoadCoords,
        IReadOnlyList<HexCoord> unconnectedCoords,
        ResourceYield totalCost,
        bool canAfford,
        bool isValid)
    {
        Zone = zone;
        AnchorCoord = anchorCoord;
        CornerCoord = cornerCoord;
        PlannedCoords = plannedCoords;
        BlockedCoords = blockedCoords;
        ConnectedToRoadCoords = connectedToRoadCoords;
        UnconnectedCoords = unconnectedCoords;
        TotalCost = totalCost;
        CanAfford = canAfford;
        IsValid = isValid;
    }

    /// <summary>Gets the district <see cref="CityZoneKind"/> being previewed.</summary>
    public CityZoneKind Zone { get; }

    /// <summary>Gets the anchor hex coordinate of the parcel selection.</summary>
    public HexCoord AnchorCoord { get; }

    /// <summary>Gets the opposite corner hex coordinate of the parcel selection.</summary>
    public HexCoord CornerCoord { get; }

    /// <summary>Gets the contiguous open hexes that will be zoned on confirmation.</summary>
    public IReadOnlyList<HexCoord> PlannedCoords { get; }

    /// <summary>Gets occupied, out-of-bounds, or non-adjoining hexes excluded or rejected by the preview.</summary>
    public IReadOnlyList<HexCoord> BlockedCoords { get; }

    /// <summary>Gets the subset of <see cref="PlannedCoords"/> connected to the Town Hall road network.</summary>
    public IReadOnlyList<HexCoord> ConnectedToRoadCoords { get; }

    /// <summary>Gets the subset of <see cref="PlannedCoords"/> currently lacking a road link.</summary>
    public IReadOnlyList<HexCoord> UnconnectedCoords { get; }

    /// <summary>Gets the total resource cost required to zone <see cref="PlannedCoords"/>.</summary>
    public ResourceYield TotalCost { get; }

    /// <summary>Gets whether the evaluated stockpile can afford <see cref="TotalCost"/>.</summary>
    public bool CanAfford { get; }

    /// <summary>Gets whether the preview defines a valid contiguous parcel placement.</summary>
    public bool IsValid { get; }

    /// <summary>Gets whether the preview is both valid and affordable to confirm.</summary>
    public bool CanConfirm => IsValid && CanAfford;
}
