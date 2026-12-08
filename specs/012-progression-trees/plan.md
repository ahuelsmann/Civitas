# Implementation Plan: Mutually Exclusive Culture/Laws Forks & Cross-Tree Progression

**GitHub Issue:** #12

## Architecture & Layering

- **`src/Civitas.Core/Progression/` (`net10.0`, 0 external NuGet packages, [ADR-0001](../../docs/adr/0001-hex-topology-and-headless-dotnet-core.md)):**
  - Strictly preserves `Civitas.Core` zero-NuGet purity and Pointy-Top hex geometry rules (`HexCoord`, `HexDirection`, `HexEdgeMask`, `HexMapDimensions` remain untouched with zero `IMapTopology` or square-grid abstractions).
  - `ProgressionTreeKind`, `ProgressionEra`, `ProgressionNodeStatus`
  - `ProgressionNode` (immutable validated node definition)
  - `ProgressionGraph` (strict DAG + fork symmetry + transitive contradiction validator)
  - `ProgressionDecisionPreview` & `ProgressionState` (memoized $O(V + E)$ evaluation, bidirectional anti-bypass enforcement, pre-commitment decision preview, atomic credit spend via `ResourceStockpile`)
  - `DefaultProgressionCatalog` (21-node Ancient + Space Age vertical-slice catalog)
- **`src/Civitas.Core/Simulation/PlanetTurnSession.cs`:**
  - Expose `Progression` (`ProgressionState`) backed by `Stockpile` and `TryUnlockProgressionNode(string nodeId)`.
- **`src/Civitas.Client/Scripts/` (Godot 4.7.2 `.NET 10` Client):**
  - `WorldMapSceneBuilder.BuildTreesLedgerEntries`: emit Tree/Era-grouped progression entries with status badges and truthful direct/cross-tree impact details.
  - `CommandLedgerHud` + `Main`: display `F6` Trees Ledger with semantic badge colors, `ProgressionDecisionPreviewPanel`, and interactive `Unlock` action wired to `PlanetTurnSession.TryUnlockProgressionNode`.

## Validation Strategy

- NUnit 5 unit & integration tests (`tests/Civitas.Core.Tests/Progression/`, `PlanetTurnSessionTests.cs`) + `CoreDependencyBoundaryTests`.
- `Debug` & `Release` zero-warning builds (`AnalysisMode=All`, `TreatWarningsAsErrors=true`, `CLSCompliant=true`).
- Coverage ratchet (`>= 98%` line / `>= 94%` branch on `Civitas.Core`) and Stryker.NET (`>= 70%` mutation score).
- Godot 4.7.2 headless boot (`--headless --path src/Civitas.Client --quit`), line-ending, doc-link, formatting, and Spec-Kit governance checks.
