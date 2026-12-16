using System.Globalization;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Units;

/// <summary>
/// Outcome returned by an optional hostile outpost attack handler when attacking an unoccupied hostile outpost tile.
/// </summary>
public readonly record struct OutpostCombatOutcome(int DamageDealt, int CounterDamageTaken, bool Defeated);

/// <summary>
/// Outcome returned by an optional diplomatic mission callback when an <see cref="UnitKind.Envoy"/> contacts or trades with a rival polity.
/// </summary>
public readonly record struct DiplomaticMissionOutcome(
    string RivalName,
    int RelationDelta,
    int CreditsGained,
    string NewStanceLabel,
    AI.DiplomaticStance? NewStance = null);

/// <summary>
/// Dependencies supplied to <see cref="PlanetaryUnitActionResolver"/> for deterministic action resolution.
/// </summary>
public sealed class PlanetaryUnitActionContext
{
    private readonly TerrainKind[] _terrain;

    /// <summary>
    /// Initializes a validated <see cref="PlanetaryUnitActionContext"/>.
    /// </summary>
    public PlanetaryUnitActionContext(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        FogGrid fog,
        BorderGrid borderGrid,
        IList<PlanetaryUnitState> units,
        ISet<HexCoord> roadTiles,
        IDictionary<int, SettlementStage> settlements,
        Func<HexCoord, bool>? isRivalBorderTile = null,
        Func<HexCoord, int, OutpostCombatOutcome?>? tryAttackHostileOutpost = null,
        TileResourceDeposit?[]? resourceDeposits = null,
        TileImprovementKind[]? tileImprovements = null,
        ResourceStockpile? stockpile = null,
        Func<HexCoord, bool>? hasSpecializedSite = null,
        Func<HexCoord, bool>? isRivalSettlementTile = null,
        IGameContentCatalog? contentCatalog = null,
        Func<HexCoord, int, DiplomaticMissionOutcome?>? tryConductDiplomaticMission = null,
        Func<HexCoord, string, int>? resolveGarrisonDefenseBonus = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(fog);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(roadTiles);
        ArgumentNullException.ThrowIfNull(settlements);

        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles for {dimensions.Width}x{dimensions.Height} map, got {terrain.Length}.",
                nameof(terrain));
        }

        if (resourceDeposits is not null && resourceDeposits.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} resource deposit slots for {dimensions.Width}x{dimensions.Height} map, got {resourceDeposits.Length}.",
                nameof(resourceDeposits));
        }

        if (tileImprovements is not null && tileImprovements.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} tile improvement slots for {dimensions.Width}x{dimensions.Height} map, got {tileImprovements.Length}.",
                nameof(tileImprovements));
        }

        if (!Equals(fog.Dimensions, dimensions))
        {
            throw new ArgumentException("FogGrid dimensions must match context dimensions.", nameof(fog));
        }

        if (!Equals(borderGrid.Dimensions, dimensions))
        {
            throw new ArgumentException("BorderGrid dimensions must match context dimensions.", nameof(borderGrid));
        }

        Dimensions = dimensions;
        _terrain = terrain;
        Fog = fog;
        BorderGrid = borderGrid;
        Units = units;
        RoadTiles = roadTiles;
        Settlements = settlements;
        IsRivalBorderTile = isRivalBorderTile;
        TryAttackHostileOutpost = tryAttackHostileOutpost;
        ResourceDeposits = resourceDeposits;
        TileImprovements = tileImprovements;
        Stockpile = stockpile;
        HasSpecializedSite = hasSpecializedSite;
        IsRivalSettlementTile = isRivalSettlementTile;
        ContentCatalog = contentCatalog ?? GameContentCatalog.Default;
        TryConductDiplomaticMission = tryConductDiplomaticMission;
        ResolveGarrisonDefenseBonus = resolveGarrisonDefenseBonus;
    }

    /// <summary>Gets the map dimensions.</summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>Gets the planetary terrain tile span in row-major order.</summary>
    public ReadOnlySpan<TerrainKind> Terrain => _terrain;

    internal TerrainKind[] TerrainArray => _terrain;

    /// <summary>Gets the active Fog-of-War grid.</summary>
    public FogGrid Fog { get; }

    /// <summary>Gets the tile-owned border grid.</summary>
    public BorderGrid BorderGrid { get; }

    /// <summary>Gets the mutable roster of planetary units participating in the theater.</summary>
    public IList<PlanetaryUnitState> Units { get; }

    /// <summary>Gets the canonical hex coordinates containing constructed planetary roads.</summary>
    public ISet<HexCoord> RoadTiles { get; }

    /// <summary>Gets the settlement stage map keyed by row-major tile index.</summary>
    public IDictionary<int, SettlementStage> Settlements { get; }

    /// <summary>Gets an optional predicate identifying rival-owned border tiles.</summary>
    public Func<HexCoord, bool>? IsRivalBorderTile { get; }

    /// <summary>Gets an optional callback resolving combat against an adjacent hostile outpost or camp.</summary>
    public Func<HexCoord, int, OutpostCombatOutcome?>? TryAttackHostileOutpost { get; }

    internal TileResourceDeposit?[]? ResourceDeposits { get; }

    internal TileImprovementKind[]? TileImprovements { get; }

    /// <summary>Gets the optional player stockpile used for terraforming and improvement build costs.</summary>
    public ResourceStockpile? Stockpile { get; }

    /// <summary>Gets an optional predicate identifying tiles occupied by specialized sites.</summary>
    public Func<HexCoord, bool>? HasSpecializedSite { get; }

    /// <summary>Gets an optional predicate identifying tiles occupied by rival camps or cities.</summary>
    public Func<HexCoord, bool>? IsRivalSettlementTile { get; }

    /// <summary>Gets the active data-driven game content catalog for combat strength resolution.</summary>
    public IGameContentCatalog ContentCatalog { get; }

    /// <summary>Gets an optional callback resolving an <see cref="UnitKind.Envoy"/> diplomatic and trade mission.</summary>
    public Func<HexCoord, int, DiplomaticMissionOutcome?>? TryConductDiplomaticMission { get; }

    /// <summary>Gets an optional callback resolving settlement garrison fortification bonuses (e.g. City Wall, Barracks).</summary>
    public Func<HexCoord, string, int>? ResolveGarrisonDefenseBonus { get; }
}

/// <summary>
/// Deterministic executor for all specialized planetary <see cref="UnitActionKind"/> capabilities.
/// Enforces action-point costs and preconditions atomically before mutating world or unit state.
/// </summary>
public static partial class PlanetaryUnitActionResolver
{
    /// <summary>Default action point cost for executing a specialized unit action.</summary>
    public const int DefaultActionCost = 1;

    /// <summary>Defensive strength bonus granted to a <see cref="UnitKind.BorderGuard"/> patrolling a border tile.</summary>
    public const int BorderPatrolDefenseBonus = 3;

    /// <summary>Defensive strength bonus granted to a fortified unit.</summary>
    public const int FortifyDefenseBonus = 4;

    /// <summary>
    /// Returns whether <paramref name="unitKind"/> is permitted to perform <paramref name="actionKind"/>.
    /// </summary>
    public static bool CanPerformAction(UnitKind unitKind, UnitActionKind actionKind)
    {
        if (!Enum.IsDefined(unitKind))
        {
            throw new ArgumentOutOfRangeException(nameof(unitKind), unitKind, "UnitKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(actionKind))
        {
            throw new ArgumentOutOfRangeException(nameof(actionKind), actionKind, "UnitActionKind must be a defined enum value.");
        }

        return (unitKind, actionKind) switch
        {
            (UnitKind.Settler, UnitActionKind.FoundSettlement) => true,
            (UnitKind.Warrior, UnitActionKind.Attack) => true,
            (UnitKind.Warrior, UnitActionKind.Fortify) => true,
            (UnitKind.SecretAgent, UnitActionKind.ReconEspionage) => true,
            (UnitKind.SecretPolice, UnitActionKind.CounterIntelligence) => true,
            (UnitKind.SecretPolice, UnitActionKind.Fortify) => true,
            (UnitKind.BorderGuard, UnitActionKind.PatrolBorder) => true,
            (UnitKind.BorderGuard, UnitActionKind.Fortify) => true,
            (UnitKind.RoadBuilder, UnitActionKind.BuildRoad) => true,
            (UnitKind.RoadBuilder, UnitActionKind.Terraform) => true,
            (UnitKind.RoadBuilder, UnitActionKind.BuildImprovement) => true,
            (UnitKind.Scout, UnitActionKind.SurveyArea) => true,
            (UnitKind.Scout, UnitActionKind.Fortify) => true,
            (UnitKind.ExplorerShip, UnitActionKind.ChartWaters) => true,
            (UnitKind.ExplorerShip, UnitActionKind.BuildImprovement) => true,
            (UnitKind.ExplorerShip, UnitActionKind.Fortify) => true,
            (UnitKind.Envoy, UnitActionKind.DiplomaticMission) => true,
            (UnitKind.Envoy, UnitActionKind.Fortify) => true,
            (UnitKind.ReconAirship, UnitActionKind.AerialRecon) => true,
            (UnitKind.ReconAirship, UnitActionKind.Fortify) => true,
            _ => false,
        };
    }

    /// <summary>
    /// Returns the action point cost required to perform <paramref name="actionKind"/>.
    /// </summary>
    public static int GetActionPointCost(UnitActionKind actionKind)
    {
        if (!Enum.IsDefined(actionKind))
        {
            throw new ArgumentOutOfRangeException(nameof(actionKind), actionKind, "UnitActionKind must be a defined enum value.");
        }

        return DefaultActionCost;
    }

    /// <summary>
    /// Computes the shortest cylindrical-wrap-aware hex distance between <paramref name="a"/> and <paramref name="b"/>.
    /// </summary>
    public static int GetWrappedDistance(HexMapDimensions dimensions, HexCoord a, HexCoord b)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        _ = dimensions.ResolveAxialIndex(a, out HexCoord canonA);
        _ = dimensions.ResolveAxialIndex(b, out HexCoord canonB);

        int best = canonA.DistanceTo(canonB);
        if (!dimensions.WrapsEastWest)
        {
            return best;
        }

        (int colB, int rowB) = canonB.ToOffset();
        int westDist = canonA.DistanceTo(HexCoord.FromOffset(colB - dimensions.Width, rowB));
        int eastDist = canonA.DistanceTo(HexCoord.FromOffset(colB + dimensions.Width, rowB));
        return Math.Min(best, Math.Min(westDist, eastDist));
    }

    /// <summary>
    /// Deterministically executes <paramref name="actionKind"/> for <paramref name="unit"/> against
    /// optional <paramref name="targetCoord"/> within <paramref name="context"/>.
    /// </summary>
    public static UnitActionResult Execute(
        PlanetaryUnitState unit,
        UnitActionKind actionKind,
        HexCoord? targetCoord,
        PlanetaryUnitActionContext context)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(context);

        int cost = GetActionPointCost(actionKind);
        HexCoord fallbackTarget = targetCoord ?? unit.Position;

        if (!unit.IsAlive)
        {
            return UnitActionResult.Failure(actionKind, unit.Id, fallbackTarget, "Unit is no longer active.");
        }

        if (!CanPerformAction(unit.Kind, actionKind))
        {
            return UnitActionResult.Failure(
                actionKind,
                unit.Id,
                fallbackTarget,
                string.Create(CultureInfo.InvariantCulture, $"{unit.Spec.DisplayName} cannot perform {actionKind.GetDisplayName()}."));
        }

        if (unit.ActionPoints < cost)
        {
            return UnitActionResult.Failure(
                actionKind,
                unit.Id,
                fallbackTarget,
                string.Create(CultureInfo.InvariantCulture, $"Insufficient AP (need {cost}, have {unit.ActionPoints})."));
        }

        HexCoord requestedCoord = targetCoord ?? unit.Position;
        if (!context.Dimensions.TryResolveAxialIndex(requestedCoord, out int targetIndex, out HexCoord canonicalTarget))
        {
            return UnitActionResult.Failure(actionKind, unit.Id, requestedCoord, "Target coordinate is out of map bounds.");
        }

        return actionKind switch
        {
            UnitActionKind.BuildRoad => ExecuteBuildRoad(unit, canonicalTarget, targetIndex, cost, context),
            UnitActionKind.Attack => ExecuteAttack(unit, targetCoord, canonicalTarget, targetIndex, cost, context),
            UnitActionKind.Fortify => ExecuteFortify(unit, canonicalTarget, cost),
            UnitActionKind.ReconEspionage => ExecuteReconEspionage(unit, canonicalTarget, cost, context),
            UnitActionKind.CounterIntelligence => ExecuteCounterIntelligence(unit, canonicalTarget, cost, context),
            UnitActionKind.PatrolBorder => ExecutePatrolBorder(unit, canonicalTarget, targetIndex, cost, context),
            UnitActionKind.FoundSettlement => ExecuteFoundSettlement(unit, canonicalTarget, targetIndex, cost, context),
            UnitActionKind.Terraform => ExecuteTerraform(unit, canonicalTarget, targetIndex, cost, context),
            UnitActionKind.BuildImprovement => ExecuteBuildImprovement(unit, canonicalTarget, targetIndex, cost, context),
            UnitActionKind.SurveyArea => ExecuteExtendedReconReveal(unit, UnitActionKind.SurveyArea, canonicalTarget, cost, bonusRadius: 2, "Overland scout survey", context),
            UnitActionKind.ChartWaters => ExecuteExtendedReconReveal(unit, UnitActionKind.ChartWaters, canonicalTarget, cost, bonusRadius: 3, "Maritime charting", context),
            UnitActionKind.DiplomaticMission => ExecuteDiplomaticMission(unit, canonicalTarget, cost, context),
            UnitActionKind.AerialRecon => ExecuteExtendedReconReveal(unit, UnitActionKind.AerialRecon, canonicalTarget, cost, bonusRadius: 3, "High-altitude aerial recon", context),
            _ => throw new ArgumentOutOfRangeException(nameof(actionKind), actionKind, "UnitActionKind must be a defined enum value."),
        };
    }

    private static string FormatCoord(HexCoord coord)
    {
        (int col, int row) = coord.ToOffset();
        return string.Create(CultureInfo.InvariantCulture, $"({col}, {row})");
    }
}
