using System.Diagnostics;
using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Benchmarks;

/// <summary>
/// Reproducible deterministic benchmark comparing Full Galaxy Preload (Sequential vs. <see cref="Parallel"/>)
/// against On-Demand Lazy Load + Warm Cache across all star systems, planets, and moons.
/// Run via <c>dotnet run --project benchmarks/Civitas.Benchmarks/Civitas.Benchmarks.csproj -c Release -- --galaxy-report</c>.
/// </summary>
public static class GalaxyPreloadVsOnDemandBenchmark
{
    private static readonly HexMapDimensions HomePlanetDimensions = new(160, 128, wrapsEastWest: true);
    private static readonly HexMapDimensions OuterPlanetDimensions = StarSystemTurnSession.DefaultDemoPlanetDimensions;
    private static readonly HexMapDimensions StarSystemDimensions = new(28, 28, wrapsEastWest: false);
    private static readonly HexMapDimensions GalaxyDimensions = new(32, 24, wrapsEastWest: false);

    public static int RunAndPrintReport()
    {
        WarmupJit();

        PrintHeader("=== Civitas #63 Reproducible Galaxy Benchmark (Preload vs. On-Demand) ===");
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Environment: .NET {Environment.Version}, {Environment.ProcessorCount} logical cores, OS={Environment.OSVersion}"));
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Dimensions: Sol={HomePlanetDimensions.Width}x{HomePlanetDimensions.Height} ({HomePlanetDimensions.TotalTiles} tiles), Outer={OuterPlanetDimensions.Width}x{OuterPlanetDimensions.Height} ({OuterPlanetDimensions.TotalTiles} tiles), System={StarSystemDimensions.Width}x{StarSystemDimensions.Height}, Galaxy={GalaxyDimensions.Width}x{GalaxyDimensions.Height}"));
        Console.WriteLine();

        // 1. Baseline Campaign Startup (On-Demand: Sol Earth 160x128 + Mars 160x128 + Galaxy + Sol System).
        long baseMemBefore = MeasureSettledMemoryBytes();
        var startupSw = Stopwatch.StartNew();
        var startupCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            HomePlanetDimensions,
            StarSystemDimensions,
            GalaxyDimensions,
            rivalCount: 2,
            outerPlanetDimensions: OuterPlanetDimensions);
        startupSw.Stop();
        long startupMemAfter = MeasureSettledMemoryBytes();
        long startupRamDeltaBytes = Math.Max(0L, startupMemAfter - baseMemBefore);
        GC.KeepAlive(startupCampaign);

        // 2. Full Galaxy Preload - Sequential (Compact 48x32 Outer Worlds).
        var seqCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            HomePlanetDimensions,
            StarSystemDimensions,
            GalaxyDimensions,
            rivalCount: 0,
            outerPlanetDimensions: OuterPlanetDimensions);
        long seqMemBefore = MeasureSettledMemoryBytes();
        var seqSw = Stopwatch.StartNew();
        UniversePreloadReport seqReport = UniversePreloader.PreloadAll(seqCampaign.Universe, useParallel: false);
        seqSw.Stop();
        long seqMemAfter = MeasureSettledMemoryBytes();
        long seqRamDeltaBytes = Math.Max(0L, seqMemAfter - seqMemBefore);

        // 3. Full Galaxy Preload - Parallel.For (Compact 48x32 Outer Worlds).
        var parCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            HomePlanetDimensions,
            StarSystemDimensions,
            GalaxyDimensions,
            rivalCount: 0,
            outerPlanetDimensions: OuterPlanetDimensions);
        long parMemBefore = MeasureSettledMemoryBytes();
        var parSw = Stopwatch.StartNew();
        UniversePreloadReport parReport = UniversePreloader.PreloadAll(parCampaign.Universe, useParallel: true);
        parSw.Stop();
        long parMemAfter = MeasureSettledMemoryBytes();
        long parRamDeltaBytes = Math.Max(0L, parMemAfter - parMemBefore);

        bool bitIdentical = VerifyBitIdenticalUniverses(seqCampaign.Universe, parCampaign.Universe);
        GC.KeepAlive(seqCampaign);
        GC.KeepAlive(parCampaign);

        // 4. Full Galaxy Preload - Parallel.For with Uniform 160x128 Outer Worlds (Scalability Comparison).
        var uniformCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            HomePlanetDimensions,
            StarSystemDimensions,
            GalaxyDimensions,
            rivalCount: 0,
            outerPlanetDimensions: HomePlanetDimensions);
        long uniformMemBefore = MeasureSettledMemoryBytes();
        var uniformSw = Stopwatch.StartNew();
        UniversePreloadReport uniformReport = UniversePreloader.PreloadAll(uniformCampaign.Universe, useParallel: true);
        uniformSw.Stop();
        long uniformMemAfter = MeasureSettledMemoryBytes();
        long uniformRamDeltaBytes = Math.Max(0L, uniformMemAfter - uniformMemBefore);
        GC.KeepAlive(uniformCampaign);

        // 5. On-Demand Lazy Load + Warm Cache Benchmark.
        //    First measure pure map materialization (apples-to-apples with UniversePreloader),
        //    then full playable session lazy loading + warm cache switches.
        var lazyCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            HomePlanetDimensions,
            StarSystemDimensions,
            GalaxyDimensions,
            rivalCount: 2,
            outerPlanetDimensions: OuterPlanetDimensions);
        lazyCampaign.RevealAllSystemsAndBodiesForDemo();

        StarSystem firstOuterSystem = lazyCampaign.Universe.StarSystems.First(static s => !s.IsHomeSystem);
        long coldMapMemBefore = MeasureSettledMemoryBytes();
        var coldMapSw = Stopwatch.StartNew();
        HexCoord[] outerSunCoords = [.. firstOuterSystem.Suns.Select(static s => s.Coord)];
        StarSystemMap coldOuterMap = StarSystemGenerator.GenerateOuterSystem(
            StarSystemDimensions,
            firstOuterSystem.SystemSeed,
            outerSunCoords,
            lazyCampaign.Universe.ContentCatalog,
            firstOuterSystem.FootprintSize > 1 ? 4 : 2);
        PlanetMap coldOuterPlanetMap = firstOuterSystem.Planets[0].MaterializeMap(useParallel: true).UnderlyingMap;
        coldMapSw.Stop();
        long coldMapMemAfter = MeasureSettledMemoryBytes();
        long coldMapRamDelta = Math.Max(0L, coldMapMemAfter - coldMapMemBefore);
        GC.KeepAlive(coldOuterMap);
        GC.KeepAlive(coldOuterPlanetMap);

        StarSystem secondOuterSystem = lazyCampaign.Universe.StarSystems.Skip(1).First(static s => !s.IsHomeSystem);
        long coldOuterBefore = MeasureSettledMemoryBytes();
        var coldOuterSw = Stopwatch.StartNew();
        bool enteredOuter = lazyCampaign.TrySelectStarSystem(secondOuterSystem.Coord, allowUnexplored: true);
        HexCoord outerInnerCoord = lazyCampaign.ActiveStarSystemSession.Map.EarthCoord;
        bool enteredOuterPlanet = lazyCampaign.TrySelectPlanet(outerInnerCoord, allowUnexplored: true);
        coldOuterSw.Stop();
        long coldOuterAfter = MeasureSettledMemoryBytes();
        long coldOuterRamDelta = Math.Max(0L, coldOuterAfter - coldOuterBefore);

        // Cold Sol Luna (160x128) lazy generation.
        lazyCampaign.TrySelectStarSystem(lazyCampaign.GalaxySession.Map.HomeSystemCoord, allowUnexplored: true);
        HexCoord solLunaCoord = lazyCampaign.HomeStarSystemSession.Map.MoonCoord;
        long coldLunaBefore = MeasureSettledMemoryBytes();
        var coldLunaSw = Stopwatch.StartNew();
        bool enteredSolLuna = lazyCampaign.TrySelectPlanet(solLunaCoord, allowUnexplored: true);
        coldLunaSw.Stop();
        long coldLunaAfter = MeasureSettledMemoryBytes();
        long coldLunaRamDelta = Math.Max(0L, coldLunaAfter - coldLunaBefore);

        // Warm cached switch (1000 iterations averaged for precision).
        const int warmIterations = 1000;
        long warmBefore = MeasureSettledMemoryBytes();
        var warmSw = Stopwatch.StartNew();
        for (int i = 0; i < warmIterations; i++)
        {
            _ = lazyCampaign.TrySelectStarSystem(secondOuterSystem.Coord, allowUnexplored: true);
            _ = lazyCampaign.TrySelectPlanet(outerInnerCoord, allowUnexplored: true);
            _ = lazyCampaign.TrySelectStarSystem(lazyCampaign.GalaxySession.Map.HomeSystemCoord, allowUnexplored: true);
            _ = lazyCampaign.TrySelectPlanet(solLunaCoord, allowUnexplored: true);
        }
        warmSw.Stop();
        long warmAfter = MeasureSettledMemoryBytes();
        double warmAvgMs = warmSw.Elapsed.TotalMilliseconds / (warmIterations * 4.0);
        long warmRamDelta = Math.Max(0L, warmAfter - warmBefore);

        // 6. Full Galaxy On-Demand Pure Map Traversal (sequential per-system/planet lazy map materialization, apples-to-apples counterpart to UniversePreloader).
        var mapTraversalCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            HomePlanetDimensions,
            StarSystemDimensions,
            GalaxyDimensions,
            rivalCount: 0,
            outerPlanetDimensions: OuterPlanetDimensions);
        long mapTraversalBefore = MeasureSettledMemoryBytes();
        var mapTraversalSw = Stopwatch.StartNew();
        var retainedSystemMaps = new List<StarSystemMap>(23);
        int mapSystems = 0;
        int mapBodies = 0;
        foreach (StarSystem sys in mapTraversalCampaign.Universe.StarSystems)
        {
            if (sys.SpatialMap is null)
            {
                HexCoord[] sunCoords = [.. sys.Suns.Select(static s => s.Coord)];
                StarSystemMap sysMap = StarSystemGenerator.GenerateOuterSystem(
                    StarSystemDimensions,
                    sys.SystemSeed,
                    sunCoords,
                    mapTraversalCampaign.Universe.ContentCatalog,
                    sys.FootprintSize > 1 ? 4 : 2);
                retainedSystemMaps.Add(sysMap);
            }
            else
            {
                retainedSystemMaps.Add(sys.SpatialMap);
            }

            mapSystems++;
            foreach (Planet planet in sys.Planets)
            {
                _ = planet.MaterializeMap(useParallel: true);
                mapBodies++;
            }
        }
        mapTraversalSw.Stop();
        long mapTraversalAfter = MeasureSettledMemoryBytes();
        long mapTraversalRamDelta = Math.Max(0L, mapTraversalAfter - mapTraversalBefore);
        GC.KeepAlive(retainedSystemMaps);
        GC.KeepAlive(mapTraversalCampaign);

        // 7. Full Galaxy On-Demand Playable Session Traversal (all 23 star systems + all 185 planets/moons).
        var traversalCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            HomePlanetDimensions,
            StarSystemDimensions,
            GalaxyDimensions,
            rivalCount: 0,
            outerPlanetDimensions: OuterPlanetDimensions);
        traversalCampaign.RevealAllSystemsAndBodiesForDemo();
        long traversalBefore = MeasureSettledMemoryBytes();
        var traversalSw = Stopwatch.StartNew();
        int visitedSystems = 0;
        int visitedBodies = 0;
        int expectedBodies = 0;
        foreach (StarSystem sys in traversalCampaign.Universe.StarSystems)
        {
            expectedBodies += sys.Planets.Count;
            if (traversalCampaign.TrySelectStarSystem(sys.Coord, allowUnexplored: false))
            {
                visitedSystems++;
                foreach (Planet planet in sys.Planets)
                {
                    if (traversalCampaign.TrySelectPlanet(planet.Coord, allowUnexplored: false))
                    {
                        visitedBodies++;
                    }
                }
            }
        }
        traversalSw.Stop();
        long traversalAfter = MeasureSettledMemoryBytes();
        long traversalRamDelta = Math.Max(0L, traversalAfter - traversalBefore);
        GC.KeepAlive(traversalCampaign);
        GC.KeepAlive(lazyCampaign);

        double speedup = seqSw.Elapsed.TotalMilliseconds / Math.Max(0.001, parSw.Elapsed.TotalMilliseconds);

        PrintHeader("--- Full Galaxy Preload (Sequential vs. Parallel.For) ---");
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Startup Baseline (On-Demand): {startupSw.Elapsed.TotalMilliseconds:F2} ms | RAM delta: {ToMb(startupRamDeltaBytes):F2} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Full Preload Sequential (Outer {OuterPlanetDimensions.Width}x{OuterPlanetDimensions.Height}): {seqSw.Elapsed.TotalMilliseconds:F2} ms | Systems: {seqReport.StarSystemCount} | Bodies: {seqReport.PlanetCount} | Tiles: {seqReport.TotalTiles:N0} | RAM delta: {ToMb(seqRamDeltaBytes):F2} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Full Preload Parallel   (Outer {OuterPlanetDimensions.Width}x{OuterPlanetDimensions.Height}): {parSw.Elapsed.TotalMilliseconds:F2} ms | Speedup: {speedup:F2}x | Systems: {parReport.StarSystemCount} | Bodies: {parReport.PlanetCount} | Tiles: {parReport.TotalTiles:N0} | RAM delta: {ToMb(parRamDeltaBytes):F2} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Full Preload Parallel   (Uniform 160x128): {uniformSw.Elapsed.TotalMilliseconds:F2} ms | Systems: {uniformReport.StarSystemCount} | Bodies: {uniformReport.PlanetCount} | Tiles: {uniformReport.TotalTiles:N0} | RAM delta: {ToMb(uniformRamDeltaBytes):F2} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Bit-for-Bit Identical (Seq vs Parallel): {bitIdentical}"));
        Console.WriteLine();
        PrintHeader("--- On-Demand Lazy Load + Warm Cache ---");
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Cold Outer Map Materialization (1 Sys + 1 {OuterPlanetDimensions.Width}x{OuterPlanetDimensions.Height} Map): {coldMapSw.Elapsed.TotalMilliseconds:F2} ms | RAM delta: {ToMb(coldMapRamDelta):F2} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Cold Outer Playable Session (1 Sys + 1 {OuterPlanetDimensions.Width}x{OuterPlanetDimensions.Height} Body): {coldOuterSw.Elapsed.TotalMilliseconds:F2} ms (entered={enteredOuter && enteredOuterPlanet}) | RAM delta: {ToMb(coldOuterRamDelta):F2} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Cold Sol Luna (160x128 Parallel): {coldLunaSw.Elapsed.TotalMilliseconds:F2} ms (entered={enteredSolLuna}) | RAM delta: {ToMb(coldLunaRamDelta):F2} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Warm Cached Scale/Planet Switch (avg): {warmAvgMs:F4} ms | RAM delta: {ToMb(warmRamDelta):F3} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Full On-Demand Map Materialization ({mapSystems} systems, {mapBodies} bodies): {mapTraversalSw.Elapsed.TotalMilliseconds:F2} ms | RAM delta: {ToMb(mapTraversalRamDelta):F2} MB"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Full On-Demand Galaxy Traversal ({visitedSystems}/{traversalCampaign.Universe.StarSystems.Count} systems, {visitedBodies}/{expectedBodies} bodies): {traversalSw.Elapsed.TotalMilliseconds:F2} ms | RAM delta: {ToMb(traversalRamDelta):F2} MB"));

        const int expectedFixtureSystems = 23;
        const int expectedFixtureBodies = 185;
        if (!bitIdentical ||
            !enteredOuter ||
            !enteredOuterPlanet ||
            !enteredSolLuna ||
            parReport.StarSystemCount != expectedFixtureSystems ||
            parReport.PlanetCount != expectedFixtureBodies ||
            mapSystems != expectedFixtureSystems ||
            mapBodies != expectedFixtureBodies ||
            visitedSystems != expectedFixtureSystems ||
            visitedBodies != expectedFixtureBodies ||
            expectedBodies != expectedFixtureBodies)
        {
            Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Benchmark validation failed (bitIdentical={bitIdentical}, visitedSystems={visitedSystems}/{expectedFixtureSystems}, visitedBodies={visitedBodies}/{expectedFixtureBodies})."));
            return 1;
        }

        return 0;
    }

    private static void PrintHeader(string text) => Console.Out.WriteLine(text);

    private static void WarmupJit()
    {
        var warmupDims = new HexMapDimensions(24, 16, wrapsEastWest: true);
        var warmupSys = new HexMapDimensions(15, 11, wrapsEastWest: false);
        var warmupGal = new HexMapDimensions(15, 11, wrapsEastWest: false);
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, warmupDims, warmupSys, warmupGal, rivalCount: 0);
        _ = UniversePreloader.PreloadAll(campaign.Universe, useParallel: false);

        var campaignPar = new MultiScaleCampaignSession(WorldSeed.Default, warmupDims, warmupSys, warmupGal, rivalCount: 0);
        _ = UniversePreloader.PreloadAll(campaignPar.Universe, useParallel: true);
        _ = PlanetMapGenerator.GenerateParallel(HomePlanetDimensions, PlanetKind.EarthLike, WorldSeed.Default, useEarthTemplate: true);
    }

    private static bool VerifyBitIdenticalUniverses(Universe a, Universe b)
    {
        if (a.StarSystems.Count != b.StarSystems.Count)
        {
            return false;
        }

        for (int s = 0; s < a.StarSystems.Count; s++)
        {
            StarSystem sysA = a.StarSystems[s];
            StarSystem sysB = b.StarSystems[s];
            if (sysA.Planets.Count != sysB.Planets.Count ||
                sysA.SpatialMap is null ||
                sysB.SpatialMap is null ||
                !sysA.SpatialMap.ToObjectArray().SequenceEqual(sysB.SpatialMap.ToObjectArray()))
            {
                return false;
            }

            for (int p = 0; p < sysA.Planets.Count; p++)
            {
                PlanetMap mapA = sysA.Planets[p].Map.UnderlyingMap;
                PlanetMap mapB = sysB.Planets[p].Map.UnderlyingMap;
                if (!Equals(mapA.Dimensions, mapB.Dimensions) ||
                    mapA.StartingSettlerCoord != mapB.StartingSettlerCoord ||
                    mapA.SampleCrossingCoord != mapB.SampleCrossingCoord ||
                    mapA.RiverPaths.Count != mapB.RiverPaths.Count ||
                    !mapA.ToTerrainArray().SequenceEqual(mapB.ToTerrainArray()) ||
                    !mapA.ToTerrainVariantArray().SequenceEqual(mapB.ToTerrainVariantArray()) ||
                    !mapA.ToRiverArray().SequenceEqual(mapB.ToRiverArray()) ||
                    !mapA.ToResourceDepositArray().SequenceEqual(mapB.ToResourceDepositArray()) ||
                    !mapA.Borders.Tiles.SequenceEqual(mapB.Borders.Tiles))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static long MeasureSettledMemoryBytes() =>
        GC.GetTotalMemory(forceFullCollection: true);

    private static double ToMb(long bytes) =>
        bytes / (1024.0 * 1024.0);
}
