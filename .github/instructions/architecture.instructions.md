---
description: 'Project layering, deterministic simulation invariants, and analyzer quality standards.'
applyTo: 'src/**,tests/**'
---

# Architecture

- **Keep `Civitas.Core` 100% engine-free:** `Civitas.Core` holds world geometry, hex-edge borders, deterministic turn rules, pathfinding, progression trees, diplomacy, and save schemas. It must never reference `MonoGame*`, UI libraries, or `Civitas.Client`. `tests/Civitas.Architecture.Tests` enforces this invariant on every build.
- **Concrete Pointy-Top Hex Geometry:** Use `HexCoord` (axial `Q, R`), `HexDirection` (`0..5` clockwise from `NorthEast`), `HexEdgeMask` (6-bit value type with reciprocal neighbor helpers), and `HexMapDimensions` (odd-r offset storage with East-West cylindrical wrapping and `32x32` chunk constants). Avoid speculative `IMapTopology` interfaces ([ADR-0001](../../docs/adr/0001-hex-topology-and-headless-dotnet-core.md)).
- **Deterministic Simulation:** Keep simulation calculations deterministic across OS/CPU architectures using integer math, explicit ordering, and seeded PRNG state. Reserve `float` / `Matrix` math for camera/rendering code in `Civitas.Client`.
- **Headless Testability:** `Civitas.Client` must support `--headless-check` so CI runners without a GPU or display server can validate client bootstrap invariants cleanly.
- **Zero Analyzer Downgrades:** `Release` builds compile with `AnalysisMode=All` and `TreatWarningsAsErrors=true`. Satisfy security, reliability, performance, and API design rules directly in code instead of suppressing `CAxxxx` diagnostics.
