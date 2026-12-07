using BenchmarkDotNet.Attributes;
using Civitas.Core.World;

namespace Civitas.Benchmarks;

/// <summary>
/// Microbenchmarks for core Pointy-Top hex topology, cylindrical wrapping, and border connection masks in <see cref="Civitas.Core"/>.
/// </summary>
[MemoryDiagnoser]
public class HexWorldBenchmarks
{
    private HexMapDimensions _dimensions = HexMapDimensions.Standard;
    private BorderGrid _borderGrid = null!;
    private HexCoord _origin;
    private HexCoord _target;
    private HexCoord _seamOrigin;

    [GlobalSetup]
    public void Setup()
    {
        _dimensions = HexMapDimensions.Standard;
        _borderGrid = new BorderGrid(_dimensions);
        _origin = HexCoord.FromOffset(64, 48);
        _target = HexCoord.FromOffset(99, 73);
        _seamOrigin = HexCoord.FromOffset(_dimensions.Width - 1, 48);

        for (int row = 20; row < 76; row++)
        {
            _borderGrid.SetTile(64, row, TileBorderState.ForStructure(BorderTileKind.Wall));
            _borderGrid.SetTile(_dimensions.Width - 1, row, TileBorderState.ForStructure(BorderTileKind.Fence));
            _borderGrid.SetTile(0, row, TileBorderState.ForStructure(BorderTileKind.Fence));
        }

        _borderGrid.SetTile(64, 48, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));
        _borderGrid.SetTile(65, 48, TileBorderState.ForStructure(BorderTileKind.FortifiedLine));
    }

    [Benchmark]
    public int HexCoordNeighborsSum()
    {
        int sum = 0;
        foreach (HexDirection direction in HexDirectionExtensions.All)
        {
            HexCoord neighbor = _origin.Neighbor(direction);
            sum += neighbor.Q + neighbor.R;
        }

        return sum;
    }

    [Benchmark]
    public int HexCoordDistance() => _origin.DistanceTo(_target);

    [Benchmark]
    public (int Column, int Row) HexCoordOffsetRoundTrip()
    {
        (int col, int row) = _origin.ToOffset();
        HexCoord restored = HexCoord.FromOffset(col, row);
        return restored.ToOffset();
    }

    [Benchmark]
    public int CylindricalWrapNeighborResolution()
    {
        int resolvedCount = 0;
        foreach (HexDirection direction in HexDirectionExtensions.All)
        {
            if (_dimensions.TryResolveNeighbor(_seamOrigin, direction, out _))
            {
                resolvedCount++;
            }
        }

        return resolvedCount;
    }

    [Benchmark]
    public HexEdgeMask BorderGridConnectionMask() => _borderGrid.GetConnectionMask(_origin);

    [Benchmark]
    public HexEdgeMask BorderGridSeamConnectionMask() => _borderGrid.GetConnectionMask(_seamOrigin);
}
