namespace Civitas.Core.Economy;

/// <summary>
/// Immutable tile-level resource deposit placed deterministically on planetary or space maps.
/// </summary>
public readonly record struct TileResourceDeposit
{
    /// <summary>
    /// Initializes a validated <see cref="TileResourceDeposit"/>.
    /// </summary>
    /// <param name="kind">The primary strategic resource produced by this deposit.</param>
    /// <param name="yieldPerTurn">Positive per-turn output (&gt;= 1) when worked.</param>
    /// <param name="requiresSpaceport">Whether harvesting this deposit requires an active spaceport.</param>
    /// <param name="flavor">Optional rich natural resource or marine wildlife flavor; defaults to the canonical flavor for <paramref name="kind"/>.</param>
    /// <param name="secondaryKind">Optional secondary strategic resource produced alongside <paramref name="kind"/> (such as Credits from Whales).</param>
    /// <param name="secondaryYieldPerTurn">Non-negative secondary per-turn output.</param>
    public TileResourceDeposit(
        ResourceKind kind,
        int yieldPerTurn,
        bool requiresSpaceport = false,
        ResourceDepositFlavor? flavor = null,
        ResourceKind? secondaryKind = null,
        int secondaryYieldPerTurn = 0)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(yieldPerTurn, 1);

        ResourceDepositFlavor resolvedFlavor = flavor ?? GetDefaultFlavor(kind);
        if (!Enum.IsDefined(resolvedFlavor))
        {
            throw new ArgumentOutOfRangeException(nameof(flavor), resolvedFlavor, "ResourceDepositFlavor must be a defined enum value.");
        }

        if (secondaryKind.HasValue && !Enum.IsDefined(secondaryKind.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(secondaryKind), secondaryKind, "Secondary ResourceKind must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(secondaryYieldPerTurn);
        if (secondaryYieldPerTurn > 0 && !secondaryKind.HasValue)
        {
            throw new ArgumentException("Secondary yield requires a SecondaryKind.", nameof(secondaryKind));
        }

        Kind = kind;
        YieldPerTurn = yieldPerTurn;
        RequiresSpaceport = requiresSpaceport;
        Flavor = resolvedFlavor;
        SecondaryKind = secondaryYieldPerTurn > 0 ? secondaryKind : null;
        SecondaryYieldPerTurn = secondaryYieldPerTurn;
    }

    /// <summary>Gets the primary resource type produced by this deposit.</summary>
    public ResourceKind Kind { get; }

    /// <summary>Gets the positive per-turn primary yield when harvested.</summary>
    public int YieldPerTurn { get; }

    /// <summary>Gets whether harvesting requires an active spaceport.</summary>
    public bool RequiresSpaceport { get; }

    /// <summary>Gets the rich natural deposit or sea-wildlife flavor.</summary>
    public ResourceDepositFlavor Flavor { get; }

    /// <summary>Gets the optional secondary resource type produced by this deposit.</summary>
    public ResourceKind? SecondaryKind { get; }

    /// <summary>Gets the secondary per-turn yield when harvested (0 when absent).</summary>
    public int SecondaryYieldPerTurn { get; }

    /// <summary>
    /// Returns the default <see cref="ResourceDepositFlavor"/> for <paramref name="kind"/>.
    /// </summary>
    public static ResourceDepositFlavor GetDefaultFlavor(ResourceKind kind) =>
        kind switch
        {
            ResourceKind.Food => ResourceDepositFlavor.Wheat,
            ResourceKind.Materials => ResourceDepositFlavor.Stone,
            ResourceKind.Energy => ResourceDepositFlavor.Coal,
            ResourceKind.Credits => ResourceDepositFlavor.Gold,
            ResourceKind.SpaceMetals => ResourceDepositFlavor.TitaniumAsteroids,
            ResourceKind.FusionFuel => ResourceDepositFlavor.Helium3Craters,
            ResourceKind.Exotics => ResourceDepositFlavor.AnomalyCrystals,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value."),
        };

    /// <summary>
    /// Converts this deposit into a <see cref="ResourceYield"/> including any secondary yield.
    /// </summary>
    public ResourceYield ToYield()
    {
        ResourceYield primary = ResourceYield.For(Kind, YieldPerTurn);
        return SecondaryKind.HasValue && SecondaryYieldPerTurn > 0
            ? primary.Add(ResourceYield.For(SecondaryKind.Value, SecondaryYieldPerTurn))
            : primary;
    }
}
