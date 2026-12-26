using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Improvements;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

public sealed partial class PlanetTurnSession
{
    /// <summary>
    /// Captures an immutable in-memory snapshot of all mutable in-turn planetary state
    /// (terrain, improvements, settlements, city maps, sites, units, progression, roads, borders, fog, and rivals).
    /// </summary>
    public PlanetTurnSessionSnapshot CaptureUndoSnapshot()
    {
        var settlements = new KeyValuePair<int, SettlementStage>[_settlements.Count];
        int sIdx = 0;
        foreach (KeyValuePair<int, SettlementStage> kv in _settlements)
        {
            settlements[sIdx++] = kv;
        }

        var cityMaps = new PlanetTurnSessionSnapshot.CityMapEntry[_cityMaps.Count];
        int cIdx = 0;
        foreach ((int tileIndex, CityMap map) in _cityMaps)
        {
            cityMaps[cIdx++] = new PlanetTurnSessionSnapshot.CityMapEntry(tileIndex, map, map.CaptureSnapshot());
        }

        var units = new PlanetaryUnitState[_units.Count];
        for (int i = 0; i < _units.Count; i++)
        {
            units[i] = _units[i].CloneForUndoSnapshot();
        }

        var rivalSettlers = _aiCoordinator is null
            ? []
            : new PlanetTurnSessionSnapshot.RivalSettlerEntry[_aiCoordinator.Rivals.Count];
        if (_aiCoordinator is not null)
        {
            for (int i = 0; i < _aiCoordinator.Rivals.Count; i++)
            {
                RivalNationState rival = _aiCoordinator.Rivals[i];
                rivalSettlers[i] = new PlanetTurnSessionSnapshot.RivalSettlerEntry(
                    rival.Settler,
                    rival.FogGrid.States.ToArray(),
                    [.. rival.Diplomacy.Values]);
            }
        }

        return new PlanetTurnSessionSnapshot(
            this,
            TurnNumber,
            Stockpile.ToYield(),
            (TerrainKind[])_terrain.Clone(),
            (TileImprovementKind[])_tileImprovements.Clone(),
            settlements,
            cityMaps,
            [.. Sites.AllSites],
            units,
            _nextUnitId,
            _primarySettlerUnitId,
            Settler,
            [.. Progression.UnlockedNodeIds],
            [.. _roadTiles],
            BorderGrid.Tiles.ToArray(),
            Fog.States.ToArray(),
            _hasManualSpaceport,
            LastUnitActionResult,
            rivalSettlers,
            _events.LastAssignedSequenceNumber,
            FireResearchProgressTurns);
    }

    /// <summary>
    /// Deterministically restores all in-turn planetary state captured by <paramref name="snapshot"/>.
    /// </summary>
    public void RestoreUndoSnapshot(PlanetTurnSessionSnapshot snapshot, bool preserveLastUnitActionResult = false)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!ReferenceEquals(snapshot.OwnerSession, this))
        {
            throw new ArgumentException("Snapshot belongs to a different PlanetTurnSession instance.", nameof(snapshot));
        }

        if (snapshot.Terrain.Length != _terrain.Length ||
            snapshot.TileImprovements.Length != _tileImprovements.Length ||
            snapshot.BorderTiles.Length != BorderGrid.Tiles.Length ||
            snapshot.FogStates.Length != Fog.States.Length)
        {
            throw new ArgumentException("Snapshot buffer dimensions do not match this PlanetTurnSession.", nameof(snapshot));
        }

        int rivalCount = _aiCoordinator?.Rivals.Count ?? 0;
        if (snapshot.RivalSettlers.Length != rivalCount)
        {
            throw new ArgumentException("Snapshot rival count does not match this PlanetTurnSession.", nameof(snapshot));
        }

        for (int i = 0; i < snapshot.RivalSettlers.Length; i++)
        {
            if (snapshot.RivalSettlers[i].FogStates.Length != Fog.States.Length)
            {
                throw new ArgumentException("Snapshot rival fog buffer dimensions do not match this PlanetTurnSession.", nameof(snapshot));
            }
        }

        Sites.RestoreSites(snapshot.Sites);
        Progression.RestoreUnlockedNodes(snapshot.UnlockedProgressionNodeIds);
        FireResearchProgressTurns = snapshot.FireResearchProgressTurns;

        TurnNumber = snapshot.TurnNumber;
        Stockpile.SetBalances(snapshot.StockpileBalances);

        Array.Copy(snapshot.Terrain, _terrain, _terrain.Length);
        Sites.RestoreTerrain(_terrain);
        Array.Copy(snapshot.TileImprovements, _tileImprovements, _tileImprovements.Length);

        _settlements.Clear();
        foreach ((int tileIndex, SettlementStage stage) in snapshot.Settlements)
        {
            _settlements[tileIndex] = stage;
        }

        _cityMaps.Clear();
        foreach (PlanetTurnSessionSnapshot.CityMapEntry entry in snapshot.CityMaps)
        {
            entry.Map.RestoreSnapshot(entry.Snapshot);
            _cityMaps[entry.TileIndex] = entry.Map;
        }

        _units.Clear();
        foreach (PlanetaryUnitState unit in snapshot.Units)
        {
            _units.Add(unit.CloneForUndoSnapshot());
        }

        _nextUnitId = snapshot.NextUnitId;
        _primarySettlerUnitId = snapshot.PrimarySettlerUnitId;
        Settler = snapshot.Settler;

        _roadTiles.Clear();
        foreach (HexCoord roadCoord in snapshot.RoadTiles)
        {
            _roadTiles.Add(roadCoord);
        }

        BorderGrid.RestoreTiles(snapshot.BorderTiles);
        Fog.RestoreStates(snapshot.FogStates);
        _hasManualSpaceport = snapshot.HasManualSpaceport;
        if (!preserveLastUnitActionResult)
        {
            LastUnitActionResult = snapshot.LastUnitActionResult;
        }

        if (_aiCoordinator is not null)
        {
            for (int i = 0; i < _aiCoordinator.Rivals.Count; i++)
            {
                PlanetTurnSessionSnapshot.RivalSettlerEntry rivalEntry = snapshot.RivalSettlers[i];
                _aiCoordinator.Rivals[i].RestoreSettlerState(
                    rivalEntry.Settler,
                    rivalEntry.FogStates,
                    rivalEntry.DiplomacyRelations);
            }
        }

        if (preserveLastUnitActionResult)
        {
            _events.RemovePendingAfterSequence(snapshot.LastRecordedSequenceNumber);
        }
    }

    private bool TryRemoveUnitsAtCanonical(
        HexCoord canonicalCoord,
        out IReadOnlyList<int> removedUnitIds,
        bool refreshVisionOnRemoval)
    {
        List<int>? removed = null;
        bool removedPrimarySettler = false;

        for (int i = _units.Count - 1; i >= 0; i--)
        {
            PlanetaryUnitState existing = _units[i];
            if (existing.Position != canonicalCoord)
            {
                continue;
            }

            removed ??= [];
            removed.Add(existing.Id);
            if (_primarySettlerUnitId == existing.Id)
            {
                removedPrimarySettler = true;
            }

            _units.RemoveAt(i);
        }

        bool dismissedRivalSettler = false;
        if (_aiCoordinator is not null)
        {
            foreach (AI.RivalNationState rival in _aiCoordinator.Rivals)
            {
                if (rival.SettlerPosition == canonicalCoord && rival.DismissSettler(Dimensions))
                {
                    dismissedRivalSettler = true;
                }
            }
        }

        if (removed is null && !dismissedRivalSettler)
        {
            removedUnitIds = [];
            return false;
        }

        if (removed is not null)
        {
            removed.Reverse();
            if (removedPrimarySettler)
            {
                SyncPrimarySettlerState();
            }

            removedUnitIds = removed.AsReadOnly();
        }
        else
        {
            removedUnitIds = [];
        }

        if (refreshVisionOnRemoval)
        {
            RefreshActiveVision();
        }

        return true;
    }
}
