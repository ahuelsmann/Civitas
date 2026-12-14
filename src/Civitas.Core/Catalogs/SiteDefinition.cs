using Civitas.Core.Economy;
using Civitas.Core.Sites;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Immutable data-driven definition for a specialized planetary site or settlement tier.
/// </summary>
public sealed record SiteDefinition
{
    /// <summary>
    /// Initializes a new <see cref="SiteDefinition"/>.
    /// </summary>
    public SiteDefinition(
        string id,
        SpecializedSiteKind siteKind,
        string displayNameKey,
        int buildCostMaterials,
        int maintenanceCredits,
        ResourceYield yieldBonus,
        string? unlockTechId = null,
        IReadOnlyList<string>? tags = null,
        ResourceYield buildCost = default,
        int workedTileRadius = 0,
        int visionRadius = 2,
        int defenseBonus = 0,
        int borderTariffBonus = 0,
        bool isConcealed = false,
        bool isRestrictedAccess = false)
    {
        Id = id;
        SiteKind = siteKind;
        DisplayNameKey = displayNameKey;
        BuildCostMaterials = buildCostMaterials;
        MaintenanceCredits = maintenanceCredits;
        YieldBonus = yieldBonus;
        BuildCost = buildCost == default && buildCostMaterials > 0
            ? new ResourceYield(materials: buildCostMaterials)
            : buildCost;
        WorkedTileRadius = workedTileRadius;
        VisionRadius = visionRadius;
        DefenseBonus = defenseBonus;
        BorderTariffBonus = borderTariffBonus;
        IsConcealed = isConcealed;
        IsRestrictedAccess = isRestrictedAccess;
        UnlockTechId = unlockTechId;
        Tags = CatalogCollectionHelper.CopyReadOnly(tags);
    }

    /// <summary>Gets the stable unique site definition identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the mapped core <see cref="SpecializedSiteKind"/> classification.</summary>
    public SpecializedSiteKind SiteKind { get; }

    /// <summary>Gets the localization key for the site display name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>Gets the primary Materials construction cost.</summary>
    public int BuildCostMaterials { get; }

    /// <summary>Gets the per-turn Credits garrison maintenance cost.</summary>
    public int MaintenanceCredits { get; }

    /// <summary>Gets the base per-turn <see cref="ResourceYield"/> bonus produced by this site.</summary>
    public ResourceYield YieldBonus { get; }

    /// <summary>Gets the full multi-resource construction cost.</summary>
    public ResourceYield BuildCost { get; }

    /// <summary>Gets the radius of surrounding planetary hexes worked by this site.</summary>
    public int WorkedTileRadius { get; }

    /// <summary>Gets the Fog-of-War vision radius maintained around this site.</summary>
    public int VisionRadius { get; }

    /// <summary>Gets the defensive fortification bonus provided by this site.</summary>
    public int DefenseBonus { get; }

    /// <summary>Gets the per-turn customs/tariff Credits bonus contributed by this site.</summary>
    public int BorderTariffBonus { get; }

    /// <summary>Gets whether this site is concealed from foreign observation until detected.</summary>
    public bool IsConcealed { get; }

    /// <summary>Gets whether this site enforces restricted-access security protocols.</summary>
    public bool IsRestrictedAccess { get; }

    /// <summary>Gets the optional prerequisite <see cref="TechDefinition.Id"/> required to construct this site.</summary>
    public string? UnlockTechId { get; }

    /// <summary>Gets descriptive classification tags for this site.</summary>
    public IReadOnlyList<string> Tags { get; }
}
