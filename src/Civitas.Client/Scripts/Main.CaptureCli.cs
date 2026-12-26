using System;
using System.Globalization;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private void ApplyCaptureCameraCliFlagsIfRequested(string[] userArgs)
    {
        bool focusInnerTrio = Array.Exists(
            userArgs,
            static arg => string.Equals(arg, "--focus=inner-trio", StringComparison.OrdinalIgnoreCase));
        float? orthoOverride = null;
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--ortho=", StringComparison.OrdinalIgnoreCase) &&
                float.TryParse(
                    arg["--ortho=".Length..].Trim(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out float parsed) &&
                float.IsFinite(parsed) &&
                parsed > 0.0f)
            {
                orthoOverride = parsed;
                break;
            }
        }

        if (focusInnerTrio || orthoOverride.HasValue)
        {
            Vector3 target = focusInnerTrio && _cameraRig.ActiveScale == MapScale.StarSystem
                ? _sceneBuilder.GetStarSystemInnerTrioFocusCenter()
                : _cameraRig.TargetPosition;
            _cameraRig.FocusAtImmediate(target, orthoOverride ?? _cameraRig.OrthoSize);
        }

        if (_cameraRig.ActiveScale == MapScale.Planet &&
            Array.Exists(userArgs, static arg => string.Equals(arg, "--yield-overlay", StringComparison.OrdinalIgnoreCase)))
        {
            _isYieldOverlayEnabled = true;
            MarkYieldOverlayDirty();
        }
    }
}
