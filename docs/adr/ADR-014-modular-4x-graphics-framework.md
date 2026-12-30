# ADR-014: Modular Graphical 4X Framework (`Civitas.Rendering.Contracts` ↔ Godot 4.7 Forward+)

- **Status:** Accepted (2026-12-30)
- **Issue:** `Civitas #115`
- **Related:** [ADR-0003](0003-godot4-dotnet-client-engine.md), [ADR-0004](ADR-0004-layered-solution-architecture.md), [Civitas 3 Art Bible](../art/CIVITAS_3_ART_BIBLE.md)

## Context

Civitas 3 requires a reusable, engine-agnostic graphical 4X map framework that:
1. Decouples world topology, biome/resource layout, style parameters, and asset provenance from any single renderer.
2. Enforces the permanent **Zero Procedural Placeholders** and **Asset Provenance** quality gates at both export time and runtime load time.
3. Supports pluggable art-direction profiles (with maintainer-approved **Weg C — *Tiny Glade / Bad North / Dorfromantik*** as the primary default) and live style switching without regenerating world geometry.
4. Delivers smooth Forward+ performance (`>= 38 FPS` at `1920x1080` on iGPU class hardware) with zero ObjectDB/RID leaks on exit.

## Decision

### 1. Strict C# Contracts ↔ Godot 4.7 Renderer Boundary
- **`src/Civitas.Rendering.Contracts` (Pure .NET 10 / C#, zero engine dependencies):**
  - Owns canonical hex coordinates (`HexCoord`), deterministic world blueprint generation (`WorldBlueprintGenerator`), camelCase JSON serialization (`WorldBlueprintSerializer`), pluggable style contracts (`IGraphicStyleProfile`, `GraphicStyleProfiles`, `TinyGladeStylizedProfile`, `MiniatureWorldsLeckerbissenProfile`, `SunlitCartographicProfile`, `PainterlyPbrFusionProfile`), and asset provenance validation (`TileAssetDescriptor`, `AssetManifestValidator`, `ShowcaseAssetManifest`).
- **`tools/Civitas.BlueprintExporter` (.NET CLI Tool):**
  - Validates the canonical `TileAssetDescriptor[]` manifest through `AssetManifestValidator.Validate(...)` **before** emitting any blueprint JSON, failing with a non-zero exit code if any entry is marked as a procedural placeholder or lacks verified CC0 1.0 / AuthoredOriginal provenance.
  - Embeds the validated `assetManifest` directly into exported blueprints (`showcase_5x5_wegC.json`, `showcase_5x5_leckerbissen.json`).
- **`src/Civitas.Rendering.Godot` (Godot 4.7.2 Forward+ Modular Render Layers):**
  - Consumes exported C# blueprint JSON through five decoupled GDScript layers orchestrated by `CivitasFrameworkHost.gd`:
    1. `BlueprintLoader.gd` — parses blueprint JSON + heightmap and enforces runtime `assetManifest` rejection if any asset has `isProceduralPlaceholder == true` / `procedural_placeholder == true` or missing provenance.
    2. `WegC_StyleApplier.gd` & `StyleProfileApplier.gd` — pluggable style appliers supporting `--style=tinyglade|leckerbissen`, `--blueprint=<path>`, and live `[F1]` / `[F2]` runtime style switching.
    3. `TerrainAndWaterLayer.gd` — organic coastline/river terrain mesh, opaque Forward+ SSR ocean, waterfall cascade, and swamp mist.
    4. `MiniatureWorldPropsLayer.gd` — GPU `MultiMeshInstance3D` instancing of biome props and ambient wildlife.
    5. `CameraAndHudLayer.gd` — smooth 4X orbit/pan/zoom camera, presets, hex picking, grid toggle, and HUD.

### 2. Renderer Language Split Rationale
- **C# (`Civitas.Rendering.Contracts`, `Civitas.BlueprintExporter`, NUnit tests):** Used for deterministic simulation data, strict compile-time analyzers (`AnalysisMode=All`, `TreatWarningsAsErrors=true`), cross-engine JSON contracts, and automated provenance/manifest validation.
- **Modular GDScript + GLSL Shaders (`Civitas.Rendering.Godot`):** Used for rapid Forward+ shader iteration, scene-tree composition, `MultiMeshInstance3D` batching, and headless/CLI visual capture telemetry without coupling C# domain packages to Godot runtime assemblies.

### 3. Official Default Style Direction
- `TinyGladeStylizedProfile` (**Weg C**) is registered as `GraphicStyleProfiles.Default` and loaded by default in `CivitasFrameworkHost.tscn` (`showcase_5x5_wegC.json`).
- Capture and telemetry CLI automation (`--capture-dir=... --auto-quit`) strictly checks `img.save_png(...)` and `FileAccess.open(...)` return codes and exits with code `1` on any I/O failure.

## Consequences

- **Positive:** World generation and asset provenance gates are 100% unit-testable in headless `dotnet test` and enforced identically at export and Godot runtime load.
- **Positive:** Art styles and asset packs can be swapped via CLI flags (`--style=`, `--blueprint=`) or runtime hotkeys (`F1`/`F2`) without touching world geometry.
- **Trade-off:** Runtime JSON schema changes between `WorldBlueprintSerializer` and `BlueprintLoader.gd` must remain synchronized via `SchemaVersion` and contract tests.
