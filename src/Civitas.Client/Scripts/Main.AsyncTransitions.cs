using System.Diagnostics;
using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private sealed class ManagedCts : IDisposable
    {
        private readonly object _sync = new();
        private readonly CancellationTokenSource _cts = new();
        private bool _disposed;

        public CancellationToken Token => _cts.Token;

        public bool IsCancellationRequested => _cts.IsCancellationRequested;

        public void Cancel()
        {
            lock (_sync)
            {
                if (!_disposed && !_cts.IsCancellationRequested)
                {
                    _cts.Cancel();
                }
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _cts.Dispose();
            }
        }
    }

    private readonly object _asyncNavLock = new();
    private ManagedCts? _planetTransitionCts;
    private (HexCoord SystemCoord, HexCoord PlanetCoord)? _pendingPlanetTransitionTarget;
    private ManagedCts? _neighborPrewarmCts;
    private bool _isNeighborPrewarmInDelayPhase;
    private (HexCoord SystemCoord, HexCoord CenterPlanetCoord)? _lastPrewarmTarget;
    private int _navigationVersion;
    private long _lastScaleTransitionTimestamp;
    private bool _suppressNextPlanetRefreshInOnScaleChanged;
    private PlanetMap? _renderedPlanetMap;

    private bool IsPendingScaleTransition(MapScale scale)
    {
        if (scale != MapScale.StarSystem)
        {
            return false;
        }

        lock (_asyncNavLock)
        {
            return _planetTransitionCts is not null && !_planetTransitionCts.IsCancellationRequested;
        }
    }

    private void ApplyPlanetMarsCliFlagIfRequested(string[] userArgs)
    {
        if (Array.Exists(userArgs, static arg => string.Equals(arg, "--planet=mars", StringComparison.OrdinalIgnoreCase)) &&
            _sceneBuilder.Campaign.HomeStarSystemSession.Map.MarsCoord is { } marsCoord)
        {
            TryPrepareSwitchToPlanet(marsCoord);
            _cameraRig.JumpToScale(MapScale.Planet);
        }
    }

    private void ApplyRevealGalaxyCliFlagIfRequested(string[] userArgs)
    {
        if (Array.Exists(userArgs, static arg =>
                string.Equals(arg, "--reveal-galaxy", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arg, "--demo-galaxy", StringComparison.OrdinalIgnoreCase)))
        {
            _sceneBuilder.Campaign.RevealAllSystemsAndBodiesForDemo();
            _sceneBuilder.RefreshStarSystemDynamicVisuals(_starSystemSelectedCoord, _selectedSpaceUnitId);
            _sceneBuilder.RefreshGalaxyDynamicVisuals(_galaxySelectedCoord, _selectedSpaceUnitId);
        }
    }

    private void RecordScaleTransitionTimestamp()
    {
        Interlocked.Exchange(ref _lastScaleTransitionTimestamp, Stopwatch.GetTimestamp());
    }

    private bool HasPendingForegroundTransition()
    {
        lock (_asyncNavLock)
        {
            return _planetTransitionCts is not null && !_planetTransitionCts.IsCancellationRequested;
        }
    }

    private bool CancelActiveNeighborPrewarm()
    {
        ManagedCts? activePrewarm;
        lock (_asyncNavLock)
        {
            activePrewarm = _neighborPrewarmCts;
            _neighborPrewarmCts = null;
            _isNeighborPrewarmInDelayPhase = false;
        }

        if (activePrewarm is null)
        {
            return false;
        }

        activePrewarm.Cancel();
        return true;
    }

    private void DeferOrRestartNeighborPrewarm(MapScale activeScale)
    {
        RecordScaleTransitionTimestamp();
        bool shouldRestart = false;
        lock (_asyncNavLock)
        {
            if (_neighborPrewarmCts is null || _neighborPrewarmCts.IsCancellationRequested)
            {
                return;
            }

            if (_isNeighborPrewarmInDelayPhase)
            {
                return;
            }

            shouldRestart = true;
        }

        if (shouldRestart && CancelActiveNeighborPrewarm())
        {
            ScheduleDeferredNeighborPrewarmIfReady(activeScale);
        }
    }

    private void ScheduleDeferredNeighborPrewarmIfReady(MapScale activeScale)
    {
        if (!PlanetTransitionCachePolicy.CanStartPrewarm(activeScale, HasPendingForegroundTransition()) ||
            !ReferenceEquals(_renderedPlanetMap, _sceneBuilder.PlanetMap))
        {
            return;
        }

        HexCoord currentSystemCoord = _sceneBuilder.Campaign.ActiveStarSystemCoord;
        HexCoord centerCoord = _lastPrewarmTarget is { } lastTarget && lastTarget.SystemCoord == currentSystemCoord
            ? lastTarget.CenterPlanetCoord
            : _sceneBuilder.Campaign.ActivePlanetCoord;
        ScheduleNeighborPlanetPrewarm(centerCoord);
    }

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
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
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
    }
    private void CancelPlanetAndPrewarmTasks()
    {
        ManagedCts? activeTransition;
        ManagedCts? activePrewarm;
        lock (_asyncNavLock)
        {
            _navigationVersion++;
            activeTransition = _planetTransitionCts;
            _planetTransitionCts = null;
            _pendingPlanetTransitionTarget = null;
            activePrewarm = _neighborPrewarmCts;
            _neighborPrewarmCts = null;
            _isNeighborPrewarmInDelayPhase = false;
            _lastPrewarmTarget = null;
        }

        activeTransition?.Cancel();
        activePrewarm?.Cancel();
    }

    private async Task<bool> SwitchToPlanetAsync(
        HexCoord systemPlanetCoord,
        bool jumpToPlanetScale,
        bool clearUndoOnSwitch = true)
    {
        HexCoord currentSystemCoord = _sceneBuilder.Campaign.ActiveStarSystemCoord;
        var targetKey = (currentSystemCoord, systemPlanetCoord);
        var nextCts = new ManagedCts();
        ManagedCts? previousTransition;
        ManagedCts? previousPrewarm;
        int startNavVersion;
        lock (_asyncNavLock)
        {
            if (_planetTransitionCts is not null &&
                !_planetTransitionCts.IsCancellationRequested &&
                _pendingPlanetTransitionTarget == targetKey)
            {
                nextCts.Dispose();
                return false;
            }

            previousTransition = _planetTransitionCts;
            _planetTransitionCts = nextCts;
            _pendingPlanetTransitionTarget = targetKey;
            previousPrewarm = _neighborPrewarmCts;
            _neighborPrewarmCts = null;
            _isNeighborPrewarmInDelayPhase = false;
            startNavVersion = _navigationVersion;
        }

        previousTransition?.Cancel();
        previousPrewarm?.Cancel();

        if (!IsInsideTree() || IsQueuedForDeletion())
        {
            ReleaseTransitionCts(nextCts);
            return false;
        }

        long startCampaignGen = _sceneBuilder.CampaignGeneration;
        HexCoord startSystemCoord = _sceneBuilder.Campaign.ActiveStarSystemCoord;
        var profiler = new ScaleTransitionProfiler("SwitchToPlanetAsync " + systemPlanetCoord.ToString());
        bool allowUnexplored = !_sceneBuilder.IsFogEnabled;

        try
        {
            if (!_sceneBuilder.Campaign.TryCreatePlanetPreparationSpec(
                    systemPlanetCoord,
                    allowUnexplored,
                    out PlanetSurfacePreparationSpec spec))
            {
                return false;
            }

            PlanetMap? existingMap = null;
            TerrainKind[]? terrainSnapshot = null;
            bool[]? borderSnapshot = null;
            bool bypassOffThreadPrepare = false;
            if (spec.IsAlreadyMaterialized)
            {
                if (spec.PlanetCoord == _sceneBuilder.Campaign.HomeStarSystemSession.Map.EarthCoord &&
                    spec.StarSystemCoord == _sceneBuilder.Campaign.GalaxySession.Map.HomeSystemCoord)
                {
                    existingMap = _sceneBuilder.Campaign.HomePlanetMap;
                }
                else if (_sceneBuilder.Campaign.ActiveStarSystemSession.TryGetOrCreatePlanetSurface(
                             spec.PlanetCoord,
                             out ColonizedBody? existingBody,
                             allowUnexplored) &&
                         existingBody is not null)
                {
                    existingMap = existingBody.Map;
                }
            }

            if (spec.IsAlreadyMaterialized &&
                existingMap is not null &&
                ReferenceEquals(existingMap, _renderedPlanetMap) &&
                ReferenceEquals(existingMap, _sceneBuilder.PlanetMap) &&
                !_planetVisualsDirtyWhileOffPlanet &&
                _sceneBuilder.IsActivePlanetLayerReadyForFastReentry())
            {
                bool prevSettler = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
                (HexCoord?, bool, int?) prevSelection = (_selectedCoord, prevSettler, _selectedPlanetUnitId);

                CancelMovePathDrag();
                _sceneBuilder.ClearActiveCitySelection();
                _citySelectedCoord = null;
                _cityStatusMessage = null;
                _selectedSpaceUnitId = null;
                SyncActivePlanetSelection();

                bool nextSettler = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
                if (prevSelection != (_selectedCoord, nextSettler, _selectedPlanetUnitId))
                {
                    _sceneBuilder.RefreshPlanetDynamicVisuals(_selectedCoord, nextSettler, _selectedPlanetUnitId);
                }

                profiler.Mark("offThreadPrepare");
                if (jumpToPlanetScale)
                {
                    _suppressNextPlanetRefreshInOnScaleChanged = true;
                    try
                    {
                        _cameraRig.JumpToScale(MapScale.Planet);
                    }
                    finally
                    {
                        _suppressNextPlanetRefreshInOnScaleChanged = false;
                    }
                }

                RefreshHudAndWorld(refreshPlanetVisuals: false);
                profiler.Mark("mainThreadAttach");
                profiler.Report();

                RecordScaleTransitionTimestamp();
                ScheduleNeighborPlanetPrewarm(spec.PlanetCoord);
                return true;
            }

            if (spec.IsAlreadyMaterialized && existingMap is not null)
            {
                bypassOffThreadPrepare = PlanetTransitionCachePolicy.CanBypassOffThreadPreparation(
                    spec.IsAlreadyMaterialized,
                    _sceneBuilder.HasValidCachedPlanetLayer(spec, existingMap));
                if (!bypassOffThreadPrepare)
                {
                    PlanetTurnSession? existingSession =
                        spec.PlanetCoord == _sceneBuilder.Campaign.HomeStarSystemSession.Map.EarthCoord &&
                        spec.StarSystemCoord == _sceneBuilder.Campaign.GalaxySession.Map.HomeSystemCoord
                            ? _sceneBuilder.Campaign.HomePlanetSession
                            : _sceneBuilder.Campaign.ActiveStarSystemSession.TryGetOrCreatePlanetSurface(
                                  spec.PlanetCoord,
                                  out ColonizedBody? bodyForSnapshot,
                                  allowUnexplored)
                                ? bodyForSnapshot?.Session
                                : null;
                    if (existingSession is not null)
                    {
                        terrainSnapshot = ContinuousTerrainField.SnapshotTerrain(existingSession);
                        borderSnapshot = BiomePropMeshBuilder.SnapshotBorderTiles(existingSession.BorderGrid);
                    }
                }
            }

            WorldMapSceneBuilder.PreparedPlanetSceneData? prepared = null;
            PlanetMap targetPlanetMap;
            if (bypassOffThreadPrepare && existingMap is not null)
            {
                targetPlanetMap = existingMap;
            }
            else
            {
                prepared = await _sceneBuilder
                    .PreparePlanetSceneDataAsync(spec, existingMap, terrainSnapshot, borderSnapshot, nextCts.Token)
                    .ConfigureAwait(true);
                if (prepared is null)
                {
                    return false;
                }

                targetPlanetMap = prepared.Map;
            }

            if (!IsTransitionStillCurrent(nextCts, startCampaignGen, startSystemCoord, startNavVersion, jumpToPlanetScale))
            {
                return false;
            }

            profiler.Mark("offThreadPrepare");

            var previousSession = _sceneBuilder.Session;
            if (!_sceneBuilder.Campaign.TrySelectPreparedPlanet(spec, targetPlanetMap, allowUnexplored))
            {
                return false;
            }

            bool sessionChanged = !ReferenceEquals(previousSession, _sceneBuilder.Session);
            if (clearUndoOnSwitch && sessionChanged)
            {
                _compositionRoot.UndoRedoService.Clear("switch_planet");
            }

            CancelMovePathDrag();
            _sceneBuilder.ClearActiveCitySelection();
            _citySelectedCoord = null;
            _cityStatusMessage = null;
            _selectedSpaceUnitId = null;
            SyncActivePlanetSelection();
            RebuildActivePlanetLayer(prepared, trustCachedStaticEntry: bypassOffThreadPrepare);

            if (jumpToPlanetScale || (_cameraRig.ActiveScale == MapScale.Planet && sessionChanged))
            {
                _suppressNextPlanetRefreshInOnScaleChanged = true;
                try
                {
                    _cameraRig.JumpToScale(MapScale.Planet);
                }
                finally
                {
                    _suppressNextPlanetRefreshInOnScaleChanged = false;
                }
            }

            RefreshHudAndWorld(refreshPlanetVisuals: false);
            profiler.Mark("mainThreadAttach");
            profiler.Report();

            RecordScaleTransitionTimestamp();
            ScheduleNeighborPlanetPrewarm(spec.PlanetCoord);
            return true;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer planet, scale, or campaign navigation request.
            return false;
        }
        finally
        {
            ReleaseTransitionCts(nextCts);
        }
    }

    private async Task PrepareAndAttachCurrentActivePlanetAsync()
    {
        var nextCts = new ManagedCts();
        ManagedCts? previousTransition;
        ManagedCts? previousPrewarm;
        lock (_asyncNavLock)
        {
            previousTransition = _planetTransitionCts;
            _planetTransitionCts = nextCts;
            _pendingPlanetTransitionTarget = null;
            previousPrewarm = _neighborPrewarmCts;
            _neighborPrewarmCts = null;
        }

        previousTransition?.Cancel();
        previousPrewarm?.Cancel();

        if (!IsInsideTree() || IsQueuedForDeletion())
        {
            ReleaseTransitionCts(nextCts);
            return;
        }

        long startCampaignGen = _sceneBuilder.CampaignGeneration;
        PlanetMap targetMap = _sceneBuilder.PlanetMap;
        HexCoord targetSystemCoord = _sceneBuilder.Campaign.IsOnHomePlanet
            ? _sceneBuilder.Campaign.GalaxySession.Map.HomeSystemCoord
            : _sceneBuilder.Campaign.ActiveStarSystemCoord;
        HexCoord targetPlanetCoord = _sceneBuilder.Campaign.IsOnHomePlanet
            ? _sceneBuilder.Campaign.HomeStarSystemSession.Map.EarthCoord
            : _sceneBuilder.Campaign.ActivePlanetCoord;
        var spec = new PlanetSurfacePreparationSpec(
            targetSystemCoord,
            targetPlanetCoord,
            _sceneBuilder.Campaign.ActivePlanetDescriptor,
            _sceneBuilder.Session.BodyKind,
            targetMap.Dimensions,
            IsAlreadyMaterialized: true,
            PlanetArchetypeId: targetMap.PlanetArchetypeId,
            PreserveLegacyKindWhenImplicit: false);
        TerrainKind[] terrainSnapshot = ContinuousTerrainField.SnapshotTerrain(_sceneBuilder.Session);
        bool[] borderSnapshot = BiomePropMeshBuilder.SnapshotBorderTiles(_sceneBuilder.Session.BorderGrid);

        try
        {
            WorldMapSceneBuilder.PreparedPlanetSceneData? prepared = await _sceneBuilder
                .PreparePlanetSceneDataAsync(spec, targetMap, terrainSnapshot, borderSnapshot, nextCts.Token)
                .ConfigureAwait(true);

            if (prepared is null ||
                !IsInsideTree() ||
                IsQueuedForDeletion() ||
                nextCts.IsCancellationRequested ||
                _sceneBuilder.CampaignGeneration != startCampaignGen ||
                !ReferenceEquals(_sceneBuilder.PlanetMap, targetMap) ||
                _cameraRig.ActiveScale == MapScale.Galaxy)
            {
                return;
            }

            lock (_asyncNavLock)
            {
                if (!ReferenceEquals(_planetTransitionCts, nextCts))
                {
                    return;
                }
            }

            RebuildActivePlanetLayer(prepared);
            RefreshHudAndWorld(refreshPlanetVisuals: false);
            RecordScaleTransitionTimestamp();
            ScheduleNeighborPlanetPrewarm(_sceneBuilder.Campaign.ActivePlanetCoord);
        }
        catch (OperationCanceledException)
        {
            // Cancelled cleanly on scale/system/campaign change.
        }
        finally
        {
            ReleaseTransitionCts(nextCts);
        }
    }

    private bool IsTransitionStillCurrent(
        ManagedCts cts,
        long startCampaignGen,
        HexCoord startSystemCoord,
        int startNavVersion,
        bool jumpToPlanetScale)
    {
        if (!IsInsideTree() || IsQueuedForDeletion() || cts.IsCancellationRequested)
        {
            return false;
        }

        lock (_asyncNavLock)
        {
            if (!ReferenceEquals(_planetTransitionCts, cts))
            {
                return false;
            }

            if (jumpToPlanetScale && _navigationVersion != startNavVersion)
            {
                return false;
            }
        }

        if (_sceneBuilder.CampaignGeneration != startCampaignGen ||
            _sceneBuilder.Campaign.ActiveStarSystemCoord != startSystemCoord ||
            _cameraRig.ActiveScale == MapScale.Galaxy)
        {
            return false;
        }

        return true;
    }

    private void ReleaseTransitionCts(ManagedCts cts)
    {
        bool clearedActiveAndNoPrewarm = false;
        lock (_asyncNavLock)
        {
            if (ReferenceEquals(_planetTransitionCts, cts))
            {
                _planetTransitionCts = null;
                _pendingPlanetTransitionTarget = null;
                clearedActiveAndNoPrewarm = _neighborPrewarmCts is null;
            }
        }

        cts.Dispose();
        if (clearedActiveAndNoPrewarm && IsInsideTree() && !IsQueuedForDeletion() && _cameraRig is not null)
        {
            ScheduleDeferredNeighborPrewarmIfReady(_cameraRig.ActiveScale);
        }
    }

    private bool TrySelectStarSystemCore(HexCoord targetCoord)
    {
        bool allowUnexplored = !_sceneBuilder.IsFogEnabled;
        var previousSession = _sceneBuilder.Session;
        if (!_sceneBuilder.Campaign.TrySelectStarSystem(targetCoord, allowUnexplored))
        {
            return false;
        }

        CancelMovePathDrag();
        _selectedSpaceUnitId = null;
        _galaxySelectedCoord = targetCoord;
        _starSystemSelectedCoord = _sceneBuilder.StarSystemMap.EarthCoord;
        if (!ReferenceEquals(previousSession, _sceneBuilder.Session))
        {
            _compositionRoot.UndoRedoService.Clear("switch_planet");
            _sceneBuilder.ClearActiveCitySelection();
            _citySelectedCoord = null;
            _cityStatusMessage = null;
            SyncActivePlanetSelection();
            if (EnsureActivePlanetLayerSynchronizedIfCached())
            {
                if (_cameraRig.ActiveScale != MapScale.Galaxy)
                {
                    RecordScaleTransitionTimestamp();
                    ScheduleNeighborPlanetPrewarm(_sceneBuilder.Campaign.ActivePlanetCoord);
                }

                return true;
            }

            _ = PrepareAndAttachCurrentActivePlanetAsync();
            return true;
        }

        RecordScaleTransitionTimestamp();
        ScheduleNeighborPlanetPrewarm(_sceneBuilder.StarSystemMap.EarthCoord);
        return true;
    }

    private void ScheduleNeighborPlanetPrewarm(HexCoord centerPlanetCoord)
    {
        if (!IsInsideTree() || IsQueuedForDeletion() || _capturePreviewPath is not null)
        {
            return;
        }

        var nextCts = new ManagedCts();
        ManagedCts? previous;
        HexCoord systemCoord = _sceneBuilder.Campaign.ActiveStarSystemCoord;
        lock (_asyncNavLock)
        {
            previous = _neighborPrewarmCts;
            _neighborPrewarmCts = nextCts;
            _isNeighborPrewarmInDelayPhase = true;
            _lastPrewarmTarget = (systemCoord, centerPlanetCoord);
        }

        previous?.Cancel();
        _ = RunNeighborPrewarmAsync(centerPlanetCoord, nextCts);
    }

    private async Task RunNeighborPrewarmAsync(HexCoord centerPlanetCoord, ManagedCts cts)
    {
        try
        {
            var settleDelay = TimeSpan.FromMilliseconds(PlanetTransitionCachePolicy.DefaultPrewarmSettleDelayMs);
            while (true)
            {
                while (PlanetTransitionCachePolicy.ShouldDeferPrewarm(
                           Interlocked.Read(ref _lastScaleTransitionTimestamp),
                           Stopwatch.GetTimestamp(),
                           Stopwatch.Frequency,
                           settleDelay,
                           out TimeSpan remainingDelay))
                {
                    await Task.Delay(remainingDelay, cts.Token).ConfigureAwait(true);
                }

                if (!IsInsideTree() || IsQueuedForDeletion() || cts.IsCancellationRequested || _cameraRig is null)
                {
                    return;
                }

                float currentOrtho = _cameraRig.OrthoSize;
                if (!IsZoomSettled(_lastObservedOrthoSize, currentOrtho))
                {
                    _lastObservedOrthoSize = currentOrtho;
                    RecordScaleTransitionTimestamp();
                    continue;
                }

                break;
            }

            if (!PlanetTransitionCachePolicy.CanStartPrewarm(_cameraRig.ActiveScale, HasPendingForegroundTransition()))
            {
                return;
            }

            lock (_asyncNavLock)
            {
                if (!ReferenceEquals(_neighborPrewarmCts, cts) || cts.IsCancellationRequested)
                {
                    return;
                }

                _isNeighborPrewarmInDelayPhase = false;
            }

            bool allowUnexplored = !_sceneBuilder.IsFogEnabled;
            await _sceneBuilder
                .PrewarmNeighboringPlanetsAsync(centerPlanetCoord, allowUnexplored, maxNeighbors: 3, cts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Cancelled cleanly on scale/system change or exit.
        }
        finally
        {
            lock (_asyncNavLock)
            {
                if (ReferenceEquals(_neighborPrewarmCts, cts))
                {
                    _neighborPrewarmCts = null;
                    _isNeighborPrewarmInDelayPhase = false;
                }
            }

            cts.Dispose();
        }
    }
}
