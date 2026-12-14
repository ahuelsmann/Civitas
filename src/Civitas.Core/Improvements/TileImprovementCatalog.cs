using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;

namespace Civitas.Core.Improvements;

/// <summary>
/// Deterministic catalog of <see cref="TileImprovementSpec"/> definitions across all buildable
/// <see cref="TileImprovementKind"/> archetypes.
/// </summary>
public static class TileImprovementCatalog
{
    private static readonly ReadOnlyDictionary<TileImprovementKind, TileImprovementSpec> Specs = BuildSpecs();

    private static readonly TileImprovementKind[] PriorityOrder =
    [
        TileImprovementKind.FishingBoats,
        TileImprovementKind.OilWell,
        TileImprovementKind.Plantation,
        TileImprovementKind.Mine,
        TileImprovementKind.Farm,
    ];

    /// <summary>
    /// Gets the read-only catalog mapping every buildable <see cref="TileImprovementKind"/> to its specification.
    /// </summary>
    public static IReadOnlyDictionary<TileImprovementKind, TileImprovementSpec> All => Specs;

    /// <summary>
    /// Retrieves the deterministic <see cref="TileImprovementSpec"/> for <paramref name="kind"/>.
    /// </summary>
    public static TileImprovementSpec GetSpec(TileImprovementKind kind)
    {
        if (!Specs.TryGetValue(kind, out TileImprovementSpec? spec))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "TileImprovementKind must be a defined buildable enum value.");
        }

        return spec;
    }

    /// <summary>
    /// Attempts to retrieve the <see cref="TileImprovementSpec"/> for <paramref name="kind"/>.
    /// </summary>
    public static bool TryGetSpec(TileImprovementKind kind, [NotNullWhen(true)] out TileImprovementSpec? spec) =>
        Specs.TryGetValue(kind, out spec);

    /// <summary>
    /// Gets the strategic resource build cost for <paramref name="kind"/>.
    /// </summary>
    public static ResourceYield GetBuildCost(TileImprovementKind kind) =>
        GetSpec(kind).BuildCost;

    /// <summary>
    /// Returns whether <paramref name="kind"/> can be constructed on <paramref name="terrain"/> with optional <paramref name="deposit"/>.
    /// </summary>
    public static bool CanBuild(
        TileImprovementKind kind,
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        IGameContentCatalog? contentCatalog = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "TileImprovementKind must be a defined enum value.");
        }

        return TryGetSpec(kind, out TileImprovementSpec? spec) && spec.CanBuildOn(terrain, deposit, contentCatalog);
    }

    /// <summary>
    /// Calculates the per-turn <see cref="ResourceYield"/> bonus granted by <paramref name="kind"/> on
    /// <paramref name="terrain"/> with optional <paramref name="deposit"/>.
    /// </summary>
    public static ResourceYield GetYieldBonus(
        TileImprovementKind kind,
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        IGameContentCatalog? contentCatalog = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "TileImprovementKind must be a defined enum value.");
        }

        return TryGetSpec(kind, out TileImprovementSpec? spec)
            ? spec.CalculateYieldBonus(terrain, deposit, contentCatalog)
            : ResourceYield.Zero;
    }

    /// <summary>
    /// Deterministically resolves the highest-priority valid improvement for <paramref name="terrain"/> and
    /// <paramref name="deposit"/> (preferring deposit-matched extractors before generic terrain improvements),
    /// or <see cref="TileImprovementKind.None"/> if none apply.
    /// </summary>
    public static TileImprovementKind ResolveBestImprovement(
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        IGameContentCatalog? contentCatalog = null)
    {
        if (deposit is { } dep)
        {
            foreach (TileImprovementKind candidate in PriorityOrder)
            {
                TileImprovementSpec spec = Specs[candidate];
                if (ContainsDeposit(spec.AllowedDeposits, dep.Flavor) && spec.CanBuildOn(terrain, deposit, contentCatalog))
                {
                    return candidate;
                }
            }
        }

        foreach (TileImprovementKind candidate in PriorityOrder)
        {
            if (Specs[candidate].CanBuildOn(terrain, deposit, contentCatalog))
            {
                return candidate;
            }
        }

        return TileImprovementKind.None;
    }

    /// <summary>
    /// Returns all valid buildable improvements for <paramref name="terrain"/> and <paramref name="deposit"/>.
    /// </summary>
    public static IReadOnlyList<TileImprovementKind> GetAvailableImprovements(
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        IGameContentCatalog? contentCatalog = null)
    {
        var matches = new List<TileImprovementKind>(2);
        foreach (TileImprovementKind candidate in PriorityOrder)
        {
            if (Specs[candidate].CanBuildOn(terrain, deposit, contentCatalog))
            {
                matches.Add(candidate);
            }
        }

        return matches;
    }

    private static bool ContainsDeposit(IReadOnlyList<ResourceDepositFlavor> deposits, ResourceDepositFlavor flavor)
    {
        for (int i = 0; i < deposits.Count; i++)
        {
            if (deposits[i] == flavor)
            {
                return true;
            }
        }

        return false;
    }

    private static ReadOnlyDictionary<TileImprovementKind, TileImprovementSpec> BuildSpecs()
    {
        var entries = new TileImprovementSpec[]
        {
            new(
                kind: TileImprovementKind.Mine,
                displayName: "Mine",
                buildCost: new ResourceYield(materials: 3, credits: 4),
                defaultYieldBonus: new ResourceYield(materials: 1),
                allowedTerrains: [TerrainKind.Hills],
                allowedDeposits:
                [
                    ResourceDepositFlavor.Coal,
                    ResourceDepositFlavor.Iron,
                    ResourceDepositFlavor.Copper,
                    ResourceDepositFlavor.Gold,
                    ResourceDepositFlavor.Gems,
                    ResourceDepositFlavor.Uranium,
                    ResourceDepositFlavor.Stone,
                    ResourceDepositFlavor.Salt,
                    ResourceDepositFlavor.Quartz,
                    ResourceDepositFlavor.RareEarths,
                    ResourceDepositFlavor.IronOxide,
                    ResourceDepositFlavor.Helium3Craters,
                ],
                depositBonuses: new Dictionary<ResourceDepositFlavor, ResourceYield>
                {
                    [ResourceDepositFlavor.Coal] = new(energy: 2),
                    [ResourceDepositFlavor.Iron] = new(materials: 2),
                    [ResourceDepositFlavor.Copper] = new(materials: 2),
                    [ResourceDepositFlavor.Gold] = new(credits: 2),
                    [ResourceDepositFlavor.Gems] = new(credits: 2),
                    [ResourceDepositFlavor.Uranium] = new(energy: 2),
                    [ResourceDepositFlavor.Stone] = new(materials: 1),
                    [ResourceDepositFlavor.Salt] = new(credits: 2),
                    [ResourceDepositFlavor.Quartz] = new(energy: 2),
                    [ResourceDepositFlavor.RareEarths] = new(materials: 2, energy: 1),
                    [ResourceDepositFlavor.IronOxide] = new(materials: 2),
                    [ResourceDepositFlavor.Helium3Craters] = new(fusionFuel: 2),
                }),
            new(
                kind: TileImprovementKind.Farm,
                displayName: "Farm",
                buildCost: new ResourceYield(materials: 2, credits: 3),
                defaultYieldBonus: new ResourceYield(food: 2),
                allowedTerrains: [TerrainKind.Grassland, TerrainKind.Plains],
                allowedDeposits:
                [
                    ResourceDepositFlavor.Wheat,
                    ResourceDepositFlavor.Cattle,
                    ResourceDepositFlavor.Horses,
                    ResourceDepositFlavor.Deer,
                ],
                depositBonuses: new Dictionary<ResourceDepositFlavor, ResourceYield>
                {
                    [ResourceDepositFlavor.Wheat] = new(food: 2),
                    [ResourceDepositFlavor.Cattle] = new(food: 2),
                    [ResourceDepositFlavor.Horses] = new(materials: 2),
                    [ResourceDepositFlavor.Deer] = new(food: 2),
                }),
            new(
                kind: TileImprovementKind.Plantation,
                displayName: "Plantation",
                buildCost: new ResourceYield(materials: 2, credits: 4),
                defaultYieldBonus: ResourceYield.Zero,
                allowedTerrains: [],
                allowedDeposits:
                [
                    ResourceDepositFlavor.Bananas,
                    ResourceDepositFlavor.Dates,
                    ResourceDepositFlavor.Grapes,
                    ResourceDepositFlavor.Spices,
                    ResourceDepositFlavor.Cacao,
                ],
                depositBonuses: new Dictionary<ResourceDepositFlavor, ResourceYield>
                {
                    [ResourceDepositFlavor.Bananas] = new(food: 2),
                    [ResourceDepositFlavor.Dates] = new(food: 2),
                    [ResourceDepositFlavor.Grapes] = new(credits: 2),
                    [ResourceDepositFlavor.Spices] = new(credits: 2),
                    [ResourceDepositFlavor.Cacao] = new(credits: 2, food: 1),
                }),
            new(
                kind: TileImprovementKind.OilWell,
                displayName: "Oil Well",
                buildCost: new ResourceYield(materials: 4, credits: 6),
                defaultYieldBonus: new ResourceYield(energy: 3),
                allowedTerrains: [],
                allowedDeposits:
                [
                    ResourceDepositFlavor.Oil,
                ],
                depositBonuses: new Dictionary<ResourceDepositFlavor, ResourceYield>
                {
                    [ResourceDepositFlavor.Oil] = new(energy: 3),
                },
                allowsWaterDeposit: true),
            new(
                kind: TileImprovementKind.FishingBoats,
                displayName: "Fishing Boats",
                buildCost: new ResourceYield(materials: 2, credits: 4),
                defaultYieldBonus: new ResourceYield(food: 2),
                allowedTerrains: [],
                allowedDeposits:
                [
                    ResourceDepositFlavor.Fish,
                    ResourceDepositFlavor.TunaSchools,
                    ResourceDepositFlavor.Whales,
                    ResourceDepositFlavor.Pearls,
                    ResourceDepositFlavor.Crabs,
                ],
                depositBonuses: new Dictionary<ResourceDepositFlavor, ResourceYield>
                {
                    [ResourceDepositFlavor.Fish] = new(food: 2),
                    [ResourceDepositFlavor.TunaSchools] = new(food: 2),
                    [ResourceDepositFlavor.Whales] = new(food: 2, credits: 1),
                    [ResourceDepositFlavor.Pearls] = new(food: 2, credits: 1),
                    [ResourceDepositFlavor.Crabs] = new(food: 2, credits: 1),
                },
                allowsWaterDeposit: true),
        };

        var map = new Dictionary<TileImprovementKind, TileImprovementSpec>(entries.Length);
        foreach (TileImprovementSpec entry in entries)
        {
            map.Add(entry.Kind, entry);
        }

        return new ReadOnlyDictionary<TileImprovementKind, TileImprovementSpec>(map);
    }
}
