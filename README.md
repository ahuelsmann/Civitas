# Civitas

**Back to the roots.** A deliberate, turn-based 4X grand strategy game inspired by the tactile golden era of *Civilization I & II*—where nothing happens automatically and every road, border wall, and outpost of your state is earned by hand.

---

## Core Pillars

### 1. Zero Automation
Modern 4X games abstract logistics and territory into passive sliders and autonomous AI worker swarms. **Civitas** restores deliberate human command:
- **Manual Tile-by-Tile Engineering:** Roads, specialized extraction sites, airfields, radar stations, and fortifications are built explicitly by engineering units spending Movement and Action Points.
- **Player-Drawn Blueprints & Corridors:** Plan multi-turn road corridors, defensive perimeters, and industrial zones directly on the map as persistent visual blueprints—never autonomous AI auto-workers making choices behind your back.

### 2. Pointy-Top Hex World & Tangible Edge Borders
- **Cylindrical Worlds at Epic Scale:** Configurable map dimensions from compact theaters up to multi-day epic campaigns with seamless East-West cylindrical wrapping and polar ice boundaries, streamed in cache-friendly `32x32` chunks.
- **Hex Tiles + Physical Hex-Edge Fortifications:** Cities, roads, watchtowers, and specialized sites occupy **Pointy-Top Hex tiles**, while physical **walls, fences, checkpoints, and gates** are built directly along the **6 shared hex edges**. Territory is held by stone, steel, and garrisoned border posts—not passive culture blobs.

### 3. Three Orthogonal Progression Trees & State Diplomacy
- **Technology, Culture, and Laws:**
  - **Technology** unlocks material capabilities, infrastructure, and military hardware.
  - **Culture** shapes civic cohesion, state identity, and public legitimacy.
  - **Laws** define constitutional and political paths with sharp, structural trade-offs rather than linear bonuses.
- **Persona-Free State Diplomacy & Cold-War Espionage:** Negotiate with institutional states—not cartoon leaderheads—through formal treaties, border regimes, embargoes, and covert intelligence operations featuring **Secret Service**, **Secret Police**, **Secret Agents**, and black-budget installations such as **Area 51**.

### 4. Classic PC Command Ledgers (`F1`–`F7`) & Dual Orthographic Camera
- **High-Density Command Ledgers (`F1`–`F7`):** Keyboard-first, sortable PC tables give instant command over cities, industrial/military sites, border posts, logistics corridors, intelligence networks, and state decrees without tedious map-hunt micromanagement.
- **Dual Orthographic Perspective (`Tab`):** Press `Tab` at any moment to switch seamlessly between a crisp **`90°` 2D tactical map** (*Civ I* strategic clarity) and a **`30°–35°` 2.5D isometric diorama** (*Civ II* tabletop depth) backed by one unified orthographic renderer and shared asset set.

---

## Architecture Overview

| Project | Target | Responsibility |
| --- | --- | --- |
| [`src/Civitas.Core`](src/Civitas.Core) | `net10.0` | Engine-free, deterministic simulation core, Pointy-Top hex math, cylindrical wrapping, and edge-border masks (`0` external NuGet packages) |
| [`src/Civitas.Client`](src/Civitas.Client) | `net10.0` | Cross-platform MonoGame DesktopGL shell with dual orthographic camera (`90°` 2D <-> `32°` 2.5D) |
| [`tests/Civitas.Core.Tests`](tests/Civitas.Core.Tests) | `net10.0` | Unit tests for hex coordinates, neighbor symmetry, odd-r offset conversion, cylindrical wrap, and reciprocal edge masks |
| [`tests/Civitas.Architecture.Tests`](tests/Civitas.Architecture.Tests) | `net10.0` | Enforces strict dependency boundaries (`Civitas.Core` never references `MonoGame`, UI toolkits, or `Civitas.Client`) |

Further documentation:
- [Game Vision & Technical Architecture](docs/game-vision.md)
- [ADR Index](docs/adr/README.md) · [ADR-0001: Pointy-Top Hex Topology & Headless .NET Core](docs/adr/0001-hex-topology-and-headless-dotnet-core.md)
- [Agent Workflow & Governance](AGENTS.md)

---

## Quickstart

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.100` or newer feature band via [`global.json`](global.json))
- Visual Studio 2022 (17.13+) or Visual Studio 2026 with `.slnx` support (optional, for IDE workflow)

### Build & Test (CLI)

```powershell
dotnet build Civitas.slnx -c Release
dotnet test Civitas.slnx -c Release --no-build
```

### Run the Prototype Shell

- **Visual Studio 2022 / 2026:** Open [`Civitas.slnx`](Civitas.slnx), set `Civitas.Client` as the startup project, and press **`F5`**.
- **Command Line:**
  ```powershell
  dotnet run --project src/Civitas.Client/Civitas.Client.csproj
  ```
  - Press **`Tab`** to smoothly toggle between the **`90°` Top-Down 2D** tactical view and **`32°` Isometric 2.5D** orthographic projection.
  - Use **`WASD` / Arrow Keys** to pan the camera and **`Escape`** to exit.
- **Headless CI Check:**
  ```powershell
  dotnet run --project src/Civitas.Client/Civitas.Client.csproj -c Release -- --headless-check
  ```

---

## License

Released under the [MIT License](LICENSE). Copyright (c) 2026 Andreas Huelsmann.
