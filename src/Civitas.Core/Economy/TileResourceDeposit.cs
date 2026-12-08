namespace Civitas.Core.Economy;

/// <summary>
/// Immutable tile-level resource deposit placed deterministically on planetary or space maps.
/// </summary>
public readonly record struct TileResourceDeposit
{
    /// <summary>
    /// Initializes a validated <see cref="TileResourceDeposit"/>.
    /// </summary>
    /// <param name="kind">The strategic resource produced by this deposit.</param>
    /// <param name="yieldPerTurn">Positive per-turn output (&gt;= 1) when worked.</param>
    /// <param name="requiresSpaceport">Whether harvesting this deposit requires an active spaceport.</param>
    public TileResourceDeposit(ResourceKind kind, int yieldPerTurn, bool requiresSpaceport = false)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(yieldPerTurn, 1);

        Kind = kind;
        YieldPerTurn = yieldPerTurn;
        RequiresSpaceport = requiresSpaceport;
    }

    /// <summary>Gets the resource type produced by this deposit.</summary>
    public ResourceKind Kind { get; }

    /// <summary>Gets the positive per-turn yield when harvested.</summary>
    public int YieldPerTurn { get; }

    /// <summary>Gets whether harvesting requires an active spaceport.</summary>
    public bool RequiresSpaceport { get; }

    /// <summary>
    /// Converts this deposit into a single-resource <see cref="ResourceYield"/>.
    /// </summary>
    public ResourceYield ToYield() => ResourceYield.For(Kind, YieldPerTurn);
}
