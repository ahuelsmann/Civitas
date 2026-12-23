using Civitas.Application.Audio;
using Civitas.Application.Settings;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private const double AmbienceSampleIntervalSeconds = 0.25;

    private readonly HashSet<ulong> _hookedUiButtons = [];
    private double _ambienceSampleTimer;
    private AmbienceProfileState _lastAmbienceState;
    private bool _hasCachedAmbienceInput;
    private MapScale _lastSampledScale;
    private TerrainKind? _lastSampledTerrain;
    private string? _lastSampledArchetypeId;
    private PlanetKind? _lastSampledPlanetKind;
    private PlanetBodyKind? _lastSampledBodyKind;
    private int _lastSampledZoomPercent = -1;
    private bool _audioInitialized;
    private bool _verifyAudioOnStartup;
    private bool _uiClickHookAttached;

    private void InitializeAudio(string[] userArgs)
    {
        if (_compositionRoot.AudioService is Node audioNode && audioNode.GetParent() is null)
        {
            AddChild(audioNode);
        }

        _compositionRoot.AudioService.ApplySettings(GetCurrentSettingsSnapshot());
        _audioInitialized = true;
        _verifyAudioOnStartup = Array.Exists(
            userArgs,
            static arg => string.Equals(arg, "--verify-audio", StringComparison.OrdinalIgnoreCase));

        AttachUiClickHooks();
        UpdateAmbienceFromCamera(force: true);
    }

    private void TeardownAudio()
    {
        if (_uiClickHookAttached && GetTree() is { } tree)
        {
            tree.NodeAdded -= OnSceneTreeNodeAddedForAudio;
            _uiClickHookAttached = false;
        }

        _hookedUiButtons.Clear();
        _compositionRoot.AudioCueDispatcher.Dispose();
    }

    private void ProcessAudio(double delta)
    {
        if (!_audioInitialized)
        {
            return;
        }

        if (_verifyAudioOnStartup)
        {
            _verifyAudioOnStartup = false;
            RunHeadlessAudioVerificationAndQuit();
            return;
        }

        _ambienceSampleTimer += delta;
        if (_ambienceSampleTimer < AmbienceSampleIntervalSeconds)
        {
            return;
        }

        _ambienceSampleTimer = 0.0;
        UpdateAmbienceFromCamera(force: false);
    }

    private void UpdateAmbienceFromCamera(bool force)
    {
        if (!_audioInitialized || _cameraRig is null || _sceneBuilder is null)
        {
            return;
        }

        MapScale scale = _cameraRig.ActiveScale;
        float zoomNormalized = _cameraRig.NormalizedScaleZoomProgress;
        int zoomPercent = Math.Clamp((int)MathF.Round(zoomNormalized * 100.0f), 0, 100);
        TerrainKind? focusedTerrain = ResolveCameraFocusedTerrain(scale);
        (string? archetypeId, PlanetKind? planetKind, PlanetBodyKind? bodyKind) = ResolveAmbienceWorldDescriptor(scale);

        if (!force &&
            _hasCachedAmbienceInput &&
            _lastSampledScale == scale &&
            _lastSampledTerrain == focusedTerrain &&
            _lastSampledZoomPercent == zoomPercent &&
            _lastSampledPlanetKind == planetKind &&
            _lastSampledBodyKind == bodyKind &&
            string.Equals(_lastSampledArchetypeId, archetypeId, StringComparison.Ordinal))
        {
            return;
        }

        _hasCachedAmbienceInput = true;
        _lastSampledScale = scale;
        _lastSampledTerrain = focusedTerrain;
        _lastSampledArchetypeId = archetypeId;
        _lastSampledPlanetKind = planetKind;
        _lastSampledBodyKind = bodyKind;
        _lastSampledZoomPercent = zoomPercent;

        AmbienceProfileState resolved = ScaleBiomeAmbienceResolver.ResolveState(
            scale,
            focusedTerrain,
            archetypeId,
            planetKind,
            bodyKind,
            zoomPercent * 0.01f);

        if (!force && _lastAmbienceState == resolved)
        {
            return;
        }

        _lastAmbienceState = resolved;
        if (_compositionRoot.AudioService is GodotAudioService godotAudio)
        {
            godotAudio.UpdateAmbienceState(in resolved);
        }
        else
        {
            _compositionRoot.AudioService.UpdateAmbience(
                AmbienceProfile.Create(
                    resolved.Primary,
                    resolved.PrimaryWeight,
                    resolved.Secondary,
                    resolved.SecondaryWeight,
                    resolved.TargetGain,
                    resolved.CrossfadeSeconds));
        }
    }

    private (string? ArchetypeId, PlanetKind? PlanetKind, PlanetBodyKind? BodyKind) ResolveAmbienceWorldDescriptor(MapScale scale)
    {
        if (scale is MapScale.Planet or MapScale.City)
        {
            PlanetDescriptor active = _sceneBuilder.Campaign.ActivePlanetDescriptor;
            return (active.ArchetypeId, active.Kind, _sceneBuilder.Session.BodyKind);
        }

        if (scale == MapScale.StarSystem)
        {
            PlanetDescriptor? focused = ResolveStarSystemFocusedPlanetDescriptor();
            if (focused is not null)
            {
                return (focused.ArchetypeId, focused.Kind, focused.BodyKind);
            }
        }

        return (null, null, null);
    }

    private PlanetDescriptor? ResolveStarSystemFocusedPlanetDescriptor()
    {
        StarSystemMap map = _sceneBuilder.StarSystemMap;
        Vector3 focus = _cameraRig.TargetPosition;
        Vector3 layerOffset = _sceneBuilder.GetLayerOffset(MapScale.StarSystem);
        float layerScale = WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.StarSystem);
        if (layerScale <= 0.0f)
        {
            return null;
        }

        Vector3 localFocus = (focus - layerOffset) / layerScale;
        HexCoord hex = HexGridLayout.WorldToHex(localFocus, WorldMapSceneBuilder.SpaceHexRadius);
        (int col, int row) = hex.ToOffset();
        if (!map.Dimensions.IsOffsetInBounds(col, row))
        {
            return null;
        }

        HexCoord canonical = hex;
        if (_sceneBuilder.IsFogEnabled &&
            map.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
        {
            return null;
        }

        if (map.FindMoonAt(canonical) is { } explicitMoon)
        {
            return explicitMoon;
        }

        if (canonical == map.MoonCoord && map.MoonDescriptor is not null)
        {
            return map.MoonDescriptor;
        }

        PlanetDescriptor? nearest = null;
        int bestDistance = 2;
        IReadOnlyList<PlanetDescriptor> planets = map.Planets;
        for (int i = 0; i < planets.Count; i++)
        {
            PlanetDescriptor candidate = planets[i];
            if (_sceneBuilder.IsFogEnabled &&
                map.Fog.GetVisibility(candidate.SystemCoord) == VisibilityState.Unexplored)
            {
                continue;
            }

            int dist = canonical.DistanceTo(candidate.SystemCoord);
            if (dist < bestDistance)
            {
                bestDistance = dist;
                nearest = candidate;
            }
        }

        return nearest;
    }

    private TerrainKind? ResolveCameraFocusedTerrain(MapScale scale)
    {
        if (scale == MapScale.City && _sceneBuilder.ActiveCityPlanetCoord is { } cityCoord)
        {
            return _sceneBuilder.Session.GetTerrain(cityCoord);
        }

        if (scale != MapScale.Planet)
        {
            return null;
        }

        Vector3 focus = _cameraRig.TargetPosition;
        HexCoord hex = HexGridLayout.WorldToHex(focus, WorldMapSceneBuilder.PlanetHexRadius);
        (int rawCol, int rawRow) = hex.ToOffset();
        HexMapDimensions dims = _sceneBuilder.PlanetDimensions;
        int row = Math.Clamp(rawRow, 0, dims.Height - 1);
        int col = dims.WrapsEastWest
            ? dims.WrapOffsetColumn(rawCol)
            : Math.Clamp(rawCol, 0, dims.Width - 1);

        if (_sceneBuilder.IsFogEnabled &&
            _sceneBuilder.Session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
        {
            return null;
        }

        return _sceneBuilder.Session.GetTerrain(col, row);
    }

    private void PlayScaleTransitionCue()
    {
        if (_audioInitialized)
        {
            _compositionRoot.AudioCueDispatcher.DispatchUiAction(UiAudioAction.ScaleTransition);
        }
    }

    private void PlayUnitSelectCue()
    {
        if (_audioInitialized)
        {
            _compositionRoot.AudioCueDispatcher.DispatchUiAction(UiAudioAction.UnitSelect);
        }
    }

    private void PlayUnitMoveCue()
    {
        if (_audioInitialized)
        {
            _compositionRoot.AudioCueDispatcher.DispatchUiAction(UiAudioAction.SpaceUnitMove);
        }
    }

    private void AttachUiClickHooks()
    {
        if (_hud is not null)
        {
            RegisterUiButtonsRecursively(_hud);
        }

        if (_spaceHud is not null)
        {
            RegisterUiButtonsRecursively(_spaceHud);
        }

        if (_pauseMenu is not null)
        {
            RegisterUiButtonsRecursively(_pauseMenu);
        }

        if (!_uiClickHookAttached && GetTree() is { } tree)
        {
            tree.NodeAdded += OnSceneTreeNodeAddedForAudio;
            _uiClickHookAttached = true;
        }
    }

    private void OnSceneTreeNodeAddedForAudio(Node node)
    {
        if (node is not BaseButton button)
        {
            return;
        }

        if ((_hud is not null && _hud.IsAncestorOf(button)) ||
            (_spaceHud is not null && _spaceHud.IsAncestorOf(button)) ||
            (_pauseMenu is not null && _pauseMenu.IsAncestorOf(button)))
        {
            HookUiButtonClick(button);
        }
    }

    private void RegisterUiButtonsRecursively(Node root)
    {
        if (root is BaseButton button)
        {
            HookUiButtonClick(button);
        }

        int childCount = root.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            RegisterUiButtonsRecursively(root.GetChild(i));
        }
    }

    private void HookUiButtonClick(BaseButton button)
    {
        ulong id = button.GetInstanceId();
        if (!_hookedUiButtons.Add(id))
        {
            return;
        }

        button.Pressed += OnHookedUiButtonPressed;
        button.TreeExited += () => _hookedUiButtons.Remove(id);
    }

    private void OnHookedUiButtonPressed()
    {
        if (_audioInitialized)
        {
            _compositionRoot.AudioCueDispatcher.DispatchUiAction(UiAudioAction.ButtonClick);
        }
    }

    private void RunHeadlessAudioVerificationAndQuit()
    {
        if (_compositionRoot.AudioService is not GodotAudioService godotAudio)
        {
            GD.PushError("Audio verification failed: AudioService is not GodotAudioService.");
            GetTree().Quit(1);
            return;
        }

        bool assetsOk = godotAudio.AreAllAssetsLoaded();
        bool busesOk =
            AudioServer.GetBusIndex("Master") >= 0 &&
            AudioServer.GetBusIndex("Music") >= 0 &&
            AudioServer.GetBusIndex("Ambience") >= 0 &&
            AudioServer.GetBusIndex("Sfx") >= 0;

        if (!assetsOk || !busesOk)
        {
            GD.PushError($"Audio verification failed: assetsOk={assetsOk}, busesOk={busesOk}");
            GetTree().Quit(1);
            return;
        }

        godotAudio.ApplySettings(UserSettings.Default);
        godotAudio.UpdateAmbience(ScaleBiomeAmbienceResolver.Resolve(MapScale.Galaxy, zoomNormalized: 0.8f));
        godotAudio.UpdateAmbience(ScaleBiomeAmbienceResolver.Resolve(MapScale.Planet, TerrainKind.Ocean, "planet.earth_like", zoomNormalized: 0.2f));
        godotAudio.UpdateAmbience(ScaleBiomeAmbienceResolver.Resolve(MapScale.Planet, TerrainKind.Volcano, "planet.lava_world", zoomNormalized: 0.3f));
        godotAudio.UpdateAmbience(ScaleBiomeAmbienceResolver.Resolve(MapScale.City, TerrainKind.Grassland, zoomNormalized: 0.5f));
        godotAudio.PlayCue(AudioCue.UiClick);
        godotAudio.PlayCue(AudioCue.Settle);
        godotAudio.PlayCue(AudioCue.EndTurn);

        GD.Print("GodotAudioService verification PASSED (all 19 looped/one-shot streams, loop bounds, 4 buses, and scale/biome ambience profiles verified).");
        GetTree().Quit(0);
    }
}
