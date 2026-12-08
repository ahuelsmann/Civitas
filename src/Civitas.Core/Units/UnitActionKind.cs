namespace Civitas.Core.Units;

/// <summary>
/// Specialized deterministic actions executable by planetary units when sufficient action points remain.
/// </summary>
public enum UnitActionKind
{
    /// <summary>Consumes a Settler on its current tile to establish a Pioneer Camp.</summary>
    FoundSettlement = 0,

    /// <summary>Engages an adjacent hostile unit or outpost in deterministic combat.</summary>
    Attack = 1,

    /// <summary>Digs in at the current tile to gain a defensive combat bonus.</summary>
    Fortify = 2,

    /// <summary>Conducts covert reconnaissance revealing Fog in an extended radius while staying stealthed unless detected.</summary>
    ReconEspionage = 3,

    /// <summary>Sweeps the surrounding radius to detect and expose stealthed hostile agents.</summary>
    CounterIntelligence = 4,

    /// <summary>Establishes or reinforces a border tile at the unit's position and grants a border defense bonus.</summary>
    PatrolBorder = 5,

    /// <summary>Constructs a planetary road on the unit's current tile to reduce land movement cost.</summary>
    BuildRoad = 6,

    /// <summary>Transforms the unit's current tile terrain using a deterministic terraforming rule.</summary>
    Terraform = 7,

    /// <summary>Constructs a planetary tile improvement (Mine, Farm, Plantation, Oil Well, or Fishing Boats).</summary>
    BuildImprovement = 8,
}
