using System.Collections.ObjectModel;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;

namespace Civitas.Core.Improvements;

/// <summary>
/// Immutable deterministic specification for a planetary <see cref="TileImprovementKind"/>,
/// defining build costs, eligible terrains/deposits, and per-turn yield bonuses.
/// </summary>
public sealed class TileImprovementSpec
{
    private readonly ReadOnlyCollection<TerrainKind> _allowedTerrains;
    private readonly ReadOnlyCollection<ResourceDepositFlavor> _allowedDeposits;
    private readonly ReadOnlyDictionary<ResourceDepositFlavor, ResourceYield> _depositBonuses;

    /// <summary>
    /// Initializes a validated <see cref="TileImprovementSpec"/>.
    /// </summary>
    public TileImprovementSpec(
        TileImprovementKind kind,
        string displayName,
        ResourceYield buildCost,
        ResourceYield defaultYieldBonus,
        IReadOnlyList<TerrainKind> allowedTerrains,
        IReadOnlyList<ResourceDepositFlavor> allowedDeposits,
        IReadOnlyDictionary<ResourceDepositFlavor, ResourceYield> depositBonuses,
        bool allowsWaterDeposit = false)
    {
        if (!Enum.IsDefined(kind) || kind == TileImprovementKind.None)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "TileImprovementKind must be a defined buildable enum value.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(allowedTerrains);
        ArgumentNullException.ThrowIfNull(allowedDeposits);
        ArgumentNullException.ThrowIfNull(depositBonuses);

        Kind = kind;
        DisplayName = displayName;
        BuildCost = buildCost;
        DefaultYieldBonus = defaultYieldBonus;
        _allowedTerrains = Array.AsReadOnly([.. allowedTerrains]);
        _allowedDeposits = Array.AsReadOnly([.. allowedDeposits]);
        _depositBonuses = new ReadOnlyDictionary<ResourceDepositFlavor, ResourceYield>(
            new Dictionary<ResourceDepositFlavor, ResourceYield>(depositBonuses));
        AllowsWaterDeposit = allowsWaterDeposit;
    }

    /// <summary>Gets the improvement kind.</summary>
    public TileImprovementKind Kind { get; }

    /// <summary>Gets the human-readable display name.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the strategic resource cost required to construct this improvement.</summary>
    public ResourceYield BuildCost { get; }

    /// <summary>Gets the default per-turn yield bonus when built on an allowed terrain without a special deposit override.</summary>
    public ResourceYield DefaultYieldBonus { get; }

    /// <summary>Gets the allowed land <see cref="TerrainKind"/> values when no matching deposit is required.</summary>
    public IReadOnlyList<TerrainKind> AllowedTerrains => _allowedTerrains;

    /// <summary>Gets the <see cref="ResourceDepositFlavor"/> values eligible for this improvement.</summary>
    public IReadOnlyList<ResourceDepositFlavor> AllowedDeposits => _allowedDeposits;

    /// <summary>Gets whether this improvement may be placed on water tiles containing an eligible deposit.</summary>
    public bool AllowsWaterDeposit { get; }

    /// <summary>
    /// Returns whether this improvement can be constructed on <paramref name="terrain"/> with optional <paramref name="deposit"/>.
    /// </summary>
    public bool CanBuildOn(TerrainKind terrain, TileResourceDeposit? deposit) =>
        CanBuildOn(terrain, deposit, contentCatalog: null);

    /// <summary>
    /// Returns whether this improvement can be constructed on <paramref name="terrain"/> with optional
    /// <paramref name="deposit"/> and optional catalog passability rules.
    /// </summary>
    public bool CanBuildOn(TerrainKind terrain, TileResourceDeposit? deposit, IGameContentCatalog? contentCatalog)
    {
        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        bool isWater = terrain.IsWaterTerrain();
        if (deposit is { } dep && _allowedDeposits.Contains(dep.Flavor))
        {
            if (Kind == TileImprovementKind.FishingBoats)
            {
                return isWater;
            }

            return isWater ? AllowsWaterDeposit : GameContentCatalog.IsTerrainPassable(contentCatalog, terrain);
        }

        if (isWater || !GameContentCatalog.IsTerrainPassable(contentCatalog, terrain))
        {
            return false;
        }

        return _allowedTerrains.Contains(terrain);
    }

    /// <summary>
    /// Calculates the per-turn <see cref="ResourceYield"/> bonus granted by this improvement on
    /// <paramref name="terrain"/> with optional <paramref name="deposit"/>, or <see cref="ResourceYield.Zero"/> if ineligible.
    /// </summary>
    public ResourceYield CalculateYieldBonus(TerrainKind terrain, TileResourceDeposit? deposit) =>
        CalculateYieldBonus(terrain, deposit, contentCatalog: null);

    /// <summary>
    /// Calculates the per-turn <see cref="ResourceYield"/> bonus granted by this improvement on
    /// <paramref name="terrain"/> with optional <paramref name="deposit"/> and <paramref name="contentCatalog"/>,
    /// or <see cref="ResourceYield.Zero"/> if ineligible.
    /// </summary>
    public ResourceYield CalculateYieldBonus(
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        IGameContentCatalog? contentCatalog)
    {
        if (!CanBuildOn(terrain, deposit, contentCatalog))
        {
            return ResourceYield.Zero;
        }

        if (deposit is { } dep && _depositBonuses.TryGetValue(dep.Flavor, out ResourceYield bonus))
        {
            return bonus;
        }

        return DefaultYieldBonus;
    }
}
