using System.Globalization;
using System.Text;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Evaluated settlement candidate on a planetary map including 1-ring projected yields,
/// fresh-water access, resource richness, and deterministic settling score.
/// </summary>
public readonly record struct SettlerSiteCandidate(
    HexCoord Coord,
    bool IsValidSettleSite,
    ResourceYield CenterYield,
    ResourceYield RingYield,
    bool HasFreshWater,
    bool HasRiverOnTile,
    bool HasCoastalAccess,
    int ResourceDepositCount,
    int WorkedOverlapCount,
    int Score,
    string FormattedYieldSummary);

/// <summary>
/// Pure, engine-free evaluator that scores passable planetary tiles as city-founding sites,
/// computes fog-aware tile yields, and formats compact summaries for the [Y] yield overlay.
/// </summary>
public static class SettlerSiteEvaluator
{
    private const long FoodWeight = 4L;
    private const long MaterialsWeight = 4L;
    private const long EnergyWeight = 3L;
    private const long CreditsWeight = 3L;
    private const long SpaceResourceWeight = 3L;
    private const long ExoticsWeight = 4L;
    private const long FreshWaterBonus = 8L;
    private const long OnRiverOrOasisBonus = 3L;
    private const long DepositPresenceBonus = 5L;
    private const long HighValueDepositBonus = 3L;
    private const long CoastalAccessBonus = 2L;
    private const long WorkedOverlapPenalty = 6L;

    /// <summary>
    /// Computes the per-turn <see cref="ResourceYield"/> of <paramref name="coord"/> without leaking
    /// hidden adjacent Volcano bonuses across unexplored Fog-of-War tiles when <paramref name="respectFogOfWar"/> is true.
    /// </summary>
    public static ResourceYield CalculateTileYield(
        PlanetTurnSession session,
        HexCoord coord,
        bool respectFogOfWar = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        HexMapDimensions dims = session.Dimensions;
        if (!TryResolveCanonicalCoord(dims, coord, out HexCoord canonicalCoord, out int col, out int row))
        {
            return ResourceYield.Zero;
        }

        if (respectFogOfWar && session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
        {
            return ResourceYield.Zero;
        }

        TerrainKind terrain = session.GetTerrain(col, row);
        TileResourceDeposit? deposit = session.GetResourceDeposit(col, row);
        TileImprovementKind improvement = session.GetTileImprovement(col, row);
        bool hasRiver = session.HasRiver(col, row);

        var tile = new SaturatingYieldAccumulator();
        tile.Add(PlanetTurnSession.GetTerrainBaseYield(terrain, session.ContentCatalog));

        if (deposit is { } dep)
        {
            bool needsSpaceport = dep.RequiresSpaceport || dep.Kind.IsSpace();
            if (!needsSpaceport || session.HasSpaceport)
            {
                tile.Add(dep.ToYield());
            }
        }

        if (improvement != TileImprovementKind.None)
        {
            TileResourceDeposit? effectiveImpDeposit =
                deposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !session.HasSpaceport
                    ? null
                    : deposit;
            tile.Add(TileImprovementCatalog.GetYieldBonus(improvement, terrain, effectiveImpDeposit, session.ContentCatalog));
        }

        if (hasRiver && !terrain.IsWaterTerrain())
        {
            tile.AddFood(1L);
        }

        if (GameContentCatalog.IsTerrainPassable(session.ContentCatalog, terrain) &&
            HasVisibleAdjacentVolcano(session, dims, canonicalCoord, respectFogOfWar))
        {
            tile.AddFood(1L);
        }

        ResourceYield baseYield = tile.ToResourceYield();
        if (session.HasAtmosphere)
        {
            WeatherKind weather = session.Weather.GetWeatherAt(col, row);
            if (weather != WeatherKind.Clear &&
                !(weather == WeatherKind.RainCloud && !GameContentCatalog.IsTerrainPassable(session.ContentCatalog, terrain)))
            {
                baseYield = WeatherSimulation.ApplyWeatherToTileYield(
                    baseYield,
                    weather,
                    session.HasSpaceEraUnlocked());
            }
        }

        return baseYield;
    }

    /// <summary>
    /// Evaluates a single tile at <paramref name="coord"/> for city-founding suitability.
    /// Rejects out-of-bounds, water, impassable, unexplored (when <paramref name="respectFogOfWar"/> is true),
    /// roaded, rival-occupied, or already-settled tiles.
    /// </summary>
    public static SettlerSiteCandidate EvaluateTile(
        PlanetTurnSession session,
        HexCoord coord,
        bool respectFogOfWar = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        HexMapDimensions dims = session.Dimensions;
        if (!TryResolveCanonicalCoord(dims, coord, out HexCoord canonicalCoord, out int col, out int row))
        {
            return CreateInvalid(coord);
        }

        if (respectFogOfWar && session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
        {
            return CreateInvalid(canonicalCoord);
        }

        TerrainKind centerTerrain = session.GetTerrain(col, row);
        if (centerTerrain.IsWaterTerrain() ||
            !GameContentCatalog.IsTerrainPassable(session.ContentCatalog, centerTerrain) ||
            session.GetSettlementStage(canonicalCoord) != SettlementStage.None ||
            session.Sites.TryGetSiteAt(canonicalCoord, out _) ||
            session.RoadTiles.Contains(canonicalCoord) ||
            session.IsRivalSettlementTile(canonicalCoord) ||
            session.IsRivalBorderTile(canonicalCoord))
        {
            return CreateInvalid(canonicalCoord);
        }

        ResourceYield centerYield = CalculateTileYield(session, canonicalCoord, respectFogOfWar);
        var ringAcc = new SaturatingYieldAccumulator();
        ringAcc.Add(centerYield);

        int depositCount = 0;
        int highValueDeposits = 0;
        int workedOverlapCount = session.IsTileWorked(canonicalCoord) ? 1 : 0;
        bool hasCoastalAccess = false;
        bool hasRiverOnTile = session.HasRiver(col, row);
        bool hasFreshWater = hasRiverOnTile || centerTerrain == TerrainKind.Oasis;

        if (session.GetResourceDeposit(col, row) is { } centerDeposit)
        {
            depositCount++;
            if (IsHighValueSettlementDeposit(centerDeposit))
            {
                highValueDeposits++;
            }
        }

        Span<HexCoord> seenNeighbors = stackalloc HexCoord[6];
        int seenCount = 0;

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!dims.TryResolveNeighbor(canonicalCoord, dir, out HexCoord neighbor) ||
                neighbor == canonicalCoord ||
                ContainsCoord(seenNeighbors, seenCount, neighbor))
            {
                continue;
            }

            seenNeighbors[seenCount++] = neighbor;
            (int nCol, int nRow) = neighbor.ToOffset();
            if (respectFogOfWar && session.Fog.GetVisibility(nCol, nRow) == VisibilityState.Unexplored)
            {
                continue;
            }

            if (session.HasRiver(nCol, nRow))
            {
                hasFreshWater = true;
            }

            TerrainKind nTerrain = session.GetTerrain(nCol, nRow);
            if (nTerrain is TerrainKind.Coast or TerrainKind.CoralReef)
            {
                hasCoastalAccess = true;
            }

            bool neighborWorked = session.IsTileWorked(neighbor);
            if (neighborWorked)
            {
                workedOverlapCount++;
            }
            else
            {
                ringAcc.Add(CalculateTileYield(session, neighbor, respectFogOfWar));
            }

            if (session.GetResourceDeposit(nCol, nRow) is { } neighborDeposit)
            {
                depositCount++;
                if (!neighborWorked && IsHighValueSettlementDeposit(neighborDeposit))
                {
                    highValueDeposits++;
                }
            }
        }

        long rawScore =
            (ringAcc.Food * FoodWeight) +
            (ringAcc.Materials * MaterialsWeight) +
            (ringAcc.Energy * EnergyWeight) +
            (ringAcc.Credits * CreditsWeight) +
            (ringAcc.SpaceMetals * SpaceResourceWeight) +
            (ringAcc.FusionFuel * SpaceResourceWeight) +
            (ringAcc.Exotics * ExoticsWeight) +
            (hasFreshWater ? FreshWaterBonus : 0L) +
            (hasRiverOnTile || centerTerrain == TerrainKind.Oasis ? OnRiverOrOasisBonus : 0L) +
            (depositCount * DepositPresenceBonus) +
            (highValueDeposits * HighValueDepositBonus) +
            (hasCoastalAccess ? CoastalAccessBonus : 0L) +
            GetCenterTerrainScoreAdjustment(centerTerrain) -
            (workedOverlapCount * WorkedOverlapPenalty);

        int finalScore = (int)Math.Clamp(rawScore, 1L, int.MaxValue);
        ResourceYield ringYield = ringAcc.ToResourceYield();

        return new SettlerSiteCandidate(
            canonicalCoord,
            IsValidSettleSite: true,
            CenterYield: centerYield,
            RingYield: ringYield,
            HasFreshWater: hasFreshWater,
            HasRiverOnTile: hasRiverOnTile,
            HasCoastalAccess: hasCoastalAccess,
            ResourceDepositCount: depositCount,
            WorkedOverlapCount: workedOverlapCount,
            Score: finalScore,
            FormattedYieldSummary: FormatCompactYieldSummary(ringYield));
    }

    /// <summary>
    /// Scans the planetary map and returns up to <paramref name="maxResults"/> highest-scoring
    /// city-founding locations in deterministic order, optionally enforcing minimum hex spacing
    /// between recommendations so suggestions span distinct regions.
    /// </summary>
    public static IReadOnlyList<SettlerSiteCandidate> FindTopSites(
        PlanetTurnSession session,
        int maxResults = 5,
        bool respectFogOfWar = true,
        int minScoreThreshold = 1,
        int minSpacingBetweenSites = 2)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfNegative(maxResults);
        ArgumentOutOfRangeException.ThrowIfNegative(minSpacingBetweenSites);

        if (maxResults == 0)
        {
            return [];
        }

        HexMapDimensions dims = session.Dimensions;
        var candidates = new List<SettlerSiteCandidate>(64);

        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                SettlerSiteCandidate evaluated = EvaluateTile(session, coord, respectFogOfWar);
                if (evaluated.IsValidSettleSite && evaluated.Score >= minScoreThreshold)
                {
                    candidates.Add(evaluated);
                }
            }
        }

        if (candidates.Count == 0)
        {
            return [];
        }

        candidates.Sort(CompareCandidatesDescending);

        if (minSpacingBetweenSites == 0)
        {
            int count = Math.Min(maxResults, candidates.Count);
            return candidates.GetRange(0, count);
        }

        var selected = new List<SettlerSiteCandidate>(Math.Min(maxResults, candidates.Count));
        foreach (SettlerSiteCandidate candidate in candidates)
        {
            bool tooClose = false;
            foreach (SettlerSiteCandidate existing in selected)
            {
                if (ComputeWrappedHexDistance(dims, candidate.Coord, existing.Coord) < minSpacingBetweenSites)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
            {
                continue;
            }

            selected.Add(candidate);
            if (selected.Count >= maxResults)
            {
                break;
            }
        }

        return selected;
    }

    /// <summary>
    /// Formats a compact, invariant yield summary string such as <c>+4F +2M +1C</c>.
    /// Returns <c>0</c> when all yields are zero.
    /// </summary>
    public static string FormatCompactYieldSummary(ResourceYield yield)
    {
        var sb = new StringBuilder(32);
        AppendYieldPart(sb, yield.Food, 'F');
        AppendYieldPart(sb, yield.Materials, 'M');
        AppendYieldPart(sb, yield.Energy, 'E');
        AppendYieldPart(sb, yield.Credits, 'C');
        AppendYieldPart(sb, yield.SpaceMetals, 'S');
        AppendYieldPart(sb, yield.FusionFuel, 'U');
        AppendYieldPart(sb, yield.Exotics, 'X');
        return sb.Length > 0 ? sb.ToString() : "0";
    }

    private static bool HasVisibleAdjacentVolcano(
        PlanetTurnSession session,
        HexMapDimensions dims,
        HexCoord center,
        bool respectFogOfWar)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!dims.TryResolveNeighbor(center, dir, out HexCoord neighbor))
            {
                continue;
            }

            (int nCol, int nRow) = neighbor.ToOffset();
            if (respectFogOfWar && session.Fog.GetVisibility(nCol, nRow) == VisibilityState.Unexplored)
            {
                continue;
            }

            if (session.GetTerrain(nCol, nRow) == TerrainKind.Volcano)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsCoord(ReadOnlySpan<HexCoord> list, int count, HexCoord target)
    {
        for (int i = 0; i < count; i++)
        {
            if (list[i] == target)
            {
                return true;
            }
        }

        return false;
    }

    private static void AppendYieldPart(StringBuilder sb, int amount, char code)
    {
        if (amount <= 0)
        {
            return;
        }

        if (sb.Length > 0)
        {
            sb.Append(' ');
        }

        sb.Append('+');
        sb.Append(amount.ToString(CultureInfo.InvariantCulture));
        sb.Append(code);
    }

    private static int CompareCandidatesDescending(SettlerSiteCandidate a, SettlerSiteCandidate b)
    {
        int cmp = b.Score.CompareTo(a.Score);
        if (cmp != 0) return cmp;

        cmp = b.ResourceDepositCount.CompareTo(a.ResourceDepositCount);
        if (cmp != 0) return cmp;

        cmp = b.HasFreshWater.CompareTo(a.HasFreshWater);
        if (cmp != 0) return cmp;

        long aTotal = (long)a.RingYield.Food + a.RingYield.Materials + a.RingYield.Energy + a.RingYield.Credits;
        long bTotal = (long)b.RingYield.Food + b.RingYield.Materials + b.RingYield.Energy + b.RingYield.Credits;
        cmp = bTotal.CompareTo(aTotal);
        if (cmp != 0) return cmp;

        (int aCol, int aRow) = a.Coord.ToOffset();
        (int bCol, int bRow) = b.Coord.ToOffset();
        cmp = aRow.CompareTo(bRow);
        if (cmp != 0) return cmp;

        return aCol.CompareTo(bCol);
    }

    private static int ComputeWrappedHexDistance(HexMapDimensions dims, HexCoord a, HexCoord b)
    {
        int dist = a.DistanceTo(b);
        if (!dims.WrapsEastWest)
        {
            return dist;
        }

        (int bCol, int bRow) = b.ToOffset();
        int distRight = a.DistanceTo(HexCoord.FromOffset(bCol + dims.Width, bRow));
        int distLeft = a.DistanceTo(HexCoord.FromOffset(bCol - dims.Width, bRow));
        return Math.Min(dist, Math.Min(distRight, distLeft));
    }

    private static bool TryResolveCanonicalCoord(
        HexMapDimensions dims,
        HexCoord coord,
        out HexCoord canonicalCoord,
        out int col,
        out int row)
    {
        (int rawCol, row) = coord.ToOffset();
        if (!dims.IsRowInBounds(row))
        {
            canonicalCoord = default;
            col = -1;
            return false;
        }

        col = dims.WrapsEastWest ? dims.WrapOffsetColumn(rawCol) : rawCol;
        if (!dims.IsOffsetInBounds(col, row))
        {
            canonicalCoord = default;
            return false;
        }

        canonicalCoord = HexCoord.FromOffset(col, row);
        return true;
    }

    private static bool IsHighValueSettlementDeposit(TileResourceDeposit deposit) =>
        deposit.Flavor is
            ResourceDepositFlavor.Wheat or
            ResourceDepositFlavor.Cattle or
            ResourceDepositFlavor.Horses or
            ResourceDepositFlavor.Fish or
            ResourceDepositFlavor.TunaSchools or
            ResourceDepositFlavor.Whales or
            ResourceDepositFlavor.Gold or
            ResourceDepositFlavor.Gems or
            ResourceDepositFlavor.Iron or
            ResourceDepositFlavor.Copper or
            ResourceDepositFlavor.AncientRuins or
            ResourceDepositFlavor.AncientTreasure;

    private static long GetCenterTerrainScoreAdjustment(TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Oasis => 3L,
            TerrainKind.Grassland or TerrainKind.Plains => 2L,
            TerrainKind.Hills => 1L,
            TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Tundra or TerrainKind.Snow => -2L,
            _ => 0L,
        };

    private static SettlerSiteCandidate CreateInvalid(HexCoord coord) =>
        new(
            coord,
            IsValidSettleSite: false,
            CenterYield: ResourceYield.Zero,
            RingYield: ResourceYield.Zero,
            HasFreshWater: false,
            HasRiverOnTile: false,
            HasCoastalAccess: false,
            ResourceDepositCount: 0,
            WorkedOverlapCount: 0,
            Score: 0,
            FormattedYieldSummary: "0");

    private struct SaturatingYieldAccumulator
    {
        public long Food;
        public long Materials;
        public long Energy;
        public long Credits;
        public long SpaceMetals;
        public long FusionFuel;
        public long Exotics;

        public void Add(ResourceYield y)
        {
            Food += y.Food;
            Materials += y.Materials;
            Energy += y.Energy;
            Credits += y.Credits;
            SpaceMetals += y.SpaceMetals;
            FusionFuel += y.FusionFuel;
            Exotics += y.Exotics;
        }

        public void AddFood(long delta) => Food += delta;

        public readonly ResourceYield ToResourceYield() =>
            new(
                food: (int)Math.Clamp(Food, 0L, int.MaxValue),
                materials: (int)Math.Clamp(Materials, 0L, int.MaxValue),
                energy: (int)Math.Clamp(Energy, 0L, int.MaxValue),
                credits: (int)Math.Clamp(Credits, 0L, int.MaxValue),
                spaceMetals: (int)Math.Clamp(SpaceMetals, 0L, int.MaxValue),
                fusionFuel: (int)Math.Clamp(FusionFuel, 0L, int.MaxValue),
                exotics: (int)Math.Clamp(Exotics, 0L, int.MaxValue));
    }
}
