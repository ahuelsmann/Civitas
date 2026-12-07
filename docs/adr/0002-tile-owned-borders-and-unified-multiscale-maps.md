# ADR-0002: Tile-Owned Borders, Border Crossings, and Unified Multi-Scale Hex Maps

- **Status:** Accepted
- **Date:** 2026-12-07
- **Tracking Issues:** [#8](https://github.com/ahuelsmann/Civitas/issues/8), [#10](https://github.com/ahuelsmann/Civitas/issues/10), [#11](https://github.com/ahuelsmann/Civitas/issues/11)
- **Supersedes (Partially):** Border-edge placement in [ADR-0001](0001-hex-topology-and-headless-dotnet-core.md)

## Context

[ADR-0001](0001-hex-topology-and-headless-dotnet-core.md) originally placed physical border walls, fences, and checkpoints along the shared **edges** between hex tiles (`HexEdgeMask`). During early prototyping and product-design refinement across issues `#8`, `#10`, and `#11`, three structural insights emerged:

1. **Tile-Owned Sovereignty & Gameplay Clarity (`#8`):**
   - Storing and rendering borders *between* hex edges creates ambiguity around ownership, garrisoning, movement costs, repair, and checkpoint administration.
   - Making **every physical structure live on a hex tile** unifies simulation and UI: a border is a contiguous sequence of fortified border tiles (`Fence`, `Wall`, `FortifiedLine`), and a **border crossing** (`BorderCrossing`) is a dedicated checkpoint hex tile embedded in that border line with an explicit `BorderCrossingRegime` (`Open`, `Customs`, `Restricted`, `Closed`).
   - Adjacent border and crossing tiles connect visually and logically across their tile centers along shared `HexDirection` neighbor links—never drawn or simulated as separate inter-tile edge entities.

2. **Unified Multi-Scale Hex Maps („Map ist Map“, `#10`):**
   - Rather than building separate map engines for planetary theaters, solar systems, and interstellar space, **Civitas** applies the same Pointy-Top hex architecture (`HexCoord`, `HexDirection`, `HexMapDimensions`, `MapScale`) across `Planet`, `StarSystem`, and `Galaxy` maps.
   - The Star System / Galaxy view is accessible from Turn 1 (initially showing only Earth, Moon, and Sun while the rest of space lies in **Fog**). Technologies unlock exploration units and sensors (scouts, ships, aircraft, satellites, telescopes, space probes, deep-space research ships, surveillance stations) that actively clear Fog, along with optional tech-unlocked automation (such as Auto-Explore and automated freighter routes).

3. **Streamlined Logistics & Open-Ended Play (`#11`):**
   - Resource logistics are centered on ~7 clear resources shared across planet and space maps, routed via planetary networks and Spaceport/Freighter logistics with **no complex production chains**.
   - Play is open-ended with no artificial victory conditions, supported by an anytime discipline comparison ledger (`F7`).

## Decision

1. **Everything Lives on Hex Tiles (Supersedes Hex-Edge Border Storage in ADR-0001):**
   - Model borders per hex tile using `BorderTileKind` (`None`, `Fence`, `Wall`, `FortifiedLine`, `BorderCrossing`), `BorderCrossingRegime` (`Open`, `Customs`, `Restricted`, `Closed`), `TileBorderState`, and `BorderGrid`.
   - Compute contiguous border connections dynamically from neighbor tile states across `HexMapDimensions` (honoring East-West cylindrical wrapping and North-South polar bounds).
   - Retain `HexEdgeMask` strictly as a pure 6-bit directional neighbor-link / autotiling mask (for road links, river links, and border-tile visual/logical neighbor connectivity)—never for edge-owned walls between tiles.

2. **Unified Multi-Scale Pointy-Top Hex Foundation (`MapScale`):**
   - Introduce `MapScale` (`Planet`, `StarSystem`, `Galaxy`) as a lightweight foundation value type in `Civitas.Core.World`, sharing the exact same Pointy-Top hex math, `32x32` chunk layout, direct map combat, and shared turn cadence across all scales.
   - Space maps support dedicated special tiles (**Checkpoints**, **Surveillance**, **Research**, **Asteroid Mining**, **Jump Gates**), and Space Age colonization uses a **Settler + Colony Ship** landing on a target planet's hex tile.

3. **Streamlined Resources, Optional Tech-Unlocked Automation, and Open-Ended Ledger:**
   - Standardize the design baseline on ~7 clear resources, planet-network + Spaceport/Freighter logistics without complex production chains, deliberate manual command augmented by optional tech-unlocked automation (Auto-Explore, automated freighter routes), persona-free state diplomacy, and an endless campaign loop with an anytime `F7` discipline comparison ledger.
   - Across the three progression trees *(detailed tree content will follow in subsequent slices)*, **Culture & Laws** have **mutually exclusive branching forks** (choosing one branch locks out the alternative branches at that fork so no civilization can unlock every Culture or Law path), while **Technology** stays broadly open **but** supports **cross-tree constraints/interactions** with Culture and Laws (for example, choosing an authoritarian Culture or specific Law can forbid/lock certain Technologies, or enable others).

## Consequences

- **Positive:**
  - Single, unambiguous tile ownership model for borders, garrisons, repairs, road intersections, and border crossings.
  - Zero edge-case bugs from conflicting dual-sided border edges or orphaned checkpoint metadata; neighbor connectivity is derived deterministically from tile state.
  - One Pointy-Top hex engine serves `Planet`, `StarSystem`, and `Galaxy` maps cleanly without duplicate spatial math or rendering code.
- **Trade-offs:**
  - A border line occupies full hex tiles rather than infinitesimally thin boundaries, which makes frontier placement a deliberate territorial commitment on the map.
  - Existing edge-wall prototype code and documentation from ADR-0001 must be updated to use tile-owned border structures and computed neighbor connection masks.
