using Civitas.Application.Localization;
using Civitas.Application.Services;
using Civitas.Core.Generation;
using Civitas.Core.Space;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private const string QuickSaveUserPath = "user://saves/quicksave.json";
    private const string LanguagePreferenceUserPath = "user://language.txt";

    private readonly SemaphoreSlim _languagePreferenceWriteLock = new(1, 1);
    private readonly object _languageSaveStateLock = new();
    private Task _pendingLanguageSaveTask = Task.CompletedTask;
    private bool _isQuittingLanguageSaves;
    private bool _isLanguageSubscribed;

    private static string ResolveQuickSavePath() =>
        ProjectSettings.GlobalizePath(QuickSaveUserPath);

    private static string ResolveLanguagePreferencePath() =>
        ProjectSettings.GlobalizePath(LanguagePreferenceUserPath);

    private static bool HasQuickSaveFile() =>
        File.Exists(ResolveQuickSavePath());

    private void SubscribeToLanguageChanges()
    {
        if (_isLanguageSubscribed)
        {
            return;
        }

        _compositionRoot.LocalizationService.LanguageChanged += OnLanguageChanged;
        _isLanguageSubscribed = true;
    }

    private void UnsubscribeFromLanguageChanges()
    {
        if (!_isLanguageSubscribed)
        {
            return;
        }

        _compositionRoot.LocalizationService.LanguageChanged -= OnLanguageChanged;
        _isLanguageSubscribed = false;
    }

    private void LoadSavedLanguagePreference()
    {
        try
        {
            string path = ResolveLanguagePreferencePath();
            if (!File.Exists(path))
            {
                return;
            }

            string raw = File.ReadAllText(path);
            if (CivitasLanguageExtensions.TryParseCultureCode(raw, out CivitasLanguage saved))
            {
                _compositionRoot.LocalizationService.SetLanguage(saved);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Unable to read language preference: {ex.Message}");
        }
    }

    private void ToggleLanguageFromPauseMenu()
    {
        if (_pauseMenu.IsBusy)
        {
            return;
        }

        ILocalizationService localization = _compositionRoot.LocalizationService;
        localization.SetLanguage(localization.CurrentLanguage.ToggleNext());
    }

    private void OnLanguageChanged(object? sender, CivitasLanguage language)
    {
        lock (_languageSaveStateLock)
        {
            if (!_isQuittingLanguageSaves)
            {
                _pendingLanguageSaveTask = SaveLatestLanguagePreferenceAsync();
            }
        }

        if (!IsInsideTree())
        {
            return;
        }

        void RefreshOnMainThread()
        {
            if (IsInsideTree() && !IsQueuedForDeletion() &&
                _hud is not null && _cameraRig is not null && _sceneBuilder is not null)
            {
                RefreshOpenLedger(_cameraRig.ActiveScale);
            }
        }

        if (OS.GetThreadCallerId() == OS.GetMainThreadId())
        {
            RefreshOnMainThread();
            return;
        }

        Callable.From(RefreshOnMainThread).CallDeferred();
    }

    private async Task SaveLatestLanguagePreferenceAsync()
    {
        try
        {
            await _languagePreferenceWriteLock.WaitAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        string? tempPath = null;
        try
        {
            CivitasLanguage latest = _compositionRoot.LocalizationService.CurrentLanguage;
            string path = ResolveLanguagePreferencePath();
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllTextAsync(tempPath, latest.ToCultureCode()).ConfigureAwait(false);
            File.Move(tempPath, path, overwrite: true);
            tempPath = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Unable to persist language preference: {ex.Message}");
        }
        finally
        {
            if (tempPath is not null)
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch (IOException)
                {
                    // Best-effort temp file cleanup.
                }
                catch (UnauthorizedAccessException)
                {
                    // Best-effort temp file cleanup.
                }
            }

            _languagePreferenceWriteLock.Release();
        }
    }

    private static string? ResolveSampleUniversePath()
    {
        string outputCandidate = Path.Combine(AppContext.BaseDirectory, "samples", "universe.json");
        if (File.Exists(outputCandidate))
        {
            return outputCandidate;
        }

        string? searchStart = ProjectSettings.GlobalizePath("res://");
        var dir = string.IsNullOrWhiteSpace(searchStart) ? null : new DirectoryInfo(searchStart);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "samples", "universe.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private void OpenPauseMenuAndLockCamera()
    {
        if (_hud.IsLedgerOpen)
        {
            CloseLedgerAndUnlockCamera();
        }

        CancelMovePathDrag();
        _pauseMenu.Open(
            _sceneBuilder.Campaign.TurnNumber,
            _activeSeed,
            _sceneBuilder.Campaign.ActivePlanetDescriptor.Name,
            _cameraRig.ActiveScale,
            HasQuickSaveFile(),
            ResolveSampleUniversePath() is not null);
        _cameraRig.SetNavigationLocked(true);
    }

    private void ClosePauseMenuAndUnlockCamera()
    {
        if (_pauseMenu.IsBusy)
        {
            return;
        }

        _pauseMenu.Close();
        _cameraRig.SetNavigationLocked(false);
    }

    private void HandlePauseMenuKey(Key keycode)
    {
        if (_pauseMenu.IsBusy)
        {
            return;
        }

        switch (keycode)
        {
            case Key.Escape:
                ClosePauseMenuAndUnlockCamera();
                break;
            case Key.S:
                QuickSaveFromPauseMenu();
                break;
            case Key.L:
                if (HasQuickSaveFile())
                {
                    QuickLoadFromPauseMenu();
                }

                break;
        }
    }

    private void QuickSaveFromPauseMenu()
    {
        if (!_pauseMenu.IsBusy)
        {
            _ = QuickSaveAsync();
        }
    }

    private void QuickLoadFromPauseMenu()
    {
        if (!_pauseMenu.IsBusy && HasQuickSaveFile())
        {
            _ = LoadCampaignFileAsync(ResolveQuickSavePath(), "pause.source_quicksave");
        }
    }

    private void LoadSampleFromPauseMenu()
    {
        if (!_pauseMenu.IsBusy && ResolveSampleUniversePath() is { } samplePath)
        {
            _ = LoadCampaignFileAsync(samplePath, "pause.source_sample");
        }
    }

    private void NewGameFromPauseMenu()
    {
        if (!_pauseMenu.IsBusy)
        {
            _ = NewGameFromPauseMenuAsync();
        }
    }

    private void QuitFromPauseMenu()
    {
        CancelPendingBackgroundTasks();
        Task pendingSave;
        lock (_languageSaveStateLock)
        {
            _isQuittingLanguageSaves = true;
            pendingSave = _pendingLanguageSaveTask;
        }

        UnsubscribeFromLanguageChanges();
        if (pendingSave.IsCompleted)
        {
            GetTree().Quit();
            return;
        }

        _pauseMenu.SetBusy(true);
        _ = QuitAfterPendingLanguageSaveAsync(pendingSave);
    }

    private async Task QuitAfterPendingLanguageSaveAsync(Task pendingSave)
    {
        try
        {
            await pendingSave.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            // Best-effort flush before exiting.
        }

        if (IsInsideTree() && !IsQueuedForDeletion())
        {
            GetTree().Quit();
        }
    }

    private void CancelPendingBackgroundTasks()
    {
        CancellationTokenSource? activeRegen = _regenerationCts;
        _regenerationCts = null;
        activeRegen?.Cancel();

        CancellationTokenSource? activeSaveLoad = _saveLoadCts;
        _saveLoadCts = null;
        activeSaveLoad?.Cancel();
    }

    private async Task QuickSaveAsync()
    {
        CancellationTokenSource? previous = _saveLoadCts;
        var nextCts = new CancellationTokenSource();
        _saveLoadCts = nextCts;
        if (previous is not null)
        {
            await previous.CancelAsync().ConfigureAwait(true);
        }

        ILocalizationService localization = _compositionRoot.LocalizationService;
        _pauseMenu.SetBusyLocalized(true, "pause.status_saving");
        try
        {
            _sceneBuilder.Campaign.SetActiveScale(_cameraRig.ActiveScale);
            CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(_sceneBuilder.Campaign) with
            {
                ShowcaseFigures = _sceneBuilder.CaptureShowcaseFiguresForActiveSession(),
            };
            string quickSavePath = ResolveQuickSavePath();

            await _compositionRoot.CampaignSaveService
                .SaveAsync(snapshot, quickSavePath, nextCts.Token)
                .ConfigureAwait(true);

            if (!ReferenceEquals(_saveLoadCts, nextCts) || !IsInsideTree())
            {
                return;
            }

            _pauseMenu.UpdateContext(
                _sceneBuilder.Campaign.TurnNumber,
                _activeSeed,
                _sceneBuilder.Campaign.ActivePlanetDescriptor.Name,
                _cameraRig.ActiveScale,
                hasQuickSave: true,
                hasSampleUniverse: ResolveSampleUniversePath() is not null);
            string timestamp = DateTime.Now.ToString("HH:mm:ss", localization.CurrentLanguage.GetCultureInfo());
            _pauseMenu.SetLocalizedStatus(
                "pause.status_saved",
                isError: false,
                isSuccess: true,
                snapshot.TurnNumber,
                snapshot.SeedValue,
                timestamp);
        }
        catch (OperationCanceledException)
        {
            // Superseded by another save/load request or scene exit.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (IsInsideTree())
            {
                _pauseMenu.SetLocalizedStatus(
                    "pause.status_save_failed",
                    isError: true,
                    isSuccess: false,
                    ex.Message);
            }
        }
        finally
        {
            if (ReferenceEquals(_saveLoadCts, nextCts))
            {
                _saveLoadCts = null;
                if (IsInsideTree())
                {
                    _pauseMenu.SetBusy(false);
                }
            }

            nextCts.Dispose();
        }
    }

    private async Task LoadCampaignFileAsync(string filePath, string sourceKey)
    {
        CancellationTokenSource? pendingRegen = _regenerationCts;
        _regenerationCts = null;
        if (pendingRegen is not null)
        {
            await pendingRegen.CancelAsync().ConfigureAwait(true);
        }

        CancellationTokenSource? previous = _saveLoadCts;
        var nextCts = new CancellationTokenSource();
        _saveLoadCts = nextCts;
        if (previous is not null)
        {
            await previous.CancelAsync().ConfigureAwait(true);
        }

        ILocalizationService localization = _compositionRoot.LocalizationService;
        _pauseMenu.SetBusyLocalizedWithResourceArg(true, "pause.status_loading", sourceKey);
        try
        {
            if (!File.Exists(filePath))
            {
                _pauseMenu.UpdateContext(
                    _sceneBuilder.Campaign.TurnNumber,
                    _activeSeed,
                    _sceneBuilder.Campaign.ActivePlanetDescriptor.Name,
                    _cameraRig.ActiveScale,
                    HasQuickSaveFile(),
                    ResolveSampleUniversePath() is not null);
                _pauseMenu.SetLocalizedStatusWithResourceArg(
                    "pause.status_not_found",
                    sourceKey,
                    isError: true,
                    isSuccess: false);
                return;
            }

            CampaignSaveSnapshot snapshot = await _compositionRoot.CampaignSaveService
                .LoadAsync(filePath, nextCts.Token)
                .ConfigureAwait(true);

            MultiScaleCampaignSession restored = await Task
                .Run(() => _compositionRoot.CampaignRestoreService.RestoreSession(snapshot), nextCts.Token)
                .ConfigureAwait(true);

            if (!ReferenceEquals(_saveLoadCts, nextCts) || !IsInsideTree())
            {
                return;
            }

            ApplyRestoredCampaign(restored, snapshot.ShowcaseFigures);

            string timestamp = DateTime.Now.ToString("HH:mm:ss", localization.CurrentLanguage.GetCultureInfo());
            _pauseMenu.SetLocalizedStatus(
                "pause.status_loaded",
                isError: false,
                isSuccess: true,
                restored.TurnNumber,
                restored.WorldSeed,
                timestamp);
            _pauseMenu.Close();
            _cameraRig.SetNavigationLocked(false);
        }
        catch (OperationCanceledException)
        {
            // Superseded by another save/load request or scene exit.
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException or ArgumentException or KeyNotFoundException)
        {
            if (IsInsideTree())
            {
                _pauseMenu.SetLocalizedStatus(
                    "pause.status_load_failed",
                    isError: true,
                    isSuccess: false,
                    ex.Message);
            }
        }
        finally
        {
            if (ReferenceEquals(_saveLoadCts, nextCts))
            {
                _saveLoadCts = null;
                if (IsInsideTree())
                {
                    _pauseMenu.SetBusy(false);
                }
            }

            nextCts.Dispose();
        }
    }

    private async Task NewGameFromPauseMenuAsync()
    {
        _pauseMenu.SetBusyLocalized(true, "pause.status_generating");
        try
        {
            bool generated = await RegenerateNewSeedAsync().ConfigureAwait(true);
            if (!IsInsideTree())
            {
                return;
            }

            if (generated)
            {
                _pauseMenu.SetLocalizedStatus("pause.status_new_game_ok", isError: false, isSuccess: true);
                _pauseMenu.Close();
                _cameraRig.SetNavigationLocked(false);
            }
            else
            {
                _pauseMenu.SetLocalizedStatus("pause.status_new_game_failed", isError: true);
            }
        }
        finally
        {
            if (IsInsideTree())
            {
                _pauseMenu.SetBusy(false);
            }
        }
    }

    private void ApplyRestoredCampaign(
        MultiScaleCampaignSession restored,
        IReadOnlyList<ShowcaseFigureSaveEntry>? showcaseFigures = null)
    {
        _isSettlerSelected = false;
        _selectedPlanetUnitId = null;
        _pendingAttackUnitId = null;
        _unitActionStatusMessage = null;
        _selectedSpaceUnitId = null;
        _activeCityTool = CityBuildTool.Inspect;
        _citySelectedCoord = null;
        _cityStatusMessage = null;
        CancelMovePathDrag();
#if DEBUG
        _figureToolbox.CancelDrag();
#endif

        _activeSeed = restored.WorldSeed;
        _sceneBuilder.ApplyCampaign(restored.WorldSeed, restored);
        _sceneBuilder.RestoreShowcaseFiguresForActiveSession(showcaseFigures);
        _compositionRoot.UndoRedoService.Clear("load_campaign");
        _compositionRoot.CampaignEventLog.Clear();
        restored.Events.Clear();

        MapScale targetScale = restored.ActiveScale;
        if (targetScale == MapScale.City)
        {
            if (_sceneBuilder.HasAnySettlement && _sceneBuilder.TrySelectActiveCity())
            {
                _citySelectedCoord = _sceneBuilder.ActiveCityMap?.TownHallCoord;
            }
            else
            {
                targetScale = MapScale.Planet;
            }
        }

        RemoveChild(_cityLayer);
        _cityLayer.QueueFree();
        if (GodotObject.IsInstanceValid(_planetLayer))
        {
            _planetLayer.GetParent()?.RemoveChild(_planetLayer);
            if (!_planetLayer.IsQueuedForDeletion())
            {
                _planetLayer.QueueFree();
            }
        }
        RemoveChild(_starSystemLayer);
        _starSystemLayer.QueueFree();
        RemoveChild(_galaxyLayer);
        _galaxyLayer.QueueFree();

        _selectedPlanetUnitId = _sceneBuilder.Session.Units.Count > 0 ? _sceneBuilder.Session.Units[0].Id : null;
        _isSettlerSelected = _selectedPlanetUnitId.HasValue && _sceneBuilder.Session.Settler.IsAlive;
        _selectedCoord = _selectedPlanetUnitId.HasValue
            ? _sceneBuilder.Session.Units[0].Position
            : _sceneBuilder.Session.Settler.Position;
        if (!restored.ActivePlanetSession.Settler.IsAlive &&
            restored.ActivePlanetSession.Units.Count == 0 &&
            restored.ActivePlanetSession.Settlements.Count > 0)
        {
            foreach (int tileIndex in restored.ActivePlanetSession.Settlements.Keys)
            {
                _selectedCoord = HexCoord.FromOffset(
                    tileIndex % _sceneBuilder.PlanetDimensions.Width,
                    tileIndex / _sceneBuilder.PlanetDimensions.Width);
                break;
            }
        }

        _starSystemSelectedCoord = _sceneBuilder.StarSystemMap.EarthCoord;
        _galaxySelectedCoord = _sceneBuilder.GalaxyMap.HomeSystemCoord;
        RebuildWorldLayerNodes();

        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _cityLayer.Visible = targetScale == MapScale.City;
        _planetLayer.Visible = targetScale == MapScale.Planet;
        _starSystemLayer.Visible = targetScale == MapScale.StarSystem;
        _galaxyLayer.Visible = targetScale == MapScale.Galaxy;
        _cameraRig.JumpToScale(targetScale);
        _isSymbolic2DMode = ShouldUseSymbolic2DMode();
        _sceneBuilder.SetSymbolic2DMode(
            _isSymbolic2DMode,
            _selectedCoord,
            _isSettlerSelected,
            _selectedSpaceUnitId,
            _citySelectedCoord,
            _selectedPlanetUnitId,
            _starSystemSelectedCoord,
            _galaxySelectedCoord);
        ApplySkinEnvironmentAndLighting(targetScale);
        RefreshOpenLedger(targetScale);
    }
}
