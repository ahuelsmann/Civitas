using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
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
        int exitCode = 0;
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            if (_activeSeed != WorldSeed.Default)
            {
                MultiScaleCampaignSession fixedCampaign = await _sceneBuilder
                    .GenerateCampaignAsync(WorldSeed.Default)
                    .ConfigureAwait(true);
                ApplyGeneratedSeed(WorldSeed.Default, fixedCampaign);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            Node3D initialEarthLayer = _planetLayer;
            _sceneBuilder.Campaign.RevealAllSystemsAndBodiesForDemo();
            var solMap = _sceneBuilder.Campaign.HomeStarSystemSession.Map;
            if (solMap.MarsCoord is not { } marsCoord)
            {
                exitCode = 1;
                GD.PushError("[perf] Sol system is missing MarsCoord during async transition profile.");
                return;
            }

            bool marsSwitched = await SwitchToPlanetAsync(marsCoord, jumpToPlanetScale: true).ConfigureAwait(true);
            Node3D cachedMarsLayer = _planetLayer;
            bool moonSwitched = await SwitchToPlanetAsync(solMap.MoonCoord, jumpToPlanetScale: true).ConfigureAwait(true);

            // Cached planet re-entry (Earth is still in the 3-entry LRU cache alongside Mars and Moon).
            bool reenteredEarth = await SwitchToPlanetAsync(solMap.EarthCoord, jumpToPlanetScale: true).ConfigureAwait(true);
            if (!marsSwitched || !moonSwitched || !reenteredEarth || !ReferenceEquals(_planetLayer, initialEarthLayer))
            {
                exitCode = 1;
                GD.PushError("[perf] Failed Mars/Moon cold switch or cached Earth re-entry identity check.");
                return;
            }

            var toStarSystem = new ScaleTransitionProfiler("Scale Planet->StarSystem");
            _cameraRig.JumpToScale(MapScale.StarSystem);
            toStarSystem.Mark("jump");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            toStarSystem.Mark("frame");
            toStarSystem.Report();

            var systemToSamePlanet = new ScaleTransitionProfiler("Scale StarSystem->SamePlanetDrillDown");
            bool drillDownEarth = await SwitchToPlanetAsync(solMap.EarthCoord, jumpToPlanetScale: true).ConfigureAwait(true);
            systemToSamePlanet.Mark("switchAndAttach");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            systemToSamePlanet.Mark("frame");
            if (!drillDownEarth || !ReferenceEquals(_planetLayer, initialEarthLayer))
            {
                exitCode = 1;
                GD.PushError("[perf] Failed StarSystem->SamePlanetDrillDown or Earth Node3D reuse check.");
                return;
            }

            systemToSamePlanet.Report();
            _cameraRig.JumpToScale(MapScale.StarSystem);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var systemToCachedMars = new ScaleTransitionProfiler("Scale StarSystem->CachedMarsDrillDown");
            bool drillDownMars = await SwitchToPlanetAsync(marsCoord, jumpToPlanetScale: true).ConfigureAwait(true);
            systemToCachedMars.Mark("switchAndAttach");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            systemToCachedMars.Mark("frame");
            if (!drillDownMars || !ReferenceEquals(_planetLayer, cachedMarsLayer))
            {
                exitCode = 1;
                GD.PushError("[perf] Failed StarSystem->CachedMarsDrillDown or Mars Node3D reuse check.");
                return;
            }

            systemToCachedMars.Report();

            _cameraRig.JumpToScale(MapScale.StarSystem);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var toPlanet = new ScaleTransitionProfiler("Scale StarSystem->Planet");
            _cameraRig.JumpToScale(MapScale.Planet);
            toPlanet.Mark("jump");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            toPlanet.Mark("frame");
            toPlanet.Report();

            _cameraRig.JumpToScale(MapScale.StarSystem);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var toGalaxy = new ScaleTransitionProfiler("Scale StarSystem->Galaxy");
            _cameraRig.JumpToScale(MapScale.Galaxy);
            toGalaxy.Mark("jump");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            toGalaxy.Mark("frame");
            toGalaxy.Report();

            var galaxyToSystem = new ScaleTransitionProfiler("Scale Galaxy->StarSystem");
            _cameraRig.JumpToScale(MapScale.StarSystem);
            galaxyToSystem.Mark("jump");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            galaxyToSystem.Mark("frame");
            galaxyToSystem.Report();

            StarSystem outer = _sceneBuilder.Campaign.Universe.StarSystems.First(static s => !s.IsHomeSystem);
            if (!TrySelectStarSystemCore(outer.Coord))
            {
                exitCode = 1;
                GD.PushError("[perf] Failed to select outer star system during async transition profile.");
                return;
            }

            _cameraRig.JumpToScale(MapScale.StarSystem);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool outerSwitched = await SwitchToPlanetAsync(outer.Planets[0].Coord, jumpToPlanetScale: true).ConfigureAwait(true);

            _cameraRig.JumpToScale(MapScale.StarSystem);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            _cameraRig.JumpToScale(MapScale.Galaxy);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var galaxyToCachedHome = new ScaleTransitionProfiler("Scale Galaxy->CachedHomeSystem");
            bool selectedHome = outerSwitched && TrySelectStarSystemCore(_sceneBuilder.GalaxyMap.HomeSystemCoord);
            bool reusedCachedHomeLayer = selectedHome && ReferenceEquals(_planetLayer, initialEarthLayer);
            if (selectedHome)
            {
                _cameraRig.JumpToScale(MapScale.StarSystem);
            }

            galaxyToCachedHome.Mark("jump");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            galaxyToCachedHome.Mark("frame");
            if (!reusedCachedHomeLayer)
            {
                exitCode = 1;
                GD.PushError("[perf] Galaxy->CachedHomeSystem failed to reuse cached Earth Node3D layer.");
                return;
            }

            galaxyToCachedHome.Report();

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            double fps = Performance.GetMonitor(Performance.Monitor.TimeFps);
            double frameTimeMs = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
            double vramMb = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024.0 * 1024.0);
            double staticMemMb = Performance.GetMonitor(Performance.Monitor.MemoryStatic) / (1024.0 * 1024.0);
            int cachedLayerNodes = GodotObject.IsInstanceValid(_planetLayersContainer) ? _planetLayersContainer.GetChildCount() : 0;
            GD.Print(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"[perf] ClientTelemetry: FPS={fps:F1}, ProcessFrame={frameTimeMs:F2} ms, VideoMem={vramMb:F2} MB, StaticMem={staticMemMb:F2} MB, PlanetLayerNodes={cachedLayerNodes}"));
        }
        catch (Exception ex)
        {
            exitCode = 1;
            GD.PushError($"[perf] RunAsyncTransitionProfileAsync failed: {ex}");
        }
        finally
        {
            if (IsInsideTree())
            {
                GetTree().Quit(exitCode);
            }
        }
    }
#endif
}
