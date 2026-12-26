# Third-Party Assets & License Attribution

All external texture assets bundled or embedded in **Civitas** are **CC0 1.0 Universal (Public Domain Dedication)** and require no runtime DRM or restrictive attribution, though full provenance and license links are documented below for transparency and reproducibility.

## Scope & Reproducibility

- **License Scope:** All **third-party PBR texture maps** listed in Sections 1–3 (terrestrial/exotic biome terrain WebPs, 3D landscape prop WebPs, and unit/structure GLB PNG maps) originate from **ambientCG** (<https://docs.ambientcg.com/license/>) and **Poly Haven** (<https://polyhaven.com/license>) under the **Creative Commons CC0 1.0 Universal Public Domain Dedication** (<https://creativecommons.org/publicdomain/zero/1.0/>). All **3D `.glb` geometry, UV layouts, procedural MultiMesh prop meshes, alpha-cutout foliage sprites (Section 5), and Python generator scripts** ([`tools/assets/fetch_cc0_pbr_textures.py`](../tools/assets/fetch_cc0_pbr_textures.py), [`tools/assets/generate_glb_models.py`](../tools/assets/generate_glb_models.py), [`tools/assets/glb_unit_figures.py`](../tools/assets/glb_unit_figures.py), [`tools/assets/generate_stoneage_antiquity_glbs.py`](../tools/assets/generate_stoneage_antiquity_glbs.py), [`tools/assets/stoneage_prop_builders.py`](../tools/assets/stoneage_prop_builders.py), [`tools/assets/stoneage_wildlife_builders.py`](../tools/assets/stoneage_wildlife_builders.py), [`tools/assets/generate_foliage_cards.py`](../tools/assets/generate_foliage_cards.py)) are original works created for the Civitas repository under the repository's MIT license.
- **Regeneration Order:** Always fetch/build the cached CC0 PNGs and WebPs first (`python tools/assets/fetch_cc0_pbr_textures.py`) before running `python tools/assets/generate_glb_models.py` and `python tools/assets/generate_stoneage_antiquity_glbs.py` so every `.glb` embeds its full PBR texture maps.

## 1. Planetary Biome PBR Terrain Texture Sets (`src/Civitas.Client/assets/textures/biomes/`)

Upgraded across ALL worlds (Earth, Mars, Moon & Exoplanets) to crisp `1024x1024` seamless WebP photogrammetry PBR sets (`_albedo.webp`, `_normal.webp`, `_props.webp`) by [`tools/assets/fetch_all_worlds_pbr_textures.py`](../tools/assets/fetch_all_worlds_pbr_textures.py) (100% Poly Haven CC0 1.0 Public Domain, downloaded `2026-12-26`).

| Biome Layer | Poly Haven Asset ID | Author(s) | Resolution | Source URL | License | Download Date | Local Files |
| :--- | :--- | :--- | :---: | :--- | :--- | :---: | :--- |
| `Grassland` (0) | `forest_ground_04` | Rob Tuytel, Rico Cilliers | `1024x1024` | <https://polyhaven.com/a/forest_ground_04> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/grassland_*.webp` |
| `Plains` (1) | `dirt_aerial_02` | Rob Tuytel | `1024x1024` | <https://polyhaven.com/a/dirt_aerial_02> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/plains_*.webp` |
| `Desert` (2) | `aerial_sand` | Rob Tuytel | `1024x1024` | <https://polyhaven.com/a/aerial_sand> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/desert_*.webp` |
| `JungleFloor` (3) | `brown_mud_leaves_01` | Rob Tuytel | `1024x1024` | <https://polyhaven.com/a/brown_mud_leaves_01> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/jungle_floor_*.webp` |
| `SnowIce` (4) | `snow_02` | Rob Tuytel | `1024x1024` | <https://polyhaven.com/a/snow_02> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/snow_ice_*.webp` |
| `Rocky` (5) | `rock_face_03` | Dario Barresi, Rico Cilliers | `1024x1024` | <https://polyhaven.com/a/rock_face_03> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/rocky_*.webp` |
| `MarsRegolith` (6) | `red_laterite_soil_stones` | Amal Kumar | `1024x1024` | <https://polyhaven.com/a/red_laterite_soil_stones> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/mars_regolith_*.webp` |
| `LunarRegolith` (7) | `gravel_floor_04` | Charlotte Baglioni | `1024x1024` | <https://polyhaven.com/a/gravel_floor_04> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/lunar_regolith_*.webp` |
| `LunarMare` (8) | `dark_rock` | Amal Kumar | `1024x1024` | <https://polyhaven.com/a/dark_rock> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/lunar_mare_*.webp` |
| `VolcanicLava` (9) | `dark_rock_02` | Amal Kumar | `1024x1024` | <https://polyhaven.com/a/dark_rock_02> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/volcanic_lava_*.webp` |
| `CrystalTerrain` (10) | `marble_cliff_02` | Amal Kumar | `1024x1024` | <https://polyhaven.com/a/marble_cliff_02> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/crystal_terrain_*.webp` |
| `BioAlienFloor` (11) | `coral_ground_02` | Rob Tuytel | `1024x1024` | <https://polyhaven.com/a/coral_ground_02> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | 2026-12-26 | `src/Civitas.Client/assets/textures/biomes/bio_alien_floor_*.webp` |

## 2. Unit & Structure GLB Embedded PBR Material Textures (`src/Civitas.Client/assets/models/*.glb`)

Generated by [`tools/assets/generate_glb_models.py`](../tools/assets/generate_glb_models.py) and [`tools/assets/glb_unit_figures.py`](../tools/assets/glb_unit_figures.py) with embedded `256x256` PNG PBR maps (`baseColorTexture`, `normalTexture`, `metallicRoughnessTexture`, `occlusionTexture`) derived from the following CC0 1.0 materials:

| Material Key | Asset Name / ID | Provider | Source URL | License | Used In |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `wood` | `Wood099` | AmbientCG | <https://ambientcg.com/view?id=Wood099> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `settler_wagon.glb`, `warrior.glb`, `secret_agent.glb`, `road_builder.glb`, `pioneer_camp.glb`, `ancient_city.glb` |
| `fabric` | `Fabric086` | AmbientCG | <https://ambientcg.com/view?id=Fabric086> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `settler_wagon.glb`, `warrior.glb`, `secret_agent.glb`, `secret_police.glb`, `road_builder.glb`, `pioneer_camp.glb`, `ancient_city.glb`, `mountain_peak.glb` |
| `metal` | `Metal049A` | AmbientCG | <https://ambientcg.com/view?id=Metal049A> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `settler_wagon.glb`, `warrior.glb`, `secret_agent.glb`, `secret_police.glb`, `border_guard.glb`, `road_builder.glb`, `pioneer_camp.glb`, `ancient_city.glb`, `border_crossing.glb`, `spaceport.glb`, `space_probe.glb`, `colony_ship.glb` |
| `brass` | `Metal055A` | AmbientCG | <https://ambientcg.com/view?id=Metal055A> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `settler_wagon.glb`, `warrior.glb`, `secret_agent.glb`, `secret_police.glb`, `border_guard.glb`, `road_builder.glb`, `pioneer_camp.glb`, `space_probe.glb` |
| `stone` | `Rock058` | AmbientCG | <https://ambientcg.com/view?id=Rock058> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `warrior.glb`, `secret_agent.glb`, `secret_police.glb`, `border_guard.glb`, `road_builder.glb`, `pioneer_camp.glb`, `ancient_city.glb`, `border_crossing.glb`, `pine_cluster.glb`, `mountain_peak.glb`, `spaceport.glb` |
| `roof` | `RoofingTiles013A` | AmbientCG | <https://ambientcg.com/view?id=RoofingTiles013A> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `ancient_city.glb` |
| `bark` | `Bark012` | AmbientCG | <https://ambientcg.com/view?id=Bark012> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `pine_cluster.glb` |
| `moss` | `Moss002` | AmbientCG | <https://ambientcg.com/view?id=Moss002> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `pine_cluster.glb`, `ancient_city.glb` |

## 3. 3D Landscape Prop PBR Texture Sets (`src/Civitas.Client/assets/textures/props/`)

Generated and optimized (`512x512` seamless WebP: `_albedo.webp`, `_normal.webp`, `_props.webp`) by [`tools/assets/fetch_cc0_pbr_textures.py`](../tools/assets/fetch_cc0_pbr_textures.py) for `PropPbrTextureFactory` and `PropPbrShaderFactory`, and cached as `128x128` PNGs in `%TEMP%/civitas_cc0_cache/unit_pbr/props_128/` for embedding inside the Stone Age & Antiquity GLB packs:

| Prop Layer | Asset Name / ID | Provider | Source URL | License | Local Files |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GraniteRock` (0) | `Rock051` | AmbientCG | <https://ambientcg.com/view?id=Rock051> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `src/Civitas.Client/assets/textures/props/granite_rock_*.webp` |
| `RedSandstone` (1) | `rock_boulder_cracked` | Poly Haven | <https://polyhaven.com/a/rock_boulder_cracked> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | `src/Civitas.Client/assets/textures/props/red_sandstone_*.webp` |
| `TreeBark` (2) | `Bark012` | AmbientCG | <https://ambientcg.com/view?id=Bark012> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `src/Civitas.Client/assets/textures/props/tree_bark_*.webp` |
| `LushFoliage` (3) | `Moss002` | AmbientCG | <https://ambientcg.com/view?id=Moss002> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `src/Civitas.Client/assets/textures/props/lush_foliage_*.webp` |
| `ThatchStraw` (4) | `ThatchedRoof001A` | AmbientCG | <https://ambientcg.com/view?id=ThatchedRoof001A> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `src/Civitas.Client/assets/textures/props/thatch_straw_*.webp` |
| `WeatheredWood` (5) | `Wood099` | AmbientCG | <https://ambientcg.com/view?id=Wood099> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `src/Civitas.Client/assets/textures/props/weathered_wood_*.webp` |
| `AntiqueLimestone` (6) | `medieval_blocks_02` | Poly Haven | <https://polyhaven.com/a/medieval_blocks_02> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | `src/Civitas.Client/assets/textures/props/antique_limestone_*.webp` |
| `MossyBoulder` (7) | `mossy_rock` | Poly Haven | <https://polyhaven.com/a/mossy_rock> | [CC0 1.0 Public Domain](https://polyhaven.com/license) | `src/Civitas.Client/assets/textures/props/mossy_boulder_*.webp` |
| `FertileSoil` (8) | `Ground054` | AmbientCG | <https://ambientcg.com/view?id=Ground054> | [CC0 1.0 Public Domain](https://docs.ambientcg.com/license/) | `src/Civitas.Client/assets/textures/props/fertile_soil_*.webp` |

## 4. Stone Age & Antiquity Multi-Variant Prop & Wildlife GLB Packs (`src/Civitas.Client/assets/models/props/*.glb`)

Generated by [`tools/assets/generate_stoneage_antiquity_glbs.py`](../tools/assets/generate_stoneage_antiquity_glbs.py), [`tools/assets/stoneage_prop_builders.py`](../tools/assets/stoneage_prop_builders.py), and [`tools/assets/stoneage_wildlife_builders.py`](../tools/assets/stoneage_wildlife_builders.py) (74 sculpted UV-mapped multi-variant 3D prop & organic wildlife meshes across 5 GLB packs; terrain props embed CC0 1.0 PBR materials from Section 3):

| GLB Pack | Variants | Used For |
| :--- | :--- | :--- |
| `stoneage_trees.glb` | `oak_broad_v1`, `oak_broad_v2`, `pine_tall_v1`, `pine_tall_v2`, `cypress_slender_v1`, `birch_olive_v1`, `savanna_acacia_v1`, `jungle_umbrella_v1`, `jungle_kapok_v1`, `jungle_palm_v1`, `bush_cluster_v1`, `bush_cluster_v2`, `fern_clump_v1`, `grass_tuft_v1`, `wildflower_patch_v1`, `fallen_log_v1` | Forest, woodland, tropical jungle, grassland, savanna, and undergrowth MultiMesh scatter |
| `stoneage_desert.glb` | `mesa_butte_v1`, `mesa_twin_spire_v2`, `mesa_hogback_v3`, `mesa_arch_v4`, `desert_pillar_v1`, `desert_ruins_v2`, `desert_cactus_v1`, `desert_cactus_v2`, `desert_scrub_v1`, `oasis_reeds_v1`, `oasis_palm_v1` | Desert & steppe eroded mesas, ancient pillars, cacti, scrub, oasis date palms, and reeds |
| `stoneage_highlands.glb` | `crag_massif_v1`, `crag_twin_peak_v2`, `crag_spire_v3`, `crag_ridge_v4`, `boulder_outcrop_v1`, `boulder_outcrop_v2`, `boulder_outcrop_v3`, `stone_circle_v1`, `dolmen_portal_v2`, `alpine_pine_v1`, `tundra_pine_v1`, `scree_pebbles_v1` | Hills & mountain crags, mossy boulders, megaliths/dolmens, alpine/tundra pines, and scree |
| `stoneage_antiquity_sites.glb` | `campfire_hearth_v1`, `primitive_hut_v1`, `primitive_tent_v2`, `antique_temple_ruins_v1`, `antique_columns_v2`, `quarry_blocks_v1`, `timber_camp_v1`, `wheat_sheaves_v1`, `ore_outcrop_v1`, `ore_outcrop_v2`, `ore_outcrop_v3`, `crystal_outcrop_v1`, `crystal_outcrop_v2` | Stone Age & Antiquity settlements, ruins, camps, quarries, sheaves, and organic ore/crystal outcrops |
| `stoneage_wildlife.glb` | `wildlife_desert_spider`, `wildlife_scorpion`, `wildlife_lion`, `wildlife_sabertooth_tiger`, `wildlife_gazelle`, `wildlife_deer`, `wildlife_reindeer`, `wildlife_mammoth`, `wildlife_elephant`, `wildlife_camel`, `wildlife_polar_bear`, `wildlife_penguin`, `wildlife_jungle_monkey`, `wildlife_jungle_snake`, `wildlife_soaring_bird`, `landmark_cow`, `landmark_sheep`, `landmark_horse`, `landmark_deer`, `landmark_fish`, `landmark_shark`, `landmark_whale` | Multi-polygon sculpted organic wildlife, grazing herds, and marine life (replacing cube primitives) |

## 5. Crossed Alpha-Cutout Foliage & Wildflower Cards (`src/Civitas.Client/assets/textures/foliage/`)

Generated (`256x256` RGBA PNG sprites) by [`tools/assets/generate_foliage_cards.py`](../tools/assets/generate_foliage_cards.py) for `FoliageCardFactory` (`grass_tuft_card.png`, `wildflower_card.png`, `fern_frond_card.png`, `desert_scrub_card.png`) — repository-original MIT assets.

## 6. CC0 1.0 Real 3D Photogrammetry & Game-Ready Botanical GLB Samples (Style 4)

Self-contained glTF 2.0 (`.glb`) 3D props with embedded `512x512` PBR maps sourced directly under the **CC0 1.0 Universal (Public Domain Dedication)** license for GPU `MultiMeshInstance3D` instancing in Style 4 ("Rau-Prähistorisch Nordisch"):

| Local File | Source Asset ID | Author(s) | License | Source URL | Download Date | Triangle Count | File Size | Processing Notes |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `src/Civitas.Client/assets/models/props/cc0_style4_nordic_pine.glb` | `Pine_5` (*Ultimate Stylized Nature Pack* / Poly Pizza `igSu0cPoBz`) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/igSu0cPoBz> ([Pack](https://quaternius.com/packs/ultimatestylizednature.html)) | 2026-12-26 | 1,646 tris (488 bark + 1,158 boughs) | 139.8 KB | Untouched original game-ready geometry normalized to Civitas world scale (`h=0.94`, rooted at `y=-0.032`); FBX metallic artifact cleared (`metallicFactor=0.0`), needle boughs set to `alphaMode=MASK` (`alphaCutoff=0.45`, `doubleSided=true`); embedded `512x512` normal-mapped dark bark (JPEG) and Nordic boreal spruce needles (RGBA PNG). |
| `src/Civitas.Client/assets/models/props/cc0_style4_mossy_boulder.glb` | `rock_moss_set_01` (`rock_moss_set_01_rock03`) | Kless Gyzen (Poly Haven) | [CC0 1.0 Universal](https://polyhaven.com/license) | <https://polyhaven.com/a/rock_moss_set_01> | 2026-12-26 | 5,000 tris (2,741 verts) | 229.0 KB | Untouched original Poly Haven photogrammetry mesh normalized to Civitas world scale; 1K textures packed at `512x512` JPEG Q85. |

## 7. Super-Grafik Vertical-Slice Showcase Assets (`--showcase-supergrafik`, 100 % CC0 1.0)

Fetched and packed reproducibly by [`tools/assets/fetch_supergrafik_showcase_assets.py`](../tools/assets/fetch_supergrafik_showcase_assets.py) under **CC0 1.0 Universal (Public Domain Dedication)**.

### 7.1 Poly Haven 2K/1K Photogrammetry PBR Texture Sets (`src/Civitas.Client/assets/textures/showcase/`)

| Local Prefix | Poly Haven Asset ID | Resolution | Source URL | License | Usage |
| :--- | :--- | :---: | :--- | :--- | :--- |
| `nordic_moss_*` (`albedo`, `normal`, `arm`) | `forest_ground_04` | 2K | <https://polyhaven.com/a/forest_ground_04> | [CC0 1.0 Universal](https://polyhaven.com/license) | Damp Nordic mossy forest floor terrain layer & monolith moss cap |
| `nordic_mud_*` (`albedo`, `normal`, `arm`) | `brown_mud_leaves_01` | 2K | <https://polyhaven.com/a/brown_mud_leaves_01> | [CC0 1.0 Universal](https://polyhaven.com/license) | Worn camp clearing damp mud & footpaths |
| `nordic_cliff_*` (`albedo`, `normal`, `arm`) | `rock_face_03` | 2K | <https://polyhaven.com/a/rock_face_03> | [CC0 1.0 Universal](https://polyhaven.com/license) | Triplanar granite cliff faces & megalithic stone circle monoliths |
| `nordic_hide_*` (`albedo`, `normal`, `arm`) | `brown_leather` | 1K | <https://polyhaven.com/a/brown_leather> | [CC0 1.0 Universal](https://polyhaven.com/license) | A-frame hide hut canopy, hide drying rack, and donkey/stag PBR micro-normal re-shading |
| `nordic_wool_*` (`albedo`, `normal`, `arm`) | `rough_linen` | 1K | <https://polyhaven.com/a/rough_linen> | [CC0 1.0 Universal](https://polyhaven.com/license) | Settler-Family & sheep wool matte PBR micro-normal & roughness re-shading |

### 7.2 Photogrammetry & Game-Ready 3D Hero Models (`src/Civitas.Client/assets/models/showcase/`)

| Local File | Source Asset / Pack | Author(s) | License | Source URL | Download Date |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `ph_tree_stump_01.glb` | `tree_stump_01` (1K glTF packed to `.glb`) | Poly Haven | [CC0 1.0 Universal](https://polyhaven.com/license) | <https://polyhaven.com/a/tree_stump_01> | 2026-12-26 |
| `ph_fern_02.glb` | `fern_02` (1K glTF packed to `.glb`) | Poly Haven | [CC0 1.0 Universal](https://polyhaven.com/license) | <https://polyhaven.com/a/fern_02> | 2026-12-26 |
| `settler_man.glb` | `Man` (*Animated Men*, 1,216 tris, rigged) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/HMnuH5geEG> | 2026-12-26 |
| `settler_hunter.glb` | `Hooded Adventurer` (*RPG Characters*, 3,412 tris, rigged) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/y9KWOVG21R> | 2026-12-26 |
| `settler_woman.glb` | `Woman in Dress` (*Animated Women*, 1,786 tris, rigged) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/zMyPlQXBzq> | 2026-12-26 |
| `animal_donkey.glb` | `Donkey` (*Ultimate Animated Animals*, 1,868 tris, rigged) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/qmX6nhnvp7> | 2026-12-26 |
| `animal_sheep.glb` | `Sheep` (*Ultimate Animated Animals*, 2,528 tris, rigged) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/rgJXF570ZK> | 2026-12-26 |
| `animal_husky.glb` | `Husky` (*Ultimate Animated Animals*, 1,822 tris, rigged) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/wcWiuEqwzq> | 2026-12-26 |
| `wildlife_stag.glb` | `Stag` (*Ultimate Animated Animals*, 1,933 tris, rigged) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/tQdzbZ1Cmw> | 2026-12-26 |
| `prop_tent.glb` | `Tent` (*Survival Pack*, 784 tris) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/5Q7qIrfDxA> | 2026-12-26 |
| `prop_bonfire.glb` | `Bonfire A` (*Survival Pack*, 602 tris) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/Azj9hJwwwG> | 2026-12-26 |
| `prop_logs_pile.glb` | `Logs Pile` (*Survival / Nature*, 940 tris) | Tomás Laulhé (Quaternius) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) | <https://poly.pizza/m/fei4I7FfrJ> | 2026-12-26 |

### 7.3 AI Image-to-3D Hero Models (`microsoft/TRELLIS-image-large`, MIT License)

Generated on `2026-12-26` from project-owned Style 4 ("Rau-Prähistorisch Nordisch") concept art via `microsoft/TRELLIS-image-large` ([MIT License](https://huggingface.co/microsoft/TRELLIS-image-large)) with UV-mapped `1024x1024` baked PBR textures (`simplify=0.95` for Hut/Father, `simplify=0.96` for Wave 1 batch):

| Local File | Generator Model | Source Concept | License | Generated Date | Triangle Count | File Size | Usage |
| :--- | :--- | :--- | :--- | :--- | :---: | :---: | :--- |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_hut.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_hut_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 34,001 tris (27,543 verts) | 2,295.3 KB | Hero Ur-Siedlung Nordic A-Frame Hut (native baked PBR textures + rising chimney smoke) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_father.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_father_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 15,491 tris (11,834 verts) | 1,725.4 KB | Hero Settler Father beside the hearth campfire (native baked PBR textures) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_mother.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_mother_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 9,683 tris (7,523 verts) | 1,507.9 KB | Hero Settler Mother in Showcase & Planet Settler-Family diorama (native baked PBR textures) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_child.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_child_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 8,623 tris (7,041 verts) | 1,524.4 KB | Hero Settler Child in Showcase & Planet Settler-Family diorama (native baked PBR textures) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_donkey.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_donkey_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 9,984 tris (7,822 verts) | 1,561.9 KB | Hero Pack Donkey in Showcase & Planet Settler-Family diorama (native baked PBR textures) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_sheep.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_sheep_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 13,322 tris (9,627 verts) | 1,658.6 KB | Hero Nordic Sheep in Showcase & Planet Settler-Family diorama (native baked PBR textures) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_megalith.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_megalith_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 11,814 tris (8,409 verts) | 1,581.4 KB | Hero Megalithic Stone Circle & Trilithon in Showcase & Planet Ur-Siedlung (native baked PBR textures) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_stag.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_stag_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 7,128 tris (5,552 verts) | 1,482.8 KB | Hero Nordic Stag in Showcase treeline, Planet Earth forests/clearings, and Deer resource herds (native baked PBR textures + LODs) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_wolf.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_wolf_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 5,582 tris (3,886 verts) | 1,455.3 KB | Nordic Timber Wolf scattered in Planet Earth forests, clearings, hills, and tundra (native baked PBR textures + LODs) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_bear.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_bear_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 10,534 tris (7,237 verts) | 1,531.3 KB | Nordic Brown Bear scattered in Planet Earth forests, hills, and tundra (native baked PBR textures + LODs) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_cattle.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_cattle_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 7,181 tris (5,521 verts) | 1,483.3 KB | Free-roaming prehistoric Cattle herds on Planet Cattle resources with no wooden pasture fence (native baked PBR textures + LODs) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_iron_ore.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_iron_ore_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 25,624 tris (16,507 verts) | 1,810.8 KB | Unmistakable Iron Ore seam boulder outcrops on Planet Iron resources (native baked PBR textures + lean LODs) |
| `src/Civitas.Client/assets/models/showcase/trellis_nordic_wheat.glb` | `microsoft/TRELLIS-image-large` | Project-owned concept art (`hero_concept_nordic_wheat_i23d`) | [MIT](https://huggingface.co/microsoft/TRELLIS-image-large) | 2026-12-26 | 34,380 tris (34,743 verts) | 2,824.5 KB | Golden prehistoric Wheat clusters on Planet Wheat resources (native baked PBR textures + lean LODs) |
