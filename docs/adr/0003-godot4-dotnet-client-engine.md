# ADR-0003: Godot 4.7.2 (.NET / C#) Client Engine and A+B Hybrid 3D Hex Cartography

- **Status:** Accepted
- **Date:** 2026-12-07
- **Tracking Issues:** [#9](https://github.com/ahuelsmann/Civitas/issues/9), [#10](https://github.com/ahuelsmann/Civitas/issues/10)
- **Supersedes (Partially):** MonoGame client decision in [ADR-0001](0001-hex-topology-and-headless-dotnet-core.md)

## Context

[ADR-0001](0001-hex-topology-and-headless-dotnet-core.md) originally selected `MonoGame.Framework.DesktopGL` for `src/Civitas.Client` to deliver a dual orthographic `90°` 2D / `32°` 2.5D prototype shell. As **Civitas** expanded to require:
1. **Tactile Low-Poly 3D Cartography (`A+B Hybrid` Style):** Beveled Pointy-Top hex terrain, low-poly pine clusters, snow-capped faceted mountains, stepped coastlines, translucent Fog of War, crisp civilization-colored tile-owned border lines, checkpoint pylons, and stylized 3D pioneer units readable across `360°` yaw rotation and `90° ↔ 32°` camera pitch toggles.
2. **Seamless Multi-Scale Semantic Zoom (`#10`):** Smooth camera transitions across `MapScale.Planet`, `MapScale.StarSystem`, and `MapScale.Galaxy` using the same Pointy-Top hex coordinates (`HexCoord`, `HexMapDimensions`).
3. **Classic PC Command Ledgers (`F1`–`F7`):** Native, high-density sortable desktop UI tables (`Tree`, `PanelContainer`, keyboard-first focus) without building and maintaining a custom immediate-mode or third-party UI stack on top of raw vertex buffers.

Maintaining custom mesh batching, lighting, transparency sorting, and a full `F1`–`F7` desktop table UI layer directly on top of MonoGame's low-level graphics API would incur heavy boilerplate before core gameplay slices could progress.

## Decision

1. **Adopt Godot 4.7.2 (.NET / C#) for `src/Civitas.Client` (Superseding MonoGame in ADR-0001):**
   - Migrate `src/Civitas.Client/Civitas.Client.csproj` to `Godot.NET.Sdk/4.7.2` targeting `net10.0`.
   - Use Godot's native 3D renderer (`Forward Plus`), `Camera3D` orthographic projection (`MultiScaleCameraRig`), procedural `SurfaceTool` / `ArrayMesh` geometry (`HexMeshBuilder`, `WorldMapSceneBuilder`), and native `Control` / `Tree` UI (`CommandLedgerHud`) for the `F1`–`F7` PC command ledgers.
   - Replace the old `dotnet run --project src/Civitas.Client -- --headless-check` executable hook with Godot's engine execution (`godot --path src/Civitas.Client` interactively, and `godot_console --headless --path src/Civitas.Client --quit` for headless engine startup checks).

2. **Preserve Strict `Civitas.Core` Purity (`net10.0`, Zero Engine References):**
   - `src/Civitas.Core` remains 100% engine-free with zero NuGet dependencies and zero references to `GodotSharp`, `Godot`, `MonoGame`, or `Civitas.Client`.
   - `tests/Civitas.Architecture.Tests` explicitly enforces that `Civitas.Core` never references `GodotSharp`, `Godot`, `MonoGame`, `Myra`, `Microsoft.Xna`, or `Civitas.Client`, and that `Civitas.Core.csproj` continues to use `Microsoft.NET.Sdk`.

3. **Keep Central Package Management & Strict Analyzers Intact for Core and Tests:**
   - Configure `ManagePackageVersionsCentrally=false` and Godot SceneTree lifetime `NoWarn` (`CA2000;CA2213`) strictly inside `src/Civitas.Client/Civitas.Client.csproj` (where `Godot.NET.Sdk` injects implicit `PackageReference` versions and `Node` / `RefCounted` ownership transfers to Godot's SceneTree) without relaxing `Directory.Build.props`, `Civitas.Core`, or `tests/`.

## Consequences

- **Positive:**
  - Immediate access to hardware-accelerated 3D lighting, flat-shaded low-poly meshes, alpha-blended Fog of War, and native Godot `Tree` / `PanelContainer` controls for `F1`–`F7` command ledgers.
  - Full C# / `.NET 10` interoperability with `Civitas.Core` (`HexCoord`, `HexMapDimensions`, `BorderGrid`, `MapScale`, `CameraViewMode`) with zero marshaling overhead.
  - Clean separation between pure deterministic simulation (`Civitas.Core`) and presentation/input (`Civitas.Client`), verified on every CI run.
- **Trade-offs:**
  - Interactive client execution now requires the Godot 4.7.2 (.NET) runtime (`godot` / `godot_console`), while `dotnet build` and `dotnet test` continue to run standalone across Windows and Linux CI runners without requiring a Godot editor installation.
