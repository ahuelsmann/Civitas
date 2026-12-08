using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// Player-Fog-filtered summary of a rival nation's visible state for HUD and Ledger presentation.
/// Ensures uncontacted or shrouded rival assets remain hidden until revealed in the player's Fog.
/// </summary>
public sealed record RivalNationLedgerSnapshot(
    string CivilizationId,
    string Name,
    string PrimaryColorHex,
    AiStrategyProfile Strategy,
    bool IsContacted,
    HexCoord? VisibleSettlerCoord,
    IReadOnlyList<HexCoord> RevealedCampCoords,
    IReadOnlyList<HexCoord> RevealedCityCoords,
    int RevealedBorderCount,
    bool HasSpaceport,
    DiplomaticRelation RelationWithPlayer,
    BorderCrossingRegime? CrossingRegime,
    string LastActionSummary)
{
    /// <summary>Gets the total number of player-revealed rival settlements (camps + cities).</summary>
    public int RevealedSettlementCount => checked(RevealedCampCoords.Count + RevealedCityCoords.Count);
}
