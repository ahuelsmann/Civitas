using System.Globalization;
#if DEBUG
using Civitas.Application.Services;
#endif
using Civitas.Application.Localization;
using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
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
        CancelPlanetAndPrewarmTasks();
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
        _compositionRoot.UndoRedoService.Clear("new_seed");
        _compositionRoot.CampaignEventLog.Clear();
        generated.Events.Clear();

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
            HexCoord settleCoord = selectedSettler.Position;
            bool settled = ExecuteUndoableCommand(
                new SettleCommand(_sceneBuilder.Session, selectedSettler.Id),
                () =>
                {
                    CancelPlanetAndPrewarmTasks();
                    _isSettlerSelected = false;
                    _selectedPlanetUnitId = null;
                    _pendingAttackUnitId = null;
                    CancelMovePathDrag();
                    _selectedCoord = settleCoord;
                    _unitActionStatusMessage = _sceneBuilder.Session.LastUnitActionResult?.Summary;
                });

            if (!settled)
            {
                _unitActionStatusMessage = _sceneBuilder.Session.LastUnitActionResult?.Summary ?? "Cannot found settlement here.";
            }

            RefreshHudAndWorld();
            return;
        }

        HexCoord fallbackSettleCoord = _sceneBuilder.Session.Settler.Position;
        if (ExecuteUndoableCommand(
                new SettleCommand(_sceneBuilder.Session),
                () =>
                {
                    CancelPlanetAndPrewarmTasks();
                    _isSettlerSelected = false;
                    _selectedPlanetUnitId = null;
                    _pendingAttackUnitId = null;
                    CancelMovePathDrag();
                    _selectedCoord = fallbackSettleCoord;
                    _unitActionStatusMessage = "Founded Pioneer Camp.";
                }))
        {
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
        TileImprovementKind? improvementKind = null;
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
                 _sceneBuilder.ResolveBuildImprovementTarget(unit, out HexCoord improvementCoord, out TileImprovementKind resolvedKind))
        {
            targetCoord = improvementCoord;
            improvementKind = resolvedKind;
        }

        _pendingAttackUnitId = null;
        bool executed = ExecuteUndoableCommand(
            new PlanetUnitActionCommand(_sceneBuilder.Session, unit.Id, actionKind, targetCoord, improvementKind),
            () =>
            {
                _unitActionStatusMessage = _compositionRoot.LocalizationService.FormatUnitActionStatus(_sceneBuilder.Session.LastUnitActionResult);
                if (!unit.IsAlive)
                {
                    _selectedPlanetUnitId = null;
                    CancelPlanetAndPrewarmTasks();
                    _isSettlerSelected = false;
                }
            });

        if (!executed)
        {
            _unitActionStatusMessage = _compositionRoot.LocalizationService.FormatUnitActionStatus(_sceneBuilder.Session.LastUnitActionResult);
        }
        else if (actionKind is UnitActionKind.PatrolBorder or UnitActionKind.Attack)
        {
            _sceneBuilder.RefreshPlanetBorders();
        }

        if (executed && actionKind == UnitActionKind.Terraform)
        {
            RebuildActivePlanetLayer();
        }

        RefreshHudAndWorld();
    }

    private void TryRecruitUnitFromAction(UnitKind kind) =>
        TryRecruitUnitCore(kind, catalogUnitId: null);

    private void TryRecruitCatalogUnitFromAction(string catalogUnitId)
    {
        if (string.IsNullOrWhiteSpace(catalogUnitId) ||
            !_sceneBuilder.Session.ContentCatalog.TryGetUnit(catalogUnitId, out Civitas.Core.Catalogs.UnitDefinition? def) ||
            def.UnitType is not { } kind)
        {
            return;
        }

        TryRecruitUnitCore(kind, catalogUnitId);
    }

    private void TryRecruitUnitCore(UnitKind kind, string? catalogUnitId)
    {
        if (_cameraRig.ActiveScale != MapScale.Planet)
        {
            return;
        }

        HexCoord spawnCoord = ResolveRecruitSpawnCoord(kind);
        var command = new RecruitUnitCommand(_sceneBuilder.Session, kind, spawnCoord, catalogUnitId);
        if (ExecuteUndoableCommand(
                command,
                () =>
                {
                    if (command.RecruitedUnit is { } recruited)
                    {
                        _selectedPlanetUnitId = recruited.Id;
                        _isSettlerSelected = recruited.Kind == UnitKind.Settler;
                        _selectedCoord = recruited.Position;
                        _pendingAttackUnitId = null;
                        string displayName = ResolveCatalogRecruitDisplayName(recruited.Kind, recruited.CatalogUnitId);
                        _unitActionStatusMessage = string.Create(
                            CultureInfo.InvariantCulture,
                            $"Recruited {displayName} at ({recruited.Position.ToOffset().Column}, {recruited.Position.ToOffset().Row}).");
                    }
                }))
        {
            RefreshHudAndWorld();
        }
        else
        {
            string recruitLabel = ResolveCatalogRecruitDisplayName(kind, catalogUnitId);
            _unitActionStatusMessage = string.Create(
                CultureInfo.InvariantCulture,
                $"Cannot recruit {recruitLabel} (check resources or passable spawn hex).");
            RefreshHudAndWorld();
        }
    }

    private string ResolveCatalogRecruitDisplayName(UnitKind kind, string? catalogUnitId)
    {
        Civitas.Core.Catalogs.IGameContentCatalog catalog = _sceneBuilder.Session.ContentCatalog;
        if (!string.IsNullOrWhiteSpace(catalogUnitId) &&
            catalog.TryGetUnit(catalogUnitId, out Civitas.Core.Catalogs.UnitDefinition? byId))
        {
            return _compositionRoot.LocalizationService.TryGet(byId.DisplayNameKey, out string localizedById)
                ? localizedById
                : byId.Id;
        }

        if (catalog.TryGetUnitVariant(
                kind,
                Civitas.Core.Simulation.PlanetTurnSession.PlayerCivilizationId,
                out Civitas.Core.Catalogs.UnitDefinition? byKind) &&
            !string.Equals(byKind.DisplayNameKey, $"enum.unit.{kind}", StringComparison.Ordinal))
        {
            return _compositionRoot.LocalizationService.TryGet(byKind.DisplayNameKey, out string localizedByKind)
                ? localizedByKind
                : byKind.Id;
        }

        return _compositionRoot.LocalizationService.GetUnitName(kind);
    }

    private HexCoord ResolveRecruitSpawnCoord(UnitKind kind) =>
        _sceneBuilder.Session.ResolveRecruitSpawnCoordForUnit(kind, _selectedCoord, ResolveSelectedPlanetUnit());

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
            _sceneBuilder.TryResolveUpgradeTarget(_selectedCoord, out HexCoord upgradedCoord, out bool isSpecializedSite) &&
            ExecuteUndoableCommand(
                new UpgradeSettlementCommand(_sceneBuilder.Session, upgradedCoord, isSpecializedSite),
                () => _selectedCoord = upgradedCoord))
        {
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
        if (ExecuteUndoableCommand(
                new EstablishSpecializedSiteCommand(_sceneBuilder.Session, targetCoord, kind),
                () =>
                {
                    _selectedCoord = targetCoord;
                    CancelPlanetAndPrewarmTasks();
                    _isSettlerSelected = false;
                    CancelMovePathDrag();
                }))
        {
            RefreshHudAndWorld();
        }
    }

    private void TryUnlockProgressionNodeFromAction(string nodeId)
    {
        ProgressionNode node = _sceneBuilder.Session.Progression.Graph.GetNode(nodeId);
        string nodeTitle = _compositionRoot.LocalizationService.GetProgressionNodeName(node);
        if (ExecuteUndoableCommand(new UnlockProgressionNodeCommand(_sceneBuilder.Session, nodeId, nodeTitle)))
        {
            RefreshHudAndWorld();
        }
    }

    private void TryBuildSpaceportFromAction()
    {
        if (ExecuteUndoableCommand(new BuildSpaceportCommand(_sceneBuilder.Campaign)))
        {
            RefreshHudAndWorld();
        }
    }

    private void TryLaunchProbeFromAction()
    {
        if (_sceneBuilder.Campaign.LaunchSpaceProbe() is { } probe)
        {
            FocusLaunchedSpacecraftInSol(probe);
        }
    }

    private void TryLaunchColonyShipFromAction()
    {
        if (_sceneBuilder.Campaign.LaunchColonyShip() is { } ship)
        {
            FocusLaunchedSpacecraftInSol(ship);
        }
    }

    private void InitializeSpaceHudCallbacks()
    {
        _spaceHud.Initialize(new SpaceHudCallbacks(
            BuildSpaceport: TryBuildSpaceportFromAction,
            LaunchProbe: TryLaunchProbeFromAction,
            LaunchColonyShip: TryLaunchColonyShipFromAction,
            ToggleAutoExplore: TryToggleAutoExploreFromAction,
            LandColonyShip: TryLandColonyShipFromAction,
            TransitJumpGate: TryTransitJumpGateFromAction,
            SwitchToPlanet: SwitchToPlanetFromAction,
            SwitchToHomeSystem: SwitchToHomeSystemFromAction,
            LaunchSensorBuoy: TryLaunchSensorBuoyFromAction,
            LaunchMiningVessel: TryLaunchMiningVesselFromAction,
            DeploySensorBuoy: TryDeploySensorBuoyFromAction));
    }

    private void TryLaunchSensorBuoyFromAction()
    {
        if (_sceneBuilder.Campaign.LaunchSensorBuoy() is { } buoy)
        {
            FocusLaunchedSpacecraftInSol(buoy);
        }
    }

    private void TryLaunchMiningVesselFromAction()
    {
        if (_sceneBuilder.Campaign.LaunchMiningVessel() is { } miner)
        {
            FocusLaunchedSpacecraftInSol(miner);
        }
    }

    private void FocusLaunchedSpacecraftInSol(SpaceUnitState craft)
    {
        _compositionRoot.UndoRedoService.Clear("space_action");
        HexCoord homeSystemCoord = _sceneBuilder.Campaign.GalaxySession.Map.HomeSystemCoord;
        if (_sceneBuilder.Campaign.ActiveStarSystemCoord != homeSystemCoord &&
            _sceneBuilder.Campaign.TrySwitchStarSystem(homeSystemCoord))
        {
            _selectedPlanetUnitId = null;
            _isSettlerSelected = false;
            _selectedCoord = _sceneBuilder.Session.Settler.Position;
            _unitActionStatusMessage = null;
        }

        _selectedSpaceUnitId = craft.Id;
        _starSystemSelectedCoord = craft.Position;
        if (_cameraRig.ActiveScale != MapScale.StarSystem)
        {
            _cameraRig.JumpToScale(MapScale.StarSystem);
        }

        RefreshHudAndWorld();
    }

    private void TryDeploySensorBuoyFromAction()
    {
        MapScale activeScale = _cameraRig.ActiveScale;
        if (ResolveSelectedSpaceUnit(activeScale) is not { Kind: SpaceUnitKind.SensorBuoy } buoy)
        {
            return;
        }

        bool deployed = activeScale switch
        {
            MapScale.StarSystem => _sceneBuilder.StarSystemSession.TryDeploySensorBuoy(buoy.Id),
            MapScale.Galaxy => _sceneBuilder.GalaxySession.TryDeploySensorBuoy(buoy.Id),
            _ => false,
        };

        if (deployed)
        {
            _compositionRoot.UndoRedoService.Clear("space_action");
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
            _compositionRoot.UndoRedoService.Clear("space_action");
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
            _compositionRoot.UndoRedoService.Clear("space_action");
            _selectedSpaceUnitId = null;
            _ = SwitchToPlanetAsync(colony.Descriptor.SystemCoord, jumpToPlanetScale: true, clearUndoOnSwitch: false);
            _ = _compositionRoot.CampaignEventLog.DrainAndPublish(_sceneBuilder.Campaign);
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
            _compositionRoot.UndoRedoService.Clear("space_action");
            _selectedSpaceUnitId = galUnit.Id;
            _galaxySelectedCoord = galUnit.Position;
            _cameraRig.JumpToScale(MapScale.Galaxy);
            RefreshHudAndWorld();
        }
        else if (activeScale == MapScale.Galaxy &&
                 _sceneBuilder.Campaign.TryEnterStarSystemFromGalaxy(_selectedSpaceUnitId.Value, out SpaceUnitState? sysUnit) &&
                 sysUnit is not null)
        {
            _compositionRoot.UndoRedoService.Clear("space_action");
            _selectedSpaceUnitId = sysUnit.Id;
            _starSystemSelectedCoord = sysUnit.Position;
            RebuildActivePlanetLayer();
            _cameraRig.JumpToScale(MapScale.StarSystem);
            RefreshHudAndWorld();
        }
    }

    private void SwitchToPlanetFromAction(HexCoord systemPlanetCoord) =>
        _ = SwitchToPlanetAsync(systemPlanetCoord, jumpToPlanetScale: true, clearUndoOnSwitch: true);

    private void SwitchToHomeSystemFromAction()
    {
        if (!_sceneBuilder.Campaign.TrySwitchStarSystem(_sceneBuilder.GalaxyMap.HomeSystemCoord))
        {
            return;
        }

        _compositionRoot.UndoRedoService.Clear("switch_planet");

        CancelMovePathDrag();
        _sceneBuilder.ClearActiveCitySelection();
        _citySelectedCoord = null;
        _cityStatusMessage = null;
        _selectedSpaceUnitId = null;
        _selectedPlanetUnitId = null;
        CancelPlanetAndPrewarmTasks();
        _isSettlerSelected = false;
        _selectedCoord = _sceneBuilder.Session.Settler.Position;
        _starSystemSelectedCoord = _sceneBuilder.StarSystemMap.EarthCoord;
        _galaxySelectedCoord = _sceneBuilder.GalaxyMap.HomeSystemCoord;
        RebuildActivePlanetLayer();
        UpdateAmbienceFromCamera(force: true);
        RefreshHudAndWorld();
    }

    private void EndTurnFromAction()
    {
        _compositionRoot.UndoRedoService.Clear("end_turn");
        _sceneBuilder.AdvanceTurn();
        _ = _compositionRoot.CampaignEventLog.DrainAndPublish(_sceneBuilder.Campaign);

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
            CancelPlanetAndPrewarmTasks();
            _isSettlerSelected = false;
        }

        if (_isDraggingMovePath)
        {
            UpdateMovePathDragPreview(GetViewport().GetMousePosition(), forceRecompute: true);
        }

        RefreshHudAndWorld();
    }
}
