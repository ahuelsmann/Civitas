using Civitas.Core.Economy;
using Civitas.Core.World;

namespace Civitas.Core.City;

/// <summary>
/// Immutable build-queue entry representing a queued city landmark construction project
/// assigned to a specific hex coordinate inside a <see cref="CityMap"/>.
/// </summary>
public sealed record CityBuildQueueItem
{
    /// <summary>
    /// Initializes a validated <see cref="CityBuildQueueItem"/>.
    /// </summary>
    public CityBuildQueueItem(
        CityLandmarkKind landmark,
        HexCoord targetCoord,
        int totalTurns,
        int remainingTurns,
        ResourceYield paidCost)
    {
        if (!Enum.IsDefined(landmark))
        {
            throw new ArgumentOutOfRangeException(nameof(landmark), landmark, "CityLandmarkKind must be a defined enum value.");
        }

        if (landmark is CityLandmarkKind.None or CityLandmarkKind.TownHall)
        {
            throw new ArgumentException($"Landmark '{landmark}' cannot be queued for construction.", nameof(landmark));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(totalTurns, 1);
        if (remainingTurns < 1 || remainingTurns > totalTurns)
        {
            throw new ArgumentOutOfRangeException(
                nameof(remainingTurns),
                remainingTurns,
                $"RemainingTurns must be between 1 and {totalTurns}.");
        }

        Landmark = landmark;
        TargetCoord = targetCoord;
        TotalTurns = totalTurns;
        RemainingTurns = remainingTurns;
        PaidCost = paidCost;
    }

    /// <summary>Gets the landmark being constructed.</summary>
    public CityLandmarkKind Landmark { get; }

    /// <summary>Gets the canonical local city hex coordinate reserved for this construction.</summary>
    public HexCoord TargetCoord { get; }

    /// <summary>Gets the total turn duration required to complete this building.</summary>
    public int TotalTurns { get; }

    /// <summary>Gets the remaining turns until completion (<c>1..TotalTurns</c>).</summary>
    public int RemainingTurns { get; }

    /// <summary>Gets the resource cost paid up front and refundable upon cancellation.</summary>
    public ResourceYield PaidCost { get; }

    /// <summary>Gets the number of turns already completed on this project.</summary>
    public int CompletedTurns => TotalTurns - RemainingTurns;

    internal CityBuildQueueItem WithRemainingTurns(int nextRemainingTurns) =>
        new(Landmark, TargetCoord, TotalTurns, nextRemainingTurns, PaidCost);
}
