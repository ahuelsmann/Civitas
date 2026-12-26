using Civitas.Application.Localization;
using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private (Viewport.Msaa Msaa, Viewport.Scaling3DModeEnum ScalingMode, float Scale,
        DirectionalLight3D.ShadowMode ShadowMode, float ShadowDistance)? _graphicsBeforePlanetPreset;

    private void ApplyPlanetGraphicsPreset(bool usePreset)
    {
        if (usePreset == _graphicsBeforePlanetPreset.HasValue)
        {
            return;
        }

        Viewport viewport = GetViewport();
        if (usePreset)
        {
            _graphicsBeforePlanetPreset = (viewport.Msaa3D, viewport.Scaling3DMode, viewport.Scaling3DScale,
                _sunLight.DirectionalShadowMode, _sunLight.DirectionalShadowMaxDistance);
            viewport.Msaa3D = Viewport.Msaa.Msaa2X;
            if (RenderingServer.GetCurrentRenderingMethod() == "forward_plus")
            {
                viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr;
            }

            viewport.Scaling3DScale = 0.75f;
            _sunLight.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits;
            _sunLight.DirectionalShadowMaxDistance = 90f;
        }
        else if (_graphicsBeforePlanetPreset is { } previous)
        {
            viewport.Msaa3D = previous.Msaa;
            viewport.Scaling3DMode = previous.ScalingMode;
            viewport.Scaling3DScale = previous.Scale;
            _sunLight.DirectionalShadowMode = previous.ShadowMode;
            _sunLight.DirectionalShadowMaxDistance = previous.ShadowDistance;
            _graphicsBeforePlanetPreset = null;
        }
    }

    private const string LegacyLanguagePreferenceUserPath = "user://language.txt";

    private readonly object _settingsSaveStateLock = new();
    private Task _pendingSettingsSaveTask = Task.CompletedTask;
    private bool _isQuittingSettingsSaves;
    private UserSettings? _desiredSettings;
    private long _desiredRevision;
    private UserSettings? _lastAppliedSettings;

    private UserSettings LoadStartupUserSettings()
    {
        GodotAudioService.EnsureAudioBuses();

        UserSettings loaded;
        try
        {
            loaded = Task.Run(LoadOrMigrateStartupSettingsAsync)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Unable to read user settings: {ex.Message}");
            loaded = UserSettings.Default;
        }

        _desiredSettings = loaded;
        _compositionRoot.LocalizationService.SetLanguage(loaded.GetLanguage());
        CivitasUiTheme.SetActiveTheme(loaded.UiThemeId);
        ApplyResponsiveUiScale(loaded.UiScalePercent);
        ApplyAudioSettings(loaded);
        ApplyWindowStartMode(loaded.WindowStartMode);
        return loaded;
    }

    private async Task<UserSettings> LoadOrMigrateStartupSettingsAsync()
    {
        string settingsPath = ProjectSettings.GlobalizePath(CivitasClientCompositionRoot.UserSettingsResourcePath);
        bool hadSettingsFile = File.Exists(settingsPath);
        UserSettings loaded = await _compositionRoot.UserSettingsService.LoadAsync().ConfigureAwait(false);
        if (hadSettingsFile)
        {
            return loaded;
        }

        string legacyPath = ProjectSettings.GlobalizePath(LegacyLanguagePreferenceUserPath);
        if (!File.Exists(legacyPath))
        {
            return loaded;
        }

        string raw = await File.ReadAllTextAsync(legacyPath).ConfigureAwait(false);
        if (!CivitasLanguageExtensions.TryParseCultureCode(raw, out CivitasLanguage legacyLanguage))
        {
            return loaded;
        }

        UserSettings migrated = loaded with { LanguageCode = legacyLanguage.ToCultureCode() };
        try
        {
            await _compositionRoot.UserSettingsService.SaveAsync(migrated).ConfigureAwait(false);
            return _compositionRoot.UserSettingsService.Current;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            GD.PushWarning($"Unable to save migrated language setting: {ex.Message}");
            return migrated;
        }
    }

    private void ApplyStartupSceneAndCameraSettings(UserSettings settings)
    {
        _hud.SetCompassAlignNorthCallback(AlignToNorthFromAction);
        _cameraRig.SetViewMode(settings.GetCameraViewMode(), immediate: true);
        _cameraRig.SetNavigationSpeeds(settings.ZoomSpeed, settings.PanSpeed);
        _sceneBuilder.SetTerrainSurfaceStyle(settings.TerrainSurfaceStyle);
        _sceneBuilder.SetDayNightDurations(settings.GetDayNightCycleDurations());
        _sceneBuilder.SetDayNightMode(ResolveTimeOfDayMode(settings.DayNightCycleMode), immediate: true);
        _sceneBuilder.UpdateDayNightAndWeather(0.0, _cameraRig.ActiveScale, _sunLight, _fillLight, _worldEnvironment, _cameraRig.OrthoSize);
        _desiredSettings = settings;
        _lastAppliedSettings = settings;
    }

    private UserSettings GetCurrentSettingsSnapshot() =>
        _desiredSettings ?? _compositionRoot.UserSettingsService.Current;

    private void PreviewUserSettingsFromPauseMenu(UserSettings preview)
    {
        CivitasUiTheme.SetActiveTheme(preview.UiThemeId);
        ApplyResponsiveUiScale(preview.UiScalePercent);
        ApplyAudioSettings(preview);
        _cameraRig?.SetNavigationSpeeds(preview.ZoomSpeed, preview.PanSpeed);
        if (_sceneBuilder is not null && _cameraRig is not null)
        {
            var previewDurations = preview.GetDayNightCycleDurations();
            if (!_sceneBuilder.DayNightWeather.Durations.Equals(previewDurations))
            {
                _sceneBuilder.SetDayNightDurations(previewDurations);
                _sceneBuilder.UpdateDayNightAndWeather(0.0, _cameraRig.ActiveScale, _sunLight, _fillLight, _worldEnvironment, _cameraRig.OrthoSize);
            }
        }
    }

    private void UpdateUserSettingsFromPauseMenu(
        Func<UserSettings, UserSettings> updater,
        bool showSavedStatus = true)
    {
        UserSettings next = updater(GetCurrentSettingsSnapshot()).Normalize();
        _desiredSettings = next;
        long revision = ++_desiredRevision;
        ApplyLiveUserSettings(next, forceAll: false);

        Task<UserSettings> saveTask;
        lock (_settingsSaveStateLock)
        {
            if (_isQuittingSettingsSaves)
            {
                return;
            }

            saveTask = QueueSettingsSaveLocked(_pendingSettingsSaveTask, next);
            _pendingSettingsSaveTask = saveTask;
        }

        _ = ObserveSettingsMutationAsync(saveTask, revision, showSavedStatus ? "pause.settings.status_saved" : null);
    }

    private void ResetUserSettingsFromPauseMenu()
    {
        UserSettings defaults = UserSettings.Default;
        _desiredSettings = defaults;
        long revision = ++_desiredRevision;
        ApplyLiveUserSettings(defaults, forceAll: true);
        _pauseMenu.SyncSettingsValues(defaults);

        Task<UserSettings> resetTask;
        lock (_settingsSaveStateLock)
        {
            if (_isQuittingSettingsSaves)
            {
                return;
            }

            resetTask = QueueSettingsResetLocked(_pendingSettingsSaveTask);
            _pendingSettingsSaveTask = resetTask;
        }

        _ = ObserveSettingsMutationAsync(resetTask, revision, "pause.settings.status_reset");
    }

    private async Task<UserSettings> QueueSettingsSaveLocked(
        Task previousTask,
        UserSettings target)
    {
        await AwaitPreviousSettingsTaskSafeAsync(previousTask).ConfigureAwait(false);
        await _compositionRoot.UserSettingsService.SaveAsync(target).ConfigureAwait(false);
        return _compositionRoot.UserSettingsService.Current;
    }

    private async Task<UserSettings> QueueSettingsResetLocked(Task previousTask)
    {
        await AwaitPreviousSettingsTaskSafeAsync(previousTask).ConfigureAwait(false);
        return await _compositionRoot.UserSettingsService.ResetToDefaultsAsync().ConfigureAwait(false);
    }

    private static async Task AwaitPreviousSettingsTaskSafeAsync(Task previousTask)
    {
        if (previousTask.IsCompleted)
        {
            return;
        }

        try
        {
            await previousTask.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or OperationCanceledException)
        {
            // Previous persistence failure must not block subsequent updates.
        }
    }

    private async Task ObserveSettingsMutationAsync(
        Task<UserSettings> mutationTask,
        long revision,
        string? statusKey)
    {
        try
        {
            _ = await mutationTask.ConfigureAwait(true);
            if (!IsInsideTree() || IsQueuedForDeletion())
            {
                return;
            }

            if (_desiredRevision == revision &&
                !string.IsNullOrWhiteSpace(statusKey) &&
                _pauseMenu.IsSettingsOpen)
            {
                _pauseMenu.SetLocalizedStatus(statusKey, isError: false, isSuccess: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            GD.PushWarning($"Unable to persist user settings: {ex.Message}");
            if (!IsInsideTree() || IsQueuedForDeletion())
            {
                return;
            }

            if (_desiredRevision == revision)
            {
                UserSettings rollback = _compositionRoot.UserSettingsService.Current;
                UserSettings effectiveRollback = _pauseMenu.ApplyActiveSliderValue(rollback);
                _desiredSettings = effectiveRollback;
                ApplyLiveUserSettings(effectiveRollback, forceAll: true);
                _pauseMenu.SyncSettingsValues(rollback, preserveActiveSlider: true);

                if (_pauseMenu.IsSettingsOpen)
                {
                    _pauseMenu.SetLocalizedStatus(
                        "pause.settings.status_error",
                        isError: true,
                        isSuccess: false,
                        ex.Message);
                }
            }
        }
    }

    private void ApplyLiveUserSettings(UserSettings settings, bool forceAll)
    {
        _compositionRoot.LocalizationService.SetLanguage(settings.GetLanguage());
        CivitasUiTheme.SetActiveTheme(settings.UiThemeId);
        if (forceAll || _lastAppliedSettings?.UiScalePercent != settings.UiScalePercent)
        {
            ApplyResponsiveUiScale(settings.UiScalePercent);
        }

        if (_cameraRig is not null)
        {
            if (forceAll || !string.Equals(_lastAppliedSettings?.DefaultViewMode, settings.DefaultViewMode, StringComparison.Ordinal))
            {
                _cameraRig.SetViewMode(settings.GetCameraViewMode(), immediate: false);
            }

            _cameraRig.SetNavigationSpeeds(settings.ZoomSpeed, settings.PanSpeed);

            if (forceAll || !string.Equals(_lastAppliedSettings?.TerrainSurfaceStyle, settings.TerrainSurfaceStyle, StringComparison.Ordinal))
            {
                _sceneBuilder?.SetTerrainSurfaceStyle(settings.TerrainSurfaceStyle);
            }

            bool dayNightModeChanged = forceAll ||
                !string.Equals(_lastAppliedSettings?.DayNightCycleMode, settings.DayNightCycleMode, StringComparison.Ordinal);
            bool dayNightDurationsChanged = forceAll ||
                _lastAppliedSettings is null ||
                !_lastAppliedSettings.GetDayNightCycleDurations().Equals(settings.GetDayNightCycleDurations());

            if (dayNightDurationsChanged)
            {
                _sceneBuilder?.SetDayNightDurations(settings.GetDayNightCycleDurations());
            }

            if (dayNightModeChanged)
            {
                _sceneBuilder?.SetDayNightMode(ResolveTimeOfDayMode(settings.DayNightCycleMode), immediate: false);
            }

            if (dayNightModeChanged || dayNightDurationsChanged)
            {
                _sceneBuilder?.UpdateDayNightAndWeather(0.0, _cameraRig.ActiveScale, _sunLight, _fillLight, _worldEnvironment, _cameraRig.OrthoSize);
            }
        }

        ApplyAudioSettings(settings);

        if (forceAll || !string.Equals(_lastAppliedSettings?.WindowStartMode, settings.WindowStartMode, StringComparison.Ordinal))
        {
            ApplyWindowStartMode(settings.WindowStartMode);
        }

        _lastAppliedSettings = settings;
    }

    private void ApplyAudioSettings(UserSettings settings) =>
        _compositionRoot.AudioService.ApplySettings(settings);

    private static void ApplyWindowStartMode(string windowStartMode)
    {
        if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        DisplayServer.WindowMode targetMode = windowStartMode switch
        {
            UserSettings.WindowWindowed => DisplayServer.WindowMode.Windowed,
            UserSettings.WindowFullscreen => DisplayServer.WindowMode.Fullscreen,
            _ => DisplayServer.WindowMode.Maximized,
        };

        if (DisplayServer.WindowGetMode() != targetMode)
        {
            DisplayServer.WindowSetMode(targetMode);
        }
    }

    private static TimeOfDayMode ResolveTimeOfDayMode(string dayNightCycleMode) =>
        dayNightCycleMode switch
        {
            UserSettings.DayNightDay => TimeOfDayMode.Day,
            UserSettings.DayNightDusk => TimeOfDayMode.Dusk,
            UserSettings.DayNightNight => TimeOfDayMode.Night,
            UserSettings.DayNightDawn => TimeOfDayMode.Dawn,
            _ => TimeOfDayMode.AutoCycle,
        };

    private Task BeginQuittingSettingsSaves()
    {
        lock (_settingsSaveStateLock)
        {
            _isQuittingSettingsSaves = true;
            return _pendingSettingsSaveTask;
        }
    }

    private bool WaitForPendingSettingsSaveBeforeDispose()
    {
        Task pending;
        lock (_settingsSaveStateLock)
        {
            _isQuittingSettingsSaves = true;
            pending = _pendingSettingsSaveTask;
        }

        if (pending.IsCompleted)
        {
            return true;
        }

        try
        {
            Task.Run(() => pending.WaitAsync(TimeSpan.FromSeconds(2)))
                .GetAwaiter()
                .GetResult();
            return pending.IsCompleted;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or OperationCanceledException or InvalidOperationException)
        {
            // Best-effort flush before disposing UserSettingsService.
            return pending.IsCompleted;
        }
    }
}
