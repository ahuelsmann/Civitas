# ADR-0004: Layered Solution Architecture (`Civitas.Core` -> `Civitas.Application` -> `Civitas.Client`), Pure DI, Async Services & File-Size Gates

- **Status:** Accepted
- **Date:** 2026-12-09
- **Tracking Issue:** [#33](https://github.com/ahuelsmann/Civitas/issues/33)
- **Builds Upon:** [ADR-0001](0001-hex-topology-and-headless-dotnet-core.md), [ADR-0002](0002-tile-owned-borders-and-unified-multiscale-maps.md), [ADR-0003](0003-godot4-dotnet-client-engine.md)

## Context

As **Civitas** grew across four spatial scales (`City`, `Planet`, `StarSystem`, `Galaxy`), seven `F1`–`F7` command ledgers, deterministic AI, progression trees, dynamic weather, and rich 3D/2D Godot presentation, two architectural pressures emerged:

1. **Presentation & Application Concerns Living Inside Godot Types:** Ledger row construction (`F1`–`F7`), economy rollup DTOs, and campaign creation logic lived inside `WorldMapSceneBuilder` and `CommandLedgerHud`, coupling pure formatting/orchestration logic to `Godot.Node` / `SurfaceTool` and preventing standalone unit testing without the Godot runtime.
2. **Oversized Monolithic Files ("God Files"):** Rapid feature delivery caused several `.cs` files (`WorldMapSceneBuilder.cs`, `CommandLedgerHud.cs`, `HexMeshBuilder.cs`, `Illustrated2DFigureLibrary.cs`, `Main.cs`, `PlanetTurnSession.cs`, `DayNightWeatherController.cs`, `Symbolic2DBadgeLibrary.cs`, `PlanetMapGenerator.cs`, `BiomePropMeshBuilder.cs`, `CityMapSceneRenderer.cs`, `PlanetaryUnitActionResolver.cs`) to grow past `700`–`5,200` lines, increasing merge conflict risk and cognitive load.

## Decision

1. **Three-Layer Dependency Architecture (`Core -> Application -> Client`):**
   - **`src/Civitas.Core` (`net10.0`, `CLSCompliant(true)`):** Remains 100% engine-free with `0` external NuGet packages and `0` project references. Owns all deterministic simulation, Pointy-Top hex geometry, borders, fog, economy, progression, AI, weather, and map generation.
   - **`src/Civitas.Application` (`net10.0`, `CLSCompliant(true)`):** References **only** `Civitas.Core` with zero Godot or UI toolkit references. Owns engine-free Presentation/ViewModel logic (`CampaignLedgerPresenter`, `LedgerTabKind`, `LedgerRowViewModel`, `CampaignEconomySnapshot`) and async application services (`ICampaignGeneratorService`, `AsyncCampaignGeneratorService`, `ICampaignSaveService`, `JsonCampaignSaveService`, `CampaignSaveSnapshot`, `CampaignGenerationRequest`).
   - **`src/Civitas.Client` (`Godot.NET.Sdk/4.7.2`, `net10.0`):** References `Civitas.Application` and `Civitas.Core`. Owns Godot 4.7.2 SceneTree lifecycle, 3D/2D meshes, shaders, camera, input, and HUD widgets, delegating ledger formatting and campaign generation/persistence to `Civitas.Application`.

2. **Godot-Free Presenter / ViewModel Strategy (`src/Civitas.Application/Presentation/`):**
   - `CampaignLedgerPresenter` translates `MultiScaleCampaignSession` state into immutable `LedgerRowViewModel` records across all `LedgerTabKind` (`F1`–`F7`) tabs and computes `CampaignEconomySnapshot`, allowing complete NUnit verification in headless `dotnet test` without Godot.
   - `WorldMapSceneBuilder` and `CommandLedgerHud` consume `CampaignLedgerPresenter` and `LedgerRowViewModel` directly.

3. **Pure DI Composition Root (`src/Civitas.Client/Scripts/CivitasClientCompositionRoot.cs`):**
   - Centralizes construction and dependency wiring of `ICampaignGeneratorService`, `ICampaignSaveService`, `CampaignLedgerPresenter`, `WorldMapSceneBuilder`, `CommandLedgerHud`, `SpaceOperationsHud`, and `MultiScaleCameraRig` without introducing reflection-heavy IoC container packages.
   - `Main` constructs or receives `CivitasClientCompositionRoot` in `_Ready()` while retaining Godot's required parameterless scene instantiation.

4. **Strict Sync-vs-Async Execution Boundary:**
   - **Synchronous Frame Loop & Deterministic Simulation:** Godot's `_Process(double)` / `_UnhandledInput(InputEvent)` loop and all `Civitas.Core` turn transitions (`EndTurn`, pathfinding, AI, weather) execute synchronously on-thread with deterministic ordering and zero `async void` frame-tick allocations.
   - **Asynchronous I/O & Heavy Generation (`async`/`await` + `CancellationToken`):** World generation (`ICampaignGeneratorService.GenerateCampaignAsync`) and persistence (`ICampaignSaveService.SaveAsync` / `LoadAsync` using atomic write-to-temp + replace and `System.Text.Json`) use `Task`-based `async`/`await` with explicit `CancellationToken` propagation, isolating I/O and background generation from the deterministic core.

5. **Enforced File-Length & Layer Architecture Gates (`tests/Civitas.Architecture.Tests/`):**
   - `CoreDependencyBoundaryTests`: Enforces zero NuGet/project dependencies in `Civitas.Core`.
   - `ApplicationLayerBoundaryTests`: Enforces that `Civitas.Application` references only `Civitas.Core` and never `GodotSharp`, `Godot`, `MonoGame`, UI toolkits, or `Civitas.Client`.
   - `SourceFileSizeArchitectureTests`: Enforces a strict `<= 700` lines maximum across **every** `.cs` source file under `src/` (excluding `obj/` and `bin/`), enforced via cohesive `partial` modularization rather than suppressing checks.

## Consequences

- **Positive:**
  - `F1`–`F7` ledger presentation, async campaign generation, and atomic JSON save/load snapshots are 100% unit-tested in `tests/Civitas.Application.Tests` without needing a Godot process.
  - Every `.cs` file in `src/` stays compact (`<= 700` lines), navigable, and cleanly separated by domain responsibility.
  - `Civitas.Core` maintains zero external dependencies, `>= 98%` line / `>= 94%` branch coverage, and `>= 70%` Stryker mutation score.
- **Trade-offs:**
  - Large classes in `Civitas.Core` and `Civitas.Client` are split across focused `partial` files (`*.cs`), requiring disciplined partial file organization when adding future features so the `700`-line Architecture Gate remains green.
