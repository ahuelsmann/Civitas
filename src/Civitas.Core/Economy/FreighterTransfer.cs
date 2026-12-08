namespace Civitas.Core.Economy;

/// <summary>
/// Validation outcome for a <see cref="FreighterTransfer"/> execution attempt.
/// </summary>
public enum FreighterTransferStatus
{
    /// <summary>The transfer succeeded and updated both stockpiles atomically.</summary>
    Succeeded = 0,

    /// <summary>Rejected because the requested transfer amount was zero or negative.</summary>
    InvalidAmount = 1,

    /// <summary>Rejected because the source stockpile lacked the requested resource amount.</summary>
    InsufficientStock = 2,

    /// <summary>Rejected because source and destination refer to the exact same stockpile instance.</summary>
    SameStockpile = 3,

    /// <summary>Rejected because adding the transfer amount would overflow the destination stockpile.</summary>
    DestinationOverflow = 4,
}

/// <summary>
/// Simple interplanetary freighter transfer request moving a strategic resource directly
/// between two <see cref="ResourceStockpile"/> instances with atomic validation.
/// </summary>
public readonly record struct FreighterTransfer(ResourceKind Kind, int Amount)
{
    /// <summary>
    /// Gets whether the request specifies a defined <see cref="ResourceKind"/> and a positive transfer amount.
    /// </summary>
    public bool IsValidRequest => Enum.IsDefined(Kind) && Amount > 0;

    /// <summary>
    /// Attempts to execute this transfer from <paramref name="source"/> to <paramref name="destination"/>.
    /// </summary>
    public bool TryExecute(ResourceStockpile source, ResourceStockpile destination) =>
        TryExecute(source, destination, out _);

    /// <summary>
    /// Attempts to execute this transfer from <paramref name="source"/> to <paramref name="destination"/>,
    /// returning the explicit <paramref name="status"/> outcome without mutating either stockpile on failure.
    /// </summary>
    public bool TryExecute(
        ResourceStockpile source,
        ResourceStockpile destination,
        out FreighterTransferStatus status)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        if (!Enum.IsDefined(Kind))
        {
            throw new InvalidOperationException(
                $"FreighterTransfer resource kind '{Kind}' is not a defined ResourceKind value.");
        }

        if (Amount <= 0)
        {
            status = FreighterTransferStatus.InvalidAmount;
            return false;
        }

        if (ReferenceEquals(source, destination))
        {
            status = FreighterTransferStatus.SameStockpile;
            return false;
        }

        if (destination.Get(Kind) > int.MaxValue - Amount)
        {
            status = FreighterTransferStatus.DestinationOverflow;
            return false;
        }

        if (!source.TrySpend(Kind, Amount))
        {
            status = FreighterTransferStatus.InsufficientStock;
            return false;
        }

        destination.Add(Kind, Amount);
        status = FreighterTransferStatus.Succeeded;
        return true;
    }

    /// <summary>
    /// Convenience helper constructing and executing a <see cref="FreighterTransfer"/> in one call.
    /// </summary>
    public static bool TryTransfer(
        ResourceStockpile source,
        ResourceStockpile destination,
        ResourceKind kind,
        int amount) =>
        new FreighterTransfer(kind, amount).TryExecute(source, destination);
}
