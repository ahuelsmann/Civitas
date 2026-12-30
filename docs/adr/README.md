# Architecture decision records

Reserve the next four-digit ADR number and record each material architectural decision with its status, context, decision, and consequences. Keep filenames and numbers immutable; if a later decision supersedes an earlier one, mark the older entry `Superseded by ADR-XXXX` and cross-link both records.

| Decision | Status |
| --- | --- |
| [ADR-0001: Pointy-Top Hex Topology, Engine-Free `Civitas.Core`, and MonoGame Dual Orthographic Client](0001-hex-topology-and-headless-dotnet-core.md) | Accepted *(border-edge placement superseded by [ADR-0002](0002-tile-owned-borders-and-unified-multiscale-maps.md); MonoGame client superseded by [ADR-0003](0003-godot4-dotnet-client-engine.md))* |
| [ADR-0002: Tile-Owned Borders, Border Crossings, and Unified Multi-Scale Hex Maps](0002-tile-owned-borders-and-unified-multiscale-maps.md) | Accepted |
| [ADR-0003: Godot 4.7.2 (.NET / C#) Client Engine and A+B Hybrid 3D Hex Cartography](0003-godot4-dotnet-client-engine.md) | Accepted |
| [ADR-0004: Layered Solution Architecture (`Civitas.Core` -> `Civitas.Application` -> `Civitas.Client`), Pure DI, Async Services & File-Size Gates](ADR-0004-layered-solution-architecture.md) | Accepted |
| [ADR-0005: Local AI First — Hybrid Game AI, World Storytelling & `Nucleora.AI.Abstractions` Boundary](0005-local-ai-first-hybrid-game-ai.md) | Accepted |
| [ADR-014: Modular Graphical 4X Framework (`Civitas.Rendering.Contracts` ↔ Godot 4.7 Forward+)](ADR-014-modular-4x-graphics-framework.md) | Accepted |

See [AGENTS.md](../../AGENTS.md) for engineering governance and [docs/game-vision.md](../game-vision.md) for the full gameplay and technical specification.
