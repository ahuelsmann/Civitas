using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

public partial class MultiScaleCameraRig
{
    private const MouseButtonMask ChordPanMask = MouseButtonMask.Left | MouseButtonMask.Right;

    private void HandleMouseButton(InputEventMouseButton mouseButton)
    {
        MouseButtonMask pressedButtons = Input.GetMouseButtonMask() | mouseButton.ButtonMask;
        if (mouseButton.Pressed)
        {
            bool touchesChord =
                (pressedButtons & ChordPanMask) == ChordPanMask ||
                (mouseButton.ButtonIndex == MouseButton.Left && (pressedButtons & MouseButtonMask.Right) != 0) ||
                (mouseButton.ButtonIndex == MouseButton.Right && (pressedButtons & MouseButtonMask.Left) != 0);

            if (touchesChord)
            {
                _isChordPanning = true;
                _isRightDragging = false;
                _suppressOrbitUntilRightRelease = true;
                return;
            }
        }
        else if (mouseButton.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            _isChordPanning = false;
            if (mouseButton.ButtonIndex == MouseButton.Right)
            {
                _isRightDragging = false;
                _suppressOrbitUntilRightRelease = false;
                return;
            }
        }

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
            float zoomInFactor = MathF.Pow(ZoomInFactor, _zoomSpeedMultiplier);
            ZoomTowardsCursor(mouseButton.Position, zoomInFactor);
        }
        else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
        {
            float zoomInFactor = MathF.Pow(ZoomInFactor, _zoomSpeedMultiplier);
            ZoomTowardsCursor(mouseButton.Position, 1.0f / zoomInFactor);
        }
    }

    private void HandleMouseMotion(InputEventMouseMotion mouseMotion)
    {
        bool chordHeld = (mouseMotion.ButtonMask & ChordPanMask) == ChordPanMask;
        if (chordHeld)
        {
            _isChordPanning = true;
            _isRightDragging = false;
            _suppressOrbitUntilRightRelease = true;
        }
        else
        {
            _isChordPanning = false;
        }

        if ((mouseMotion.ButtonMask & MouseButtonMask.Right) == 0)
        {
            _isRightDragging = false;
            _suppressOrbitUntilRightRelease = false;
        }

        if ((mouseMotion.ButtonMask & MouseButtonMask.Middle) == 0)
        {
            _isMiddleDragging = false;
        }

        if (_isRightDragging && !_isChordPanning && !_suppressOrbitUntilRightRelease)
        {
            _targetYawDegrees -= mouseMotion.Relative.X * MouseRotateSensitivity;
            ClearPendingZoomTarget();
        }

        if (_isMiddleDragging || _isChordPanning)
        {
            PanByScreenDelta(mouseMotion.Relative);
            ClearPendingZoomTarget();
        }
    }

    private void PanByScreenDelta(Vector2 relativeDelta)
    {
        float viewportHeight = MathF.Max(1.0f, GetViewport().GetVisibleRect().Size.Y);
        float worldPerPixel = (_currentOrthoSize / viewportHeight) * _panSpeedMultiplier;
        (Vector3 rightXZ, Vector3 forwardXZ) = GetCameraGroundAxes();
        _targetPosition += ((-rightXZ * relativeDelta.X) + (forwardXZ * relativeDelta.Y)) * worldPerPixel;
        ClampTargetsToPanBounds();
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
            float speed = PanUnitsPerSecond * _panSpeedMultiplier * _currentOrthoSize * dt;
            _targetPosition += ((rightXZ * pan.X) + (forwardXZ * pan.Y)) * speed;
            ClampTargetsToPanBounds();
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

    private void ClampTargetsToPanBounds()
    {
        WrapPlanetTargetX();
        if (_panBoundsResolver is null)
        {
            return;
        }

        CameraPanBounds bounds = _panBoundsResolver(_activeScale);
        if (bounds.ClampX)
        {
            _targetPosition.X = Math.Clamp(_targetPosition.X, bounds.MinX, bounds.MaxX);
            _smoothedTargetPosition.X = Math.Clamp(_smoothedTargetPosition.X, bounds.MinX, bounds.MaxX);
        }

        if (bounds.ClampZ)
        {
            _targetPosition.Z = Math.Clamp(_targetPosition.Z, bounds.MinZ, bounds.MaxZ);
            _smoothedTargetPosition.Z = Math.Clamp(_smoothedTargetPosition.Z, bounds.MinZ, bounds.MaxZ);
        }
    }
}
