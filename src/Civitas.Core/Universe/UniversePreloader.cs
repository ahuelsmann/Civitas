using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// Summary metrics produced by preloading every star system and planetary map in a <see cref="Universe"/>.
/// </summary>
public readonly record struct UniversePreloadReport(
    int StarSystemCount,
    int PlanetCount,
    long TotalTiles);

/// <summary>
/// Deterministic galaxy-wide preloader materializing every <see cref="StarSystem"/> spatial map
/// and every <see cref="Planet"/> surface map across the entire <see cref="Universe"/>.
/// Supports both sequential and <see cref="Parallel"/> execution with bit-for-bit identical output.
/// </summary>
[CLSCompliant(false)]
public static class UniversePreloader
{
    /// <summary>
    /// Materializes every star system map and every planet/moon surface map in <paramref name="universe"/>.
    /// </summary>
    public static UniversePreloadReport PreloadAll(
        Universe universe,
        bool useParallel = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(universe);
        cancellationToken.ThrowIfCancellationRequested();

        HexMapDimensions systemDimensions = universe.HomeStarSystem.SpatialMap?.Dimensions
            ?? new HexMapDimensions(48, 48, wrapsEastWest: false);

        var allPlanets = new List<Planet>(universe.StarSystems.Count * 8);
        foreach (StarSystem system in universe.StarSystems)
        {
            foreach (Planet planet in system.Planets)
            {
                allPlanets.Add(planet);
            }
        }

        if (useParallel)
        {
            var parallelOptions = new ParallelOptions { CancellationToken = cancellationToken };
            Parallel.For(0, universe.StarSystems.Count, parallelOptions, i =>
            {
                StarSystem system = universe.StarSystems[i];
                EnsureSystemSpatialMap(system, systemDimensions, universe.ContentCatalog);
            });

            Parallel.For(0, allPlanets.Count, parallelOptions, i =>
            {
                Planet planet = allPlanets[i];
                _ = planet.MaterializeMap(useParallel: true, cancellationToken);
            });
        }
        else
        {
            for (int i = 0; i < universe.StarSystems.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                EnsureSystemSpatialMap(universe.StarSystems[i], systemDimensions, universe.ContentCatalog);
            }

            for (int i = 0; i < allPlanets.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _ = allPlanets[i].MaterializeMap(useParallel: false, cancellationToken);
            }
        }

        long totalTiles = 0;
        foreach (Planet planet in allPlanets)
        {
            totalTiles += planet.MapDimensions.TotalTiles;
        }

        return new UniversePreloadReport(universe.StarSystems.Count, allPlanets.Count, totalTiles);
    }

    /// <summary>
    /// Asynchronously materializes every star system and planet surface map in <paramref name="universe"/> off-thread.
    /// </summary>
    public static Task<UniversePreloadReport> PreloadAllAsync(
        Universe universe,
        bool useParallel = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(universe);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => PreloadAll(universe, useParallel, cancellationToken), cancellationToken);
    }

    private static void EnsureSystemSpatialMap(
        StarSystem system,
        HexMapDimensions systemDimensions,
        IGameContentCatalog? contentCatalog)
    {
        if (system.SpatialMap is not null)
        {
            return;
        }

        var sunCoords = new HexCoord[system.Suns.Count];
        for (int s = 0; s < system.Suns.Count; s++)
        {
            sunCoords[s] = system.Suns[s].Coord;
        }

        int minOrbitDistance = system.FootprintSize > 1 ? 4 : 2;
        StarSystemMap generated = StarSystemGenerator.GenerateOuterSystem(systemDimensions, system.SystemSeed, sunCoords, contentCatalog, minOrbitDistance);
        system.AttachSpatialMap(generated);
    }
}
