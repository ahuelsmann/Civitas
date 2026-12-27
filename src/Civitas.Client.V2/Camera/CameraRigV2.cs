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
    private const float MinDistance = 5.2f;
    private const float MaxDistance = 42.0f;

    private Camera3D _camera = null!;
    private Vector3 _target = new(0.8f, 1.4f, 0.2f);
    private Vector3 _desiredTarget = new(0.8f, 1.4f, 0.2f);
    private float _distance = 17.5f;
    private float _desiredDistance = 17.5f;
    private float _yawDegrees = -14.0f;
    private float _desiredYawDegrees = -14.0f;
    private float _pitchDegrees = 38.0f;
    private float _desiredPitchDegrees = 38.0f;
    private bool _orbiting;

    public CameraPresetV2 ActivePreset { get; private set; } = CameraPresetV2.Mid;

    public void Initialize(CameraPresetV2 initialPreset)
    {
        Name = "CameraRigV2";
        _camera = new Camera3D
        {
            Name = "MainCameraV2",
            Fov = 42.0f,
            Near = 0.2f,
            Far = 220.0f,
            Current = true,
        };
        AddChild(_camera);
        ApplyPreset(initialPreset, immediate: true);
    }

    public void ApplyPreset(CameraPresetV2 preset, bool immediate)
    {
        ActivePreset = preset;
        switch (preset)
        {
            case CameraPresetV2.Strategic:
                _desiredTarget = new Vector3(1.2f, 1.3f, -4.5f);
                _desiredDistance = 32.0f;
                _desiredYawDegrees = -5.0f;
                _desiredPitchDegrees = 42.0f;
                break;

            case CameraPresetV2.Mid:
                // Iconic B2 valley vista: foreground camp, dirt path, sheep, azure river, plank ford, snowy peaks & sky
                _desiredTarget = new Vector3(0.9f, 2.15f, -3.2f);
                _desiredDistance = 19.6f;
                _desiredYawDegrees = -8.0f;
                _desiredPitchDegrees = 22.0f;
                break;

            case CameraPresetV2.Hero:
                // Warm diorama framing of hut, crackling campfire, benches, rune-stones, family, donkey & ford
                _desiredTarget = new Vector3(-0.9f, 1.45f, 0.65f);
                _desiredDistance = 11.4f;
                _desiredYawDegrees = -14.0f;
                _desiredPitchDegrees = 24.5f;
                break;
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

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                _desiredDistance = Mathf.Clamp(_desiredDistance * 0.84f, MinDistance, MaxDistance);
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                _desiredDistance = Mathf.Clamp(_desiredDistance * 1.19f, MinDistance, MaxDistance);
            }
            else if (mb.ButtonIndex is MouseButton.Right or MouseButton.Middle)
            {
                _orbiting = mb.Pressed;
            }
        }
        else if (@event is InputEventMouseMotion mm && _orbiting)
        {
            _desiredYawDegrees -= mm.Relative.X * 0.28f;
            _desiredPitchDegrees = Mathf.Clamp(_desiredPitchDegrees + (mm.Relative.Y * 0.22f), 14.0f, 72.0f);
        }
    }

    public override void _Process(double delta)
    {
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
        Vector2 input = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up))
        {
            input.Y -= 1f;
        }

        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down))
        {
            input.Y += 1f;
        }

        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left))
        {
            input.X -= 1f;
        }

        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right))
        {
            input.X += 1f;
        }

        if (input.LengthSquared() < 0.001f)
        {
            return;
        }

        float yawRad = Mathf.DegToRad(_yawDegrees);
        Vector3 forward = new(-MathF.Sin(yawRad), 0f, -MathF.Cos(yawRad));
        Vector3 right = new(MathF.Cos(yawRad), 0f, -MathF.Sin(yawRad));
        float speed = 0.65f * _distance * dt;
        Vector2 norm = input.Normalized();
        _desiredTarget += ((right * norm.X) + (forward * -norm.Y)) * speed;
        _desiredTarget.X = Mathf.Clamp(_desiredTarget.X, -20f, 20f);
        _desiredTarget.Z = Mathf.Clamp(_desiredTarget.Z, -18f, 18f);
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
