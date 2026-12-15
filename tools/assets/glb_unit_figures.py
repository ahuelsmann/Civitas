#!/usr/bin/env python3
"""
High-Detail UV-Mapped CC0 PBR Unit Figure Builders for Civitas (#72).

Builds warrior.glb, secret_agent.glb, secret_police.glb, border_guard.glb, and road_builder.glb
with embedded CC0 PBR textures (wood, fabric, metal, brass, stone), crisp silhouettes, and
faction-tintable cyan_glow / cyan_rim base rings.
"""

from __future__ import annotations

import math
from generate_glb_models import (
    GlbMeshBuilder,
    PbrMaterialSpec,
    register_common_faction_materials,
)


def build_warrior() -> GlbMeshBuilder:
    b = GlbMeshBuilder("warrior")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("stone_plinth", "#948E82", metallic=0.0, roughness=0.86, texture_key="stone", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("forged_steel", "#A6B0BD", metallic=0.82, roughness=0.36, texture_key="metal", uv_scale=3.6))
    b.register_material(PbrMaterialSpec("steel_dark", "#5B6470", metallic=0.78, roughness=0.44, texture_key="metal", uv_scale=3.6))
    b.register_material(PbrMaterialSpec("brushed_brass", "#D6A856", metallic=0.86, roughness=0.30, texture_key="brass", uv_scale=3.8))
    b.register_material(PbrMaterialSpec("cloak_crimson", "#9C3F38", metallic=0.0, roughness=0.82, texture_key="fabric", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("shield_teal", "#3D8291", metallic=0.10, roughness=0.62, texture_key="fabric", uv_scale=4.0))

    # Faction base ring + stepped octagonal stone plinth with brass collar
    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.0, 0.0, 0.0), 0.27, 0.36, 0.008, 0.026, segments=26, rim_width=0.015)
    b.add_prism("stone_plinth", (0.0, 0.012, 0.0), (0.0, 0.055, 0.0), 0.24, 0.21, sides=8, rot_offset=math.pi / 8.0)
    b.add_prism("brushed_brass", (0.0, 0.055, 0.0), (0.0, 0.070, 0.0), 0.20, 0.19, sides=8, rot_offset=math.pi / 8.0)

    # Armored greaves & tasset skirt
    for sx in (-0.055, 0.055):
        b.add_prism("steel_dark", (sx, 0.070, 0.0), (sx, 0.195, 0.0), 0.044, 0.052, sides=6)
        b.add_chamfered_box("forged_steel", (sx, 0.135, 0.036), (0.045, 0.068, 0.032), bevel=0.006)
    b.add_prism("forged_steel", (0.0, 0.185, 0.0), (0.0, 0.335, 0.0), 0.125, 0.108, sides=8)
    b.add_chamfered_box("brushed_brass", (0.0, 0.205, 0.0), (0.23, 0.036, 0.16), bevel=0.006)

    # Layered shoulder pauldrons + crimson flowing back cloak
    for side in (-1.0, 1.0):
        b.add_ellipsoid("forged_steel", (side * 0.135, 0.315, 0.0), (0.072, 0.056, 0.082), lat_seg=4, lon_seg=7, hemisphere=True)
        b.add_chamfered_box("brushed_brass", (side * 0.138, 0.295, 0.0), (0.082, 0.022, 0.115), bevel=0.004)
    b.add_chamfered_box("cloak_crimson", (0.0, 0.215, -0.105), (0.20, 0.24, 0.042), bevel=0.008, rot_euler=(0.14, 0.0, 0.0))

    # Crested sentinel helm + cheek guards + sculpted plume
    b.add_prism("forged_steel", (0.0, 0.335, 0.0), (0.0, 0.445, 0.0), 0.095, 0.082, sides=8)
    b.add_prism("forged_steel", (0.0, 0.445, 0.0), (0.0, 0.515, 0.0), 0.088, 0.015, sides=8)
    b.add_chamfered_box("brushed_brass", (0.0, 0.395, 0.072), (0.115, 0.026, 0.038), bevel=0.005)
    b.add_chamfered_box("brushed_brass", (0.0, 0.505, -0.015), (0.034, 0.068, 0.185), bevel=0.007)
    b.add_chamfered_box("cloak_crimson", (0.0, 0.545, -0.025), (0.030, 0.052, 0.205), bevel=0.008)

    # Multi-layered kite shield on left flank (-X) with forged rim & brass boss
    b.add_chamfered_box("forged_steel", (-0.172, 0.245, 0.055), (0.034, 0.245, 0.185), bevel=0.007, rot_euler=(0.0, 0.22, 0.0))
    b.add_chamfered_box("shield_teal", (-0.188, 0.245, 0.058), (0.018, 0.205, 0.145), bevel=0.004, rot_euler=(0.0, 0.22, 0.0))
    b.add_ellipsoid("brushed_brass", (-0.198, 0.245, 0.060), (0.022, 0.042, 0.042), lat_seg=4, lon_seg=6, hemisphere=False)

    # Timber spear shaft, brass ferrule, forged leaf-blade & faction pennant (+X)
    b.add_prism("wood_warm", (0.175, 0.065, -0.015), (0.175, 0.56, -0.015), 0.018, 0.014, sides=7)
    b.add_prism("brushed_brass", (0.175, 0.535, -0.015), (0.175, 0.575, -0.015), 0.022, 0.020, sides=7)
    b.add_prism("forged_steel", (0.175, 0.575, -0.015), (0.175, 0.70, -0.015), 0.036, 0.002, sides=4)
    b.add_box("cyan_glow", (0.175, 0.495, -0.080), (0.014, 0.075, 0.11))

    return b


def build_secret_agent() -> GlbMeshBuilder:
    b = GlbMeshBuilder("secret_agent")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("obsidian_plinth", "#383B4A", metallic=0.10, roughness=0.78, texture_key="stone", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("coat_slate", "#464561", metallic=0.0, roughness=0.80, texture_key="fabric", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("coat_dark", "#262536", metallic=0.0, roughness=0.86, texture_key="fabric", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("gunmetal", "#586270", metallic=0.80, roughness=0.38, texture_key="metal", uv_scale=3.8))
    b.register_material(PbrMaterialSpec("brass_clasp", "#C79C4E", metallic=0.84, roughness=0.32, texture_key="brass", uv_scale=4.0))
    b.register_material(PbrMaterialSpec("visor_violet", "#9B6BFF", metallic=0.10, roughness=0.18, emissive_hex="#8C5CFF", emissive_strength=2.10))

    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.0, 0.0, 0.0), 0.25, 0.34, 0.008, 0.024, segments=26, rim_width=0.014)
    b.add_prism("obsidian_plinth", (0.0, 0.012, 0.0), (0.0, 0.048, 0.0), 0.22, 0.18, sides=8, rot_offset=math.pi / 8.0)

    # Flared tailored trenchcoat & upturned storm collar
    b.add_prism("coat_dark", (0.0, 0.048, 0.0), (0.0, 0.24, 0.0), 0.185, 0.120, sides=9)
    b.add_prism("coat_slate", (0.0, 0.21, 0.0), (0.0, 0.365, 0.0), 0.150, 0.098, sides=9)
    b.add_chamfered_box("coat_slate", (0.0, 0.36, -0.025), (0.175, 0.075, 0.115), bevel=0.008)
    b.add_chamfered_box("brass_clasp", (0.0, 0.205, 0.0), (0.22, 0.026, 0.18), bevel=0.005)

    # Head + wide-brimmed fedora + glowing recon visor
    b.add_prism("coat_dark", (0.0, 0.38, 0.0), (0.0, 0.455, 0.0), 0.076, 0.068, sides=8)
    b.add_prism("coat_slate", (0.0, 0.435, 0.0), (0.0, 0.452, 0.0), 0.150, 0.140, sides=12)
    b.add_prism("coat_dark", (0.0, 0.452, 0.0), (0.0, 0.525, 0.0), 0.088, 0.072, sides=10)
    b.add_box("visor_violet", (0.0, 0.402, 0.064), (0.112, 0.030, 0.042))

    # Leather cipher satchel (-X) & suppressed recon carbine (+X)
    b.add_chamfered_box("wood_warm", (-0.13, 0.185, 0.038), (0.062, 0.092, 0.082), bevel=0.007)
    b.add_box("brass_clasp", (-0.158, 0.195, 0.038), (0.018, 0.028, 0.036))
    b.add_chamfered_box("gunmetal", (0.125, 0.25, 0.055), (0.038, 0.052, 0.19), bevel=0.005, rot_euler=(-0.18, 0.0, 0.0))
    b.add_prism("gunmetal", (0.125, 0.27, 0.14), (0.125, 0.30, 0.27), 0.014, 0.012, sides=6)
    b.add_box("cyan_glow", (0.0, 0.555, 0.0), (0.034, 0.034, 0.034))

    return b


def build_secret_police() -> GlbMeshBuilder:
    b = GlbMeshBuilder("secret_police")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("stone_plinth", "#5E6570", metallic=0.0, roughness=0.84, texture_key="stone", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("coat_navy", "#39485C", metallic=0.0, roughness=0.78, texture_key="fabric", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("coat_shadow", "#222B38", metallic=0.0, roughness=0.86, texture_key="fabric", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("brushed_brass", "#D6A856", metallic=0.86, roughness=0.30, texture_key="brass", uv_scale=3.8))
    b.register_material(PbrMaterialSpec("steel_badge", "#A0ABB8", metallic=0.82, roughness=0.34, texture_key="metal", uv_scale=3.8))

    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.0, 0.0, 0.0), 0.26, 0.35, 0.008, 0.025, segments=26, rim_width=0.014)
    b.add_prism("stone_plinth", (0.0, 0.012, 0.0), (0.0, 0.052, 0.0), 0.23, 0.19, sides=6)

    # Officer greatcoat, belt, and twin shoulder epaulets
    b.add_prism("coat_navy", (0.0, 0.052, 0.0), (0.0, 0.345, 0.0), 0.180, 0.132, sides=8)
    b.add_chamfered_box("brushed_brass", (0.0, 0.195, 0.0), (0.25, 0.032, 0.19), bevel=0.005)
    for side in (-1.0, 1.0):
        b.add_chamfered_box("brushed_brass", (side * 0.13, 0.335, 0.0), (0.085, 0.028, 0.115), bevel=0.005)

    # Chest authority emblem + peaked officer cap + scanner beacon
    b.add_chamfered_box("steel_badge", (0.045, 0.275, 0.125), (0.062, 0.062, 0.024), bevel=0.004)
    b.add_prism("coat_shadow", (0.0, 0.345, 0.0), (0.0, 0.395, 0.0), 0.088, 0.084, sides=8)
    b.add_prism("coat_navy", (0.0, 0.395, 0.0), (0.0, 0.465, 0.0), 0.098, 0.138, sides=8)
    b.add_chamfered_box("brushed_brass", (0.0, 0.405, 0.082), (0.145, 0.018, 0.080), bevel=0.004)
    b.add_box("cyan_glow", (0.0, 0.485, 0.025), (0.072, 0.044, 0.072))

    # Tactical baton / carbine (+X)
    b.add_prism("steel_badge", (0.16, 0.14, 0.05), (0.16, 0.40, 0.05), 0.020, 0.016, sides=6)
    b.add_box("brushed_brass", (0.16, 0.20, 0.05), (0.032, 0.040, 0.032))

    return b


def build_border_guard() -> GlbMeshBuilder:
    b = GlbMeshBuilder("border_guard")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("stone_bastion", "#9B988F", metallic=0.0, roughness=0.86, texture_key="stone", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("armor_plate", "#7E8894", metallic=0.72, roughness=0.38, texture_key="metal", uv_scale=3.4))
    b.register_material(PbrMaterialSpec("armor_dark", "#48505A", metallic=0.76, roughness=0.46, texture_key="metal", uv_scale=3.4))
    b.register_material(PbrMaterialSpec("brushed_brass", "#CFA04C", metallic=0.86, roughness=0.30, texture_key="brass", uv_scale=3.6))

    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.0, 0.0, 0.0), 0.27, 0.36, 0.008, 0.026, segments=26, rim_width=0.015)
    b.add_prism("stone_bastion", (0.0, 0.012, 0.0), (0.0, 0.068, 0.0), 0.25, 0.22, sides=6)
    b.add_chamfered_box("stone_bastion", (0.0, 0.090, 0.0), (0.30, 0.048, 0.30), bevel=0.008)

    # Heavy garrison cuirass, shoulder bastion plates & visored helm
    b.add_prism("armor_plate", (0.0, 0.112, 0.0), (0.0, 0.355, 0.0), 0.155, 0.128, sides=6)
    b.add_chamfered_box("brushed_brass", (0.0, 0.355, 0.0), (0.27, 0.056, 0.19), bevel=0.008)
    b.add_prism("armor_dark", (0.0, 0.38, 0.0), (0.0, 0.495, 0.0), 0.105, 0.092, sides=6)
    b.add_chamfered_box("armor_plate", (0.0, 0.435, 0.062), (0.12, 0.045, 0.065), bevel=0.005)
    b.add_box("cyan_glow", (0.0, 0.525, 0.0), (0.088, 0.058, 0.088))

    # Heavy tower pavise shield planted forward-left
    b.add_chamfered_box("armor_plate", (-0.175, 0.245, 0.065), (0.054, 0.31, 0.20), bevel=0.008)
    b.add_chamfered_box("brushed_brass", (-0.204, 0.245, 0.065), (0.018, 0.24, 0.044), bevel=0.004)
    b.add_chamfered_box("brushed_brass", (-0.204, 0.245, 0.065), (0.018, 0.044, 0.16), bevel=0.004)

    # Tall frontier halberd (+X)
    b.add_prism("armor_dark", (0.175, 0.085, -0.02), (0.175, 0.58, -0.02), 0.019, 0.016, sides=6)
    b.add_chamfered_box("armor_plate", (0.175, 0.515, 0.032), (0.026, 0.125, 0.095), bevel=0.004)
    b.add_prism("armor_plate", (0.175, 0.58, -0.02), (0.175, 0.67, -0.02), 0.028, 0.002, sides=4)

    return b


def build_road_builder() -> GlbMeshBuilder:
    b = GlbMeshBuilder("road_builder")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("cobble_plinth", "#948C7E", metallic=0.0, roughness=0.88, texture_key="stone", uv_scale=3.4))
    b.register_material(PbrMaterialSpec("brushed_brass", "#CFA04C", metallic=0.86, roughness=0.30, texture_key="brass", uv_scale=3.6))
    b.register_material(PbrMaterialSpec("apron_cloth", "#5D6D7D", metallic=0.0, roughness=0.82, texture_key="fabric", uv_scale=4.0))
    b.register_material(PbrMaterialSpec("lantern_amber", "#FFB636", metallic=0.05, roughness=0.22, emissive_hex="#FF9E24", emissive_strength=1.95))

    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.0, 0.0, 0.0), 0.28, 0.37, 0.008, 0.025, segments=28, rim_width=0.015)
    b.add_prism("cobble_plinth", (0.0, 0.012, 0.0), (0.0, 0.048, 0.0), 0.25, 0.22, sides=8, rot_offset=math.pi / 8.0)

    # Wheeled timber & iron pioneer engineering cart + front grader blade
    b.add_chamfered_box("wood_warm", (-0.04, 0.135, 0.0), (0.30, 0.115, 0.19), bevel=0.008)
    b.add_chamfered_box("iron_dark", (0.155, 0.115, 0.0), (0.115, 0.125, 0.26), bevel=0.008)
    for wx, wz in [(-0.13, -0.115), (0.07, -0.115), (-0.13, 0.115), (0.07, 0.115)]:
        b.add_torus("iron_dark", (wx, 0.088, wz), (0.0, 0.0, 1.0), 0.052, 0.016, major_seg=14, minor_seg=6, minor_squash=1.35)
        b.add_prism("brushed_brass", (wx, 0.088, wz - 0.018), (wx, 0.088, wz + 0.018), 0.024, 0.024, sides=8)

    # Engineer figure with work apron, brass helmet & survey theodolite/lantern
    b.add_prism("apron_cloth", (-0.06, 0.19, 0.0), (-0.06, 0.355, 0.0), 0.095, 0.075, sides=8)
    b.add_prism("brushed_brass", (-0.06, 0.355, 0.0), (-0.06, 0.425, 0.0), 0.085, 0.068, sides=8)
    b.add_chamfered_box("brushed_brass", (0.065, 0.24, -0.055), (0.048, 0.13, 0.048), bevel=0.005)
    b.add_box("wood_warm", (-0.06, 0.21, 0.11), (0.21, 0.026, 0.026))
    b.add_box("iron_dark", (0.045, 0.21, 0.11), (0.038, 0.092, 0.030))
    b.add_ellipsoid("lantern_amber", (0.065, 0.335, -0.055), (0.036, 0.042, 0.036), lat_seg=4, lon_seg=6, hemisphere=False)

    return b
