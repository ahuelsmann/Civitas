using Civitas.Core.World;

namespace Civitas.Core.Weather;

/// <summary>
/// Immutable weather cell state at a canonical planetary hex coordinate.
/// </summary>
public readonly record struct WeatherCell
{
    /// <summary>
    /// Initializes a validated <see cref="WeatherCell"/>.
    /// </summary>
    public WeatherCell(HexCoord coord, WeatherKind kind, int remainingTurns)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "WeatherKind must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(remainingTurns);

        if (kind == WeatherKind.Clear && remainingTurns != 0)
        {
            throw new ArgumentException("Clear weather cells must have 0 RemainingTurns.", nameof(remainingTurns));
        }

        Coord = coord;
        Kind = kind;
        RemainingTurns = remainingTurns;
    }

    /// <summary>Gets the canonical hex coordinate of this weather cell.</summary>
    public HexCoord Coord { get; }

    /// <summary>Gets the active weather classification.</summary>
    public WeatherKind Kind { get; }

    /// <summary>Gets the remaining turn duration before dissipation (0 when clear).</summary>
    public int RemainingTurns { get; }

    /// <summary>Gets whether a non-clear weather phenomenon is active on this cell.</summary>
    public bool IsActive => Kind != WeatherKind.Clear && RemainingTurns > 0;

    /// <summary>
    /// Creates a clear <see cref="WeatherCell"/> at <paramref name="coord"/>.
    /// </summary>
    public static WeatherCell Clear(HexCoord coord) => new(coord, WeatherKind.Clear, 0);
}
