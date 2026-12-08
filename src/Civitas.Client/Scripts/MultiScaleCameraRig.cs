using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Dual orthographic camera rig supporting free 360° yaw rotation, 90° 2D ↔ 32° 3D pitch toggle,
/// WASD/Arrow/MMB panning, and single-axis continuous multi-scale semantic zoom across City, Planet, StarSystem, and Galaxy.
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

    private const float MinOrthoSize = 5.5f;
    private const float MaxOrthoSize = 165.0f;
    private const float PlanetEnterCityThresholdOrthoSize = 7.2f;
    private const float CityExitToPlanetOrthoSize = 18.5f;
    private const float StarSystemThresholdOrthoSize = 38.0f;
    private const float GalaxyThresholdOrthoSize = 82.0f;

    private Camera3D _camera = null!;
    private Func<Vector3> _worldCenterResolver = static () => Vector3.Zero;
    private Func<Vector3>? _planetFocusResolver;
    private Func<Vector3>? _cityFocusResolver;
    private Func<bool>? _canEnterCityResolver;
    private Func<bool>? _suppressRightDragOrbitResolver;
    private Action<MapScale>? _onScaleChanged;

    private CameraViewMode _viewMode = CameraViewMode.Isometric25D;
    private MapScale _activeScale = MapScale.Planet;

    private Vector3 _targetPosition;
    private Vector3 _smoothedTargetPosition;
    private float _targetYawDegrees;
    private float _currentYawDegrees;
    private float _currentPitchDegrees = IsometricPitchDegrees;
    private float _targetOrthoSize = 13.0f;
    private float _currentOrthoSize = 13.0f;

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
        Func<bool>? canEnterCityResolver = null)
    {
        _worldCenterResolver = worldCenterResolver;
        _planetFocusResolver = planetFocusResolver;
        _cityFocusResolver = cityFocusResolver;
        _canEnterCityResolver = canEnterCityResolver;
        _suppressRightDragOrbitResolver = suppressRightDragOrbitResolver;
        _onScaleChanged = onScaleChanged;
        _activeScale = MapScale.Planet;
        _targetPosition = _planetFocusResolver is not null ? _planetFocusResolver() : _worldCenterResolver();
        _smoothedTargetPosition = _targetPosition;
        _targetOrthoSize = GetDefaultOrthoSize(MapScale.Planet);
        _currentOrthoSize = _targetOrthoSize;
        _onScaleChanged?.Invoke(_activeScale);
        ApplyCameraTransform();
    }

    public override void _Ready()
    {
        _camera = new Camera3D
        {
            Name = "OrthoCamera",
            Projection = Camera3D.ProjectionType.Orthogonal,
            Current = true,
            Near = 0.5f,
            Far = 250.0f,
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

    public void ResetView()
    {
        // Wrap current yaw to [-180, 180) so Reset always takes the shortest arc back to 0°.
        _currentYawDegrees = NormalizeSignedDegrees(_currentYawDegrees);
        _targetYawDegrees = 0.0f;
        JumpToScale(_activeScale);
    }

    public void JumpToScale(MapScale scale)
    {
        if (scale == MapScale.City)
        {
            if (!(_canEnterCityResolver?.Invoke() ?? true))
            {
                return;
            }

            _activeScale = MapScale.City;
            _targetPosition = _cityFocusResolver is not null ? _cityFocusResolver() : _worldCenterResolver();
            _smoothedTargetPosition = _targetPosition;
            _targetOrthoSize = GetDefaultOrthoSize(MapScale.City);
            _currentOrthoSize = _targetOrthoSize;
            _onScaleChanged?.Invoke(MapScale.City);
            ApplyCameraTransform();
            return;
        }

        if (_activeScale == MapScale.City)
        {
            _activeScale = MapScale.Planet;
            _targetPosition = _planetFocusResolver is not null ? _planetFocusResolver() : _worldCenterResolver();
            _smoothedTargetPosition = _targetPosition;
            _currentOrthoSize = GetDefaultOrthoSize(MapScale.Planet);
            _onScaleChanged?.Invoke(MapScale.Planet);
            if (scale == MapScale.Planet)
            {
                _targetOrthoSize = _currentOrthoSize;
                ApplyCameraTransform();
                return;
            }
        }

        _targetPosition = scale == MapScale.Planet && _planetFocusResolver is not null
            ? _planetFocusResolver()
            : _worldCenterResolver();
        _targetOrthoSize = GetDefaultOrthoSize(scale);
    }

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
            float minZoom = (_activeScale == MapScale.City || (_canEnterCityResolver?.Invoke() ?? false))
                ? MinOrthoSize
                : 7.5f;
            _targetOrthoSize = Math.Clamp(_targetOrthoSize * 0.88f, minZoom, MaxOrthoSize);
        }
        else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
        {
            _targetOrthoSize = Math.Clamp(_targetOrthoSize * 1.136f, MinOrthoSize, MaxOrthoSize);
        }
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
        }

        if (_isMiddleDragging)
        {
            float viewportHeight = MathF.Max(1.0f, GetViewport().GetVisibleRect().Size.Y);
            float worldPerPixel = _currentOrthoSize / viewportHeight;
            (Vector3 rightXZ, Vector3 forwardXZ) = GetCameraGroundAxes();
            _targetPosition += ((-rightXZ * mouseMotion.Relative.X) + (forwardXZ * mouseMotion.Relative.Y)) * worldPerPixel;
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
        }

        if (Input.IsKeyPressed(Key.Q))
        {
            _targetYawDegrees += YawDegreesPerSecond * dt;
        }

        if (Input.IsKeyPressed(Key.E))
        {
            _targetYawDegrees -= YawDegreesPerSecond * dt;
        }
    }

    private void UpdateActiveScaleFromOrthoSize()
    {
        if (_activeScale == MapScale.City)
        {
            if (_currentOrthoSize >= CityExitToPlanetOrthoSize)
            {
                JumpToScale(MapScale.Planet);
            }

            return;
        }

        if (_currentOrthoSize < PlanetEnterCityThresholdOrthoSize &&
            (_canEnterCityResolver?.Invoke() ?? false))
        {
            JumpToScale(MapScale.City);
            return;
        }

        MapScale resolvedScale = _currentOrthoSize switch
        {
            >= GalaxyThresholdOrthoSize => MapScale.Galaxy,
            >= StarSystemThresholdOrthoSize => MapScale.StarSystem,
            _ => MapScale.Planet,
        };

        if (resolvedScale == _activeScale)
        {
            return;
        }

        _activeScale = resolvedScale;
        _onScaleChanged?.Invoke(_activeScale);
    }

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

    private static float GetDefaultOrthoSize(MapScale scale) => scale switch
    {
        MapScale.City => 11.5f,
        MapScale.Planet => 13.0f,
        MapScale.StarSystem => 52.0f,
        MapScale.Galaxy => 112.0f,
        _ => 13.0f,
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
