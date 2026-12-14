using Civitas.Core.Catalogs;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Lightweight descriptor for a planet inside a star system enabling lazy deterministic
/// <see cref="PlanetMap"/> generation on demand from <see cref="PlanetSeed"/>.
/// </summary>
[CLSCompliant(false)]
public sealed record PlanetDescriptor(
    int Id,
    string Name,
    PlanetKind Kind,
    HexCoord SystemCoord,
    WorldSeed PlanetSeed,
    PlanetBodyKind? BodyKind = null,
    bool UseEarthTemplate = false,
    string? ArchetypeId = null)
{
    /// <summary>
    /// Lazily generates the full planetary hex map for this descriptor using <see cref="PlanetSeed"/>.
    /// </summary>
    public PlanetMap GenerateMap(HexMapDimensions dimensions, bool includeSampleBorder = true)
    {
        EnsureCatalogForCustomArchetype(contentCatalog: null);
        return PlanetMapGenerator.Generate(dimensions, Kind, PlanetSeed, includeSampleBorder, BodyKind, UseEarthTemplate, planetArchetypeId: ArchetypeId);
    }

    /// <summary>
    /// Lazily generates the full planetary hex map for this descriptor using <see cref="PlanetSeed"/>
    /// and explicit celestial <paramref name="bodyKind"/> classification.
    /// </summary>
    public PlanetMap GenerateMap(
        HexMapDimensions dimensions,
        bool includeSampleBorder,
        PlanetBodyKind? bodyKind,
        bool? useEarthTemplate = null,
        IGameContentCatalog? contentCatalog = null)
    {
        EnsureCatalogForCustomArchetype(contentCatalog);
        return PlanetMapGenerator.Generate(
            dimensions,
            Kind,
            PlanetSeed,
            includeSampleBorder,
            bodyKind,
            useEarthTemplate ?? UseEarthTemplate,
            contentCatalog,
            ArchetypeId);
    }

    private void EnsureCatalogForCustomArchetype(IGameContentCatalog? contentCatalog)
    {
        if (contentCatalog is null &&
            !string.IsNullOrWhiteSpace(ArchetypeId) &&
            !GameContentCatalog.Default.TryGetPlanetArchetype(ArchetypeId, out _))
        {
            throw new InvalidOperationException(
                $"Cannot generate planet '{Name}' for custom catalog archetype '{ArchetypeId}' without providing its IGameContentCatalog.");
        }
    }
}
