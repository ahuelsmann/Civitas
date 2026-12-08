using System.Collections.ObjectModel;
using Civitas.Core.Economy;

namespace Civitas.Core.Sites;

/// <summary>
/// Deterministic catalog of <see cref="SpecializedSiteSpec"/> definitions and upgrade costs
/// across all <see cref="SpecializedSiteKind"/> variants.
/// </summary>
public static class SpecializedSiteCatalog
{
    private static readonly ReadOnlyDictionary<SpecializedSiteKind, SpecializedSiteSpec> Specs = BuildSpecs();

    /// <summary>
    /// Gets the read-only catalog mapping every <see cref="SpecializedSiteKind"/> to its specification.
    /// </summary>
    public static IReadOnlyDictionary<SpecializedSiteKind, SpecializedSiteSpec> All => Specs;

    /// <summary>
    /// Retrieves the deterministic <see cref="SpecializedSiteSpec"/> for <paramref name="kind"/>.
    /// </summary>
    public static SpecializedSiteSpec GetSpec(SpecializedSiteKind kind)
    {
        if (!Specs.TryGetValue(kind, out SpecializedSiteSpec? spec))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "SpecializedSiteKind must be a defined enum value.");
        }

        return spec;
    }

    /// <summary>
    /// Attempts to compute the incremental <see cref="ResourceYield"/> cost required to upgrade
    /// <paramref name="currentKind"/> to its <see cref="SpecializedSiteSpec.UpgradeTarget"/>.
    /// </summary>
    public static bool TryGetUpgradeCost(SpecializedSiteKind currentKind, out ResourceYield upgradeCost)
    {
        SpecializedSiteSpec currentSpec = GetSpec(currentKind);
        if (currentSpec.UpgradeTarget is not { } targetKind)
        {
            upgradeCost = ResourceYield.Zero;
            return false;
        }

        SpecializedSiteSpec targetSpec = GetSpec(targetKind);
        upgradeCost = new ResourceYield(
            food: Math.Max(0, targetSpec.BuildCost.Food - currentSpec.BuildCost.Food),
            materials: Math.Max(0, targetSpec.BuildCost.Materials - currentSpec.BuildCost.Materials),
            energy: Math.Max(0, targetSpec.BuildCost.Energy - currentSpec.BuildCost.Energy),
            credits: Math.Max(0, targetSpec.BuildCost.Credits - currentSpec.BuildCost.Credits),
            spaceMetals: Math.Max(0, targetSpec.BuildCost.SpaceMetals - currentSpec.BuildCost.SpaceMetals),
            fusionFuel: Math.Max(0, targetSpec.BuildCost.FusionFuel - currentSpec.BuildCost.FusionFuel),
            exotics: Math.Max(0, targetSpec.BuildCost.Exotics - currentSpec.BuildCost.Exotics));
        return true;
    }

    private static ReadOnlyDictionary<SpecializedSiteKind, SpecializedSiteSpec> BuildSpecs()
    {
        var entries = new SpecializedSiteSpec[]
        {
            new(
                kind: SpecializedSiteKind.Outpost,
                displayName: "Outpost",
                buildCost: new ResourceYield(food: 2, materials: 4, credits: 6),
                baseYieldPerTurn: new ResourceYield(food: 1, materials: 1, credits: 1),
                workedTileRadius: 1,
                visionRadius: 2,
                defenseBonus: 2,
                borderTariffBonus: 0,
                isConcealed: false,
                isRestrictedAccess: false,
                upgradeTarget: SpecializedSiteKind.SmallCity,
                garrisonUpkeepCredits: 0),
            new(
                kind: SpecializedSiteKind.SmallCity,
                displayName: "Small City",
                buildCost: new ResourceYield(food: 4, materials: 8, energy: 2, credits: 12),
                baseYieldPerTurn: new ResourceYield(food: 3, materials: 2, energy: 2, credits: 4),
                workedTileRadius: 1,
                visionRadius: 3,
                defenseBonus: 4,
                borderTariffBonus: 0,
                isConcealed: false,
                isRestrictedAccess: false,
                upgradeTarget: SpecializedSiteKind.LargeCity,
                garrisonUpkeepCredits: 0),
            new(
                kind: SpecializedSiteKind.LargeCity,
                displayName: "Large City",
                buildCost: new ResourceYield(food: 6, materials: 14, energy: 6, credits: 22),
                baseYieldPerTurn: new ResourceYield(food: 5, materials: 4, energy: 4, credits: 8),
                workedTileRadius: 2,
                visionRadius: 4,
                defenseBonus: 8,
                borderTariffBonus: 0,
                isConcealed: false,
                isRestrictedAccess: false,
                upgradeTarget: null,
                garrisonUpkeepCredits: 0),
            new(
                kind: SpecializedSiteKind.BorderPost,
                displayName: "Border Post",
                buildCost: new ResourceYield(materials: 5, credits: 8),
                baseYieldPerTurn: new ResourceYield(credits: 1),
                workedTileRadius: 0,
                visionRadius: 3,
                defenseBonus: 6,
                borderTariffBonus: 3,
                isConcealed: false,
                isRestrictedAccess: false,
                upgradeTarget: null,
                garrisonUpkeepCredits: 0),
            new(
                kind: SpecializedSiteKind.IndustrialDistrict,
                displayName: "Industrial District",
                buildCost: new ResourceYield(materials: 6, energy: 2, credits: 10),
                baseYieldPerTurn: new ResourceYield(materials: 5, energy: 3),
                workedTileRadius: 1,
                visionRadius: 2,
                defenseBonus: 2,
                borderTariffBonus: 0,
                isConcealed: false,
                isRestrictedAccess: false,
                upgradeTarget: null,
                garrisonUpkeepCredits: 0),
            new(
                kind: SpecializedSiteKind.SecretResearchFacility,
                displayName: "Secret Research Facility (Area 51)",
                buildCost: new ResourceYield(materials: 8, energy: 4, credits: 18),
                baseYieldPerTurn: new ResourceYield(energy: 2, credits: 4, exotics: 1),
                workedTileRadius: 0,
                visionRadius: 2,
                defenseBonus: 5,
                borderTariffBonus: 0,
                isConcealed: true,
                isRestrictedAccess: true,
                upgradeTarget: null,
                garrisonUpkeepCredits: 0),
            new(
                kind: SpecializedSiteKind.IntelligenceHeadquarters,
                displayName: "Intelligence Headquarters",
                buildCost: new ResourceYield(materials: 6, energy: 3, credits: 16),
                baseYieldPerTurn: new ResourceYield(energy: 1, credits: 3),
                workedTileRadius: 0,
                visionRadius: 5,
                defenseBonus: 4,
                borderTariffBonus: 0,
                isConcealed: false,
                isRestrictedAccess: true,
                upgradeTarget: null,
                garrisonUpkeepCredits: 0),
            new(
                kind: SpecializedSiteKind.MilitaryZone,
                displayName: "Military Zone",
                buildCost: new ResourceYield(materials: 7, energy: 2, credits: 12),
                baseYieldPerTurn: new ResourceYield(materials: 1),
                workedTileRadius: 0,
                visionRadius: 3,
                defenseBonus: 10,
                borderTariffBonus: 0,
                isConcealed: false,
                isRestrictedAccess: true,
                upgradeTarget: null,
                garrisonUpkeepCredits: 2),
        };

        var map = new Dictionary<SpecializedSiteKind, SpecializedSiteSpec>(entries.Length);
        foreach (SpecializedSiteSpec entry in entries)
        {
            map.Add(entry.Kind, entry);
        }

        return new ReadOnlyDictionary<SpecializedSiteKind, SpecializedSiteSpec>(map);
    }
}
