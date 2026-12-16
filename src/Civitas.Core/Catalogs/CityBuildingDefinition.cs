using Civitas.Core.City;
using Civitas.Core.Economy;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Immutable data-driven definition for a constructible <see cref="CityMap"/> building or landmark.
/// </summary>
public sealed record CityBuildingDefinition
{
    /// <summary>
    /// Initializes a new <see cref="CityBuildingDefinition"/>.
    /// </summary>
    public CityBuildingDefinition(
        string id,
        CityLandmarkKind landmarkKind,
        string displayNameKey,
        ResourceYield buildCost,
        int buildTurns,
        ResourceYield yieldBonus,
        int populationBonus = 0,
        int defenseBonus = 0,
        string? unlockTechId = null,
        IReadOnlyList<string>? tags = null)
    {
        Id = id;
        LandmarkKind = landmarkKind;
        DisplayNameKey = displayNameKey;
        BuildCost = buildCost;
        BuildTurns = buildTurns;
        YieldBonus = yieldBonus;
        PopulationBonus = populationBonus;
        DefenseBonus = defenseBonus;
        UnlockTechId = unlockTechId;
        Tags = CatalogCollectionHelper.CopyReadOnly(tags);
    }

    /// <summary>Gets the stable unique city building definition identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the mapped core <see cref="CityLandmarkKind"/> classification.</summary>
    public CityLandmarkKind LandmarkKind { get; }

    /// <summary>Gets the localization key for the building display name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>Gets the multi-resource construction cost.</summary>
    public ResourceYield BuildCost { get; }

    /// <summary>Gets the build duration in turns (<c>&gt;= 1</c>).</summary>
    public int BuildTurns { get; }

    /// <summary>Gets the flat per-turn <see cref="ResourceYield"/> bonus produced once constructed.</summary>
    public ResourceYield YieldBonus { get; }

    /// <summary>Gets the flat urban population bonus contributed once constructed.</summary>
    public int PopulationBonus { get; }

    /// <summary>Gets the city defensive fortification bonus contributed once constructed.</summary>
    public int DefenseBonus { get; }

    /// <summary>Gets the optional prerequisite <see cref="TechDefinition.Id"/> required to construct this building.</summary>
    public string? UnlockTechId { get; }

    /// <summary>Gets descriptive classification tags for this building.</summary>
    public IReadOnlyList<string> Tags { get; }
}
