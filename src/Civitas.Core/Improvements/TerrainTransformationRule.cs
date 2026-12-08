using Civitas.Core.Economy;
using Civitas.Core.Simulation;

namespace Civitas.Core.Improvements;

/// <summary>
/// Immutable deterministic terraforming rule transforming one <see cref="TerrainKind"/> into another
/// at a fixed strategic resource cost.
/// </summary>
public sealed record TerrainTransformationRule
{
    /// <summary>
    /// Initializes a validated <see cref="TerrainTransformationRule"/>.
    /// </summary>
    public TerrainTransformationRule(
        TerrainKind sourceTerrain,
        TerrainKind targetTerrain,
        string actionLabel,
        ResourceYield buildCost)
    {
        if (!Enum.IsDefined(sourceTerrain))
        {
            throw new ArgumentOutOfRangeException(nameof(sourceTerrain), sourceTerrain, "Source TerrainKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(targetTerrain))
        {
            throw new ArgumentOutOfRangeException(nameof(targetTerrain), targetTerrain, "Target TerrainKind must be a defined enum value.");
        }

        if (sourceTerrain == targetTerrain)
        {
            throw new ArgumentException("Target terrain must differ from source terrain.", nameof(targetTerrain));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(actionLabel);

        SourceTerrain = sourceTerrain;
        TargetTerrain = targetTerrain;
        ActionLabel = actionLabel;
        BuildCost = buildCost;
    }

    /// <summary>Gets the source terrain eligible for this transformation.</summary>
    public TerrainKind SourceTerrain { get; }

    /// <summary>Gets the resulting terrain after transformation.</summary>
    public TerrainKind TargetTerrain { get; }

    /// <summary>Gets the human-readable player action label (for example, "Drain Marsh").</summary>
    public string ActionLabel { get; }

    /// <summary>Gets the strategic resource cost spent from the stockpile.</summary>
    public ResourceYield BuildCost { get; }
}
