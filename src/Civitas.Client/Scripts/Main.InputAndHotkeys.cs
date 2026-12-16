using Civitas.Application.Presentation;
using Civitas.Application.UndoRedo;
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
#if DEBUG
        if (_figureToolbox is { IsDragging: true })
        {
            _hasPendingLeftClick = false;
            _pendingLeftDoubleClick = false;
            return;
        }
#endif

        MapScale activeScale = _cameraRig.ActiveScale;
        if (@event is InputEventMouseButton mouseButton && !_hud.IsLedgerOpen && !_pauseMenu.IsOpen)
        {
            MouseButtonMask heldButtons = Input.GetMouseButtonMask() | mouseButton.ButtonMask;
            if (mouseButton.Pressed)
            {
                bool isChordPress =
                    (mouseButton.ButtonIndex == MouseButton.Left && (heldButtons & MouseButtonMask.Right) != 0) ||
                    (mouseButton.ButtonIndex == MouseButton.Right && (heldButtons & MouseButtonMask.Left) != 0);
                if (isChordPress)
                {
                    _chordPanJustUsed = true;
                    _hasPendingLeftClick = false;
                    _pendingLeftDoubleClick = false;
                    CancelMovePathDrag();
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
            else if (mouseButton.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {
                MouseButtonMask releaseMask = mouseButton.ButtonIndex == MouseButton.Left
                    ? MouseButtonMask.Left
                    : MouseButtonMask.Right;
                MouseButtonMask remainingButtons = Input.GetMouseButtonMask() & ~releaseMask;

                if (_chordPanJustUsed)
                {
                    _hasPendingLeftClick = false;
                    _pendingLeftDoubleClick = false;
                    CancelMovePathDrag();
                    if ((remainingButtons & (MouseButtonMask.Left | MouseButtonMask.Right)) == 0)
                    {
                        _chordPanJustUsed = false;
                    }

                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (mouseButton.ButtonIndex == MouseButton.Left && _hasPendingLeftClick)
                {
                    Vector2 clickPos = _pendingLeftClickPos;
                    MapScale clickScale = _pendingLeftClickScale;
                    bool isDoubleClick = _pendingLeftDoubleClick;
                    _hasPendingLeftClick = false;
                    _pendingLeftDoubleClick = false;

                    if (clickScale == activeScale && clickPos.DistanceTo(mouseButton.Position) <= 8.0f)
                    {
                        GetViewport().GuiReleaseFocus();
                        if (activeScale == MapScale.City)
                        {
                            HandleCityLeftClick(clickPos);
                        }
                        else if (isDoubleClick && HandleLeftDoubleClick(activeScale, clickPos))
                        {
                            // Handled drill-down cleanly on release when not chord-panning.
                        }
                        else if (activeScale == MapScale.Planet)
                        {
                            HandlePlanetLeftClick(clickPos);
                        }
                        else
                        {
                            HandleSpaceLeftClick(activeScale, clickPos);
                        }
                    }

                    GetViewport().SetInputAsHandled();
                    return;
                }
            }

            if (mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left)
            {
                _hasPendingLeftClick = true;
                _pendingLeftDoubleClick = activeScale != MapScale.City && mouseButton.DoubleClick;
                _pendingLeftClickPos = mouseButton.Position;
                _pendingLeftClickScale = activeScale;
                GetViewport().SetInputAsHandled();
                return;
            }

            if (activeScale == MapScale.City)
            {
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

        if (@event is InputEventMouseMotion mouseMotion)
        {
            if (_hasPendingLeftClick)
            {
                if ((mouseMotion.ButtonMask & MouseButtonMask.Right) != 0)
                {
                    _chordPanJustUsed = true;
                    _hasPendingLeftClick = false;
                    _pendingLeftDoubleClick = false;
                    CancelMovePathDrag();
                    return;
                }

                if (mouseMotion.Position.DistanceTo(_pendingLeftClickPos) > 8.0f)
                {
                    _hasPendingLeftClick = false;
                    _pendingLeftDoubleClick = false;
                }
            }

            if (_isDraggingMovePath)
            {
                if ((mouseMotion.ButtonMask & MouseButtonMask.Left) != 0)
                {
                    _chordPanJustUsed = true;
                    CancelMovePathDrag();
                    return;
                }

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

        if (TryHandleUndoRedoShortcut(keyEvent))
        {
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

        HandleWorldKey(keyEvent);
    }

    private void HandleWorldKey(InputEventKey keyEvent)
    {
        if (keyEvent.Unicode == '?')
        {
            _hud.ToggleInspectorHelp();
            GetViewport().SetInputAsHandled();
            return;
        }

        switch (keyEvent.Keycode)
        {
            case Key.Tab:
                _cameraRig.ToggleViewMode();
                GetViewport().SetInputAsHandled();
                break;

            case Key.G:
                ToggleGridVisibility();
                GetViewport().SetInputAsHandled();
                break;

            case Key.H:
            case Key.Question:
                _hud.ToggleInspectorHelp();
                GetViewport().SetInputAsHandled();
                break;

#if DEBUG
            case Key.O:
                ToggleFogVisibility();
                GetViewport().SetInputAsHandled();
                break;

            case Key.F12:
                ToggleDeveloperToolsFromAction();
                GetViewport().SetInputAsHandled();
                break;
#endif

            case Key.V:
                if (_cameraRig.ActiveScale == MapScale.StarSystem)
                {
                    ToggleOrbitsVisibility();
                    GetViewport().SetInputAsHandled();
                }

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
                else if (_cameraRig.ActiveScale is MapScale.StarSystem or MapScale.Galaxy)
                {
                    TryDeploySensorBuoyFromAction();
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
                    ResolveSelectedPlanetUnit() is { Kind: UnitKind.RoadBuilder or UnitKind.ExplorerShip })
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

            case Key.Y:
                if (_cameraRig.ActiveScale == MapScale.Planet &&
                    !keyEvent.CtrlPressed &&
                    !keyEvent.AltPressed &&
                    !keyEvent.MetaPressed)
                {
                    ToggleYieldOverlayFromAction();
                    GetViewport().SetInputAsHandled();
                }

                break;

#if DEBUG
            case Key.T:
                if (!keyEvent.CtrlPressed && !keyEvent.AltPressed && !keyEvent.MetaPressed)
                {
                    ToggleFigureToolboxFromAction();
                    GetViewport().SetInputAsHandled();
                }

                break;
#endif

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
                if (GetViewport().GuiGetFocusOwner() is null)
                {
                    EndTurnFromAction();
                    GetViewport().SetInputAsHandled();
                }

                break;

#if DEBUG
            case Key.N:
                RegenerateNewSeed();
                GetViewport().SetInputAsHandled();
                break;
#endif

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

            case Key.Key4:
                TryLaunchSensorBuoyFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.Key5:
                TryLaunchMiningVesselFromAction();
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
#if DEBUG
                if (_figureToolbox.IsOpen)
                {
                    _figureToolbox.Close();
                }
                else if (_developerTools.IsOpen)
                {
                    _developerTools.Close();
                    _hud.SetDeveloperToolsOpen(false);
                }
                else
                {
                    OpenPauseMenuAndLockCamera();
                }
#else
                OpenPauseMenuAndLockCamera();
#endif

                GetViewport().SetInputAsHandled();
                break;

            default:
                if (_cameraRig.ActiveScale == MapScale.City && TryMapCityBuildToolKey(keyEventCode: keyEvent.Keycode, out CityBuildTool mappedTool))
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
            bool attacked = ExecuteUndoableCommand(
                new PlanetUnitActionCommand(_sceneBuilder.Session, attackerId, UnitActionKind.Attack, clickedCoord),
                () =>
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
                });
            if (attacked)
            {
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
            PlayUnitSelectCue();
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
        CancelMovePathDrag();

        HexCoord targetCoord;
        if (_sceneBuilder.TryPickSpaceUnit3DSphere(activeScale, _cameraRig.Camera, screenPosition, _selectedSpaceUnitId, out SpaceUnitState? directSphereUnit) &&
            directSphereUnit is not null)
        {
            _selectedSpaceUnitId = directSphereUnit.Id;
            targetCoord = directSphereUnit.Position;
            PlayUnitSelectCue();
        }
        else if (!_sceneBuilder.IsSpaceClickOccludedByBody(activeScale, _cameraRig.Camera, screenPosition) &&
                 _sceneBuilder.TryPickSpaceHex(activeScale, _cameraRig.Camera, screenPosition, out HexCoord physicalCoord, preferBodySpheres: false) &&
                 _sceneBuilder.TryPickSpaceUnitAt(activeScale, physicalCoord, _selectedSpaceUnitId, out SpaceUnitState? directUnit, allowFootprintFallback: false) &&
                 directUnit is not null)
        {
            _selectedSpaceUnitId = directUnit.Id;
            targetCoord = directUnit.Position;
            PlayUnitSelectCue();
        }
        else if (!_sceneBuilder.TryPickSpaceHex(activeScale, _cameraRig.Camera, screenPosition, out HexCoord clickedCoord, preferBodySpheres: true))
        {
            return;
        }
        else if (!_sceneBuilder.IsSpaceClickOccludedByBody(activeScale, _cameraRig.Camera, screenPosition) &&
                 _sceneBuilder.TryPickSpaceUnitAt(activeScale, clickedCoord, _selectedSpaceUnitId, out SpaceUnitState? pickedUnit) &&
                 pickedUnit is not null)
        {
            _selectedSpaceUnitId = pickedUnit.Id;
            targetCoord = pickedUnit.Position;
            PlayUnitSelectCue();
        }
        else
        {
            _selectedSpaceUnitId = null;
            targetCoord = clickedCoord;
        }

        if (activeScale == MapScale.StarSystem)
        {
            _starSystemSelectedCoord = targetCoord;
        }
        else if (activeScale == MapScale.Galaxy)
        {
            _galaxySelectedCoord = targetCoord;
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
        if (_activeCityTool == CityBuildTool.Inspect)
        {
            _ = _sceneBuilder.TryApplyCityTool(CityBuildTool.Inspect, clickedCoord, out _cityStatusMessage);
        }
        else if (_sceneBuilder.TryCreateCityEditCommand(
                     _activeCityTool,
                     clickedCoord,
                     out CityEditCommand? cityCommand,
                     out string successMessage,
                     out string failureMessage) &&
                 cityCommand is not null)
        {
            bool applied = ExecuteUndoableCommand(cityCommand, () =>
            {
                _cityStatusMessage = successMessage;
                if (IsUniqueLandmarkTool(_activeCityTool))
                {
                    _activeCityTool = CityBuildTool.Inspect;
                }
            });
            if (!applied)
            {
                _cityStatusMessage = failureMessage;
            }
        }
        else
        {
            _ = _sceneBuilder.TryApplyCityTool(_activeCityTool, clickedCoord, out _cityStatusMessage);
        }

        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private static bool TryMapCityBuildToolKey(Key keyEventCode, out CityBuildTool tool)
    {
        CityBuildTool? mapped = keyEventCode switch
        {
            Key.V => CityBuildTool.Inspect,
            Key.Key4 => CityBuildTool.Road,
            Key.Key5 => CityBuildTool.Residential,
            Key.Key6 => CityBuildTool.Commercial,
            Key.Key7 => CityBuildTool.Industrial,
            Key.Key8 => CityBuildTool.Granary,
            Key.M => CityBuildTool.Marketplace,
            Key.K => CityBuildTool.Barracks,
            Key.Y => CityBuildTool.University,
            Key.Key9 => CityBuildTool.PowerPlant,
            Key.P => CityBuildTool.Spaceport,
            Key.X => CityBuildTool.Demolish,
            _ => null,
        };
        tool = mapped ?? default;
        return mapped.HasValue;
    }

    private static bool TryMapLedgerTab(Key keycode, out LedgerTabKind tab)
    {
        LedgerTabKind? mapped = keycode switch
        {
            Key.F1 => LedgerTabKind.Overview,
            Key.F2 => LedgerTabKind.Economy,
            Key.F3 => LedgerTabKind.Sites,
            Key.F4 => LedgerTabKind.Borders,
            Key.F5 => LedgerTabKind.Diplomacy,
            Key.F6 => LedgerTabKind.Trees,
            Key.F7 => LedgerTabKind.Rankings,
            _ => null,
        };
        tab = mapped ?? default;
        return mapped.HasValue;
    }
}
