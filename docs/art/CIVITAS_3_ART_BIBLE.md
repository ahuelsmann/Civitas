# Civitas 3 — Art Bible & Visual Quality Gate (`Civitas #107`)

**Identity:** *Sunlit Cartographic Diorama*  
**Status:** Binding Studio Standard (AGENTSflow 4 · Zero Procedural Placeholders)

---

## 1. Visual Identity & Positioning
Civitas 3 owns a **warmer, cleaner, silhouette-first aesthetic**:
- **Versus *Civ 7*:** Avoids muddy, desaturated grey-brown ground clutter in favor of crisp strategic legibility, warm golden raking sunlight against cool indigo shadows, and deep bathymetric oceans.
- **Versus *Humankind 2*:** Shares respect for sweeping geological silhouettes, multi-level elevation terraces, and miniature diorama scale, while keeping a warmer, painterly-clean cartographic palette.
- **Pure Untouched Nature First:** Planetary terrain slices are validated as pure natural worlds (`human_structures = 0`) before settlements or units are layered on top.

## 2. Three-Tier Zoom North Stars
1. **Planetary Surface (Active Focus):** *Sunlit Cartographic Diorama* — broad fluted alpine massifs, sculpted PBR cliff escarpments, dense miniature woodland carpets, organic coastlines, and deep turquoise-to-navy bathymetry.
2. **Sector / Star-Cluster View (`Civitas #114`):** Volumetric crimson & cobalt space nebulae, multi-spectral stars, visible 3D orbiting planets & ringed gas giants, and glowing directional fleet trails.
3. **Galaxy View (`Civitas #114`):** Luminous golden-white galactic spiral core, deep indigo dust arms, crisp star-lanes, faction territory rings, planet-count pips, and glowing wormholes.

## 3. Hard Quality Gate — Zero Procedural Placeholders
- **Strictly Forbidden:** Flat- or smooth-shaded procedural spheres, cones, boxes, or cylinders used as mountains, cliffs, icebergs, trees, palms, boulders, or resource nodes; untextured or vertex-color-only landmarks; multi-biome scaling before a single biome slice passes the Maintainer Visual Gate.
- **Mandatory Standard:** Curated `0-€` CC0 1.0 PBR & photogrammetry `.glb` assets (e.g., PolyHaven CC0 1.0 scans with Albedo + Normal + Roughness/ARM maps) or verified alpha-tested PBR botanical leaf-card foliage with provenance manifests.
- **Process Discipline (AGENTSflow 4):** One focused GitHub Issue per biome/feature slice, isolated Git worktree, Vision Cold-Eye Gate on wide + tactical Godot 4.7 Forward+ renders, and independent Cross-Family Review before integration.

## 4. Mandatory Pass/Fail Visual-Gate Checklist (`Civitas #108`+)
1. **Zero Procedural Placeholders:** 100% verified CC0 1.0 PBR/photogrammetry meshes and calibrated PBR terrain materials.
2. **Broad Fluted Alpine Massifs:** Wide, multi-hex pyramidal ranges with eroded ridges, grounded rocky skirts, and slope/crevice-driven snow (zero narrow vertical spikes).
3. **Seamless Organic Coastlines:** Zero hex stair-stepping on biome/shore borders; domain-warped wet-to-dry sand transitions and deep turquoise-to-navy bathymetry.
4. **Dense Miniature Forest Carpets:** Overlapping multi-tier canopies (`0.30–0.44×` diorama scale) with varied scale/tint and grounded SSAO canopy shadows, preserving `>= 60%` open strategic land.
5. **Cinematic Forward+ Lighting & Performance:** Warm directional key light, cool shadow fill, depth-only horizon haze (zero milky veil over the map), `SSAO + SSIL + SSR`, `>= 35 FPS` on AMD Radeon 860M at `1920×1080`, and `0` ObjectDB/RID exit leaks.
