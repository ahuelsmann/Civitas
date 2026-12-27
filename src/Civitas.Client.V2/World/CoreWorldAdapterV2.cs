using System.Collections.Immutable;
using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.UndoRedo;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client.V2.World;

internal sealed partial class CoreWorldAdapterV2
{
    public const float HexRadius = 1.65f;
    public const float WaterLevel = 0.48f;
    private const float Sqrt3 = 1.7320508f;
    private const int SamplesPerHexX = 3;
    private const int SamplesPerHexZ = 3;

    private static readonly HexMapDimensions DefaultEarthDimensions = new(128, 64, wrapsEastWest: true);

    private readonly MultiScaleCampaignSession _campaign;
    private readonly UndoRedoService _undoRedo = new(new EmbeddedJsonLocalizationService());
    private readonly WorldThemeV2 _theme;
    private readonly PlanetTurnSession _activeSession;
    private readonly string _planetDisplayName;
    private readonly float[] _heights;
    private readonly Color[] _biomeWeights0;
    private readonly Color[] _biomeWeights1;
    private readonly TerrainKind[] _tileTerrains;
    private readonly bool[] _riverTiles;
    private readonly TileResourceDeposit?[] _resourceDeposits;
    private readonly int _heightmapWidth;
    private readonly int _heightmapHeight;
    private readonly float _worldMinX;
    private readonly float _worldMaxX;
    private readonly float _worldMinZ;
    private readonly float _worldMaxZ;
    private readonly HexCoordV2 _initialStartHex;
    private readonly Vector2 _initialStartXZ;

    public CoreWorldAdapterV2(
        WorldSeed? seed = null,
        HexMapDimensions? dimensions = null,
        WorldThemeV2 theme = WorldThemeV2.Earth,
        HardwareBudgetV2? hardwareBudget = null,
        MultiScaleCampaignSession? restoredCampaign = null)
    {
        _theme = theme;
        WorldSeed activeSeed = restoredCampaign?.WorldSeed ?? seed ?? WorldSeed.Default;
        HexMapDimensions dims = restoredCampaign?.PlanetDimensions ?? dimensions ?? hardwareBudget?.PlanetDimensions ?? DefaultEarthDimensions;
        HexMapDimensions? galaxyDims = hardwareBudget?.GalaxyDimensions;

        _campaign = restoredCampaign ?? new MultiScaleCampaignSession(
            activeSeed,
            planetDimensions: dims,
            galaxyDimensions: galaxyDims,
            rivalCount: theme == WorldThemeV2.Earth ? 2 : 0);

        (_activeSession, _planetDisplayName) = CreateSessionForTheme(_campaign, dims, activeSeed, theme);

        PlanetTurnSession session = ActiveSession;
        int w = session.Dimensions.Width;
        int h = session.Dimensions.Height;

        _tileTerrains = session.TerrainTiles.ToArray();
        _riverTiles = session.RiverTiles.ToArray();
        _resourceDeposits = new TileResourceDeposit?[w * h];
        for (int row = 0; row < h; row++)
        {
            for (int col = 0; col < w; col++)
            {
                _resourceDeposits[(row * w) + col] = session.GetResourceDeposit(col, row);
            }
        }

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

        if (theme != WorldThemeV2.Earth)
        {
            ExoticTerrainBakerV2.BakeExoticWorldMacroRegions(
                theme,
                _heightmapWidth,
                _heightmapHeight,
                _worldMinX,
                _worldMaxX,
                _worldMinZ,
                _worldMaxZ,
                _initialStartXZ,
                _heights,
                _biomeWeights0,
                _biomeWeights1);
        }
    }

    public MultiScaleCampaignSession Campaign => _campaign;

    public PlanetTurnSession ActiveSession => _activeSession;

    public WorldThemeV2 Theme => _theme;

    public int TurnNumber => _campaign.TurnNumber;

    public string PlanetName => _planetDisplayName;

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
                string.Equals(u.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal),
                u.OwnerCivId));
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
            settlementsBuilder.Add(new SettlementRenderStateV2(HexCoordV2.FromCore(c), xz, stage, IsPlayerOwned: true));
            primarySettlementHex = HexCoordV2.FromCore(c);
            primarySettlementXZ = xz;
        }

        var rivalBordersBuilder = ImmutableArray.CreateBuilder<RivalBorderMarkerV2>();
        foreach (Civitas.Core.AI.RivalNationState rival in session.RivalNations)
        {
            foreach (HexCoord sCoord in rival.CampPositions)
            {
                Vector2 xz = EarthTerrainBakerV2.OffsetToWorldXZ(w, h, HexRadius, sCoord.ToOffset());
                settlementsBuilder.Add(new SettlementRenderStateV2(
                    HexCoordV2.FromCore(sCoord),
                    xz,
                    SettlementStage.PioneerCamp,
                    IsPlayerOwned: false,
                    OwnerCivId: rival.CivilizationId));
            }

            foreach (HexCoord sCoord in rival.CityPositions)
            {
                Vector2 xz = EarthTerrainBakerV2.OffsetToWorldXZ(w, h, HexRadius, sCoord.ToOffset());
                settlementsBuilder.Add(new SettlementRenderStateV2(
                    HexCoordV2.FromCore(sCoord),
                    xz,
                    SettlementStage.City,
                    IsPlayerOwned: false,
                    OwnerCivId: rival.CivilizationId));
            }

            foreach (HexCoord bCoord in rival.OwnedBorderCoords)
            {
                Vector2 xz = EarthTerrainBakerV2.OffsetToWorldXZ(w, h, HexRadius, bCoord.ToOffset());
                rivalBordersBuilder.Add(new RivalBorderMarkerV2(HexCoordV2.FromCore(bCoord), xz, rival.CivilizationId));
            }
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
            Theme: _theme,
            TurnNumber: _campaign.TurnNumber,
            WorldName: _planetDisplayName,
            TileTerrains: _tileTerrains,
            RiverTiles: _riverTiles,
            FogStates: session.Fog.States.ToArray(),
            ResourceDeposits: _resourceDeposits,
            Units: unitsBuilder.ToImmutable(),
            Settlements: settlementsBuilder.ToImmutable(),
            RivalBorders: rivalBordersBuilder.ToImmutable());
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

    private static (PlanetTurnSession Session, string Name) CreateSessionForTheme(
        MultiScaleCampaignSession campaign,
        HexMapDimensions dims,
        WorldSeed seed,
        WorldThemeV2 theme)
    {
        if (theme == WorldThemeV2.Earth)
        {
            return (campaign.HomePlanetSession, "Erde");
        }

        WorldSeed worldSeed = new(seed.Value + ((ulong)theme * 7919ul));
        (PlanetKind kind, PlanetBodyKind bodyKind, string name) = theme switch
        {
            WorldThemeV2.Mars => (PlanetKind.Mars, PlanetBodyKind.DesertWorld, "Mars"),
            WorldThemeV2.Moon => (PlanetKind.AridMars, PlanetBodyKind.Moon, "Mond (Luna)"),
            _ => (PlanetKind.EarthLike, PlanetBodyKind.Terrestrial, "Exoplanet Kepler-B2"),
        };

        PlanetMap map = PlanetMapGenerator.GenerateParallel(
            dims,
            kind,
            worldSeed,
            includeSampleBorder: false,
            bodyKind: bodyKind,
            useEarthTemplate: false,
            contentCatalog: campaign.ContentCatalog,
            planetArchetypeId: null);

        var session = new PlanetTurnSession(
            dims,
            map.ToTerrainArray(),
            map.Borders,
            map.StartingSettlerCoord,
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: map.ToResourceDepositArray(),
            initialStockpile: campaign.EmpireStockpile,
            progressionGraph: campaign.HomePlanetSession.Progression.Graph,
            worldSeed: worldSeed,
            bodyKind: bodyKind,
            riverTiles: map.ToRiverArray(),
            contentCatalog: campaign.ContentCatalog,
            planetArchetypeId: map.PlanetArchetypeId);

        return (session, name);
    }

    public bool TryGetResourceTooltip(HexCoordV2 hex, out string tooltip)
    {
        tooltip = string.Empty;
        if (!TryResolveAxialIndex(ActiveSession.Dimensions, hex.ToCore(), out int idx, out _))
        {
            return false;
        }

        if (ActiveSession.Fog.States[idx] == VisibilityState.Unexplored)
        {
            return false;
        }

        TileResourceDeposit? deposit = _resourceDeposits[idx];
        if (!deposit.HasValue)
        {
            return false;
        }

        TileResourceDeposit d = deposit.Value;
        string nameDe = GetGermanFlavorName(d.Flavor);
        string kindDe = GetGermanResourceKindName(d.Kind);
        tooltip = d.SecondaryKind.HasValue && d.SecondaryYieldPerTurn > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{nameDe} · +{d.YieldPerTurn} {kindDe}, +{d.SecondaryYieldPerTurn} {GetGermanResourceKindName(d.SecondaryKind.Value)}")
            : string.Create(CultureInfo.InvariantCulture, $"{nameDe} · +{d.YieldPerTurn} {kindDe}");
        return true;
    }

    private static string GetGermanFlavorName(ResourceDepositFlavor flavor) => flavor switch
    {
        ResourceDepositFlavor.Wheat => "Weizen",
        ResourceDepositFlavor.Cattle => "Rinderherde",
        ResourceDepositFlavor.Bananas => "Bananenhain",
        ResourceDepositFlavor.Dates => "Dattelpalmen",
        ResourceDepositFlavor.Fish => "Fischschwarm",
        ResourceDepositFlavor.TunaSchools => "Thunfischschwarm",
        ResourceDepositFlavor.Whales => "Wale",
        ResourceDepositFlavor.Sharks => "Haie",
        ResourceDepositFlavor.Grapes => "Weinberg",
        ResourceDepositFlavor.Gold => "Goldader",
        ResourceDepositFlavor.Gems => "Edelsteine",
        ResourceDepositFlavor.Spices => "Gewürze",
        ResourceDepositFlavor.Pearls => "Perlenbank",
        ResourceDepositFlavor.AncientRuins => "Antike Ruinen",
        ResourceDepositFlavor.Stone => "Steinbruch",
        ResourceDepositFlavor.Iron => "Eisenerz",
        ResourceDepositFlavor.Hardwood => "Edelholz",
        ResourceDepositFlavor.Coal => "Kohleflöz",
        ResourceDepositFlavor.Oil => "Erdölquelle",
        ResourceDepositFlavor.Uranium => "Uranerz",
        ResourceDepositFlavor.GeothermalVent => "Geothermie",
        ResourceDepositFlavor.Horses => "Wildpferde",
        ResourceDepositFlavor.Deer => "Wild",
        ResourceDepositFlavor.Cacao => "Kakao",
        ResourceDepositFlavor.Copper => "Kupfererz",
        ResourceDepositFlavor.Salt => "Salzfeld",
        ResourceDepositFlavor.Quartz => "Quarzader",
        ResourceDepositFlavor.Crabs => "Krabbenbank",
        ResourceDepositFlavor.Furs => "Pelzwild",
        ResourceDepositFlavor.WaterIce => "Wassereis",
        ResourceDepositFlavor.RareEarths => "Seltene Erden",
        ResourceDepositFlavor.IronOxide => "Eisenoxid",
        ResourceDepositFlavor.IceCraters => "Eiskrater",
        ResourceDepositFlavor.AncientTreasure => "Antiker Schatz",
        _ => flavor.GetDisplayName(),
    };

    private static string GetGermanResourceKindName(ResourceKind kind) => kind switch
    {
        ResourceKind.Food => "Nahrung",
        ResourceKind.Materials => "Material",
        ResourceKind.Energy => "Energie",
        ResourceKind.Credits => "Credits",
        ResourceKind.SpaceMetals => "Raummetall",
        ResourceKind.FusionFuel => "Fusionsstoff",
        ResourceKind.Exotics => "Exotik",
        _ => kind.GetDisplayName(),
    };
}
