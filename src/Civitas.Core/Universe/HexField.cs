using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// Immutable strongly-typed domain object representing a single hex tile on a planetary map.
/// </summary>
public sealed class HexField
{
    /// <summary>
    /// Initializes a validated <see cref="HexField"/> instance.
    /// </summary>
    public HexField(
        HexCoord coord,
        TerrainKind terrain,
        TerrainVariant variant,
        TileResourceDeposit? deposit = null,
        TileImprovementKind improvement = TileImprovementKind.None,
        WeatherKind weather = WeatherKind.Clear,
        bool hasRoad = false,
        bool hasRiver = false)
    {
        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(improvement))
        {
            throw new ArgumentOutOfRangeException(nameof(improvement), improvement, "TileImprovementKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(weather))
        {
            throw new ArgumentOutOfRangeException(nameof(weather), weather, "WeatherKind must be a defined enum value.");
        }

        if (deposit is { YieldPerTurn: < 1 })
        {
            throw new ArgumentOutOfRangeException(nameof(deposit), deposit, "TileResourceDeposit must have a positive YieldPerTurn.");
        }

        Coord = coord;
        Terrain = terrain;
        Variant = variant;
        Deposit = deposit;
        Improvement = improvement;
        Weather = weather;
        HasRoad = hasRoad;
        HasRiver = hasRiver;
    }

    /// <summary>Gets the canonical axial hex coordinate of this field.</summary>
    public HexCoord Coord { get; }

    /// <summary>Gets the fundamental biome terrain classification.</summary>
    public TerrainKind Terrain { get; }

    /// <summary>Gets the deterministic per-tile visual <see cref="TerrainVariant"/>.</summary>
    public TerrainVariant Variant { get; }

    /// <summary>Gets the natural resource deposit on this tile, if any.</summary>
    public TileResourceDeposit? Deposit { get; }

    /// <summary>Gets the constructed tile improvement on this tile, if any.</summary>
    public TileImprovementKind Improvement { get; }

    /// <summary>Gets the active weather state on this tile.</summary>
    public WeatherKind Weather { get; }

    /// <summary>Gets whether a constructed road passes through this tile.</summary>
    public bool HasRoad { get; }

    /// <summary>Gets whether a fresh-water river flows across this tile.</summary>
    public bool HasRiver { get; }

    /// <summary>Gets whether standard planetary land units can enter this tile.</summary>
    public bool IsPassable => Terrain.IsPassableByLandUnit();

    /// <summary>Gets whether standard planetary land units can enter this tile under <paramref name="contentCatalog"/>.</summary>
    public bool IsPassableForCatalog(Catalogs.IGameContentCatalog? contentCatalog) =>
        Catalogs.GameContentCatalog.IsTerrainPassable(contentCatalog, Terrain);

    /// <summary>Gets whether this tile is a marine/coastal water biome.</summary>
    public bool IsWater => Terrain.IsWaterTerrain();

    /// <summary>Gets the descriptive biome-and-variant display label for this tile.</summary>
    public string VariantDisplayName => Terrain.GetVariantDisplayName(Variant);

    /// <summary>Gets the descriptive biome-and-variant label tailored to <paramref name="bodyKind"/>.</summary>
    public string ResolveVariantDisplayName(PlanetBodyKind bodyKind) =>
        TerrainVariantCatalog.GetVariantDisplayName(Terrain, Variant, bodyKind);
}
