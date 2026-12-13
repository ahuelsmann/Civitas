using System.Globalization;
#if DEBUG
using Civitas.Application.Services;
#endif
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
#if DEBUG
    private void RegenerateNewSeed() =>
        _compositionRoot.DeveloperToolsPolicy.TryExecute(
            DeveloperToolAction.RegenerateSeed,
            () => _ = RegenerateNewSeedAsync());
#endif

    private async Task<bool> RegenerateNewSeedAsync()
    {
        CancellationTokenSource? previousSaveLoadCts = _saveLoadCts;
        _saveLoadCts = null;
        if (previousSaveLoadCts is not null)
        {
            await previousSaveLoadCts.CancelAsync().ConfigureAwait(true);
        }

        CancellationTokenSource? previousCts = _regenerationCts;
        var nextCts = new CancellationTokenSource();
        _regenerationCts = nextCts;
        if (previousCts is not null)
        {
            await previousCts.CancelAsync().ConfigureAwait(true);
        }

        WorldSeed nextSeed = new(WorldSeed.SplitMix64(_activeSeed.Value));
        try
        {
            MultiScaleCampaignSession generated = await _sceneBuilder
                .GenerateCampaignAsync(nextSeed, nextCts.Token)
                .ConfigureAwait(true);

            if (!ReferenceEquals(_regenerationCts, nextCts) || !IsInsideTree())
            {
                return false;
            }

            ApplyGeneratedSeed(nextSeed, generated);
            return true;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer seed request or tree exit.
            return false;
        }
        catch (InvalidOperationException ex)
        {
            GD.PushError($"Failed to generate campaign seed {nextSeed}: {ex.Message}");
            return false;
        }
        finally
        {
            if (ReferenceEquals(_regenerationCts, nextCts))
            {
                _regenerationCts = null;
            }

            nextCts.Dispose();
        }
    }

    private void ApplyGeneratedSeed(WorldSeed nextSeed, MultiScaleCampaignSession generated)
    {
        _isSettlerSelected = false;
        _selectedPlanetUnitId = null;
        _pendingAttackUnitId = null;
        _unitActionStatusMessage = null;
        _selectedSpaceUnitId = null;
        _activeCityTool = CityBuildTool.Inspect;
        _citySelectedCoord = null;
        _cityStatusMessage = null;
        CancelMovePathDrag();
#if DEBUG
        _figureToolbox?.CancelDrag();
#endif
        _activeSeed = nextSeed;
        _sceneBuilder.ApplyCampaign(nextSeed, generated);

        RemoveChild(_cityLayer);
        _cityLayer.QueueFree();
        if (GodotObject.IsInstanceValid(_planetLayer))
        {
            _planetLayer.GetParent()?.RemoveChild(_planetLayer);
            if (!_planetLayer.IsQueuedForDeletion())
            {
                _planetLayer.QueueFree();
            }
        }
        RemoveChild(_starSystemLayer);
        _starSystemLayer.QueueFree();
        RemoveChild(_galaxyLayer);
        _galaxyLayer.QueueFree();

        BuildAndAttachWorldLayers();
        _cachedEconomy = _sceneBuilder.ComputeEconomy();

        MapScale activeScale = _cameraRig.ActiveScale == MapScale.City ? MapScale.Planet : _cameraRig.ActiveScale;
        _cityLayer.Visible = false;
        _planetLayer.Visible = activeScale == MapScale.Planet;
        _starSystemLayer.Visible = activeScale == MapScale.StarSystem;
        _galaxyLayer.Visible = activeScale == MapScale.Galaxy;
        _cameraRig.JumpToScale(activeScale);
        _isSymbolic2DMode = ShouldUseSymbolic2DMode();
        _sceneBuilder.SetSymbolic2DMode(_isSymbolic2DMode, _selectedCoord, _isSettlerSelected, _selectedSpaceUnitId, _citySelectedCoord, _selectedPlanetUnitId, _starSystemSelectedCoord, _galaxySelectedCoord);

        RefreshOpenLedger(activeScale);
    }

    private void SelectCityToolFromAction(CityBuildTool tool)
    {
        if (TryGetLandmarkForTool(tool, out CityLandmarkKind landmark) &&
            _sceneBuilder.ActiveCityMap is { } cityMap &&
            cityMap.HasLandmark(landmark))
        {
            _cityStatusMessage = string.Create(
                CultureInfo.InvariantCulture,
                $"{landmark.GetDisplayName()} is already built in this city.");
            return;
        }

        _activeCityTool = tool;
        _cityStatusMessage = tool switch
        {
            CityBuildTool.Inspect => "Inspect mode: click any city hex.",
            CityBuildTool.Demolish => "Selected Clear tool — click a road, zone, or landmark to clear.",
            _ => string.Create(CultureInfo.InvariantCulture, $"Selected {tool} tool — click an open hex."),
        };
    }

    private static bool IsUniqueLandmarkTool(CityBuildTool tool) =>
        TryGetLandmarkForTool(tool, out _);

    private static bool TryGetLandmarkForTool(CityBuildTool tool, out CityLandmarkKind landmark)
    {
        switch (tool)
        {
            case CityBuildTool.Granary:
                landmark = CityLandmarkKind.Granary;
                return true;
            case CityBuildTool.Marketplace:
                landmark = CityLandmarkKind.Marketplace;
                return true;
            case CityBuildTool.Barracks:
                landmark = CityLandmarkKind.Barracks;
                return true;
            case CityBuildTool.University:
                landmark = CityLandmarkKind.University;
                return true;
            case CityBuildTool.PowerPlant:
                landmark = CityLandmarkKind.PowerPlant;
                return true;
            case CityBuildTool.Spaceport:
                landmark = CityLandmarkKind.Spaceport;
                return true;
            default:
                landmark = CityLandmarkKind.None;
                return false;
        }
    }

    private void TrySettleFromAction()
    {
        if (_cameraRig.ActiveScale != MapScale.Planet)
        {
            return;
        }

        if (ResolveSelectedPlanetUnit() is { Kind: UnitKind.Settler } selectedSettler)
        {
            if (_sceneBuilder.Session.TryExecuteUnitAction(selectedSettler.Id, UnitActionKind.FoundSettlement))
            {
                _isSettlerSelected = false;
                _selectedPlanetUnitId = null;
                _pendingAttackUnitId = null;
                CancelMovePathDrag();
                _selectedCoord = selectedSettler.Position;
                _unitActionStatusMessage = _sceneBuilder.Session.LastUnitActionResult?.Summary;
                RefreshHudAndWorld();
            }
            else
            {
                _unitActionStatusMessage = _sceneBuilder.Session.LastUnitActionResult?.Summary ?? "Cannot found settlement here.";
                RefreshHudAndWorld();
            }

            return;
        }

        if (_sceneBuilder.Session.TrySettle())
        {
            _isSettlerSelected = false;
            _selectedPlanetUnitId = null;
            _pendingAttackUnitId = null;
            CancelMovePathDrag();
            _selectedCoord = _sceneBuilder.Session.Settler.Position;
            _unitActionStatusMessage = "Founded Pioneer Camp.";
            RefreshHudAndWorld();
        }
    }

    private void TryExecuteUnitActionFromAction(UnitActionKind actionKind)
    {
        if (_cameraRig.ActiveScale != MapScale.Planet || ResolveSelectedPlanetUnit() is not { } unit)
        {
            return;
        }

        if (actionKind == UnitActionKind.FoundSettlement)
        {
            TrySettleFromAction();
            return;
        }

        HexCoord? targetCoord = null;
        if (actionKind == UnitActionKind.Attack)
        {
            targetCoord = FindAdjacentHostileTarget(unit.Position);
            if (!targetCoord.HasValue)
            {
                _pendingAttackUnitId = unit.Id;
                _unitActionStatusMessage = "Click an adjacent hostile unit or border outpost to attack.";
                RefreshHudAndWorld();
                return;
            }
        }
        else if (actionKind == UnitActionKind.BuildImprovement &&
                 _sceneBuilder.ResolveBuildImprovementTarget(unit, out HexCoord improvementCoord, out _))
        {
            targetCoord = improvementCoord;
        }

        _pendingAttackUnitId = null;
        bool executed = _sceneBuilder.Session.TryExecuteUnitAction(unit.Id, actionKind, targetCoord);
        _unitActionStatusMessage = _sceneBuilder.Session.LastUnitActionResult?.Summary;
        if (executed && actionKind is UnitActionKind.PatrolBorder or UnitActionKind.Attack)
        {
            _sceneBuilder.RefreshPlanetBorders();
        }

        if (executed && actionKind == UnitActionKind.Terraform)
        {
            RebuildActivePlanetLayer();
        }

        if (!unit.IsAlive)
        {
            _selectedPlanetUnitId = null;
            _isSettlerSelected = false;
        }

        RefreshHudAndWorld();
    }

    private void TryRecruitUnitFromAction(UnitKind kind)
    {
        if (_cameraRig.ActiveScale != MapScale.Planet)
        {
            return;
        }

        HexCoord spawnCoord = ResolveRecruitSpawnCoord();
        if (_sceneBuilder.Session.RecruitUnit(kind, spawnCoord) is { } recruited)
        {
            _selectedPlanetUnitId = recruited.Id;
            _isSettlerSelected = recruited.Kind == UnitKind.Settler;
            _selectedCoord = recruited.Position;
            _pendingAttackUnitId = null;
            _unitActionStatusMessage = string.Create(
                CultureInfo.InvariantCulture,
                $"Recruited {recruited.Spec.DisplayName} at ({recruited.Position.ToOffset().Column}, {recruited.Position.ToOffset().Row}).");
            RefreshHudAndWorld();
        }
        else
        {
            _unitActionStatusMessage = string.Create(
                CultureInfo.InvariantCulture,
                $"Cannot recruit {kind.GetDisplayName()} (check resources or passable spawn hex).");
            RefreshHudAndWorld();
        }
    }

    private HexCoord ResolveRecruitSpawnCoord()
    {
        if (_selectedCoord.HasValue &&
            (_sceneBuilder.Session.GetSettlementStage(_selectedCoord.Value) != SettlementStage.None ||
             _sceneBuilder.Session.Sites.TryGetSiteAt(_selectedCoord.Value, out _)))
        {
            return _selectedCoord.Value;
        }

        foreach (int tileIndex in _sceneBuilder.Session.Settlements.Keys)
        {
            return HexCoord.FromOffset(
                tileIndex % _sceneBuilder.PlanetDimensions.Width,
                tileIndex / _sceneBuilder.PlanetDimensions.Width);
        }

        foreach (SpecializedSiteState site in _sceneBuilder.Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            return site.Position;
        }

        if (ResolveSelectedPlanetUnit() is { } selectedUnit)
        {
            return selectedUnit.Position;
        }

        return _sceneBuilder.Session.Settler.Position;
    }

    private HexCoord? FindAdjacentHostileTarget(HexCoord origin)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!_sceneBuilder.PlanetDimensions.TryResolveNeighbor(origin, dir, out HexCoord neighbor))
            {
                continue;
            }

            foreach (PlanetaryUnitState candidate in _sceneBuilder.Session.Units)
            {
                if (candidate.IsAlive &&
                    candidate.Position == neighbor &&
                    !candidate.IsStealthed &&
                    !string.Equals(candidate.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
                {
                    return neighbor;
                }
            }

            if (_sceneBuilder.Session.IsRivalBorderTile(neighbor) &&
                _sceneBuilder.PlanetBorderGrid.GetTile(neighbor).IsBorderTile)
            {
                return neighbor;
            }
        }

        return null;
    }

    private void TryUpgradeFromAction()
    {
        if (_cameraRig.ActiveScale == MapScale.Planet &&
            _sceneBuilder.TryUpgradeSelectedOrActiveCamp(_selectedCoord, out HexCoord upgradedCoord))
        {
            _selectedCoord = upgradedCoord;
            RefreshHudAndWorld();
        }
    }

    private void TryEstablishSpecializedSiteFromAction(SpecializedSiteKind kind)
    {
        if (_cameraRig.ActiveScale != MapScale.Planet)
        {
            return;
        }

        HexCoord targetCoord = _selectedCoord ?? _sceneBuilder.Session.Settler.Position;
        if (_sceneBuilder.Session.TryEstablishSpecializedSite(targetCoord, kind))
        {
            _selectedCoord = targetCoord;
            _isSettlerSelected = false;
            CancelMovePathDrag();
            RefreshHudAndWorld();
        }
    }

    private void TryUnlockProgressionNodeFromAction(string nodeId)
    {
        if (_sceneBuilder.Session.TryUnlockProgressionNode(nodeId))
        {
            RefreshHudAndWorld();
        }
    }

    private void TryBuildSpaceportFromAction()
    {
        if (_sceneBuilder.Campaign.TryBuildSpaceport())
        {
            RefreshHudAndWorld();
        }
    }

    private void TryLaunchProbeFromAction()
    {
        if (_sceneBuilder.Campaign.LaunchSpaceProbe() is { } probe)
        {
            _selectedSpaceUnitId = probe.Id;
            _starSystemSelectedCoord = probe.Position;
            if (_cameraRig.ActiveScale == MapScale.Planet)
            {
                _cameraRig.JumpToScale(MapScale.StarSystem);
            }

            RefreshHudAndWorld();
        }
    }

    private void TryLaunchColonyShipFromAction()
    {
        if (_sceneBuilder.Campaign.LaunchColonyShip() is { } ship)
        {
            _selectedSpaceUnitId = ship.Id;
            _starSystemSelectedCoord = ship.Position;
            if (_cameraRig.ActiveScale == MapScale.Planet)
            {
                _cameraRig.JumpToScale(MapScale.StarSystem);
            }

            RefreshHudAndWorld();
        }
    }

    private void TryToggleAutoExploreFromAction()
    {
        MapScale activeScale = _cameraRig.ActiveScale;
        if (ResolveSelectedSpaceUnit(activeScale) is not { } unit)
        {
            return;
        }

        bool toggled = activeScale switch
        {
            MapScale.StarSystem => _sceneBuilder.StarSystemSession.TrySetAutoExplore(unit.Id, !unit.AutoExplore),
            MapScale.Galaxy => _sceneBuilder.GalaxySession.TrySetAutoExplore(unit.Id, !unit.AutoExplore),
            _ => false,
        };

        if (toggled)
        {
            RefreshHudAndWorld();
        }
    }

    private void TryLandColonyShipFromAction()
    {
        if (_cameraRig.ActiveScale != MapScale.StarSystem || !_selectedSpaceUnitId.HasValue)
        {
            return;
        }

        if (_sceneBuilder.Campaign.TryLandColonyShip(_selectedSpaceUnitId.Value, out ColonizedBody? colony) &&
            colony is not null)
        {
            _selectedSpaceUnitId = null;
            SwitchToPlanetFromAction(colony.Descriptor.SystemCoord);
        }
    }

    private void TryTransitJumpGateFromAction()
    {
        MapScale activeScale = _cameraRig.ActiveScale;
        if (!_selectedSpaceUnitId.HasValue)
        {
            return;
        }

        if (activeScale == MapScale.StarSystem &&
            _sceneBuilder.Campaign.TryTransitJumpGateToGalaxy(_selectedSpaceUnitId.Value, out SpaceUnitState? galUnit) &&
            galUnit is not null)
        {
            _selectedSpaceUnitId = galUnit.Id;
            _galaxySelectedCoord = galUnit.Position;
            _cameraRig.JumpToScale(MapScale.Galaxy);
            RefreshHudAndWorld();
        }
        else if (activeScale == MapScale.Galaxy &&
                 _sceneBuilder.Campaign.TryEnterStarSystemFromGalaxy(_selectedSpaceUnitId.Value, out SpaceUnitState? sysUnit) &&
                 sysUnit is not null)
        {
            _selectedSpaceUnitId = sysUnit.Id;
            _starSystemSelectedCoord = sysUnit.Position;
            RebuildActivePlanetLayer();
            _cameraRig.JumpToScale(MapScale.StarSystem);
            RefreshHudAndWorld();
        }
    }

    private void SwitchToPlanetFromAction(HexCoord systemPlanetCoord)
    {
        if (!TryPrepareSwitchToPlanet(systemPlanetCoord))
        {
            return;
        }

        _cameraRig.JumpToScale(MapScale.Planet);
        RefreshHudAndWorld();
    }

    private void SwitchToHomeSystemFromAction()
    {
        if (!_sceneBuilder.Campaign.TrySwitchStarSystem(_sceneBuilder.GalaxyMap.HomeSystemCoord))
        {
            return;
        }

        CancelMovePathDrag();
        _sceneBuilder.ClearActiveCitySelection();
        _citySelectedCoord = null;
        _cityStatusMessage = null;
        _selectedSpaceUnitId = null;
        _selectedPlanetUnitId = null;
        _isSettlerSelected = false;
        _selectedCoord = _sceneBuilder.Session.Settler.Position;
        _starSystemSelectedCoord = _sceneBuilder.StarSystemMap.EarthCoord;
        _galaxySelectedCoord = _sceneBuilder.GalaxyMap.HomeSystemCoord;
        RebuildActivePlanetLayer();
        RefreshHudAndWorld();
    }

    private void EndTurnFromAction()
    {
        _sceneBuilder.AdvanceTurn();

        MapScale activeScale = _cameraRig.ActiveScale;
        if (_selectedSpaceUnitId.HasValue && ResolveSelectedSpaceUnit(activeScale) is { } updatedSpaceUnit)
        {
            if (activeScale == MapScale.StarSystem)
            {
                _starSystemSelectedCoord = updatedSpaceUnit.Position;
            }
            else if (activeScale == MapScale.Galaxy)
            {
                _galaxySelectedCoord = updatedSpaceUnit.Position;
            }
        }

        if (_selectedPlanetUnitId.HasValue && ResolveSelectedPlanetUnit() is null)
        {
            _selectedPlanetUnitId = null;
            _isSettlerSelected = false;
        }

        if (_isDraggingMovePath)
        {
            UpdateMovePathDragPreview(GetViewport().GetMousePosition(), forceRecompute: true);
        }

        RefreshHudAndWorld();
    }
}
