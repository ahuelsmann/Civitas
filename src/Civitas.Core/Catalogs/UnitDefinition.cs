using Civitas.Core.Economy;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Immutable data-driven definition for a standard or civilization-specific unit archetype.
/// </summary>
public sealed record UnitDefinition
{
    /// <summary>
    /// Initializes a new <see cref="UnitDefinition"/>.
    /// </summary>
    public UnitDefinition(
        string id,
        UnitKind? unitType,
        string? civilizationId,
        string? variantId,
        string displayNameKey,
        int maxHealth,
        int movementPoints,
        int sightRange,
        int attackStrength,
        int defenseStrength,
        UnitDomain domain,
        MapScale layer,
        IReadOnlyList<string>? tags = null,
        SpaceUnitKind? spaceUnitType = null,
        int actionPoints = 1,
        ResourceYield recruitmentCost = default,
        string? archetypeId = null,
        string? modelKey = null,
        string? emblemKey = null)
    {
        Id = id;
        UnitType = unitType;
        SpaceUnitType = spaceUnitType;
        CivilizationId = civilizationId;
        VariantId = variantId;
        DisplayNameKey = displayNameKey;
        MaxHealth = maxHealth;
        MovementPoints = movementPoints;
        ActionPoints = actionPoints;
        SightRange = sightRange;
        AttackStrength = attackStrength;
        DefenseStrength = defenseStrength;
        Domain = domain;
        Layer = layer;
        RecruitmentCost = recruitmentCost;
        ArchetypeId = archetypeId;
        ModelKey = modelKey;
        EmblemKey = emblemKey;
        Tags = CatalogCollectionHelper.CopyReadOnly(tags);
    }

    /// <summary>Gets the stable unique unit definition identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the optional shared horizontal gameplay archetype identifier (e.g., <c>main_battle_tank</c>, <c>drone_carrier</c>).</summary>
    public string? ArchetypeId { get; }

    /// <summary>Gets the optional 3D mesh/model asset key for presentation lookup.</summary>
    public string? ModelKey { get; }

    /// <summary>Gets the optional 2D emblem/badge key for tactical presentation lookup.</summary>
    public string? EmblemKey { get; }

    /// <summary>Gets the optional planetary <see cref="UnitKind"/> archetype this unit implements or replaces.</summary>
    public UnitKind? UnitType { get; }

    /// <summary>Gets the optional orbital/deep-space <see cref="SpaceUnitKind"/> archetype.</summary>
    public SpaceUnitKind? SpaceUnitType { get; }

    /// <summary>Gets the optional owning civilization identifier for horizontal civ-specific variants.</summary>
    public string? CivilizationId { get; }

    /// <summary>Gets the optional variant identifier within the civilization roster.</summary>
    public string? VariantId { get; }

    /// <summary>Gets the localization key for the unit display name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>Gets the maximum hit points for this unit.</summary>
    public int MaxHealth { get; }

    /// <summary>Gets the per-turn movement point allowance.</summary>
    public int MovementPoints { get; }

    /// <summary>Gets the per-turn action point allowance.</summary>
    public int ActionPoints { get; }

    /// <summary>Gets the Fog-of-War vision or sensor radius.</summary>
    public int SightRange { get; }

    /// <summary>Gets the offensive combat strength.</summary>
    public int AttackStrength { get; }

    /// <summary>Gets the defensive combat strength.</summary>
    public int DefenseStrength { get; }

    /// <summary>Gets the operational movement domain.</summary>
    public UnitDomain Domain { get; }

    /// <summary>Gets the primary <see cref="MapScale"/> theater layer.</summary>
    public MapScale Layer { get; }

    /// <summary>Gets the resource recruitment or launch cost.</summary>
    public ResourceYield RecruitmentCost { get; }

    /// <summary>Gets descriptive classification tags for this unit.</summary>
    public IReadOnlyList<string> Tags { get; }
}
