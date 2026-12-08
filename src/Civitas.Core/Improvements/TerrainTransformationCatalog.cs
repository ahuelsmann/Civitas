using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;

namespace Civitas.Core.Improvements;

/// <summary>
/// Deterministic catalog of terraforming transformations available to planetary engineers.
/// </summary>
public static class TerrainTransformationCatalog
{
    private static readonly TerrainTransformationRule[] RuleList =
    [
        new(TerrainKind.Marsh, TerrainKind.Grassland, "Drain Marsh", new ResourceYield(materials: 2, credits: 3)),
        new(TerrainKind.Jungle, TerrainKind.Grassland, "Clear Jungle", new ResourceYield(materials: 2, credits: 3)),
        new(TerrainKind.Forest, TerrainKind.Grassland, "Clear Forest", new ResourceYield(materials: 1, credits: 2)),
        new(TerrainKind.Grassland, TerrainKind.Forest, "Plant Forest", new ResourceYield(materials: 1, credits: 3)),
        new(TerrainKind.Desert, TerrainKind.Plains, "Irrigate Desert", new ResourceYield(materials: 2, credits: 4)),
        new(TerrainKind.DesertDunes, TerrainKind.Plains, "Irrigate Desert", new ResourceYield(materials: 2, credits: 4)),
        new(TerrainKind.Tundra, TerrainKind.Plains, "Cultivate Frostland", new ResourceYield(materials: 2, credits: 4)),
        new(TerrainKind.Snow, TerrainKind.Plains, "Cultivate Frostland", new ResourceYield(materials: 2, credits: 4)),
    ];

    private static readonly ReadOnlyDictionary<TerrainKind, TerrainTransformationRule> RulesBySource = BuildRules(RuleList);
    private static readonly IReadOnlyList<TerrainTransformationRule> OrderedRules = Array.AsReadOnly(RuleList);

    /// <summary>
    /// Gets all supported <see cref="TerrainTransformationRule"/> definitions in canonical order.
    /// </summary>
    public static IReadOnlyList<TerrainTransformationRule> AllRules => OrderedRules;

    /// <summary>
    /// Returns whether <paramref name="sourceTerrain"/> can be terraformed.
    /// </summary>
    public static bool CanTransform(TerrainKind sourceTerrain)
    {
        if (!Enum.IsDefined(sourceTerrain))
        {
            throw new ArgumentOutOfRangeException(nameof(sourceTerrain), sourceTerrain, "TerrainKind must be a defined enum value.");
        }

        return RulesBySource.ContainsKey(sourceTerrain);
    }

    /// <summary>
    /// Attempts to retrieve the deterministic <see cref="TerrainTransformationRule"/> for <paramref name="sourceTerrain"/>.
    /// </summary>
    public static bool TryGetRule(TerrainKind sourceTerrain, [NotNullWhen(true)] out TerrainTransformationRule? rule)
    {
        if (!Enum.IsDefined(sourceTerrain))
        {
            throw new ArgumentOutOfRangeException(nameof(sourceTerrain), sourceTerrain, "TerrainKind must be a defined enum value.");
        }

        return RulesBySource.TryGetValue(sourceTerrain, out rule);
    }

    /// <summary>
    /// Retrieves the deterministic <see cref="TerrainTransformationRule"/> for <paramref name="sourceTerrain"/>,
    /// throwing <see cref="InvalidOperationException"/> if the terrain is not terraformable.
    /// </summary>
    public static TerrainTransformationRule GetRule(TerrainKind sourceTerrain)
    {
        if (!TryGetRule(sourceTerrain, out TerrainTransformationRule? rule))
        {
            throw new InvalidOperationException($"Terrain '{sourceTerrain}' cannot be terraformed.");
        }

        return rule;
    }

    private static ReadOnlyDictionary<TerrainKind, TerrainTransformationRule> BuildRules(TerrainTransformationRule[] rules)
    {
        var map = new Dictionary<TerrainKind, TerrainTransformationRule>(rules.Length);
        foreach (TerrainTransformationRule rule in rules)
        {
            map.Add(rule.SourceTerrain, rule);
        }

        return new ReadOnlyDictionary<TerrainKind, TerrainTransformationRule>(map);
    }
}
