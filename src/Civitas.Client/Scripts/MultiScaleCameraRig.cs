using Civitas.Application.Presentation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Dual orthographic camera rig supporting free 360° yaw rotation, 90° 2D ↔ 32° 3D pitch toggle,
/// WASD/Arrow/MMB panning, cursor-centered Zoom-to-Mouse, and per-scale semantic zoom with hysteresis
/// across City, Planet, StarSystem, and Galaxy.
/// </summary>
public partial class MultiScaleCameraRig : Node3D
{
    private const float TopDownPitchDegrees = 90.0f;
    private const float IsometricPitchDegrees = 32.0f;
    private const float CameraDistance = 60.0f;
    private const float PanUnitsPerSecond = 1.15f;
    private const float YawDegreesPerSecond = 95.0f;
    private const float MouseRotateSensitivity = 0.28f;
    private const float BlendSpeed = 10.0f;
    private const float ZoomInFactor = 0.88f;
    private const float RayNormalEpsilon = 1e-4f;

    private const float CityMinOrthoSize = 2.2f;
    private const float CityDefaultOrthoSize = 10.0f;
    private const float CityMaxOrthoSize = 40.0f;
    private const float CityExitToPlanetTargetMaxOrthoSize = 44.0f;
    private const float CityToPlanetLandingOrthoSize = 3.20f;

    private const float PlanetMinOrthoSize = 3.0f;
    private const float PlanetDefaultOrthoSize = 13.0f;
    private const float PlanetMaxOrthoSize = 192.0f;
    private const float PlanetEnterCityTargetMinOrthoSize = 2.6f;
    private const float PlanetEnterCityThresholdOrthoSize = 2.9f;
    private const float PlanetToCityLandingOrthoSize = 36.5f;
    private const float PlanetExitToStarSystemTargetMaxOrthoSize = 208.0f;
    private const float PlanetToStarSystemLandingOrthoSize = 5.75f;

    // StarSystem comfortable range: 5.5..114.0; zooming <= 5.2 (target clamp 4.8) transitions to Planet.
    private const float StarSystemMinOrthoSize = 5.5f;
    private const float StarSystemDefaultOrthoSize = 42.0f;
    private const float StarSystemMaxOrthoSize = 114.0f;
    private const float StarSystemEnterPlanetTargetMinOrthoSize = 4.8f;
    private const float StarSystemEnterPlanetThresholdOrthoSize = 5.2f;
    private const float StarSystemToPlanetLandingOrthoSize = 172.0f;
    private const float StarSystemExitToGalaxyTargetMaxOrthoSize = 126.0f;
    private const float StarSystemToGalaxyLandingOrthoSize = 9.95f;

    // Galaxy comfortable range: 9.5..260.0; zooming <= 9.0 (target clamp 8.2) transitions to StarSystem.
    private const float GalaxyMinOrthoSize = 9.5f;
    private const float GalaxyDefaultOrthoSize = 112.0f;
    private const float GalaxyMaxOrthoSize = 260.0f;
    private const float GalaxyEnterStarSystemTargetMinOrthoSize = 8.2f;
    private const float GalaxyEnterStarSystemThresholdOrthoSize = 9.0f;
    private const float GalaxyToStarSystemLandingOrthoSize = 104.0f;

    private Camera3D _camera = null!;
    private Func<Vector3> _worldCenterResolver = static () => Vector3.Zero;
    private Func<Vector3>? _planetFocusResolver;
    private Func<Vector3>? _starSystemFocusResolver;
    private Func<Vector3>? _galaxyFocusResolver;
    private Func<Vector3>? _cityFocusResolver;
    private Func<bool>? _canEnterCityResolver;
    private Func<MapScale, Vector2?, Vector3?, bool>? _canDrillDownResolver;
    private Func<MapScale, Vector2?, Vector3?, bool>? _tryExecuteDrillDownResolver;
    private Func<bool>? _suppressRightDragOrbitResolver;
    private Func<float>? _planetWrapPeriodXResolver;
    private Func<MapScale, CameraPanBounds>? _panBoundsResolver;
    private Func<MapScale, Vector3>? _parentScaleFocusResolver;
    private Func<bool>? _isExternalDragActiveResolver;
    private Func<MapScale, bool>? _isPendingTransitionResolver;
    private Action<MapScale>? _onScaleChanged;

    private CameraViewMode _viewMode = CameraViewMode.Isometric25D;
    private MapScale _activeScale = MapScale.Planet;

    private Vector3 _targetPosition;
    private Vector3 _smoothedTargetPosition;
    private Vector2? _lastZoomScreenPosition;
    private Vector3? _lastZoomWorldPosition;
    private Vector3? _recentZoomOutTargetPosition;
    private float _targetYawDegrees;
    private float _currentYawDegrees;
    private float _currentPitchDegrees = IsometricPitchDegrees;
    private float _targetOrthoSize = PlanetDefaultOrthoSize;
    private float _currentOrthoSize = PlanetDefaultOrthoSize;

    private bool _isMiddleDragging;
    private bool _isRightDragging;
    private bool _isChordPanning;
    private bool _suppressOrbitUntilRightRelease;
    private bool _isNavigationLocked;
    private float _zoomSpeedMultiplier = 1.0f;
    private float _panSpeedMultiplier = 1.0f;

    public MapScale ActiveScale => _activeScale;
    public CameraViewMode ViewMode => _viewMode;
    public float YawDegrees => NormalizeDegrees(_currentYawDegrees);
    public float PitchDegrees => _currentPitchDegrees;
    public float OrthoSize => _currentOrthoSize;
    public float ZoomSpeedMultiplier => _zoomSpeedMultiplier;
    public float PanSpeedMultiplier => _panSpeedMultiplier;
    public float GlobalZoomProgress => ComputeGlobalZoomProgress();
    internal Camera3D Camera => _camera;

    internal void Initialize(
        Func<Vector3> worldCenterResolver,
        Action<MapScale> onScaleChanged,
        Func<Vector3>? planetFocusResolver = null,
        Func<bool>? suppressRightDragOrbitResolver = null,
        Func<Vector3>? cityFocusResolver = null,
        Func<bool>? canEnterCityResolver = null,
        Func<float>? planetWrapPeriodXResolver = null,
        Func<Vector3>? starSystemFocusResolver = null,
        Func<MapScale, Vector2?, Vector3?, bool>? canDrillDownResolver = null,
        Func<MapScale, Vector2?, Vector3?, bool>? tryExecuteDrillDownResolver = null,
        Func<Vector3>? galaxyFocusResolver = null,
        Func<MapScale, CameraPanBounds>? panBoundsResolver = null,
        Func<MapScale, Vector3>? parentScaleFocusResolver = null,
        Func<bool>? isExternalDragActiveResolver = null,
        Func<MapScale, bool>? isPendingTransitionResolver = null)
    {
        _worldCenterResolver = worldCenterResolver;
        _planetFocusResolver = planetFocusResolver;
        _starSystemFocusResolver = starSystemFocusResolver;
        _galaxyFocusResolver = galaxyFocusResolver;
        _cityFocusResolver = cityFocusResolver;
        _canEnterCityResolver = canEnterCityResolver;
        _canDrillDownResolver = canDrillDownResolver;
        _tryExecuteDrillDownResolver = tryExecuteDrillDownResolver;
        _suppressRightDragOrbitResolver = suppressRightDragOrbitResolver;
        _planetWrapPeriodXResolver = planetWrapPeriodXResolver;
        _panBoundsResolver = panBoundsResolver;
        _parentScaleFocusResolver = parentScaleFocusResolver;
        _isExternalDragActiveResolver = isExternalDragActiveResolver;
        _isPendingTransitionResolver = isPendingTransitionResolver;
        _onScaleChanged = onScaleChanged;
        TransitionToScale(MapScale.Planet, GetDefaultOrthoSize(MapScale.Planet));
    }

    public override void _Ready()
    {
        _camera = new Camera3D
        {
            Name = "OrthoCamera",
            Projection = Camera3D.ProjectionType.Orthogonal,
            Current = true,
            Near = 0.25f,
            Far = 2000.0f,
            Size = _currentOrthoSize,
        };
        AddChild(_camera);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_isNavigationLocked || (_isExternalDragActiveResolver?.Invoke() ?? false))
        {
            _isMiddleDragging = false;
            _isRightDragging = false;
            _isChordPanning = false;
            _suppressOrbitUntilRightRelease = false;
            return;
        }

        if (@event is InputEventMouseButton mouseButton)
        {
            HandleMouseButton(mouseButton);
        }
        else if (@event is InputEventMouseMotion mouseMotion)
        {
            HandleMouseMotion(mouseMotion);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        MouseButtonMask buttons = Input.GetMouseButtonMask();
        if ((buttons & ChordPanMask) != ChordPanMask)
        {
            _isChordPanning = false;
        }

        if ((buttons & MouseButtonMask.Right) == 0)
        {
            _isRightDragging = false;
            _suppressOrbitUntilRightRelease = false;
        }

        if ((buttons & MouseButtonMask.Middle) == 0)
        {
            _isMiddleDragging = false;
        }

        bool blockNavigation = _isNavigationLocked || (_isExternalDragActiveResolver?.Invoke() ?? false);
        if (blockNavigation)
        {
            _targetPosition = _smoothedTargetPosition;
            _targetOrthoSize = _currentOrthoSize;
            _targetYawDegrees = _currentYawDegrees;
            _lastZoomScreenPosition = null;
            _lastZoomWorldPosition = null;
        }
        else
        {
            UpdateKeyboardControls(dt);
        }

        float blend = 1.0f - MathF.Exp(-BlendSpeed * dt);
        float targetPitch = _viewMode == CameraViewMode.TopDown2D
            ? TopDownPitchDegrees
            : IsometricPitchDegrees;

        _currentPitchDegrees = Mathf.Lerp(_currentPitchDegrees, targetPitch, blend);
        _currentYawDegrees = Mathf.Lerp(_currentYawDegrees, _targetYawDegrees, blend);
        float currentLog = MathF.Log(MathF.Max(0.01f, _currentOrthoSize));
        float targetLog = MathF.Log(MathF.Max(0.01f, _targetOrthoSize));
        float nextOrthoSize = MathF.Exp(Mathf.Lerp(currentLog, targetLog, blend));
        _currentOrthoSize = MathF.Abs(nextOrthoSize - _targetOrthoSize) <= 1e-4f
            ? _targetOrthoSize
            : nextOrthoSize;
        _smoothedTargetPosition = _smoothedTargetPosition.Lerp(_targetPosition, blend);
        ClampTargetsToPanBounds();

        if (!blockNavigation)
        {
            UpdateActiveScaleFromOrthoSize();
        }

        ApplyCameraTransform();
    }

    public void SetNavigationLocked(bool locked)
    {
        _isNavigationLocked = locked;
        if (locked)
        {
            _isMiddleDragging = false;
            _isRightDragging = false;
            _isChordPanning = false;
            _suppressOrbitUntilRightRelease = false;
            _targetOrthoSize = _currentOrthoSize;
            _targetPosition = _smoothedTargetPosition;
        }
    }

    public void ToggleViewMode()
    {
        _viewMode = _viewMode == CameraViewMode.TopDown2D
            ? CameraViewMode.Isometric25D
            : CameraViewMode.TopDown2D;
    }

    public void SetViewMode(CameraViewMode mode, bool immediate = false)
    {
        _viewMode = mode;
        if (immediate)
        {
            _currentPitchDegrees = mode == CameraViewMode.TopDown2D
                ? TopDownPitchDegrees
                : IsometricPitchDegrees;
            ApplyCameraTransform();
        }
    }

    public void SetNavigationSpeeds(float zoomSpeed, float panSpeed)
    {
        _zoomSpeedMultiplier = float.IsFinite(zoomSpeed) ? Math.Clamp(zoomSpeed, 0.5f, 2.5f) : 1.0f;
        _panSpeedMultiplier = float.IsFinite(panSpeed) ? Math.Clamp(panSpeed, 0.5f, 2.5f) : 1.0f;
    }

    public void ResetView()
    {
        // Wrap current yaw to [-180, 180) so Reset always takes the shortest arc back to 0°.
        _currentYawDegrees = NormalizeSignedDegrees(_currentYawDegrees);
        _targetYawDegrees = 0.0f;
        JumpToScale(_activeScale);
    }

    public void JumpToScale(MapScale scale)
    {
        if (scale == MapScale.City && !(_canEnterCityResolver?.Invoke() ?? true))
        {
            return;
        }

        Vector3? focusOverride = ResolveZoomOutParentFocus(_activeScale, scale);
        TransitionToScale(scale, GetDefaultOrthoSize(scale), focusOverride, focusOverride);
    }

    private Vector3? ResolveZoomOutParentFocus(MapScale fromScale, MapScale toScale)
    {
        if (_parentScaleFocusResolver is null)
        {
            return null;
        }

        return ScaleFocusCalculator.ResolveZoomOutParentSource(fromScale, toScale) is { } sourceScale
            ? _parentScaleFocusResolver(sourceScale)
            : null;
    }

    private void TransitionToScale(
        MapScale scale,
        float landingOrthoSize,
        Vector3? focusOverride = null,
        Vector3? zoomOutReturnTarget = null)
    {
        _activeScale = scale;
        _lastZoomScreenPosition = null;
        _lastZoomWorldPosition = null;
        _targetPosition = focusOverride ?? ResolveFocusPosition(scale);
        _recentZoomOutTargetPosition = zoomOutReturnTarget;
        _smoothedTargetPosition = _targetPosition;
        ClampTargetsToPanBounds();
        _targetOrthoSize = landingOrthoSize;
        _currentOrthoSize = landingOrthoSize;
        _onScaleChanged?.Invoke(scale);
        ApplyCameraTransform();
    }

    private Vector3 ResolveFocusPosition(MapScale scale) => scale switch
    {
        MapScale.City => _cityFocusResolver is not null ? _cityFocusResolver() : _worldCenterResolver(),
        MapScale.Planet => _planetFocusResolver is not null ? _planetFocusResolver() : _worldCenterResolver(),
        MapScale.StarSystem => _starSystemFocusResolver is not null ? _starSystemFocusResolver() : _worldCenterResolver(),
        MapScale.Galaxy => _galaxyFocusResolver is not null ? _galaxyFocusResolver() : _worldCenterResolver(),
        _ => _worldCenterResolver(),
    };

    private void ZoomTowardsCursor(Vector2 screenPosition, float zoomFactor)
    {
        bool hasCursorWorld = TryProjectScreenToFocusPlane(screenPosition, out Vector3 cursorWorld);
        if (zoomFactor < 1.0f)
        {
            _lastZoomScreenPosition = screenPosition;
            _lastZoomWorldPosition = hasCursorWorld ? cursorWorld : _targetPosition;
        }
        else if (zoomFactor > 1.0f)
        {
            _recentZoomOutTargetPosition = null;
        }

        float oldTargetOrtho = _targetOrthoSize;
        (float comfortableMin, float comfortableMax) = GetComfortableOrthoBounds(_activeScale);
        float minAllowed = CanDrillDownAt(_activeScale, screenPosition, hasCursorWorld ? cursorWorld : null)
            ? (GetDrillDownBreakTargetOrthoSize(_activeScale) ?? comfortableMin)
            : comfortableMin;
        float maxAllowed = GetExitUpBreakTargetOrthoSize(_activeScale) ?? comfortableMax;
        float newTargetOrtho = float.IsFinite(zoomFactor) && zoomFactor > 0.0f
            ? Math.Clamp(oldTargetOrtho * zoomFactor, minAllowed, maxAllowed)
            : oldTargetOrtho;

        if (oldTargetOrtho <= 0.0f || MathF.Abs(newTargetOrtho - oldTargetOrtho) <= 1e-6f)
        {
            _targetOrthoSize = newTargetOrtho;
            return;
        }

        if (hasCursorWorld)
        {
            // Keep cursorWorld pinned at its current screen pixel as ortho size scales by new/old.
            Vector3 offsetFromTarget = cursorWorld - _targetPosition;
            offsetFromTarget.Y = 0.0f;

            float zoomRatio = newTargetOrtho / oldTargetOrtho;
            Vector3 targetDelta = offsetFromTarget * (1.0f - zoomRatio);

            float maxReasonableStep = (MathF.Max(_currentOrthoSize, newTargetOrtho) * 4.0f) + 10.0f;
            if (float.IsFinite(targetDelta.X) &&
                float.IsFinite(targetDelta.Z) &&
                targetDelta.LengthSquared() <= maxReasonableStep * maxReasonableStep)
            {
                bool shifted = false;
                _targetPosition += targetDelta;
                if (WrapPlanetTargetX())
                {
                    shifted = true;
                }

                ClampTargetsToPanBounds();
                if (shifted)
                {
                    ApplyCameraTransform();
                }
            }
        }

        _targetOrthoSize = newTargetOrtho;
    }

    private bool TryProjectScreenToFocusPlane(Vector2 screenPosition, out Vector3 worldPoint)
    {
        worldPoint = Vector3.Zero;
        if (_camera is null || !_camera.IsInsideTree())
        {
            return false;
        }

        Viewport? viewport = GetViewport();
        if (viewport is not null)
        {
            Rect2 visibleRect = viewport.GetVisibleRect();
            if (visibleRect.Size.X <= 0.0f ||
                visibleRect.Size.Y <= 0.0f ||
                !visibleRect.HasPoint(screenPosition))
            {
                return false;
            }
        }

        Vector3 rayOrigin = _camera.ProjectRayOrigin(screenPosition);
        Vector3 rayNormal = _camera.ProjectRayNormal(screenPosition);
        if (MathF.Abs(rayNormal.Y) <= RayNormalEpsilon)
        {
            return false;
        }

        float planeY = _smoothedTargetPosition.Y;
        float t = (planeY - rayOrigin.Y) / rayNormal.Y;
        if (!float.IsFinite(t) || t < 0.0f)
        {
            return false;
        }

        worldPoint = rayOrigin + (rayNormal * t);
        worldPoint.Y = planeY;
        return float.IsFinite(worldPoint.X) && float.IsFinite(worldPoint.Z);
    }

    private void UpdateActiveScaleFromOrthoSize()
    {
        switch (_activeScale)
        {
            case MapScale.City:
                if (_currentOrthoSize > CityMaxOrthoSize)
                {
                    Vector3? parentFocus = _parentScaleFocusResolver?.Invoke(MapScale.City);
                    TransitionToScale(
                        MapScale.Planet,
                        CityToPlanetLandingOrthoSize,
                        parentFocus,
                        parentFocus);
                }

                break;

            case MapScale.Planet:
                if (_currentOrthoSize <= PlanetEnterCityThresholdOrthoSize)
                {
                    if (TryExecuteContextualDrillDown(MapScale.Planet))
                    {
                        TransitionToScale(MapScale.City, PlanetToCityLandingOrthoSize);
                    }
                    else
                    {
                        ClampToMinFloor(PlanetMinOrthoSize);
                    }
                }
                else if (_currentOrthoSize > PlanetMaxOrthoSize)
                {
                    Vector3? parentFocus = _parentScaleFocusResolver?.Invoke(MapScale.Planet);
                    TransitionToScale(MapScale.StarSystem, PlanetToStarSystemLandingOrthoSize, parentFocus, parentFocus);
                }

                break;

            case MapScale.StarSystem:
                if (_currentOrthoSize <= StarSystemEnterPlanetThresholdOrthoSize)
                {
                    bool accepted = TryExecuteContextualDrillDown(MapScale.StarSystem);
                    if (_activeScale == MapScale.StarSystem)
                    {
                        if (accepted && !(_isPendingTransitionResolver?.Invoke(MapScale.StarSystem) ?? false))
                        {
                            TransitionToScale(MapScale.Planet, StarSystemToPlanetLandingOrthoSize);
                        }
                        else
                        {
                            ClampToMinFloor(StarSystemMinOrthoSize);
                        }
                    }
                }
                else if (_currentOrthoSize > StarSystemMaxOrthoSize)
                {
                    Vector3? parentFocus = _parentScaleFocusResolver?.Invoke(MapScale.StarSystem);
                    TransitionToScale(MapScale.Galaxy, StarSystemToGalaxyLandingOrthoSize, parentFocus, parentFocus);
                }

                break;

            case MapScale.Galaxy:
                if (_currentOrthoSize <= GalaxyEnterStarSystemThresholdOrthoSize)
                {
                    if (TryExecuteContextualDrillDown(MapScale.Galaxy))
                    {
                        TransitionToScale(MapScale.StarSystem, GalaxyToStarSystemLandingOrthoSize);
                    }
                    else
                    {
                        ClampToMinFloor(GalaxyMinOrthoSize);
                    }
                }

                break;
        }
    }

    private bool TryExecuteContextualDrillDown(MapScale scale)
    {
        if (_tryExecuteDrillDownResolver is null)
        {
            return scale != MapScale.Planet || (_canEnterCityResolver?.Invoke() ?? false);
        }

        if (_tryExecuteDrillDownResolver(scale, _lastZoomScreenPosition, _lastZoomWorldPosition))
        {
            return true;
        }

        if (_lastZoomWorldPosition.HasValue &&
            _tryExecuteDrillDownResolver(scale, null, _lastZoomWorldPosition))
        {
            return true;
        }

        return _recentZoomOutTargetPosition.HasValue &&
               _tryExecuteDrillDownResolver(scale, null, _recentZoomOutTargetPosition);
    }

    private void ClampToMinFloor(float minOrtho)
    {
        _currentOrthoSize = minOrtho;
        _targetOrthoSize = minOrtho;
    }

    private void ClearPendingZoomTarget()
    {
        _lastZoomScreenPosition = null;
        _lastZoomWorldPosition = null;
        _recentZoomOutTargetPosition = null;
    }

    private bool CanDrillDownAt(MapScale scale, Vector2? screenPosition, Vector3? worldPosition)
    {
        if (scale == MapScale.City)
        {
            return false;
        }

        return _canDrillDownResolver is not null
            ? (_canDrillDownResolver(scale, screenPosition, worldPosition) ||
               (_recentZoomOutTargetPosition.HasValue && _canDrillDownResolver(scale, null, _recentZoomOutTargetPosition)))
            : (scale != MapScale.Planet || (_canEnterCityResolver?.Invoke() ?? false));
    }

    private static (float MinOrtho, float MaxOrtho) GetComfortableOrthoBounds(MapScale scale) => scale switch
    {
        MapScale.City => (CityMinOrthoSize, CityMaxOrthoSize),
        MapScale.Planet => (PlanetMinOrthoSize, PlanetMaxOrthoSize),
        MapScale.StarSystem => (StarSystemMinOrthoSize, StarSystemMaxOrthoSize),
        MapScale.Galaxy => (GalaxyMinOrthoSize, GalaxyMaxOrthoSize),
        _ => (PlanetMinOrthoSize, PlanetMaxOrthoSize),
    };

    private static float? GetDrillDownBreakTargetOrthoSize(MapScale scale) => scale switch
    {
        MapScale.Planet => PlanetEnterCityTargetMinOrthoSize,
        MapScale.StarSystem => StarSystemEnterPlanetTargetMinOrthoSize,
        MapScale.Galaxy => GalaxyEnterStarSystemTargetMinOrthoSize,
        _ => null,
    };

    private static float? GetExitUpBreakTargetOrthoSize(MapScale scale) => scale switch
    {
        MapScale.City => CityExitToPlanetTargetMaxOrthoSize,
        MapScale.Planet => PlanetExitToStarSystemTargetMaxOrthoSize,
        MapScale.StarSystem => StarSystemExitToGalaxyTargetMaxOrthoSize,
        _ => null,
    };

    private (Vector3 RightXZ, Vector3 ForwardXZ) GetCameraGroundAxes()
    {
        float yawRad = Mathf.DegToRad(_currentYawDegrees);
        var forwardXZ = new Vector3(-MathF.Sin(yawRad), 0.0f, -MathF.Cos(yawRad));
        var rightXZ = new Vector3(MathF.Cos(yawRad), 0.0f, -MathF.Sin(yawRad));
        return (rightXZ, forwardXZ);
    }

    private void ApplyCameraTransform()
    {
        if (_camera is null)
        {
            return;
        }

        float pitchRad = Mathf.DegToRad(_currentPitchDegrees);
        float yawRad = Mathf.DegToRad(_currentYawDegrees);
        float sinPitch = MathF.Sin(pitchRad);
        float cosPitch = MathF.Cos(pitchRad);
        bool isSpaceScale = _activeScale is MapScale.StarSystem or MapScale.Galaxy;
        float armDistance = MathF.Max(CameraDistance, _currentOrthoSize * 2.5f);

        var localOffset = new Vector3(0.0f, armDistance * sinPitch, armDistance * cosPitch);
        var localUp = new Vector3(0.0f, cosPitch, -sinPitch);

        Vector3 rotatedOffset = localOffset.Rotated(Vector3.Up, yawRad);
        Vector3 rotatedUp = localUp.Rotated(Vector3.Up, yawRad).Normalized();

        _camera.Near = 0.25f;
        _camera.Far = MathF.Max(isSpaceScale ? 1600.0f : 320.0f, armDistance * 4.0f);
        _camera.Size = _currentOrthoSize;
        _camera.Position = _smoothedTargetPosition + rotatedOffset;
        _camera.LookAt(_smoothedTargetPosition, rotatedUp);
    }

    private bool WrapPlanetTargetX()
    {
        if (_activeScale != MapScale.Planet || _planetWrapPeriodXResolver is null)
        {
            return false;
        }

        float periodX = _planetWrapPeriodXResolver();
        if (periodX <= 0.0f)
        {
            return false;
        }

        float centerX = _worldCenterResolver().X;
        float minX = centerX - (periodX * 0.5f);
        float maxX = centerX + (periodX * 0.5f);

        float shift = 0.0f;
        if (_targetPosition.X < minX)
        {
            int periods = (int)MathF.Floor((minX - _targetPosition.X) / periodX) + 1;
            shift = periods * periodX;
        }
        else if (_targetPosition.X >= maxX)
        {
            int periods = (int)MathF.Floor((_targetPosition.X - maxX) / periodX) + 1;
            shift = -periods * periodX;
        }

        if (shift != 0.0f)
        {
            _targetPosition.X += shift;
            _smoothedTargetPosition.X += shift;
            return true;
        }

        return false;
    }

    private float ComputeGlobalZoomProgress()
    {
        (float minOrtho, float maxOrtho) = GetProgressBounds(_activeScale);
        return ZoomProgressCalculator.ComputeGlobalZoomProgress(_activeScale, _currentOrthoSize, minOrtho, maxOrtho);
    }

    private static (float MinOrtho, float MaxOrtho) GetProgressBounds(MapScale scale) => scale switch
    {
        MapScale.City => (CityMinOrthoSize, CityMaxOrthoSize),
        MapScale.Planet => (PlanetEnterCityThresholdOrthoSize, PlanetMaxOrthoSize),
        MapScale.StarSystem => (StarSystemEnterPlanetThresholdOrthoSize, StarSystemMaxOrthoSize),
        MapScale.Galaxy => (GalaxyEnterStarSystemThresholdOrthoSize, GalaxyMaxOrthoSize),
        _ => (PlanetEnterCityThresholdOrthoSize, PlanetMaxOrthoSize),
    };

    private static float GetDefaultOrthoSize(MapScale scale) => scale switch
    {
        MapScale.City => CityDefaultOrthoSize,
        MapScale.Planet => PlanetDefaultOrthoSize,
        MapScale.StarSystem => StarSystemDefaultOrthoSize,
        MapScale.Galaxy => GalaxyDefaultOrthoSize,
        _ => PlanetDefaultOrthoSize,
    };

    private static float NormalizeDegrees(float degrees)
    {
        float wrapped = degrees % 360.0f;
        return wrapped < 0.0f ? wrapped + 360.0f : wrapped;
    }

    private static float NormalizeSignedDegrees(float degrees)
    {
        float wrapped = NormalizeDegrees(degrees);
        return wrapped >= 180.0f ? wrapped - 360.0f : wrapped;
    }
}
