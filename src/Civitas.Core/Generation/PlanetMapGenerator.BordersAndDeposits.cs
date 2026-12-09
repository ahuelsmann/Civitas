using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    internal static HexCoord? PopulateSampleBorderLine(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        BorderGrid borderGrid,
        HexCoord startingSettlerCoord)
    {
        List<HexCoord>? bestChain = null;

        // First prefer anchors 2..5 tiles away from the Settler (wrapping East-West cleanly across the seam).
        var candidates = new List<(HexCoord Coord, int Dist)>();
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (coord == startingSettlerCoord || !IsPassable(dimensions, terrain, coord))
                {
                    continue;
                }

                int dist = GetCylindricalDistance(dimensions, startingSettlerCoord, coord);
                if (dist is >= 1 and <= 6)
                {
                    candidates.Add((coord, dist));
                }
            }
        }

        (int sCol, int sRow) = startingSettlerCoord.ToOffset();
        int halfWidth = dimensions.Width / 2;

        // Order candidates: prefer distance 2..3 (especially Eastward along the cylinder), with total canonical tie-break.
        candidates.Sort((a, b) =>
        {
            int scoreA = a.Dist == 2 ? 0 : Math.Abs(a.Dist - 2) + 1;
            int scoreB = b.Dist == 2 ? 0 : Math.Abs(b.Dist - 2) + 1;
            int cmp = scoreA.CompareTo(scoreB);
            if (cmp != 0)
            {
                return cmp;
            }

            (int colA, int rowA) = a.Coord.ToOffset();
            (int colB, int rowB) = b.Coord.ToOffset();
            int eastBiasA = GetEastwardBias(dimensions, sCol, colA, halfWidth);
            int eastBiasB = GetEastwardBias(dimensions, sCol, colB, halfWidth);
            cmp = eastBiasA.CompareTo(eastBiasB);
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = Math.Abs(rowA - sRow).CompareTo(Math.Abs(rowB - sRow));
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = rowA.CompareTo(rowB);
            return cmp != 0 ? cmp : colA.CompareTo(colB);
        });

        foreach ((HexCoord anchor, _) in candidates)
        {
            List<HexCoord> chain = BuildBorderChain(dimensions, terrain, startingSettlerCoord, anchor, maxTiles: 7);
            if (chain.Count >= 5)
            {
                bestChain = chain;
                break;
            }

            if (chain.Count >= 3 && (bestChain is null || chain.Count > bestChain.Count))
            {
                bestChain = chain;
            }
        }

        if (bestChain is null)
        {
            return null;
        }

        int crossingIdx = bestChain.Count / 2;
        for (int i = 0; i < bestChain.Count; i++)
        {
            if (i == crossingIdx)
            {
                borderGrid.SetTile(bestChain[i], TileBorderState.ForCrossing(BorderCrossingRegime.Customs));
                continue;
            }

            int distFromCrossing = Math.Abs(i - crossingIdx);
            BorderTileKind kind = distFromCrossing switch
            {
                1 => BorderTileKind.FortifiedLine,
                2 => BorderTileKind.Wall,
                _ => BorderTileKind.Fence,
            };
            borderGrid.SetTile(bestChain[i], TileBorderState.ForStructure(kind));
        }

        return bestChain[crossingIdx];
    }

    private static List<HexCoord> BuildBorderChain(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        HexCoord startingSettlerCoord,
        HexCoord anchor,
        int maxTiles)
    {
        var chain = new List<HexCoord>(maxTiles) { anchor };
        var visited = new HashSet<HexCoord> { startingSettlerCoord, anchor };

        ExtendDirection(dimensions, terrain, visited, chain, anchor, HexDirection.NorthWest, HexDirection.NorthEast, prepend: true, maxHalf: (maxTiles - 1) / 2);
        ExtendDirection(dimensions, terrain, visited, chain, anchor, HexDirection.SouthEast, HexDirection.SouthWest, prepend: false, maxHalf: maxTiles - chain.Count);

        return chain;
    }

    private static void ExtendDirection(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        HashSet<HexCoord> visited,
        List<HexCoord> chain,
        HexCoord start,
        HexDirection primary,
        HexDirection secondary,
        bool prepend,
        int maxHalf)
    {
        HexCoord current = start;
        for (int step = 0; step < maxHalf; step++)
        {
            HexDirection preferred = (step & 1) == 0 ? primary : secondary;
            HexDirection fallback = (step & 1) == 0 ? secondary : primary;

            if (!TryPickPassableNeighbor(dimensions, terrain, visited, current, preferred, fallback, out HexCoord next))
            {
                break;
            }

            visited.Add(next);
            if (prepend)
            {
                chain.Insert(0, next);
            }
            else
            {
                chain.Add(next);
            }

            current = next;
        }
    }

    private static bool TryPickPassableNeighbor(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        HashSet<HexCoord> visited,
        HexCoord origin,
        HexDirection preferred,
        HexDirection fallback,
        out HexCoord next)
    {
        foreach (HexDirection dir in new[] { preferred, fallback, HexDirection.East, HexDirection.West })
        {
            if (dimensions.TryResolveNeighbor(origin, dir, out HexCoord candidate) &&
                !visited.Contains(candidate) &&
                IsPassable(dimensions, terrain, candidate))
            {
                next = candidate;
                return true;
            }
        }

        next = default;
        return false;
    }

    private static int GetCylindricalDistance(HexMapDimensions dimensions, HexCoord a, HexCoord b)
    {
        int direct = a.DistanceTo(b);
        if (!dimensions.WrapsEastWest)
        {
            return direct;
        }

        (int bCol, int bRow) = b.ToOffset();
        int eastWrap = a.DistanceTo(HexCoord.FromOffset(bCol + dimensions.Width, bRow));
        int westWrap = a.DistanceTo(HexCoord.FromOffset(bCol - dimensions.Width, bRow));
        return Math.Min(direct, Math.Min(eastWrap, westWrap));
    }

    private static int GetEastwardBias(HexMapDimensions dimensions, int startCol, int targetCol, int halfWidth)
    {
        if (dimensions.WrapsEastWest)
        {
            int wrappedDelta = dimensions.WrapOffsetColumn(targetCol - startCol);
            return wrappedDelta <= halfWidth ? 0 : 1;
        }

        return targetCol >= startCol ? 0 : 1;
    }

    private static bool IsPassable(HexMapDimensions dimensions, TerrainKind[] terrain, HexCoord coord) =>
        terrain[dimensions.ResolveAxialIndex(coord, out _)].IsPassableByLandUnit();

    private static int CountPassableNeighbors(HexMapDimensions dimensions, HexCoord coord, TerrainKind[] terrain)
    {
        var seen = new HashSet<HexCoord>();
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                seen.Add(neighbor) &&
                terrain[dimensions.ResolveAxialIndex(neighbor, out _)].IsPassableByLandUnit())
            {
                count++;
            }
        }

        return count;
    }

    private static int CountDistinctNeighborTerrains(HexMapDimensions dimensions, HexCoord coord, TerrainKind[] terrain)
    {
        var kinds = new HashSet<TerrainKind>();
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
            {
                kinds.Add(terrain[dimensions.ResolveAxialIndex(neighbor, out _)]);
            }
        }

        return kinds.Count;
    }

    private static TileResourceDeposit?[] PopulateResourceDeposits(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        BorderGrid borderGrid,
        HexCoord startingSettlerCoord,
        WorldSeed depositSeed,
        PlanetBodyKind? bodyKind = null)
    {
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        ReadOnlySpan<TileBorderState> borderTiles = borderGrid.Tiles;
        var seaLifeCoords = new List<HexCoord>();

        for (int i = 0; i < terrain.Length; i++)
        {
            if (borderTiles[i].IsBorderTile)
            {
                continue;
            }

            int roll = (int)(((depositSeed.NextUInt64((ulong)i + 3000UL) >> 32) * 1000UL) >> 32);
            bool adjVolcano = terrain[i] == TerrainKind.Hills && HasAdjacentTerrain(dimensions, terrain, i, TerrainKind.Volcano);
            TileResourceDeposit? candidate = ResolveBiomeDeposit(terrain[i], roll, adjVolcano, bodyKind);
            if (candidate.HasValue && IsSpacedSeaLifeFlavor(candidate.Value.Flavor))
            {
                HexCoord coord = HexCoord.FromOffset(i % dimensions.Width, i / dimensions.Width);
                bool tooClose = false;
                foreach (HexCoord existing in seaLifeCoords)
                {
                    if (GetCylindricalDistance(dimensions, coord, existing) < 4)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                {
                    continue;
                }

                seaLifeCoords.Add(coord);
            }

            deposits[i] = candidate;
        }

        EnsureStartingAreaDeposit(dimensions, terrain, borderTiles, deposits, startingSettlerCoord);
        return deposits;
    }

    private static bool IsSpacedSeaLifeFlavor(ResourceDepositFlavor flavor) =>
        flavor is ResourceDepositFlavor.Whales or ResourceDepositFlavor.Sharks or ResourceDepositFlavor.TunaSchools;

    private static TileResourceDeposit? ResolveBiomeDeposit(
        TerrainKind terrain,
        int roll,
        bool adjacentToVolcano,
        PlanetBodyKind? bodyKind = null)
    {
        if (bodyKind == PlanetBodyKind.Moon)
        {
            return terrain switch
            {
                TerrainKind.Desert when roll < 42 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Iron),
                TerrainKind.Desert when roll < 74 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Stone),
                TerrainKind.Desert when roll < 96 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
                TerrainKind.DesertDunes when roll < 52 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Stone),
                TerrainKind.DesertDunes when roll < 86 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
                TerrainKind.Hills when roll < 58 => new TileResourceDeposit(ResourceKind.Materials, roll < 22 ? 3 : 2, flavor: ResourceDepositFlavor.Iron),
                TerrainKind.Hills when roll < 95 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Stone),
                TerrainKind.Hills when roll < 118 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
                TerrainKind.Mountain when roll < 54 => new TileResourceDeposit(ResourceKind.Materials, 3, flavor: ResourceDepositFlavor.Iron),
                TerrainKind.Mountain when roll < 76 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
                TerrainKind.Mountain when roll < 96 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gems),
                TerrainKind.Mountain when roll < 112 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
                _ => null,
            };
        }

        if (adjacentToVolcano && roll < 240)
        {
            return new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.GeothermalVent);
        }

        return terrain switch
        {
            TerrainKind.Grassland when roll < 45 => new TileResourceDeposit(ResourceKind.Food, roll < 16 ? 3 : 2, flavor: ResourceDepositFlavor.Wheat),
            TerrainKind.Grassland when roll < 88 => new TileResourceDeposit(ResourceKind.Food, roll < 60 ? 3 : 2, flavor: ResourceDepositFlavor.Cattle),
            TerrainKind.Plains when roll < 42 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Wheat),
            TerrainKind.Plains when roll < 70 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Cattle),
            TerrainKind.Plains when roll < 96 => new TileResourceDeposit(ResourceKind.Credits, roll < 80 ? 3 : 2, flavor: ResourceDepositFlavor.Grapes),
            TerrainKind.Forest when roll < 92 => new TileResourceDeposit(ResourceKind.Materials, roll < 30 ? 3 : 2, flavor: ResourceDepositFlavor.Hardwood),
            TerrainKind.Forest when roll < 115 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Jungle when roll < 45 => new TileResourceDeposit(ResourceKind.Food, roll < 18 ? 3 : 2, flavor: ResourceDepositFlavor.Bananas),
            TerrainKind.Jungle when roll < 75 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Jungle when roll < 100 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gems),
            TerrainKind.Jungle when roll < 120 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Hardwood),
            TerrainKind.Jungle when roll < 142 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.Marsh when roll < 38 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Marsh when roll < 64 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Marsh when roll < 125 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.Desert when roll < 42 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Desert when roll < 68 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Desert when roll < 125 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.DesertDunes when roll < 44 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.DesertDunes when roll < 70 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.DesertDunes when roll < 125 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.Oasis when roll < 420 => new TileResourceDeposit(ResourceKind.Food, 3, flavor: ResourceDepositFlavor.Dates),
            TerrainKind.Oasis when roll < 580 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Hills when roll < 52 => new TileResourceDeposit(ResourceKind.Materials, roll < 20 ? 3 : 2, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Hills when roll < 88 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Stone),
            TerrainKind.Hills when roll < 106 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Hills when roll < 120 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Hills when roll < 132 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Grapes),
            TerrainKind.Mountain when roll < 54 => new TileResourceDeposit(ResourceKind.Materials, 3, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Mountain when roll < 76 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Mountain when roll < 96 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gems),
            TerrainKind.Mountain when roll < 112 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Tundra when roll < 40 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Tundra when roll < 70 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Tundra when roll < 95 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Snow when roll < 48 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Snow when roll < 82 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Coast when roll < 38 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Fish),
            TerrainKind.Coast when roll < 56 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.Coast when roll < 68 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
            TerrainKind.Coast when roll < 92 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.CoralReef when roll < 460 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Pearls),
            TerrainKind.CoralReef when roll < 510 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.CoralReef when roll < 550 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
            TerrainKind.Ocean when roll < 30 => new TileResourceDeposit(
                ResourceKind.Food,
                2,
                flavor: ResourceDepositFlavor.Whales,
                secondaryKind: ResourceKind.Credits,
                secondaryYieldPerTurn: 1),
            TerrainKind.Ocean when roll < 56 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.Ocean when roll < 78 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
            _ => null,
        };
    }

    private static bool HasAdjacentTerrain(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        int index,
        TerrainKind target)
    {
        HexCoord center = HexCoord.FromOffset(index % dimensions.Width, index / dimensions.Width);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                terrain[dimensions.ResolveAxialIndex(neighbor, out _)] == target)
            {
                return true;
            }
        }

        return false;
    }

    private static void EnsureStartingAreaDeposit(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        ReadOnlySpan<TileBorderState> borderTiles,
        TileResourceDeposit?[] deposits,
        HexCoord startingSettlerCoord)
    {
        int startIndex = dimensions.ResolveAxialIndex(startingSettlerCoord, out _);
        if (deposits[startIndex].HasValue)
        {
            return;
        }

        int fallbackLandIndex = startIndex;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!dimensions.TryResolveNeighbor(startingSettlerCoord, dir, out HexCoord neighbor))
            {
                continue;
            }

            int neighborIndex = dimensions.ResolveAxialIndex(neighbor, out _);
            if (deposits[neighborIndex].HasValue)
            {
                return;
            }

            if (fallbackLandIndex == startIndex &&
                !borderTiles[neighborIndex].IsBorderTile &&
                terrain[neighborIndex] is TerrainKind.Grassland or TerrainKind.Desert)
            {
                fallbackLandIndex = neighborIndex;
            }
        }

        deposits[fallbackLandIndex] = terrain[fallbackLandIndex] == TerrainKind.Grassland
            ? new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Wheat)
            : new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Iron);
    }
}
