using Civitas.Core.World;

namespace Civitas.Core.Space;

/// <summary>
/// Immutable state snapshot of a spaceborne unit operating in <see cref="MapScale.StarSystem"/>
/// or <see cref="MapScale.Galaxy"/>.
/// </summary>
public sealed record SpaceUnitState
{
    /// <summary>
    /// Default civilization identifier assigned to player-controlled spacecraft.
    /// </summary>
    public const string DefaultPlayerCivId = "player";

    /// <summary>
    /// Initializes a validated <see cref="SpaceUnitState"/>.
    /// </summary>
    public SpaceUnitState(
        int id,
        SpaceUnitKind kind,
        string ownerCivId,
        HexCoord position,
        int movementPoints,
        int maxMovementPoints,
        int visionRadius,
        MapScale scale,
        bool autoExplore = false,
        bool isDeployed = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(id, 1);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "SpaceUnitKind must be a defined enum value.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMovementPoints, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(movementPoints);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(movementPoints, maxMovementPoints);
        ArgumentOutOfRangeException.ThrowIfNegative(visionRadius);

        if (scale is not (MapScale.StarSystem or MapScale.Galaxy))
        {
            throw new ArgumentOutOfRangeException(
                nameof(scale),
                scale,
                "SpaceUnitState Scale must be MapScale.StarSystem or MapScale.Galaxy.");
        }

        Id = id;
        Kind = kind;
        OwnerCivId = ownerCivId;
        Position = position;
        MovementPoints = movementPoints;
        MaxMovementPoints = maxMovementPoints;
        VisionRadius = visionRadius;
        Scale = scale;
        AutoExplore = autoExplore && !isDeployed;
        IsDeployed = isDeployed;
    }

    /// <summary>Gets the unique unit identifier within its theater session.</summary>
    public int Id { get; }

    /// <summary>Gets the spacecraft archetype.</summary>
    public SpaceUnitKind Kind { get; }

    /// <summary>Gets the owning civilization identifier.</summary>
    public string OwnerCivId { get; }

    /// <summary>Gets the current canonical hex coordinate in <see cref="Scale"/>.</summary>
    public HexCoord Position { get; }

    /// <summary>Gets the remaining movement points in the current turn.</summary>
    public int MovementPoints { get; }

    /// <summary>Gets the maximum movement points restored each turn.</summary>
    public int MaxMovementPoints { get; }

    /// <summary>Gets the Fog-of-War sensor vision radius revealed on spawn and each step.</summary>
    public int VisionRadius { get; }

    /// <summary>Gets the theater scale (<see cref="MapScale.StarSystem"/> or <see cref="MapScale.Galaxy"/>).</summary>
    public MapScale Scale { get; }

    /// <summary>Gets whether this unit automatically explores toward the nearest Fog frontier on turn end.</summary>
    public bool AutoExplore { get; }

    /// <summary>Gets whether this unit has been deployed as a stationary orbital beacon (such as <see cref="SpaceUnitKind.SensorBuoy"/>).</summary>
    public bool IsDeployed { get; }

    /// <summary>
    /// Returns a copy of this unit moved to <paramref name="position"/> with <paramref name="movementPoints"/> remaining.
    /// </summary>
    public SpaceUnitState WithPositionAndMovement(HexCoord position, int movementPoints) =>
        new(Id, Kind, OwnerCivId, position, movementPoints, MaxMovementPoints, VisionRadius, Scale, AutoExplore, IsDeployed);

    /// <summary>
    /// Returns a copy of this unit with full movement points restored (remaining at 0 while <see cref="IsDeployed"/>).
    /// </summary>
    public SpaceUnitState WithRestoredMovement() =>
        new(Id, Kind, OwnerCivId, Position, IsDeployed ? 0 : MaxMovementPoints, MaxMovementPoints, VisionRadius, Scale, AutoExplore, IsDeployed);

    /// <summary>
    /// Returns a copy of this unit with <see cref="AutoExplore"/> set to <paramref name="enabled"/>.
    /// </summary>
    public SpaceUnitState WithAutoExplore(bool enabled) =>
        new(Id, Kind, OwnerCivId, Position, MovementPoints, MaxMovementPoints, VisionRadius, Scale, enabled, IsDeployed);

    /// <summary>
    /// Returns a deployed stationary copy of this unit with expanded sensor vision (<c>max(VisionRadius + 2, 6)</c>).
    /// </summary>
    public SpaceUnitState WithDeployed() =>
        new(Id, Kind, OwnerCivId, Position, movementPoints: 0, MaxMovementPoints, Math.Max(VisionRadius + 2, 6), Scale, autoExplore: false, isDeployed: true);

    /// <summary>
    /// Returns a copy of this unit transferred to <paramref name="newId"/>, <paramref name="newScale"/>, and <paramref name="newPosition"/>.
    /// </summary>
    public SpaceUnitState WithTransfer(int newId, MapScale newScale, HexCoord newPosition, int? movementPoints = null) =>
        new(
            newId,
            Kind,
            OwnerCivId,
            newPosition,
            IsDeployed ? 0 : (movementPoints ?? MaxMovementPoints),
            MaxMovementPoints,
            VisionRadius,
            newScale,
            AutoExplore,
            IsDeployed);
}
