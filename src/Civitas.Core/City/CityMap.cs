using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Core.City;

/// <summary>
/// Non-wrapping Pointy-Top hex city interior map (<c>15x15</c>) inspired by SimCity 2000,
/// supporting road networks, Green/Blue/Yellow R/C/I zones, unique landmarks, a classic build queue,
/// deterministic zone growth, and planetary resource/Spaceport integration.
/// </summary>
public sealed partial class CityMap
{
    /// <summary>Default city grid width in hexes.</summary>
    public const int DefaultWidth = 15;

    /// <summary>Default city grid height in hexes.</summary>
    public const int DefaultHeight = 15;

    /// <summary>Base population sustained by the central Town Hall.</summary>
    public const int BasePopulation = 100;

    private static readonly ResourceYield RoadCostValue = new(materials: 1, credits: 2);
    private static readonly ResourceYield ZoneCostValue = new(credits: 4);

    private readonly CityTileState[] _tiles;
    private readonly List<CityBuildQueueItem> _buildQueue = [];
    private readonly ReadOnlyCollection<CityBuildQueueItem> _readOnlyBuildQueue;

    /// <summary>
    /// Initializes a deterministic <see cref="CityMap"/> seeded from (<paramref name="worldSeed"/>, <paramref name="planetCoord"/>)
    /// with a central <see cref="CityLandmarkKind.TownHall"/> and starter road stub.
    /// </summary>
    [CLSCompliant(false)]
    public CityMap(WorldSeed worldSeed, HexCoord planetCoord)
    {
        Dimensions = new HexMapDimensions(DefaultWidth, DefaultHeight, wrapsEastWest: false);
        PlanetCoord = planetCoord;
        TownHallCoord = HexCoord.FromOffset(DefaultWidth / 2, DefaultHeight / 2);

        ulong coordSalt = unchecked(
            (((ulong)(uint)planetCoord.Q << 32) | (uint)planetCoord.R)
            ^ 0x4349_5459_4D41_5001UL);
        CitySeed = worldSeed.Derive(coordSalt);

        _tiles = new CityTileState[Dimensions.TotalTiles];
        for (int row = 0; row < Dimensions.Height; row++)
        {
            for (int col = 0; col < Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                int index = (row * Dimensions.Width) + col;
                _tiles[index] = new CityTileState(coord);
            }
        }

        int townHallIndex = Dimensions.ResolveAxialIndex(TownHallCoord, out _);
        _tiles[townHallIndex] = new CityTileState(TownHallCoord, hasRoad: true, landmark: CityLandmarkKind.TownHall);

        HexDirection primaryDir = (HexDirection)CitySeed.NextInt(1, 6);
        PlaceStarterRoadStub(primaryDir);
        PlaceStarterRoadStub(primaryDir.Opposite());

        _readOnlyBuildQueue = _buildQueue.AsReadOnly();
        Population = BasePopulation;
    }

    /// <summary>Gets the non-wrapping local hex dimensions (<c>15x15</c>).</summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>Gets the planetary hex coordinate where this city is located.</summary>
    public HexCoord PlanetCoord { get; }

    /// <summary>Gets the central immutable <see cref="CityLandmarkKind.TownHall"/> coordinate.</summary>
    public HexCoord TownHallCoord { get; }

    /// <summary>Gets the deterministic seed derived from the planetary world seed and coordinate.</summary>
    [CLSCompliant(false)]
    public WorldSeed CitySeed { get; }

    /// <summary>Gets the current city population.</summary>
    public int Population { get; private set; }

    /// <summary>Gets whether this city has built an operational <see cref="CityLandmarkKind.Spaceport"/>.</summary>
    public bool HasSpaceport { get; private set; }

    /// <summary>Gets all city tiles in row-major odd-r offset order.</summary>
    public ReadOnlySpan<CityTileState> Tiles => _tiles;

    /// <summary>Gets the resource cost required to pave a single road hex.</summary>
    public static ResourceYield RoadCost => RoadCostValue;

    /// <summary>Returns the resource cost required to assign <paramref name="zone"/>.</summary>
    public static ResourceYield GetZoneCost(CityZoneKind zone)
    {
        if (!Enum.IsDefined(zone))
        {
            throw new ArgumentOutOfRangeException(nameof(zone), zone, "CityZoneKind must be a defined enum value.");
        }

        if (zone == CityZoneKind.None)
        {
            throw new ArgumentException("Cannot query build cost for CityZoneKind.None.", nameof(zone));
        }

        return ZoneCostValue;
    }

    /// <summary>Gets the resource cost required to construct <paramref name="landmark"/>.</summary>
    public static ResourceYield GetLandmarkCost(CityLandmarkKind landmark) =>
        GetLandmarkCost(landmark, contentCatalog: null);

    /// <summary>
    /// Returns the resource cost required to construct <paramref name="landmark"/>,
    /// consulting <paramref name="contentCatalog"/> when supplied.
    /// </summary>
    public static ResourceYield GetLandmarkCost(CityLandmarkKind landmark, IGameContentCatalog? contentCatalog)
    {
        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (landmark is CityLandmarkKind.None or CityLandmarkKind.TownHall)
        {
            throw new ArgumentException($"Landmark '{landmark}' cannot be constructed.", nameof(landmark));
        }

        if (contentCatalog is not null &&
            contentCatalog.TryGetCityBuildingByLandmark(landmark, out CityBuildingDefinition? def))
        {
            return def.BuildCost;
        }

        return landmark switch
        {
            CityLandmarkKind.Granary => new ResourceYield(materials: 4, credits: 8),
            CityLandmarkKind.Marketplace => new ResourceYield(materials: 4, credits: 10),
            CityLandmarkKind.Barracks => new ResourceYield(materials: 6, credits: 12),
            CityLandmarkKind.University => new ResourceYield(materials: 6, energy: 2, credits: 16),
            CityLandmarkKind.PowerPlant => new ResourceYield(materials: 8, credits: 14),
            CityLandmarkKind.Spaceport => new ResourceYield(materials: 12, energy: 6, credits: 24),
            CityLandmarkKind.Library => new ResourceYield(materials: 4, credits: 12),
            CityLandmarkKind.Workshop => new ResourceYield(materials: 5, credits: 8),
            CityLandmarkKind.CityWall => new ResourceYield(materials: 8, credits: 10),
            _ => throw new ArgumentException($"Landmark '{landmark}' cannot be constructed.", nameof(landmark)),
        };
    }

    /// <summary>Gets the flat per-turn resource bonus granted by <paramref name="landmark"/>.</summary>
    public static ResourceYield GetLandmarkBonusYield(CityLandmarkKind landmark) =>
        GetLandmarkBonusYield(landmark, contentCatalog: null);

    /// <summary>
    /// Gets the flat per-turn resource bonus granted by <paramref name="landmark"/>,
    /// consulting <paramref name="contentCatalog"/> when supplied.
    /// </summary>
    public static ResourceYield GetLandmarkBonusYield(CityLandmarkKind landmark, IGameContentCatalog? contentCatalog)
    {
        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (contentCatalog is not null &&
            contentCatalog.TryGetCityBuildingByLandmark(landmark, out CityBuildingDefinition? def))
        {
            return def.YieldBonus;
        }

        return landmark switch
        {
            CityLandmarkKind.Granary => new ResourceYield(food: 3),
            CityLandmarkKind.Marketplace => new ResourceYield(credits: 4),
            CityLandmarkKind.Barracks => new ResourceYield(materials: 2, credits: 1),
            CityLandmarkKind.University => new ResourceYield(credits: 5),
            CityLandmarkKind.PowerPlant => new ResourceYield(energy: 4),
            CityLandmarkKind.Spaceport => new ResourceYield(energy: 2, credits: 3),
            CityLandmarkKind.Library => new ResourceYield(credits: 3),
            CityLandmarkKind.Workshop => new ResourceYield(materials: 3),
            CityLandmarkKind.CityWall => new ResourceYield(materials: 1, credits: 1),
            _ => ResourceYield.Zero,
        };
    }

    /// <summary>Gets the <see cref="CityTileState"/> at canonical offset coordinates <c>(col, row)</c>.</summary>
    public CityTileState GetTile(int col, int row) =>
        _tiles[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>Gets the <see cref="CityTileState"/> at <paramref name="coord"/>.</summary>
    public CityTileState GetTile(HexCoord coord) =>
        _tiles[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>Attempts to get the <see cref="CityTileState"/> at <paramref name="coord"/>.</summary>
    public bool TryGetTile(HexCoord coord, out CityTileState tile)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            tile = default;
            return false;
        }

        tile = _tiles[index];
        return true;
    }

    /// <summary>Returns whether <paramref name="landmark"/> is currently present in the city.</summary>
    public bool HasLandmark(CityLandmarkKind landmark)
    {
        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (landmark == CityLandmarkKind.None)
        {
            return false;
        }

        for (int i = 0; i < _tiles.Length; i++)
        {
            if (_tiles[i].Landmark == landmark)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Attempts to build a road at <paramref name="coord"/> using <paramref name="stockpile"/>.
    /// Rejects out-of-bounds tiles, existing roads, zones, and landmarks (including <see cref="CityLandmarkKind.TownHall"/>).
    /// </summary>
    public bool TryBuildRoad(HexCoord coord, ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out HexCoord canonical))
        {
            return false;
        }

        CityTileState existing = _tiles[index];
        if (!existing.IsEmpty || HasQueuedItemAt(canonical))
        {
            return false;
        }

        if (!stockpile.TrySpend(RoadCostValue))
        {
            return false;
        }

        _tiles[index] = new CityTileState(canonical, hasRoad: true);
        RecalculatePopulation(ComputeConnectivity());
        return true;
    }

    /// <summary>
    /// Attempts to assign <paramref name="zone"/> to an open hex at <paramref name="coord"/> using <paramref name="stockpile"/>.
    /// Rejects out-of-bounds tiles, roads, landmarks, and already-zoned tiles.
    /// </summary>
    public bool TryAssignZone(HexCoord coord, CityZoneKind zone, ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        if (!Enum.IsDefined(zone))
        {
            throw new ArgumentOutOfRangeException(nameof(zone), zone, "CityZoneKind must be a defined enum value.");
        }

        if (zone == CityZoneKind.None)
        {
            return false;
        }

        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out HexCoord canonical))
        {
            return false;
        }

        if (!_tiles[index].IsEmpty || HasQueuedItemAt(canonical))
        {
            return false;
        }

        if (!stockpile.TrySpend(ZoneCostValue))
        {
            return false;
        }

        _tiles[index] = new CityTileState(canonical, zone: zone);
        if (zone == CityZoneKind.Residential)
        {
            RecalculatePopulation(ComputeConnectivity());
        }

        return true;
    }

    /// <summary>
    /// Attempts to build a unique <paramref name="landmark"/> at an open hex <paramref name="coord"/> using <paramref name="stockpile"/>.
    /// Building <see cref="CityLandmarkKind.Spaceport"/> sets <see cref="HasSpaceport"/> to <see langword="true"/>.
    /// </summary>
    public bool TryBuildLandmark(HexCoord coord, CityLandmarkKind landmark, ResourceStockpile stockpile) =>
        TryBuildLandmark(coord, landmark, stockpile, contentCatalog: null);

    /// <summary>
    /// Attempts to build a unique <paramref name="landmark"/> at an open hex <paramref name="coord"/> using <paramref name="stockpile"/>
    /// and optional <paramref name="contentCatalog"/> costs.
    /// </summary>
    public bool TryBuildLandmark(
        HexCoord coord,
        CityLandmarkKind landmark,
        ResourceStockpile stockpile,
        IGameContentCatalog? contentCatalog)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (landmark is CityLandmarkKind.None or CityLandmarkKind.TownHall)
        {
            return false;
        }

        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out HexCoord canonical))
        {
            return false;
        }

        if (!_tiles[index].IsEmpty || HasLandmark(landmark) || IsLandmarkQueued(landmark) || HasQueuedItemAt(canonical))
        {
            return false;
        }

        ResourceYield cost = GetLandmarkCost(landmark, contentCatalog);
        if (!stockpile.TrySpend(cost))
        {
            return false;
        }

        PlaceLandmarkDirect(index, canonical, landmark, contentCatalog);
        return true;
    }

    /// <summary>
    /// Clears a player-built road, zone, or non-TownHall landmark at <paramref name="coord"/>.
    /// Never removes <see cref="CityLandmarkKind.TownHall"/>.
    /// </summary>
    public bool TryClearTile(HexCoord coord, IGameContentCatalog? contentCatalog = null)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out HexCoord canonical))
        {
            return false;
        }

        CityTileState existing = _tiles[index];
        if (existing.IsEmpty || existing.Landmark == CityLandmarkKind.TownHall)
        {
            return false;
        }

        _tiles[index] = new CityTileState(canonical);
        if (existing.Landmark == CityLandmarkKind.Spaceport)
        {
            HasSpaceport = false;
        }

        if (existing.HasRoad ||
            existing.Zone == CityZoneKind.Residential ||
            (existing.Landmark != CityLandmarkKind.None && GetLandmarkPopulationBonus(existing.Landmark, contentCatalog) > 0))
        {
            RecalculatePopulation(ComputeConnectivity(), contentCatalog);
        }

        return true;
    }

    /// <summary>
    /// Determines whether <paramref name="coord"/> is connected to <see cref="TownHallCoord"/> via deterministic BFS
    /// along road tiles (or is directly adjacent to a connected road / Town Hall).
    /// </summary>
    public bool IsConnectedToTownHall(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int targetIndex, out _))
        {
            return false;
        }

        bool[] connected = ComputeConnectivity();
        return connected[targetIndex];
    }

    /// <summary>
    /// Computes the directional road connection mask for rendering and autotiling at <paramref name="coord"/>.
    /// </summary>
    public HexEdgeMask GetRoadConnectionMask(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out HexCoord canonical) ||
            !_tiles[index].HasRoad)
        {
            return HexEdgeMask.None;
        }

        HexEdgeMask mask = HexEdgeMask.None;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (Dimensions.TryResolveNeighbor(canonical, dir, out HexCoord neighbor) &&
                Dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out _) &&
                _tiles[neighborIndex].HasRoad)
            {
                mask = mask.WithEdge(dir);
            }
        }

        return mask;
    }

    /// <summary>
    /// Calculates the deterministic per-turn <see cref="ResourceYield"/> from all road-connected developed zones
    /// and built landmarks.
    /// </summary>
    public ResourceYield CalculateTurnYield() =>
        CalculateTurnYield(contentCatalog: null);

    /// <summary>
    /// Calculates the deterministic per-turn <see cref="ResourceYield"/> from all road-connected developed zones
    /// and built landmarks, consulting <paramref name="contentCatalog"/> when supplied.
    /// </summary>
    public ResourceYield CalculateTurnYield(IGameContentCatalog? contentCatalog)
    {
        bool[] connected = ComputeConnectivity();
        bool hasGranary = HasLandmark(CityLandmarkKind.Granary);
        bool hasMarketplace = HasLandmark(CityLandmarkKind.Marketplace);
        bool hasLibrary = HasLandmark(CityLandmarkKind.Library);
        bool hasPowerPlant = HasLandmark(CityLandmarkKind.PowerPlant);
        bool hasWorkshop = HasLandmark(CityLandmarkKind.Workshop);

        long food = 0;
        long materials = 0;
        long energy = 0;
        long credits = 0;
        long spaceMetals = 0;
        long fusionFuel = 0;
        long exotics = 0;

        for (int i = 0; i < _tiles.Length; i++)
        {
            CityTileState tile = _tiles[i];
            if (tile.Landmark != CityLandmarkKind.None)
            {
                ResourceYield landmarkYield = GetLandmarkBonusYield(tile.Landmark, contentCatalog);
                food += landmarkYield.Food;
                materials += landmarkYield.Materials;
                energy += landmarkYield.Energy;
                credits += landmarkYield.Credits;
                spaceMetals += landmarkYield.SpaceMetals;
                fusionFuel += landmarkYield.FusionFuel;
                exotics += landmarkYield.Exotics;
                continue;
            }

            if (tile.Zone == CityZoneKind.None || tile.DevelopmentLevel <= 0 || !connected[i])
            {
                continue;
            }

            int level = tile.DevelopmentLevel;
            switch (tile.Zone)
            {
                case CityZoneKind.Residential:
                    food += level + (hasGranary ? 1 : 0);
                    break;
                case CityZoneKind.Commercial:
                    credits += level + (hasMarketplace ? 1 : 0) + (hasLibrary ? 1 : 0);
                    break;
                case CityZoneKind.Industrial:
                    materials += level + (hasPowerPlant ? 1 : 0) + (hasWorkshop ? 1 : 0);
                    break;
            }
        }

        return new ResourceYield(
            ClampYieldComponent(food),
            ClampYieldComponent(materials),
            ClampYieldComponent(energy),
            ClampYieldComponent(credits),
            ClampYieldComponent(spaceMetals),
            ClampYieldComponent(fusionFuel),
            ClampYieldComponent(exotics));
    }

    private static int ClampYieldComponent(long value) =>
        (int)Math.Clamp(value, 0L, int.MaxValue);

    /// <summary>
    /// Captures an immutable in-memory snapshot of this city's tile layout, population, spaceport state, and build queue.
    /// </summary>
    public CityMapSnapshot CaptureSnapshot() =>
        new(PlanetCoord, CitySeed, _tiles, Population, HasSpaceport, [.. _buildQueue]);

    /// <summary>
    /// Restores this city's tile layout, population, spaceport state, and build queue from <paramref name="snapshot"/>.
    /// </summary>
    public void RestoreSnapshot(CityMapSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.PlanetCoord != PlanetCoord || snapshot.CitySeed != CitySeed || snapshot.Tiles.Count != _tiles.Length)
        {
            throw new ArgumentException("Snapshot belongs to a different CityMap instance.", nameof(snapshot));
        }

        for (int i = 0; i < _tiles.Length; i++)
        {
            _tiles[i] = snapshot.Tiles[i];
        }

        Population = snapshot.Population;
        HasSpaceport = snapshot.HasSpaceport;
        _buildQueue.Clear();
        _buildQueue.AddRange(snapshot.BuildQueue);
    }

    /// <summary>
    /// Advances the city by one turn: deterministically grows road-connected zones within Energy thresholds
    /// (<c>0 -&gt; 1</c> free, <c>1 -&gt; 2</c> requires Energy &gt;= 2, <c>2 -&gt; 3</c> requires Energy &gt;= 4),
    /// progresses the active build queue item by 1 turn, and recalculates <see cref="Population"/>.
    /// </summary>
    public void AdvanceTurn(int externalEnergy = 0, IGameContentCatalog? contentCatalog = null) =>
        _ = AdvanceTurnAndCollectCompleted(externalEnergy, contentCatalog);

    /// <summary>
    /// Advances the city by one turn and returns any <see cref="CityBuildQueueItem"/> completed on this turn.
    /// </summary>
    public CityBuildQueueItem? AdvanceTurnAndCollectCompleted(int externalEnergy = 0, IGameContentCatalog? contentCatalog = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(externalEnergy);

        bool[] connected = ComputeConnectivity();
        long totalEnergy = (long)CalculateTurnYield(contentCatalog).Energy + externalEnergy;

        for (int i = 0; i < _tiles.Length; i++)
        {
            CityTileState tile = _tiles[i];
            if (tile.Zone == CityZoneKind.None || !connected[i] || tile.DevelopmentLevel >= CityTileState.MaxDevelopmentLevel)
            {
                continue;
            }

            bool canGrow = tile.DevelopmentLevel switch
            {
                0 => true,
                1 => totalEnergy >= 2,
                2 => totalEnergy >= 4,
                _ => false,
            };

            if (canGrow)
            {
                _tiles[i] = tile.WithDevelopmentLevel(tile.DevelopmentLevel + 1);
            }
        }

        CityBuildQueueItem? completed = AdvanceBuildQueueOneTurn(contentCatalog);
        RecalculatePopulation(connected, contentCatalog);
        return completed;
    }

    private void PlaceStarterRoadStub(HexDirection direction)
    {
        if (!Dimensions.TryResolveNeighbor(TownHallCoord, direction, out HexCoord neighbor))
        {
            return;
        }

        int index = Dimensions.ResolveAxialIndex(neighbor, out HexCoord canonical);
        if (_tiles[index].IsEmpty)
        {
            _tiles[index] = new CityTileState(canonical, hasRoad: true);
        }
    }

    private bool[] ComputeConnectivity()
    {
        bool[] roadReached = new bool[_tiles.Length];
        var queue = new Queue<int>();

        int townHallIndex = Dimensions.ResolveAxialIndex(TownHallCoord, out _);
        roadReached[townHallIndex] = true;
        queue.Enqueue(townHallIndex);

        while (queue.Count > 0)
        {
            int currentIndex = queue.Dequeue();
            HexCoord currentCoord = _tiles[currentIndex].Coord;

            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!Dimensions.TryResolveNeighbor(currentCoord, dir, out HexCoord neighbor))
                {
                    continue;
                }

                int neighborIndex = Dimensions.ResolveAxialIndex(neighbor, out _);
                if (!roadReached[neighborIndex] && _tiles[neighborIndex].HasRoad)
                {
                    roadReached[neighborIndex] = true;
                    queue.Enqueue(neighborIndex);
                }
            }
        }

        bool[] connected = new bool[_tiles.Length];
        for (int i = 0; i < _tiles.Length; i++)
        {
            if (roadReached[i])
            {
                connected[i] = true;
                continue;
            }

            HexCoord coord = _tiles[i].Coord;
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
                {
                    int neighborIndex = Dimensions.ResolveAxialIndex(neighbor, out _);
                    if (roadReached[neighborIndex])
                    {
                        connected[i] = true;
                        break;
                    }
                }
            }
        }

        return connected;
    }

    private void RecalculatePopulation(bool[] connected, IGameContentCatalog? contentCatalog = null)
    {
        bool hasGranary = HasLandmark(CityLandmarkKind.Granary);
        long population = BasePopulation;

        for (int i = 0; i < _tiles.Length; i++)
        {
            CityTileState tile = _tiles[i];
            if (tile.Landmark != CityLandmarkKind.None)
            {
                population += GetLandmarkPopulationBonus(tile.Landmark, contentCatalog);
            }

            if (tile.Zone != CityZoneKind.Residential || !connected[i])
            {
                continue;
            }

            int districtPopulation = tile.DevelopmentLevel switch
            {
                0 => 25,
                1 => 150,
                2 => 400,
                3 => 900,
                _ => 0,
            };

            if (hasGranary && tile.DevelopmentLevel > 0)
            {
                districtPopulation += 50;
            }

            population += districtPopulation;
        }

        Population = (int)Math.Clamp(population, 0L, int.MaxValue);
    }
}
