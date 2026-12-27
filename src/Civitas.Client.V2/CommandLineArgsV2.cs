using Civitas.Client.V2.Camera;
using Civitas.Client.V2.Rendering;
using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2;

internal sealed record LaunchOptionsV2(
    CameraPresetV2 CameraPreset,
    AtmosphereModeV2 AtmosphereMode,
    string? CapturePath,
    bool DemoValley,
    bool AutoSettle,
    SceneScaleV2 Scale,
    WorldThemeV2 Theme,
    bool OpenF6,
    bool OpenF1,
    bool OpenPause,
    bool ShowYields)
{
    public static LaunchOptionsV2 Parse()
    {
        CameraPresetV2 cameraPreset = CameraPresetV2.Mid;
        AtmosphereModeV2 atmosphereMode = AtmosphereModeV2.NordicDay;
        string? capturePath = null;
        bool demoValley = false;
        bool autoSettle = false;
        SceneScaleV2 scale = SceneScaleV2.Planet;
        WorldThemeV2 theme = WorldThemeV2.Earth;
        bool openF6 = false;
        bool openF1 = false;
        bool openPause = false;
        bool showYields = false;

        string[] allArgs = [.. OS.GetCmdlineArgs(), .. OS.GetCmdlineUserArgs()];
        foreach (string arg in allArgs)
        {
            if (arg.StartsWith("--camera=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--camera=".Length..].Trim().ToUpperInvariant();
                cameraPreset = val switch
                {
                    "STRATEGIC" => CameraPresetV2.Strategic,
                    "HERO" => CameraPresetV2.Hero,
                    _ => CameraPresetV2.Mid,
                };
            }
            else if (arg.StartsWith("--atmosphere=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--atmosphere=".Length..].Trim();
                atmosphereMode = string.Equals(val, "dusk", StringComparison.OrdinalIgnoreCase)
                    ? AtmosphereModeV2.NordicDusk
                    : AtmosphereModeV2.NordicDay;
            }
            else if (arg.StartsWith("--scene=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--scene=".Length..].Trim().ToUpperInvariant();
                scale = val switch
                {
                    "CITY" or "STADT" => SceneScaleV2.City,
                    "SYSTEM" or "SOLARSYSTEM" or "STERNSYSTEM" => SceneScaleV2.SolarSystem,
                    "GALAXY" or "GALAXIE" => SceneScaleV2.Galaxy,
                    _ => SceneScaleV2.Planet,
                };
            }
            else if (arg.StartsWith("--world=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--world=".Length..].Trim().ToUpperInvariant();
                theme = val switch
                {
                    "MARS" => WorldThemeV2.Mars,
                    "MOON" or "LUNA" or "MOND" => WorldThemeV2.Moon,
                    "EXOPLANET" or "EXO" => WorldThemeV2.Exoplanet,
                    _ => WorldThemeV2.Earth,
                };
            }
            else if (arg.StartsWith("--capture-preview=", StringComparison.OrdinalIgnoreCase))
            {
                capturePath = arg["--capture-preview=".Length..].Trim();
            }
            else if (string.Equals(arg, "--demo-valley", StringComparison.OrdinalIgnoreCase))
            {
                demoValley = true;
            }
            else if (string.Equals(arg, "--auto-settle", StringComparison.OrdinalIgnoreCase))
            {
                autoSettle = true;
            }
            else if (string.Equals(arg, "--open-f6", StringComparison.OrdinalIgnoreCase))
            {
                openF6 = true;
            }
            else if (string.Equals(arg, "--open-f1", StringComparison.OrdinalIgnoreCase))
            {
                openF1 = true;
            }
            else if (string.Equals(arg, "--open-pause", StringComparison.OrdinalIgnoreCase))
            {
                openPause = true;
            }
            else if (string.Equals(arg, "--yields", StringComparison.OrdinalIgnoreCase))
            {
                showYields = true;
            }
        }

        return new LaunchOptionsV2(
            cameraPreset,
            atmosphereMode,
            capturePath,
            demoValley,
            autoSettle,
            scale,
            theme,
            openF6,
            openF1,
            openPause,
            showYields);
    }
}
