using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

/// <summary>
/// Immutable in-memory snapshot of a <see cref="PlanetTurnSession"/> for deterministic in-turn Undo/Redo restoration.
/// </summary>
public sealed class PlanetTurnSessionSnapshot
{
    internal sealed record CityMapEntry(int TileIndex, CityMap Map, CityMapSnapshot Snapshot);

    internal sealed record RivalSettlerEntry(
        SettlerUnit Settler,
        VisibilityState[] FogStates,
        DiplomaticRelation[]? DiplomacyRelations = null);

    internal PlanetTurnSessionSnapshot(
        PlanetTurnSession ownerSession,
        int turnNumber,
        ResourceYield stockpileBalances,
        TerrainKind[] terrain,
        TileImprovementKind[] tileImprovements,
        KeyValuePair<int, SettlementStage>[] settlements,
        CityMapEntry[] cityMaps,
        SpecializedSiteState[] sites,
        PlanetaryUnitState[] units,
        int nextUnitId,
        int? primarySettlerUnitId,
        SettlerUnit settler,
        string[] unlockedProgressionNodeIds,
        HexCoord[] roadTiles,
        TileBorderState[] borderTiles,
        VisibilityState[] fogStates,
        bool hasManualSpaceport,
        UnitActionResult? lastUnitActionResult,
        RivalSettlerEntry[] rivalSettlers,
        long lastRecordedSequenceNumber = 0L,
        int fireResearchProgressTurns = 0)
    {
        OwnerSession = ownerSession;
        TurnNumber = turnNumber;
        StockpileBalances = stockpileBalances;
        Terrain = terrain;
        TileImprovements = tileImprovements;
        Settlements = settlements;
        CityMaps = cityMaps;
        Sites = sites;
        Units = units;
        NextUnitId = nextUnitId;
        PrimarySettlerUnitId = primarySettlerUnitId;
        Settler = settler;
        UnlockedProgressionNodeIds = unlockedProgressionNodeIds;
        RoadTiles = roadTiles;
        BorderTiles = borderTiles;
        FogStates = fogStates;
        HasManualSpaceport = hasManualSpaceport;
        LastUnitActionResult = lastUnitActionResult;
        RivalSettlers = rivalSettlers;
        LastRecordedSequenceNumber = lastRecordedSequenceNumber;
        FireResearchProgressTurns = fireResearchProgressTurns;
    }

    internal PlanetTurnSession OwnerSession { get; }

    internal int TurnNumber { get; }

    internal ResourceYield StockpileBalances { get; }

    internal TerrainKind[] Terrain { get; }

    internal TileImprovementKind[] TileImprovements { get; }

    internal KeyValuePair<int, SettlementStage>[] Settlements { get; }

    internal CityMapEntry[] CityMaps { get; }

    internal SpecializedSiteState[] Sites { get; }

    internal PlanetaryUnitState[] Units { get; }

    internal int NextUnitId { get; }

    internal int? PrimarySettlerUnitId { get; }

    internal SettlerUnit Settler { get; }

    internal string[] UnlockedProgressionNodeIds { get; }

    internal HexCoord[] RoadTiles { get; }

    internal TileBorderState[] BorderTiles { get; }

    internal VisibilityState[] FogStates { get; }

    internal bool HasManualSpaceport { get; }

    internal UnitActionResult? LastUnitActionResult { get; }

    internal RivalSettlerEntry[] RivalSettlers { get; }

    internal long LastRecordedSequenceNumber { get; }

    internal int FireResearchProgressTurns { get; }
}
