# Civitas — Game Vision & Technical Architecture

This specification captures the foundational product vision and technical architecture established by the maintainer and Smart-Council for **Civitas**. Pair this document with [ADR-0001](adr/0001-hex-topology-and-headless-dotnet-core.md) and [AGENTS.md](../AGENTS.md).

---

## 1. Design Philosophy: Deliberate Human Command

**Civitas** rejects passive empire automation in favor of readable, high-agency grand strategy:

1. **Zero Automation:** No AI auto-workers, auto-explore toggles, or autonomous city governors. Every road segment, mine, radar array, watchtower, and border gate is ordered deliberately by spending unit Movement Points and Action Points.
2. **Blueprints & Corridors Over Micromanagement Fatigue:** Large empires remain joyful to command at scale through **player-drawn blueprints** (planned road corridors, wall traces, site designations) combined with **high-density PC command ledgers (`F1`–`F7`)**—giving the player total control without repetitive blind clicking.
3. **Physical Geography & Hard Borders:** Sovereignty is established on the ground. Hex tiles host settlements, logistics, and outposts; hex edges carry physical fences, fortified walls, and controlled border gates that regulate movement, trade, and infiltration.

---

## 2. World Geometry & Spatial Partitioning

### Pointy-Top Hex Topology
- **Canonical Coordinate System:** Simulation logic operates directly on **Pointy-Top Hexes** using axial coordinates `HexCoord(Q, R)` with derived cube coordinate `S = -Q - R` (see [ADR-0001](adr/0001-hex-topology-and-headless-dotnet-core.md)).
- **Storage & Wrapping Projection:** Map arrays and chunk buffers address tiles in **odd-r offset coordinates `(col, row)`** where `0 <= col < Width` and `0 <= row < Height`:
  - **East-West Cylindrical Wrap:** Columns wrap seamlessly modulo `Width` (`(col % Width + Width) % Width`), enabling circumnavigation, trans-oceanic logistics, and polar-adjacent air/missile arcs.
  - **North-South Polar Bounds:** Rows `[0, Height - 1]` are bounded hard edges representing northern and southern polar caps.
- **Hex Tiles vs. Hex Edges:**
  - **Tile Layer:** Terrain elevation/biome, road hub state, city center or specialized extra-urban site (fortress, airfield, port, radar, silo, black-site), and unit stacks/garrisons.
  - **Edge Layer (`HexEdgeMask`):** 6-bit per-tile bitmask indexed by `HexDirection` (`NorthEast`, `East`, `SouthEast`, `SouthWest`, `West`, `NorthWest`). Shared edges between adjacent hexes maintain reciprocal symmetry (`dir` on tile `A` mirrors `dir.Opposite()` on neighbor `B`), supporting directional road links and physical border segments (fences, stone walls, fortified checkpoints, and treaty gates).

### `32x32` Chunk Layout & Campaign Scale
- Maps partition cleanly into **`32x32` hex chunks** (`1,024` tiles per chunk) aligned to offset `(col >> 5, row >> 5)`.
- Struct-of-arrays / compact value-type chunk storage keeps terrain, road masks, border-edge masks, and visibility bitsets contiguous in CPU cache, scaling effortlessly from **Compact** (`64x32`) theaters to **Epic** (`256x160`) and **Gigantic** (`384x256`) multi-day campaigns.
- Dirty-chunk tracking ensures the renderer rebuilds vertex batches only for chunks whose terrain, infrastructure, or fog-of-war changed during a turn.

---

## 3. Simulation Performance & Persistence

### Deterministic Core & `<500 ms` Turn Budget
- `Civitas.Core` is 100% deterministic: simulation rules use integer / fixed-point arithmetic and explicit seeded PRNG streams—never `float`/`double` randomness or wall-clock state.
- **Hierarchical Pathfinding (`HPA*`):** Inter-chunk portals aligned along `32x32` chunk boundaries accelerate long-range road routing, supply validation, and AI operational planning. End-of-turn resolution across epic maps targets **`<500 ms`** (`p95`) on desktop hardware.

### Multi-Day Session Logbook & Versioned Savegames
- Epic campaigns span multiple real-world days or weeks. To eliminate "cold-load amnesia" when returning to a 200-turn campaign:
  - **Campaign Logbook & Briefing:** Save files persist player-authored operational notes, active blueprint corridors, unresolved border incidents, and a structured "Last Session Briefing" summary upon reload.
  - **Versioned Save Envelopes:** Savegames carry an explicit schema version header, deterministic state checksum, and forward-compatible chunk serialization so campaign saves remain inspectable and migratable across minor releases.

---

## 4. Progression, Statecraft & Covert Cold War

### Three Orthogonal Progression Trees
Instead of a single linear tech race, every state navigates three distinct axes:

| Tree | Domain | Strategic Role |
| --- | --- | --- |
| **Technology** | Capabilities & Hardware | Unlocks engineering techniques, Metallurgy -> Rail -> Aviation -> Satellites, industrial throughput, and military/intelligence systems |
| **Culture** | Cohesion & Legitimacy | Shapes civic resilience, assimilation, state prestige, public morale, and resistance to foreign subversion |
| **Laws** | Constitutional & Political Paths | Enacts binding legal regimes (border control, conscription, property, press/censorship, emergency powers) where every law carries structural trade-offs |

### Persona-Free State Diplomacy & Intelligence
- **Institutional States, Not Cartoon Personas:** Diplomacy models sovereign states defined by geopolitical interests, active **Laws**, border friction, trade dependencies, and treaty compliance—never immortal caricatures holding personal grudges.
- **Treaties & Border Regimes:** Demilitarized zones, transit corridors, customs unions, mutual defense pacts, and physical gate permissions enforced directly on map edges.
- **Espionage & Clandestine Agencies:** Dedicated institutions and field operatives bring Cold-War tension to peacetime borders:
  - **Secret Service:** Counter-intelligence, diplomatic wiretaps, and protection of high-value state infrastructure.
  - **Secret Police:** Internal security, dissent suppression, and counter-sabotage—governed and constrained by the state's active **Laws**.
  - **Secret Agents:** Manual covert field units capable of crossing unguarded border edges, infiltrating cities, photographing radar/missile sites, or sabotaging rail junctions.
  - **Area 51 & Black-Budget Sites:** Remote, fortified extra-urban research complexes concealed from standard diplomatic visibility, accelerating prototype aerospace and intelligence breakthroughs if kept secret from rival agents.

---

## 5. Classic PC Interface & Dual Orthographic Renderer

### Keyboard-First Command Ledgers (`F1`–`F7`)
High-density, sortable, filterable PC tables keep large empires transparent at a glance:

| Key | Ledger | Purpose |
| --- | --- | --- |
| `F1` | **Cities & Production** | Population, yields, garrison status, active build orders, and jump-to-tile navigation |
| `F2` | **Infrastructure & Sites** | Extra-urban mines, ports, airfields, radar arrays, silos, and active engineering blueprints |
| `F3` | **Military & Order of Battle** | Field armies, Action Points remaining, supply status, and unit readiness |
| `F4` | **Borders & Checkpoints** | Fortified wall segments, gate regimes, customs throughput, and border violations |
| `F5` | **Progression (`Tech / Culture / Laws`)** | Unified view of research allocation, civic cohesion, and active constitutional laws |
| `F6` | **State Diplomacy & Trade** | Treaties, embargoes, bilateral trade balances, and diplomatic incidents |
| `F7` | **Intelligence & Logbook** | Secret Service / Secret Police dossiers, field agent missions, Area 51 security, and campaign logbook |

### MonoGame Dual Orthographic Camera (`Tab`)
- Built on **MonoGame (`DesktopGL`)** over OpenGL/SDL2 for crisp, low-overhead cross-platform desktop execution.
- **Single World Geometry, Two Orthographic Projections:**
  - **`90°` Top-Down 2D (`CameraViewMode.TopDown2D`):** Pure planimetric hex grid with maximum tactical legibility, crisp border-edge glyphs, and clean blueprint overlays (*Civ I* spirit).
  - **`30°–35°` Isometric 2.5D (`CameraViewMode.Isometric25D`):** Tilted orthographic diorama (`32°` default pitch) giving physical relief to walls, watchtowers, terrain elevation, and cities (*Civ II* spirit) without perspective foreshortening distortion.
- Pressing **`Tab`** interpolates smoothly between both camera modes against the exact same world coordinates, chunk meshes, and shared art assets—zero duplicate rendering pipelines.
