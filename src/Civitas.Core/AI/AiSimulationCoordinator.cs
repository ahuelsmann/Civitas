using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Coordinates deterministic rival nation spawning, per-turn AI simulation, contact detection,
/// and Fog-filtered ledger snapshots for a <see cref="PlanetTurnSession"/>.
/// </summary>
[CLSCompliant(false)]
public sealed class AiSimulationCoordinator
{
    /// <summary>Stable civilization identifier representing the human player polity.</summary>
    public const string PlayerCivilizationId = "player-terran-pioneers";

    private static readonly (string Id, string Name, string ColorHex, AiStrategyProfile Strategy)[] RivalArchetypes =
    [
        ("rival-aurelia", "Aurelia Trade League", "#F59E0B", AiStrategyProfile.Mercantile),
        ("rival-valkyria", "Valkyria Citadel", "#EF4444", AiStrategyProfile.Fortress),
        ("rival-helios", "Helios Continuum", "#A855F7", AiStrategyProfile.Scientific),
        ("rival-kestrel", "Kestrel Dominion", "#10B981", AiStrategyProfile.Expansionist),
    ];

    private readonly List<RivalNationState> _rivals;
    private readonly IGameContentCatalog? _contentCatalog;

    /// <summary>
    /// Initializes an <see cref="AiSimulationCoordinator"/> managing <paramref name="rivals"/> under <paramref name="worldSeed"/>.
    /// </summary>
    public AiSimulationCoordinator(
        WorldSeed worldSeed,
        IEnumerable<RivalNationState> rivals,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(rivals);

        WorldSeed = worldSeed;
        _rivals = [.. rivals];
        _contentCatalog = contentCatalog;
    }

    /// <summary>Gets the world seed driving deterministic tie-breaking.</summary>
    public WorldSeed WorldSeed { get; }

    /// <summary>Gets the ordered read-only list of simulated rival nations.</summary>
    public IReadOnlyList<RivalNationState> Rivals => _rivals;

    /// <summary>
    /// Deterministically spawns <paramref name="rivalCount"/> rival nations on passable land tiles
    /// safely spaced away from <paramref name="playerStart"/>.
    /// </summary>
    public static AiSimulationCoordinator CreateForPlanet(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        BorderGrid borderGrid,
        HexCoord playerStart,
        WorldSeed worldSeed,
        int rivalCount = 2,
        ResourceStockpile? rivalStartingStockpile = null,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentOutOfRangeException.ThrowIfNegative(rivalCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rivalCount, RivalArchetypes.Length);

        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles, got {terrain.Length}.",
                nameof(terrain));
        }

        _ = dimensions.ResolveAxialIndex(playerStart, out HexCoord canonicalPlayerStart);
        var rivals = new List<RivalNationState>(rivalCount);
        var takenCoords = new List<HexCoord> { canonicalPlayerStart };
        WorldSeed spawnSeed = worldSeed.Derive(0x5249_5641_4C53_0001UL);
        int strategyOffset = spawnSeed.NextInt(0UL, RivalArchetypes.Length);

        for (int i = 0; i < rivalCount; i++)
        {
            (string id, string name, string colorHex, AiStrategyProfile strategy) =
                RivalArchetypes[(strategyOffset + i) % RivalArchetypes.Length];

            HexCoord? spawnCoord = PickRivalSpawnCoord(
                dimensions,
                terrain,
                borderGrid,
                takenCoords,
                spawnSeed,
                i,
                contentCatalog);

            if (!spawnCoord.HasValue)
            {
                continue;
            }

            takenCoords.Add(spawnCoord.Value);
            ResourceStockpile startingStock = rivalStartingStockpile is null
                ? new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40)
                : rivalStartingStockpile.Clone();

            Catalogs.UnitDefinition? settlerDef = null;
            _ = contentCatalog?.TryGetUnitVariant(Units.UnitKind.Settler, id, out settlerDef);
            var rival = new RivalNationState(
                civilizationId: id,
                name: name,
                primaryColorHex: colorHex,
                strategy: strategy,
                planetDimensions: dimensions,
                settlerStart: spawnCoord.Value,
                initialStockpile: startingStock,
                settlerMaxMovementPoints: settlerDef?.MovementPoints,
                settlerSightRange: settlerDef?.SightRange);
            rivals.Add(rival);
        }

        return new AiSimulationCoordinator(worldSeed, rivals, contentCatalog);
    }

    /// <summary>
    /// Advances all rival nations deterministically for <paramref name="turnNumber"/>, collecting their
    /// Fog-fair yields, restoring movement points, updating diplomatic contact, and executing each AI turn.
    /// </summary>
    public void AdvancePlanetTurn(
        int turnNumber,
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        TileResourceDeposit?[] deposits,
        BorderGrid borderGrid,
        HexCoord? playerSettlerCoord,
        IReadOnlyDictionary<int, SettlementStage> playerSettlements,
        BorderCrossingRegime playerCrossingRegime = BorderCrossingRegime.Customs,
        IReadOnlySet<HexCoord>? blockedRoadTiles = null,
        ReadOnlySpan<bool> riverTiles = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(deposits);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentNullException.ThrowIfNull(playerSettlements);

        var sortedIndices = new List<int>(playerSettlements.Keys);
        sortedIndices.Sort();
        var playerSites = new List<HexCoord>(sortedIndices.Count);
        foreach (int tileIndex in sortedIndices)
        {
            playerSites.Add(HexCoord.FromOffset(tileIndex % dimensions.Width, tileIndex / dimensions.Width));
        }

        for (int i = 0; i < _rivals.Count; i++)
        {
            RivalNationState rival = _rivals[i];
            rival.ResourceStockpile.AddYieldsSaturating(rival.CalculatePerTurnYield(dimensions, terrain, deposits, borderGrid, riverTiles, _contentCatalog));
            rival.RestoreTurnMovement();
            rival.RefreshVision(dimensions);

            var sightings = new List<KnownPolitySighting>(_rivals.Count)
            {
                new(PlayerCivilizationId, playerSettlerCoord, playerSites, playerCrossingRegime),
            };

            foreach (RivalNationState other in _rivals)
            {
                if (ReferenceEquals(other, rival))
                {
                    continue;
                }

                var otherSites = new List<HexCoord>(other.CampPositions.Count + other.CityPositions.Count);
                otherSites.AddRange(other.CampPositions);
                otherSites.AddRange(other.CityPositions);
                sightings.Add(new KnownPolitySighting(
                    other.CivilizationId,
                    other.SettlerPosition,
                    otherSites,
                    other.ActiveCrossingRegime));
            }

            DeterministicAiEngine.ExecutePlanetTurn(
                rival,
                dimensions,
                terrain,
                deposits,
                borderGrid,
                WorldSeed,
                turnNumber,
                sightings,
                blockedRoadTiles,
                _contentCatalog);
        }
    }

    /// <summary>
    /// Returns whether <paramref name="coord"/> hosts a planetary border tile constructed by any rival nation.
    /// </summary>
    public bool IsRivalBorderTile(HexCoord coord)
    {
        foreach (RivalNationState rival in _rivals)
        {
            if (rival.OwnedBorderCoords.Contains(coord))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Builds Fog-filtered ledger summaries of all rival nations as observed through <paramref name="playerFog"/>.
    /// </summary>
    public IReadOnlyList<RivalNationLedgerSnapshot> BuildLedgerSnapshots(FogGrid playerFog)
    {
        ArgumentNullException.ThrowIfNull(playerFog);

        var snapshots = new List<RivalNationLedgerSnapshot>(_rivals.Count);
        foreach (RivalNationState rival in _rivals)
        {
            HexCoord? visibleSettler = null;
            if (rival.SettlerPosition is { } settlerCoord &&
                playerFog.TryGetVisibility(settlerCoord, out VisibilityState unitVis) &&
                unitVis == VisibilityState.Visible)
            {
                visibleSettler = settlerCoord;
            }

            var revealedCamps = new List<HexCoord>();
            foreach (HexCoord camp in rival.CampPositions)
            {
                if (playerFog.TryGetVisibility(camp, out VisibilityState vis) && vis != VisibilityState.Unexplored)
                {
                    revealedCamps.Add(camp);
                }
            }

            var revealedCities = new List<HexCoord>();
            foreach (HexCoord city in rival.CityPositions)
            {
                if (playerFog.TryGetVisibility(city, out VisibilityState vis) && vis != VisibilityState.Unexplored)
                {
                    revealedCities.Add(city);
                }
            }

            int revealedBorders = 0;
            foreach (HexCoord borderCoord in rival.OwnedBorderCoords)
            {
                if (playerFog.TryGetVisibility(borderCoord, out VisibilityState vis) && vis != VisibilityState.Unexplored)
                {
                    revealedBorders++;
                }
            }

            bool hasPlayerContact = rival.Diplomacy.ContainsKey(PlayerCivilizationId);
            bool hasVisiblePresence = visibleSettler.HasValue ||
                                      revealedCamps.Count > 0 ||
                                      revealedCities.Count > 0 ||
                                      revealedBorders > 0;
            bool isContacted = hasPlayerContact || hasVisiblePresence;

            DiplomaticRelation relation = rival.Diplomacy.TryGetValue(PlayerCivilizationId, out DiplomaticRelation rel)
                ? rel
                : new DiplomaticRelation(PlayerCivilizationId, relationScore: 0, DiplomaticStance.Neutral, lastUpdatedTurn: 1);

            bool revealedSpaceport = revealedCities.Count > 0 && rival.HasSpaceport;
            BorderCrossingRegime? revealedCrossing = revealedBorders > 0 ? rival.ActiveCrossingRegime : null;

            string summary = !isContacted
                ? "Uncontacted — Beyond Frontier Fog"
                : !hasVisiblePresence
                    ? "Contacted — Assets currently shrouded in Fog"
                    : rival.LastPlanetDecision is { } lastDecision
                        ? $"Observed Posture: {lastDecision.ActionKind}"
                        : "Contact established — Awaiting next turn";

            snapshots.Add(new RivalNationLedgerSnapshot(
                rival.CivilizationId,
                rival.Name,
                rival.PrimaryColorHex,
                rival.Strategy,
                isContacted,
                visibleSettler,
                revealedCamps,
                revealedCities,
                revealedBorders,
                revealedSpaceport,
                relation,
                revealedCrossing,
                summary));
        }

        return snapshots;
    }

    private static HexCoord? PickRivalSpawnCoord(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        BorderGrid borderGrid,
        List<HexCoord> takenCoords,
        WorldSeed spawnSeed,
        int rivalIndex,
        IGameContentCatalog? contentCatalog)
    {
        HexCoord? bestCoord = null;
        int bestScore = int.MinValue;
        ulong bestTie = ulong.MaxValue;

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (!GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[index]) || borderGrid.Tiles[index].IsBorderTile)
                {
                    continue;
                }

                HexCoord candidate = HexCoord.FromOffset(col, row);
                int minDist = GetMinWrappedDistance(dimensions, candidate, takenCoords);
                if (minDist < 2)
                {
                    continue;
                }

                int passableNeighbors = CountPassableNeighbors(dimensions, terrain, candidate, contentCatalog);
                if (passableNeighbors == 0)
                {
                    continue;
                }

                // Prefer distance >= 6 from all existing starts and open fertile tiles.
                int distanceTier = minDist >= 6 ? 100 + Math.Min(minDist, 12) : minDist * 10;
                int terrainBonus = terrain[index] is TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Oasis ? 8 : 3;
                int score = distanceTier + (passableNeighbors * 3) + terrainBonus;
                ulong tie = spawnSeed.NextUInt64(unchecked((ulong)index + ((ulong)rivalIndex * 10_000UL)));

                if (score > bestScore || (score == bestScore && tie < bestTie))
                {
                    bestScore = score;
                    bestTie = tie;
                    bestCoord = candidate;
                }
            }
        }

        return bestCoord;
    }

    private static int GetMinWrappedDistance(HexMapDimensions dimensions, HexCoord candidate, List<HexCoord> others)
    {
        int minDist = int.MaxValue;
        foreach (HexCoord other in others)
        {
            minDist = Math.Min(minDist, FogFilteredPlanetView.ComputeWrappedDistance(dimensions, candidate, other));
        }

        return minDist;
    }

    private static int CountPassableNeighbors(
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        HexCoord coord,
        IGameContentCatalog? contentCatalog)
    {
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                dimensions.TryResolveAxialIndex(neighbor, out int idx, out _) &&
                GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[idx]))
            {
                count++;
            }
        }

        return count;
    }
}
