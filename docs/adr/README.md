# Architecture decision records

Reserve the next four-digit ADR number and record each material architectural decision with its status, context, decision, and consequences. Keep filenames and numbers immutable; if a later decision supersedes an earlier one, mark the older entry `Superseded by ADR-XXXX` and cross-link both records.

| Decision | Status |
| --- | --- |
| [ADR-0001: Pointy-Top Hex Topology, Engine-Free `Civitas.Core`, and MonoGame Dual Orthographic Client](0001-hex-topology-and-headless-dotnet-core.md) | Accepted *(border-edge placement superseded by [ADR-0002](0002-tile-owned-borders-and-unified-multiscale-maps.md))* |
| [ADR-0002: Tile-Owned Borders, Border Crossings, and Unified Multi-Scale Hex Maps](0002-tile-owned-borders-and-unified-multiscale-maps.md) | Accepted |

See [AGENTS.md](../../AGENTS.md) for engineering governance and [docs/game-vision.md](../game-vision.md) for the full gameplay and technical specification.
