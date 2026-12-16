using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

public sealed partial class PlanetTurnSession
{
    /// <summary>
    /// Checks whether the active Settler can move to <paramref name="target"/> in its current turn state.
    /// </summary>
    public bool CanMoveSettlerTo(HexCoord target)
    {
        if (!TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler) ||
            !Dimensions.TryResolveAxialIndex(target, out int targetIndex, out HexCoord canonicalTarget) ||
            canonicalTarget == primarySettler.Position ||
            !IsAdjacent(primarySettler.Position, canonicalTarget))
        {
            return false;
        }

        TerrainKind targetTerrain = _terrain[targetIndex];
        if (!GameContentCatalog.IsTerrainPassable(ContentCatalog, targetTerrain) ||
            !CanUnitCrossBorder(primarySettler, canonicalTarget))
        {
            return false;
        }

        int moveCost = _roadTiles.Contains(canonicalTarget) && primarySettler.HasRoadStrideBonus
            ? 0
            : GameContentCatalog.GetTerrainMovementCost(ContentCatalog, targetTerrain);
        return primarySettler.MovementPoints >= moveCost;
    }

    /// <summary>
    /// Returns all adjacent passable hex coordinates the active Settler can currently enter.
    /// </summary>
    public IReadOnlyList<HexCoord> GetValidMoveTargets() =>
        TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler)
            ? GetValidMoveTargets(primarySettler.Id)
            : [];

    /// <summary>
    /// Attempts to move the Settler to an adjacent passable <paramref name="target"/> hex,
    /// deducting terrain movement points and revealing Fog radius 2 around the new position.
    /// </summary>
    public bool TryMoveSettler(HexCoord target)
    {
        if (!TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler) ||
            !Dimensions.TryResolveAxialIndex(target, out _, out HexCoord canonicalTarget) ||
            !IsAdjacent(primarySettler.Position, canonicalTarget))
        {
            return false;
        }

        return TryMoveUnitAlongPath(primarySettler.Id, [canonicalTarget]);
    }

    /// <summary>
    /// Attempts to move the Settler step-by-step along <paramref name="steps"/>, validating that the Settler
    /// is alive, the path is non-empty, every step is adjacent and passable, and the total cost fits within
    /// <see cref="SettlerUnit.MovementPoints"/>. Reveals Fog radius 2 at every traversed step.
    /// </summary>
    public bool TryMoveSettlerAlongPath(IReadOnlyList<HexCoord> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        return TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler) &&
               TryMoveUnitAlongPath(primarySettler.Id, steps);
    }

    /// <summary>
    /// Computes the shortest passable land path from the Settler's current tile to <paramref name="goal"/>
    /// within its remaining movement points and moves along it if reachable.
    /// </summary>
    public bool TryMoveSettlerTo(HexCoord goal) =>
        TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler) &&
        TryMoveUnit(primarySettler.Id, goal);

    /// <summary>
    /// Attempts to retrieve an active planetary unit by <paramref name="unitId"/>.
    /// </summary>
    public bool TryGetUnit(int unitId, [NotNullWhen(true)] out PlanetaryUnitState? unit)
    {
        foreach (PlanetaryUnitState candidate in _units)
        {
            if (candidate.Id == unitId)
            {
                unit = candidate;
                return true;
            }
        }

        unit = null;
        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="kind"/> is currently unlocked for player recruitment
    /// according to <see cref="ContentCatalog"/> technology gates and <see cref="Progression"/>.
    /// </summary>
    public bool IsUnitUnlocked(UnitKind kind) =>
        !ContentCatalog.TryGetUnitVariant(kind, PlanetaryUnitState.DefaultPlayerCivId, out UnitDefinition? unitDef) ||
        GameContentCatalog.IsUnitUnlocked(ContentCatalog, unitDef.Id, Progression);

    /// <summary>
    /// Returns whether a unit of <paramref name="kind"/> can currently be recruited at <paramref name="coord"/>,
    /// validating catalog technology unlocks, passable terrain, and optional <see cref="Stockpile"/> affordability.
    /// </summary>
    public bool CanRecruitUnit(UnitKind kind, HexCoord coord, bool checkCost = true)
    {
        if (ContentCatalog.TryGetUnitVariant(kind, PlanetaryUnitState.DefaultPlayerCivId, out UnitDefinition? unitDef))
        {
            return CanRecruitUnitDef(unitDef, coord, checkCost);
        }

        return Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out _) &&
            GameContentCatalog.IsTerrainPassableForUnit(ContentCatalog, kind.GetDomain(), _terrain[tileIndex]) &&
            (!checkCost || Space.SpaceUnitCostsAndSpecs.CanAfford(Stockpile, UnitCatalog.GetSpec(kind).RecruitmentCost));
    }

    /// <summary>
    /// Returns whether the catalog unit identified by <paramref name="catalogUnitId"/> can currently be recruited
    /// at <paramref name="coord"/>, validating planetary domain/layer, tech unlock, passable terrain, and cost.
    /// </summary>
    public bool CanRecruitUnitByCatalogId(string catalogUnitId, HexCoord coord, bool checkCost = true) =>
        !string.IsNullOrWhiteSpace(catalogUnitId) &&
        ContentCatalog.TryGetUnit(catalogUnitId, out UnitDefinition? unitDef) &&
        unitDef.UnitType.HasValue &&
        CanRecruitUnitDef(unitDef, coord, checkCost);

    private bool CanRecruitUnitDef(UnitDefinition unitDef, HexCoord coord, bool checkCost) =>
        unitDef.Layer == MapScale.Planet &&
        unitDef.UnitType.HasValue &&
        unitDef.Domain == unitDef.UnitType.Value.GetDomain() &&
        GameContentCatalog.IsUnitUnlocked(ContentCatalog, unitDef.Id, Progression) &&
        Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out _) &&
        GameContentCatalog.IsTerrainPassableForUnit(ContentCatalog, unitDef.Domain, _terrain[tileIndex]) &&
        (!checkCost || Space.SpaceUnitCostsAndSpecs.CanAfford(Stockpile, unitDef.RecruitmentCost));

    /// <summary>
    /// Resolves the canonical spawn coordinate for player recruitment from <paramref name="selectedCoord"/>,
    /// player settlements, player sites, <paramref name="selectedUnit"/>, or the active Settler.
    /// </summary>
    public HexCoord ResolveRecruitSpawnCoord(HexCoord? selectedCoord = null, PlanetaryUnitState? selectedUnit = null)
    {
        if (selectedCoord.HasValue &&
            (GetSettlementStage(selectedCoord.Value) != SettlementStage.None ||
             Sites.TryGetSiteAt(selectedCoord.Value, out _)))
        {
            return selectedCoord.Value;
        }

        foreach (int tileIndex in _settlements.Keys)
        {
            return HexCoord.FromOffset(
                tileIndex % Dimensions.Width,
                tileIndex / Dimensions.Width);
        }

        foreach (Sites.SpecializedSiteState site in Sites.GetSitesByOwner(PlayerCivilizationId))
        {
            return site.Position;
        }

        if (selectedUnit is { IsAlive: true } &&
            string.Equals(selectedUnit.OwnerCivId, PlayerCivilizationId, StringComparison.Ordinal))
        {
            return selectedUnit.Position;
        }

        return Settler.Position;
    }

    /// <summary>
    /// Recruits a specialized player planetary unit of <paramref name="kind"/> at passable coordinate <paramref name="coord"/>,
    /// spending <see cref="UnitSpec.RecruitmentCost"/> from <see cref="Stockpile"/> and revealing unit vision.
    /// Returns <see langword="null"/> if the coordinate is invalid/impassable or funds are insufficient.
    /// </summary>
    public PlanetaryUnitState? RecruitUnit(UnitKind kind, HexCoord coord)
    {
        UnitSpec spec = UnitCatalog.GetSpec(kind);
        UnitDomain domain = spec.Domain;
        bool hasCatalogUnit = ContentCatalog.TryGetUnitVariant(kind, PlanetaryUnitState.DefaultPlayerCivId, out UnitDefinition? unitDef);
        if (hasCatalogUnit &&
            (unitDef!.Layer != MapScale.Planet ||
             unitDef.Domain != domain ||
             !GameContentCatalog.IsUnitUnlocked(ContentCatalog, unitDef.Id, Progression)))
        {
            return null;
        }

        ResourceYield cost = hasCatalogUnit
            ? unitDef!.RecruitmentCost
            : spec.RecruitmentCost;

        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            !GameContentCatalog.IsTerrainPassableForUnit(ContentCatalog, domain, _terrain[tileIndex]))
        {
            return null;
        }

        if (!Stockpile.TrySpend(cost))
        {
            return null;
        }

        PlanetaryUnitState unit = CreateUnitState(_nextUnitId++, kind, canonicalCoord, PlanetaryUnitState.DefaultPlayerCivId, unitDef);
        _units.Add(unit);
        RefreshActiveVision();
        return unit;
    }

    /// <summary>
    /// Recruits a specific catalog planetary unit variant identified by <paramref name="catalogUnitId"/> at
    /// passable coordinate <paramref name="coord"/>, preserving its exact catalog identity, stats, and localization key.
    /// </summary>
    public PlanetaryUnitState? RecruitUnitByCatalogId(string catalogUnitId, HexCoord coord)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogUnitId);

        if (!ContentCatalog.TryGetUnit(catalogUnitId, out UnitDefinition? unitDef) ||
            unitDef.Layer != MapScale.Planet ||
            unitDef.UnitType is not { } unitKind ||
            unitDef.Domain != unitKind.GetDomain() ||
            !GameContentCatalog.IsUnitUnlocked(ContentCatalog, unitDef.Id, Progression))
        {
            return null;
        }

        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            !GameContentCatalog.IsTerrainPassableForUnit(ContentCatalog, unitDef.Domain, _terrain[tileIndex]))
        {
            return null;
        }

        if (!Stockpile.TrySpend(unitDef.RecruitmentCost))
        {
            return null;
        }

        PlanetaryUnitState unit = CreateUnitState(_nextUnitId++, unitKind, canonicalCoord, PlanetaryUnitState.DefaultPlayerCivId, unitDef);
        _units.Add(unit);
        RefreshActiveVision();
        return unit;
    }

    /// <summary>
    /// Spawns a hostile planetary unit for rival/scenario simulation at passable coordinate <paramref name="coord"/>
    /// without consuming player resources or revealing player Fog.
    /// </summary>
    public PlanetaryUnitState? SpawnHostileUnit(UnitKind kind, HexCoord coord, string ownerCivId)
    {
        UnitSpec spec = UnitCatalog.GetSpec(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);
        if (string.Equals(ownerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
        {
            throw new ArgumentException("Hostile unit OwnerCivId must differ from the player civilization ID.", nameof(ownerCivId));
        }

        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            !GameContentCatalog.IsTerrainPassableForUnit(ContentCatalog, spec.Domain, _terrain[tileIndex]))
        {
            return null;
        }

        PlanetaryUnitState unit = CreateUnitState(_nextUnitId++, kind, canonicalCoord, ownerCivId);
        _units.Add(unit);
        return unit;
    }

    /// <summary>
    /// Atomically removes any existing planetary units at <paramref name="coord"/> and places a newly spawned
    /// unit of <paramref name="kind"/> at <paramref name="coord"/> with full movement points, action points, and health.
    /// </summary>
    public bool TryPlaceOrReplaceUnit(
        HexCoord coord,
        UnitKind kind,
        [NotNullWhen(true)] out PlanetaryUnitState? placedUnit,
        out IReadOnlyList<int> replacedUnitIds,
        string ownerCivId = PlanetaryUnitState.DefaultPlayerCivId,
        bool allowWaterTerrain = false)
    {
        UnitSpec spec = UnitCatalog.GetSpec(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);

        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            !IsTerrainValidForToolboxUnit(spec.Domain, _terrain[tileIndex], allowWaterTerrain))
        {
            placedUnit = null;
            replacedUnitIds = [];
            return false;
        }

        _ = TryRemoveUnitsAtCanonical(canonicalCoord, out IReadOnlyList<int> removedIds, refreshVisionOnRemoval: false);

        PlanetaryUnitState unit = CreateUnitState(_nextUnitId++, kind, canonicalCoord, ownerCivId);
        _units.Add(unit);

        if (_primarySettlerUnitId is null &&
            kind == UnitKind.Settler &&
            string.Equals(ownerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
        {
            _primarySettlerUnitId = unit.Id;
            Settler = new SettlerUnit(
                unit.Position,
                unit.MovementPoints,
                unit.MaxMovementPoints,
                IsAlive: true);
        }

        RefreshActiveVision();
        placedUnit = unit;
        replacedUnitIds = removedIds;
        return true;
    }

    /// <summary>
    /// Removes all planetary units (including any rival AI Settler) currently occupying <paramref name="coord"/>
    /// and synchronizes active vision and primary Settler tracking.
    /// </summary>
    public bool TryRemoveUnitsAt(HexCoord coord, out IReadOnlyList<int> removedUnitIds)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonicalCoord))
        {
            removedUnitIds = [];
            return false;
        }

        return TryRemoveUnitsAtCanonical(canonicalCoord, out removedUnitIds, refreshVisionOnRemoval: true);
    }

    /// <summary>
    /// Reveals Fog-of-War within <paramref name="radius"/> hexes around <paramref name="coord"/>
    /// when placing a non-unit showcase figure from the runtime toolbox.
    /// </summary>
    public bool RevealToolboxArea(HexCoord coord, int radius = SettlerVisionRadius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        if (!Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonicalCoord))
        {
            return false;
        }

        Fog.RevealRadius(canonicalCoord, radius);
        return true;
    }

    /// <summary>
    /// Returns all adjacent passable coordinates unit <paramref name="unitId"/> can currently enter.
    /// </summary>
    public IReadOnlyList<HexCoord> GetValidMoveTargets(int unitId)
    {
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive)
        {
            return [];
        }

        UnitDomain domain = unit.Spec.Domain;
        var targets = new List<HexCoord>(6);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!Dimensions.TryResolveNeighbor(unit.Position, dir, out HexCoord neighbor))
            {
                continue;
            }

            int index = Dimensions.ResolveAxialIndex(neighbor, out HexCoord canonicalNeighbor);
            if (canonicalNeighbor == unit.Position || targets.Contains(canonicalNeighbor))
            {
                continue;
            }

            TerrainKind terrain = _terrain[index];
            if (!GameContentCatalog.IsTerrainPassableForUnit(ContentCatalog, domain, terrain) ||
                !CanUnitCrossBorder(unit, canonicalNeighbor))
            {
                continue;
            }

            bool isRoad = domain == UnitDomain.Land && _roadTiles.Contains(canonicalNeighbor);
            int stepCost = isRoad && unit.HasRoadStrideBonus ? 0 : GameContentCatalog.GetTerrainMovementCostForUnit(ContentCatalog, domain, terrain);
            if (unit.MovementPoints >= stepCost)
            {
                targets.Add(canonicalNeighbor);
            }
        }

        return targets;
    }

    /// <summary>
    /// Computes the road-aware shortest passable land path for <paramref name="unitId"/> to <paramref name="targetCoord"/>.
    /// </summary>
    public HexPathResult FindUnitPath(int unitId, HexCoord targetCoord, bool maskUnexplored = false)
    {
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit))
        {
            return HexPathResult.Unreachable;
        }

        return UnitPathfinder.FindPath(
            Dimensions,
            _terrain,
            unit,
            targetCoord,
            _roadTiles,
            maskUnexplored ? Fog : null,
            ContentCatalog,
            coord => CanUnitCrossBorder(unit, coord));
    }

    /// <summary>
    /// Attempts to move unit <paramref name="unitId"/> along the road-aware shortest passable path to <paramref name="targetCoord"/>.
    /// </summary>
    public bool TryMoveUnit(int unitId, HexCoord targetCoord)
    {
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive)
        {
            return false;
        }

        HexPathResult path = UnitPathfinder.FindPath(
            Dimensions,
            _terrain,
            unit,
            targetCoord,
            _roadTiles,
            contentCatalog: ContentCatalog,
            canEnterTile: coord => CanUnitCrossBorder(unit, coord));
        if (!path.IsReachable || path.Steps.Count == 0)
        {
            return false;
        }

        return TryMoveUnitAlongPath(unitId, path.Steps);
    }

    /// <summary>
    /// Attempts to move unit <paramref name="unitId"/> step-by-step along <paramref name="steps"/>,
    /// revealing player Fog when owned by the player and syncing <see cref="Settler"/> if applicable.
    /// </summary>
    public bool TryMoveUnitAlongPath(int unitId, IReadOnlyList<HexCoord> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive)
        {
            return false;
        }

        HexCoord previousPosition = unit.Position;
        bool isPlayerUnit = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
        if (!unit.MoveAlongPath(
                Dimensions,
                _terrain,
                steps,
                _roadTiles,
                isPlayerUnit ? Fog : null,
                ContentCatalog,
                coord => CanUnitCrossBorder(unit, coord)))
        {
            return false;
        }

        if (_primarySettlerUnitId == unit.Id)
        {
            Settler = Settler with
            {
                Position = unit.Position,
                MovementPoints = unit.MovementPoints,
            };
        }

        RefreshActiveVision();
        _events.Record(new UnitMovedEvent(
            TurnNumber,
            unit.Id,
            unit.Kind,
            unit.OwnerCivId,
            previousPosition,
            unit.Position,
            unit.MovementPoints,
            PlanetName: PlanetName));
        return true;
    }

    /// <summary>
    /// Attempts to execute specialized <paramref name="actionKind"/> for unit <paramref name="unitId"/>
    /// against optional <paramref name="targetCoord"/>, enforcing action point costs and deterministic rules.
    /// </summary>
    public bool TryExecuteUnitAction(int unitId, UnitActionKind actionKind, HexCoord? targetCoord = null)
    {
        if (!TryGetUnit(unitId, out PlanetaryUnitState? unit))
        {
            LastUnitActionResult = UnitActionResult.Failure(
                actionKind,
                Math.Max(0, unitId),
                targetCoord ?? default,
                "Selected unit no longer exists.");
            return false;
        }

        if (actionKind == UnitActionKind.FoundSettlement &&
            Sites.TryGetSiteAt(unit.Position, out _))
        {
            LastUnitActionResult = UnitActionResult.Failure(
                actionKind,
                unit.Id,
                unit.Position,
                "A specialized strategic site already occupies this tile.");
            return false;
        }

        var context = new PlanetaryUnitActionContext(
            Dimensions,
            _terrain,
            Fog,
            BorderGrid,
            _units,
            _roadTiles,
            _settlements,
            IsRivalBorderTile,
            TryAttackRivalOutpost,
            _resourceDeposits,
            _tileImprovements,
            Stockpile,
            coord => Sites.TryGetSiteAt(coord, out _),
            IsRivalSettlementTile,
            ContentCatalog,
            TryConductDiplomaticMission,
            ResolveCityGarrisonDefenseBonus);

        UnitActionResult result = PlanetaryUnitActionResolver.Execute(unit, actionKind, targetCoord, context);
        LastUnitActionResult = result;
        if (!result.Succeeded)
        {
            return false;
        }

        if (result.TerrainTransformed && result.ResultingTerrain.HasValue)
        {
            Sites.UpdateTerrainTile(result.TargetCoord, result.ResultingTerrain.Value);
        }

        bool primaryWasAliveBefore = _primarySettlerUnitId.HasValue;
        SyncPrimarySettlerState();
        bool primaryKilledOrConsumed = primaryWasAliveBefore && !_primarySettlerUnitId.HasValue;

        if (actionKind == UnitActionKind.FoundSettlement || primaryKilledOrConsumed || !unit.IsAlive || result.TargetDefeated)
        {
            RefreshActiveVision();
        }

        if (result.RoadBuilt)
        {
            _events.Record(new RoadBuiltEvent(
                TurnNumber,
                result.TargetCoord,
                unit.Id,
                unit.OwnerCivId,
                PlanetName: PlanetName));
        }
        else if (result.ImprovementBuilt)
        {
            _events.Record(new ImprovementBuiltEvent(
                TurnNumber,
                result.TargetCoord,
                result.BuiltImprovementKind,
                unit.OwnerCivId,
                PlanetName: PlanetName));
        }
        else if (result.SettlementFounded)
        {
            _events.Record(new SettlementFoundedEvent(
                TurnNumber,
                result.TargetCoord,
                SettlementStage.PioneerCamp,
                unit.OwnerCivId,
                PlanetName: PlanetName));
        }

        return true;
    }

    internal static bool AreAdjacent(HexMapDimensions dimensions, HexCoord origin, HexCoord canonicalTarget)
    {
        if (canonicalTarget == origin)
        {
            return false;
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(origin, dir, out HexCoord neighbor) &&
                neighbor == canonicalTarget)
            {
                return true;
            }
        }

        return false;
    }

    private PlanetaryUnitState CreateUnitState(
        int id,
        UnitKind kind,
        HexCoord canonicalCoord,
        string ownerCivId,
        UnitDefinition? explicitDefinition = null)
    {
        UnitSpec spec = UnitCatalog.GetSpec(kind);
        UnitDefinition? unitDef = explicitDefinition;
        if (unitDef is null)
        {
            _ = ContentCatalog.TryGetUnitVariant(kind, ownerCivId, out unitDef);
        }

        bool hasCatalogUnit = unitDef is not null;
        return new PlanetaryUnitState(
            id,
            kind,
            canonicalCoord,
            ownerCivId,
            maxMovementPoints: hasCatalogUnit ? unitDef!.MovementPoints : spec.MaxMovementPoints,
            maxActionPoints: hasCatalogUnit ? unitDef!.ActionPoints : spec.MaxActionPoints,
            visionRadius: hasCatalogUnit ? unitDef!.SightRange : spec.VisionRadius,
            maxHealth: hasCatalogUnit ? unitDef!.MaxHealth : null,
            catalogUnitId: unitDef?.Id);
    }

    private void SyncPrimarySettlerState()
    {
        if (_primarySettlerUnitId.HasValue &&
            TryGetUnit(_primarySettlerUnitId.Value, out PlanetaryUnitState? primarySettler) &&
            primarySettler.IsAlive)
        {
            Settler = new SettlerUnit(
                primarySettler.Position,
                primarySettler.MovementPoints,
                primarySettler.MaxMovementPoints,
                IsAlive: true);
            return;
        }

        foreach (PlanetaryUnitState candidate in _units)
        {
            if (candidate.Kind == UnitKind.Settler &&
                candidate.IsAlive &&
                string.Equals(candidate.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                _primarySettlerUnitId = candidate.Id;
                Settler = new SettlerUnit(
                    candidate.Position,
                    candidate.MovementPoints,
                    candidate.MaxMovementPoints,
                    IsAlive: true);
                return;
            }
        }

        if (_primarySettlerUnitId.HasValue || Settler.IsAlive)
        {
            Settler = new SettlerUnit(Settler.Position, 0, Settler.MaxMovementPoints, IsAlive: false);
        }

        _primarySettlerUnitId = null;
    }

    private bool IsAdjacent(HexCoord origin, HexCoord canonicalTarget) =>
        AreAdjacent(Dimensions, origin, canonicalTarget);

    private bool TryGetPrimarySettlerUnit([NotNullWhen(true)] out PlanetaryUnitState? primarySettler)
    {
        if (_primarySettlerUnitId.HasValue &&
            TryGetUnit(_primarySettlerUnitId.Value, out PlanetaryUnitState? candidate) &&
            candidate.IsAlive)
        {
            primarySettler = candidate;
            return true;
        }

        primarySettler = null;
        return false;
    }

    private bool IsTerrainValidForToolboxUnit(UnitDomain domain, TerrainKind terrain, bool allowWaterTerrain) =>
        GameContentCatalog.IsTerrainPassableForUnit(ContentCatalog, domain, terrain) || (allowWaterTerrain && terrain.IsWaterTerrain());
}
