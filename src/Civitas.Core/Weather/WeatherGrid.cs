using System.Collections.ObjectModel;
using Civitas.Core.World;

namespace Civitas.Core.Weather;

/// <summary>
/// Dense per-tile planetary weather grid over <see cref="HexMapDimensions"/> supporting
/// East-West cylindrical coordinate resolution and active weather queries.
/// </summary>
public sealed class WeatherGrid
{
    private readonly WeatherCell[] _cells;

    /// <summary>
    /// Initializes a clear <see cref="WeatherGrid"/> matching <paramref name="dimensions"/>.
    /// </summary>
    public WeatherGrid(HexMapDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        Dimensions = dimensions;
        _cells = new WeatherCell[dimensions.TotalTiles];
        ClearAll();
    }

    /// <summary>Gets the map dimensions governing bounds and cylindrical wrapping.</summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>Gets a read-only span over all weather cells in row-major odd-r offset order.</summary>
    public ReadOnlySpan<WeatherCell> Cells => _cells;

    /// <summary>
    /// Gets the <see cref="WeatherKind"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public WeatherKind GetWeatherAt(int col, int row) =>
        _cells[Dimensions.ResolveOffsetIndex(col, row)].Kind;

    /// <summary>
    /// Gets the <see cref="WeatherKind"/> at axial coordinate <paramref name="coord"/>,
    /// applying East-West wrapping when enabled.
    /// </summary>
    public WeatherKind GetWeatherAt(HexCoord coord) =>
        _cells[Dimensions.ResolveAxialIndex(coord, out _)].Kind;

    /// <summary>
    /// Attempts to read the <see cref="WeatherKind"/> at <paramref name="coord"/>,
    /// returning <see langword="false"/> if out of bounds.
    /// </summary>
    public bool TryGetWeatherAt(HexCoord coord, out WeatherKind weather)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            weather = WeatherKind.Clear;
            return false;
        }

        weather = _cells[index].Kind;
        return true;
    }

    /// <summary>
    /// Gets the full <see cref="WeatherCell"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public WeatherCell GetCell(int col, int row) =>
        _cells[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the full <see cref="WeatherCell"/> at axial coordinate <paramref name="coord"/>.
    /// </summary>
    public WeatherCell GetCell(HexCoord coord) =>
        _cells[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Attempts to read the <see cref="WeatherCell"/> at <paramref name="coord"/>.
    /// </summary>
    public bool TryGetCell(HexCoord coord, out WeatherCell cell)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            cell = default;
            return false;
        }

        cell = _cells[index];
        return true;
    }

    /// <summary>
    /// Sets the weather state at <paramref name="coord"/>. Setting <see cref="WeatherKind.Clear"/>
    /// or <c>remainingTurns == 0</c> clears the cell cleanly.
    /// </summary>
    public void SetWeather(HexCoord coord, WeatherKind kind, int remainingTurns)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "WeatherKind must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(remainingTurns);

        int index = Dimensions.ResolveAxialIndex(coord, out HexCoord canonical);
        _cells[index] = kind == WeatherKind.Clear || remainingTurns == 0
            ? WeatherCell.Clear(canonical)
            : new WeatherCell(canonical, kind, remainingTurns);
    }

    /// <summary>
    /// Resets every cell in the grid to <see cref="WeatherKind.Clear"/>.
    /// </summary>
    public void ClearAll()
    {
        for (int row = 0; row < Dimensions.Height; row++)
        {
            int rowOffset = row * Dimensions.Width;
            for (int col = 0; col < Dimensions.Width; col++)
            {
                _cells[rowOffset + col] = WeatherCell.Clear(HexCoord.FromOffset(col, row));
            }
        }
    }

    /// <summary>
    /// Returns all currently active (non-clear) weather cells in deterministic row-major order.
    /// </summary>
    public IReadOnlyList<WeatherCell> GetActiveCells()
    {
        var active = new List<WeatherCell>();
        for (int i = 0; i < _cells.Length; i++)
        {
            if (_cells[i].IsActive)
            {
                active.Add(_cells[i]);
            }
        }

        return new ReadOnlyCollection<WeatherCell>(active);
    }

    /// <summary>
    /// Counts how many cells currently match <paramref name="kind"/>.
    /// </summary>
    public int CountActive(WeatherKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "WeatherKind must be a defined enum value.");
        }

        int count = 0;
        for (int i = 0; i < _cells.Length; i++)
        {
            if (_cells[i].Kind == kind)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Counts all active non-clear weather cells across the grid.
    /// </summary>
    public int CountTotalActive()
    {
        int count = 0;
        for (int i = 0; i < _cells.Length; i++)
        {
            if (_cells[i].IsActive)
            {
                count++;
            }
        }

        return count;
    }
}
