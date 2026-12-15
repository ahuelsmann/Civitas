using Civitas.Core.Catalogs;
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
        HexCoord startingSettlerCoord,
        IGameContentCatalog? contentCatalog = null)
    {
        List<HexCoord>? bestChain = null;

        // First prefer anchors 2..5 tiles away from the Settler (wrapping East-West cleanly across the seam).
        var candidates = new List<(HexCoord Coord, int Dist)>();
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (coord == startingSettlerCoord || !IsPassable(dimensions, terrain, coord, contentCatalog))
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
            List<HexCoord> chain = BuildBorderChain(dimensions, terrain, startingSettlerCoord, anchor, maxTiles: 7, contentCatalog);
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
        int maxTiles,
        IGameContentCatalog? contentCatalog)
    {
        var chain = new List<HexCoord>(maxTiles) { anchor };
        var visited = new HashSet<HexCoord> { startingSettlerCoord, anchor };

        ExtendDirection(dimensions, terrain, visited, chain, anchor, HexDirection.NorthWest, HexDirection.NorthEast, prepend: true, maxHalf: (maxTiles - 1) / 2, contentCatalog);
        ExtendDirection(dimensions, terrain, visited, chain, anchor, HexDirection.SouthEast, HexDirection.SouthWest, prepend: false, maxHalf: maxTiles - chain.Count, contentCatalog);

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
        int maxHalf,
        IGameContentCatalog? contentCatalog)
    {
        HexCoord current = start;
        for (int step = 0; step < maxHalf; step++)
        {
            HexDirection preferred = (step & 1) == 0 ? primary : secondary;
            HexDirection fallback = (step & 1) == 0 ? secondary : primary;

            if (!TryPickPassableNeighbor(dimensions, terrain, visited, current, preferred, fallback, out HexCoord next, contentCatalog))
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
        out HexCoord next,
        IGameContentCatalog? contentCatalog)
    {
        foreach (HexDirection dir in new[] { preferred, fallback, HexDirection.East, HexDirection.West })
        {
            if (dimensions.TryResolveNeighbor(origin, dir, out HexCoord candidate) &&
                !visited.Contains(candidate) &&
                IsPassable(dimensions, terrain, candidate, contentCatalog))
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

    private static bool IsPassable(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        HexCoord coord,
        IGameContentCatalog? contentCatalog = null) =>
        GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[dimensions.ResolveAxialIndex(coord, out _)]);

    private static int CountPassableNeighbors(
        HexMapDimensions dimensions,
        HexCoord coord,
        TerrainKind[] terrain,
        IGameContentCatalog? contentCatalog = null)
    {
        var seen = new HashSet<HexCoord>();
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                seen.Add(neighbor) &&
                GameContentCatalog.IsTerrainPassable(contentCatalog, terrain[dimensions.ResolveAxialIndex(neighbor, out _)]))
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
        PlanetKind kind,
        TerrainKind[] terrain,
        BorderGrid borderGrid,
        HexCoord startingSettlerCoord,
        WorldSeed depositSeed,
        PlanetBodyKind? bodyKind = null,
        IGameContentCatalog? contentCatalog = null,
        ExoticSurfaceProfile exotic = ExoticSurfaceProfile.None)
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
            TileResourceDeposit? candidate = ResolveBiomeDeposit(terrain[i], roll, adjVolcano, kind, bodyKind, exotic);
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

        PopulateExplorationPois(dimensions, kind, bodyKind, terrain, borderTiles, deposits, startingSettlerCoord, depositSeed, contentCatalog);
        EnsureStartingAreaDeposit(dimensions, kind, bodyKind, terrain, borderTiles, deposits, startingSettlerCoord);
        return deposits;
    }

    private static bool IsSpacedSeaLifeFlavor(ResourceDepositFlavor flavor) =>
        flavor is ResourceDepositFlavor.Whales or ResourceDepositFlavor.Sharks or ResourceDepositFlavor.TunaSchools;

    private static TileResourceDeposit? ResolveBiomeDeposit(
        TerrainKind terrain,
        int roll,
        bool adjacentToVolcano,
        PlanetKind kind,
        PlanetBodyKind? bodyKind = null,
        ExoticSurfaceProfile exotic = ExoticSurfaceProfile.None)
    {
        if (exotic != ExoticSurfaceProfile.None)
        {
            if (adjacentToVolcano && roll < 280)
            {
                return new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.GeothermalVent);
            }

            if (exotic is ExoticSurfaceProfile.OceanWorld or ExoticSurfaceProfile.BioAlienWorld)
            {
                return MatchDepositFromTable(TerrestrialDepositTable, terrain, roll);
            }

            return ResolveExoticDeposit(exotic, terrain, roll);
        }

        if (bodyKind == PlanetBodyKind.Moon)
        {
            return MatchDepositFromTable(MoonDepositTable, terrain, roll);
        }

        if (adjacentToVolcano && roll < (kind == PlanetKind.Mars ? 220 : 240))
        {
            return new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.GeothermalVent);
        }

        if (bodyKind == PlanetBodyKind.Barren)
        {
            return MatchDepositFromTable(BarrenDepositTable, terrain, roll);
        }

        if (kind == PlanetKind.Mars)
        {
            return MatchDepositFromTable(MarsDepositTable, terrain, roll);
        }

        return MatchDepositFromTable(TerrestrialDepositTable, terrain, roll);
    }

    private static TileResourceDeposit? MatchDepositFromTable(
        ReadOnlySpan<DepositEntry> table,
        TerrainKind terrain,
        int roll)
    {
        for (int i = 0; i < table.Length; i++)
        {
            DepositEntry entry = table[i];
            if (entry.Terrain != terrain || roll >= entry.MaxRoll)
            {
                continue;
            }

            int amount = entry.BonusThreshold > 0 && roll < entry.BonusThreshold ? entry.BonusYield : entry.Yield;
            return new TileResourceDeposit(
                entry.Kind,
                amount,
                requiresSpaceport: entry.Kind.IsSpace(),
                flavor: entry.Flavor,
                secondaryKind: entry.SecondaryYield > 0 ? entry.SecondaryKind : null,
                secondaryYieldPerTurn: entry.SecondaryYield);
        }

        return null;
    }

    private static void PopulateExplorationPois(
        HexMapDimensions dimensions,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        TerrainKind[] terrain,
        ReadOnlySpan<TileBorderState> borderTiles,
        TileResourceDeposit?[] deposits,
        HexCoord startingSettlerCoord,
        WorldSeed depositSeed,
        IGameContentCatalog? contentCatalog = null)
    {
        PlanetBodyKind effectiveBody = bodyKind ?? PlanetBodyKind.Terrestrial;
        if (!effectiveBody.SupportsLivingDeposits(kind) ||
            kind == PlanetKind.Mars ||
            dimensions.TotalTiles < 100)
        {
            return;
        }

        int targetPois = Math.Clamp(dimensions.TotalTiles / 260, 2, 10);
        var candidates = new List<(int Index, HexCoord Coord, ulong Tie)>();
        for (int i = 0; i < terrain.Length; i++)
        {
            if (borderTiles[i].IsBorderTile || deposits[i].HasValue)
            {
                continue;
            }

            TerrainKind t = terrain[i];
            if (!GameContentCatalog.IsTerrainPassable(contentCatalog, t) || t is TerrainKind.Snow or TerrainKind.Glacier)
            {
                continue;
            }

            HexCoord coord = HexCoord.FromOffset(i % dimensions.Width, i / dimensions.Width);
            if (GetCylindricalDistance(dimensions, coord, startingSettlerCoord) < 3)
            {
                continue;
            }

            ulong tie = depositSeed.NextUInt64((ulong)i + 71000UL);
            candidates.Add((i, coord, tie));
        }

        candidates.Sort(static (a, b) =>
        {
            int cmp = a.Tie.CompareTo(b.Tie);
            return cmp != 0 ? cmp : a.Index.CompareTo(b.Index);
        });
        var placed = new List<HexCoord>(targetPois);
        foreach ((int idx, HexCoord coord, _) in candidates)
        {
            if (placed.Count >= targetPois)
            {
                break;
            }

            bool tooClose = false;
            foreach (HexCoord existing in placed)
            {
                if (GetCylindricalDistance(dimensions, coord, existing) < 5)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
            {
                continue;
            }

            bool isRuins = (placed.Count & 1) == 0;
            deposits[idx] = isRuins
                ? new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins)
                : new TileResourceDeposit(ResourceKind.Credits, 4, secondaryKind: ResourceKind.Materials, secondaryYieldPerTurn: 1, flavor: ResourceDepositFlavor.AncientTreasure);
            placed.Add(coord);
        }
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
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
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

        PlanetBodyKind effectiveBody = bodyKind ?? PlanetBodyKind.Terrestrial;
        bool supportsLiving = effectiveBody.SupportsLivingDeposits(kind);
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

        if (supportsLiving && terrain[fallbackLandIndex] == TerrainKind.Grassland)
        {
            deposits[fallbackLandIndex] = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Wheat);
        }
        else if (kind == PlanetKind.Mars)
        {
            deposits[fallbackLandIndex] = new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.IronOxide);
        }
        else
        {
            deposits[fallbackLandIndex] = new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Iron);
        }
    }
}
