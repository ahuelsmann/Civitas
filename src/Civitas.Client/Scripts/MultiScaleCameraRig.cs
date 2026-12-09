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
    private const float ZoomOutFactor = 1.136f;
    private const float RayNormalEpsilon = 1e-4f;

    private const float CityMinOrthoSize = 2.2f;
    private const float CityDefaultOrthoSize = 10.0f;
    private const float CityMaxOrthoSize = 28.0f;
    private const float CityExitToPlanetTargetMaxOrthoSize = 31.0f;
    private const float CityToPlanetLandingOrthoSize = 6.5f;

    private const float PlanetMinOrthoSize = 3.0f;
    private const float PlanetDefaultOrthoSize = 13.0f;
    private const float PlanetMaxOrthoSize = 58.0f;
    private const float PlanetEnterCityTargetMinOrthoSize = 2.6f;
    private const float PlanetEnterCityThresholdOrthoSize = 2.9f;
    private const float PlanetToCityLandingOrthoSize = 18.0f;
    private const float PlanetExitToStarSystemTargetMaxOrthoSize = 64.0f;
    private const float PlanetToStarSystemLandingOrthoSize = 34.0f;

    // StarSystem comfortable range: 5.5..72.0; zooming below 5.2 (target clamp 4.8) transitions to Planet.
    private const float StarSystemMinOrthoSize = 5.5f;
    private const float StarSystemDefaultOrthoSize = 36.0f;
    private const float StarSystemMaxOrthoSize = 72.0f;
    private const float StarSystemEnterPlanetTargetMinOrthoSize = 4.8f;
    private const float StarSystemEnterPlanetThresholdOrthoSize = 5.2f;
    private const float StarSystemToPlanetLandingOrthoSize = 42.0f;
    private const float StarSystemExitToGalaxyTargetMaxOrthoSize = 80.0f;
    private const float StarSystemToGalaxyLandingOrthoSize = 86.0f;

    // Galaxy comfortable range: 9.5..190.0; zooming below 9.0 (target clamp 8.2) transitions to StarSystem.
    private const float GalaxyMinOrthoSize = 9.5f;
    private const float GalaxyDefaultOrthoSize = 96.0f;
    private const float GalaxyMaxOrthoSize = 190.0f;
    private const float GalaxyEnterStarSystemTargetMinOrthoSize = 8.2f;
    private const float GalaxyEnterStarSystemThresholdOrthoSize = 9.0f;
    private const float GalaxyToStarSystemLandingOrthoSize = 54.0f;

    private Camera3D _camera = null!;
    private Func<Vector3> _worldCenterResolver = static () => Vector3.Zero;
    private Func<Vector3>? _planetFocusResolver;
    private Func<Vector3>? _starSystemFocusResolver;
    private Func<Vector3>? _cityFocusResolver;
    private Func<bool>? _canEnterCityResolver;
    private Func<MapScale, Vector2?, Vector3?, bool>? _canDrillDownResolver;
    private Func<MapScale, Vector2?, Vector3?, bool>? _tryExecuteDrillDownResolver;
    private Func<bool>? _suppressRightDragOrbitResolver;
    private Func<float>? _planetWrapPeriodXResolver;
    private Action<MapScale>? _onScaleChanged;

    private CameraViewMode _viewMode = CameraViewMode.Isometric25D;
    private MapScale _activeScale = MapScale.Planet;

    private Vector3 _targetPosition;
    private Vector3 _smoothedTargetPosition;
    private Vector2? _lastZoomScreenPosition;
    private Vector3? _lastZoomWorldPosition;
    private float _targetYawDegrees;
    private float _currentYawDegrees;
    private float _currentPitchDegrees = IsometricPitchDegrees;
    private float _targetOrthoSize = PlanetDefaultOrthoSize;
    private float _currentOrthoSize = PlanetDefaultOrthoSize;

    private bool _isMiddleDragging;
    private bool _isRightDragging;
    private bool _isNavigationLocked;

    public MapScale ActiveScale => _activeScale;
    public CameraViewMode ViewMode => _viewMode;
    public float YawDegrees => NormalizeDegrees(_currentYawDegrees);
    public float PitchDegrees => _currentPitchDegrees;
    public float OrthoSize => _currentOrthoSize;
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
        Func<MapScale, Vector2?, Vector3?, bool>? tryExecuteDrillDownResolver = null)
    {
        _worldCenterResolver = worldCenterResolver;
        _planetFocusResolver = planetFocusResolver;
        _starSystemFocusResolver = starSystemFocusResolver;
        _cityFocusResolver = cityFocusResolver;
        _canEnterCityResolver = canEnterCityResolver;
        _canDrillDownResolver = canDrillDownResolver;
        _tryExecuteDrillDownResolver = tryExecuteDrillDownResolver;
        _suppressRightDragOrbitResolver = suppressRightDragOrbitResolver;
        _planetWrapPeriodXResolver = planetWrapPeriodXResolver;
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
            Near = 0.5f,
            Far = 320.0f,
            Size = _currentOrthoSize,
        };
        AddChild(_camera);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_isNavigationLocked)
        {
            _isMiddleDragging = false;
            _isRightDragging = false;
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
        if (!_isNavigationLocked)
        {
            UpdateKeyboardControls(dt);
        }

        float blend = 1.0f - MathF.Exp(-BlendSpeed * dt);
        float targetPitch = _viewMode == CameraViewMode.TopDown2D
            ? TopDownPitchDegrees
            : IsometricPitchDegrees;

        _currentPitchDegrees = Mathf.Lerp(_currentPitchDegrees, targetPitch, blend);
        _currentYawDegrees = Mathf.Lerp(_currentYawDegrees, _targetYawDegrees, blend);
        _currentOrthoSize = Mathf.Lerp(_currentOrthoSize, _targetOrthoSize, blend);
        _smoothedTargetPosition = _smoothedTargetPosition.Lerp(_targetPosition, blend);
        WrapPlanetTargetX();

        if (!_isNavigationLocked)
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

        TransitionToScale(scale, GetDefaultOrthoSize(scale));
    }

    private void TransitionToScale(MapScale scale, float landingOrthoSize)
    {
        _activeScale = scale;
        _lastZoomScreenPosition = null;
        _lastZoomWorldPosition = null;
        _targetPosition = ResolveFocusPosition(scale);
        _smoothedTargetPosition = _targetPosition;
        WrapPlanetTargetX();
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
        _ => _worldCenterResolver(),
    };

    private void HandleMouseButton(InputEventMouseButton mouseButton)
    {
        if (mouseButton.ButtonIndex == MouseButton.Middle)
        {
            _isMiddleDragging = mouseButton.Pressed;
            return;
        }

        if (mouseButton.ButtonIndex == MouseButton.Right)
        {
            if (mouseButton.Pressed && (_suppressRightDragOrbitResolver?.Invoke() ?? false))
            {
                _isRightDragging = false;
                return;
            }

            _isRightDragging = mouseButton.Pressed;
            return;
        }

        if (!mouseButton.Pressed)
        {
            return;
        }

        if (mouseButton.ButtonIndex == MouseButton.WheelUp)
        {
            ZoomTowardsCursor(mouseButton.Position, ZoomInFactor);
        }
        else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
        {
            ZoomTowardsCursor(mouseButton.Position, ZoomOutFactor);
        }
    }

    private void ZoomTowardsCursor(Vector2 screenPosition, float zoomFactor)
    {
        bool hasCursorWorld = TryProjectScreenToFocusPlane(screenPosition, out Vector3 cursorWorld);
        if (zoomFactor < 1.0f)
        {
            _lastZoomScreenPosition = screenPosition;
            _lastZoomWorldPosition = hasCursorWorld ? cursorWorld : _targetPosition;
        }

        float oldTargetOrtho = _targetOrthoSize;
        float newTargetOrtho = Math.Clamp(
            oldTargetOrtho * zoomFactor,
            GetMinTargetOrthoSize(_activeScale, screenPosition, hasCursorWorld ? cursorWorld : null),
            GetMaxTargetOrthoSize(_activeScale));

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
                _targetPosition += targetDelta;
                if (WrapPlanetTargetX())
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

    private void HandleMouseMotion(InputEventMouseMotion mouseMotion)
    {
        if ((mouseMotion.ButtonMask & MouseButtonMask.Right) == 0)
        {
            _isRightDragging = false;
        }

        if ((mouseMotion.ButtonMask & MouseButtonMask.Middle) == 0)
        {
            _isMiddleDragging = false;
        }

        if (_isRightDragging)
        {
            _targetYawDegrees -= mouseMotion.Relative.X * MouseRotateSensitivity;
            ClearPendingZoomTarget();
        }

        if (_isMiddleDragging)
        {
            float viewportHeight = MathF.Max(1.0f, GetViewport().GetVisibleRect().Size.Y);
            float worldPerPixel = _currentOrthoSize / viewportHeight;
            (Vector3 rightXZ, Vector3 forwardXZ) = GetCameraGroundAxes();
            _targetPosition += ((-rightXZ * mouseMotion.Relative.X) + (forwardXZ * mouseMotion.Relative.Y)) * worldPerPixel;
            ClearPendingZoomTarget();
        }
    }

    private void UpdateKeyboardControls(float dt)
    {
        Vector2 pan = Vector2.Zero;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left))
        {
            pan.X -= 1.0f;
        }

        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right))
        {
            pan.X += 1.0f;
        }

        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up))
        {
            pan.Y += 1.0f;
        }

        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down))
        {
            pan.Y -= 1.0f;
        }

        if (pan.LengthSquared() > 0.0f)
        {
            pan = pan.Normalized();
            (Vector3 rightXZ, Vector3 forwardXZ) = GetCameraGroundAxes();
            float speed = PanUnitsPerSecond * _currentOrthoSize * dt;
            _targetPosition += ((rightXZ * pan.X) + (forwardXZ * pan.Y)) * speed;
            ClearPendingZoomTarget();
        }

        if (Input.IsKeyPressed(Key.Q))
        {
            _targetYawDegrees += YawDegreesPerSecond * dt;
            ClearPendingZoomTarget();
        }

        if (Input.IsKeyPressed(Key.E))
        {
            _targetYawDegrees -= YawDegreesPerSecond * dt;
            ClearPendingZoomTarget();
        }
    }

    private void UpdateActiveScaleFromOrthoSize()
    {
        switch (_activeScale)
        {
            case MapScale.City:
                if (_currentOrthoSize > CityMaxOrthoSize)
                {
                    TransitionToScale(MapScale.Planet, CityToPlanetLandingOrthoSize);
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
                    TransitionToScale(MapScale.StarSystem, PlanetToStarSystemLandingOrthoSize);
                }

                break;

            case MapScale.StarSystem:
                if (_currentOrthoSize < StarSystemEnterPlanetThresholdOrthoSize)
                {
                    if (TryExecuteContextualDrillDown(MapScale.StarSystem))
                    {
                        TransitionToScale(MapScale.Planet, StarSystemToPlanetLandingOrthoSize);
                    }
                    else
                    {
                        ClampToMinFloor(StarSystemMinOrthoSize);
                    }
                }
                else if (_currentOrthoSize > StarSystemMaxOrthoSize)
                {
                    TransitionToScale(MapScale.Galaxy, StarSystemToGalaxyLandingOrthoSize);
                }

                break;

            case MapScale.Galaxy:
                if (_currentOrthoSize < GalaxyEnterStarSystemThresholdOrthoSize)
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

        return _lastZoomWorldPosition.HasValue &&
               _tryExecuteDrillDownResolver(scale, null, _lastZoomWorldPosition);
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
    }

    private float GetMinTargetOrthoSize(MapScale scale, Vector2? screenPosition, Vector3? worldPosition)
    {
        bool canDrillDown = _canDrillDownResolver is not null
            ? _canDrillDownResolver(scale, screenPosition, worldPosition)
            : (scale != MapScale.Planet || (_canEnterCityResolver?.Invoke() ?? false));

        return scale switch
        {
            MapScale.City => CityMinOrthoSize,
            MapScale.Planet => canDrillDown ? PlanetEnterCityTargetMinOrthoSize : PlanetMinOrthoSize,
            MapScale.StarSystem => canDrillDown ? StarSystemEnterPlanetTargetMinOrthoSize : StarSystemMinOrthoSize,
            MapScale.Galaxy => canDrillDown ? GalaxyEnterStarSystemTargetMinOrthoSize : GalaxyMinOrthoSize,
            _ => PlanetMinOrthoSize,
        };
    }

    private static float GetMaxTargetOrthoSize(MapScale scale) => scale switch
    {
        MapScale.City => CityExitToPlanetTargetMaxOrthoSize,
        MapScale.Planet => PlanetExitToStarSystemTargetMaxOrthoSize,
        MapScale.StarSystem => StarSystemExitToGalaxyTargetMaxOrthoSize,
        MapScale.Galaxy => GalaxyMaxOrthoSize,
        _ => PlanetExitToStarSystemTargetMaxOrthoSize,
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

        var localOffset = new Vector3(0.0f, CameraDistance * sinPitch, CameraDistance * cosPitch);
        var localUp = new Vector3(0.0f, cosPitch, -sinPitch);

        Vector3 rotatedOffset = localOffset.Rotated(Vector3.Up, yawRad);
        Vector3 rotatedUp = localUp.Rotated(Vector3.Up, yawRad).Normalized();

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
