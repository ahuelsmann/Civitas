using Civitas.Core.Generation;
using Civitas.Core.Universe;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Immutable data-driven definition for a planetary world archetype.
/// </summary>
public sealed record PlanetArchetypeDefinition
{
    /// <summary>
    /// Initializes a new <see cref="PlanetArchetypeDefinition"/>.
    /// </summary>
    public PlanetArchetypeDefinition(
        string id,
        PlanetKind planetType,
        string displayNameKey,
        int defaultWidth,
        int defaultHeight,
        bool hasAtmosphere,
        bool hasOcean,
        IReadOnlyList<string>? allowedBiomeIds = null,
        IReadOnlyList<string>? tags = null,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        Id = id;
        PlanetType = planetType;
        BodyKind = bodyKind;
        DisplayNameKey = displayNameKey;
        DefaultWidth = defaultWidth;
        DefaultHeight = defaultHeight;
        HasAtmosphere = hasAtmosphere;
        HasOcean = hasOcean;
        AllowedBiomeIds = CatalogCollectionHelper.CopyReadOnly(allowedBiomeIds);
        Tags = CatalogCollectionHelper.CopyReadOnly(tags);
    }

    /// <summary>Gets the stable unique planet archetype identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the mapped procedural <see cref="PlanetKind"/> generator profile.</summary>
    public PlanetKind PlanetType { get; }

    /// <summary>Gets the celestial <see cref="PlanetBodyKind"/> classification.</summary>
    public PlanetBodyKind BodyKind { get; }

    /// <summary>Gets the localization key for the planet archetype display name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>Gets the default planetary hex grid width.</summary>
    public int DefaultWidth { get; }

    /// <summary>Gets the default planetary hex grid height.</summary>
    public int DefaultHeight { get; }

    /// <summary>Gets whether this planet archetype supports an atmosphere and weather.</summary>
    public bool HasAtmosphere { get; }

    /// <summary>Gets whether this planet archetype generates surface liquid oceans.</summary>
    public bool HasOcean { get; }

    /// <summary>Gets the cataloged <see cref="BiomeDefinition.Id"/> entries permitted on this world archetype.</summary>
    public IReadOnlyList<string> AllowedBiomeIds { get; }

    /// <summary>Gets descriptive classification tags for this planet archetype.</summary>
    public IReadOnlyList<string> Tags { get; }
}
