using Civitas.Application.Presentation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class MultiScaleCameraRig
{
    private const MouseButtonMask ChordPanMask = MouseButtonMask.Left | MouseButtonMask.Right;

    internal void SuppressYawKeyEUntilRelease() =>
        _suppressedYawKeyE = true;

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
                _isMiddleDragging = false;
                _isRightDragging = false;
                _isAltRightOrbiting = false;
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
                _isAltRightOrbiting = false;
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
            bool altOrbit = mouseButton.Pressed && (mouseButton.AltPressed || Input.IsKeyPressed(Key.Alt));
            if (mouseButton.Pressed && !altOrbit && (_suppressRightDragOrbitResolver?.Invoke() ?? false))
            {
                _isRightDragging = false;
                _isAltRightOrbiting = false;
                return;
            }

            _isRightDragging = mouseButton.Pressed;
            _isAltRightOrbiting = altOrbit;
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
            _isMiddleDragging = false;
            _isRightDragging = false;
            _isAltRightOrbiting = false;
            _suppressOrbitUntilRightRelease = true;
        }
        else
        {
            _isChordPanning = false;
        }

        if ((mouseMotion.ButtonMask & MouseButtonMask.Right) == 0)
        {
            _isRightDragging = false;
            _isAltRightOrbiting = false;
            _suppressOrbitUntilRightRelease = false;
        }

        if ((mouseMotion.ButtonMask & MouseButtonMask.Middle) == 0)
        {
            _isMiddleDragging = false;
        }

        bool isOrbitDrag =
            _isMiddleDragging ||
            (_isRightDragging && !_isChordPanning && (!_suppressOrbitUntilRightRelease || _isAltRightOrbiting));
        if (_isChordPanning)
        {
            PanByScreenDelta(mouseMotion.Relative);
            ClearPendingZoomTarget();
        }
        else if (isOrbitDrag)
        {
            OrbitByScreenDelta(mouseMotion.Relative);
            ClearPendingZoomTarget();
        }
    }

    private void OrbitByScreenDelta(Vector2 relativeDelta)
    {
        _targetYawDegrees -= relativeDelta.X * MouseRotateSensitivity;
        if (_viewMode == CameraViewMode.Isometric25D)
        {
            _targetPitchDegrees = CameraOrientationMath.ClampPitchDegrees(
                _activeScale,
                _targetPitchDegrees + (relativeDelta.Y * MousePitchSensitivity));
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

        if (Input.IsKeyPressed(Key.E) && !_suppressedYawKeyE)
        {
            _targetYawDegrees -= YawDegreesPerSecond * dt;
            ClearPendingZoomTarget();
        }

        if (_viewMode == CameraViewMode.Isometric25D)
        {
            float pitchDirection = 0.0f;
            if (Input.IsKeyPressed(Key.Pageup))
            {
                pitchDirection += 1.0f;
            }

            if (Input.IsKeyPressed(Key.Pagedown))
            {
                pitchDirection -= 1.0f;
            }

            if (pitchDirection != 0.0f)
            {
                _targetPitchDegrees = CameraOrientationMath.ClampPitchDegrees(
                    _activeScale,
                    _targetPitchDegrees + (pitchDirection * PitchDegreesPerSecond * dt));
                ClearPendingZoomTarget();
            }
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

    private void UpdatePlanetOrthoBoundsAndExitIntent()
    {
        if (_activeScale != MapScale.Planet)
        {
            _pendingPlanetScaleExit = false;
            return;
        }

        float effectiveMaxOrtho = GetEffectivePlanetMaxOrthoSize();
        if (_pendingPlanetScaleExit)
        {
            if (_targetOrthoSize > effectiveMaxOrtho)
            {
                return;
            }

            _pendingPlanetScaleExit = false;
        }

        if (_targetOrthoSize > effectiveMaxOrtho)
        {
            _targetOrthoSize = effectiveMaxOrtho;
        }

        if (_currentOrthoSize > effectiveMaxOrtho)
        {
            _currentOrthoSize = effectiveMaxOrtho;
        }
    }

    private float GetEffectivePlanetMaxOrthoSize()
    {
        if (_planetMaxOrthoSizeResolver is null)
        {
            return PlanetMaxOrthoSize;
        }

        float aspectRatio = GetViewportAspectRatio();
        float renderedPitch = float.IsFinite(_currentPitchDegrees)
            ? Math.Clamp(
                _currentPitchDegrees,
                CameraOrientationMath.GetPitchBounds(MapScale.Planet).MinPitchDegrees,
                TopDownPitchDegrees)
            : IsometricPitchDegrees;
        float pitchDegreesForWrap = MathF.Min(IsometricPitchDegrees, renderedPitch);
        float worstCasePitchRad = Mathf.DegToRad(pitchDegreesForWrap);
        float resolved = _planetMaxOrthoSizeResolver(aspectRatio, worstCasePitchRad, PlanetMaxOrthoSize, PlanetMinOrthoSize);
        return float.IsFinite(resolved)
            ? Math.Clamp(resolved, PlanetMinOrthoSize, PlanetMaxOrthoSize)
            : PlanetMaxOrthoSize;
    }

    private float GetEffectivePlanetExitMaxOrthoSize() =>
        PlanetWrapCoverageCalculator.ComputePlanetToStarSystemExitOrthoSize(
            GetEffectivePlanetMaxOrthoSize(),
            PlanetMaxOrthoSize,
            PlanetExitToStarSystemTargetMaxOrthoSize);

    private float GetEffectivePlanetLandingOrthoSize() =>
        PlanetWrapCoverageCalculator.ComputeStarSystemToPlanetLandingOrthoSize(
            GetEffectivePlanetMaxOrthoSize(),
            PlanetMaxOrthoSize,
            StarSystemToPlanetLandingOrthoSize,
            PlanetMinOrthoSize);

    private float GetViewportAspectRatio()
    {
        Viewport? viewport = GetViewport();
        if (viewport is null)
        {
            return 16.0f / 9.0f;
        }

        Vector2 size = viewport.GetVisibleRect().Size;
        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0.0f || size.Y <= 0.0f)
        {
            return 16.0f / 9.0f;
        }

        return size.X / size.Y;
    }

    private (float MinOrtho, float MaxOrtho) GetComfortableOrthoBounds(MapScale scale) => scale switch
    {
        MapScale.City => (CityMinOrthoSize, CityMaxOrthoSize),
        MapScale.Planet => (PlanetMinOrthoSize, GetEffectivePlanetMaxOrthoSize()),
        MapScale.StarSystem => (StarSystemMinOrthoSize, StarSystemMaxOrthoSize),
        MapScale.Galaxy => (GalaxyMinOrthoSize, GalaxyMaxOrthoSize),
        _ => (PlanetMinOrthoSize, GetEffectivePlanetMaxOrthoSize()),
    };

    private static float? GetDrillDownBreakTargetOrthoSize(MapScale scale) => scale switch
    {
        MapScale.Planet => PlanetEnterCityTargetMinOrthoSize,
        MapScale.StarSystem => StarSystemEnterPlanetTargetMinOrthoSize,
        MapScale.Galaxy => GalaxyEnterStarSystemTargetMinOrthoSize,
        _ => null,
    };

    private float? GetExitUpBreakTargetOrthoSize(MapScale scale) => scale switch
    {
        MapScale.City => CityExitToPlanetTargetMaxOrthoSize,
        MapScale.Planet => GetEffectivePlanetExitMaxOrthoSize(),
        MapScale.StarSystem => StarSystemExitToGalaxyTargetMaxOrthoSize,
        _ => null,
    };

    private (float MinOrtho, float MaxOrtho) GetProgressBounds(MapScale scale) => scale switch
    {
        MapScale.City => (CityMinOrthoSize, CityMaxOrthoSize),
        MapScale.Planet => (PlanetEnterCityThresholdOrthoSize, GetEffectivePlanetMaxOrthoSize()),
        MapScale.StarSystem => (StarSystemEnterPlanetThresholdOrthoSize, StarSystemMaxOrthoSize),
        MapScale.Galaxy => (GalaxyEnterStarSystemThresholdOrthoSize, GalaxyMaxOrthoSize),
        _ => (PlanetEnterCityThresholdOrthoSize, GetEffectivePlanetMaxOrthoSize()),
    };

    private Vector3 GetWrappedRenderTargetPosition()
    {
        if (_activeScale != MapScale.Planet || _planetWrapPeriodXResolver is null)
        {
            return _smoothedTargetPosition;
        }

        float periodX = _planetWrapPeriodXResolver();
        if (periodX <= 0.0f)
        {
            return _smoothedTargetPosition;
        }

        float centerX = _worldCenterResolver().X;
        float minX = centerX - (periodX * 0.5f);
        float wrappedX = WrapPeriodicCoordinate(_smoothedTargetPosition.X, minX, periodX);
        return new Vector3(wrappedX, _smoothedTargetPosition.Y, _smoothedTargetPosition.Z);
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

        if (_targetPosition.X >= minX && _targetPosition.X < maxX)
        {
            return false;
        }

        float wrappedX = WrapPeriodicCoordinate(_targetPosition.X, minX, periodX);
        float shift = wrappedX - _targetPosition.X;
        if (shift != 0.0f)
        {
            _targetPosition.X = wrappedX;
            _smoothedTargetPosition.X += shift;
            return true;
        }

        return false;
    }

    private static float WrapPeriodicCoordinate(float value, float minValue, float period)
    {
        float offset = (value - minValue) % period;
        if (offset < 0.0f)
        {
            offset += period;
        }

        float wrapped = minValue + offset;
        return wrapped >= minValue + period ? minValue : wrapped;
    }
}
