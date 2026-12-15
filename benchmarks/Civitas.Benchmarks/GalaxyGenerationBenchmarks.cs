using BenchmarkDotNet.Attributes;
using Civitas.Core.Generation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Benchmarks;

/// <summary>
/// BenchmarkDotNet benchmarks for sequential vs. parallel planet generation and galaxy preload.
/// </summary>
[MemoryDiagnoser]
public class GalaxyGenerationBenchmarks
{
    private readonly HexMapDimensions _earthDims = new(160, 128, wrapsEastWest: true);
    private readonly HexMapDimensions _demoDims = StarSystemTurnSession.DefaultDemoPlanetDimensions;
    private readonly HexMapDimensions _sysDims = new(28, 28, wrapsEastWest: false);
    private readonly HexMapDimensions _galDims = new(32, 24, wrapsEastWest: false);

    [Benchmark]
    public PlanetMap PlanetMap160x128Sequential() =>
        PlanetMapGenerator.Generate(_earthDims, PlanetKind.EarthLike, WorldSeed.Default, useEarthTemplate: true);

    [Benchmark]
    public PlanetMap PlanetMap160x128Parallel() =>
        PlanetMapGenerator.GenerateParallel(_earthDims, PlanetKind.EarthLike, WorldSeed.Default, useEarthTemplate: true);

    [Benchmark]
    public PlanetMap PlanetMap48x32Parallel() =>
        PlanetMapGenerator.GenerateParallel(_demoDims, PlanetKind.AridMars, WorldSeed.Default);

    [Benchmark]
    public UniversePreloadReport FullGalaxyPreloadCompactSequential()
    {
        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            _earthDims,
            _sysDims,
            _galDims,
            rivalCount: 0,
            outerPlanetDimensions: _demoDims);
        return UniversePreloader.PreloadAll(campaign.Universe, useParallel: false);
    }

    [Benchmark]
    public UniversePreloadReport FullGalaxyPreloadCompactParallel()
    {
        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            _earthDims,
            _sysDims,
            _galDims,
            rivalCount: 0,
            outerPlanetDimensions: _demoDims);
        return UniversePreloader.PreloadAll(campaign.Universe, useParallel: true);
    }
}
