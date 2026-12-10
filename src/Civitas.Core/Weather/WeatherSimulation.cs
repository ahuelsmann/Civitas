using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Weather;

/// <summary>
/// Deterministic, engine-free planetary weather simulation handling initial seeding,
/// 1-hex per-turn atmospheric drift, dissipation, spawning, and tile yield modifiers.
/// </summary>
public static class WeatherSimulation
{
    private const ulong InitialSeedSalt = 0x5745_4154_4845_5201UL;
    private const ulong DriftSeedSalt = 0x4452_4946_545F_0002UL;
    private const ulong SpawnSeedSalt = 0x5350_4157_4E5F_0003UL;

    /// <summary>
    /// Applies the yield bonus or malus of <paramref name="weather"/> to <paramref name="baseYield"/>,
    /// clamping any malus cleanly at zero.
    /// </summary>
    public static ResourceYield ApplyWeatherToTileYield(
        ResourceYield baseYield,
        WeatherKind weather,
        bool hasSpaceEraEnergyBonus = false)
    {
        return weather switch
        {
            WeatherKind.Clear => baseYield,
            WeatherKind.RainCloud => new ResourceYield(
                food: checked(baseYield.Food + 1),
                materials: baseYield.Materials,
                energy: baseYield.Energy,
                credits: baseYield.Credits,
                spaceMetals: baseYield.SpaceMetals,
                fusionFuel: baseYield.FusionFuel,
                exotics: baseYield.Exotics),
            WeatherKind.StormCloud => new ResourceYield(
                food: baseYield.Food,
                materials: Math.Max(0, baseYield.Materials - 1),
                energy: hasSpaceEraEnergyBonus ? checked(baseYield.Energy + 1) : baseYield.Energy,
                credits: Math.Max(0, baseYield.Credits - 1),
                spaceMetals: baseYield.SpaceMetals,
                fusionFuel: baseYield.FusionFuel,
                exotics: baseYield.Exotics),
            WeatherKind.Tornado => new ResourceYield(
                food: Math.Max(0, baseYield.Food - 2),
                materials: Math.Max(0, baseYield.Materials - 2),
                energy: baseYield.Energy,
                credits: baseYield.Credits,
                spaceMetals: baseYield.SpaceMetals,
                fusionFuel: baseYield.FusionFuel,
                exotics: baseYield.Exotics),
            WeatherKind.Blizzard => new ResourceYield(
                food: Math.Max(0, baseYield.Food - 1),
                materials: Math.Max(0, baseYield.Materials - 1),
                energy: baseYield.Energy,
                credits: baseYield.Credits,
                spaceMetals: baseYield.SpaceMetals,
                fusionFuel: baseYield.FusionFuel,
                exotics: baseYield.Exotics),
            _ => throw new ArgumentOutOfRangeException(nameof(weather), weather, "WeatherKind must be a defined enum value."),
        };
    }

    /// <summary>
    /// Deterministically seeds initial <see cref="WeatherKind.RainCloud"/>, <see cref="WeatherKind.StormCloud"/>,
    /// and <see cref="WeatherKind.Tornado"/> cells into <paramref name="grid"/> from <paramref name="worldSeed"/>
    /// and <paramref name="turnNumber"/>.
    /// </summary>
    [CLSCompliant(false)]
    public static void SeedInitialWeather(
        WeatherGrid grid,
        ReadOnlySpan<TerrainKind> terrain,
        WorldSeed worldSeed,
        int turnNumber = 1,
        bool allowBlizzards = true,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV2)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ValidateTerrainAndTurn(grid, terrain, turnNumber);

        grid.ClearAll();
        WorldSeed seed = worldSeed.Derive(InitialSeedSalt ^ (ulong)(uint)turnNumber);
        SpawnMissingWeather(grid, terrain, seed, streamSalt: 0x1001UL, allowBlizzards, generationVersion);
    }

    /// <summary>
    /// Advances all active weather cells in <paramref name="grid"/> by one turn: ticks lifetimes,
    /// drifts surviving cells by 1 hex deterministically, dissipates expired cells, and optionally
    /// spawns fresh weather systems up to biome target densities.
    /// </summary>
    [CLSCompliant(false)]
    public static void AdvanceTurn(
        WeatherGrid grid,
        ReadOnlySpan<TerrainKind> terrain,
        WorldSeed worldSeed,
        int nextTurnNumber,
        bool allowSpawning = true,
        bool allowBlizzards = true,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV2)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ValidateTerrainAndTurn(grid, terrain, nextTurnNumber);

        IReadOnlyList<WeatherCell> previousCells = grid.GetActiveCells();
        grid.ClearAll();

        WorldSeed driftSeed = worldSeed.Derive(DriftSeedSalt ^ ((ulong)(uint)nextTurnNumber * 0x9E37_79B9_7F4A_7C15UL));
        HexMapDimensions dimensions = grid.Dimensions;

        for (int i = 0; i < previousCells.Count; i++)
        {
            WeatherCell cell = previousCells[i];
            int nextRemaining = cell.RemainingTurns - 1;
            if (nextRemaining <= 0)
            {
                continue;
            }

            if (cell.Kind == WeatherKind.Blizzard && !allowBlizzards)
            {
                continue;
            }

            if (TryResolveDriftDestination(grid, dimensions, terrain, cell, driftSeed, (ulong)(i + 1), out HexCoord destination))
            {
                grid.SetWeather(destination, cell.Kind, nextRemaining);
            }
        }

        if (allowSpawning)
        {
            WorldSeed spawnSeed = worldSeed.Derive(SpawnSeedSalt ^ ((ulong)(uint)nextTurnNumber * 0xBF58_476D_1CE4_E5B9UL));
            SpawnMissingWeather(grid, terrain, spawnSeed, streamSalt: 0x2002UL, allowBlizzards, generationVersion);
        }
    }

    internal static (int RainTarget, int StormTarget, int TornadoTarget, int BlizzardTarget) ComputeTargetCounts(
        int totalTiles,
        bool allowBlizzards = true,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV2)
    {
        if (totalTiles < 12)
        {
            return (0, 0, 0, 0);
        }

        if (generationVersion < WorldGenerationVersion.CurrentV2)
        {
            int v1Rain = totalTiles >= 700 ? 2 : 1;
            int v1Storm = 1;
            int v1Tornado = totalTiles >= 36 ? 1 : 0;
            return (v1Rain, v1Storm, v1Tornado, 0);
        }

        int rain = totalTiles >= 1600 ? 2 : 1;
        int storm = totalTiles >= 1600 ? 2 : 1;
        int tornado = totalTiles >= 36 ? 1 : 0;
        int blizzard = allowBlizzards && totalTiles >= 120 ? (totalTiles >= 1600 ? 2 : 1) : 0;
        return (rain, storm, tornado, blizzard);
    }

    internal static bool IsPreferredTerrain(WeatherKind kind, TerrainKind terrain) =>
        kind switch
        {
            WeatherKind.RainCloud => terrain is
                TerrainKind.Grassland or
                TerrainKind.Plains or
                TerrainKind.Coast or
                TerrainKind.Forest or
                TerrainKind.Jungle or
                TerrainKind.Marsh or
                TerrainKind.Oasis,
            WeatherKind.StormCloud => terrain is
                TerrainKind.Ocean or
                TerrainKind.Coast or
                TerrainKind.Hills or
                TerrainKind.CoralReef or
                TerrainKind.Mountain,
            WeatherKind.Tornado => terrain is
                TerrainKind.Plains or
                TerrainKind.Desert or
                TerrainKind.DesertDunes or
                TerrainKind.Grassland,
            WeatherKind.Blizzard => terrain is
                TerrainKind.Snow or
                TerrainKind.Glacier or
                TerrainKind.Tundra,
            _ => false,
        };

    private static void SpawnMissingWeather(
        WeatherGrid grid,
        ReadOnlySpan<TerrainKind> terrain,
        WorldSeed seed,
        ulong streamSalt,
        bool allowBlizzards,
        WorldGenerationVersion generationVersion)
    {
        (int rainTarget, int stormTarget, int tornadoTarget, int blizzardTarget) =
            ComputeTargetCounts(grid.Dimensions.TotalTiles, allowBlizzards, generationVersion);
        ulong streamOffset = streamSalt;

        streamOffset = SpawnForKind(grid, terrain, WeatherKind.Tornado, tornadoTarget, minTurns: 2, turnSpan: 2, seed, streamOffset);
        streamOffset = SpawnForKind(grid, terrain, WeatherKind.StormCloud, stormTarget, minTurns: 2, turnSpan: 3, seed, streamOffset);
        if (blizzardTarget > 0)
        {
            streamOffset = SpawnForKind(grid, terrain, WeatherKind.Blizzard, blizzardTarget, minTurns: 3, turnSpan: 3, seed, streamOffset);
        }

        _ = SpawnForKind(grid, terrain, WeatherKind.RainCloud, rainTarget, minTurns: 3, turnSpan: 3, seed, streamOffset);
    }

    private static ulong SpawnForKind(
        WeatherGrid grid,
        ReadOnlySpan<TerrainKind> terrain,
        WeatherKind kind,
        int targetCount,
        int minTurns,
        int turnSpan,
        WorldSeed seed,
        ulong streamCursor)
    {
        int existing = grid.CountActive(kind);
        int needed = targetCount - existing;
        if (needed <= 0)
        {
            return streamCursor;
        }

        HexMapDimensions dims = grid.Dimensions;
        var preferred = new List<int>();
        var fallback = new List<int>();

        for (int i = 0; i < terrain.Length; i++)
        {
            int col = i % dims.Width;
            int row = i / dims.Width;
            if (grid.GetWeatherAt(col, row) != WeatherKind.Clear)
            {
                continue;
            }

            if (IsPreferredTerrain(kind, terrain[i]))
            {
                preferred.Add(i);
            }
            else if (kind == WeatherKind.Blizzard)
            {
                if (IsPolarBlizzardLatitudeFallback(dims, row, terrain[i]))
                {
                    fallback.Add(i);
                }
            }
            else if (kind != WeatherKind.Tornado || terrain[i].IsPassableByLandUnit())
            {
                fallback.Add(i);
            }
        }

        List<int> pool = preferred.Count > 0 ? preferred : fallback;
        int placed = 0;
        while (placed < needed && pool.Count > 0)
        {
            int pick = seed.NextInt(streamCursor++, pool.Count);
            int tileIndex = pool[pick];
            pool.RemoveAt(pick);

            HexCoord coord = HexCoord.FromOffset(tileIndex % dims.Width, tileIndex / dims.Width);
            int lifetime = minTurns + seed.NextInt(streamCursor++, turnSpan);
            grid.SetWeather(coord, kind, lifetime);
            placed++;
        }

        return streamCursor;
    }

    private static bool IsBlizzardEligibleForTile(HexMapDimensions dimensions, ReadOnlySpan<TerrainKind> terrain, HexCoord coord)
    {
        int idx = dimensions.ResolveAxialIndex(coord, out _);
        return IsPreferredTerrain(WeatherKind.Blizzard, terrain[idx]);
    }

    private static bool IsPolarBlizzardLatitudeFallback(HexMapDimensions dimensions, int row, TerrainKind terrain)
    {
        long heightSpan = Math.Max(1, dimensions.Height - 1);
        long absLatNumer = Math.Abs((2L * row) - heightSpan);
        return absLatNumer * 100L >= 78L * heightSpan && terrain != TerrainKind.Volcano;
    }

    private static bool TryResolveDriftDestination(
        WeatherGrid grid,
        HexMapDimensions dimensions,
        ReadOnlySpan<TerrainKind> terrain,
        WeatherCell cell,
        WorldSeed driftSeed,
        ulong cellIndex,
        out HexCoord destination)
    {
        (int col, int row) = cell.Coord.ToOffset();
        ulong cellHash = unchecked(
            (cellIndex * 0x517C_C1B7_2722_0A95UL) ^
            ((ulong)(uint)col * 0x9E37_79B9UL) ^
            ((ulong)(uint)row * 0xBF58_476DUL) ^
            ((ulong)(uint)cell.Kind * 0x94D0_49BBUL));
        ReadOnlySpan<HexDirection> allDirections = HexDirectionExtensions.All;
        int startDir = driftSeed.NextInt(cellHash, allDirections.Length);

        for (int attempt = 0; attempt < allDirections.Length; attempt++)
        {
            HexDirection dir = allDirections[(startDir + attempt) % allDirections.Length];
            if (dimensions.TryResolveNeighbor(cell.Coord, dir, out HexCoord candidate) &&
                grid.GetWeatherAt(candidate) == WeatherKind.Clear &&
                (cell.Kind != WeatherKind.Blizzard || IsBlizzardEligibleForTile(dimensions, terrain, candidate)))
            {
                destination = candidate;
                return true;
            }
        }

        if (grid.GetWeatherAt(cell.Coord) == WeatherKind.Clear &&
            (cell.Kind != WeatherKind.Blizzard || IsBlizzardEligibleForTile(dimensions, terrain, cell.Coord)))
        {
            destination = cell.Coord;
            return true;
        }

        destination = default;
        return false;
    }

    private static void ValidateTerrainAndTurn(
        WeatherGrid grid,
        ReadOnlySpan<TerrainKind> terrain,
        int turnNumber)
    {
        if (terrain.Length != grid.Dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {grid.Dimensions.TotalTiles} terrain tiles for {grid.Dimensions.Width}x{grid.Dimensions.Height} map, got {terrain.Length}.",
                nameof(terrain));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);
    }
}
