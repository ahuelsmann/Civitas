using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    public override void _UnhandledInput(InputEvent @event)
    {
        MapScale activeScale = _cameraRig.ActiveScale;
        if (@event is InputEventMouseButton mouseButton && !_hud.IsLedgerOpen && !_pauseMenu.IsOpen)
        {
            if (activeScale == MapScale.City)
            {
                if (mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left)
                {
                    HandleCityLeftClick(mouseButton.Position);
                    GetViewport().SetInputAsHandled();
                }

                return;
            }

            if (mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left)
            {
                if (mouseButton.DoubleClick && HandleLeftDoubleClick(activeScale, mouseButton.Position))
                {
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (activeScale == MapScale.Planet)
                {
                    HandlePlanetLeftClick(mouseButton.Position);
                }
                else
                {
                    HandleSpaceLeftClick(activeScale, mouseButton.Position);
                }

                GetViewport().SetInputAsHandled();
                return;
            }

            if (mouseButton.ButtonIndex == MouseButton.Right)
            {
                if (mouseButton.Pressed && CanStartMovePathDrag(activeScale))
                {
                    _isDraggingMovePath = true;
                    UpdateMovePathDragPreview(mouseButton.Position);
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (!mouseButton.Pressed && _isDraggingMovePath)
                {
                    CommitOrCancelMovePathDrag(mouseButton.Position);
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
        }

        if (@event is InputEventMouseMotion mouseMotion && _isDraggingMovePath)
        {
            if ((mouseMotion.ButtonMask & MouseButtonMask.Right) == 0 ||
                _hud.IsLedgerOpen ||
                _pauseMenu.IsOpen ||
                !CanStartMovePathDrag(activeScale))
            {
                CancelMovePathDrag();
            }
            else
            {
                UpdateMovePathDragPreview(mouseMotion.Position);
            }

            return;
        }

        if (@event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        if (_isDraggingMovePath && keyEvent.Keycode == Key.Escape)
        {
            CancelMovePathDrag();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_pauseMenu.IsOpen)
        {
            HandlePauseMenuKey(keyEvent.Keycode);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (TryMapLedgerTab(keyEvent.Keycode, out LedgerTabKind hotkeyTab))
        {
            HandleLedgerTabAction(hotkeyTab, toggleIfSame: true);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_hud.IsLedgerOpen)
        {
            if (keyEvent.Keycode == Key.Escape)
            {
                CloseLedgerAndUnlockCamera();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_cameraRig.ActiveScale == MapScale.City && TryMapCityBuildToolKey(keyEvent.Keycode, out CityBuildTool cityTool))
        {
            SelectCityToolFromAction(cityTool);
            GetViewport().SetInputAsHandled();
            return;
        }

        HandleWorldKey(keyEvent.Keycode);
    }

    private void HandleWorldKey(Key keycode)
    {
        switch (keycode)
        {
            case Key.Tab:
                _cameraRig.ToggleViewMode();
                GetViewport().SetInputAsHandled();
                break;

            case Key.G:
                ToggleGridVisibility();
                GetViewport().SetInputAsHandled();
                break;

            case Key.O:
                ToggleFogVisibility();
                GetViewport().SetInputAsHandled();
                break;

            case Key.T:
                ToggleVisualSkin();
                GetViewport().SetInputAsHandled();
                break;

            case Key.F8:
                CycleTimeOfDayFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.B:
                TrySettleFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.E:
                if (_cameraRig.ActiveScale == MapScale.Planet && ResolveSelectedPlanetUnit() is { } primaryUnit)
                {
                    TryExecuteUnitActionFromAction(primaryUnit.Spec.PrimaryActionKind);
                    GetViewport().SetInputAsHandled();
                }

                break;

            case Key.F:
                if (_cameraRig.ActiveScale == MapScale.Planet)
                {
                    TryExecuteUnitActionFromAction(UnitActionKind.Fortify);
                    GetViewport().SetInputAsHandled();
                }

                break;

            case Key.I:
                if (_cameraRig.ActiveScale == MapScale.Planet &&
                    ResolveSelectedPlanetUnit() is { Kind: UnitKind.RoadBuilder })
                {
                    TryExecuteUnitActionFromAction(UnitActionKind.BuildImprovement);
                    GetViewport().SetInputAsHandled();
                }

                break;

            case Key.M:
                if (_cameraRig.ActiveScale == MapScale.Planet &&
                    ResolveSelectedPlanetUnit() is { Kind: UnitKind.RoadBuilder })
                {
                    TryExecuteUnitActionFromAction(UnitActionKind.Terraform);
                    GetViewport().SetInputAsHandled();
                }

                break;

            case Key.U:
                TryUpgradeFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.Z:
                if (_cameraRig.ActiveScale == MapScale.Planet)
                {
                    _hud.ToggleSitePalette();
                    GetViewport().SetInputAsHandled();
                }

                break;

            case Key.K:
                TryBuildSpaceportFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.P:
                TryLaunchProbeFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.C:
                TryLaunchColonyShipFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.X:
                TryToggleAutoExploreFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.L:
                TryLandColonyShipFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.J:
                TryTransitJumpGateFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.Enter:
            case Key.KpEnter:
                EndTurnFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.N:
                RegenerateNewSeed();
                GetViewport().SetInputAsHandled();
                break;

            case Key.Key0:
                if (_sceneBuilder.TrySelectActiveCity(_selectedCoord))
                {
                    _cityStatusMessage = null;
                    _cameraRig.JumpToScale(MapScale.City);
                }

                GetViewport().SetInputAsHandled();
                break;

            case Key.Key1:
                _cameraRig.JumpToScale(MapScale.Planet);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Key2:
                _cameraRig.JumpToScale(MapScale.StarSystem);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Key3:
                _cameraRig.JumpToScale(MapScale.Galaxy);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Backspace:
                if (_cameraRig.ActiveScale == MapScale.City)
                {
                    _cameraRig.JumpToScale(MapScale.Planet);
                    GetViewport().SetInputAsHandled();
                }

                break;

            case Key.R:
                _cameraRig.ResetView();
                GetViewport().SetInputAsHandled();
                break;

            case Key.Escape:
                OpenPauseMenuAndLockCamera();
                GetViewport().SetInputAsHandled();
                break;

            default:
                if (_cameraRig.ActiveScale == MapScale.City && TryMapCityBuildToolKey(keyEventCode: keycode, out CityBuildTool mappedTool))
                {
                    SelectCityToolFromAction(mappedTool);
                    GetViewport().SetInputAsHandled();
                }

                break;
        }
    }

    private bool ShouldSuppressRightOrbit() =>
        CanStartMovePathDrag(_cameraRig.ActiveScale);

    private bool CanStartMovePathDrag(MapScale activeScale) => activeScale switch
    {
        MapScale.Planet => ResolveSelectedPlanetUnit() is not null || (_isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive),
        MapScale.StarSystem or MapScale.Galaxy => ResolveSelectedSpaceUnit(activeScale) is not null,
        _ => false,
    };

    private void HandlePlanetLeftClick(Vector2 screenPosition)
    {
        if (!_sceneBuilder.TryPickPlanetHex(_cameraRig.Camera, screenPosition, out HexCoord clickedCoord))
        {
            return;
        }

        CancelMovePathDrag();

        string? attackFailureMessage = null;
        if (_pendingAttackUnitId.HasValue)
        {
            int attackerId = _pendingAttackUnitId.Value;
            _pendingAttackUnitId = null;
            if (_sceneBuilder.Session.TryExecuteUnitAction(attackerId, UnitActionKind.Attack, clickedCoord))
            {
                _unitActionStatusMessage = _sceneBuilder.Session.LastUnitActionResult?.Summary;
                if (ResolveSelectedPlanetUnit() is { } attacker)
                {
                    _selectedCoord = attacker.Position;
                }
                else
                {
                    _selectedPlanetUnitId = null;
                    _isSettlerSelected = false;
                }

                _sceneBuilder.RefreshPlanetBorders();
                RefreshHudAndWorld();
                return;
            }

            attackFailureMessage = _sceneBuilder.Session.LastUnitActionResult?.Summary ?? "Attack failed.";
        }

        if (_sceneBuilder.TryPickPlanetUnitAt(clickedCoord, _selectedPlanetUnitId, out PlanetaryUnitState? pickedUnit) &&
            pickedUnit is not null)
        {
            _selectedPlanetUnitId = pickedUnit.Id;
            _isSettlerSelected = pickedUnit.Kind == UnitKind.Settler;
            _selectedCoord = pickedUnit.Position;
            _unitActionStatusMessage = null;
        }
        else
        {
            _selectedPlanetUnitId = null;
            _isSettlerSelected = false;
            _selectedCoord = clickedCoord;
            _unitActionStatusMessage = attackFailureMessage;
        }

        RefreshHudAndWorld();
    }

    private void HandleSpaceLeftClick(MapScale activeScale, Vector2 screenPosition)
    {
        if (!_sceneBuilder.TryPickSpaceHex(activeScale, _cameraRig.Camera, screenPosition, out HexCoord clickedCoord))
        {
            return;
        }

        CancelMovePathDrag();

        if (_sceneBuilder.TryPickSpaceUnitAt(activeScale, clickedCoord, _selectedSpaceUnitId, out SpaceUnitState? pickedUnit) &&
            pickedUnit is not null)
        {
            _selectedSpaceUnitId = pickedUnit.Id;
            _selectedCoord = pickedUnit.Position;
        }
        else
        {
            _selectedSpaceUnitId = null;
            _selectedCoord = clickedCoord;
        }

        RefreshHudAndWorld();
    }

    private void HandleCityLeftClick(Vector2 screenPosition)
    {
        if (!_sceneBuilder.TryPickCityHex(_cameraRig.Camera, screenPosition, out HexCoord clickedCoord))
        {
            return;
        }

        _citySelectedCoord = clickedCoord;
        bool applied = _sceneBuilder.TryApplyCityTool(_activeCityTool, clickedCoord, out _cityStatusMessage);
        if (applied && IsUniqueLandmarkTool(_activeCityTool))
        {
            _activeCityTool = CityBuildTool.Inspect;
        }

        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void UpdateMovePathDragPreview(Vector2 screenPosition, bool forceRecompute = false)
    {
        MapScale activeScale = _cameraRig.ActiveScale;
        if (activeScale == MapScale.Planet)
        {
            PlanetaryUnitState? planetUnit = ResolveSelectedPlanetUnit();
            if (planetUnit is null)
            {
                ResetDragPreviewState();
                return;
            }

            if (_sceneBuilder.TryPickPlanetHex(_cameraRig.Camera, screenPosition, out HexCoord hoveredCoord))
            {
                int currentMp = planetUnit.MovementPoints;
                HexCoord currentStart = planetUnit.Position;
                if (forceRecompute ||
                    _dragHoveredCoord != hoveredCoord ||
                    _dragPreviewMovementPoints != currentMp ||
                    _dragPreviewStartCoord != currentStart)
                {
                    _dragHoveredCoord = hoveredCoord;
                    _dragPreviewMovementPoints = currentMp;
                    _dragPreviewStartCoord = currentStart;
                    _sceneBuilder.UpdateUnitPathPreview(planetUnit.Id, hoveredCoord, out _dragPreviewPath);
                }
            }
            else if (_dragHoveredCoord.HasValue)
            {
                ResetDragPreviewState();
            }

            return;
        }

        SpaceUnitState? selectedUnit = ResolveSelectedSpaceUnit(activeScale);
        if (selectedUnit is null)
        {
            ResetDragPreviewState();
            return;
        }

        if (_sceneBuilder.TryPickSpaceHex(activeScale, _cameraRig.Camera, screenPosition, out HexCoord spaceHovered))
        {
            int currentMp = selectedUnit.MovementPoints;
            HexCoord currentStart = selectedUnit.Position;
            if (forceRecompute ||
                _dragHoveredCoord != spaceHovered ||
                _dragPreviewMovementPoints != currentMp ||
                _dragPreviewStartCoord != currentStart)
            {
                _dragHoveredCoord = spaceHovered;
                _dragPreviewMovementPoints = currentMp;
                _dragPreviewStartCoord = currentStart;
                _sceneBuilder.UpdateSpacePathPreview(activeScale, selectedUnit.Id, spaceHovered, out _dragPreviewPath);
            }
        }
        else if (_dragHoveredCoord.HasValue)
        {
            ResetDragPreviewState();
        }
    }

    private void CommitOrCancelMovePathDrag(Vector2 screenPosition)
    {
        UpdateMovePathDragPreview(screenPosition, forceRecompute: true);
        MapScale activeScale = _cameraRig.ActiveScale;

        if (_dragPreviewPath.IsReachable && _dragPreviewPath.Steps.Count > 0)
        {
            if (activeScale == MapScale.Planet && ResolveSelectedPlanetUnit() is { } selectedUnit)
            {
                var passablePrefix = new List<HexCoord>(_dragPreviewPath.Steps.Count);
                int remainingMp = selectedUnit.MovementPoints;
                bool strideReady = selectedUnit.HasRoadStrideBonus;
                foreach (HexCoord step in _dragPreviewPath.Steps)
                {
                    TerrainKind stepTerrain = _sceneBuilder.Session.GetTerrain(step);
                    if (!stepTerrain.IsPassableByLandUnit())
                    {
                        break;
                    }

                    bool isRoad = _sceneBuilder.Session.RoadTiles.Contains(step);
                    int rawCost = stepTerrain.GetMovementCost();
                    int stepCost;
                    if (isRoad && strideReady)
                    {
                        stepCost = 0;
                        strideReady = false;
                    }
                    else if (isRoad)
                    {
                        stepCost = rawCost;
                        strideReady = true;
                    }
                    else
                    {
                        stepCost = rawCost;
                        strideReady = false;
                    }

                    if (remainingMp < stepCost)
                    {
                        break;
                    }

                    passablePrefix.Add(step);
                    remainingMp -= stepCost;
                }

                if (passablePrefix.Count > 0 && _sceneBuilder.Session.TryMoveUnitAlongPath(selectedUnit.Id, passablePrefix))
                {
                    _selectedCoord = selectedUnit.Position;
                    _isSettlerSelected = selectedUnit.Kind == UnitKind.Settler && selectedUnit.IsAlive;
                    _unitActionStatusMessage = null;
                }
            }
            else if (ResolveSelectedSpaceUnit(activeScale) is { } spaceUnit)
            {
                HexMapDimensions dims = activeScale == MapScale.StarSystem
                    ? _sceneBuilder.StarSystemDimensions
                    : _sceneBuilder.GalaxyDimensions;

                var passablePrefix = new List<HexCoord>(_dragPreviewPath.Steps.Count);
                int remainingMp = spaceUnit.MovementPoints;
                foreach (HexCoord step in _dragPreviewPath.Steps)
                {
                    (int sCol, int sRow) = step.ToOffset();
                    if (remainingMp < 1 || !dims.IsOffsetInBounds(sCol, sRow))
                    {
                        break;
                    }

                    SpaceObjectKind obj = activeScale == MapScale.StarSystem
                        ? _sceneBuilder.StarSystemMap.GetObject(sCol, sRow)
                        : _sceneBuilder.GalaxyMap.GetObject(sCol, sRow);
                    if (!obj.IsPassableBySpaceUnit())
                    {
                        break;
                    }

                    passablePrefix.Add(step);
                    remainingMp--;
                }

                bool moved = passablePrefix.Count > 0 && (activeScale == MapScale.StarSystem
                    ? _sceneBuilder.StarSystemSession.TryMoveUnitAlongPath(spaceUnit.Id, passablePrefix)
                    : _sceneBuilder.GalaxySession.TryMoveUnitAlongPath(spaceUnit.Id, passablePrefix));

                if (moved && ResolveSelectedSpaceUnit(activeScale) is { } updated)
                {
                    _selectedCoord = updated.Position;
                }
            }
        }

        CancelMovePathDrag();
        RefreshHudAndWorld();
    }

    private void ResetDragPreviewState()
    {
        _dragHoveredCoord = null;
        _dragPreviewMovementPoints = -1;
        _dragPreviewPath = HexPathResult.Unreachable;
        _sceneBuilder.ClearPathPreview();
        _sceneBuilder.ClearSpacePathPreview();
    }

    private void CancelMovePathDrag()
    {
        _isDraggingMovePath = false;
        ResetDragPreviewState();
    }

    private static bool TryMapCityBuildToolKey(Key keyEventCode, out CityBuildTool tool)
    {
        switch (keyEventCode)
        {
            case Key.V:
                tool = CityBuildTool.Inspect;
                return true;
            case Key.Key4:
                tool = CityBuildTool.Road;
                return true;
            case Key.Key5:
                tool = CityBuildTool.Residential;
                return true;
            case Key.Key6:
                tool = CityBuildTool.Commercial;
                return true;
            case Key.Key7:
                tool = CityBuildTool.Industrial;
                return true;
            case Key.Key8:
                tool = CityBuildTool.Granary;
                return true;
            case Key.M:
                tool = CityBuildTool.Marketplace;
                return true;
            case Key.K:
                tool = CityBuildTool.Barracks;
                return true;
            case Key.Y:
                tool = CityBuildTool.University;
                return true;
            case Key.Key9:
                tool = CityBuildTool.PowerPlant;
                return true;
            case Key.P:
                tool = CityBuildTool.Spaceport;
                return true;
            case Key.X:
                tool = CityBuildTool.Demolish;
                return true;
            default:
                tool = default;
                return false;
        }
    }

    private static bool TryMapLedgerTab(Key keycode, out LedgerTabKind tab)
    {
        switch (keycode)
        {
            case Key.F1:
                tab = LedgerTabKind.Overview;
                return true;
            case Key.F2:
                tab = LedgerTabKind.Economy;
                return true;
            case Key.F3:
                tab = LedgerTabKind.Sites;
                return true;
            case Key.F4:
                tab = LedgerTabKind.Borders;
                return true;
            case Key.F5:
                tab = LedgerTabKind.Diplomacy;
                return true;
            case Key.F6:
                tab = LedgerTabKind.Trees;
                return true;
            case Key.F7:
                tab = LedgerTabKind.Rankings;
                return true;
            default:
                tab = default;
                return false;
        }
    }
}
