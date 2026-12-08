using System.Text;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Observed territorial and unit presence of another polity, pre-scoped for Fog-of-War filtering.
/// </summary>
/// <param name="CivilizationId">Identifier of the observed counterparty civilization.</param>
/// <param name="SettlerPosition">Current mobile unit coordinate if alive, visible only under active <see cref="VisibilityState.Visible"/>.</param>
/// <param name="SettlementCoords">Settlement coordinates revealed when not <see cref="VisibilityState.Unexplored"/>.</param>
/// <param name="CrossingRegime">Active crossing policy of the counterparty when any border or settlement is observed.</param>
public sealed record KnownPolitySighting(
    string CivilizationId,
    HexCoord? SettlerPosition,
    IReadOnlyList<HexCoord> SettlementCoords,
    BorderCrossingRegime CrossingRegime = BorderCrossingRegime.Customs);

/// <summary>
/// Fog-of-War isolated planetary world view for AI planners. Every terrain, deposit, border,
/// pathfinding, and foreign-polity query enforces <see cref="RivalNationState.FogGrid"/> so
/// <see cref="VisibilityState.Unexplored"/> tiles can never influence AI decisions.
/// </summary>
public sealed class FogFilteredPlanetView
{
    private readonly TerrainKind[] _terrain;
    private readonly TileResourceDeposit?[] _deposits;
    private readonly BorderGrid _borderGrid;
    private readonly TerrainKind[] _revealedOnlyPathTerrain;
    private readonly HashSet<HexCoord> _revealedForeignSettlements = [];
    private readonly HashSet<HexCoord> _visibleForeignUnits = [];
    private readonly List<ObservedPolityPresence> _observedPolities = [];

    /// <summary>
    /// Initializes a Fog-filtered view for <paramref name="rival"/> over planetary state.
    /// </summary>
    public FogFilteredPlanetView(
        HexMapDimensions dimensions,
        RivalNationState rival,
        ReadOnlySpan<TerrainKind> terrain,
        TileResourceDeposit?[]? deposits = null,
        BorderGrid? borderGrid = null,
        IReadOnlyList<KnownPolitySighting>? otherPolities = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(rival);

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

        if (borderGrid is not null && !Equals(borderGrid.Dimensions, dimensions))
        {
            throw new ArgumentException("BorderGrid dimensions must match map dimensions.", nameof(borderGrid));
        }

        Dimensions = dimensions;
        Rival = rival;
        _terrain = terrain.ToArray();
        _deposits = deposits is null ? new TileResourceDeposit?[dimensions.TotalTiles] : [.. deposits];
        _borderGrid = borderGrid ?? new BorderGrid(dimensions);

        _revealedOnlyPathTerrain = new TerrainKind[dimensions.TotalTiles];
        for (int i = 0; i < _terrain.Length; i++)
        {
            int col = i % dimensions.Width;
            int row = i / dimensions.Width;
            _revealedOnlyPathTerrain[i] = rival.FogGrid.GetVisibility(col, row) == VisibilityState.Unexplored
                ? TerrainKind.Ocean
                : _terrain[i];
        }

        if (otherPolities is not null)
        {
            BuildObservedPolities(otherPolities);
        }
    }

    /// <summary>Gets the planetary map dimensions.</summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>Gets the owning rival nation whose <see cref="RivalNationState.FogGrid"/> gates all reads.</summary>
    public RivalNationState Rival { get; }

    /// <summary>
    /// Gets the Fog visibility state at <paramref name="coord"/> within <see cref="Rival"/>'s own grid.
    /// </summary>
    public VisibilityState GetVisibility(HexCoord coord) =>
        Rival.FogGrid.TryGetVisibility(coord, out VisibilityState vis) ? vis : VisibilityState.Unexplored;

    /// <summary>
    /// Attempts to read revealed terrain at <paramref name="coord"/>, returning <see langword="false"/>
    /// if the tile is <see cref="VisibilityState.Unexplored"/> or out of bounds.
    /// </summary>
    public bool TryGetRevealedTerrain(HexCoord coord, out TerrainKind terrain)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _) ||
            Rival.FogGrid.States[index] == VisibilityState.Unexplored)
        {
            terrain = default;
            return false;
        }

        terrain = _terrain[index];
        return true;
    }

    /// <summary>
    /// Attempts to read a revealed <see cref="TileResourceDeposit"/> at <paramref name="coord"/>,
    /// returning <see langword="false"/> when unexplored or absent.
    /// </summary>
    public bool TryGetRevealedDeposit(HexCoord coord, out TileResourceDeposit deposit)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _) ||
            Rival.FogGrid.States[index] == VisibilityState.Unexplored ||
            _deposits[index] is not { } found)
        {
            deposit = default;
            return false;
        }

        deposit = found;
        return true;
    }

    /// <summary>
    /// Attempts to read the <see cref="TileBorderState"/> at <paramref name="coord"/>,
    /// returning <see langword="false"/> when unexplored.
    /// </summary>
    public bool TryGetRevealedBorder(HexCoord coord, out TileBorderState border)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _) ||
            Rival.FogGrid.States[index] == VisibilityState.Unexplored)
        {
            border = default;
            return false;
        }

        border = _borderGrid.Tiles[index];
        return true;
    }

    /// <summary>
    /// Checks whether <paramref name="coord"/> is revealed and passable by a land unit,
    /// and not occupied by a known settlement or visible foreign unit.
    /// </summary>
    public bool IsRevealedPassableTile(HexCoord coord, bool allowOwnSettlement = true)
    {
        if (!TryGetRevealedTerrain(coord, out TerrainKind terrain) || !terrain.IsPassableByLandUnit())
        {
            return false;
        }

        _ = Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical);
        if (_revealedForeignSettlements.Contains(canonical) || _visibleForeignUnits.Contains(canonical))
        {
            return false;
        }

        if (!allowOwnSettlement && Rival.GetSettlementStage(canonical) != SettlementStage.None)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Computes the shortest land path using strictly revealed tiles (unexplored tiles are treated as impassable).
    /// </summary>
    public HexPathResult FindRevealedLandPath(HexCoord start, HexCoord goal, int maxSteps)
    {
        if (GetVisibility(start) == VisibilityState.Unexplored ||
            GetVisibility(goal) == VisibilityState.Unexplored)
        {
            return HexPathResult.Unreachable;
        }

        return HexPathfinder.FindLandPath(Dimensions, _revealedOnlyPathTerrain, start, goal, maxSteps);
    }

    /// <summary>
    /// Enumerates all canonical coordinates currently revealed (<see cref="VisibilityState.Explored"/> or
    /// <see cref="VisibilityState.Visible"/>) in <see cref="Rival"/>'s Fog grid.
    /// </summary>
    public IEnumerable<HexCoord> EnumerateRevealedCoords()
    {
        for (int row = 0; row < Dimensions.Height; row++)
        {
            for (int col = 0; col < Dimensions.Width; col++)
            {
                if (Rival.FogGrid.GetVisibility(col, row) != VisibilityState.Unexplored)
                {
                    yield return HexCoord.FromOffset(col, row);
                }
            }
        }
    }

    /// <summary>
    /// Counts how many adjacent neighbor tiles of <paramref name="coord"/> are <see cref="VisibilityState.Unexplored"/>.
    /// </summary>
    public int CountUnexploredNeighbors(HexCoord coord)
    {
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                GetVisibility(neighbor) == VisibilityState.Unexplored)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Gets all foreign polities currently observed in <see cref="Rival"/>'s Fog or previously recorded in <see cref="RivalNationState.Diplomacy"/>.
    /// </summary>
    public IReadOnlyList<ObservedPolityPresence> ObservedPolities => _observedPolities;

    /// <summary>
    /// Computes the minimum hex distance honoring East-West cylindrical wrapping when enabled.
    /// </summary>
    public int GetWrappedDistance(HexCoord a, HexCoord b) =>
        ComputeWrappedDistance(Dimensions, a, b);

    internal static int ComputeWrappedDistance(HexMapDimensions dimensions, HexCoord a, HexCoord b)
    {
        int direct = a.DistanceTo(b);
        if (!dimensions.WrapsEastWest)
        {
            return direct;
        }

        (int bCol, int bRow) = b.ToOffset();
        int east = a.DistanceTo(HexCoord.FromOffset(bCol + dimensions.Width, bRow));
        int west = a.DistanceTo(HexCoord.FromOffset(bCol - dimensions.Width, bRow));
        return Math.Min(direct, Math.Min(east, west));
    }

    private void BuildObservedPolities(IReadOnlyList<KnownPolitySighting> otherPolities)
    {
        foreach (KnownPolitySighting sighting in otherPolities)
        {
            if (string.Equals(sighting.CivilizationId, Rival.CivilizationId, StringComparison.Ordinal))
            {
                continue;
            }

            var revealedSites = new List<HexCoord>();
            foreach (HexCoord site in sighting.SettlementCoords)
            {
                if (Dimensions.TryResolveAxialIndex(site, out int siteIndex, out HexCoord canonicalSite) &&
                    Rival.FogGrid.States[siteIndex] != VisibilityState.Unexplored)
                {
                    _revealedForeignSettlements.Add(canonicalSite);
                    revealedSites.Add(canonicalSite);
                }
            }

            HexCoord? visibleUnit = null;
            if (sighting.SettlerPosition is { } unitCoord &&
                Dimensions.TryResolveAxialIndex(unitCoord, out int unitIndex, out HexCoord canonicalUnit) &&
                Rival.FogGrid.States[unitIndex] == VisibilityState.Visible)
            {
                _visibleForeignUnits.Add(canonicalUnit);
                visibleUnit = canonicalUnit;
            }

            bool alreadyContacted = Rival.Diplomacy.ContainsKey(sighting.CivilizationId);
            if (!alreadyContacted && revealedSites.Count == 0 && !visibleUnit.HasValue)
            {
                continue;
            }

            _observedPolities.Add(new ObservedPolityPresence(
                sighting.CivilizationId,
                visibleUnit,
                revealedSites,
                sighting.CrossingRegime));
        }

        _observedPolities.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.CivilizationId, b.CivilizationId));
    }
}

/// <summary>
/// Fog-filtered snapshot of an observed foreign polity.
/// </summary>
public sealed record ObservedPolityPresence(
    string CivilizationId,
    HexCoord? VisibleUnitCoord,
    IReadOnlyList<HexCoord> RevealedSettlementCoords,
    BorderCrossingRegime ObservedCrossingRegime);

/// <summary>
/// Fog-of-War isolated Star System / Galaxy view for AI planners, enforcing "Map ist Map" parity
/// across <see cref="MapScale.StarSystem"/> and <see cref="MapScale.Galaxy"/>.
/// </summary>
public sealed class FogFilteredSpaceView
{
    private readonly SpaceObjectKind[] _objects;
    private readonly TileResourceDeposit?[] _deposits;
    private readonly BorderGrid? _borderGrid;

    /// <summary>
    /// Initializes a Fog-filtered space view for <paramref name="rival"/>.
    /// </summary>
    public FogFilteredSpaceView(
        MapScale scale,
        HexMapDimensions dimensions,
        RivalNationState rival,
        ReadOnlySpan<SpaceObjectKind> objects,
        TileResourceDeposit?[]? deposits = null,
        BorderGrid? borderGrid = null,
        IReadOnlyList<ObservedPolityPresence>? observedPolities = null)
    {
        if (scale is not (MapScale.StarSystem or MapScale.Galaxy))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "Space view requires StarSystem or Galaxy MapScale.");
        }

        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(rival);
        if (rival.SpaceFogGrid is null || !Equals(rival.SpaceFogGrid.Dimensions, dimensions))
        {
            throw new ArgumentException("Rival nation must have a matching SpaceFogGrid for space planning.", nameof(rival));
        }

        if (objects.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} space tiles, got {objects.Length}.",
                nameof(objects));
        }

        if (deposits is not null && deposits.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} deposit slots, got {deposits.Length}.",
                nameof(deposits));
        }

        if (borderGrid is not null && !Equals(borderGrid.Dimensions, dimensions))
        {
            throw new ArgumentException("BorderGrid dimensions must match space dimensions.", nameof(borderGrid));
        }

        Scale = scale;
        Dimensions = dimensions;
        Rival = rival;
        _objects = objects.ToArray();
        _deposits = deposits is null ? new TileResourceDeposit?[dimensions.TotalTiles] : [.. deposits];
        _borderGrid = borderGrid;
        ObservedPolities = observedPolities ?? [];
    }

    /// <summary>Gets the space theater scale (<see cref="MapScale.StarSystem"/> or <see cref="MapScale.Galaxy"/>).</summary>
    public MapScale Scale { get; }

    /// <summary>Gets the space map dimensions.</summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>Gets the owning rival nation.</summary>
    public RivalNationState Rival { get; }

    /// <summary>Gets foreign polities observed in space or diplomacy.</summary>
    public IReadOnlyList<ObservedPolityPresence> ObservedPolities { get; }

    /// <summary>
    /// Gets the space Fog visibility at <paramref name="coord"/>.
    /// </summary>
    public VisibilityState GetVisibility(HexCoord coord) =>
        Rival.SpaceFogGrid!.TryGetVisibility(coord, out VisibilityState vis) ? vis : VisibilityState.Unexplored;

    /// <summary>
    /// Attempts to read the revealed <see cref="SpaceObjectKind"/> at <paramref name="coord"/>.
    /// </summary>
    public bool TryGetRevealedObject(HexCoord coord, out SpaceObjectKind spaceObject)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _) ||
            Rival.SpaceFogGrid!.States[index] == VisibilityState.Unexplored)
        {
            spaceObject = default;
            return false;
        }

        spaceObject = _objects[index];
        return true;
    }

    /// <summary>
    /// Attempts to read a revealed <see cref="TileResourceDeposit"/> at <paramref name="coord"/>.
    /// </summary>
    public bool TryGetRevealedDeposit(HexCoord coord, out TileResourceDeposit deposit)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _) ||
            Rival.SpaceFogGrid!.States[index] == VisibilityState.Unexplored ||
            _deposits[index] is not { } found)
        {
            deposit = default;
            return false;
        }

        deposit = found;
        return true;
    }

    /// <summary>
    /// Attempts to read a revealed <see cref="TileBorderState"/> at <paramref name="coord"/>.
    /// </summary>
    public bool TryGetRevealedBorder(HexCoord coord, out TileBorderState border)
    {
        if (_borderGrid is null ||
            !Dimensions.TryResolveAxialIndex(coord, out int index, out _) ||
            Rival.SpaceFogGrid!.States[index] == VisibilityState.Unexplored)
        {
            border = default;
            return false;
        }

        border = _borderGrid.Tiles[index];
        return true;
    }

    /// <summary>
    /// Enumerates all canonical coordinates currently revealed in <see cref="RivalNationState.SpaceFogGrid"/>.
    /// </summary>
    public IEnumerable<HexCoord> EnumerateRevealedCoords()
    {
        FogGrid fog = Rival.SpaceFogGrid!;
        for (int row = 0; row < Dimensions.Height; row++)
        {
            for (int col = 0; col < Dimensions.Width; col++)
            {
                if (fog.GetVisibility(col, row) != VisibilityState.Unexplored)
                {
                    yield return HexCoord.FromOffset(col, row);
                }
            }
        }
    }

    /// <summary>
    /// Counts how many adjacent neighbor tiles are <see cref="VisibilityState.Unexplored"/>.
    /// </summary>
    public int CountUnexploredNeighbors(HexCoord coord)
    {
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                GetVisibility(neighbor) == VisibilityState.Unexplored)
            {
                count++;
            }
        }

        return count;
    }
}

/// <summary>
/// Cross-process deterministic tie-breaking hash utilities for AI decision selection,
/// using SplitMix64 and explicit FNV-1a string hashing (never <see cref="string.GetHashCode()"/>).
/// </summary>
[CLSCompliant(false)]
public static class AiDeterministicTieBreaker
{
    /// <summary>
    /// Computes a deterministic 64-bit tie-breaker hash from <paramref name="worldSeed"/>,
    /// <paramref name="turnNumber"/>, <paramref name="civilizationId"/>, and <paramref name="decision"/>.
    /// </summary>
    public static ulong ComputeHash(
        WorldSeed worldSeed,
        int turnNumber,
        string civilizationId,
        AiTurnDecision decision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(civilizationId);
        ArgumentNullException.ThrowIfNull(decision);

        ulong h = WorldSeed.SplitMix64(worldSeed.Value ^ unchecked((ulong)turnNumber * 0x9E37_79B9_7F4A_7C15UL));
        h ^= HashStringFnv1a(civilizationId);
        h = WorldSeed.SplitMix64(h ^ unchecked((ulong)decision.ActionKind * 0xBF58_476D_1CE4_E5B9UL));
        h = WorldSeed.SplitMix64(h ^ unchecked((ulong)decision.Scale * 0x94D0_49BB_1331_11EBUL));

        if (decision.TargetCoord is { } coord)
        {
            ulong coordPack = (unchecked((uint)coord.Q) << 32) | unchecked((uint)coord.R);
            h = WorldSeed.SplitMix64(h ^ coordPack);
        }

        if (!string.IsNullOrEmpty(decision.TargetCivId))
        {
            h = WorldSeed.SplitMix64(h ^ HashStringFnv1a(decision.TargetCivId));
        }

        if (decision.TargetCrossingRegime is { } regime)
        {
            h = WorldSeed.SplitMix64(h ^ (ulong)(int)regime);
        }

        if (decision.TargetStance is { } stance)
        {
            h = WorldSeed.SplitMix64(h ^ (ulong)(int)stance);
        }

        if (decision.TargetBorderKind is { } borderKind)
        {
            h = WorldSeed.SplitMix64(h ^ (ulong)(int)borderKind);
        }

        return h;
    }

    /// <summary>
    /// Computes an invariant FNV-1a 64-bit hash over UTF-8 bytes of <paramref name="value"/>.
    /// </summary>
    public static ulong HashStringFnv1a(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        const ulong offsetBasis = 14_695_981_039_346_656_037UL;
        const ulong prime = 1_099_511_628_211UL;

        ulong hash = offsetBasis;
        foreach (byte b in Encoding.UTF8.GetBytes(value))
        {
            hash ^= b;
            hash *= prime;
        }

        return hash;
    }

    /// <summary>
    /// Compares two <see cref="AiTurnDecision"/> candidates in total deterministic order
    /// (highest <see cref="AiTurnDecision.UtilityScore"/> first, then lowest deterministic hash,
    /// then canonical field ordering).
    /// </summary>
    public static int CompareDescending(
        AiTurnDecision left,
        AiTurnDecision right,
        WorldSeed worldSeed,
        int turnNumber,
        string civilizationId)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        int scoreCmp = right.UtilityScore.CompareTo(left.UtilityScore);
        if (scoreCmp != 0)
        {
            return scoreCmp;
        }

        ulong leftHash = ComputeHash(worldSeed, turnNumber, civilizationId, left);
        ulong rightHash = ComputeHash(worldSeed, turnNumber, civilizationId, right);
        int hashCmp = leftHash.CompareTo(rightHash);
        if (hashCmp != 0)
        {
            return hashCmp;
        }

        int civCmp = StringComparer.Ordinal.Compare(left.TargetCivId, right.TargetCivId);
        if (civCmp != 0)
        {
            return civCmp;
        }

        return (
            (int)left.ActionKind,
            left.TargetCoord?.Q ?? int.MinValue,
            left.TargetCoord?.R ?? int.MinValue,
            (int)left.Scale,
            (int?)left.TargetCrossingRegime ?? -1,
            (int?)left.TargetStance ?? -1,
            (int?)left.TargetBorderKind ?? -1)
            .CompareTo((
                (int)right.ActionKind,
                right.TargetCoord?.Q ?? int.MinValue,
                right.TargetCoord?.R ?? int.MinValue,
                (int)right.Scale,
                (int?)right.TargetCrossingRegime ?? -1,
                (int?)right.TargetStance ?? -1,
                (int?)right.TargetBorderKind ?? -1));
    }
}
