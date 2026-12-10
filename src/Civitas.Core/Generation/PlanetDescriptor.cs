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
    bool UseEarthTemplate = false)
{
    /// <summary>
    /// Lazily generates the full planetary hex map for this descriptor using <see cref="PlanetSeed"/>.
    /// </summary>
    public PlanetMap GenerateMap(HexMapDimensions dimensions, bool includeSampleBorder = true) =>
        PlanetMapGenerator.Generate(dimensions, Kind, PlanetSeed, includeSampleBorder, BodyKind, WorldGenerationVersion.CurrentV3, UseEarthTemplate);

    /// <summary>
    /// Lazily generates the full planetary hex map for this descriptor using <see cref="PlanetSeed"/>
    /// and explicit celestial <paramref name="bodyKind"/> classification.
    /// </summary>
    public PlanetMap GenerateMap(
        HexMapDimensions dimensions,
        bool includeSampleBorder,
        PlanetBodyKind? bodyKind,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV3,
        bool? useEarthTemplate = null) =>
        PlanetMapGenerator.Generate(
            dimensions,
            Kind,
            PlanetSeed,
            includeSampleBorder,
            bodyKind,
            generationVersion,
            useEarthTemplate ?? UseEarthTemplate);
}
