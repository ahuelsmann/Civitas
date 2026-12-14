namespace Civitas.Application.Catalogs;

/// <summary>
/// Controls how <see cref="JsonGameContentCatalogLoader"/> combines JSON catalog files with built-in defaults.
/// </summary>
public enum CatalogLoadMode
{
    /// <summary>
    /// Loads optional JSON files from the catalog directory and merges/overrides entries onto
    /// <see cref="Civitas.Core.Catalogs.GameContentCatalog.CreateDefault"/>.
    /// </summary>
    MergeWithDefaults = 0,

    /// <summary>
    /// Requires all five catalog JSON files (<c>biomes.json</c>, <c>units.json</c>, <c>sites.json</c>,
    /// <c>techs.json</c>, <c>planets.json</c>) and builds the catalog strictly without built-in defaults.
    /// </summary>
    Complete = 1,
}
