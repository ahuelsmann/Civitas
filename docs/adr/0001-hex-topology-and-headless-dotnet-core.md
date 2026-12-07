# ADR-0001: Pointy-Top Hex Topology, Engine-Free `Civitas.Core`, and MonoGame Dual Orthographic Client

- **Status:** Accepted *(hex-edge border placement superseded by [ADR-0002](0002-tile-owned-borders-and-unified-multiscale-maps.md); MonoGame client engine superseded by [ADR-0003](0003-godot4-dotnet-client-engine.md))*
- **Date:** 2026-12-01
- **Tracking Issue:** [#6](https://github.com/ahuelsmann/Civitas/issues/6)

## Context

**Civitas** is a turn-based 4X strategy game centered on manual tile-by-tile infrastructure, tangible fortified borders and checkpoints, multi-day epic campaigns (`32x32` chunked cylindrical worlds), and instant switching (`Tab`) between a `90°` 2D tactical map and a `30°–35°` 2.5D isometric diorama.

Early bootstrap choices determine long-term velocity and simulation integrity across three axes:
1. **Map Topology:** Whether to commit directly to a concrete hex geometry or hide world coordinates behind generic `IMapTopology` abstractions (e.g., to keep square and hex grids interchangeable).
2. **Simulation Boundary:** Whether game rules, AI/pathfinding, and save states live inside rendering classes or in a pure, headless `.NET 10` library.
3. **Client Framework & Camera:** How to deliver both classic 2D strategic legibility (*Civ I*) and 2.5D tabletop depth (*Civ II*) without maintaining two separate asset pipelines or heavy 3D engine lock-in.

## Decision

1. **Concrete Pointy-Top Hex Geometry (No `IMapTopology` Abstraction):**
   - Standardize across the entire codebase on **Pointy-Top Hexes** using axial coordinates `HexCoord(int Q, int R)` (`S = -Q - R`) for distance/ring/direction math and **odd-r offset coordinates `(col, row)`** for dense chunked array storage and East-West cylindrical wrapping (`HexMapDimensions`).
   - Represent directional tile-to-tile neighbor links (such as road links or autotiled border-tile connections) via an immutable 6-bit value type `HexEdgeMask` indexed by `HexDirection` (`NorthEast = 0` clockwise to `NorthWest = 5`), with explicit helpers enforcing reciprocal link symmetry between neighboring hexes. *(Note: Physical borders and border crossings themselves are tile-owned rather than stored between edges; see [ADR-0002](0002-tile-owned-borders-and-unified-multiscale-maps.md).)*
   - Reject `IMapTopology` or runtime-swappable grid abstractions: hex neighbor cardinality (`6`), edge masks (`6` bits), chunk portal geometry, and hex rendering are foundational domain invariants.

2. **Strict Engine-Free `Civitas.Core` (`net10.0`, Zero External NuGet Packages):**
   - Place all world geometry, simulation state, pathfinding (`HPA*`), progression trees (*Technology, Culture, Laws*), state diplomacy, espionage, and savegame logic inside `src/Civitas.Core` with **zero** external NuGet dependencies.
   - Guard this boundary continuously via `tests/Civitas.Architecture.Tests`, verifying that `Civitas.Core`'s assembly manifest never references `MonoGame*`, `Myra*`, or `Civitas.Client`.

3. **MonoGame (`DesktopGL`) Client with Unified Orthographic Dual-View Camera *(Superseded by [ADR-0003](0003-godot4-dotnet-client-engine.md))*:**
   - Implement `src/Civitas.Client` on `MonoGame.Framework.DesktopGL` targeting `net10.0`.
   - Drive both camera modes (`CameraViewMode.TopDown2D` at `90°` and `CameraViewMode.Isometric25D` at `30°–35°` pitch) from a single world-space coordinate plane using orthographic projection matrices, allowing `Tab` to transition seamlessly on one shared geometry and asset pipeline.
   - Support `--headless-check` in `Civitas.Client` so CI pipelines validate client startup invariants without requiring a GPU or window server.

## Consequences

- **Positive:**
  - Zero virtual-dispatch or abstraction tax in inner pathfinding (`HPA*`), visibility, and chunk-serialization loops; `HexCoord` and `HexEdgeMask` remain compact stack/array value types.
  - Millisecond-fast `dotnet test` execution in `Civitas.Core.Tests` and full headless simulation testing on Linux and Windows CI runners.
  - One rendering pipeline and asset set serves both `90°` 2D tactical and `32°` 2.5D isometric camera modes without perspective distortion.
- **Trade-offs:**
  - Changing away from Pointy-Top hexes later would require rewriting coordinate math and rendering meshes; this is intentional and aligned with the finalized [Game Vision](../game-vision.md).
  - High-density `F1`–`F7` command ledgers will require deliberate UI layout and keyboard navigation engineering on top of MonoGame in subsequent slices.
