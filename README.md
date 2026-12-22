# Civitas

**Back to the roots.** A deliberate, turn-based 4X grand strategy game inspired by the tactile golden era of *Civilization I & II*—where every road, fortified border tile, checkpoint, and off-world outpost is earned by hand across unified planetary, star system, and galaxy hex maps.

---

## Core Pillars

### 1. Deliberate Command & Optional Tech-Unlocked Automation
Modern 4X games force passive empire sprawl through opaque sliders and autonomous worker swarms from Turn 1. **Civitas** starts with deliberate human command:
- **Manual Tile-by-Tile Engineering:** Roads, specialized extraction sites, airfields, spaceports, radar/surveillance stations, and fortifications are built explicitly by units spending Movement and Action Points.
- **Player-Drawn Blueprints & Optional Tech Automation:** Plan multi-turn road corridors, border lines, and industrial zones directly on the map as persistent visual blueprints. Later technologies unlock **optional automation** (such as Auto-Explore and automated freighter routes) under explicit player control.

### 2. Unified Multi-Scale Pointy-Top Hex World & Tile-Owned Borders
- **Everything Lives on Hex Tiles:** Cities, roads, watchtowers, fortified borders (`Fence`, `Wall`, `FortifiedLine`), and **border crossings** (`BorderCrossing` checkpoints with `Open`, `Customs`, `Restricted`, and `Closed` regimes) live directly **on Pointy-Top hex tiles**—never drawn or simulated between tile edges. Adjacent border and crossing tiles connect cleanly through their centers along shared neighbor directions.
- **„Map ist Map“ (`Planet`, `StarSystem`, `Galaxy`):** One unified Pointy-Top hex engine powers planetary theaters (cylindrical East-West wrap, polar bounds, `32x32` chunks), Star System maps, and Galaxy maps with direct map combat and a shared turn cadence.
- **Turn-1 Space Fog & Exploration:** Star System / Galaxy views exist from Turn 1 (initially only Earth, Moon, and Sun are visible; the rest starts in **Fog**). Technologies unlock scouts, ships, aircraft, satellites, telescopes, space probes, deep-space research ships, and surveillance stations to clear Fog, plus **Settler + Colony Ship** landings and space special tiles (**Checkpoints**, **Surveillance**, **Research**, **Asteroid Mining**, **Jump Gates**).

### 3. Streamlined Logistics, Three Progression Axes & Open-Ended Statecraft
- **~7 Clear Resources (No Complex Production Chains):** Planetary networks and Spaceport/Freighter logistics move ~7 readable resources cleanly across planetary and space theaters.
- **Technology, Culture, and Laws:** Three orthogonal progression axes governing material hardware/sensors, civic legitimacy, and constitutional trade-offs *(detailed tree content will be designed in later slices)*. **Culture & Laws** have **mutually exclusive branching forks** (choosing one branch locks out the alternative branches at that fork—no civilization can unlock every Culture or Law path), while **Technology** stays broadly open **but** supports **cross-tree constraints/interactions** with Culture and Laws (e.g., an authoritarian Culture or specific Law can forbid/lock certain Technologies, or enable others).
- **Simple, Impersonal State Diplomacy & Espionage:** Negotiate with institutional states—never cartoon leaderheads—through formal treaties, checkpoint regimes, embargoes, and covert intelligence (**Secret Service**, **Secret Police**, **Secret Agents**, **Area 51**).
- **Open-Ended Campaigns:** No artificial victory conditions—play endlessly and compare empires anytime via the discipline comparison ledger (`F7`).

### 4. Classic PC Command Ledgers (`F1`–`F7`) & Dual Orthographic Camera
- **High-Density Command Ledgers (`F1`–`F7`):** Keyboard-first, sortable PC tables give instant command over cities/colonies, infrastructure & space sites, military forces, tile-owned borders & crossings, progression, state diplomacy, intelligence dossiers, and the anytime discipline comparison ledger (`F7`).
- **Dual Orthographic Perspective (`Tab`):** Press `Tab` at any moment to switch seamlessly between a crisp **`90°` 2D tactical map** (*Civ I* strategic clarity) and a **`30°–35°` 2.5D isometric diorama** (*Civ II* tabletop depth) backed by one unified orthographic renderer and shared asset set.

---

## Architecture Overview

| Project | Target | Responsibility |
| --- | --- | --- |
| [`src/Civitas.Core`](src/Civitas.Core) | `net10.0` | Engine-free, deterministic simulation core, Pointy-Top hex math, cylindrical wrapping, `MapScale`, tile-owned border grids, and directional link masks (`0` external NuGet packages) |
| [`src/Civitas.Application`](src/Civitas.Application) | `net10.0` | Engine-free presentation & async application services (`CampaignLedgerPresenter`, `ICampaignGeneratorService`, `ICampaignSaveService` with atomic JSON saves; references only `Civitas.Core`) |
| [`src/Civitas.Client`](src/Civitas.Client) | `net10.0` | Godot 4.7.2 (.NET / C#) client with Pure DI composition root (`CivitasClientCompositionRoot`), `A+B Hybrid` 3D hex cartography, dual orthographic camera (`90°` 2D <-> `32°` 3D), `360°` yaw rotation, multi-scale zoom, and `F1`–`F7` Command Ledgers |
| [`tests/Civitas.Core.Tests`](tests/Civitas.Core.Tests) | `net10.0` | Unit tests for hex coordinates, neighbor symmetry, odd-r offset conversion, cylindrical wrap, tile-owned borders, and directional link masks |
| [`tests/Civitas.Application.Tests`](tests/Civitas.Application.Tests) | `net10.0` | Unit tests for `CampaignLedgerPresenter` (`F1`–`F7`), `AsyncCampaignGeneratorService`, and atomic `JsonCampaignSaveService` round-trips |
| [`tests/Civitas.Architecture.Tests`](tests/Civitas.Architecture.Tests) | `net10.0` | Enforces strict dependency boundaries (`Civitas.Core` 0 deps; `Civitas.Application` Core-only, 0 Godot refs) and `<= 700` line limits on every `.cs` file in `src/` |

Further documentation:
- [Game Vision & Technical Architecture](docs/game-vision.md)
- [Official Art Bible (`A+B Hybrid` Visual Direction)](docs/art-bible/README.md)
- [ADR Index](docs/adr/README.md) · [ADR-0001: Pointy-Top Hex Topology & Headless .NET Core](docs/adr/0001-hex-topology-and-headless-dotnet-core.md) · [ADR-0002: Tile-Owned Borders & Unified Multi-Scale Maps](docs/adr/0002-tile-owned-borders-and-unified-multiscale-maps.md) · [ADR-0003: Godot 4.7.2 (.NET / C#) Client Engine](docs/adr/0003-godot4-dotnet-client-engine.md) · [ADR-0004: Layered Solution Architecture](docs/adr/ADR-0004-layered-solution-architecture.md) · [ADR-0005: Local AI First & Hybrid Game AI](docs/adr/0005-local-ai-first-hybrid-game-ai.md)
- [Spec-Kit Feature Specifications](specs/README.md)
- [Agent Workflow & Governance](AGENTS.md)

---

## Quickstart

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.100` or newer feature band via [`global.json`](global.json))
- [Godot Engine 4.7.2 (.NET)](https://godotengine.org/download) (`godot` / `godot_console` in `PATH`)
- Visual Studio 2026 (18.0+) with `.slnx` and `.NET 10` support (optional, for IDE workflow)

### Build & Test (CLI)

```powershell
dotnet build Civitas.slnx -c Release
dotnet test Civitas.slnx -c Release --no-build
```

### Run the Godot 4.7.2 Client Demo

- **Command Line (Interactive):**
  ```powershell
  godot --path src/Civitas.Client
  ```
  - **`WASD` / Arrow Keys / `Left+Right` Mouse Chord:** Pan across the map
  - **`Q` / `E` / Middle-Mouse-Drag / (`Alt` +) Right-Mouse-Drag:** Smooth `360°` yaw rotation and clamped `3D` pitch tilt
  - **`PageUp` / `PageDown`:** Smoothly tilt `3D` camera pitch between flat diorama and steep top-down overview
  - **Compass Click / `Home`:** Smoothly align camera North (`0°`) and reset `3D` tilt (`32°`)
  - **`Tab`:** Smoothly toggle between `3D` diorama and **`90°` Top-Down 2D** orthographic projection
  - **Mouse Wheel (or `0` / `1` / `2` / `3`):** Continuous multi-scale semantic zoom across **City** ↔ **Earth** (`Planet`) ↔ **Star System** ↔ **Galaxy**
  - **`F1`–`F7`:** Toggle the **PC Command Ledger** overlay
  - **`R`:** Reset camera orientation and framing (`Escape` opens pause menu or closes ledger)
- **Headless Engine Verification:**
  ```powershell
  godot_console --headless --path src/Civitas.Client --quit
  ```

---

## License

Released under the [MIT License](LICENSE). Copyright (c) 2026 Andreas Huelsmann.
