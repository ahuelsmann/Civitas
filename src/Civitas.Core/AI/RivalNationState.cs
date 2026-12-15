using System.Collections.ObjectModel;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Full, Fog-fair state of a simulated rival nation, holding its own <see cref="Simulation.FogGrid"/>,
/// <see cref="Economy.ResourceStockpile"/>, active mobile unit, settlements, borders, and impersonal diplomacy map.
/// </summary>
public sealed class RivalNationState
{
    private readonly List<HexCoord> _campPositions = [];
    private readonly List<HexCoord> _cityPositions = [];
    private readonly List<HexCoord> _ownedBorderCoords = [];
    private readonly List<HexCoord> _ownedSpaceBorderCoords = [];
    private readonly List<HexCoord> _spaceOutpostPositions = [];
    private readonly Dictionary<string, DiplomaticRelation> _diplomacy = new(StringComparer.Ordinal);
    private readonly ReadOnlyDictionary<string, DiplomaticRelation> _readOnlyDiplomacy;
    private int _settlerVisionRadius;

    /// <summary>
    /// Initializes a new simulated rival nation with its own <see cref="Simulation.FogGrid"/>
    /// and starting Settler unit.
    /// </summary>
    public RivalNationState(
        string civilizationId,
        string name,
        string primaryColorHex,
        AiStrategyProfile strategy,
        HexMapDimensions planetDimensions,
        HexCoord settlerStart,
        ResourceStockpile? initialStockpile = null,
        HexMapDimensions? spaceDimensions = null,
        HexCoord? spaceProbeStart = null,
        bool hasSpaceport = false,
        int? settlerMaxMovementPoints = null,
        int? settlerSightRange = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(civilizationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(primaryColorHex);
        ArgumentNullException.ThrowIfNull(planetDimensions);

        if (!Enum.IsDefined(strategy))
        {
            throw new ArgumentOutOfRangeException(nameof(strategy), strategy, "AiStrategyProfile must be a defined enum value.");
        }

        if (!IsValidHexColor(primaryColorHex))
        {
            throw new ArgumentException("PrimaryColorHex must be formatted as #RRGGBB.", nameof(primaryColorHex));
        }

        _ = planetDimensions.ResolveAxialIndex(settlerStart, out HexCoord canonicalSettlerStart);

        CivilizationId = civilizationId;
        Name = name;
        PrimaryColorHex = primaryColorHex;
        Strategy = strategy;
        FogGrid = new FogGrid(planetDimensions);
        ResourceStockpile = initialStockpile is null ? new ResourceStockpile() : initialStockpile.Clone();
        int resolvedMovementPoints = settlerMaxMovementPoints ?? SettlerUnit.DefaultMaxMovementPoints;
        ArgumentOutOfRangeException.ThrowIfLessThan(resolvedMovementPoints, 1, nameof(settlerMaxMovementPoints));
        int resolvedSightRange = settlerSightRange ?? PlanetTurnSession.SettlerVisionRadius;
        ArgumentOutOfRangeException.ThrowIfNegative(resolvedSightRange, nameof(settlerSightRange));
        _settlerVisionRadius = resolvedSightRange;

        Settler = new SettlerUnit(
            canonicalSettlerStart,
            resolvedMovementPoints,
            resolvedMovementPoints,
            IsAlive: true);
        HasSpaceport = hasSpaceport;
        ActiveCrossingRegime = strategy.GetPreferredCrossingRegime(DiplomaticStance.Neutral);
        _readOnlyDiplomacy = new ReadOnlyDictionary<string, DiplomaticRelation>(_diplomacy);

        if (spaceDimensions is not null)
        {
            SpaceFogGrid = new FogGrid(spaceDimensions);
            if (spaceProbeStart.HasValue)
            {
                _ = spaceDimensions.ResolveAxialIndex(spaceProbeStart.Value, out HexCoord canonicalProbe);
                SpaceProbePosition = canonicalProbe;
            }
        }

        RefreshVision(planetDimensions);
        if (SpaceFogGrid is not null)
        {
            RefreshSpaceVision(SpaceFogGrid.Dimensions);
        }
    }

    /// <summary>Gets the stable unique identifier for this rival civilization.</summary>
    public string CivilizationId { get; }

    /// <summary>Gets the display name of this rival state.</summary>
    public string Name { get; }

    /// <summary>Gets the primary faction color in <c>#RRGGBB</c> notation.</summary>
    public string PrimaryColorHex { get; }

    /// <summary>Gets the nation's deterministic <see cref="AiStrategyProfile"/>.</summary>
    public AiStrategyProfile Strategy { get; }

    /// <summary>Gets this nation's private planetary <see cref="Simulation.FogGrid"/>.</summary>
    public FogGrid FogGrid { get; }

    /// <summary>Gets this nation's optional space-scale <see cref="Simulation.FogGrid"/>.</summary>
    public FogGrid? SpaceFogGrid { get; }

    /// <summary>Gets this nation's independent <see cref="Economy.ResourceStockpile"/>.</summary>
    public ResourceStockpile ResourceStockpile { get; }

    /// <summary>Gets the nation's Settler unit state.</summary>
    public SettlerUnit Settler { get; private set; }

    /// <summary>
    /// Gets the current Settler coordinate when alive, or <see langword="null"/> once settled.
    /// </summary>
    public HexCoord? SettlerPosition => Settler.IsAlive ? Settler.Position : null;

    /// <summary>Gets the coordinates of all active Pioneer Camps owned by this nation.</summary>
    public IReadOnlyList<HexCoord> CampPositions => _campPositions;

    /// <summary>Gets the coordinates of all upgraded Cities owned by this nation.</summary>
    public IReadOnlyList<HexCoord> CityPositions => _cityPositions;

    /// <summary>Gets the coordinates of all planetary border tiles constructed by this nation.</summary>
    public IReadOnlyList<HexCoord> OwnedBorderCoords => _ownedBorderCoords;

    /// <summary>Gets the coordinates of all space-scale checkpoint/border tiles constructed by this nation.</summary>
    public IReadOnlyList<HexCoord> OwnedSpaceBorderCoords => _ownedSpaceBorderCoords;

    /// <summary>Gets the number of planetary space missions launched via an operational spaceport.</summary>
    public int SpaceMissionsLaunched { get; private set; }

    /// <summary>Gets the bilateral <see cref="DiplomaticRelation"/> entries keyed by target civilization ID.</summary>
    public IReadOnlyDictionary<string, DiplomaticRelation> Diplomacy => _readOnlyDiplomacy;

    /// <summary>Gets or sets whether this nation operates a spaceport.</summary>
    public bool HasSpaceport { get; set; }

    /// <summary>Gets or sets the nation's active border crossing policy.</summary>
    public BorderCrossingRegime ActiveCrossingRegime { get; set; }

    /// <summary>Gets or sets the current coordinate of the nation's space probe/colony ship on space maps.</summary>
    public HexCoord? SpaceProbePosition { get; set; }

    /// <summary>Gets the coordinates of space outposts/sectors claimed by this nation.</summary>
    public IReadOnlyList<HexCoord> SpaceOutpostPositions => _spaceOutpostPositions;

    /// <summary>Gets the most recent planetary <see cref="AiTurnDecision"/> recorded for this nation.</summary>
    public AiTurnDecision? LastPlanetDecision { get; private set; }

    /// <summary>Gets the most recent space-scale <see cref="AiTurnDecision"/> recorded for this nation.</summary>
    public AiTurnDecision? LastSpaceDecision { get; private set; }

    /// <summary>Gets the total number of active planetary settlements (camps + cities).</summary>
    public int TotalSettlements => _campPositions.Count + _cityPositions.Count;

    /// <summary>
    /// Checks whether <paramref name="coord"/> hosts any camp or city owned by this rival nation.
    /// </summary>
    public SettlementStage GetSettlementStage(HexCoord coord)
    {
        if (_cityPositions.Contains(coord))
        {
            return SettlementStage.City;
        }

        if (_campPositions.Contains(coord))
        {
            return SettlementStage.PioneerCamp;
        }

        return SettlementStage.None;
    }

    /// <summary>
    /// Restores movement points for a living Settler at the start of a rival turn.
    /// </summary>
    public void RestoreTurnMovement()
    {
        if (Settler.IsAlive)
        {
            Settler = Settler with { MovementPoints = Settler.MaxMovementPoints };
        }
    }

    /// <summary>Gets the active planetary vision radius used for this rival's Settler.</summary>
    public int SettlerVisionRadius => _settlerVisionRadius;

    /// <summary>
    /// Spawns or relocates a living Settler unit at <paramref name="coord"/> and refreshes vision.
    /// </summary>
    public void SpawnSettler(HexMapDimensions dimensions, HexCoord coord, int? maxMovementPoints = null, int? sightRange = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        int resolvedMovement = maxMovementPoints ?? Math.Max(1, Settler.MaxMovementPoints);
        ArgumentOutOfRangeException.ThrowIfLessThan(resolvedMovement, 1, nameof(maxMovementPoints));
        if (sightRange.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(sightRange.Value, nameof(sightRange));
            _settlerVisionRadius = sightRange.Value;
        }

        _ = dimensions.ResolveAxialIndex(coord, out HexCoord canonical);
        Settler = new SettlerUnit(canonical, resolvedMovement, resolvedMovement, IsAlive: true);
        RefreshVision(dimensions);
    }

    internal bool DismissSettler(HexMapDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        if (!Settler.IsAlive)
        {
            return false;
        }

        Settler = Settler with { MovementPoints = 0, IsAlive = false };
        RefreshVision(dimensions);
        return true;
    }

    internal void RestoreSettlerState(
        SettlerUnit settler,
        ReadOnlySpan<VisibilityState> fogStates,
        IReadOnlyList<DiplomaticRelation>? diplomacyRelations = null)
    {
        Settler = settler;
        FogGrid.RestoreStates(fogStates);
        if (diplomacyRelations is not null)
        {
            _diplomacy.Clear();
            foreach (DiplomaticRelation relation in diplomacyRelations)
            {
                _diplomacy[relation.TargetCivilizationId] = relation;
            }
        }
    }

    /// <summary>
    /// Atomically validates the entire <paramref name="steps"/> path before moving the living Settler,
    /// deducting terrain movement cost and revealing Fog radius 2 at every traversed step.
    /// </summary>
    public bool TryMoveSettlerAlongPath(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        IReadOnlyList<HexCoord> steps,
        Catalogs.IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(steps);

        if (!Settler.IsAlive || steps.Count == 0 || terrain.Length != dimensions.TotalTiles)
        {
            return false;
        }

        var resolvedSteps = new (HexCoord Coord, int Cost)[steps.Count];
        HexCoord previous = Settler.Position;
        int totalCost = 0;

        for (int i = 0; i < steps.Count; i++)
        {
            if (!dimensions.TryResolveAxialIndex(steps[i], out int stepIndex, out HexCoord canonicalStep))
            {
                return false;
            }

            if (!PlanetTurnSession.AreAdjacent(dimensions, previous, canonicalStep))
            {
                return false;
            }

            TerrainKind stepTerrain = terrain[stepIndex];
            if (!Catalogs.GameContentCatalog.IsTerrainPassable(contentCatalog, stepTerrain))
            {
                return false;
            }

            int stepCost = Catalogs.GameContentCatalog.GetTerrainMovementCost(contentCatalog, stepTerrain);
            if (stepCost > Settler.MovementPoints - totalCost)
            {
                return false;
            }

            totalCost += stepCost;

            resolvedSteps[i] = (canonicalStep, stepCost);
            previous = canonicalStep;
        }

        for (int i = 0; i < resolvedSteps.Length; i++)
        {
            (HexCoord stepCoord, int stepCost) = resolvedSteps[i];
            Settler = Settler with { Position = stepCoord, MovementPoints = Settler.MovementPoints - stepCost };
            FogGrid.RevealRadius(stepCoord, _settlerVisionRadius);
        }

        RefreshVision(dimensions);
        return true;
    }

    /// <summary>
    /// Consumes the living Settler on its current tile to found a <see cref="SettlementStage.PioneerCamp"/>.
    /// </summary>
    public bool TryFoundCamp(HexMapDimensions dimensions, IReadOnlySet<HexCoord>? blockedRoadTiles = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        if (!Settler.IsAlive)
        {
            return false;
        }

        _ = dimensions.ResolveAxialIndex(Settler.Position, out HexCoord canonicalPos);
        if (_campPositions.Contains(canonicalPos) ||
            _cityPositions.Contains(canonicalPos) ||
            (blockedRoadTiles is not null && blockedRoadTiles.Contains(canonicalPos)))
        {
            return false;
        }

        _campPositions.Add(canonicalPos);
        Settler = Settler with { Position = canonicalPos, MovementPoints = 0, IsAlive = false };
        RefreshVision(dimensions);
        return true;
    }

    /// <summary>
    /// Upgrades an existing <see cref="SettlementStage.PioneerCamp"/> at <paramref name="campCoord"/>
    /// to <see cref="SettlementStage.City"/>.
    /// </summary>
    public bool TryUpgradeCampToCity(HexMapDimensions dimensions, HexCoord campCoord)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        if (!dimensions.TryResolveAxialIndex(campCoord, out _, out HexCoord canonical))
        {
            return false;
        }

        int idx = _campPositions.IndexOf(canonical);
        if (idx < 0)
        {
            return false;
        }

        _campPositions.RemoveAt(idx);
        _cityPositions.Add(canonical);
        RefreshVision(dimensions);
        return true;
    }

    /// <summary>
    /// Places or records a planetary border coordinate owned by this nation.
    /// </summary>
    public void AddOwnedBorderCoord(HexCoord coord)
    {
        if (!_ownedBorderCoords.Contains(coord))
        {
            _ownedBorderCoords.Add(coord);
        }
    }

    /// <summary>
    /// Records a space-scale checkpoint/border coordinate owned by this nation.
    /// </summary>
    public void AddOwnedSpaceBorderCoord(HexCoord coord)
    {
        if (!_ownedSpaceBorderCoords.Contains(coord))
        {
            _ownedSpaceBorderCoords.Add(coord);
        }
    }

    internal void RecordPlanetSpaceMissionLaunch()
    {
        SpaceMissionsLaunched = checked(SpaceMissionsLaunched + 1);
        if (SpaceFogGrid is { } fog)
        {
            HexCoord probeCoord = SpaceProbePosition ?? HexCoord.FromOffset(fog.Dimensions.Width / 2, fog.Dimensions.Height / 2);
            SpaceProbePosition = probeCoord;
            fog.RevealRadius(probeCoord, radius: Math.Min(3, SpaceMissionsLaunched));
        }
    }

    /// <summary>
    /// Moves the space probe to <paramref name="target"/> and reveals space Fog radius 1.
    /// </summary>
    public void MoveSpaceProbe(HexMapDimensions spaceDimensions, HexCoord target)
    {
        ArgumentNullException.ThrowIfNull(spaceDimensions);
        _ = spaceDimensions.ResolveAxialIndex(target, out HexCoord canonical);
        SpaceProbePosition = canonical;
        RefreshSpaceVision(spaceDimensions);
    }

    /// <summary>
    /// Claims a space outpost/colony sector at <paramref name="target"/> and refreshes space Fog.
    /// </summary>
    public void AddSpaceOutpost(HexMapDimensions spaceDimensions, HexCoord target)
    {
        ArgumentNullException.ThrowIfNull(spaceDimensions);
        _ = spaceDimensions.ResolveAxialIndex(target, out HexCoord canonical);
        if (!_spaceOutpostPositions.Contains(canonical))
        {
            _spaceOutpostPositions.Add(canonical);
        }

        RefreshSpaceVision(spaceDimensions);
    }

    /// <summary>
    /// Sets or updates the bilateral <see cref="DiplomaticRelation"/> entry for <see cref="DiplomaticRelation.TargetCivilizationId"/>.
    /// </summary>
    public void SetRelation(DiplomaticRelation relation) =>
        _diplomacy[relation.TargetCivilizationId] = relation;

    /// <summary>
    /// Records the latest <see cref="AiTurnDecision"/> for either planetary or space scale.
    /// </summary>
    public void RecordDecision(AiTurnDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);

        if (decision.Scale == MapScale.Planet)
        {
            LastPlanetDecision = decision;
        }
        else
        {
            LastSpaceDecision = decision;
        }
    }

    /// <summary>
    /// Refreshes planetary Fog visibility around all active rival units and settlements.
    /// </summary>
    public void RefreshVision(HexMapDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        FogGrid.DimVisibleToExplored();

        foreach (HexCoord camp in _campPositions)
        {
            FogGrid.RevealRadius(camp, PlanetTurnSession.PioneerCampVisionRadius);
        }

        foreach (HexCoord city in _cityPositions)
        {
            FogGrid.RevealRadius(city, PlanetTurnSession.CityVisionRadius);
        }

        if (Settler.IsAlive)
        {
            FogGrid.RevealRadius(Settler.Position, _settlerVisionRadius);
        }
    }

    /// <summary>
    /// Refreshes space Fog visibility around the rival's space probe and outposts.
    /// </summary>
    public void RefreshSpaceVision(HexMapDimensions spaceDimensions)
    {
        ArgumentNullException.ThrowIfNull(spaceDimensions);
        if (SpaceFogGrid is null)
        {
            return;
        }

        SpaceFogGrid.DimVisibleToExplored();
        if (SpaceProbePosition.HasValue)
        {
            SpaceFogGrid.RevealRadius(SpaceProbePosition.Value, radius: 1);
        }

        foreach (HexCoord outpost in _spaceOutpostPositions)
        {
            SpaceFogGrid.RevealRadius(outpost, radius: 1);
        }
    }

    /// <summary>
    /// Calculates this rival nation's per-turn planetary <see cref="ResourceYield"/> using the
    /// exact same settlement, terrain, deposit, and spaceport rules as the player.
    /// </summary>
    public ResourceYield CalculatePerTurnYield(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        TileResourceDeposit?[]? deposits = null,
        BorderGrid? borderGrid = null,
        ReadOnlySpan<bool> riverTiles = default,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles, got {terrain.Length}.",
                nameof(terrain));
        }

        if (deposits is not null && deposits.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} deposit slots, got {deposits.Length}.",
                nameof(deposits));
        }

        if (!riverTiles.IsEmpty && riverTiles.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} river slots, got {riverTiles.Length}.",
                nameof(riverTiles));
        }

        if (borderGrid is not null && !Equals(borderGrid.Dimensions, dimensions))
        {
            throw new ArgumentException("BorderGrid dimensions must match map dimensions.", nameof(borderGrid));
        }

        ResourceYield total = ResourceYield.Zero;

        if (borderGrid is not null)
        {
            int tariffCredits = 0;
            foreach (HexCoord borderCoord in _ownedBorderCoords)
            {
                if (borderGrid.TryGetTile(borderCoord, out TileBorderState state) && state.IsCrossing)
                {
                    tariffCredits = checked(tariffCredits + (state.CrossingRegime switch
                    {
                        BorderCrossingRegime.Customs => 3,
                        BorderCrossingRegime.Open => 1,
                        _ => 0,
                    }));
                }
            }

            if (tariffCredits > 0)
            {
                total = total.AddSaturating(new ResourceYield(credits: tariffCredits));
            }
        }

        var workedIndices = new HashSet<int>();
        foreach (HexCoord camp in _campPositions)
        {
            total = total.AddSaturating(PlanetTurnSession.CalculateSettlementBaseYield(SettlementStage.PioneerCamp));
            total = AddWorkedTiles(dimensions, terrain, deposits, riverTiles, camp, workedIndices, total, contentCatalog);
        }

        foreach (HexCoord city in _cityPositions)
        {
            total = total.AddSaturating(PlanetTurnSession.CalculateSettlementBaseYield(SettlementStage.City));
            total = AddWorkedTiles(dimensions, terrain, deposits, riverTiles, city, workedIndices, total, contentCatalog);
        }

        return total;
    }

    private ResourceYield AddWorkedTiles(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        TileResourceDeposit?[]? deposits,
        ReadOnlySpan<bool> riverTiles,
        HexCoord center,
        HashSet<int> workedIndices,
        ResourceYield total,
        IGameContentCatalog? contentCatalog)
    {
        if (dimensions.TryResolveAxialIndex(center, out int centerIndex, out _))
        {
            bool hasCenterRiver = !riverTiles.IsEmpty && riverTiles[centerIndex];
            if (workedIndices.Add(centerIndex))
            {
                total = total.AddSaturating(PlanetTurnSession.CalculateTileYield(
                    terrain[centerIndex],
                    deposits?[centerIndex],
                    HasSpaceport,
                    hasRiver: hasCenterRiver,
                    contentCatalog: contentCatalog));
            }

            if (!terrain[centerIndex].IsWaterTerrain() &&
                !hasCenterRiver &&
                HasAdjacentRiverTile(dimensions, riverTiles, center))
            {
                total = total.AddSaturating(new ResourceYield(food: 1));
            }
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out _) &&
                workedIndices.Add(neighborIndex))
            {
                bool hasNeighborRiver = !riverTiles.IsEmpty && riverTiles[neighborIndex];
                total = total.AddSaturating(PlanetTurnSession.CalculateTileYield(
                    terrain[neighborIndex],
                    deposits?[neighborIndex],
                    HasSpaceport,
                    hasRiver: hasNeighborRiver,
                    contentCatalog: contentCatalog));
            }
        }

        return total;
    }

    private static bool HasAdjacentRiverTile(HexMapDimensions dimensions, ReadOnlySpan<bool> riverTiles, HexCoord center)
    {
        if (riverTiles.IsEmpty)
        {
            return false;
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out _) &&
                riverTiles[neighborIndex])
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsValidHexColor(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#')
        {
            return false;
        }

        for (int i = 1; i < 7; i++)
        {
            if (!Uri.IsHexDigit(hex[i]))
            {
                return false;
            }
        }

        return true;
    }
}
