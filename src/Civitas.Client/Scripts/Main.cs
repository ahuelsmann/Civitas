using System.Buffers.Binary;
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Root Godot scene controller assembling the A+B Hybrid 3D hex layers, multi-scale camera rig,
/// ACES lighting, interactive Settler -> Pioneer Camp -> City gameplay, and F1 Command Ledger overlay.
/// </summary>
public partial class Main : Node3D
{
    private WorldMapSceneBuilder _sceneBuilder = null!;
    private MultiScaleCameraRig _cameraRig = null!;
    private CommandLedgerHud _hud = null!;
    private SpaceOperationsHud _spaceHud = null!;
    private Godot.Environment _worldEnvironment = null!;
    private DirectionalLight3D _sunLight = null!;
    private DirectionalLight3D _fillLight = null!;

    private Node3D _planetLayer = null!;
    private Node3D _starSystemLayer = null!;
    private Node3D _galaxyLayer = null!;
    private Node3D _cityLayer = null!;

    private const float Strategic2DAltitudeThreshold = 34.0f;

    private WorldSeed _activeSeed = CreateRandomStartupSeed();
    private bool _isGridVisible;
    private bool _isSymbolic2DMode;
    private VisualSkin3DId _activeVisualSkin = VisualSkin3DId.OrganicAtlas;
    private HexCoord? _selectedCoord;
    private bool _isSettlerSelected;
    private int? _selectedPlanetUnitId;
    private int? _pendingAttackUnitId;
    private string? _unitActionStatusMessage;
    private int? _selectedSpaceUnitId;
    private CityBuildTool _activeCityTool = CityBuildTool.Inspect;
    private HexCoord? _citySelectedCoord;
    private string? _cityStatusMessage;
    private bool _isDraggingMovePath;
    private HexCoord? _dragHoveredCoord;
    private int _dragPreviewMovementPoints = -1;
    private HexCoord _dragPreviewStartCoord;
    private HexPathResult _dragPreviewPath = HexPathResult.Unreachable;
    private double _elapsedSeconds;
    private EconomySnapshot _cachedEconomy;

    public override void _Ready()
    {
        SetupLightingAndEnvironment();

        _sceneBuilder = new WorldMapSceneBuilder(_activeSeed);
        _sceneBuilder.SetVisualSkin(_activeVisualSkin);
        BuildAndAttachWorldLayers();
        _cachedEconomy = _sceneBuilder.ComputeEconomy();

        _hud = new CommandLedgerHud { Name = "CommandLedgerHud" };
        _hud.Initialize(new HudCallbacks(
            JumpToScale: scale => _cameraRig.JumpToScale(scale),
            Settle: TrySettleFromAction,
            UpgradeCamp: TryUpgradeFromAction,
            RegenerateSeed: RegenerateNewSeed,
            ToggleGrid: ToggleGridVisibility,
            ToggleFog: ToggleFogVisibility,
            ToggleViewMode: () => _cameraRig.ToggleViewMode(),
            Toggle2DSkin: Toggle2DSkin,
            ToggleVisualSkin: ToggleVisualSkin,
            CycleTimeOfDay: CycleTimeOfDayFromAction,
            EndTurn: EndTurnFromAction,
            OpenOrSwitchLedger: tab => HandleLedgerTabAction(tab, toggleIfSame: false),
            CloseLedger: CloseLedgerAndUnlockCamera,
            UnlockProgressionNode: TryUnlockProgressionNodeFromAction,
            SelectCityTool: SelectCityToolFromAction,
            EstablishSpecializedSite: TryEstablishSpecializedSiteFromAction,
            ExecuteUnitAction: TryExecuteUnitActionFromAction,
            RecruitUnit: TryRecruitUnitFromAction));
        AddChild(_hud);

        _spaceHud = new SpaceOperationsHud { Name = "SpaceOperationsHud" };
        _spaceHud.Initialize(new SpaceHudCallbacks(
            BuildSpaceport: TryBuildSpaceportFromAction,
            LaunchProbe: TryLaunchProbeFromAction,
            LaunchColonyShip: TryLaunchColonyShipFromAction,
            ToggleAutoExplore: TryToggleAutoExploreFromAction,
            LandColonyShip: TryLandColonyShipFromAction,
            TransitJumpGate: TryTransitJumpGateFromAction,
            SwitchToPlanet: SwitchToPlanetFromAction,
            SwitchToHomeSystem: SwitchToHomeSystemFromAction));
        AddChild(_spaceHud);

        _cameraRig = new MultiScaleCameraRig { Name = "MultiScaleCameraRig" };
        AddChild(_cameraRig);
        _cameraRig.Initialize(
            _sceneBuilder.GetWorldCenter,
            OnScaleChanged,
            _sceneBuilder.GetPlanetFocusCenter,
            ShouldSuppressRightOrbit,
            _sceneBuilder.GetCityFocusCenter,
            () => _sceneBuilder.HasAnySettlement,
            () => _sceneBuilder.PlanetWrapPeriodX,
            _sceneBuilder.GetStarSystemFocusCenter);

        _isSymbolic2DMode = ShouldUseSymbolic2DMode();
        _sceneBuilder.SetSymbolic2DMode(_isSymbolic2DMode, _selectedCoord, _isSettlerSelected, _selectedSpaceUnitId, _citySelectedCoord, _selectedPlanetUnitId);

        string[] userArgs = OS.GetCmdlineUserArgs();
        if (Array.Exists(userArgs, static arg => string.Equals(arg, "--fog-off", StringComparison.OrdinalIgnoreCase)))
        {
            _sceneBuilder.SetFogEnabled(false, _selectedCoord, _isSettlerSelected, _selectedSpaceUnitId, _selectedPlanetUnitId);
        }

        if (TryResolveCliScale(userArgs, out MapScale requestedScale) &&
            (requestedScale != MapScale.City || _sceneBuilder.HasAnySettlement))
        {
            _cameraRig.JumpToScale(requestedScale);
        }

        GD.Print($"Civitas Godot 4.7.2 client initialized (Seed: {_activeSeed}).");
    }

    public override void _ExitTree()
    {
        _sceneBuilder?.Dispose();
    }

    public override void _Process(double delta)
    {
        _elapsedSeconds += delta;
        MapScale activeScale = _cameraRig.ActiveScale;
        PlanetaryUnitState? selectedPlanetUnit = ResolveSelectedPlanetUnit();
        bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
        bool hasSelectedPlanetUnit = selectedPlanetUnit is not null;
        bool hasSelectedSpaceUnit = activeScale != MapScale.Planet && ResolveSelectedSpaceUnit(activeScale) is not null;
        bool anyUnitSelected = activeScale == MapScale.Planet ? (hasSelectedPlanetUnit || settlerSelectedAlive) : hasSelectedSpaceUnit;

        bool symbolic2D = ShouldUseSymbolic2DMode();
        if (symbolic2D != _isSymbolic2DMode)
        {
            _isSymbolic2DMode = symbolic2D;
            _sceneBuilder.SetSymbolic2DMode(_isSymbolic2DMode, _selectedCoord, settlerSelectedAlive, _selectedSpaceUnitId, _citySelectedCoord, _selectedPlanetUnitId);
            if (_isDraggingMovePath)
            {
                UpdateMovePathDragPreview(GetViewport().GetMousePosition(), forceRecompute: true);
            }
        }

        _sceneBuilder.UpdateSelectionVisualPulse(_elapsedSeconds, anyUnitSelected);
        _sceneBuilder.UpdateSpaceVisuals(delta, _elapsedSeconds, activeScale);
        _sceneBuilder.UpdateDayNightAndWeather(delta, activeScale, _sunLight, _fillLight, _worldEnvironment);

        if (_isDraggingMovePath)
        {
            if ((Input.GetMouseButtonMask() & MouseButtonMask.Right) == 0 ||
                _hud.IsLedgerOpen ||
                !anyUnitSelected)
            {
                CancelMovePathDrag();
            }
            else
            {
                UpdateMovePathDragPreview(GetViewport().GetMousePosition());
            }
        }

        _hud.UpdateStatus(
            _activeSeed,
            activeScale,
            _cameraRig.ViewMode,
            _sceneBuilder.Session,
            _sceneBuilder.PlanetBorderGrid,
            _cachedEconomy,
            _isGridVisible,
            _activeVisualSkin,
            activeScale == MapScale.Planet && _sceneBuilder.CanUpgradeAnyCamp(_selectedCoord),
            _selectedCoord,
            settlerSelectedAlive,
            _selectedPlanetUnitId,
            _unitActionStatusMessage,
            _sceneBuilder.ActiveCityMap,
            _activeCityTool,
            _citySelectedCoord,
            _cityStatusMessage,
            _sceneBuilder.Active2DSkin,
            _sceneBuilder.IsFogEnabled,
            _sceneBuilder.DayNightWeather.Mode);

        _spaceHud.UpdateState(
            _sceneBuilder.Campaign,
            activeScale,
            _selectedSpaceUnitId,
            _hud.IsLedgerOpen);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        MapScale activeScale = _cameraRig.ActiveScale;
        if (@event is InputEventMouseButton mouseButton && !_hud.IsLedgerOpen)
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

        if (TryMapLedgerTab(keyEvent.Keycode, out LedgerTab hotkeyTab))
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

            case Key.O:
                ToggleFogVisibility();
                GetViewport().SetInputAsHandled();
                break;

            case Key.H:
                Toggle2DSkin();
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

            case Key.Space:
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
                GetTree().Quit();
                GetViewport().SetInputAsHandled();
                break;

            default:
                if (_cameraRig.ActiveScale == MapScale.City && TryMapCityBuildToolKey(keyEvent.Keycode, out CityBuildTool mappedTool))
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

    private PlanetaryUnitState? ResolveSelectedPlanetUnit()
    {
        if (!_selectedPlanetUnitId.HasValue)
        {
            return null;
        }

        if (_sceneBuilder.Session.TryGetUnit(_selectedPlanetUnitId.Value, out PlanetaryUnitState? unit) &&
            unit.IsAlive &&
            string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
        {
            return unit;
        }

        return null;
    }

    private SpaceUnitState? ResolveSelectedSpaceUnit(MapScale activeScale)
    {
        if (!_selectedSpaceUnitId.HasValue)
        {
            return null;
        }

        return activeScale switch
        {
            MapScale.StarSystem => _sceneBuilder.StarSystemSession.TryGetUnit(_selectedSpaceUnitId.Value, out SpaceUnitState? su) ? su : null,
            MapScale.Galaxy => _sceneBuilder.GalaxySession.TryGetUnit(_selectedSpaceUnitId.Value, out SpaceUnitState? gu) ? gu : null,
            _ => null,
        };
    }

    private bool ShouldUseSymbolic2DMode() =>
        _cameraRig.ViewMode == CameraViewMode.TopDown2D ||
        (_cameraRig.ActiveScale == MapScale.Planet && _cameraRig.OrthoSize >= Strategic2DAltitudeThreshold);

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

    private void RegenerateNewSeed()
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
        _activeSeed = new WorldSeed(WorldSeed.SplitMix64(_activeSeed.Value));
        _sceneBuilder.Regenerate(_activeSeed);

        RemoveChild(_cityLayer);
        _cityLayer.QueueFree();
        RemoveChild(_planetLayer);
        _planetLayer.QueueFree();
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
        _sceneBuilder.SetSymbolic2DMode(_isSymbolic2DMode, _selectedCoord, _isSettlerSelected, _selectedSpaceUnitId, _citySelectedCoord, _selectedPlanetUnitId);

        RefreshOpenLedger(activeScale);
    }

    private void BuildAndAttachWorldLayers()
    {
        _selectedCoord = _sceneBuilder.Session.Settler.Position;
        _selectedPlanetUnitId = _sceneBuilder.Session.Units.Count > 0 ? _sceneBuilder.Session.Units[0].Id : null;
        _isSettlerSelected = _selectedPlanetUnitId.HasValue && _sceneBuilder.Session.Settler.IsAlive;

        RebuildWorldLayerNodes();
    }

    private void RebuildWorldLayerNodes()
    {
        _cityLayer = _sceneBuilder.BuildCityLayer(_citySelectedCoord);
        _planetLayer = _sceneBuilder.BuildPlanetLayer(_selectedCoord, _isSettlerSelected, _selectedPlanetUnitId);
        _starSystemLayer = _sceneBuilder.BuildStarSystemLayer(_selectedCoord, _selectedSpaceUnitId);
        _galaxyLayer = _sceneBuilder.BuildGalaxyLayer(_selectedCoord, _selectedSpaceUnitId);
        _sceneBuilder.SetGridVisible(_isGridVisible);

        _starSystemLayer.Position = _sceneBuilder.GetLayerOffset(MapScale.StarSystem);
        _starSystemLayer.Scale = Vector3.One * WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.StarSystem);
        _galaxyLayer.Position = _sceneBuilder.GetLayerOffset(MapScale.Galaxy);
        _galaxyLayer.Scale = Vector3.One * WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.Galaxy);

        MapScale currentScale = _cameraRig?.ActiveScale ?? MapScale.Planet;
        _cityLayer.Visible = currentScale == MapScale.City;
        _planetLayer.Visible = currentScale == MapScale.Planet;
        _starSystemLayer.Visible = currentScale == MapScale.StarSystem;
        _galaxyLayer.Visible = currentScale == MapScale.Galaxy;

        AddChild(_cityLayer);
        AddChild(_planetLayer);
        AddChild(_starSystemLayer);
        AddChild(_galaxyLayer);
    }

    private void RebuildActivePlanetLayer()
    {
        RemoveChild(_planetLayer);
        _planetLayer.QueueFree();
        _planetLayer = _sceneBuilder.BuildPlanetLayer(_selectedCoord, _isSettlerSelected, _selectedPlanetUnitId);
        _planetLayer.Visible = _cameraRig.ActiveScale == MapScale.Planet;
        AddChild(_planetLayer);
        _sceneBuilder.SetGridVisible(_isGridVisible);
    }

    private void RefreshHudAndWorld()
    {
        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _sceneBuilder.RefreshPlanetDynamicVisuals(_selectedCoord, _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive, _selectedPlanetUnitId);
        _sceneBuilder.RefreshStarSystemDynamicVisuals(_selectedCoord, _cameraRig.ActiveScale == MapScale.StarSystem ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshGalaxyDynamicVisuals(_selectedCoord, _cameraRig.ActiveScale == MapScale.Galaxy ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        RefreshOpenLedger(_cameraRig.ActiveScale);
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

    private void SelectCityToolFromAction(CityBuildTool tool)
    {
        if (TryGetLandmarkForTool(tool, out CityLandmarkKind landmark) &&
            _sceneBuilder.ActiveCityMap is { } cityMap &&
            cityMap.HasLandmark(landmark))
        {
            _cityStatusMessage = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{landmark.GetDisplayName()} is already built in this city.");
            return;
        }

        _activeCityTool = tool;
        _cityStatusMessage = tool switch
        {
            CityBuildTool.Inspect => "Inspect mode: click any city hex.",
            CityBuildTool.Demolish => "Selected Clear tool — click a road, zone, or landmark to clear.",
            _ => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Selected {tool} tool — click an open hex."),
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

    private static bool TryMapCityBuildToolKey(Key keycode, out CityBuildTool tool)
    {
        switch (keycode)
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
                System.Globalization.CultureInfo.InvariantCulture,
                $"Recruited {recruited.Spec.DisplayName} at ({recruited.Position.ToOffset().Column}, {recruited.Position.ToOffset().Row}).");
            RefreshHudAndWorld();
        }
        else
        {
            _unitActionStatusMessage = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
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

        foreach (Civitas.Core.Sites.SpecializedSiteState site in _sceneBuilder.Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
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
            _selectedCoord = probe.Position;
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
            _selectedCoord = ship.Position;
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
            _selectedCoord = galUnit.Position;
            _cameraRig.JumpToScale(MapScale.Galaxy);
            RefreshHudAndWorld();
        }
        else if (activeScale == MapScale.Galaxy &&
                 _sceneBuilder.Campaign.TryEnterStarSystemFromGalaxy(_selectedSpaceUnitId.Value, out SpaceUnitState? sysUnit) &&
                 sysUnit is not null)
        {
            _selectedSpaceUnitId = sysUnit.Id;
            _selectedCoord = sysUnit.Position;
            RebuildActivePlanetLayer();
            _cameraRig.JumpToScale(MapScale.StarSystem);
            RefreshHudAndWorld();
        }
    }

    private void SwitchToPlanetFromAction(HexCoord systemPlanetCoord)
    {
        if (!_sceneBuilder.Campaign.TrySwitchPlanet(systemPlanetCoord))
        {
            return;
        }

        CancelMovePathDrag();
        _sceneBuilder.ClearActiveCitySelection();
        _citySelectedCoord = null;
        _cityStatusMessage = null;
        _selectedSpaceUnitId = null;
        _selectedPlanetUnitId = _sceneBuilder.Session.Units.Count > 0 ? _sceneBuilder.Session.Units[0].Id : null;
        _isSettlerSelected = _selectedPlanetUnitId.HasValue && _sceneBuilder.Session.Settler.IsAlive;
        _selectedCoord = _sceneBuilder.Session.Settler.Position;
        RebuildActivePlanetLayer();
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
        RebuildActivePlanetLayer();
        RefreshHudAndWorld();
    }

    private void EndTurnFromAction()
    {
        _sceneBuilder.AdvanceTurn();
        if (_isDraggingMovePath)
        {
            UpdateMovePathDragPreview(GetViewport().GetMousePosition(), forceRecompute: true);
        }

        RefreshHudAndWorld();
    }

    private void ToggleGridVisibility()
    {
        _isGridVisible = !_isGridVisible;
        _sceneBuilder.SetGridVisible(_isGridVisible);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void ToggleFogVisibility()
    {
        bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
        _sceneBuilder.SetFogEnabled(
            !_sceneBuilder.IsFogEnabled,
            _selectedCoord,
            settlerSelectedAlive,
            _selectedSpaceUnitId,
            _selectedPlanetUnitId);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private static bool TryResolveCliScale(string[] userArgs, out MapScale scale)
    {
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--scale=", StringComparison.OrdinalIgnoreCase))
            {
                string value = arg["--scale=".Length..].Trim();
                if (string.Equals(value, "starsystem", StringComparison.OrdinalIgnoreCase))
                {
                    scale = MapScale.StarSystem;
                    return true;
                }

                if (string.Equals(value, "galaxy", StringComparison.OrdinalIgnoreCase))
                {
                    scale = MapScale.Galaxy;
                    return true;
                }

                if (string.Equals(value, "planet", StringComparison.OrdinalIgnoreCase))
                {
                    scale = MapScale.Planet;
                    return true;
                }

                if (string.Equals(value, "city", StringComparison.OrdinalIgnoreCase))
                {
                    scale = MapScale.City;
                    return true;
                }
            }
        }

        scale = MapScale.Planet;
        return false;
    }

    private static WorldSeed CreateRandomStartupSeed()
    {
        Span<byte> bytes = stackalloc byte[8];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        ulong value = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        return new WorldSeed(value == 0UL ? WorldSeed.Default.Value : value);
    }

    private void Toggle2DSkin()
    {
        VisualSkin2DId nextSkin = _sceneBuilder.Active2DSkin == VisualSkin2DId.IllustratedFigures
            ? VisualSkin2DId.SymbolicBadges
            : VisualSkin2DId.IllustratedFigures;
        bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
        _sceneBuilder.Set2DSkin(
            nextSkin,
            _selectedCoord,
            settlerSelectedAlive,
            _selectedSpaceUnitId,
            _citySelectedCoord,
            _selectedPlanetUnitId);
    }

    private void CycleTimeOfDayFromAction()
    {
        _sceneBuilder.CycleTimeOfDay();
        _sceneBuilder.UpdateDayNightAndWeather(0.0, _cameraRig.ActiveScale, _sunLight, _fillLight, _worldEnvironment);
    }

    private void ToggleVisualSkin()
    {
        _activeVisualSkin = CivitasVisualSkinCatalog.Toggle(_activeVisualSkin);
        _sceneBuilder.SetVisualSkin(_activeVisualSkin);

        RemoveChild(_cityLayer);
        _cityLayer.QueueFree();
        RemoveChild(_planetLayer);
        _planetLayer.QueueFree();
        RemoveChild(_starSystemLayer);
        _starSystemLayer.QueueFree();
        RemoveChild(_galaxyLayer);
        _galaxyLayer.QueueFree();

        RebuildWorldLayerNodes();
        bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
        _sceneBuilder.SetSymbolic2DMode(_isSymbolic2DMode, _selectedCoord, settlerSelectedAlive, _selectedSpaceUnitId, _citySelectedCoord, _selectedPlanetUnitId);
        ApplySkinEnvironmentAndLighting(_cameraRig.ActiveScale);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void HandleLedgerTabAction(LedgerTab tab, bool toggleIfSame)
    {
        CancelMovePathDrag();

        if (toggleIfSame && _hud.IsLedgerOpen && _hud.ActiveLedgerTab == tab)
        {
            CloseLedgerAndUnlockCamera();
            return;
        }

        MapScale activeScale = _cameraRig.ActiveScale;
        _hud.OpenOrSwitchLedger(
            tab,
            _sceneBuilder.BuildLedgerEntries(tab, activeScale, _isGridVisible, _selectedCoord),
            activeScale,
            _sceneBuilder.Session.Progression);
        _cameraRig.SetNavigationLocked(true);
    }

    private void CloseLedgerAndUnlockCamera()
    {
        _hud.CloseLedger();
        _cameraRig.SetNavigationLocked(false);
    }

    private void RefreshOpenLedger(MapScale activeScale)
    {
        if (!_hud.IsLedgerOpen)
        {
            return;
        }

        _hud.RefreshLedgerIfOpen(
            _sceneBuilder.BuildLedgerEntries(_hud.ActiveLedgerTab, activeScale, _isGridVisible, _selectedCoord),
            activeScale,
            _sceneBuilder.Session.Progression);
    }

    private void OnScaleChanged(MapScale activeScale)
    {
        CancelMovePathDrag();

        if (activeScale == MapScale.City && _sceneBuilder.TrySelectActiveCity(_selectedCoord))
        {
            _citySelectedCoord ??= _sceneBuilder.ActiveCityMap?.TownHallCoord;
            _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        }

        _cityLayer.Visible = activeScale == MapScale.City;
        _planetLayer.Visible = activeScale == MapScale.Planet;
        _starSystemLayer.Visible = activeScale == MapScale.StarSystem;
        _galaxyLayer.Visible = activeScale == MapScale.Galaxy;

        ApplySkinEnvironmentAndLighting(activeScale);

        if (activeScale == MapScale.StarSystem)
        {
            _sceneBuilder.RefreshStarSystemDynamicVisuals(_selectedCoord, _selectedSpaceUnitId);
        }
        else if (activeScale == MapScale.Galaxy)
        {
            _sceneBuilder.RefreshGalaxyDynamicVisuals(_selectedCoord, _selectedSpaceUnitId);
        }

        RefreshOpenLedger(activeScale);
    }

    private static bool TryMapLedgerTab(Key keycode, out LedgerTab tab)
    {
        switch (keycode)
        {
            case Key.F1:
                tab = LedgerTab.Overview;
                return true;
            case Key.F2:
                tab = LedgerTab.Economy;
                return true;
            case Key.F3:
                tab = LedgerTab.Sites;
                return true;
            case Key.F4:
                tab = LedgerTab.Borders;
                return true;
            case Key.F5:
                tab = LedgerTab.Diplomacy;
                return true;
            case Key.F6:
                tab = LedgerTab.Trees;
                return true;
            case Key.F7:
                tab = LedgerTab.Rankings;
                return true;
            default:
                tab = default;
                return false;
        }
    }

    private void SetupLightingAndEnvironment()
    {
        VisualSkin3DProfile skin = CivitasVisualSkinCatalog.GetProfile(_activeVisualSkin);

        _sunLight = new DirectionalLight3D
        {
            Name = "SunLight",
            LightColor = skin.SunLightColor,
            LightEnergy = skin.SunLightEnergy,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            ShadowBias = 0.03f,
            ShadowOpacity = 0.32f,
            ShadowBlur = 2.5f,
            RotationDegrees = skin.SunRotationDegrees,
        };
        AddChild(_sunLight);

        _fillLight = new DirectionalLight3D
        {
            Name = "SkyFillLight",
            LightColor = skin.FillLightColor,
            LightEnergy = skin.FillLightEnergy,
            ShadowEnabled = false,
            RotationDegrees = new Vector3(-35.0f, -145.0f, 0.0f),
        };
        AddChild(_fillLight);

        _worldEnvironment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = skin.PlanetBackgroundColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = skin.AmbientColorPlanet,
            AmbientLightEnergy = skin.AmbientEnergyPlanet,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = skin.TonemapExposure,
            AdjustmentEnabled = true,
            AdjustmentBrightness = skin.AdjustmentBrightness,
            AdjustmentContrast = skin.AdjustmentContrast,
            AdjustmentSaturation = skin.AdjustmentSaturation,
            GlowEnabled = true,
            GlowIntensity = skin.GlowIntensity,
            GlowBloom = skin.GlowBloom,
            GlowHdrThreshold = skin.GlowHdrThreshold,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
        };

        var worldEnv = new WorldEnvironment
        {
            Name = "WorldEnvironment",
            Environment = _worldEnvironment,
        };
        AddChild(worldEnv);
    }

    private void ApplySkinEnvironmentAndLighting(MapScale activeScale)
    {
        VisualSkin3DProfile skin = CivitasVisualSkinCatalog.GetProfile(_activeVisualSkin);

        if (_sunLight is not null)
        {
            _sunLight.LightColor = skin.SunLightColor;
            _sunLight.LightEnergy = skin.SunLightEnergy;
            _sunLight.RotationDegrees = skin.SunRotationDegrees;
        }

        if (_fillLight is not null)
        {
            _fillLight.LightColor = skin.FillLightColor;
            _fillLight.LightEnergy = skin.FillLightEnergy;
        }

        if (_worldEnvironment is not null)
        {
            bool isSpace = activeScale is MapScale.StarSystem or MapScale.Galaxy;
            _worldEnvironment.BackgroundColor = isSpace ? skin.SpaceBackgroundColor : skin.PlanetBackgroundColor;
            _worldEnvironment.AmbientLightColor = isSpace ? skin.AmbientColorSpace : skin.AmbientColorPlanet;
            _worldEnvironment.AmbientLightEnergy = isSpace ? skin.AmbientEnergySpace : skin.AmbientEnergyPlanet;
            _worldEnvironment.TonemapExposure = skin.TonemapExposure;
            _worldEnvironment.AdjustmentBrightness = skin.AdjustmentBrightness;
            _worldEnvironment.AdjustmentContrast = skin.AdjustmentContrast;
            _worldEnvironment.AdjustmentSaturation = skin.AdjustmentSaturation;
            _worldEnvironment.GlowIntensity = skin.GlowIntensity;
            _worldEnvironment.GlowBloom = skin.GlowBloom;
            _worldEnvironment.GlowHdrThreshold = skin.GlowHdrThreshold;
        }

        _sceneBuilder?.UpdateDayNightAndWeather(0.0, activeScale, _sunLight, _fillLight, _worldEnvironment);
    }
}
