using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.World;

namespace Civitas.Core.City;

public sealed partial class CityMap
{
    /// <summary>Gets the ordered classic build queue for city landmarks under construction.</summary>
    public IReadOnlyList<CityBuildQueueItem> BuildQueue => _readOnlyBuildQueue;

    /// <summary>
    /// Returns the build duration in turns required to construct <paramref name="landmark"/>,
    /// consulting <paramref name="contentCatalog"/> when supplied.
    /// </summary>
    public static int GetLandmarkBuildTurns(CityLandmarkKind landmark, IGameContentCatalog? contentCatalog = null)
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
            return def.BuildTurns;
        }

        return landmark switch
        {
            CityLandmarkKind.Granary => 2,
            CityLandmarkKind.Marketplace => 2,
            CityLandmarkKind.Workshop => 2,
            CityLandmarkKind.Library => 2,
            CityLandmarkKind.Barracks => 3,
            CityLandmarkKind.CityWall => 3,
            CityLandmarkKind.University => 4,
            CityLandmarkKind.PowerPlant => 4,
            CityLandmarkKind.Spaceport => 5,
            _ => throw new ArgumentException($"Landmark '{landmark}' cannot be constructed.", nameof(landmark)),
        };
    }

    /// <summary>
    /// Returns the defensive fortification bonus provided by <paramref name="landmark"/>,
    /// consulting <paramref name="contentCatalog"/> when supplied.
    /// </summary>
    public static int GetLandmarkDefenseBonus(CityLandmarkKind landmark, IGameContentCatalog? contentCatalog = null)
    {
        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (contentCatalog is not null &&
            contentCatalog.TryGetCityBuildingByLandmark(landmark, out CityBuildingDefinition? def))
        {
            return def.DefenseBonus;
        }

        return landmark switch
        {
            CityLandmarkKind.Barracks => 3,
            CityLandmarkKind.CityWall => 5,
            _ => 0,
        };
    }

    /// <summary>
    /// Returns the flat population bonus provided by <paramref name="landmark"/>,
    /// consulting <paramref name="contentCatalog"/> when supplied.
    /// </summary>
    public static int GetLandmarkPopulationBonus(CityLandmarkKind landmark, IGameContentCatalog? contentCatalog = null)
    {
        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (contentCatalog is not null &&
            contentCatalog.TryGetCityBuildingByLandmark(landmark, out CityBuildingDefinition? def))
        {
            return def.PopulationBonus;
        }

        return landmark == CityLandmarkKind.Granary ? 100 : 0;
    }

    /// <summary>
    /// Calculates the total defensive fortification bonus granted by all built city landmarks.
    /// </summary>
    public int CalculateDefenseBonus(IGameContentCatalog? contentCatalog = null)
    {
        long total = 0;
        for (int i = 0; i < _tiles.Length; i++)
        {
            CityLandmarkKind landmark = _tiles[i].Landmark;
            if (landmark != CityLandmarkKind.None)
            {
                total += GetLandmarkDefenseBonus(landmark, contentCatalog);
            }
        }

        return (int)Math.Clamp(total, 0L, int.MaxValue);
    }

    /// <summary>Returns whether <paramref name="landmark"/> is currently queued for construction.</summary>
    public bool IsLandmarkQueued(CityLandmarkKind landmark)
    {
        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (landmark == CityLandmarkKind.None)
        {
            return false;
        }

        for (int i = 0; i < _buildQueue.Count; i++)
        {
            if (_buildQueue[i].Landmark == landmark)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns whether a queued building currently reserves <paramref name="coord"/>.</summary>
    public bool HasQueuedItemAt(HexCoord coord) =>
        TryGetQueuedItemAt(coord, out _);

    /// <summary>Attempts to retrieve the queued building reserving <paramref name="coord"/>.</summary>
    public bool TryGetQueuedItemAt(HexCoord coord, [NotNullWhen(true)] out CityBuildQueueItem? item)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical))
        {
            item = null;
            return false;
        }

        for (int i = 0; i < _buildQueue.Count; i++)
        {
            if (_buildQueue[i].TargetCoord == canonical)
            {
                item = _buildQueue[i];
                return true;
            }
        }

        item = null;
        return false;
    }

    /// <summary>
    /// Enqueues a unique <paramref name="landmark"/> at an open hex <paramref name="coord"/>,
    /// spending its resource cost from <paramref name="stockpile"/> up front.
    /// </summary>
    public bool TryEnqueueBuilding(
        HexCoord coord,
        CityLandmarkKind landmark,
        ResourceStockpile stockpile,
        IGameContentCatalog? contentCatalog = null)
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
        int turns = GetLandmarkBuildTurns(landmark, contentCatalog);
        if (!stockpile.TrySpend(cost))
        {
            return false;
        }

        _buildQueue.Add(new CityBuildQueueItem(landmark, canonical, turns, turns, cost));
        return true;
    }

    /// <summary>
    /// Cancels the queued building at <paramref name="queueIndex"/> and refunds its paid resources into <paramref name="stockpile"/>.
    /// </summary>
    public bool TryCancelQueuedBuilding(int queueIndex, ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        if (queueIndex < 0 || queueIndex >= _buildQueue.Count)
        {
            return false;
        }

        CityBuildQueueItem removed = _buildQueue[queueIndex];
        _buildQueue.RemoveAt(queueIndex);
        stockpile.AddYieldsSaturating(removed.PaidCost);
        return true;
    }

    /// <summary>
    /// Reorders a queued building from <paramref name="fromIndex"/> to <paramref name="toIndex"/> while preserving progress.
    /// </summary>
    public bool TryMoveQueuedBuilding(int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= _buildQueue.Count ||
            toIndex < 0 || toIndex >= _buildQueue.Count ||
            fromIndex == toIndex)
        {
            return false;
        }

        CityBuildQueueItem item = _buildQueue[fromIndex];
        _buildQueue.RemoveAt(fromIndex);
        _buildQueue.Insert(toIndex, item);
        return true;
    }

    /// <summary>
    /// Restores full persisted state (tiles, population, spaceport status, and build queue) onto this <see cref="CityMap"/>.
    /// </summary>
    public void RestorePersistedState(
        IEnumerable<CityTileState> nonEmptyTiles,
        int population,
        bool hasSpaceport,
        IEnumerable<CityBuildQueueItem> buildQueue,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(nonEmptyTiles);
        ArgumentNullException.ThrowIfNull(buildQueue);
        ArgumentOutOfRangeException.ThrowIfLessThan(population, 0);

        var nextTiles = new CityTileState[_tiles.Length];
        for (int row = 0; row < Dimensions.Height; row++)
        {
            for (int col = 0; col < Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                nextTiles[(row * Dimensions.Width) + col] = new CityTileState(coord);
            }
        }

        var seenLandmarks = new HashSet<CityLandmarkKind>();
        var seenCoords = new HashSet<HexCoord>();
        foreach (CityTileState tile in nonEmptyTiles)
        {
            int index = Dimensions.ResolveAxialIndex(tile.Coord, out HexCoord canonical);
            if (!seenCoords.Add(canonical))
            {
                throw new ArgumentException($"Duplicate city tile coordinate {canonical} in persisted city state.", nameof(nonEmptyTiles));
            }

            if (tile.Landmark == CityLandmarkKind.TownHall && canonical != TownHallCoord)
            {
                throw new ArgumentException($"TownHall landmark can only occupy {TownHallCoord}, got {canonical}.", nameof(nonEmptyTiles));
            }

            if (tile.Landmark != CityLandmarkKind.None && !seenLandmarks.Add(tile.Landmark))
            {
                throw new ArgumentException($"Duplicate landmark '{tile.Landmark}' in persisted city state.", nameof(nonEmptyTiles));
            }

            nextTiles[index] = new CityTileState(canonical, tile.HasRoad, tile.Zone, tile.Landmark, tile.DevelopmentLevel);
        }

        int townHallIndex = Dimensions.ResolveAxialIndex(TownHallCoord, out _);
        if (nextTiles[townHallIndex].Landmark != CityLandmarkKind.TownHall)
        {
            nextTiles[townHallIndex] = new CityTileState(TownHallCoord, hasRoad: true, landmark: CityLandmarkKind.TownHall);
        }

        var nextQueue = new List<CityBuildQueueItem>();
        var queuedCoords = new HashSet<HexCoord>();
        foreach (CityBuildQueueItem item in buildQueue)
        {
            ArgumentNullException.ThrowIfNull(item);
            int index = Dimensions.ResolveAxialIndex(item.TargetCoord, out HexCoord canonical);
            if (!nextTiles[index].IsEmpty)
            {
                throw new ArgumentException($"Queued building '{item.Landmark}' targets occupied tile {canonical}.", nameof(buildQueue));
            }

            if (!seenLandmarks.Add(item.Landmark))
            {
                throw new ArgumentException($"Queued building '{item.Landmark}' duplicates an existing or queued landmark.", nameof(buildQueue));
            }

            if (!queuedCoords.Add(canonical))
            {
                throw new ArgumentException($"Multiple queued buildings target the same coordinate {canonical}.", nameof(buildQueue));
            }

            nextQueue.Add(new CityBuildQueueItem(
                item.Landmark,
                canonical,
                item.TotalTurns,
                item.RemainingTurns,
                item.PaidCost));
        }

        Array.Copy(nextTiles, _tiles, _tiles.Length);
        _buildQueue.Clear();
        _buildQueue.AddRange(nextQueue);
        HasSpaceport = hasSpaceport || HasLandmark(CityLandmarkKind.Spaceport);
        RecalculatePopulation(ComputeConnectivity(), contentCatalog);
        if (population > Population)
        {
            Population = population;
        }
    }

    private void PlaceLandmarkDirect(int index, HexCoord canonical, CityLandmarkKind landmark, IGameContentCatalog? contentCatalog)
    {
        _tiles[index] = new CityTileState(canonical, landmark: landmark);
        if (landmark == CityLandmarkKind.Spaceport)
        {
            HasSpaceport = true;
        }
        else if (GetLandmarkPopulationBonus(landmark, contentCatalog) > 0 || landmark == CityLandmarkKind.Granary)
        {
            RecalculatePopulation(ComputeConnectivity(), contentCatalog);
        }
    }

    private CityBuildQueueItem? AdvanceBuildQueueOneTurn(IGameContentCatalog? contentCatalog)
    {
        if (_buildQueue.Count == 0)
        {
            return null;
        }

        CityBuildQueueItem active = _buildQueue[0];
        if (active.RemainingTurns > 1)
        {
            _buildQueue[0] = active.WithRemainingTurns(active.RemainingTurns - 1);
            return null;
        }

        _buildQueue.RemoveAt(0);
        int index = Dimensions.ResolveAxialIndex(active.TargetCoord, out HexCoord canonical);
        PlaceLandmarkDirect(index, canonical, active.Landmark, contentCatalog);
        return active;
    }
}
