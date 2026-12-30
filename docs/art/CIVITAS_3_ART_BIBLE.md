# Civitas 3 — Art Bible & Visual Quality Gate (`Civitas #107` / `#115`)

**Primary Approved Art Direction (2026-12-30):** **Weg C — *Tiny Glade / Bad North / Dorfromantik* Immaculate Matte-Velvet Miniature Worlds** (`TinyGladeStylizedProfile`, default in `GraphicStyleProfiles`)  
**Status:** Maintainer-Approved Binding Studio Standard (AGENTSflow 4 · Zero Procedural Placeholders)

---

## 1. Visual Identity & Positioning (Weg C — Official Civitas 3 Direction)
Following the 3-way visual benchmark (`Weg A` photorealistic PBR, `Weg B` AI-3D props, `Weg C` stylized miniature worlds), the maintainer officially approved **Weg C (*Tiny Glade / Bad North / Dorfromantik* Immaculate Matte-Velvet Miniature Worlds)** on **2026-12-30** as the primary Civitas 3 visual identity:
- **Lighting & Atmosphere (`TinyGladeStylizedProfile`):** Warm `-32°` ivory-gold late-spring morning key sun (`138°` azimuth, `1.62` energy), soft sky-blue/lavender ambient shadow bounce (zero muddy dark brown shadows), AgX tonemapping (`0.96` exposure), tactile soft SSAO + SSIL color bleed, subtle Tilt-Shift miniature Depth-of-Field, drifting opaque storybook clouds, floating golden pollen motes, and delicate warm bloom (`0.16` intensity).
- **Material & Color Cohesion:** Unified matte-velvet pastel-earthy palette across terrain, foliage, barks, wildflowers, wheat, vineyards, and boulders — high strategic silhouette legibility at both macro and tactical zoom.
- **Water & Coastlines:** Glassy pastel-turquoise Forward+ SSR water with concentric white wave rings, shallow-to-deep bathymetry, subtle caustics, and organic coastline blending (zero hex stair-stepping).
- **Versus *Civ 7* & *Humankind 2*:** Avoids muddy desaturated ground clutter in favor of cozy, luminous, immediately readable living miniature dioramas.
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
