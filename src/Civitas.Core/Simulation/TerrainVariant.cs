using System.Globalization;

namespace Civitas.Core.Simulation;

/// <summary>
/// Open-ended, extensible per-tile visual variant identifier (<see cref="Index"/> <c>&gt;= 0</c>)
/// supporting arbitrary variant counts across Earth, Mars, Moon, and exoplanet biome catalogs.
/// </summary>
public readonly record struct TerrainVariant
{
    /// <summary>
    /// Initializes a validated <see cref="TerrainVariant"/> with non-negative <paramref name="index"/>.
    /// </summary>
    public TerrainVariant(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        Index = index;
    }

    /// <summary>Gets the zero-based variant index within the active planet/terrain catalog.</summary>
    public int Index { get; }

    /// <summary>Standard baseline variant (<c>Index = 0</c>).</summary>
    public static TerrainVariant Standard => new(0);

    /// <summary>First alternate variant (<c>Index = 1</c>).</summary>
    public static TerrainVariant AlternateA => new(1);

    /// <summary>Second alternate variant (<c>Index = 2</c>).</summary>
    public static TerrainVariant AlternateB => new(2);

    /// <summary>Third alternate variant (<c>Index = 3</c>).</summary>
    public static TerrainVariant AlternateC => new(3);

    /// <summary>
    /// Default 4-variant set seeded per terrain kind on Earth-like worlds.
    /// </summary>
    public static IReadOnlyList<TerrainVariant> DefaultEarthVariants { get; } =
    [
        Standard,
        AlternateA,
        AlternateB,
        AlternateC,
    ];

    /// <inheritdoc />
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"Variant#{Index}");
}

/// <summary>
/// Extension helpers for resolving biome-specific <see cref="TerrainVariant"/> labels.
/// </summary>
public static class TerrainVariantExtensions
{
    /// <summary>
    /// Returns a rich, biome-authentic descriptive display name for <paramref name="terrain"/>
    /// combined with <paramref name="variant"/> on a terrestrial world.
    /// </summary>
    public static string GetVariantDisplayName(this TerrainKind terrain, TerrainVariant variant) =>
        TerrainVariantCatalog.GetVariantDisplayName(terrain, variant);
}
