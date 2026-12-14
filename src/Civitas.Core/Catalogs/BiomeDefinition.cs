using Civitas.Core.Economy;
using Civitas.Core.Simulation;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Immutable data-driven definition for a planetary terrain biome.
/// </summary>
public sealed record BiomeDefinition
{
    /// <summary>
    /// Initializes a new <see cref="BiomeDefinition"/>.
    /// </summary>
    public BiomeDefinition(
        string id,
        TerrainKind terrainType,
        string displayNameKey,
        int movementCost,
        int baseFood,
        int baseMaterials,
        int baseEnergy,
        int baseCredits,
        bool passable,
        IReadOnlyList<string>? tags = null)
    {
        Id = id;
        TerrainType = terrainType;
        DisplayNameKey = displayNameKey;
        MovementCost = movementCost;
        BaseFood = baseFood;
        BaseMaterials = baseMaterials;
        BaseEnergy = baseEnergy;
        BaseCredits = baseCredits;
        Passable = passable;
        Tags = CatalogCollectionHelper.CopyReadOnly(tags);
    }

    /// <summary>Gets the stable unique biome identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the mapped core <see cref="TerrainKind"/> classification.</summary>
    public TerrainKind TerrainType { get; }

    /// <summary>Gets the localization key for the biome display name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>Gets the movement point cost required to enter this biome (<c>0</c> if impassable).</summary>
    public int MovementCost { get; }

    /// <summary>Gets the base Food yield per turn when worked.</summary>
    public int BaseFood { get; }

    /// <summary>Gets the base Materials yield per turn when worked.</summary>
    public int BaseMaterials { get; }

    /// <summary>Gets the base Energy yield per turn when worked.</summary>
    public int BaseEnergy { get; }

    /// <summary>Gets the base Credits yield per turn when worked.</summary>
    public int BaseCredits { get; }

    /// <summary>Gets whether standard land units can traverse this biome.</summary>
    public bool Passable { get; }

    /// <summary>Gets descriptive classification tags for this biome.</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>Gets the combined planetary base <see cref="ResourceYield"/> for this biome.</summary>
    public ResourceYield BaseYield => new(food: BaseFood, materials: BaseMaterials, energy: BaseEnergy, credits: BaseCredits);
}
