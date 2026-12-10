namespace Civitas.Core.Weather;

/// <summary>
/// Dynamic planetary tile weather states affecting visual presentation and worked tile yields.
/// </summary>
public enum WeatherKind
{
    /// <summary>Clear skies with standard tile yields.</summary>
    Clear = 0,

    /// <summary>Gentle rain cloud irrigating worked land tiles (+1 Food).</summary>
    RainCloud = 1,

    /// <summary>Electrical storm disrupting extraction (-1 Materials, -1 Credits) while powering Space-Era collectors (+1 Energy).</summary>
    StormCloud = 2,

    /// <summary>Rotating funnel cloud causing severe surface disruption (-2 Food, -2 Materials).</summary>
    Tornado = 3,

    /// <summary>Polar snowstorm sweeping high-latitude frostlands (-1 Food, -1 Materials).</summary>
    Blizzard = 4,
}

/// <summary>
/// Display and yield-summary helpers for <see cref="WeatherKind"/>.
/// </summary>
public static class WeatherKindExtensions
{
    /// <summary>
    /// Gets all active (non-clear) <see cref="WeatherKind"/> values.
    /// </summary>
    public static IReadOnlyList<WeatherKind> ActiveKinds { get; } =
    [
        WeatherKind.RainCloud,
        WeatherKind.StormCloud,
        WeatherKind.Tornado,
        WeatherKind.Blizzard,
    ];

    /// <summary>
    /// Returns the human-readable display name for <paramref name="weather"/>.
    /// </summary>
    public static string GetDisplayName(this WeatherKind weather) =>
        weather switch
        {
            WeatherKind.Clear => "Clear Skies",
            WeatherKind.RainCloud => "Rain Cloud",
            WeatherKind.StormCloud => "Storm Cloud",
            WeatherKind.Tornado => "Tornado",
            WeatherKind.Blizzard => "Polar Blizzard",
            _ => throw new ArgumentOutOfRangeException(nameof(weather), weather, "WeatherKind must be a defined enum value."),
        };

    /// <summary>
    /// Returns a concise yield-modifier summary for <paramref name="weather"/>.
    /// </summary>
    public static string GetEffectSummary(this WeatherKind weather, bool hasSpaceEraEnergyBonus = false) =>
        weather switch
        {
            WeatherKind.Clear => "Normal Yield",
            WeatherKind.RainCloud => "+1 Food",
            WeatherKind.StormCloud => hasSpaceEraEnergyBonus
                ? "-1 Mat, -1 Cr, +1 Eng"
                : "-1 Mat, -1 Cr",
            WeatherKind.Tornado => "-2 Food, -2 Mat",
            WeatherKind.Blizzard => "-1 Food, -1 Mat",
            _ => throw new ArgumentOutOfRangeException(nameof(weather), weather, "WeatherKind must be a defined enum value."),
        };
}
