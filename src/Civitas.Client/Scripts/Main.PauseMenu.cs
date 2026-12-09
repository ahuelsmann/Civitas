using System.Globalization;
using Civitas.Application.Services;
using Civitas.Core.Generation;
using Civitas.Core.Space;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private const string QuickSaveUserPath = "user://saves/quicksave.json";

    private static string ResolveQuickSavePath() =>
        ProjectSettings.GlobalizePath(QuickSaveUserPath);

    private static bool HasQuickSaveFile() =>
        File.Exists(ResolveQuickSavePath());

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
            _ = LoadCampaignFileAsync(ResolveQuickSavePath(), "quicksave");
        }
    }

    private void LoadSampleFromPauseMenu()
    {
        if (!_pauseMenu.IsBusy && ResolveSampleUniversePath() is { } samplePath)
        {
            _ = LoadCampaignFileAsync(samplePath, "sample universe.json");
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
        GetTree().Quit();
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

        _pauseMenu.SetBusy(true, "Saving campaign...");
        try
        {
            _sceneBuilder.Campaign.SetActiveScale(_cameraRig.ActiveScale);
            CampaignSaveSnapshot snapshot = CampaignSaveSnapshot.FromCampaign(_sceneBuilder.Campaign);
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
            string timestamp = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            _pauseMenu.SetStatus(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Saved Turn {snapshot.TurnNumber} (Seed {snapshot.SeedValue}) — {timestamp}"),
                isError: false,
                isSuccess: true);
        }
        catch (OperationCanceledException)
        {
            // Superseded by another save/load request or scene exit.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (IsInsideTree())
            {
                _pauseMenu.SetStatus(
                    string.Create(CultureInfo.InvariantCulture, $"Save failed: {ex.Message}"),
                    isError: true);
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

    private async Task LoadCampaignFileAsync(string filePath, string sourceLabel)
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

        _pauseMenu.SetBusy(true, string.Create(CultureInfo.InvariantCulture, $"Loading {sourceLabel}..."));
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
                _pauseMenu.SetStatus(
                    string.Create(CultureInfo.InvariantCulture, $"Save file '{sourceLabel}' not found."),
                    isError: true);
                return;
            }

            CampaignSaveSnapshot snapshot = await _compositionRoot.CampaignSaveService
                .LoadAsync(filePath, nextCts.Token)
                .ConfigureAwait(true);

            var seed = new WorldSeed(snapshot.SeedValue);
            CampaignGenerationRequest generationDefaults = _sceneBuilder.CreateGenerationRequest(seed);
            MultiScaleCampaignSession restored = await Task
                .Run(() => _compositionRoot.CampaignRestoreService.RestoreSession(snapshot, generationDefaults), nextCts.Token)
                .ConfigureAwait(true);

            if (!ReferenceEquals(_saveLoadCts, nextCts) || !IsInsideTree())
            {
                return;
            }

            ApplyRestoredCampaign(restored);

            string timestamp = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            _pauseMenu.SetStatus(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Loaded Turn {restored.TurnNumber} (Seed {restored.WorldSeed}) — {timestamp}"),
                isError: false,
                isSuccess: true);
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
                _pauseMenu.SetStatus(
                    string.Create(CultureInfo.InvariantCulture, $"Load failed: {ex.Message}"),
                    isError: true);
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
        _pauseMenu.SetBusy(true, "Generating fresh world...");
        try
        {
            bool generated = await RegenerateNewSeedAsync().ConfigureAwait(true);
            if (!IsInsideTree())
            {
                return;
            }

            if (generated)
            {
                _pauseMenu.SetStatus("Started new campaign.", isError: false, isSuccess: true);
                _pauseMenu.Close();
                _cameraRig.SetNavigationLocked(false);
            }
            else
            {
                _pauseMenu.SetStatus("New game generation failed or was cancelled.", isError: true);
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

    private void ApplyRestoredCampaign(MultiScaleCampaignSession restored)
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

        _activeSeed = restored.WorldSeed;
        _sceneBuilder.ApplyCampaign(restored.WorldSeed, restored);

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
        RemoveChild(_planetLayer);
        _planetLayer.QueueFree();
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
