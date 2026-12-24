using Civitas.Core.Economy;
using Civitas.Core.World;

namespace Civitas.Core.City;

public sealed partial class CityMap
{
    /// <summary>
    /// Previews a connected shortest road segment between <paramref name="start"/> and <paramref name="end"/>
    /// without mutating city state or <paramref name="stockpile"/>.
    /// </summary>
    public CityRoadPreview PreviewRoadSegment(HexCoord start, HexCoord end, ResourceStockpile? stockpile = null)
    {
        var blocked = new List<HexCoord>();
        bool startTraversable = TryResolveRoadTraversable(start, out int startIndex, out HexCoord canonicalStart);
        if (!startTraversable)
        {
            blocked.Add(start);
        }

        bool endTraversable = TryResolveRoadTraversable(end, out int endIndex, out HexCoord canonicalEnd);
        if (!endTraversable && end != start)
        {
            blocked.Add(end);
        }

        if (blocked.Count > 0)
        {
            return CreateInvalidRoadPreview(start, end, blocked, stockpile);
        }

        if (startIndex == endIndex)
        {
            return BuildRoadPreviewFromOrderedPath([canonicalStart], canonicalStart, canonicalEnd, blocked, stockpile);
        }

        int[] parentByIndex = new int[_tiles.Length];
        Array.Fill(parentByIndex, -1);
        var queue = new Queue<int>();
        parentByIndex[startIndex] = startIndex;
        queue.Enqueue(startIndex);

        bool found = false;
        while (queue.Count > 0 && !found)
        {
            int currentIndex = queue.Dequeue();
            HexCoord currentCoord = _tiles[currentIndex].Coord;

            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!Dimensions.TryResolveNeighbor(currentCoord, dir, out HexCoord neighbor))
                {
                    continue;
                }

                if (!TryResolveRoadTraversable(neighbor, out int neighborIndex, out _) ||
                    parentByIndex[neighborIndex] != -1)
                {
                    continue;
                }

                parentByIndex[neighborIndex] = currentIndex;
                if (neighborIndex == endIndex)
                {
                    found = true;
                    break;
                }

                queue.Enqueue(neighborIndex);
            }
        }

        if (!found)
        {
            blocked.Add(canonicalEnd);
            return CreateInvalidRoadPreview(canonicalStart, canonicalEnd, blocked, stockpile);
        }

        var reversedPath = new List<HexCoord>();
        int traceIndex = endIndex;
        while (true)
        {
            reversedPath.Add(_tiles[traceIndex].Coord);
            if (traceIndex == startIndex)
            {
                break;
            }

            traceIndex = parentByIndex[traceIndex];
        }

        reversedPath.Reverse();
        return BuildRoadPreviewFromOrderedPath(reversedPath, canonicalStart, canonicalEnd, blocked, stockpile);
    }

    /// <summary>
    /// Previews an explicit collection of road hexes <paramref name="coords"/>, verifying that all hexes
    /// are in bounds, road-traversable, and form a single connected component without mutating state.
    /// </summary>
    public CityRoadPreview PreviewRoadSelection(IReadOnlyList<HexCoord> coords, ResourceStockpile? stockpile = null)
    {
        ArgumentNullException.ThrowIfNull(coords);

        if (coords.Count == 0)
        {
            return CreateInvalidRoadPreview(default, default, [], stockpile);
        }

        var orderedUnique = new List<HexCoord>(coords.Count);
        var uniqueSet = new HashSet<HexCoord>();
        var blocked = new List<HexCoord>();

        for (int i = 0; i < coords.Count; i++)
        {
            HexCoord raw = coords[i];
            if (!TryResolveRoadTraversable(raw, out _, out HexCoord canonical))
            {
                blocked.Add(raw);
                continue;
            }

            if (uniqueSet.Add(canonical))
            {
                orderedUnique.Add(canonical);
            }
        }

        if (orderedUnique.Count > 1)
        {
            HashSet<HexCoord> reachable = CollectConnectedComponent(orderedUnique[0], uniqueSet);
            for (int i = 0; i < orderedUnique.Count; i++)
            {
                if (!reachable.Contains(orderedUnique[i]))
                {
                    blocked.Add(orderedUnique[i]);
                }
            }
        }

        HexCoord startCoord = orderedUnique.Count > 0 ? orderedUnique[0] : coords[0];
        HexCoord endCoord = orderedUnique.Count > 0 ? orderedUnique[^1] : coords[^1];

        if (blocked.Count > 0)
        {
            return CreateInvalidRoadPreview(startCoord, endCoord, blocked, stockpile);
        }

        return BuildRoadPreviewFromOrderedPath(orderedUnique, startCoord, endCoord, blocked, stockpile);
    }

    /// <summary>
    /// Atomically builds a connected road segment from <paramref name="start"/> to <paramref name="end"/>
    /// using <paramref name="stockpile"/>, returning <see langword="false"/> on any invalid/blocked/unaffordable input.
    /// </summary>
    public bool TryBuildRoadSegment(HexCoord start, HexCoord end, ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        CityRoadPreview preview = PreviewRoadSegment(start, end, stockpile);
        return TryApplyRoadPreview(preview, stockpile);
    }

    /// <summary>
    /// Atomically builds the explicit connected road selection <paramref name="coords"/>
    /// using <paramref name="stockpile"/>, returning <see langword="false"/> on any invalid/non-adjoining/unaffordable input.
    /// </summary>
    public bool TryBuildRoadSegment(IReadOnlyList<HexCoord> coords, ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(coords);
        ArgumentNullException.ThrowIfNull(stockpile);

        CityRoadPreview preview = PreviewRoadSelection(coords, stockpile);
        return TryApplyRoadPreview(preview, stockpile);
    }

    /// <summary>
    /// Previews a contiguous parcel of open hexes inside the bounding region from <paramref name="anchor"/>
    /// to <paramref name="corner"/> for <paramref name="zone"/> without mutating state.
    /// </summary>
    public CityZonePreview PreviewZoneParcel(
        HexCoord anchor,
        HexCoord corner,
        CityZoneKind zone,
        ResourceStockpile? stockpile = null)
    {
        ValidateZoneEnum(zone);
        if (zone == CityZoneKind.None)
        {
            return CreateInvalidZonePreview(zone, anchor, corner, [], stockpile);
        }

        var blocked = new List<HexCoord>();
        bool anchorInBounds = Dimensions.TryResolveAxialIndex(anchor, out int anchorIndex, out HexCoord canonicalAnchor);
        if (!anchorInBounds)
        {
            blocked.Add(anchor);
        }

        bool cornerInBounds = Dimensions.TryResolveAxialIndex(corner, out _, out HexCoord canonicalCorner);
        if (!cornerInBounds && corner != anchor)
        {
            blocked.Add(corner);
        }

        if (blocked.Count > 0)
        {
            return CreateInvalidZonePreview(zone, anchor, corner, blocked, stockpile);
        }

        if (!IsTileOpenForPlacement(anchorIndex, canonicalAnchor))
        {
            blocked.Add(canonicalAnchor);
            return CreateInvalidZonePreview(zone, canonicalAnchor, canonicalCorner, blocked, stockpile);
        }

        (int aCol, int aRow) = canonicalAnchor.ToOffset();
        (int cCol, int cRow) = canonicalCorner.ToOffset();
        int minCol = Math.Min(aCol, cCol);
        int maxCol = Math.Max(aCol, cCol);
        int minRow = Math.Min(aRow, cRow);
        int maxRow = Math.Max(aRow, cRow);

        var openCandidates = new HashSet<HexCoord>();
        var boxCoords = new List<HexCoord>((maxCol - minCol + 1) * (maxRow - minRow + 1));

        for (int row = minRow; row <= maxRow; row++)
        {
            for (int col = minCol; col <= maxCol; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                boxCoords.Add(coord);
                int index = Dimensions.ResolveOffsetIndex(col, row);
                if (IsTileOpenForPlacement(index, coord))
                {
                    openCandidates.Add(coord);
                }
            }
        }

        HashSet<HexCoord> contiguousSet = CollectConnectedComponent(canonicalAnchor, openCandidates);
        var planned = new List<HexCoord>(contiguousSet.Count);

        for (int i = 0; i < boxCoords.Count; i++)
        {
            HexCoord coord = boxCoords[i];
            if (contiguousSet.Contains(coord))
            {
                planned.Add(coord);
            }
            else
            {
                blocked.Add(coord);
            }
        }

        return BuildZonePreview(zone, canonicalAnchor, canonicalCorner, planned, blocked, stockpile, isValid: planned.Count > 0);
    }

    /// <summary>
    /// Previews an explicit collection of hexes <paramref name="coords"/> for <paramref name="zone"/>,
    /// requiring all hexes to be in bounds, open, and contiguous without mutating state.
    /// </summary>
    public CityZonePreview PreviewZoneSelection(
        IReadOnlyList<HexCoord> coords,
        CityZoneKind zone,
        ResourceStockpile? stockpile = null)
    {
        ArgumentNullException.ThrowIfNull(coords);
        ValidateZoneEnum(zone);

        if (zone == CityZoneKind.None || coords.Count == 0)
        {
            return CreateInvalidZonePreview(zone, default, default, [], stockpile);
        }

        var orderedUnique = new List<HexCoord>(coords.Count);
        var uniqueSet = new HashSet<HexCoord>();
        var blocked = new List<HexCoord>();

        for (int i = 0; i < coords.Count; i++)
        {
            HexCoord raw = coords[i];
            if (!Dimensions.TryResolveAxialIndex(raw, out int index, out HexCoord canonical) ||
                !IsTileOpenForPlacement(index, canonical))
            {
                blocked.Add(raw);
                continue;
            }

            if (uniqueSet.Add(canonical))
            {
                orderedUnique.Add(canonical);
            }
        }

        if (orderedUnique.Count > 1)
        {
            HashSet<HexCoord> reachable = CollectConnectedComponent(orderedUnique[0], uniqueSet);
            for (int i = 0; i < orderedUnique.Count; i++)
            {
                if (!reachable.Contains(orderedUnique[i]))
                {
                    blocked.Add(orderedUnique[i]);
                }
            }
        }

        HexCoord anchor = orderedUnique.Count > 0 ? orderedUnique[0] : coords[0];
        HexCoord corner = orderedUnique.Count > 0 ? orderedUnique[^1] : coords[^1];

        if (blocked.Count > 0)
        {
            return CreateInvalidZonePreview(zone, anchor, corner, blocked, stockpile);
        }

        return BuildZonePreview(zone, anchor, corner, orderedUnique, blocked, stockpile, isValid: orderedUnique.Count > 0);
    }

    /// <summary>
    /// Atomically zones the contiguous open parcel from <paramref name="anchor"/> to <paramref name="corner"/>
    /// with <paramref name="zone"/> using <paramref name="stockpile"/>.
    /// </summary>
    public bool TryAssignZoneParcel(
        HexCoord anchor,
        HexCoord corner,
        CityZoneKind zone,
        ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        CityZonePreview preview = PreviewZoneParcel(anchor, corner, zone, stockpile);
        return TryApplyZonePreview(preview, stockpile);
    }

    /// <summary>
    /// Atomically zones the explicit contiguous selection <paramref name="coords"/>
    /// with <paramref name="zone"/> using <paramref name="stockpile"/>.
    /// </summary>
    public bool TryAssignZoneParcel(
        IReadOnlyList<HexCoord> coords,
        CityZoneKind zone,
        ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(coords);
        ArgumentNullException.ThrowIfNull(stockpile);

        CityZonePreview preview = PreviewZoneSelection(coords, zone, stockpile);
        return TryApplyZonePreview(preview, stockpile);
    }

    private bool TryApplyRoadPreview(CityRoadPreview preview, ResourceStockpile stockpile)
    {
        if (!preview.CanConfirm || !stockpile.TrySpend(preview.TotalCost))
        {
            return false;
        }

        for (int i = 0; i < preview.PlannedCoords.Count; i++)
        {
            HexCoord coord = preview.PlannedCoords[i];
            int index = Dimensions.ResolveAxialIndex(coord, out HexCoord canonical);
            _tiles[index] = new CityTileState(canonical, hasRoad: true);
        }

        RecalculatePopulation(ComputeConnectivity());
        return true;
    }

    private bool TryApplyZonePreview(CityZonePreview preview, ResourceStockpile stockpile)
    {
        if (!preview.CanConfirm || !stockpile.TrySpend(preview.TotalCost))
        {
            return false;
        }

        for (int i = 0; i < preview.PlannedCoords.Count; i++)
        {
            HexCoord coord = preview.PlannedCoords[i];
            int index = Dimensions.ResolveAxialIndex(coord, out HexCoord canonical);
            _tiles[index] = new CityTileState(canonical, zone: preview.Zone);
        }

        if (preview.Zone == CityZoneKind.Residential)
        {
            RecalculatePopulation(ComputeConnectivity());
        }

        return true;
    }

    private CityRoadPreview BuildRoadPreviewFromOrderedPath(
        List<HexCoord> pathCoords,
        HexCoord startCoord,
        HexCoord endCoord,
        List<HexCoord> blockedCoords,
        ResourceStockpile? stockpile)
    {
        var planned = new List<HexCoord>(pathCoords.Count);
        var existing = new List<HexCoord>();
        var plannedSet = new HashSet<HexCoord>();

        for (int i = 0; i < pathCoords.Count; i++)
        {
            HexCoord coord = pathCoords[i];
            int index = Dimensions.ResolveAxialIndex(coord, out _);
            if (_tiles[index].HasRoad)
            {
                existing.Add(coord);
            }
            else
            {
                planned.Add(coord);
                plannedSet.Add(coord);
            }
        }

        ResourceYield totalCost = MultiplyRoadCost(planned.Count);
        bool canAfford = stockpile is null || stockpile.CanAfford(totalCost);
        bool formsJunction = planned.Count > 0 && WouldCreateOrExtendJunction(planned, plannedSet);
        bool connectsToTownHall = DoesPathConnectToTownHall(pathCoords);

        return new CityRoadPreview(
            startCoord,
            endCoord,
            Array.AsReadOnly([.. pathCoords]),
            Array.AsReadOnly([.. planned]),
            Array.AsReadOnly([.. existing]),
            Array.AsReadOnly([.. blockedCoords]),
            totalCost,
            canAfford,
            formsJunction,
            connectsToTownHall);
    }

    private CityZonePreview BuildZonePreview(
        CityZoneKind zone,
        HexCoord anchor,
        HexCoord corner,
        List<HexCoord> plannedCoords,
        List<HexCoord> blockedCoords,
        ResourceStockpile? stockpile,
        bool isValid)
    {
        bool[] connected = ComputeConnectivity();
        var connectedCoords = new List<HexCoord>(plannedCoords.Count);
        var unconnectedCoords = new List<HexCoord>();

        for (int i = 0; i < plannedCoords.Count; i++)
        {
            HexCoord coord = plannedCoords[i];
            int index = Dimensions.ResolveAxialIndex(coord, out _);
            if (connected[index])
            {
                connectedCoords.Add(coord);
            }
            else
            {
                unconnectedCoords.Add(coord);
            }
        }

        ResourceYield totalCost = MultiplyZoneCost(plannedCoords.Count);
        bool canAfford = stockpile is null || stockpile.CanAfford(totalCost);

        return new CityZonePreview(
            zone,
            anchor,
            corner,
            Array.AsReadOnly([.. plannedCoords]),
            Array.AsReadOnly([.. blockedCoords]),
            Array.AsReadOnly([.. connectedCoords]),
            Array.AsReadOnly([.. unconnectedCoords]),
            totalCost,
            canAfford,
            isValid);
    }

    private bool WouldCreateOrExtendJunction(List<HexCoord> planned, HashSet<HexCoord> plannedSet)
    {
        var candidates = new HashSet<HexCoord>(plannedSet);
        for (int i = 0; i < planned.Count; i++)
        {
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (Dimensions.TryResolveNeighbor(planned[i], dir, out HexCoord neighbor) &&
                    Dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out HexCoord canonicalNeighbor) &&
                    _tiles[neighborIndex].HasRoad)
                {
                    candidates.Add(canonicalNeighbor);
                }
            }
        }

        foreach (HexCoord candidate in candidates)
        {
            int roadNeighbors = 0;
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!Dimensions.TryResolveNeighbor(candidate, dir, out HexCoord neighbor) ||
                    !Dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out HexCoord canonicalNeighbor))
                {
                    continue;
                }

                if (_tiles[neighborIndex].HasRoad || plannedSet.Contains(canonicalNeighbor))
                {
                    roadNeighbors++;
                }
            }

            if (roadNeighbors >= 3)
            {
                return true;
            }
        }

        return false;
    }

    private bool DoesPathConnectToTownHall(List<HexCoord> pathCoords)
    {
        bool[] connected = ComputeConnectivity();
        for (int i = 0; i < pathCoords.Count; i++)
        {
            int index = Dimensions.ResolveAxialIndex(pathCoords[i], out _);
            if (connected[index])
            {
                return true;
            }
        }

        return false;
    }

    private HashSet<HexCoord> CollectConnectedComponent(HexCoord seed, HashSet<HexCoord> allowed)
    {
        var visited = new HashSet<HexCoord> { seed };
        var queue = new Queue<HexCoord>();
        queue.Enqueue(seed);

        while (queue.Count > 0)
        {
            HexCoord current = queue.Dequeue();
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!Dimensions.TryResolveNeighbor(current, dir, out HexCoord neighbor) ||
                    !allowed.Contains(neighbor) ||
                    !visited.Add(neighbor))
                {
                    continue;
                }

                queue.Enqueue(neighbor);
            }
        }

        return visited;
    }

    private bool TryResolveRoadTraversable(HexCoord coord, out int index, out HexCoord canonical)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out index, out canonical))
        {
            return false;
        }

        CityTileState tile = _tiles[index];
        return tile.HasRoad || (tile.IsEmpty && !HasQueuedItemAt(canonical));
    }

    private bool IsTileOpenForPlacement(int index, HexCoord canonical) =>
        _tiles[index].IsEmpty && !HasQueuedItemAt(canonical);

    private static void ValidateZoneEnum(CityZoneKind zone)
    {
        if (!Enum.IsDefined(zone))
        {
            throw new ArgumentOutOfRangeException(nameof(zone), zone, "CityZoneKind must be a defined enum value.");
        }
    }

    private static ResourceYield MultiplyRoadCost(int count) =>
        count == 0
            ? ResourceYield.Zero
            : new ResourceYield(
                materials: checked(RoadCostValue.Materials * count),
                credits: checked(RoadCostValue.Credits * count));

    private static ResourceYield MultiplyZoneCost(int count) =>
        count == 0
            ? ResourceYield.Zero
            : new ResourceYield(credits: checked(ZoneCostValue.Credits * count));

    private static CityRoadPreview CreateInvalidRoadPreview(
        HexCoord startCoord,
        HexCoord endCoord,
        List<HexCoord> blockedCoords,
        ResourceStockpile? stockpile) =>
        new(
            startCoord,
            endCoord,
            [],
            [],
            [],
            Array.AsReadOnly([.. blockedCoords]),
            ResourceYield.Zero,
            stockpile is null || stockpile.CanAfford(ResourceYield.Zero),
            formsJunction: false,
            connectsToTownHall: false);

    private static CityZonePreview CreateInvalidZonePreview(
        CityZoneKind zone,
        HexCoord anchorCoord,
        HexCoord cornerCoord,
        List<HexCoord> blockedCoords,
        ResourceStockpile? stockpile) =>
        new(
            zone,
            anchorCoord,
            cornerCoord,
            [],
            Array.AsReadOnly([.. blockedCoords]),
            [],
            [],
            ResourceYield.Zero,
            stockpile is null || stockpile.CanAfford(ResourceYield.Zero),
            isValid: false);
}
