using System.Collections.Immutable;
using Civitas.Application.Localization;
using Civitas.Application.UndoRedo;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client.V2.World;

internal sealed class CoreWorldAdapterV2
{
    public const float HexRadius = 1.65f;
    public const float WaterLevel = 0.48f;
    private const float Sqrt3 = 1.7320508f;
    private const int SamplesPerHexX = 5;
    private const int SamplesPerHexZ = 5;

    private readonly MultiScaleCampaignSession _campaign;
    private readonly UndoRedoService _undoRedo = new(new EmbeddedJsonLocalizationService());
    private readonly float[] _heights;
    private readonly Color[] _biomeWeights0;
    private readonly Color[] _biomeWeights1;
    private readonly TerrainKind[] _tileTerrains;
    private readonly bool[] _riverTiles;
    private readonly int _heightmapWidth;
    private readonly int _heightmapHeight;
    private readonly float _worldMinX;
    private readonly float _worldMaxX;
    private readonly float _worldMinZ;
    private readonly float _worldMaxZ;
    private readonly HexCoordV2 _initialStartHex;
    private readonly Vector2 _initialStartXZ;

    public CoreWorldAdapterV2(WorldSeed? seed = null, HexMapDimensions? dimensions = null)
    {
        WorldSeed activeSeed = seed ?? WorldSeed.Default;
        HexMapDimensions dims = dimensions ?? HexMapDimensions.Compact; // 64x32 real Earth continents

        _campaign = new MultiScaleCampaignSession(
            activeSeed,
            planetDimensions: dims,
            rivalCount: 0);

        PlanetTurnSession session = ActiveSession;
        int w = session.Dimensions.Width;
        int h = session.Dimensions.Height;

        _tileTerrains = session.TerrainTiles.ToArray();
        _riverTiles = session.RiverTiles.ToArray();

        _heightmapWidth = (w * SamplesPerHexX) + 1;
        _heightmapHeight = (h * SamplesPerHexZ) + 1;

        float halfW = (HexRadius * Sqrt3 * (w * 0.5f)) + (HexRadius * 1.4f);
        float halfH = (HexRadius * 1.5f * (h * 0.5f)) + (HexRadius * 1.4f);
        _worldMinX = -halfW;
        _worldMaxX = halfW;
        _worldMinZ = -halfH;
        _worldMaxZ = halfH;

        _initialStartHex = HexCoordV2.FromCore(session.Settler.Position);
        _initialStartXZ = EarthTerrainBakerV2.OffsetToWorldXZ(w, h, HexRadius, _initialStartHex.ToCore().ToOffset());

        _heights = new float[_heightmapWidth * _heightmapHeight];
        _biomeWeights0 = new Color[_heightmapWidth * _heightmapHeight];
        _biomeWeights1 = new Color[_heightmapWidth * _heightmapHeight];

        EarthTerrainBakerV2.BakeContinuousEarthHeightAndBiomes(
            w,
            h,
            _heightmapWidth,
            _heightmapHeight,
            HexRadius,
            WaterLevel,
            _worldMinX,
            _worldMaxX,
            _worldMinZ,
            _worldMaxZ,
            _initialStartXZ,
            _tileTerrains,
            _riverTiles,
            _heights,
            _biomeWeights0,
            _biomeWeights1);
    }

    public PlanetTurnSession ActiveSession => _campaign.ActivePlanetSession;

    public int TurnNumber => _campaign.TurnNumber;

    public string PlanetName => _campaign.ActivePlanetDescriptor.Name;

    public HexCoordV2 StartingHex => _initialStartHex;

    public Vector2 StartingWorldXZ => _initialStartXZ;

    public PlanetaryUnitState? GetPrimaryPlayerSettler()
    {
        foreach (PlanetaryUnitState unit in ActiveSession.Units)
        {
            if (unit.IsAlive &&
                unit.Kind == UnitKind.Settler &&
                string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                return unit;
            }
        }

        return null;
    }

    public PlanetaryUnitState? FindPlayerUnitAt(HexCoordV2 hex)
    {
        if (!TryResolveAxialIndex(ActiveSession.Dimensions, hex.ToCore(), out _, out HexCoord canonical))
        {
            return null;
        }

        foreach (PlanetaryUnitState unit in ActiveSession.Units)
        {
            if (unit.IsAlive &&
                unit.Position == canonical &&
                string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                return unit;
            }
        }

        return null;
    }

    public ImmutableArray<HexCoordV2> ComputeReachableHexes(int unitId)
    {
        PlanetTurnSession session = ActiveSession;
        if (!session.TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive || unit.MovementPoints <= 0)
        {
            return [];
        }

        HexMapDimensions dims = session.Dimensions;
        UnitDomain domain = unit.Spec.Domain;
        var visitedCost = new Dictionary<int, int>();
        var queue = new PriorityQueue<(HexCoord Coord, int Cost), int>();

        if (!TryResolveAxialIndex(dims, unit.Position, out int startIdx, out HexCoord canonicalStart))
        {
            return [];
        }

        visitedCost[startIdx] = 0;
        queue.Enqueue((canonicalStart, 0), 0);

        var reachable = ImmutableArray.CreateBuilder<HexCoordV2>();
        reachable.Add(HexCoordV2.FromCore(canonicalStart));

        while (queue.Count > 0)
        {
            (HexCoord curr, int cost) = queue.Dequeue();
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!dims.TryResolveNeighbor(curr, dir, out HexCoord neighbor) ||
                    !TryResolveAxialIndex(dims, neighbor, out int nIdx, out HexCoord canonicalNeighbor))
                {
                    continue;
                }

                TerrainKind terrain = _tileTerrains[nIdx];
                if (!GameContentCatalog.IsTerrainPassableForUnit(session.ContentCatalog, domain, terrain))
                {
                    continue;
                }

                int stepCost = GameContentCatalog.GetTerrainMovementCostForUnit(session.ContentCatalog, domain, terrain);
                int nextCost = cost + stepCost;
                if (nextCost > unit.MovementPoints)
                {
                    continue;
                }

                if (visitedCost.TryGetValue(nIdx, out int existingCost) && existingCost <= nextCost)
                {
                    continue;
                }

                visitedCost[nIdx] = nextCost;
                reachable.Add(HexCoordV2.FromCore(canonicalNeighbor));
                queue.Enqueue((canonicalNeighbor, nextCost), nextCost);
            }
        }

        return reachable.ToImmutable();
    }

    public ImmutableArray<HexCoordV2> ComputePlannedPath(int unitId, HexCoordV2 goalHex, out int totalMpCost)
    {
        totalMpCost = 0;
        PlanetTurnSession session = ActiveSession;
        if (!session.TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive)
        {
            return [];
        }

        HexPathResult path = session.FindUnitPath(unitId, goalHex.ToCore(), maskUnexplored: false);
        if (!path.IsReachable || path.Steps.Count == 0)
        {
            return [];
        }

        totalMpCost = path.TotalCost;
        var builder = ImmutableArray.CreateBuilder<HexCoordV2>(path.Steps.Count + 1);
        builder.Add(HexCoordV2.FromCore(unit.Position));
        foreach (HexCoord step in path.Steps)
        {
            builder.Add(HexCoordV2.FromCore(step));
        }

        return builder.ToImmutable();
    }

    public bool TryMoveUnit(int unitId, HexCoordV2 goalHex, out ImmutableArray<HexCoordV2> traversedPath)
    {
        traversedPath = [];
        PlanetTurnSession session = ActiveSession;
        if (!session.TryGetUnit(unitId, out PlanetaryUnitState? unit) || !unit.IsAlive)
        {
            return false;
        }

        HexPathResult path = session.FindUnitPath(unitId, goalHex.ToCore(), maskUnexplored: false);
        if (!path.IsReachable || path.Steps.Count == 0)
        {
            return false;
        }

        HexCoord startCoord = unit.Position;
        var cmd = new MoveUnitCommand(session, unitId, path.Steps);
        if (!_undoRedo.Execute(cmd))
        {
            return false;
        }

        var builder = ImmutableArray.CreateBuilder<HexCoordV2>(path.Steps.Count + 1);
        builder.Add(HexCoordV2.FromCore(startCoord));
        foreach (HexCoord step in path.Steps)
        {
            builder.Add(HexCoordV2.FromCore(step));
        }

        traversedPath = builder.ToImmutable();
        return true;
    }

    public bool CanFoundSettlement()
    {
        PlanetaryUnitState? settler = GetPrimaryPlayerSettler();
        return settler is not null &&
               ActiveSession.GetSettlementStage(settler.Position) == SettlementStage.None;
    }

    public bool TryFoundSettlement(out HexCoordV2 foundedHex)
    {
        foundedHex = default;
        PlanetaryUnitState? settler = GetPrimaryPlayerSettler();
        if (settler is null)
        {
            return false;
        }

        HexCoord pos = settler.Position;
        var cmd = new SettleCommand(ActiveSession);
        if (!_undoRedo.Execute(cmd))
        {
            return false;
        }

        foundedHex = HexCoordV2.FromCore(pos);
        return true;
    }

    public void EndTurn() => _campaign.EndTurn();

    public WorldRenderSnapshotV2 ProjectSnapshot(
        int? selectedUnitId = null,
        ImmutableArray<HexCoordV2> plannedPath = default)
    {
        PlanetTurnSession session = ActiveSession;
        int w = session.Dimensions.Width;
        int h = session.Dimensions.Height;

        var unitsBuilder = ImmutableArray.CreateBuilder<UnitRenderStateV2>();
        foreach (PlanetaryUnitState u in session.Units)
        {
            if (!u.IsAlive)
            {
                continue;
            }

            Vector2 xz = EarthTerrainBakerV2.OffsetToWorldXZ(w, h, HexRadius, u.Position.ToOffset());
            unitsBuilder.Add(new UnitRenderStateV2(
                u.Id,
                u.Kind,
                HexCoordV2.FromCore(u.Position),
                xz,
                u.MovementPoints,
                u.MaxMovementPoints,
                string.Equals(u.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal)));
        }

        var settlementsBuilder = ImmutableArray.CreateBuilder<SettlementRenderStateV2>();
        HexCoordV2 primarySettlementHex = _initialStartHex;
        Vector2 primarySettlementXZ = _initialStartXZ;
        foreach ((int tileIdx, SettlementStage stage) in session.Settlements)
        {
            if (stage == SettlementStage.None)
            {
                continue;
            }

            int col = tileIdx % w;
            int row = tileIdx / w;
            HexCoord c = HexCoord.FromOffset(col, row);
            Vector2 xz = EarthTerrainBakerV2.OffsetToWorldXZ(w, h, HexRadius, (col, row));
            settlementsBuilder.Add(new SettlementRenderStateV2(HexCoordV2.FromCore(c), xz, stage));
            primarySettlementHex = HexCoordV2.FromCore(c);
            primarySettlementXZ = xz;
        }

        ImmutableArray<HexCoordV2> reachable = selectedUnitId.HasValue
            ? ComputeReachableHexes(selectedUnitId.Value)
            : [];

        HexCoordV2 settlerHex = session.Settler.IsAlive
            ? HexCoordV2.FromCore(session.Settler.Position)
            : primarySettlementHex;

        return new WorldRenderSnapshotV2(
            GridWidth: w,
            GridHeight: h,
            HexRadius: HexRadius,
            WorldMinX: _worldMinX,
            WorldMaxX: _worldMaxX,
            WorldMinZ: _worldMinZ,
            WorldMaxZ: _worldMaxZ,
            WaterLevel: WaterLevel,
            HeightmapWidth: _heightmapWidth,
            HeightmapHeight: _heightmapHeight,
            Heights: _heights,
            BiomeWeights: _biomeWeights0,
            BiomeWeightsExtra: _biomeWeights1,
            SettlementHex: primarySettlementHex,
            SettlementCenterXZ: primarySettlementXZ + new Vector2(-1.05f, -0.55f),
            CampfireXZ: primarySettlementXZ + new Vector2(0.55f, 0.72f),
            FordCenterXZ: new Vector2(9999f, 9999f),
            RiffleCenterXZ: new Vector2(9999f, 9999f),
            DirtPathPoints: [],
            RiverCenterPoints: [],
            SettlerUnitHex: settlerHex,
            ReachableHexes: reachable,
            PlannedPathHexes: plannedPath.IsDefault ? [] : plannedPath,
            Features: [],
            IsRealEarth: true,
            TurnNumber: _campaign.TurnNumber,
            WorldName: _campaign.ActivePlanetDescriptor.Name,
            TileTerrains: _tileTerrains,
            RiverTiles: _riverTiles,
            FogStates: session.Fog.States.ToArray(),
            Units: unitsBuilder.ToImmutable(),
            Settlements: settlementsBuilder.ToImmutable());
    }

    public Image BuildFogImage() =>
        EarthTerrainBakerV2.BuildFogImage(
            ActiveSession.Dimensions.Width,
            ActiveSession.Dimensions.Height,
            HexRadius,
            _worldMinX,
            _worldMaxX,
            _worldMinZ,
            _worldMaxZ,
            ActiveSession.Fog.States);

    private static bool TryResolveAxialIndex(
        HexMapDimensions dims,
        HexCoord coord,
        out int index,
        out HexCoord canonical)
    {
        (int col, int row) = coord.ToOffset();
        if (!dims.IsRowInBounds(row))
        {
            index = -1;
            canonical = default;
            return false;
        }

        int resolvedCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : col;
        if (!dims.IsOffsetInBounds(resolvedCol, row))
        {
            index = -1;
            canonical = default;
            return false;
        }

        index = (row * dims.Width) + resolvedCol;
        canonical = HexCoord.FromOffset(resolvedCol, row);
        return true;
    }
}
