# Galaxy-Wide Performance Benchmark: Full Preload vs. On-Demand Lazy Loading (`#63`)

Reproducible `.NET 10` and Godot `4.7.2` (`--headless` + Vulkan `1.4.359` Forward+) measurement report comparing **Full Galaxy Preload** (Sequential vs. `Parallel.For`, and Compact `48×32` Outer Worlds vs. Uniform `160×128`) against **On-Demand Lazy Loading + Bounded Warm Cache** across a complete generated galaxy (`23` star systems, `185` planetary bodies & moons).

## Reproducible Commands

```powershell
dotnet run --project benchmarks/Civitas.Benchmarks/Civitas.Benchmarks.csproj -c Release -- --galaxy-report
```

For `BenchmarkDotNet` microbenchmarks (`PlanetMapGenerator` & `UniversePreloader` allocations/timings):

```powershell
dotnet run --project benchmarks/Civitas.Benchmarks/Civitas.Benchmarks.csproj -c Release -- --job short --filter *GalaxyGeneration*
```

To launch the Godot `4.7.2` client in Galaxy-wide Demo Mode or run the async transition + client telemetry profiler (`#if DEBUG`):

```powershell
Godot_v4.7.2-stable_mono_win64_console.exe --path src/Civitas.Client -- --demo-galaxy
Godot_v4.7.2-stable_mono_win64_console.exe --path src/Civitas.Client --quit-after 600 -- --profile-async-transitions --demo-galaxy
Godot_v4.7.2-stable_mono_win64_console.exe --path src/Civitas.Client --headless --quit-after 600 -- --profile-async-transitions --demo-galaxy
```

## Measured Environment & World Scope

- **Runtime:** `.NET 10.0.16` (Release, `Optimize=true`) + `Godot Engine v4.7.2.stable.mono` (Debug, Vulkan `1.4.359` Forward+ on `AMD Radeon(TM) 860M Graphics` and `--headless`), `16` logical cores, `Windows NT 10.0.26200.0`
- **Scope Note:** `.NET 10` benchmarks measure pure-C# map/session materialization (`Stopwatch` wall-clock + `GC.GetTotalMemory(forceFullCollection: true)` managed heap deltas). Godot `--profile-async-transitions` logs real `SwitchToPlanetAsync` (`offThreadPrepare` vs. `mainThreadAttach`) and `Performance.GetMonitor` counters (`TimeFps`, `TimeProcess`, `RenderVideoMemUsed`, `MemoryStatic`); OS-wide hardware GPU/CPU utilization percentages require an external profiler (e.g., Windows Performance Recorder / RenderDoc).
- **Seed:** `WorldSeed.Default` (`2026120938`)
- **Galaxy Sector:** `32×24` (`23` star systems: `Sol` + `22` procedural outer systems with `1–3` stars each)
- **Star Systems:** `28×28` (`185` planetary bodies & moons total across all `23` systems)
- **Planetary Dimensions:**
  - **Sol (`HomeStarSystem`):** `160×128` (`20,480` hexes per body — Earth template, authentic Mars, Luna, and Sol planets)
  - **Outer Star Systems (`22` systems):** `48×32` compact demo maps (`1,536` hexes per body) -> `454,656` total hexes across all `185` bodies (vs. `3,788,800` hexes if outer worlds were `160×128`)

## Measured Results

### 1. Full Galaxy Preload (Sequential vs. `Parallel.For`)

| Scenario | Wall-Clock (ms) | Speedup | Star Systems | Bodies | Total Hex Tiles | Managed RAM Delta (`GC.GetTotalMemory`) | Bit-for-Bit Identical |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | :---: |
| **Startup Baseline (On-Demand: Sol Earth + Mars)** | `191.34 ms` | — | `23` (1 active) | `2` materialized | `40,960` | `8.32 MB` | — |
| **Full Preload — Sequential (Compact `48×32` Outer)** | `956.78 ms` | `1.00×` | `23` | `185` | `454,656` | `56.41 MB` | Baseline |
| **Full Preload — `Parallel.For` (Compact `48×32` Outer)** | `166.73 ms` | **`5.74×`** | `23` | `185` | `454,656` | `56.40 MB` | **`True`** |
| **Full Preload — `Parallel.For` (Uniform `160×128` All)** | `1,614.92 ms` | — | `23` | `185` | `3,788,800` | **`504.84 MB`** | — |

### 2. On-Demand Lazy Load + Warm Cache

| Operation | Wall-Clock (ms) | Managed RAM Delta | Notes |
| --- | ---: | ---: | --- |
| **Cold Outer Map Materialization (`1` Sys + `1` `48×32` Map)** | **`7.35 ms`** | `0.24 MB` | Pure map generation counterpart to `UniversePreloader` |
| **Cold Outer Playable Session (`1` Sys + `1` `48×32` Body)** | **`8.82 ms`** | `0.36 MB` | `TrySelectStarSystem` + `TrySelectPlanet` on first visit |
| **Cold Sol Luna (`160×128` Parallel)** | **`26.40 ms`** | `4.03 MB` | Row-parallel `PlanetMapGenerator.GenerateParallel` |
| **Warm Cached System/Planet Switch (avg)** | **`1.38 ms`** | `0.000 MB` | Re-entering already-materialized system/planet |
| **Full On-Demand Map Materialization (`23` systems, `185` bodies)** | `467.74 ms` | `56.41 MB` | Sequential lazy map-only materialization retaining all `23` system + `185` planet maps |
| **Full On-Demand Galaxy Traversal (`23/23` systems, `185/185` bodies)** | `695.25 ms` | `84.12 MB` | Full playable `PlanetTurnSession` + `WeatherSimulation` per body |

### 3. Godot `4.7.2` Async Client Transitions & GPU/Memory Telemetry (`--profile-async-transitions`, Debug)

| Client Transition / Telemetry | Total (ms) | Elapsed Prepare (incl. pre-await setup) | Main-Thread Attach & Scene Upload | Notes |
| --- | ---: | ---: | ---: | --- |
| **`SwitchToPlanetAsync` Mars (`160×128`, Vulkan Forward+)** | `3,544.4 ms` | `252.5 ms` | `3,291.8 ms` (`terrainField 0.3 ms`, `terrainChunks 494.2 ms`) | `ArrayMesh` & dynamic node attach on main thread |
| **`SwitchToPlanetAsync` Luna (`160×128`, Vulkan Forward+)** | `3,914.7 ms` | `820.1 ms` | `3,094.6 ms` (`terrainField 0.1 ms`, `terrainChunks 386.8 ms`) | Map gen + chunk/woodland compute offloaded |
| **`SwitchToPlanetAsync` Outer `48×32` Planet (Vulkan Forward+)** | **`580.7 ms`** | **`106.2 ms`** | **`474.4 ms`** (`terrainField 0.1 ms`, `terrainChunks 76.0 ms`) | **`~6.7×` faster** than `160×128` outer worlds |
| **Vulkan `1.4.359` Forward+ Monitors (`AMD Radeon 860M`)** | — | — | `ProcessFrame 27.69 ms` · `VideoMem 1,312.25 MB` · `StaticMem 185.07 MB` | Snapshot after 4-planet sequence (`FPS=1.0` in first 1s window during transition load) |
| **`SwitchToPlanetAsync` Mars (`160×128`, `--headless`)** | `5,244.5 ms` | `217.1 ms` | `5,027.3 ms` (`terrainField 0.2 ms`, `terrainChunks 682.4 ms`) | Dummy renderer async phase breakdown |
| **`SwitchToPlanetAsync` Luna (`160×128`, `--headless`)** | `5,489.4 ms` | `844.3 ms` | `4,645.1 ms` (`terrainField 0.1 ms`, `terrainChunks 508.6 ms`) | Dummy renderer async phase breakdown |
| **`SwitchToPlanetAsync` Outer `48×32` (`--headless`)** | `667.1 ms` | `93.6 ms` | `573.5 ms` (`terrainField 0.1 ms`, `terrainChunks 55.8 ms`) | Dummy renderer async phase breakdown |
| **Headless Dummy Renderer Monitors (`--headless`)** | — | — | `FPS 56.0` · `ProcessFrame 23.49 ms` · `VideoMem 0.00 MB` · `StaticMem 572.49 MB` | Snapshot after headless 4-planet async sequence |

## Architecture & Client Offloading Notes

1. **Pure-C# Determinism + `Parallel.For`:** [`PlanetMapGenerator`](../../src/Civitas.Core/Generation/PlanetMapGenerator.cs) and [`UniversePreloader`](../../src/Civitas.Core/Universe/UniversePreloader.cs) parallelize row-level FBM/land-water/variant loops and cross-planet materialization with zero shared mutable state, guaranteeing bit-for-bit identical maps (`Sequential == Parallel` across spatial maps, terrain, variants, borders, rivers, and deposits).
2. **Non-Blocking Godot 4.7.2 Client Pipeline:**
   - [`PbrTerrainTextureFactory`](../../src/Civitas.Client/Scripts/PbrTerrainTextureFactory.cs) synthesizes `256×256` PBR byte buffers off-thread via `Parallel.For` + `PrewarmTextureBuffersAsync`, uploading `ImageTexture` on the main thread.
   - [`ContinuousTerrainField`](../../src/Civitas.Client/Scripts/ContinuousTerrainMeshBuilder.Field.cs), [`ContinuousTerrainMeshBuilder.Buffers`](../../src/Civitas.Client/Scripts/ContinuousTerrainMeshBuilder.Buffers.cs), and [`BiomePropMeshBuilder.Forests`](../../src/Civitas.Client/Scripts/BiomePropMeshBuilder.Forests.cs) compute terrain heightfields, `16×16` chunk vertex/normal/color arrays, and woodland `MultiMesh` placement batches from immutable terrain/border snapshots in `Task.Run` + `Parallel.For` with `CancellationToken` support, leaving only `ArrayMesh.AddSurfaceFromArrays` and `Node3D` attachment on the Godot main thread.
   - [`WorldMapSceneBuilder.AsyncPlanet`](../../src/Civitas.Client/Scripts/WorldMapSceneBuilder.AsyncPlanet.cs) and [`Main.AsyncTransitions`](../../src/Civitas.Client/Scripts/Main.AsyncTransitions.cs) pre-warm up to `3` neighboring planets in the active star system into a campaign-generation-scoped bounded (`4`-entry) warm cache and cancel stale in-flight loads on newer navigation or load operations.

## Scalability Recommendation

- **Recommended Default Strategy: On-Demand Lazy Loading + Bounded Warm Neighbor Pre-Warming + Compact `48×32` Outer Demo Maps.**
  - **Startup stays instant and lean:** `191.34 ms` and `8.32 MB` managed RAM (vs. `504.84 MB` if preloading uniform `160×128` worlds across the entire sector).
  - **Sol fidelity is preserved:** Earth (`160×128`), Mars (`160×128`), and Luna (`160×128`) retain full resolution while all `22` outer star systems remain playable on every planet and moon at `48×32` (`8.82 ms` cold playable load, `0.36 MB` per body, `580.7 ms` full Godot Vulkan planet layer attach vs. `3,914.7 ms` for `160×128`).
  - **Bounded memory & VRAM footprint:** Keeping `MaxCachedPlanetLayers = 3` and `MaxWarmPreparedPlanetEntries = 4` prevents unbounded VRAM (`1,312.25 MB` across cached high-res worlds) and scene-buffer growth during galaxy-wide traversal.
- **When to use `UniversePreloader.PreloadAll(useParallel: true)`:** Only for headless full-galaxy verification, AI/analytics batch simulations, or optional dedicated loading-screen modes where `~167 ms` CPU / `~56 MB` managed RAM is acceptable upfront.
