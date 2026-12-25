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
    private int _navigationVersion;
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

    private void EnsureActivePlanetLayerSynchronized()
    {
        if (!ReferenceEquals(_renderedPlanetMap, _sceneBuilder.PlanetMap))
        {
            RebuildActivePlanetLayer();
        }
    }

#if DEBUG
    private void ApplyProfileTransitionsCliFlagsIfRequested(string[] userArgs)
    {
        if (Array.Exists(userArgs, static arg => string.Equals(arg, "--profile-transitions", StringComparison.OrdinalIgnoreCase)))
        {
            ScaleTransitionProfiler.IsEnabled = true;
            RunTransitionProfileSequence();
        }

        if (Array.Exists(userArgs, static arg => string.Equals(arg, "--profile-async-transitions", StringComparison.OrdinalIgnoreCase)))
        {
            ScaleTransitionProfiler.IsEnabled = true;
            _ = RunAsyncTransitionProfileAsync();
        }
    }

    private async Task RunAsyncTransitionProfileAsync()
    {
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            _sceneBuilder.Campaign.RevealAllSystemsAndBodiesForDemo();
            var solMap = _sceneBuilder.Campaign.HomeStarSystemSession.Map;
            if (solMap.MarsCoord is { } marsCoord)
            {
                _ = await SwitchToPlanetAsync(marsCoord, jumpToPlanetScale: true).ConfigureAwait(true);
            }

            _ = await SwitchToPlanetAsync(solMap.MoonCoord, jumpToPlanetScale: true).ConfigureAwait(true);

            StarSystem outer = _sceneBuilder.Campaign.Universe.StarSystems.First(static s => !s.IsHomeSystem);
            if (TrySelectStarSystemCore(outer.Coord))
            {
                _cameraRig.JumpToScale(MapScale.StarSystem);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                _ = await SwitchToPlanetAsync(outer.Planets[0].Coord, jumpToPlanetScale: true).ConfigureAwait(true);
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            double fps = Performance.GetMonitor(Performance.Monitor.TimeFps);
            double frameTimeMs = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
            double vramMb = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024.0 * 1024.0);
            double staticMemMb = Performance.GetMonitor(Performance.Monitor.MemoryStatic) / (1024.0 * 1024.0);
            GD.Print(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"[perf] ClientTelemetry: FPS={fps:F1}, ProcessFrame={frameTimeMs:F2} ms, VideoMem={vramMb:F2} MB, StaticMem={staticMemMb:F2} MB"));
        }
        finally
        {
            if (IsInsideTree())
            {
                GetTree().Quit(0);
            }
        }
    }
#endif

    private void ApplyPlanetMarsCliFlagIfRequested(string[] userArgs)
    {
        string? requestedPlanet = null;
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--planet=", StringComparison.OrdinalIgnoreCase))
            {
                requestedPlanet = arg["--planet=".Length..].Trim().ToUpperInvariant();
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(requestedPlanet))
        {
            return;
        }

        if (requestedPlanet == "MARS")
        {
            if (_sceneBuilder.Campaign.HomeStarSystemSession.Map.MarsCoord is { } marsCoord &&
                TryPrepareSwitchToPlanet(marsCoord))
            {
                _cameraRig.JumpToScale(MapScale.Planet);
            }
            else
            {
                GD.PushWarning("Failed to switch to requested planet 'MARS'.");
            }
            return;
        }

        string? targetArchetype = requestedPlanet switch
        {
            "ARID" or "ARID_MARS" => "planet.arid_mars",
            "BIO" or "BIO_ALIEN" => "planet.bio_alien_world",
            "CRYSTAL" => "planet.crystal_world",
            "LAVA" => "planet.lava_world",
            "GAS" or "GAS_GIANT" => "planet.gas_giant",
            "CRYO" => "planet.cryo_world",
            _ => null,
        };
        if (targetArchetype is null)
        {
            GD.PushWarning($"Unknown --planet argument '{requestedPlanet}'.");
            return;
        }

        _sceneBuilder.Campaign.RevealAllSystemsAndBodiesForDemo();
        foreach (StarSystem sys in _sceneBuilder.Campaign.Universe.StarSystems)
        {
            foreach (Planet p in sys.Planets)
            {
                if (string.Equals(p.PlanetArchetypeId, targetArchetype, StringComparison.OrdinalIgnoreCase))
                {
                    if (_sceneBuilder.Campaign.TrySelectStarSystem(sys.Coord, allowUnexplored: true) &&
                        TryPrepareSwitchToPlanet(p.Coord))
                    {
                        _cameraRig.JumpToScale(MapScale.Planet);
                    }
                    else
                    {
                        GD.PushWarning($"Failed to switch to requested planet '{requestedPlanet}' ({p.Coord}).");
                    }
                    return;
                }
            }
        }

        GD.PushWarning($"Requested planet archetype '{targetArchetype}' not found in generated universe.");
    }

    private static WorldSeed ResolveStartupSeed(string[] userArgs)
    {
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--seed=", StringComparison.OrdinalIgnoreCase) &&
                ulong.TryParse(
                    arg["--seed=".Length..].Trim(),
                    System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out ulong parsed) &&
                parsed != 0UL)
            {
                return new WorldSeed(parsed);
            }
        }

        return CreateRandomStartupSeed();
    }

    private void ApplyCaptureCameraCliFlagsIfRequested(string[] userArgs)
    {
        float? orthoOverride = null;
        Vector3? focusPosOverride = null;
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
            }
            else if (arg.StartsWith("--focus-hex=", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = arg["--focus-hex=".Length..].Trim().Split(',');
                if (parts.Length == 2 &&
                    int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int col) &&
                    int.TryParse(parts[1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int row))
                {
                    HexMapDimensions dims = _sceneBuilder.PlanetMap.Dimensions;
                    int safeRow = Math.Clamp(row, 0, dims.Height - 1);
                    int safeCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : Math.Clamp(col, 0, dims.Width - 1);
                    focusPosOverride = HexGridLayout.GetHexCenter(HexCoord.FromOffset(safeCol, safeRow), WorldMapSceneBuilder.PlanetHexRadius);
                }
            }
        }

        if (orthoOverride.HasValue || focusPosOverride.HasValue)
        {
            _cameraRig.FocusAtImmediate(
                focusPosOverride ?? _cameraRig.TargetPosition,
                orthoOverride ?? _cameraRig.OrthoSize);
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

        if (!_sceneBuilder.Campaign.TryCreatePlanetPreparationSpec(
                systemPlanetCoord,
                allowUnexplored,
                out PlanetSurfacePreparationSpec spec))
        {
            ReleaseTransitionCts(nextCts);
            return false;
        }

        PlanetMap? existingMap = null;
        TerrainKind[]? terrainSnapshot = null;
        bool[]? borderSnapshot = null;
        if (spec.IsAlreadyMaterialized)
        {
            if (spec.PlanetCoord == _sceneBuilder.Campaign.HomeStarSystemSession.Map.EarthCoord &&
                spec.StarSystemCoord == _sceneBuilder.Campaign.GalaxySession.Map.HomeSystemCoord)
            {
                existingMap = _sceneBuilder.Campaign.HomePlanetMap;
                terrainSnapshot = ContinuousTerrainField.SnapshotTerrain(_sceneBuilder.Campaign.HomePlanetSession);
                borderSnapshot = BiomePropMeshBuilder.SnapshotBorderTiles(_sceneBuilder.Campaign.HomePlanetSession.BorderGrid);
            }
            else if (_sceneBuilder.Campaign.ActiveStarSystemSession.TryGetOrCreatePlanetSurface(
                         spec.PlanetCoord,
                         out ColonizedBody? existingBody,
                         allowUnexplored) &&
                     existingBody is not null)
            {
                existingMap = existingBody.Map;
                terrainSnapshot = ContinuousTerrainField.SnapshotTerrain(existingBody.Session);
                borderSnapshot = BiomePropMeshBuilder.SnapshotBorderTiles(existingBody.Session.BorderGrid);
            }
        }

        try
        {
            WorldMapSceneBuilder.PreparedPlanetSceneData prepared = await _sceneBuilder
                .PreparePlanetSceneDataAsync(spec, existingMap, terrainSnapshot, borderSnapshot, nextCts.Token)
                .ConfigureAwait(true);

            if (!IsTransitionStillCurrent(nextCts, startCampaignGen, startSystemCoord, startNavVersion, jumpToPlanetScale))
            {
                return false;
            }

            profiler.Mark("offThreadPrepare");

            var previousSession = _sceneBuilder.Session;
            if (!_sceneBuilder.Campaign.TrySelectPreparedPlanet(spec, prepared.Map, allowUnexplored))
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
            RebuildActivePlanetLayer(prepared);

            if (jumpToPlanetScale || (_cameraRig.ActiveScale == MapScale.Planet && sessionChanged))
            {
                _cameraRig.JumpToScale(MapScale.Planet);
            }

            RefreshHudAndWorld();
            profiler.Mark("mainThreadAttach");
            profiler.Report();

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
            WorldMapSceneBuilder.PreparedPlanetSceneData prepared = await _sceneBuilder
                .PreparePlanetSceneDataAsync(spec, targetMap, terrainSnapshot, borderSnapshot, nextCts.Token)
                .ConfigureAwait(true);

            if (!IsInsideTree() ||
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
            RefreshHudAndWorld();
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
        lock (_asyncNavLock)
        {
            if (ReferenceEquals(_planetTransitionCts, cts))
            {
                _planetTransitionCts = null;
                _pendingPlanetTransitionTarget = null;
            }
        }

        cts.Dispose();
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
            _ = PrepareAndAttachCurrentActivePlanetAsync();
            return true;
        }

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
        lock (_asyncNavLock)
        {
            previous = _neighborPrewarmCts;
            _neighborPrewarmCts = nextCts;
        }

        previous?.Cancel();
        _ = RunNeighborPrewarmAsync(centerPlanetCoord, nextCts);
    }

    private async Task RunNeighborPrewarmAsync(HexCoord centerPlanetCoord, ManagedCts cts)
    {
        try
        {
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
                }
            }

            cts.Dispose();
        }
    }
}
