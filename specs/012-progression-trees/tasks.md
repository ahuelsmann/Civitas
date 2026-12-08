# Tasks: Mutually Exclusive Culture/Laws Forks & Cross-Tree Progression

- [x] T001 Implement engine-free `Civitas.Core.Progression` domain model (`ProgressionTreeKind`, `ProgressionEra`, `ProgressionNodeStatus`, `ProgressionNode`, `ProgressionGraph`, `ProgressionDecisionPreview`, `ProgressionState`, `DefaultProgressionCatalog`).
- [x] T002 Integrate `ProgressionState` and `TryUnlockProgressionNode` into `PlanetTurnSession` backed by `ResourceStockpile` credits.
- [x] T003 Wire `PlanetTurnSession.Progression` into Godot 4.7.2 `F6` Trees Ledger (`WorldMapSceneBuilder`, `CommandLedgerHud`, `Main`) with era grouping, status badges, decision preview panel, and unlock action.
- [x] T004 Update `CHANGELOG.md` `[Unreleased]` entry for `#12` while preserving `#23`.
- [x] T005 Run automated verification gates: `dotnet test` (NUnit 5 unit tests and architecture tests), coverage thresholds, Stryker.NET mutation testing, Godot 4.7.2 `--headless --quit` check, `Test-LineEndings.ps1`, `Test-DocumentationLinks.ps1`, and `Test-SpecKitGovernance.ps1`.
