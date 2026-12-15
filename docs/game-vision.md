# Civitas — Game Vision & Technical Architecture

This specification captures the finalized product vision and technical architecture established by the maintainer and Smart-Council for **Civitas**. Pair this document with [ADR-0001](adr/0001-hex-topology-and-headless-dotnet-core.md), [ADR-0002](adr/0002-tile-owned-borders-and-unified-multiscale-maps.md), and [AGENTS.md](../AGENTS.md).

---

## 1. Design Philosophy: Deliberate Human Command

**Civitas** rejects passive empire sprawl in favor of readable, high-agency grand strategy across planetary and interstellar theaters:

1. **Manual Engineering First, Tech-Unlocked Automation Optional:** Every road segment, mine, radar array, watchtower, border fortification, and space station begins under explicit human command—units spend Movement Points and Action Points, and players draw persistent multi-turn blueprints. Later technologies unlock **optional automation** (such as Auto-Explore and automated freighter routes) so late-game scale stays rewarding without surrendering strategic intent.
2. **Everything Lives on Hex Tiles (`#8`):** Sovereignty, infrastructure, roads, fortified borders, and **border crossings** (`BorderCrossing` checkpoints) all live **directly on Pointy-Top hex tiles**—never drawn or simulated between tile edges. Territory is held by physical border lines (`Fence`, `Wall`, `FortifiedLine`) and staffed checkpoint tiles (`Open`, `Customs`, `Restricted`, `Closed`).
3. **Unified Multi-Scale Hex Maps („Map ist Map“, `#10`):** Planet maps, Star System maps, and Galaxy maps share the exact same Pointy-Top hex architecture, direct map combat, and shared turn cadence.
4. **Streamlined Logistics & Open-Ended Play (`#11`):** ~7 clear resources power both planetary networks and Spaceport/Freighter logistics with **no complex production chains**. Campaigns play open-endedly with **no artificial victory conditions**, backed by an anytime discipline comparison ledger (`F7`).

---

## 2. World Geometry, Tile-Owned Borders & Multi-Scale Maps

### Pointy-Top Hex Topology & Multi-Scale Architecture (`MapScale`)
- **Canonical Coordinate System:** Simulation logic operates directly on **Pointy-Top Hexes** using axial coordinates `HexCoord(Q, R)` with derived cube coordinate `S = -Q - R` ([ADR-0001](adr/0001-hex-topology-and-headless-dotnet-core.md)).
- **One Engine Across Three Scales (`MapScale`):** `Planet`, `StarSystem`, and `Galaxy` maps use the same coordinate math, `32x32` chunk layout, direct map combat, and shared turn cadence ([ADR-0002](adr/0002-tile-owned-borders-and-unified-multiscale-maps.md)):
  - **`Planet`:** Cylindrical worlds in **odd-r offset coordinates `(col, row)`** with seamless East-West wrapping (`(col % Width + Width) % Width`) and bounded North-South polar caps (`[0, Height - 1]`).
  - **`StarSystem` & `Galaxy`:** Available from **Turn 1**—initially only **Earth**, **Moon**, and **Sun** are visible while the rest of space lies in **Fog**. Technologies unlock exploration units and sensors (scouts, ships, aircraft, satellites, telescopes, space probes, deep-space research ships, and surveillance stations) that actively clear Fog across scales.
  - **Space Age Colonization & Special Tiles:** Colonizing another world uses a **Settler + Colony Ship** landing directly on a target planet's hex tile. Space maps feature dedicated special tiles: **Checkpoints**, **Surveillance**, **Research**, **Asteroid Mining**, and **Jump Gates**.

### Tile-Owned Borders & Neighbor Connectivity
- **Tile Layer (`BorderTileKind` & `TileBorderState`):** Every tile owns its terrain elevation/biome, road hub state, city or extra-urban site, unit stacks, and any border structure: `None`, `Fence`, `Wall`, `FortifiedLine`, or `BorderCrossing` (carrying a `BorderCrossingRegime`: `Open`, `Customs`, `Restricted`, or `Closed`).
- **Directional Connectivity Mask (`HexEdgeMask`):** 6-bit per-tile directional bitmask indexed by `HexDirection` (`NorthEast`, `East`, `SouthEast`, `SouthWest`, `West`, `NorthWest`). Rather than storing walls *between* tiles, `BorderGrid` computes `GetConnectionMask(coord)` dynamically from adjacent border/crossing tiles (honoring East-West cylindrical wrapping) so simulation and rendering connect contiguous border lines seamlessly through tile centers.

### `32x32` Chunk Layout & Campaign Scale
- Maps partition cleanly into **`32x32` hex chunks** (`1,024` tiles per chunk) aligned to offset `(col >> 5, row >> 5)`.
- Compact value-type chunk storage keeps terrain, tile border states, directional masks, and visibility bitsets contiguous in CPU cache, scaling smoothly from **Compact** (`64x32`) theaters to **Epic** (`256x160`) and **Gigantic** (`384x256`) multi-day campaigns.
- Dirty-chunk tracking ensures the renderer rebuilds vertex batches only for chunks whose terrain, infrastructure, or fog-of-war changed during a turn.

---

## 3. Simulation Performance, Resources & Persistence

### Deterministic Core & `<500 ms` Turn Budget
- `Civitas.Core` is 100% deterministic: simulation rules use integer / fixed-point arithmetic and explicit seeded PRNG streams—never `float`/`double` randomness or wall-clock state.
- **Hierarchical Pathfinding (`HPA*`):** Inter-chunk portals aligned along `32x32` chunk boundaries accelerate long-range road routing, supply validation, and operational planning. End-of-turn resolution across epic maps targets **`<500 ms`** (`p95`) on desktop hardware. See also the [Galaxy Preload vs. On-Demand Benchmark Report](benchmarks/galaxy-preload-vs-ondemand.md).

### Streamlined Resource System (`~7` Resources, No Complex Chains)
- Both planetary and space theaters operate on **~7 clear, legible resources** rather than convoluted multi-tier crafting chains.
- Planetary road/rail networks feed local production and link seamlessly to **Spaceports and Freighters** (including optional tech-unlocked automated freighter routes) for off-world supply, asteroid mining, and colony support.

### Multi-Day Session Logbook & Versioned Savegames
- Epic campaigns span multiple real-world days or weeks. To eliminate "cold-load amnesia" when returning to a 200-turn campaign:
  - **Campaign Logbook & Briefing:** Save files persist player-authored operational notes, active blueprint corridors, unresolved border incidents, and a structured "Last Session Briefing" summary upon reload.
  - **Versioned Save Envelopes:** Savegames carry an explicit schema version header, deterministic state checksum, and forward-compatible chunk serialization so campaign saves remain inspectable and migratable across minor releases.

---

## 4. Progression, State Diplomacy & Open-Ended Play

### Three Orthogonal Progression Trees
Every state navigates three distinct axes *(detailed Technology, Culture, and Laws tree content will be designed in later slices, while these structural constraints apply from the start)*:
- **Culture & Laws** have **mutually exclusive branching forks**—choosing one branch locks out the alternative branches at that fork, so no civilization can unlock every Culture or Law path.
- **Technology** stays broadly open, **but** supports **cross-tree constraints and interactions** with Culture and Laws (for example, choosing an authoritarian Culture or specific Law can forbid or lock certain Technologies, or enable others).

| Tree | Domain | Strategic Role |
| --- | --- | --- |
| **Technology** | Capabilities, Sensors & Spaceflight | Unlocks engineering techniques, exploration units/sensors (scouts, ships, aircraft, satellites, telescopes, space probes, deep-space research ships, surveillance stations), Colony Ships, Jump Gates, and optional automation (Auto-Explore, automated freighter routes) |
| **Culture** | Cohesion & Legitimacy | Shapes civic resilience, assimilation, state prestige, public morale, and resistance to foreign subversion |
| **Laws** | Constitutional & Political Paths | Enacts binding legal regimes (border control, conscription, property, press/censorship, emergency powers) where every law carries structural trade-offs |

### Simple, Impersonal State Diplomacy & Intelligence
- **Institutional States, Not Cartoon Personas:** Diplomacy models sovereign states defined by geopolitical interests, active **Laws**, border friction, trade dependencies, and treaty compliance—never immortal caricatures holding personal grudges.
- **Treaties & Border Crossing Regimes:** Demilitarized zones, transit corridors, customs unions, mutual defense pacts, and physical checkpoint permissions (`Open`, `Customs`, `Restricted`, `Closed`) enforced directly on `BorderCrossing` hex tiles.
- **Espionage & Clandestine Agencies:** Dedicated institutions and field operatives bring Cold-War tension to peacetime borders:
  - **Secret Service:** Counter-intelligence, diplomatic wiretaps, and protection of high-value state infrastructure.
  - **Secret Police:** Internal security, dissent suppression, and counter-sabotage—governed and constrained by the state's active **Laws**.
  - **Secret Agents:** Manual covert field units capable of crossing unguarded border tiles, infiltrating cities, photographing radar/surveillance/missile sites, or sabotaging rail junctions.
  - **Area 51 & Black-Budget Sites:** Remote, fortified extra-urban research complexes concealed from standard diplomatic visibility, accelerating prototype aerospace and intelligence breakthroughs if kept secret from rival agents.

### Open-Ended Campaigns (No Artificial Victory Conditions)
- **Endless Play:** There are no artificial victory timers or arbitrary score cutoffs. Empires evolve continuously from planetary statecraft into solar-system and galactic presence.
- **Anytime Discipline Comparison Ledger (`F7`):** At any turn, players can open the comparison ledger to benchmark every state across territorial, economic, scientific, civic, military, and intelligence disciplines.

---

## 5. Classic PC Interface & Dual Orthographic Renderer

### Keyboard-First Command Ledgers (`F1`–`F7`)
High-density, sortable, filterable PC tables keep large multi-scale empires transparent at a glance:

| Key | Ledger | Purpose |
| --- | --- | --- |
| `F1` | **Cities, Colonies & Production** | Population, yields, garrison status, active build orders, and jump-to-tile navigation |
| `F2` | **Infrastructure, Space & Logistics** | Extra-urban mines, spaceports, freighters, asteroid mining, research/surveillance tiles, jump gates, and blueprints |
| `F3` | **Military & Order of Battle** | Planetary and space forces, Action Points remaining, supply status, and unit readiness |
| `F4` | **Borders & Crossings** | Tile-owned border lines (`Fence` / `Wall` / `FortifiedLine`), `BorderCrossing` checkpoint regimes, customs throughput, and border violations |
| `F5` | **Progression (`Tech / Culture / Laws`)** | Unified view of research allocation, civic cohesion, and active constitutional laws |
| `F6` | **State Diplomacy & Trade** | Treaties, embargoes, bilateral trade balances, and diplomatic incidents |
| `F7` | **Intelligence, Logbook & Discipline Ledger** | Secret Service / Secret Police dossiers, field agent missions, campaign logbook, and anytime state discipline comparison |

### MonoGame Dual Orthographic Camera (`Tab`)
- Built on **MonoGame (`DesktopGL`)** over OpenGL/SDL2 for crisp, low-overhead cross-platform desktop execution.
- **Single World Geometry, Two Orthographic Projections:**
  - **`90°` Top-Down 2D (`CameraViewMode.TopDown2D`):** Pure planimetric hex grid with maximum tactical legibility, crisp tile-owned border lines, distinct `BorderCrossing` gatehouse markings, and clean blueprint overlays (*Civ I* spirit).
  - **`30°–35°` Isometric 2.5D (`CameraViewMode.Isometric25D`):** Tilted orthographic diorama (`32°` default pitch) giving physical relief to walls, fortified bastions, border crossing pylons, terrain elevation, and cities (*Civ II* spirit) without perspective foreshortening distortion.
- Pressing **`Tab`** interpolates smoothly between both camera modes against the exact same world coordinates, chunk meshes, and shared art assets—zero duplicate rendering pipelines.

---

## 6. Reference Inspirations & Golden Visual Design Rules

Every visual, UI, audio, and gameplay slice in **Civitas** aligns with this curated North Star:

### Reference Games Matrix (What We Adopt vs. Explicitly Avoid)

| Inspiration | What We Adopt | What We Explicitly Avoid |
| --- | --- | --- |
| **Firaxis *Civilization* (I/II through VI)** | Tactile "one more turn" pull, unmistakable map legibility, hand-built roads & borders, warm stylized tabletop charm | Late-game urban sprawl covering the whole planet in sprawling multi-tile districts that destroy strategic clarity and natural beauty |
| ***Humankind*** | Opulent, vertical 3D landscapes with elevation drama, recognizable landmarks, and cultural depth | Cluttered, restless special-case mechanics |
| ***Master of Orion* (I & II)** | Iconic, immediately approachable Star System & Galaxy 4X sense of scale and discovery | Dated, cramped menus |
| ***Stellaris*** | Galactic epic scope, exotic worlds, anomalies, and wonder of exploration | **Overloaded, dense, tiny-font UI panels** |
| ***SimCity 2000*** | Lightweight, tactile dedicated City Layer (`#50`) for granaries, districts, and buildings | Full traffic/utility micro-simulation |
| ***Anno 1800*** *(Living Diorama Spirit)* | Close-up living micro-details that reward zooming in (scurrying desert spiders/scorpions, jungle monkeys/snakes, swaying fields, regional soundscapes) | Complex multi-tier goods chains |

### Golden Visual & UX Rules
1. **Compact Single-Hex Cities on the World Map (Anti-Sprawl Guarantee):** Cities remain crisp, iconic single-hex landmarks on the planetary map so the surrounding living world (forests, rivers, pastures, deserts, borders, roads) stays unobstructed and legible even in the late game. City construction lives cleanly on the dedicated **City Layer** (`#50`).
2. **Preserve the Crisp Stylized World Look — Offer Alternatives:** The clean, vibrant, readable stylized planetary look is a core identity asset. Alternative visual/texture styles (such as richer PBR surfaces) are offered as switchable options rather than replacing or muddying core readability.
3. **Vertical 3D Object Variety & Living Close-Up Details:** Biomes and exotic worlds must rise vertically with rich, varied silhouettes (varied tree species, mesas, rock arches, ruins, crystal cathedrals, volcanic calderas, giant bioluminescent alien mushrooms, glacial arches) plus zoom-LOD-culled living wildlife and region-aware ambient soundscapes (`#48`, `#72`).
