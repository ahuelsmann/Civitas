# Changelog

All notable changes to **Civitas** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and versioning follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- **Streamlined Planet & Galaxy Resource System (`#11`):** Engine-free `Civitas.Core.Economy` (`ResourceLayer`, `ResourceKind`, `ResourceYield`, `ResourceStockpile`, `TileResourceDeposit`, `FreighterTransfer`) with zero production chains, deterministic deposit placement in `PlanetMapGenerator` & `StarSystemGenerator`, live `PlanetTurnSession` turn yields (settlements, worked tiles, `BorderCrossing` tariffs) & stockpile accumulation, and live Top HUD Bar + `F2` Economy Ledger integration in Godot 4.7.2.
- **LMB Unit Selection, RMB Drag-to-Move 3D Path Arrow & 24 MP (`#22`):** Deterministic BFS `HexPathfinder` with cylindrical East-West wrapping, `PlanetTurnSession.TryMoveSettlerAlongPath` revealing Fog along every traversed tile, `24` starting movement points (`1` MP per passable neighbor tile), pulsing Settler selection ring, and live 3D Cyan/Red move-path arrow in Godot 4.7.2.
- **9 High-Craft PBR Low-Poly `.glb` 3D Models & ACES Color Grading (`#21`):** Reproducible glTF 2.0 generator (`tools/assets/generate_glb_models.py`), `CivitasModelLibrary` runtime loader (`settler_wagon.glb`, `pioneer_camp.glb`, `ancient_city.glb`, `border_crossing.glb`, `pine_cluster.glb`, `mountain_peak.glb`, `spaceport.glb`, `space_probe.glb`, `colony_ship.glb`), and tuned ACES Color Grading.
- **Artistic `Obsidian-Slate + Brass & Cyan` Runtime HUD (`#20`):** Floating Top Bar (live resources, Era/Turn/Seed plaque, Earth/Star System/Galaxy scale switcher), Bottom-Left Context Card, Bottom-Right `Grid`/`3D↔2D` toggles, horizontal `F1`–`F7` Ledger Dock, and `TURN [Space]` hub with HiDPI `1920×1080` `canvas_items` scaling.
- **3-Stage Settlement Flow & Vivid `A+B Hybrid` Visual Boost (`#19`):** `TerrainKind` (passable `Hills`, impassable `Mountains`/Water), `FogGrid`, `PlanetTurnSession` (`Settler Wagon -> Pioneer Camp [B] -> Ancient City [U]`, `EndTurn [Space]`), zero-gap hexes, `G`-key Grid ON/OFF toggle, and dynamic cloud/nebula Fog.
- **Deterministic Procedural World, Star System & Galaxy Generators + Official Art-Bible (`#13`):** Pure Q30 fixed-point `WorldSeed` / `DeterministicNoise`, `PlanetMapGenerator`, `StarSystemGenerator` (Turn-1 Fog revealing only Sun, Earth, and Moon + lazy planet seeds), `GalaxyGenerator`, live `N`-key seed regeneration, and `docs/art-bible/README.md`.
- **Stryker.NET Mutation Testing, Coverage Ratchet & BenchmarkDotNet (`#16`):** `dotnet-stryker 5.2.0` (`break: 70`), `coverlet.collector` + `Test-CoverageThresholds.ps1` (`98%` line / `94%` branch), `benchmarks/Civitas.Benchmarks`, and Visual Studio `%GODOT4%` `launchSettings.json`.
- **CI Hygiene, Security, Spec-Kit & System Audit Governance (`#15`):** `Test-LineEndings.ps1`, `Test-DocumentationLinks.ps1`, `Test-TestRunResults.ps1`, `Test-SpecKitGovernance.ps1`, `codeql.yml`, `dependabot.yml` (`nuget.org`-only), `dependency-review.yml`, `specs/README.md`, and `master-coordination.instructions.md`.
- **Godot 4.7.2 (.NET / C#) Client Migration (`#9`, `ADR-0003`):** Migrated `Civitas.Client` from MonoGame to `Godot.NET.Sdk/4.7.2` (`net10.0`) with free `360°` camera rotation, `32°` 3D ↔ `90°` 2D toggle, and continuous multi-scale zoom (`Planet <-> StarSystem <-> Galaxy`).
- **Tile-Owned Borders & Border Crossings (`#8`, `ADR-0002`):** Replaced hex-edge border walls with tile-owned `BorderTileKind`, `BorderCrossingRegime`, `TileBorderState`, `BorderGrid`, and `MapScale`.
- **Bootstrap Solution (`#6`, `ADR-0001`):** Engine-free `Civitas.Core` (`net10.0`, `0` NuGet packages), Pointy-Top `HexCoord` / `HexMapDimensions` / `HexEdgeMask`, NUnit 5 test suites, and `CoreDependencyBoundaryTests`.