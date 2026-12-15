using Civitas.Core.Economy;

namespace Civitas.Core.Space;

/// <summary>
/// Player-controlled spacecraft archetypes operating across <c>StarSystem</c> and <c>Galaxy</c> scales.
/// </summary>
public enum SpaceUnitKind
{
    /// <summary>Fast orbital and deep-space reconnaissance probe with extended sensor radius.</summary>
    SpaceProbe = 0,

    /// <summary>Interplanetary and interstellar colony vessel capable of founding planetary outposts.</summary>
    ColonyShip = 1,

    /// <summary>Logistics vessel supporting interplanetary resource freighter operations.</summary>
    Freighter = 2,

    /// <summary>Deployable stationary orbital/deep-space sensor beacon expanding Fog-of-War early warning coverage.</summary>
    SensorBuoy = 3,

    /// <summary>Asteroid and deep-space extraction vessel harvesting Space Metals and Exotics.</summary>
    MiningVessel = 4,
}

/// <summary>
/// Default capabilities and launch resource costs for <see cref="SpaceUnitKind"/> units and spaceports.
/// </summary>
public static class SpaceUnitCostsAndSpecs
{
    /// <summary>
    /// Resource cost required to construct an orbital Spaceport on a settled planet.
    /// </summary>
    public static ResourceYield SpaceportBuildCost { get; } = new(materials: 8, energy: 4);

    /// <summary>
    /// Resource cost required to launch a <see cref="SpaceUnitKind.SpaceProbe"/> from an operational Spaceport.
    /// </summary>
    public static ResourceYield SpaceProbeLaunchCost { get; } = new(materials: 6, energy: 3, credits: 8);

    /// <summary>
    /// Resource cost required to launch a <see cref="SpaceUnitKind.ColonyShip"/> from an operational Spaceport.
    /// </summary>
    public static ResourceYield ColonyShipLaunchCost { get; } = new(materials: 10, energy: 4, credits: 15, fusionFuel: 2);

    /// <summary>
    /// Resource cost required to launch a <see cref="SpaceUnitKind.Freighter"/> from an operational Spaceport.
    /// </summary>
    public static ResourceYield FreighterLaunchCost { get; } = new(materials: 8, energy: 3, credits: 10, fusionFuel: 1);

    /// <summary>
    /// Resource cost required to launch a <see cref="SpaceUnitKind.SensorBuoy"/> from an operational Spaceport.
    /// </summary>
    public static ResourceYield SensorBuoyLaunchCost { get; } = new(materials: 5, energy: 4, credits: 8);

    /// <summary>
    /// Resource cost required to launch a <see cref="SpaceUnitKind.MiningVessel"/> from an operational Spaceport.
    /// </summary>
    public static ResourceYield MiningVesselLaunchCost { get; } = new(materials: 10, energy: 4, credits: 12, fusionFuel: 1);

    /// <summary>
    /// Gets the default per-turn movement point allowance for <paramref name="kind"/>.
    /// </summary>
    public static int GetDefaultMaxMovementPoints(this SpaceUnitKind kind) =>
        kind switch
        {
            SpaceUnitKind.SpaceProbe => 6,
            SpaceUnitKind.ColonyShip => 4,
            SpaceUnitKind.Freighter => 5,
            SpaceUnitKind.SensorBuoy => 2,
            SpaceUnitKind.MiningVessel => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "SpaceUnitKind must be a defined enum value."),
        };

    /// <summary>
    /// Gets the default Fog-of-War sensor vision radius for <paramref name="kind"/>.
    /// </summary>
    public static int GetDefaultVisionRadius(this SpaceUnitKind kind) =>
        kind switch
        {
            SpaceUnitKind.SpaceProbe => 2,
            SpaceUnitKind.ColonyShip => 1,
            SpaceUnitKind.Freighter => 1,
            SpaceUnitKind.SensorBuoy => 4,
            SpaceUnitKind.MiningVessel => 2,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "SpaceUnitKind must be a defined enum value."),
        };

    /// <summary>
    /// Gets the launch <see cref="ResourceYield"/> cost for <paramref name="kind"/>.
    /// </summary>
    public static ResourceYield GetLaunchCost(this SpaceUnitKind kind) =>
        kind switch
        {
            SpaceUnitKind.SpaceProbe => SpaceProbeLaunchCost,
            SpaceUnitKind.ColonyShip => ColonyShipLaunchCost,
            SpaceUnitKind.Freighter => FreighterLaunchCost,
            SpaceUnitKind.SensorBuoy => SensorBuoyLaunchCost,
            SpaceUnitKind.MiningVessel => MiningVesselLaunchCost,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "SpaceUnitKind must be a defined enum value."),
        };

    /// <summary>
    /// Gets a human-readable display name for <paramref name="kind"/>.
    /// </summary>
    public static string GetDisplayName(this SpaceUnitKind kind) =>
        kind switch
        {
            SpaceUnitKind.SpaceProbe => "Space Probe",
            SpaceUnitKind.ColonyShip => "Colony Ship",
            SpaceUnitKind.Freighter => "Freighter",
            SpaceUnitKind.SensorBuoy => "Sensor Buoy",
            SpaceUnitKind.MiningVessel => "Mining Vessel",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "SpaceUnitKind must be a defined enum value."),
        };

    /// <summary>
    /// Returns whether <paramref name="stockpile"/> holds at least every non-zero component of <paramref name="cost"/>.
    /// </summary>
    public static bool CanAfford(ResourceStockpile stockpile, ResourceYield cost)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        foreach (ResourceKind kind in ResourceStockpile.AllKinds)
        {
            if (stockpile.Get(kind) < cost.Get(kind))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Atomically spends every resource in <paramref name="cost"/> from <paramref name="stockpile"/>,
    /// returning <see langword="false"/> without mutating <paramref name="stockpile"/> if any component is insufficient.
    /// </summary>
    public static bool TrySpendCost(ResourceStockpile stockpile, ResourceYield cost)
    {
        if (!CanAfford(stockpile, cost))
        {
            return false;
        }

        foreach (ResourceKind kind in ResourceStockpile.AllKinds)
        {
            int amount = cost.Get(kind);
            if (amount > 0)
            {
                _ = stockpile.TrySpend(kind, amount);
            }
        }

        return true;
    }
}
