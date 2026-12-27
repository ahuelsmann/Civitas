using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Camera;

internal enum CameraPresetV2
{
    Strategic,
    Mid,
    Hero,
}

internal sealed partial class CameraRigV2 : Node3D
{
    private const float OrbitDragThresholdPx = 6.0f;
    private const float ScaleTransitionCooldownSeconds = 0.45f;

    private Camera3D _camera = null!;
    private Vector3 _target = new(0.8f, 1.4f, 0.2f);
    private Vector3 _desiredTarget = new(0.8f, 1.4f, 0.2f);
    private Vector2 _focusAnchorXZ = Vector2.Zero;
    private float _focusAnchorY = 1.2f;
    private bool _isRealEarth;
    private SceneScaleV2 _activeScale = SceneScaleV2.Planet;
    private float _minX = -20f;
    private float _maxX = 20f;
    private float _minZ = -18f;
    private float _maxZ = 18f;
    private float _minDistance = 5.5f;
    private float _maxDistance = 42.0f;

    private float _distance = 17.5f;
    private float _desiredDistance = 17.5f;
    private float _yawDegrees = -14.0f;
    private float _desiredYawDegrees = -14.0f;
    private float _pitchDegrees = 38.0f;
    private float _desiredPitchDegrees = 38.0f;

    private double _scaleCooldown;
    private int _outBoundaryTicks;
    private int _inBoundaryTicks;

    private bool _middleOrbiting;
    private bool _rightButtonDown;
    private bool _rightDragged;
    private Vector2 _rightPressPos;

    public event Action<int, Vector2>? ScaleBoundaryCrossed;

    public Func<Vector2, Vector3?>? ZoomTargetResolver { get; set; }

    public bool InputBlocked { get; set; }

    public CameraPresetV2 ActivePreset { get; private set; } = CameraPresetV2.Mid;

    public Vector3 TargetPosition => _target;

    public float YawDegrees => _yawDegrees;

    public bool WasRightClickDrag => _rightDragged;

    public void Initialize(
        CameraPresetV2 initialPreset,
        WorldRenderSnapshotV2? snapshot,
        Vector2 initialFocusXZ,
        SceneScaleV2 scale = SceneScaleV2.Planet)
    {
        Name = "CameraRigV2";
        if (_camera is null)
        {
            _camera = new Camera3D
            {
                Name = "MainCameraV2",
                Fov = 42.0f,
                Near = 0.25f,
                Far = 450.0f,
                Current = true,
            };
            AddChild(_camera);
        }

        ReconfigureForScale(initialPreset, snapshot, initialFocusXZ, scale);
    }

    public void ReconfigureForScale(
        CameraPresetV2 initialPreset,
        WorldRenderSnapshotV2? snapshot,
        Vector2 initialFocusXZ,
        SceneScaleV2 scale)
    {
        _activeScale = scale;
        _isRealEarth = snapshot?.IsRealEarth ?? false;
        _focusAnchorXZ = initialFocusXZ;
        _focusAnchorY = snapshot?.SampleHeight(initialFocusXZ.X, initialFocusXZ.Y) ?? 0f;
        _scaleCooldown = ScaleTransitionCooldownSeconds;
        _outBoundaryTicks = 0;
        _inBoundaryTicks = 0;

        switch (scale)
        {
            case SceneScaleV2.City:
                _minX = -16f;
                _maxX = 16f;
                _minZ = -16f;
                _maxZ = 16f;
                _minDistance = 6.0f;
                _maxDistance = 30.0f;
                _camera.Far = 220.0f;
                break;

            case SceneScaleV2.SolarSystem:
                _minX = -55f;
                _maxX = 55f;
                _minZ = -55f;
                _maxZ = 55f;
                _minDistance = 18.0f;
                _maxDistance = 135.0f;
                _camera.Far = 520.0f;
                break;

            case SceneScaleV2.Galaxy:
                _minX = -48f;
                _maxX = 48f;
                _minZ = -48f;
                _maxZ = 48f;
                _minDistance = 24.0f;
                _maxDistance = 148.0f;
                _camera.Far = 580.0f;
                break;

            default:
                if (_isRealEarth && snapshot is not null)
                {
                    _minX = snapshot.WorldMinX + 8f;
                    _maxX = snapshot.WorldMaxX - 8f;
                    _minZ = snapshot.WorldMinZ + 8f;
                    _maxZ = snapshot.WorldMaxZ - 8f;
                    _minDistance = 6.2f;
                    _maxDistance = 88.0f;
                    _camera.Far = 380.0f;
                }
                else
                {
                    _minX = -16f;
                    _maxX = 16f;
                    _minZ = -16f;
                    _maxZ = 16f;
                    _minDistance = 5.5f;
                    _maxDistance = 36.0f;
                    _camera.Far = 220.0f;
                }

                break;
        }

        ApplyPreset(initialPreset, immediate: true);
    }

    public bool TryGetCameraRay(Vector2 screenPos, out Vector3 origin, out Vector3 direction)
    {
        if (_camera is null)
        {
            origin = Vector3.Zero;
            direction = Vector3.Forward;
            return false;
        }

        origin = _camera.ProjectRayOrigin(screenPos);
        direction = _camera.ProjectRayNormal(screenPos);
        return true;
    }

    public void SetFocusAnchor(Vector2 worldXZ, float worldY)
    {
        _focusAnchorXZ = worldXZ;
        _focusAnchorY = worldY;
    }

    public void PanTo(Vector2 worldXZ, float worldY)
    {
        FocusOn(new Vector3(worldXZ.X, worldY + 0.35f, worldXZ.Y));
    }

    public void FocusOn(Vector3 worldPos, float? desiredDistance = null)
    {
        _focusAnchorXZ = new Vector2(worldPos.X, worldPos.Z);
        _focusAnchorY = worldPos.Y;
        _desiredTarget = new Vector3(
            Mathf.Clamp(worldPos.X, _minX, _maxX),
            worldPos.Y,
            Mathf.Clamp(worldPos.Z, _minZ, _maxZ));

        if (desiredDistance.HasValue)
        {
            _desiredDistance = Mathf.Clamp(desiredDistance.Value, _minDistance, _maxDistance);
        }
    }

    public void ResetNorth()
    {
        _desiredYawDegrees = 0.0f;
    }

    public bool TryProjectToScreen(Vector3 worldPos, out Vector2 screenPos)
    {
        if (_camera is null || _camera.IsPositionBehind(worldPos))
        {
            screenPos = Vector2.Zero;
            return false;
        }

        screenPos = _camera.UnprojectPosition(worldPos);
        return true;
    }

    public void ApplyPreset(CameraPresetV2 preset, bool immediate)
    {
        ActivePreset = preset;

        if (_activeScale == SceneScaleV2.SolarSystem)
        {
            _desiredTarget = new Vector3(2.0f, 0.0f, 1.5f);
            _desiredDistance = preset == CameraPresetV2.Hero ? 42.0f : 82.0f;
            _desiredYawDegrees = -18.0f;
            _desiredPitchDegrees = 40.0f;
        }
        else if (_activeScale == SceneScaleV2.Galaxy)
        {
            _desiredTarget = new Vector3(2.0f, 0.0f, 2.0f);
            _desiredDistance = preset == CameraPresetV2.Hero ? 56.0f : 94.0f;
            _desiredYawDegrees = -14.0f;
            _desiredPitchDegrees = 48.0f;
        }
        else if (_activeScale == SceneScaleV2.City)
        {
            switch (preset)
            {
                case CameraPresetV2.Strategic:
                    _desiredTarget = new Vector3(0.0f, 1.3f, -1.2f);
                    _desiredDistance = 24.0f;
                    _desiredYawDegrees = -10.0f;
                    _desiredPitchDegrees = 42.0f;
                    break;

                case CameraPresetV2.Hero:
                    _desiredTarget = new Vector3(0.0f, 1.55f, -0.4f);
                    _desiredDistance = 11.8f;
                    _desiredYawDegrees = -12.0f;
                    _desiredPitchDegrees = 25.0f;
                    break;

                default:
                    _desiredTarget = new Vector3(0.4f, 1.55f, -1.1f);
                    _desiredDistance = 21.5f;
                    _desiredYawDegrees = -10.0f;
                    _desiredPitchDegrees = 29.0f;
                    break;
            }
        }
        else if (_isRealEarth)
        {
            switch (preset)
            {
                case CameraPresetV2.Strategic:
                    _desiredTarget = new Vector3(_focusAnchorXZ.X, _focusAnchorY + 0.4f, _focusAnchorXZ.Y - 1.5f);
                    _desiredDistance = 44.0f;
                    _desiredYawDegrees = -8.0f;
                    _desiredPitchDegrees = 50.0f;
                    break;

                case CameraPresetV2.Mid:
                    _desiredTarget = new Vector3(_focusAnchorXZ.X, _focusAnchorY + 0.5f, _focusAnchorXZ.Y - 0.8f);
                    _desiredDistance = 22.5f;
                    _desiredYawDegrees = -12.0f;
                    _desiredPitchDegrees = 37.0f;
                    break;

                case CameraPresetV2.Hero:
                    _desiredTarget = new Vector3(_focusAnchorXZ.X - 0.25f, _focusAnchorY + 0.55f, _focusAnchorXZ.Y + 0.35f);
                    _desiredDistance = 8.8f;
                    _desiredYawDegrees = -14.0f;
                    _desiredPitchDegrees = 25.5f;
                    break;
            }
        }
        else
        {
            switch (preset)
            {
                case CameraPresetV2.Strategic:
                    _desiredTarget = new Vector3(1.2f, 1.3f, -4.5f);
                    _desiredDistance = 32.0f;
                    _desiredYawDegrees = -5.0f;
                    _desiredPitchDegrees = 42.0f;
                    break;

                case CameraPresetV2.Mid:
                    _desiredTarget = new Vector3(0.9f, 2.15f, -3.2f);
                    _desiredDistance = 19.6f;
                    _desiredYawDegrees = -8.0f;
                    _desiredPitchDegrees = 22.0f;
                    break;

                case CameraPresetV2.Hero:
                    _desiredTarget = new Vector3(-0.9f, 1.45f, 0.65f);
                    _desiredDistance = 11.4f;
                    _desiredYawDegrees = -14.0f;
                    _desiredPitchDegrees = 24.5f;
                    break;
            }
        }

        if (immediate)
        {
            _target = _desiredTarget;
            _distance = _desiredDistance;
            _yawDegrees = _desiredYawDegrees;
            _pitchDegrees = _desiredPitchDegrees;
            UpdateCameraTransform();
        }
    }

    public bool TryRaycastGround(Vector2 screenPos, WorldRenderSnapshotV2 snapshot, out Vector2 worldXZ)
    {
        worldXZ = Vector2.Zero;
        if (_camera is null)
        {
            return false;
        }

        Vector3 rayOrigin = _camera.ProjectRayOrigin(screenPos);
        Vector3 rayDir = _camera.ProjectRayNormal(screenPos);
        if (MathF.Abs(rayDir.Y) < 0.001f)
        {
            return false;
        }

        // March along ray to intersect the continuous heightmap accurately
        float tNear = 1.0f;
        float tFar = MathF.Min(_camera.Far, 260.0f);
        float prevT = tNear;
        Vector3 prevP = rayOrigin + (rayDir * prevT);
        float prevDiff = prevP.Y - snapshot.SampleHeight(prevP.X, prevP.Z);

        const int steps = 48;
        for (int i = 1; i <= steps; i++)
        {
            float t = Mathf.Lerp(tNear, tFar, i / (float)steps);
            Vector3 p = rayOrigin + (rayDir * t);
            float diff = p.Y - snapshot.SampleHeight(p.X, p.Z);

            if (prevDiff > 0f && diff <= 0f)
            {
                // Binary refine
                float lo = prevT;
                float hi = t;
                for (int r = 0; r < 6; r++)
                {
                    float mid = (lo + hi) * 0.5f;
                    Vector3 mp = rayOrigin + (rayDir * mid);
                    if (mp.Y - snapshot.SampleHeight(mp.X, mp.Z) > 0f)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                Vector3 hit = rayOrigin + (rayDir * ((lo + hi) * 0.5f));
                worldXZ = new Vector2(hit.X, hit.Z);
                return true;
            }

            prevT = t;
            prevDiff = diff;
        }

        // Fallback to water/base plane intersection
        float planeT = (1.0f - rayOrigin.Y) / rayDir.Y;
        if (planeT > 0f)
        {
            Vector3 hit = rayOrigin + (rayDir * planeT);
            worldXZ = new Vector2(hit.X, hit.Z);
            return true;
        }

        return false;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (InputBlocked)
        {
            _middleOrbiting = false;
            _rightButtonDown = false;
            return;
        }

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                Vector3? cursorTarget = ZoomTargetResolver?.Invoke(mb.Position);
                if (cursorTarget.HasValue)
                {
                    float pull = _activeScale is SceneScaleV2.SolarSystem or SceneScaleV2.Galaxy ? 0.36f : 0.24f;
                    Vector3 blended = _desiredTarget.Lerp(cursorTarget.Value, pull);
                    _desiredTarget = new Vector3(
                        Mathf.Clamp(blended.X, _minX, _maxX),
                        blended.Y,
                        Mathf.Clamp(blended.Z, _minZ, _maxZ));
                }

                if (_desiredDistance <= _minDistance * 1.06f && _scaleCooldown <= 0.0)
                {
                    _inBoundaryTicks++;
                    _outBoundaryTicks = 0;
                    if (_inBoundaryTicks >= 2)
                    {
                        _inBoundaryTicks = 0;
                        _scaleCooldown = ScaleTransitionCooldownSeconds;
                        ScaleBoundaryCrossed?.Invoke(-1, mb.Position);
                    }
                }
                else
                {
                    _inBoundaryTicks = 0;
                    _outBoundaryTicks = 0;
                    _desiredDistance = Mathf.Clamp(_desiredDistance * 0.84f, _minDistance, _maxDistance);
                }
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                if (_desiredDistance >= _maxDistance * 0.94f && _scaleCooldown <= 0.0)
                {
                    _outBoundaryTicks++;
                    _inBoundaryTicks = 0;
                    if (_outBoundaryTicks >= 2)
                    {
                        _outBoundaryTicks = 0;
                        _scaleCooldown = ScaleTransitionCooldownSeconds;
                        ScaleBoundaryCrossed?.Invoke(+1, mb.Position);
                    }
                }
                else
                {
                    _outBoundaryTicks = 0;
                    _inBoundaryTicks = 0;
                    _desiredDistance = Mathf.Clamp(_desiredDistance * 1.19f, _minDistance, _maxDistance);
                }
            }
            else if (mb.ButtonIndex == MouseButton.Middle)
            {
                _middleOrbiting = mb.Pressed;
            }
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                if (mb.Pressed)
                {
                    _rightButtonDown = true;
                    _rightDragged = false;
                    _rightPressPos = mb.Position;
                }
                else
                {
                    _rightButtonDown = false;
                }
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            if (_rightButtonDown && !_rightDragged &&
                mm.Position.DistanceTo(_rightPressPos) > OrbitDragThresholdPx)
            {
                _rightDragged = true;
            }

            if (_middleOrbiting || (_rightButtonDown && _rightDragged))
            {
                _desiredYawDegrees -= mm.Relative.X * 0.28f;
                _desiredPitchDegrees = Mathf.Clamp(_desiredPitchDegrees + (mm.Relative.Y * 0.22f), 16.0f, 72.0f);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_scaleCooldown > 0.0)
        {
            _scaleCooldown = Math.Max(0.0, _scaleCooldown - delta);
        }

        float dt = (float)delta;
        HandleKeyboardPan(dt);

        float smooth = 1.0f - MathF.Exp(-12.0f * dt);
        _target = _target.Lerp(_desiredTarget, smooth);
        _distance = Mathf.Lerp(_distance, _desiredDistance, smooth);
        _yawDegrees = Mathf.Lerp(_yawDegrees, _desiredYawDegrees, smooth);
        _pitchDegrees = Mathf.Lerp(_pitchDegrees, _desiredPitchDegrees, smooth);

        UpdateCameraTransform();
    }

    private void HandleKeyboardPan(float dt)
    {
        if (InputBlocked)
        {
            return;
        }

        Vector2 input = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) input.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) input.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) input.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) input.X += 1f;

        if (input.LengthSquared() < 0.001f)
        {
            return;
        }

        float yawRad = Mathf.DegToRad(_yawDegrees);
        Vector3 forward = new(-MathF.Sin(yawRad), 0f, -MathF.Cos(yawRad));
        Vector3 right = new(MathF.Cos(yawRad), 0f, -MathF.Sin(yawRad));
        float speed = 0.72f * _distance * dt;
        Vector2 norm = input.Normalized();
        _desiredTarget += ((right * norm.X) + (forward * -norm.Y)) * speed;
        _desiredTarget.X = Mathf.Clamp(_desiredTarget.X, _minX, _maxX);
        _desiredTarget.Z = Mathf.Clamp(_desiredTarget.Z, _minZ, _maxZ);
    }

    private void UpdateCameraTransform()
    {
        float yawRad = Mathf.DegToRad(_yawDegrees);
        float pitchRad = Mathf.DegToRad(_pitchDegrees);

        float horiz = _distance * MathF.Cos(pitchRad);
        float vert = _distance * MathF.Sin(pitchRad);
        Vector3 offset = new(horiz * MathF.Sin(yawRad), vert, horiz * MathF.Cos(yawRad));

        _camera.GlobalPosition = _target + offset;
        _camera.LookAt(_target, Vector3.Up);
    }
}
