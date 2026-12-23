#!/usr/bin/env python3
"""
generate_knights.py
===================
Procedural 3D Medieval Gladiator Character & Weapon Asset Pipeline for Blender 4.2+ / 5.x -> Unity URP.

Generates 4 high-detail, stylized semi-realistic medieval gladiator meshes with custom
programmatic PBR PNG texture sets (Albedo, Normal, Roughness, Metallic + Unity MetallicSmoothness):
  1. Player_Knight        (~1.85m, clean T-Pose facing -Y, silver-steel plate, gold trim, plumed helm,
                           sculpted emerald-teal heraldic cape with 8-point gold star emblem & fringe)
  2. Enemy_Horned_Knight  (~2.00m, broader juggernaut T-Pose facing -Y, blackened forged steel,
                           skull-barbute helm with sweeping bull/demon horns, spiked flared pauldrons,
                           crimson surcoat/tabard & tattered shoulder cloak)
  3. Weapon_WarAxe        (~1.45m two-handed medieval battle axe at world origin 0,0,0, grip along Z)
  4. Weapon_HeavyMaul     (~1.60m two-handed iron war maul at world origin 0,0,0, grip along Z)

Outputs:
  - Knights_Showcase.blend (side-by-side showcase collection + Golden-Hour 3-point studio lighting)
  - Exports/Player_Knight.fbx
  - Exports/Enemy_Horned_Knight.fbx
  - Exports/Weapon_WarAxe.fbx
  - Exports/Weapon_HeavyMaul.fbx
  - Textures/*.png
  - Renders/Showcase_Front3Q.png & Renders/Showcase_Back3Q.png

Usage:
  blender --background --python generate_knights.py
"""

import math
import os
import sys
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Matrix, Euler


# ---------------------------------------------------------------------------
# PATHS & DIRECTORIES
# ---------------------------------------------------------------------------
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
TEX_DIR = os.path.join(SCRIPT_DIR, "Textures")
EXPORT_DIR = os.path.join(SCRIPT_DIR, "Exports")
RENDER_DIR = os.path.join(SCRIPT_DIR, "Renders")
BLEND_PATH = os.path.join(SCRIPT_DIR, "Knights_Showcase.blend")

for _d in (SCRIPT_DIR, TEX_DIR, EXPORT_DIR, RENDER_DIR):
    os.makedirs(_d, exist_ok=True)


# ---------------------------------------------------------------------------
# SCENE CLEANUP & BLENDER 5.x SAFE HELPERS
# ---------------------------------------------------------------------------
def clear_scene():
    """Remove all existing objects, meshes, materials, images, lights, cameras."""
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)

    for block_coll in (
        bpy.data.meshes,
        bpy.data.materials,
        bpy.data.images,
        bpy.data.lights,
        bpy.data.cameras,
        bpy.data.collections,
    ):
        for block in list(block_coll):
            if block.users == 0:
                block_coll.remove(block)


def get_material_node_tree(mat):
    """Blender 5.x safe node_tree access without triggering Material.use_nodes deprecation."""
    nt = mat.node_tree
    if nt is None:
        mat.use_nodes = True
        nt = mat.node_tree
    return nt


def get_world_node_tree(world):
    """Blender 5.x safe world node_tree access without triggering World.use_nodes deprecation."""
    nt = world.node_tree
    if nt is None:
        world.use_nodes = True
        nt = world.node_tree
    return nt


def activate_only(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def shade_smooth_safe(obj):
    """Blender 4.2+ / 5.x compatible smooth shading (never uses deprecated mesh.use_auto_smooth)."""
    activate_only(obj)
    bpy.ops.object.shade_smooth()


# ---------------------------------------------------------------------------
# PROGRAMMATIC NUMPY PBR TEXTURE SYNTHESIS (1024x1024 PNGs)
# ---------------------------------------------------------------------------
def spectral_noise(res, fx_scale=1.0, fy_scale=1.0, power=1.65, min_freq=2.0, max_freq=220.0, seed=1):
    """Fast, seamlessly tileable anisotropic multi-frequency spectral noise in [0, 1]."""
    rng = np.random.default_rng(seed)
    fy = np.fft.fftfreq(res)[:, None] * res
    fx = np.fft.fftfreq(res)[None, :] * res
    freq = np.sqrt((fx / max(fx_scale, 1e-4)) ** 2 + (fy / max(fy_scale, 1e-4)) ** 2)
    mask = (freq >= min_freq) & (freq <= max_freq)
    amp = np.zeros_like(freq)
    amp[mask] = 1.0 / np.maximum(freq[mask], 1.0) ** power
    phase = rng.uniform(0.0, 2.0 * np.pi, size=(res, res))
    spectrum = amp * (np.cos(phase) + 1j * np.sin(phase))
    field = np.fft.ifft2(spectrum).real
    lo, hi = float(field.min()), float(field.max())
    if hi - lo < 1e-8:
        return np.full((res, res), 0.5, dtype=np.float32)
    return ((field - lo) / (hi - lo)).astype(np.float32)


def micro_scratches(res, count=95, seed=7):
    """Vectorized fine battle micro-scratches across metal surfaces."""
    rng = np.random.default_rng(seed)
    canvas = np.zeros((res, res), dtype=np.float32)
    yy, xx = np.mgrid[0:res, 0:res].astype(np.float32) / float(res)
    for _ in range(count):
        x0, y0 = rng.uniform(0.05, 0.95, size=2)
        angle = rng.uniform(0.0, np.pi)
        length = rng.uniform(0.022, 0.085)
        width = rng.uniform(0.0007, 0.0015)
        strength = rng.uniform(0.18, 0.52)
        ca, sa = math.cos(angle), math.sin(angle)
        dx = xx - x0
        dy = yy - y0
        dx = (dx + 0.5) % 1.0 - 0.5
        dy = (dy + 0.5) % 1.0 - 0.5
        along = dx * ca + dy * sa
        perp = -dx * sa + dy * ca
        t = np.clip(1.0 - np.abs(along) / (0.5 * length), 0.0, 1.0)
        stroke = np.exp(-((perp / width) ** 2)) * (t ** 0.8) * strength
        canvas = np.maximum(canvas, stroke)
    return np.clip(canvas, 0.0, 1.0)


def srgb_to_linear(arr):
    """Convert target perceptual sRGB [0,1] color values to Blender linear float buffer values."""
    c = np.clip(arr, 0.0, 1.0)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4).astype(np.float32)


def height_to_normal(height_map, strength=2.6):
    """Convert [0,1] scalar height map into tangent-space OpenGL RGB normal map in [0,1]."""
    dx = (np.roll(height_map, -1, axis=1) - np.roll(height_map, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height_map, -1, axis=0) - np.roll(height_map, 1, axis=0)) * 0.5 * strength
    nx = -dx
    ny = -dy
    nz = np.ones_like(height_map, dtype=np.float32)
    inv_len = 1.0 / np.maximum(np.sqrt(nx * nx + ny * ny + nz * nz), 1e-6)
    rgb = np.stack([nx * inv_len * 0.5 + 0.5, ny * inv_len * 0.5 + 0.5, nz * inv_len * 0.5 + 0.5], axis=-1)
    return np.clip(rgb, 0.0, 1.0).astype(np.float32)


def save_rgba_png(filepath, rgb_or_gray, alpha=None, is_data=False):
    """Save a float32 [0,1] NumPy image to disk as PNG via Blender's image buffer and reload cleanly."""
    if rgb_or_gray.ndim == 2:
        rgb = np.repeat(rgb_or_gray[:, :, None], 3, axis=-1)
    else:
        rgb = rgb_or_gray

    h, w, _ = rgb.shape
    if alpha is None:
        a = np.ones((h, w, 1), dtype=np.float32)
    else:
        a = alpha[:, :, None] if alpha.ndim == 2 else alpha

    rgba = np.concatenate([np.clip(rgb, 0.0, 1.0), np.clip(a, 0.0, 1.0)], axis=-1).astype(np.float32)

    tmp_name = "_tmp_" + os.path.basename(filepath)
    if tmp_name in bpy.data.images:
        bpy.data.images.remove(bpy.data.images[tmp_name])

    img = bpy.data.images.new(name=tmp_name, width=w, height=h, alpha=True, float_buffer=False)
    img.colorspace_settings.name = "Non-Color" if is_data else "sRGB"
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = filepath
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)

    loaded = bpy.data.images.load(filepath, check_existing=True)
    loaded.colorspace_settings.name = "Non-Color" if is_data else "sRGB"
    return loaded


def create_pbr_material(name, albedo_rgb, metallic_map, roughness_map, height_map, normal_strength=2.5, coat=0.0):
    """Save Albedo, Normal, Roughness, Metallic (+ Unity MetallicSmoothness) PNGs and build Principled BSDF."""
    albedo_path = os.path.join(TEX_DIR, f"{name}_Albedo.png")
    normal_path = os.path.join(TEX_DIR, f"{name}_Normal.png")
    rough_path = os.path.join(TEX_DIR, f"{name}_Roughness.png")
    metal_path = os.path.join(TEX_DIR, f"{name}_Metallic.png")
    unity_ms_path = os.path.join(TEX_DIR, f"{name}_UnityMetallicSmoothness.png")

    normal_rgb = height_to_normal(height_map, strength=normal_strength)
    smoothness = np.clip(1.0 - roughness_map, 0.02, 0.98)

    img_albedo = save_rgba_png(albedo_path, albedo_rgb, is_data=False)
    img_normal = save_rgba_png(normal_path, normal_rgb, is_data=True)
    img_rough = save_rgba_png(rough_path, roughness_map, is_data=True)
    img_metal = save_rgba_png(metal_path, metallic_map, is_data=True)

    # Unity URP Metallic-Smoothness packed map (R=Metallic, G=AO, B=Detail, A=Smoothness)
    ao = np.clip(0.82 + 0.18 * height_map, 0.0, 1.0)
    unity_rgb = np.stack([metallic_map, ao, height_map], axis=-1)
    save_rgba_png(unity_ms_path, unity_rgb, alpha=smoothness, is_data=True)

    mat = bpy.data.materials.new(name=name)
    nt = get_material_node_tree(mat)
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    out_node = nodes.new("ShaderNodeOutputMaterial")
    out_node.location = (420, 0)

    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    if "Coat Weight" in bsdf.inputs and coat > 0.0:
        bsdf.inputs["Coat Weight"].default_value = coat
        bsdf.inputs["Coat Roughness"].default_value = 0.25
    links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

    tex_alb = nodes.new("ShaderNodeTexImage")
    tex_alb.image = img_albedo
    tex_alb.location = (-360, 260)
    links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    tex_met = nodes.new("ShaderNodeTexImage")
    tex_met.image = img_metal
    tex_met.location = (-360, 20)
    links.new(tex_met.outputs["Color"], bsdf.inputs["Metallic"])

    tex_rgh = nodes.new("ShaderNodeTexImage")
    tex_rgh.image = img_rough
    tex_rgh.location = (-360, -220)
    links.new(tex_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    tex_nrm = nodes.new("ShaderNodeTexImage")
    tex_nrm.image = img_normal
    tex_nrm.location = (-620, -480)

    nrm_node = nodes.new("ShaderNodeNormalMap")
    nrm_node.location = (-300, -480)
    nrm_node.inputs["Strength"].default_value = 1.0
    links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
    links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def build_all_materials(res=1024):
    """Generate all 9 rich PBR materials and save their PNG texture sets."""
    print("[1/5] Synthesizing 1024x1024 PBR Texture Maps...")
    mats = {}

    v_coord, u_coord = np.mgrid[0:res, 0:res].astype(np.float32) / float(res)

    # 1. SilverBattleSteel (Player Knight polished & battle-worn plate steel)
    brush = spectral_noise(res, fx_scale=18.0, fy_scale=1.2, power=1.35, min_freq=8, max_freq=320, seed=101)
    hammer = spectral_noise(res, fx_scale=1.0, fy_scale=1.0, power=1.9, min_freq=3, max_freq=38, seed=102)
    scratches = micro_scratches(res, count=95, seed=103)
    grime = spectral_noise(res, fx_scale=1.0, fy_scale=1.0, power=2.1, min_freq=2, max_freq=18, seed=104)

    steel_val = 0.76 + 0.08 * (brush - 0.5) + 0.07 * (hammer - 0.5) - 0.10 * grime + 0.10 * scratches
    steel_alb = srgb_to_linear(np.stack([
        steel_val * 0.96,
        steel_val * 0.98,
        steel_val * 1.02,
    ], axis=-1))
    steel_met = np.clip(0.89 - 0.08 * grime + 0.05 * scratches, 0.75, 0.97)
    steel_rgh = np.clip(0.26 + 0.15 * grime + 0.07 * (1.0 - brush) - 0.06 * scratches, 0.16, 0.50)
    steel_hgt = np.clip(0.50 + 0.16 * (brush - 0.5) + 0.18 * (hammer - 0.5) - 0.22 * scratches, 0.0, 1.0)
    mats["SilverBattleSteel"] = create_pbr_material(
        "SilverBattleSteel", steel_alb, steel_met, steel_rgh, steel_hgt, normal_strength=1.9
    )

    # 2. BlackenedForgedIron (Enemy Horned Knight gunmetal plate & maul iron)
    peen = spectral_noise(res, fx_scale=1.0, fy_scale=1.0, power=1.6, min_freq=8, max_freq=85, seed=201)
    soot = spectral_noise(res, fx_scale=1.0, fy_scale=1.0, power=2.0, min_freq=2, max_freq=22, seed=202)
    wear_scratches = micro_scratches(res, count=110, seed=203)
    edge_streaks = spectral_noise(res, fx_scale=8.0, fy_scale=1.5, power=1.5, min_freq=5, max_freq=140, seed=204)
    wear = np.clip(wear_scratches * 0.55 + np.clip(edge_streaks - 0.68, 0.0, 1.0) * 1.1, 0.0, 1.0)

    dark_base = 0.25 + 0.06 * (peen - 0.5) - 0.05 * soot
    iron_r = dark_base * 1.01 + wear * 0.32
    iron_g = dark_base * 1.00 + wear * 0.33
    iron_b = dark_base * 1.06 + wear * 0.35
    iron_alb = srgb_to_linear(np.stack([iron_r, iron_g, iron_b], axis=-1))
    iron_met = np.clip(0.82 + 0.12 * wear - 0.07 * soot, 0.70, 0.95)
    iron_rgh = np.clip(0.42 + 0.14 * soot - 0.14 * wear + 0.07 * (1.0 - peen), 0.22, 0.64)
    iron_hgt = np.clip(0.52 + 0.24 * (peen - 0.5) - 0.20 * wear_scratches, 0.0, 1.0)
    mats["BlackenedForgedIron"] = create_pbr_material(
        "BlackenedForgedIron", iron_alb, iron_met, iron_rgh, iron_hgt, normal_strength=2.2
    )

    # 3. RoyalGoldTrim (Player Knight brass/gold trim, clasps, buckle, star sockets)
    gold_brush = spectral_noise(res, fx_scale=12.0, fy_scale=1.4, power=1.45, min_freq=6, max_freq=220, seed=301)
    gold_patina = spectral_noise(res, fx_scale=1.0, fy_scale=1.0, power=2.0, min_freq=3, max_freq=25, seed=302)
    g_val = 0.88 + 0.08 * (gold_brush - 0.5) - 0.10 * gold_patina
    gold_alb = srgb_to_linear(np.stack([g_val * 0.95, g_val * 0.76, g_val * 0.34], axis=-1))
    gold_met = np.clip(0.92 - 0.06 * gold_patina, 0.82, 0.98)
    gold_rgh = np.clip(0.24 + 0.13 * gold_patina + 0.05 * (1.0 - gold_brush), 0.16, 0.42)
    gold_hgt = np.clip(0.5 + 0.20 * (gold_brush - 0.5), 0.0, 1.0)
    mats["RoyalGoldTrim"] = create_pbr_material(
        "RoyalGoldTrim", gold_alb, gold_met, gold_rgh, gold_hgt, normal_strength=1.6
    )

    # 4. TealHeraldicCape (Rich dark emerald-teal cloak + crisp 8-point gold compass star + gold border)
    twill_a = np.sin((u_coord * 290.0 + v_coord * 290.0) * 2.0 * np.pi) * 0.5 + 0.5
    twill_b = np.sin((u_coord * 290.0 - v_coord * 290.0) * 2.0 * np.pi) * 0.5 + 0.5
    weave = 0.65 * twill_a + 0.35 * twill_b
    cloth_macro = spectral_noise(res, fx_scale=1.2, fy_scale=2.4, power=1.9, min_freq=2, max_freq=24, seed=401)

    vertical_shade = 0.88 + 0.16 * (1.0 - np.abs(v_coord - 0.45))
    teal_r = (0.055 + 0.025 * cloth_macro + 0.015 * weave) * vertical_shade
    teal_g = (0.285 + 0.055 * cloth_macro + 0.028 * weave) * vertical_shade
    teal_b = (0.295 + 0.055 * cloth_macro + 0.028 * weave) * vertical_shade

    # Double gold border along left, right, and bottom hem (above fringe)
    d_left = u_coord
    d_right = 1.0 - u_coord
    d_side = np.minimum(d_left, d_right)
    in_v_span = (v_coord >= 0.055) & (v_coord <= 0.965)
    in_u_span = (u_coord >= 0.042) & (u_coord <= 0.958)

    outer_side = np.clip(1.0 - np.abs(d_side - 0.048) / 0.0085, 0.0, 1.0) * in_v_span
    inner_side = np.clip(1.0 - np.abs(d_side - 0.070) / 0.0040, 0.0, 1.0) * ((v_coord >= 0.076) & (v_coord <= 0.955))
    outer_bot = np.clip(1.0 - np.abs(v_coord - 0.062) / 0.0090, 0.0, 1.0) * in_u_span
    inner_bot = np.clip(1.0 - np.abs(v_coord - 0.084) / 0.0042, 0.0, 1.0) * ((u_coord >= 0.066) & (u_coord <= 0.934))
    border_mask = np.clip(np.maximum.reduce([outer_side, inner_side, outer_bot, inner_bot]), 0.0, 1.0)

    # Crisp 8-Point Gold Compass Rose / Star Emblem centered at (u=0.50, v=0.57)
    cx, cy = 0.50, 0.57
    dx = (u_coord - cx) * 1.05
    dy = (v_coord - cy)

    def compass_ray_pair(px, py, length_pos, length_neg, half_w):
        # Tapered concave diamond spear along +py and -py
        ay = np.where(py >= 0.0, py / length_pos, -py / length_neg)
        taper = half_w * np.maximum(1.0 - ay, 0.0) ** 1.35
        dist_edge = taper - np.abs(px)
        mask = np.clip(dist_edge * res * 0.45, 0.0, 1.0) * (ay <= 1.0)
        # Bevel facet: left vs right side of ray ridge for rich 3D embroidered look
        facet = np.where(px >= 0.0, 1.08, 0.80)
        ridge = np.clip(1.0 - np.abs(px) / np.maximum(taper, 1e-4), 0.0, 1.0)
        return mask, facet, ridge

    # Vertical (N/S), Horizontal (E/W), and 45-degree Diagonal rays
    m_ns, f_ns, r_ns = compass_ray_pair(dx, dy, 0.215, 0.245, 0.040)
    m_ew, f_ew, r_ew = compass_ray_pair(dy, dx, 0.175, 0.175, 0.036)

    s45 = 0.70710678
    rx1 = dx * s45 + dy * s45
    ry1 = -dx * s45 + dy * s45
    m_d1, f_d1, r_d1 = compass_ray_pair(rx1, ry1, 0.125, 0.125, 0.027)
    m_d2, f_d2, r_d2 = compass_ray_pair(ry1, rx1, 0.125, 0.125, 0.027)

    rad = np.sqrt(dx * dx + dy * dy)
    ring_mask = np.clip(1.0 - np.abs(rad - 0.068) / 0.0055, 0.0, 1.0) * 0.85
    core_mask = np.clip((0.024 - rad) * res * 0.5, 0.0, 1.0)

    star_mask = np.maximum.reduce([m_ns, m_ew, m_d1, m_d2, ring_mask, core_mask])
    star_facet = np.ones_like(star_mask)
    for m_i, f_i in ((m_d1, f_d1), (m_d2, f_d2), (m_ew, f_ew), (m_ns, f_ns)):
        star_facet = np.where(m_i > 0.25, f_i, star_facet)
    star_ridge = np.maximum.reduce([r_ns * m_ns, r_ew * m_ew, r_d1 * m_d1, r_d2 * m_d2, ring_mask, core_mask])

    gold_emb_mask = np.clip(np.maximum(border_mask, star_mask), 0.0, 1.0)
    emb_shade = np.where(star_mask > border_mask, star_facet, 0.96 + 0.08 * twill_a)
    emb_r = np.clip(0.92 * emb_shade, 0.0, 1.0)
    emb_g = np.clip(0.74 * emb_shade, 0.0, 1.0)
    emb_b = np.clip(0.30 * emb_shade, 0.0, 1.0)

    cape_alb = srgb_to_linear(np.stack([
        teal_r * (1.0 - gold_emb_mask) + emb_r * gold_emb_mask,
        teal_g * (1.0 - gold_emb_mask) + emb_g * gold_emb_mask,
        teal_b * (1.0 - gold_emb_mask) + emb_b * gold_emb_mask,
    ], axis=-1))
    cape_met = np.clip(gold_emb_mask * 0.90, 0.0, 0.92)
    cape_rgh = np.clip(0.82 * (1.0 - gold_emb_mask) + 0.25 * gold_emb_mask + 0.05 * (1.0 - weave), 0.18, 0.90)
    cape_hgt = np.clip(0.32 + 0.22 * weave + 0.36 * star_ridge + 0.28 * border_mask, 0.0, 1.0)
    mats["TealHeraldicCape"] = create_pbr_material(
        "TealHeraldicCape", cape_alb, cape_met, cape_rgh, cape_hgt, normal_strength=2.6
    )

    # 5. TealPlumeAndCloth (Surcoat skirt, cape inner lining & layered feather plume)
    barb = np.sin((u_coord * 180.0 + np.sin(v_coord * 18.0) * 1.5) * 2.0 * np.pi) * 0.5 + 0.5
    plume_tip = np.clip((v_coord - 0.52) / 0.48, 0.0, 1.0) ** 1.4
    p_r = 0.060 + 0.025 * cloth_macro + 0.52 * plume_tip
    p_g = 0.310 + 0.055 * cloth_macro + 0.44 * plume_tip + 0.02 * barb
    p_b = 0.320 + 0.055 * cloth_macro + 0.42 * plume_tip + 0.02 * barb
    plume_alb = srgb_to_linear(np.stack([p_r, p_g, p_b], axis=-1))
    plume_met = np.zeros((res, res), dtype=np.float32)
    plume_rgh = np.clip(0.76 - 0.10 * barb + 0.08 * cloth_macro, 0.52, 0.88)
    plume_hgt = np.clip(0.45 + 0.28 * weave + 0.22 * barb, 0.0, 1.0)
    mats["TealPlumeAndCloth"] = create_pbr_material(
        "TealPlumeAndCloth", plume_alb, plume_met, plume_rgh, plume_hgt, normal_strength=2.0
    )

    # 6. CrimsonBattleCloth (Deep dark blood-crimson surcoat/tabard & tattered battle cloak)
    crim_macro = spectral_noise(res, fx_scale=1.3, fy_scale=2.2, power=1.85, min_freq=2, max_freq=28, seed=601)
    hem_char = np.clip((0.22 - v_coord) / 0.22, 0.0, 1.0) ** 1.4
    c_r = (0.43 + 0.10 * crim_macro + 0.03 * weave) * (1.0 - 0.55 * hem_char)
    c_g = (0.072 + 0.022 * crim_macro + 0.01 * weave) * (1.0 - 0.55 * hem_char)
    c_b = (0.082 + 0.024 * crim_macro + 0.01 * weave) * (1.0 - 0.55 * hem_char)

    c_trim = np.clip(1.0 - np.abs(d_side - 0.055) / 0.007, 0.0, 1.0) * (1.0 - 0.45 * crim_macro)
    crim_alb = srgb_to_linear(np.stack([
        c_r * (1.0 - c_trim) + 0.62 * c_trim,
        c_g * (1.0 - c_trim) + 0.58 * c_trim,
        c_b * (1.0 - c_trim) + 0.56 * c_trim,
    ], axis=-1))
    crim_met = np.clip(c_trim * 0.75, 0.0, 0.80)
    crim_rgh = np.clip(0.84 - 0.35 * c_trim + 0.05 * (1.0 - weave), 0.38, 0.92)
    crim_hgt = np.clip(0.42 + 0.28 * weave + 0.22 * c_trim, 0.0, 1.0)
    mats["CrimsonBattleCloth"] = create_pbr_material(
        "CrimsonBattleCloth", crim_alb, crim_met, crim_rgh, crim_hgt, normal_strength=2.4
    )

    # 7. DarkBullHorn (Keratin growth ridges, dark charcoal base -> polished ebony tip)
    horn_rings = np.sin((v_coord * 46.0 + 0.22 * spectral_noise(res, 2.0, 2.0, 1.8, 3, 25, 701)) * 2.0 * np.pi)
    horn_striations = spectral_noise(res, fx_scale=1.2, fy_scale=14.0, power=1.5, min_freq=6, max_freq=180, seed=702)
    tip_fade = np.clip(1.0 - v_coord * 0.85, 0.15, 1.0)
    h_base = (0.15 + 0.09 * tip_fade + 0.03 * horn_rings + 0.03 * (horn_striations - 0.5))
    horn_alb = srgb_to_linear(np.stack([h_base * 1.08, h_base * 0.98, h_base * 0.90], axis=-1))
    horn_met = np.full((res, res), 0.03, dtype=np.float32)
    horn_rgh = np.clip(0.30 + 0.24 * tip_fade + 0.08 * horn_rings, 0.20, 0.64)
    horn_hgt = np.clip(0.50 + 0.26 * horn_rings * tip_fade + 0.16 * (horn_striations - 0.5), 0.0, 1.0)
    mats["DarkBullHorn"] = create_pbr_material(
        "DarkBullHorn", horn_alb, horn_met, horn_rgh, horn_hgt, normal_strength=3.0
    )

    # 8. WornDarkLeather (Belts, weapon grips, padded gambeson/under-armor joints)
    pores = spectral_noise(res, fx_scale=1.0, fy_scale=1.0, power=1.45, min_freq=14, max_freq=210, seed=801)
    creases = spectral_noise(res, fx_scale=1.5, fy_scale=1.0, power=1.9, min_freq=4, max_freq=45, seed=802)
    l_val = 0.24 + 0.06 * (creases - 0.5) + 0.035 * (pores - 0.5)
    leather_alb = srgb_to_linear(np.stack([l_val * 1.24, l_val * 0.86, l_val * 0.64], axis=-1))
    leather_met = np.full((res, res), 0.02, dtype=np.float32)
    leather_rgh = np.clip(0.58 + 0.16 * (1.0 - creases) + 0.06 * pores, 0.40, 0.80)
    leather_hgt = np.clip(0.50 + 0.24 * (pores - 0.5) + 0.24 * (creases - 0.5), 0.0, 1.0)
    mats["WornDarkLeather"] = create_pbr_material(
        "WornDarkLeather", leather_alb, leather_met, leather_rgh, leather_hgt, normal_strength=2.3
    )

    # 9. AgedAshWood (WarAxe and HeavyMaul hafts)
    wood_fiber = spectral_noise(res, fx_scale=1.2, fy_scale=22.0, power=1.45, min_freq=6, max_freq=240, seed=901)
    wood_wobble = spectral_noise(res, fx_scale=1.0, fy_scale=3.0, power=2.0, min_freq=2, max_freq=16, seed=902)
    rings = np.sin((u_coord * 18.0 + wood_wobble * 2.4) * 2.0 * np.pi) * 0.5 + 0.5
    w_val = 0.27 + 0.10 * rings + 0.05 * (wood_fiber - 0.5)
    wood_alb = srgb_to_linear(np.stack([w_val * 1.28, w_val * 0.88, w_val * 0.58], axis=-1))
    wood_met = np.full((res, res), 0.02, dtype=np.float32)
    wood_rgh = np.clip(0.50 + 0.14 * (1.0 - rings) + 0.08 * (1.0 - wood_fiber), 0.36, 0.74)
    wood_hgt = np.clip(0.50 + 0.26 * (wood_fiber - 0.5) + 0.20 * (rings - 0.5), 0.0, 1.0)
    mats["AgedAshWood"] = create_pbr_material(
        "AgedAshWood", wood_alb, wood_met, wood_rgh, wood_hgt, normal_strength=2.6
    )

    return mats


# ---------------------------------------------------------------------------
# ANATOMICAL & ARMOR BMESH LOFTING ENGINE (ZERO RAW PRIMITIVES)
# ---------------------------------------------------------------------------
def new_mesh_object(name, bm, mat=None, collection=None):
    """Create a Blender object from a bmesh, recalculate normals, assign material, and smooth shade."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    if collection is not None:
        collection.objects.link(obj)
    else:
        bpy.context.collection.objects.link(obj)

    if mat is not None:
        if isinstance(mat, (list, tuple)):
            for m in mat:
                obj.data.materials.append(m)
        else:
            obj.data.materials.append(mat)

    shade_smooth_safe(obj)
    return obj


def add_modifiers(
    obj,
    mirror_x=False,
    mirror_merge=0.002,
    solidify=0.0,
    solidify_offset=-1.0,
    bevel_width=0.0,
    bevel_segs=2,
    subsurf=0,
    weighted_normal=False,
):
    """Attach standard non-destructive armor/organic sculpting modifiers."""
    if mirror_x:
        m = obj.modifiers.new("MirrorX", "MIRROR")
        m.use_axis[0] = True
        m.use_clip = False
        m.merge_threshold = mirror_merge

    if solidify != 0.0:
        s = obj.modifiers.new("Solidify", "SOLIDIFY")
        s.thickness = solidify
        s.offset = solidify_offset
        s.use_even_offset = False
        s.use_rim = True

    if bevel_width > 0.0:
        b = obj.modifiers.new("Bevel", "BEVEL")
        b.width = bevel_width
        b.segments = bevel_segs
        b.limit_method = "ANGLE"
        b.angle_limit = math.radians(35.0)
        b.use_clamp_overlap = True
        b.miter_outer = "MITER_SHARP"

    if subsurf > 0:
        sub = obj.modifiers.new("Subsurf", "SUBSURF")
        sub.levels = subsurf
        sub.render_levels = subsurf

    if weighted_normal:
        if bevel_width <= 0.0:
            b = obj.modifiers.new("BevelWN", "BEVEL")
            b.width = 0.0025
            b.segments = 1
            b.limit_method = "ANGLE"
            b.angle_limit = math.radians(35.0)
        wn = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        wn.keep_sharp = True


def uv_smart_project(obj, island_margin=0.014):
    """Cleanly unwrap an object using Blender's Smart UV Project."""
    activate_only(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=island_margin, correct_aspect=True)
    bpy.ops.object.mode_set(mode="OBJECT")


def apply_all_modifiers_and_transforms(obj):
    """Apply every modifier in stack order and freeze Location/Rotation/Scale."""
    activate_only(obj)
    for mod in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def loft_stations(
    name,
    stations,
    segs=20,
    cap_start=True,
    cap_end=True,
    mat=None,
    profile_fn=None,
):
    """
    Loft a smooth anatomical or armor surface through arbitrary 3D cross-section stations.
    Each station dict has:
      center: Vector(x, y, z)
      u_axis: Vector (local right/width direction)
      v_axis: Vector (local forward/depth direction, e.g., -Y or +Y)
      ru: half-width along u_axis
      rv: half-depth along v_axis
      extra: optional dict passed to profile_fn(theta, st_idx, extra) -> (scale_u, scale_v, du, dv)
    """
    bm = bmesh.new()
    rings = []

    for s_idx, st in enumerate(stations):
        c = Vector(st["center"])
        ax_u = Vector(st.get("u_axis", (1.0, 0.0, 0.0))).normalized()
        ax_v = Vector(st.get("v_axis", (0.0, 1.0, 0.0))).normalized()
        ru = float(st["ru"])
        rv = float(st["rv"])
        extra = st.get("extra", {})

        ring_verts = []
        for i in range(segs):
            theta = (2.0 * math.pi * i) / segs
            ct = math.cos(theta)
            st_sin = math.sin(theta)
            su, sv, du, dv = (1.0, 1.0, 0.0, 0.0)
            if profile_fn is not None:
                su, sv, du, dv = profile_fn(theta, s_idx, extra)
            lu = ct * ru * su + du
            lv = st_sin * rv * sv + dv
            pos = c + ax_u * lu + ax_v * lv
            ring_verts.append(bm.verts.new(pos))
        rings.append(ring_verts)

    for r_idx in range(len(rings) - 1):
        r0 = rings[r_idx]
        r1 = rings[r_idx + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))

    if cap_start and len(rings) > 0:
        c0 = bm.verts.new(sum((v.co for v in rings[0]), Vector()) / segs)
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((rings[0][ni], rings[0][i], c0))

    if cap_end and len(rings) > 0:
        c1 = bm.verts.new(sum((v.co for v in rings[-1]), Vector()) / segs)
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((rings[-1][i], rings[-1][ni], c1))

    return new_mesh_object(name, bm, mat=mat)


def build_curved_armor_shell(
    name,
    u_steps,
    v_steps,
    eval_fn,
    mat=None,
    thickness=0.007,
    bevel=0.0025,
    subsurf=1,
    mirror_x=False,
):
    """Create a custom curved plate armor shell from a parametric (u, v) in [0,1]^2 surface."""
    bm = bmesh.new()
    grid = []
    for iv in range(v_steps + 1):
        v = iv / float(v_steps)
        row = []
        for iu in range(u_steps + 1):
            u = iu / float(u_steps)
            row.append(bm.verts.new(Vector(eval_fn(u, v))))
        grid.append(row)

    for iv in range(v_steps):
        for iu in range(u_steps):
            bm.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))

    obj = new_mesh_object(name, bm, mat=mat)
    add_modifiers(
        obj,
        mirror_x=mirror_x,
        solidify=thickness,
        solidify_offset=0.5,
        bevel_width=bevel,
        bevel_segs=2,
        subsurf=subsurf,
    )
    return obj


# ---------------------------------------------------------------------------
# SHARED CHARACTER ARMOR BUILDERS (TORSO, LIMBS, SABATONS, GAUNTLETS, CAPES)
# ---------------------------------------------------------------------------
def peascod_torso_profile(theta, _s_idx, extra):
    """Anatomical medieval breastplate + backplate cross-section (facing -Y)."""
    # sin(theta) < 0 is front (-Y), sin(theta) > 0 is back (+Y)
    st_sin = math.sin(theta)
    ct = math.cos(theta)
    keel = extra.get("keel", 0.018)
    back_swell = extra.get("back_swell", 0.010)
    flute = extra.get("flute", 0.0)

    dv = 0.0
    if st_sin < 0.0:
        # Peascod central chest tapul ridge on -Y
        frontness = -st_sin
        ridge = (1.0 - min(abs(ct) / 0.55, 1.0)) ** 1.6
        dv -= keel * frontness * ridge
        if flute > 0.0:
            dv -= flute * frontness * (0.5 + 0.5 * math.cos(theta * 6.0))
    else:
        # Scapula swell + slight spinal hollow on +Y
        spine_dip = (1.0 - min(abs(ct) / 0.25, 1.0)) ** 2.0
        dv += back_swell * st_sin * (1.0 - 0.65 * spine_dip)
    return 1.0, 1.0, 0.0, dv


def shin_greave_profile(theta, _s_idx, extra):
    """Anatomical calf/shin greave cross-section: crisp front tibial crest (-Y) + calf muscle (+Y)."""
    st_sin = math.sin(theta)
    ct = math.cos(theta)
    crest = extra.get("crest", 0.010)
    calf = extra.get("calf", 0.012)
    dv = 0.0
    if st_sin < 0.0:
        ridge = (1.0 - min(abs(ct) / 0.48, 1.0)) ** 1.7
        dv -= crest * (-st_sin) * ridge
    else:
        dv += calf * (st_sin ** 1.3)
    return 1.0, 1.0, 0.0, dv


def build_armored_sabaton_and_leg(
    prefix,
    hip_x,
    ankle_x,
    knee_z,
    hip_z,
    scale_bulk,
    mat_armor,
    mat_trim,
    mat_leather,
    spiked_knee=False,
):
    """Build mirrored anatomical leg: grounded sabaton (Z=0), shin greave, winged knee cop, thigh cuisse."""
    parts = []

    # 1. Sabaton (Foot armor grounded cleanly at Z=0.0, extending toward -Y toe)
    foot_len = 0.255 * (0.94 + 0.06 * scale_bulk)
    heel_y = 0.075
    toe_y = heel_y - foot_len
    w_foot = 0.056 * scale_bulk

    sab_stations = [
        {"center": (ankle_x, heel_y, 0.048), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": w_foot * 0.84, "rv": 0.048},
        {"center": (ankle_x, 0.030, 0.054), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": w_foot * 0.96, "rv": 0.054},
        {"center": (ankle_x, -0.035, 0.048), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": w_foot * 1.02, "rv": 0.048},
        {"center": (ankle_x, -0.105, 0.037), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": w_foot * 0.94, "rv": 0.037},
        {"center": (ankle_x, toe_y + 0.032, 0.026), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": w_foot * 0.68, "rv": 0.026},
        {"center": (ankle_x, toe_y, 0.017), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": w_foot * 0.34, "rv": 0.017},
    ]

    def sabaton_profile(theta, _idx, _extra):
        # Flatten bottom sole strictly at -rv so sole sits solidly on Z=0!
        st_sin = math.sin(theta)
        if st_sin < 0.0:
            # Flatten bottom arch cleanly
            sv = 1.0 / max(abs(st_sin), 0.72) if abs(st_sin) > 0.72 else 1.0
            return 1.0, min(sv, 1.0), 0.0, 0.0
        # Subtle medial ridge along top of sabaton instep
        ridge = (1.0 - min(abs(math.cos(theta)) / 0.45, 1.0)) ** 1.5
        return 1.0, 1.0 + 0.14 * ridge, 0.0, 0.0

    sab = loft_stations(f"{prefix}_Sabaton", sab_stations, segs=18, mat=mat_armor, profile_fn=sabaton_profile)
    # Clamp bottom vertices cleanly to Z=0.0 before subsurf
    for v in sab.data.vertices:
        if v.co.z < 0.008:
            v.co.z = 0.0
    add_modifiers(sab, mirror_x=True, bevel_width=0.003, bevel_segs=2, subsurf=1)
    parts.append(sab)

    # Overlapping instep articulated lames on top of sabaton
    for lame_i in range(3):
        ly0 = -0.005 - lame_i * 0.042
        ly1 = ly0 - 0.046
        lz0 = 0.092 - lame_i * 0.014
        lz1 = lz0 - 0.015

        def eval_sab_lame(u, v, y0=ly0, y1=ly1, z0=lz0, z1=lz1):
            ang = (u - 0.5) * math.pi * 0.96
            yy = y0 + (y1 - y0) * v
            zz_base = z0 + (z1 - z0) * v
            rx = w_foot * (1.04 - 0.08 * v)
            xx = ankle_x + math.sin(ang) * rx
            zz = zz_base * (0.35 + 0.65 * math.cos(ang))
            return (xx, yy, max(zz, 0.012))

        lame = build_curved_armor_shell(
            f"{prefix}_SabLame_{lame_i}", 10, 4, eval_sab_lame,
            mat=mat_armor, thickness=0.005, bevel=0.0018, subsurf=1, mirror_x=True
        )
        parts.append(lame)

    # 2. Padded Under-Leg Chausses (bridges ankle -> knee -> hip seamlessly, recessed inside shin greave)
    leg_under_stations = []
    for i in range(11):
        t = i / 10.0
        zz = 0.06 + t * (hip_z + 0.05 - 0.06)
        xx = ankle_x + (hip_x - ankle_x) * t
        yy = 0.006 - 0.006 * math.sin(t * math.pi)
        shin_recess = 0.76 if t < 0.46 else (0.88 if t < 0.56 else 1.00)
        r_base = (0.048 + 0.032 * (t ** 0.85) + 0.008 * math.sin(t * math.pi * 1.8)) * scale_bulk * shin_recess
        leg_under_stations.append({
            "center": (xx, yy, zz),
            "u_axis": (1, 0, 0),
            "v_axis": (0, 1, 0),
            "ru": r_base * 0.94,
            "rv": r_base * 0.98,
        })
    leg_under = loft_stations(f"{prefix}_LegChausses", leg_under_stations, segs=16, mat=mat_leather)
    add_modifiers(leg_under, mirror_x=True, subsurf=1)
    parts.append(leg_under)

    # 3. Sculpted Full-Coverage Shin Greave (Anatomical calf curve + crisp front tibial ridge)
    greave_z0 = 0.092
    greave_z1 = knee_z - 0.022
    greave_stations = []
    g_profile = [
        (0.00, 0.060, 0.065, 0.010, 0.005),  # Flared ankle cuff
        (0.14, 0.053, 0.058, 0.011, 0.006),  # Narrow lower shin
        (0.38, 0.061, 0.069, 0.014, 0.015),  # Mid shin
        (0.64, 0.069, 0.078, 0.015, 0.021),  # Muscular calf belly
        (0.86, 0.065, 0.072, 0.014, 0.013),  # Below knee taper
        (1.00, 0.067, 0.074, 0.015, 0.009),  # Upper greave rim
    ]
    for frac, ru, rv, crest, calf in g_profile:
        zz = greave_z0 + frac * (greave_z1 - greave_z0)
        t_leg = (zz - 0.06) / (hip_z - 0.06)
        xx = ankle_x + (hip_x - ankle_x) * t_leg
        greave_stations.append({
            "center": (xx, -0.002, zz),
            "u_axis": (1, 0, 0),
            "v_axis": (0, 1, 0),
            "ru": ru * scale_bulk,
            "rv": rv * scale_bulk,
            "extra": {"crest": crest * scale_bulk, "calf": calf * scale_bulk},
        })
    greave = loft_stations(
        f"{prefix}_ShinGreave", greave_stations, segs=20,
        cap_start=True, cap_end=True, mat=mat_armor, profile_fn=shin_greave_profile
    )
    add_modifiers(greave, mirror_x=True, bevel_width=0.003, bevel_segs=2, subsurf=1)
    parts.append(greave)

    # 4. Sculpted Heart/Shield Winged Knee Cop (Poleyn) with Vertical Keel
    kx = ankle_x + (hip_x - ankle_x) * ((knee_z - 0.06) / (hip_z - 0.06))

    def eval_poleyn(u, v):
        ang = (u - 0.5) * math.pi * 1.12
        vp = (v - 0.5) * 2.0
        dome = math.cos(vp * math.pi * 0.48)
        keel = max(0.0, 1.0 - abs(u - 0.5) * 3.2) * 0.012 * dome
        rx = (0.068 + 0.011 * dome) * scale_bulk
        ry = (0.072 + 0.018 * dome + keel) * scale_bulk
        wing = max(0.0, (u - 0.74) / 0.26) ** 1.4
        point_dip = (1.0 - min(abs(u - 0.5) * 2.5, 1.0)) * 0.012 * vp
        xx = kx + math.sin(ang) * rx + wing * 0.018 * scale_bulk
        yy = -math.cos(ang) * ry + wing * 0.028 * scale_bulk
        zz = knee_z + vp * 0.054 * scale_bulk * (1.0 + 0.24 * wing) + point_dip
        return (xx, yy, zz)

    poleyn = build_curved_armor_shell(
        f"{prefix}_KneePoleyn", 14, 10, eval_poleyn,
        mat=mat_armor, thickness=0.007, bevel=0.0025, subsurf=1, mirror_x=True
    )
    parts.append(poleyn)

    if spiked_knee:
        # Angular Gothic knee spike for Enemy Horned Knight
        sp_st = [
            {"center": (kx, -0.088 * scale_bulk, knee_z), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.018, "rv": 0.022},
            {"center": (kx, -0.125 * scale_bulk, knee_z + 0.012), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.009, "rv": 0.012},
            {"center": (kx, -0.155 * scale_bulk, knee_z + 0.026), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.002, "rv": 0.002},
        ]
        k_spike = loft_stations(f"{prefix}_KneeSpike", sp_st, segs=8, mat=mat_armor)
        add_modifiers(k_spike, mirror_x=True, bevel_width=0.0015, subsurf=1)
        parts.append(k_spike)

    # 5. Contoured Thigh Cuisse Plate (front + outer thigh armor)
    cuisse_z0 = knee_z + 0.040
    cuisse_z1 = hip_z - 0.045

    def eval_cuisse(u, v):
        # Wraps from inner-front (-0.38*pi) around front (-Y) to outer-back (+0.68*pi)
        ang = (-0.36 + u * 1.06) * math.pi
        zz = cuisse_z0 + v * (cuisse_z1 - cuisse_z0)
        t_leg = (zz - 0.06) / (hip_z - 0.06)
        cx_l = ankle_x + (hip_x - ankle_x) * t_leg
        r_thigh = (0.072 + 0.020 * v + 0.008 * math.sin(v * math.pi)) * scale_bulk
        ridge = 0.010 * scale_bulk * max(0.0, 1.0 - abs(ang - 0.08) / 0.45) ** 1.6
        xx = cx_l + math.sin(ang) * (r_thigh + ridge)
        yy = -math.cos(ang) * (r_thigh * 1.06 + ridge)
        return (xx, yy, zz)

    cuisse = build_curved_armor_shell(
        f"{prefix}_ThighCuisse", 14, 10, eval_cuisse,
        mat=mat_armor, thickness=0.007, bevel=0.0025, subsurf=1, mirror_x=True
    )
    parts.append(cuisse)

    # Gold/Iron trim band along upper greave & cuisse border
    trim_z = greave_z1 - 0.008
    t_leg = (trim_z - 0.06) / (hip_z - 0.06)
    tx = ankle_x + (hip_x - ankle_x) * t_leg
    trim_st = [
        {"center": (tx, 0.004, trim_z - 0.009), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.067 * scale_bulk, "rv": 0.073 * scale_bulk},
        {"center": (tx, 0.004, trim_z + 0.009), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.068 * scale_bulk, "rv": 0.074 * scale_bulk},
    ]
    g_trim = loft_stations(f"{prefix}_GreaveTrim", trim_st, segs=18, mat=mat_trim)
    add_modifiers(g_trim, mirror_x=True, bevel_width=0.002, subsurf=1)
    parts.append(g_trim)

    return parts


def build_tpose_arm_and_gauntlet(
    prefix,
    shoulder_x,
    arm_z,
    arm_len,
    scale_bulk,
    mat_armor,
    mat_trim,
    mat_leather,
    gothic_spiked=False,
):
    """Build mirrored horizontal T-Pose arm along +X (and -X via Mirror): sleeve, rerebrace, couter, vambrace, gauntlet, fingers."""
    parts = []
    elbow_x = shoulder_x + arm_len * 0.43
    wrist_x = shoulder_x + arm_len * 0.78
    palm_end_x = shoulder_x + arm_len * 0.89
    tip_x = shoulder_x + arm_len

    # 1. Continuous dark gambeson/leather under-arm tube (recessed cleanly inside pauldron & plates)
    under_st = []
    for i in range(9):
        t = i / 8.0
        xx = (shoulder_x - 0.04) + t * (wrist_x + 0.02 - (shoulder_x - 0.04))
        recess = 0.84 if t < 0.36 else 0.90
        r = (0.058 - 0.019 * t + 0.004 * math.sin(t * math.pi * 2.0)) * scale_bulk * recess
        under_st.append({
            "center": (xx, 0.0, arm_z),
            "u_axis": (0, 1, 0),
            "v_axis": (0, 0, 1),
            "ru": r * 1.00,
            "rv": r * 0.95,
        })
    arm_under = loft_stations(f"{prefix}_ArmSleeve", under_st, segs=16, mat=mat_leather)
    add_modifiers(arm_under, mirror_x=True, subsurf=1)
    parts.append(arm_under)

    # 2. Tapered Rerebrace (Upper arm steel cylinder-cone)
    rere_st = [
        {"center": (shoulder_x + 0.055, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.062 * scale_bulk, "rv": 0.060 * scale_bulk},
        {"center": (elbow_x - 0.095, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.057 * scale_bulk, "rv": 0.055 * scale_bulk},
        {"center": (elbow_x - 0.032, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.052 * scale_bulk, "rv": 0.050 * scale_bulk},
    ]
    rere = loft_stations(f"{prefix}_Rerebrace", rere_st, segs=18, mat=mat_armor)
    add_modifiers(rere, mirror_x=True, bevel_width=0.0025, subsurf=1)
    parts.append(rere)

    # 3. Sculpted Winged Elbow Couter (cup on +Y back of elbow + heart-fan guard)
    def eval_couter(u, v):
        ang = (u - 0.5) * math.pi * 1.15  # centered on +Y (back of elbow)
        vp = (v - 0.5) * 2.0
        dome = math.cos(vp * math.pi * 0.45)
        r = (0.056 + 0.015 * dome) * scale_bulk
        wing = max(0.0, (abs(u - 0.5) - 0.25) / 0.25) ** 1.3
        xx = elbow_x + vp * 0.045 * scale_bulk * (1.0 + 0.35 * wing)
        yy = math.cos(ang) * (r + 0.010 * dome * scale_bulk)
        zz = arm_z + math.sin(ang) * r
        return (xx, yy, zz)

    couter = build_curved_armor_shell(
        f"{prefix}_ElbowCouter", 12, 8, eval_couter,
        mat=mat_armor, thickness=0.006, bevel=0.002, subsurf=1, mirror_x=True
    )
    parts.append(couter)

    if gothic_spiked:
        esp = [
            {"center": (elbow_x, 0.068 * scale_bulk, arm_z), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.014, "rv": 0.014},
            {"center": (elbow_x + 0.015, 0.112 * scale_bulk, arm_z), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.002, "rv": 0.002},
        ]
        e_spike = loft_stations(f"{prefix}_ElbowSpike", esp, segs=8, mat=mat_armor)
        add_modifiers(e_spike, mirror_x=True, bevel_width=0.001, subsurf=1)
        parts.append(e_spike)

    # 4. Anatomical Tapered Vambrace (Forearm plate)
    vam_st = [
        {"center": (elbow_x + 0.028, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.055 * scale_bulk, "rv": 0.052 * scale_bulk},
        {"center": (elbow_x + 0.095, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.057 * scale_bulk, "rv": 0.053 * scale_bulk},
        {"center": (wrist_x - 0.055, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.045 * scale_bulk, "rv": 0.041 * scale_bulk},
        {"center": (wrist_x - 0.012, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.042 * scale_bulk, "rv": 0.038 * scale_bulk},
    ]
    vam = loft_stations(f"{prefix}_Vambrace", vam_st, segs=18, mat=mat_armor)
    add_modifiers(vam, mirror_x=True, bevel_width=0.0025, subsurf=1)
    parts.append(vam)

    # Trim ring on vambrace cuff
    vtrim_st = [
        {"center": (elbow_x + 0.032, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.057 * scale_bulk, "rv": 0.054 * scale_bulk},
        {"center": (elbow_x + 0.046, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.058 * scale_bulk, "rv": 0.055 * scale_bulk},
    ]
    vtrim = loft_stations(f"{prefix}_VamTrim", vtrim_st, segs=18, mat=mat_trim)
    add_modifiers(vtrim, mirror_x=True, bevel_width=0.0018, subsurf=1)
    parts.append(vtrim)

    # 5. Hourglass Gauntlet Cuff + Metacarpal Hand Plate + Knuckle Ridge
    g_cuff_st = [
        {"center": (wrist_x - 0.038, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.052 * scale_bulk, "rv": 0.046 * scale_bulk},
        {"center": (wrist_x, 0.0, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.043 * scale_bulk, "rv": 0.037 * scale_bulk},
        {"center": (wrist_x + 0.038, -0.003, arm_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.049 * scale_bulk, "rv": 0.028 * scale_bulk},
        {"center": (palm_end_x, -0.004, arm_z - 0.002), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.048 * scale_bulk, "rv": 0.023 * scale_bulk},
    ]
    gaunt_body = loft_stations(f"{prefix}_GauntletHand", g_cuff_st, segs=16, mat=mat_armor)
    add_modifiers(gaunt_body, mirror_x=True, bevel_width=0.0022, subsurf=1)
    parts.append(gaunt_body)

    # Raised knuckle bar across dorsal hand (+Z)
    knuck_st = [
        {"center": (palm_end_x - 0.005, -0.046 * scale_bulk, arm_z + 0.020 * scale_bulk), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.011, "rv": 0.009},
        {"center": (palm_end_x - 0.005, 0.0, arm_z + 0.023 * scale_bulk), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.013, "rv": 0.011},
        {"center": (palm_end_x - 0.005, 0.040 * scale_bulk, arm_z + 0.019 * scale_bulk), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.011, "rv": 0.009},
    ]
    knuck = loft_stations(f"{prefix}_GauntletKnuckle", knuck_st, segs=10, mat=mat_trim if not gothic_spiked else mat_armor)
    add_modifiers(knuck, mirror_x=True, bevel_width=0.0018, subsurf=1)
    parts.append(knuck)

    # 6. Four Articulated Armored Fingers + Thumb (clean horizontal T-Pose for Mixamo!)
    finger_specs = [
        ("Index", -0.033, 0.94, 0.0105),
        ("Middle", -0.011, 1.00, 0.0110),
        ("Ring", 0.011, 0.95, 0.0105),
        ("Pinky", 0.031, 0.80, 0.0092),
    ]
    f_span = tip_x - palm_end_x
    for fname, fy_off, flen_mul, frad in finger_specs:
        fy = fy_off * scale_bulk
        fl = f_span * flen_mul
        r0 = frad * scale_bulk
        tip_rad = (0.0032 if gothic_spiked else 0.0068) * scale_bulk
        fst = [
            {"center": (palm_end_x - 0.004, fy, arm_z - 0.001), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": r0, "rv": r0 * 0.95},
            {"center": (palm_end_x + fl * 0.45, fy, arm_z - 0.004), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": r0 * 0.92, "rv": r0 * 0.88},
            {"center": (palm_end_x + fl * 0.80, fy, arm_z - 0.008), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": r0 * 0.78, "rv": r0 * 0.75},
            {"center": (palm_end_x + fl, fy, arm_z - 0.012), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": tip_rad, "rv": tip_rad},
        ]
        f_obj = loft_stations(f"{prefix}_Finger_{fname}", fst, segs=10, mat=mat_armor)
        add_modifiers(f_obj, mirror_x=True, bevel_width=0.0012, subsurf=1)
        parts.append(f_obj)

    # Articulated Thumb pointing forward-outward (-Y, +X)
    th_r = 0.012 * scale_bulk
    thumb_st = [
        {"center": (wrist_x + 0.036, -0.034 * scale_bulk, arm_z - 0.008), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": th_r, "rv": th_r},
        {"center": (wrist_x + 0.068, -0.058 * scale_bulk, arm_z - 0.013), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": th_r * 0.88, "rv": th_r * 0.86},
        {"center": (wrist_x + 0.096, -0.072 * scale_bulk, arm_z - 0.017), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": th_r * 0.55, "rv": th_r * 0.55},
    ]
    thumb = loft_stations(f"{prefix}_Thumb", thumb_st, segs=10, mat=mat_armor)
    add_modifiers(thumb, mirror_x=True, bevel_width=0.0012, subsurf=1)
    parts.append(thumb)

    return parts


def build_layered_pauldron(
    prefix,
    shoulder_x,
    shoulder_z,
    scale_bulk,
    mat_armor,
    mat_trim,
    flared_gothic=False,
):
    """Build full rounded spherical-dome 3-lame medieval shoulder pauldron (+ gold ribs or Gothic spikes)."""
    parts = []
    cx_base = shoulder_x - 0.032 * scale_bulk
    cz_base = shoulder_z - 0.036 * scale_bulk

    for lame_idx in range(3):
        # Overlapping spherical-dome cups stepping smoothly from collar/clavicle over the deltoid
        phi0 = (0.10 + lame_idx * 0.21) * (math.pi * 0.5)
        phi1 = (0.46 + lame_idx * 0.21) * (math.pi * 0.5)  # max 0.88 * pi/2 -> never folds under
        r_dome = (0.136 - 0.005 * lame_idx) * scale_bulk
        cx = cx_base + (0.014 * lame_idx) * scale_bulk
        cz = cz_base - (0.006 * lame_idx) * scale_bulk

        def eval_lame(u, v, p0=phi0, p1=phi1, rd=r_dome, x0=cx, z0=cz):
            ang = (u - 0.5) * math.pi * 1.28
            phi = p0 + (p1 - p0) * v
            flare = (0.020 * (v ** 1.6) if flared_gothic else 0.006 * (v ** 1.8)) * scale_bulk
            xx = x0 + math.sin(phi) * (rd * 1.22) + flare * 0.5
            radial = rd * (0.76 + 0.26 * math.sin(phi))
            yy = math.sin(ang) * radial
            zz = z0 + math.cos(phi) * (0.55 + 0.45 * math.cos(ang)) * (rd * 1.02) + flare
            return (xx, yy, zz)

        p_lame = build_curved_armor_shell(
            f"{prefix}_PauldronLame_{lame_idx}",
            16,
            7,
            eval_lame,
            mat=mat_armor,
            thickness=0.007,
            bevel=0.0022,
            subsurf=1,
            mirror_x=True,
        )
        parts.append(p_lame)

        # Raised rolled rim / gold band along lower edge of each pauldron lame
        def eval_rim(u, v, p0=phi0, p1=phi1, rd=r_dome, x0=cx, z0=cz):
            ang = (u - 0.5) * math.pi * 1.28
            vv = 0.86 + v * 0.14
            phi = p0 + (p1 - p0) * vv
            flare = (0.021 if flared_gothic else 0.007) * scale_bulk
            rd_rim = rd + 0.003 * scale_bulk
            xx = x0 + math.sin(phi) * (rd_rim * 1.22) + flare * 0.5
            radial = rd_rim * (0.76 + 0.26 * math.sin(phi))
            yy = math.sin(ang) * radial
            zz = z0 + math.cos(phi) * (0.55 + 0.45 * math.cos(ang)) * (rd_rim * 1.02) + flare
            return (xx, yy, zz)

        rim = build_curved_armor_shell(
            f"{prefix}_PauldronRim_{lame_idx}",
            16,
            3,
            eval_rim,
            mat=mat_trim,
            thickness=0.0045,
            bevel=0.0015,
            subsurf=1,
            mirror_x=True,
        )
        parts.append(rim)

    if flared_gothic:
        # Raised Gothic dorsal blade ridge + 3 menacing shoulder spikes emerging from dome crests
        spike_specs = [
            (cx_base + 0.048 * scale_bulk, -0.012, cz_base + 0.125 * scale_bulk, 0.095, 0.20),
            (cx_base + 0.102 * scale_bulk, 0.000, cz_base + 0.105 * scale_bulk, 0.115, 0.44),
            (cx_base + 0.150 * scale_bulk, 0.010, cz_base + 0.072 * scale_bulk, 0.088, 0.65),
        ]
        for s_i, (sx, sy, sz, slen, tilt_x) in enumerate(spike_specs):
            dir_v = Vector((math.sin(tilt_x), sy * 1.5, math.cos(tilt_x))).normalized()
            p0 = Vector((sx, sy, sz - 0.01))
            p1 = p0 + dir_v * (slen * 0.45)
            p2 = p0 + dir_v * slen
            sp_st = [
                {"center": p0, "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.015, "rv": 0.022},
                {"center": p1, "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.008, "rv": 0.013},
                {"center": p2, "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.0018, "rv": 0.0022},
            ]
            sp = loft_stations(f"{prefix}_PauldronSpike_{s_i}", sp_st, segs=8, mat=mat_armor)
            add_modifiers(sp, mirror_x=True, bevel_width=0.0012, subsurf=1)
            parts.append(sp)

    return parts


def build_sculpted_cape(
    name,
    shoulder_z,
    hem_z,
    top_half_w,
    bot_half_w,
    y_back_top,
    y_back_bot,
    mat_outer,
    mat_inner,
    fringe_tabs=15,
    tattered=False,
):
    """
    Build a sculpted draped medieval cloak with organic vertical cloth pleats, physical thickness,
    clean [0,1] planar UVs on the outer back (for crisp 8-point gold star & border alignment),
    separate inner lining material, and sculpted bottom fringe or battle-tattered notches.
    """
    nu = fringe_tabs * 2  # 2 columns per fringe tab / notch
    nv = 30
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    front_grid = []
    back_grid = []
    thickness = 0.0075

    for iv in range(nv + 1):
        v = iv / float(nv)  # 0 at top shoulders -> 1 at bottom hem
        row_out = []
        row_in = []
        half_w = top_half_w + (bot_half_w - top_half_w) * (v ** 0.92)
        zz_base = shoulder_z - (shoulder_z - hem_z) * v

        # Natural S-curve drape clearing upper backplate cleanly and hanging behind legs
        shoulder_arch = math.sin(min(v / 0.36, 1.0) * math.pi)
        yy_base = y_back_top + (y_back_bot - y_back_top) * (v ** 1.02) + 0.032 * shoulder_arch

        for iu in range(nu + 1):
            u = iu / float(nu)
            un = (u - 0.5) * 2.0  # [-1, +1]
            xx = un * half_w

            # Multi-harmonic vertical drapery pleats growing from shoulders toward hem
            pleat_env = (v ** 1.25)
            pleat = (
                0.022 * math.sin(un * math.pi * 4.5)
                + 0.011 * math.cos(un * math.pi * 9.0 + 0.5)
                + 0.005 * math.sin(un * math.pi * 15.0)
            ) * pleat_env

            # Wrap edges slightly forward around shoulders at top & subtle cup along sides
            edge_wrap = (un * un) * (0.068 * (1.0 - v * 0.65))
            yy = yy_base + pleat - edge_wrap

            # Bottom hem fringe tabs (Player) or ragged battle-tattered notches (Enemy)
            dz_hem = 0.0
            if v > 0.88:
                hem_t = (v - 0.88) / 0.12
                if tattered:
                    jag = abs(math.sin(u * math.pi * 7.0 + 0.4)) * 0.055 + 0.030 * math.cos(u * math.pi * 13.0)
                    dz_hem = jag * hem_t
                else:
                    # Crisp medieval square/scalloped fringe tabs along bottom edge
                    tab_phase = math.cos(u * fringe_tabs * 2.0 * math.pi)
                    dz_hem = 0.016 * (0.5 - 0.5 * tab_phase) * hem_t

            zz = zz_base + dz_hem - (un * un) * 0.018 * (1.0 - v)

            v_out = bm.verts.new((xx, yy, zz))
            v_in = bm.verts.new((xx * 0.992, yy - thickness, zz))
            row_out.append(v_out)
            row_in.append(v_in)

        front_grid.append(row_out)
        back_grid.append(row_in)

    # Outer faces (+Y facing viewer behind knight) -> material slot 0 (mat_outer with star emblem)
    for iv in range(nv):
        for iu in range(nu):
            v00 = front_grid[iv][iu]
            v10 = front_grid[iv][iu + 1]
            v11 = front_grid[iv + 1][iu + 1]
            v01 = front_grid[iv + 1][iu]
            f = bm.faces.new((v01, v11, v10, v00))
            f.material_index = 0
            uvs = [
                (iu / nu, 1.0 - (iv + 1) / nv),
                ((iu + 1) / nu, 1.0 - (iv + 1) / nv),
                ((iu + 1) / nu, 1.0 - iv / nv),
                (iu / nu, 1.0 - iv / nv),
            ]
            for loop, uv in zip(f.loops, uvs):
                loop[uv_layer].uv = uv

    # Inner lining faces (-Y facing knight's back) -> material slot 1 (mat_inner plain woven cloth)
    for iv in range(nv):
        for iu in range(nu):
            v00 = back_grid[iv][iu]
            v10 = back_grid[iv][iu + 1]
            v11 = back_grid[iv + 1][iu + 1]
            v01 = back_grid[iv + 1][iu]
            f = bm.faces.new((v00, v10, v11, v01))
            f.material_index = 1
            uvs = [
                (iu / nu, 1.0 - iv / nv),
                ((iu + 1) / nu, 1.0 - iv / nv),
                ((iu + 1) / nu, 1.0 - (iv + 1) / nv),
                (iu / nu, 1.0 - (iv + 1) / nv),
            ]
            for loop, uv in zip(f.loops, uvs):
                loop[uv_layer].uv = uv

    # Stitch boundary rim (top, bottom, left, right) cleanly so mesh is manifold
    for iu in range(nu):
        # Top seam
        f_top = bm.faces.new((front_grid[0][iu], front_grid[0][iu + 1], back_grid[0][iu + 1], back_grid[0][iu]))
        f_top.material_index = 1
        for lp in f_top.loops:
            lp[uv_layer].uv = (0.5, 0.95)
        # Bottom fringe seam
        f_bot = bm.faces.new((back_grid[nv][iu], back_grid[nv][iu + 1], front_grid[nv][iu + 1], front_grid[nv][iu]))
        f_bot.material_index = 0
        for lp in f_bot.loops:
            lp[uv_layer].uv = (0.5, 0.062)

    for iv in range(nv):
        # Left seam
        f_l = bm.faces.new((back_grid[iv][0], back_grid[iv + 1][0], front_grid[iv + 1][0], front_grid[iv][0]))
        f_l.material_index = 0
        for lp in f_l.loops:
            lp[uv_layer].uv = (0.048, 0.5)
        # Right seam
        f_r = bm.faces.new((front_grid[iv][nu], front_grid[iv + 1][nu], back_grid[iv + 1][nu], back_grid[iv][nu]))
        f_r.material_index = 0
        for lp in f_r.loops:
            lp[uv_layer].uv = (0.952, 0.5)

    cape_obj = new_mesh_object(name, bm, mat=[mat_outer, mat_inner])
    add_modifiers(cape_obj, subsurf=1)
    return cape_obj


def finalize_and_join_parts(asset_name, parts, skip_uv_objs=None, ground_to_zero=False):
    """
    UV-unwrap each part cleanly (preserving custom analytical UVs on skip_uv_objs),
    apply all modifiers, join into one clean unified mesh object, and freeze transforms.
    """
    skip_set = set(skip_uv_objs or [])
    for p in parts:
        apply_all_modifiers_and_transforms(p)
        if p not in skip_set:
            uv_smart_project(p, island_margin=0.014)
        # Tag cape & feather plume vertices BEFORE join for 100% exact cloth/plume bone skinning
        if p.name.endswith(("HeraldicCape", "TatteredCloak")):
            vg = p.vertex_groups.new(name="_TAG_CAPE")
            vg.add([v.index for v in p.data.vertices], 1.0, "REPLACE")
        elif "PlumeFrond" in p.name:
            vg = p.vertex_groups.new(name="_TAG_PLUME")
            vg.add([v.index for v in p.data.vertices], 1.0, "REPLACE")

    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()

    joined = bpy.context.active_object
    joined.name = asset_name
    joined.data.name = f"{asset_name}_Mesh"

    if ground_to_zero:
        min_z = min(v.co.z for v in joined.data.vertices)
        if abs(min_z) > 1e-5:
            for v in joined.data.vertices:
                v.co.z -= min_z
            joined.data.update()

    # Triangulate ONLY polygons with >4 vertices so FBX tangent space exports with 0 warnings
    tri_mod = joined.modifiers.new("CleanNgons", "TRIANGULATE")
    tri_mod.min_vertices = 5
    tri_mod.ngon_method = "BEAUTY"
    activate_only(joined)
    bpy.ops.object.modifier_apply(modifier=tri_mod.name)

    shade_smooth_safe(joined)
    activate_only(joined)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return joined


# ---------------------------------------------------------------------------
# ASSET 1: PLAYER_KNIGHT (~1.85m, T-POSE FACING -Y)
# ---------------------------------------------------------------------------
def build_player_knight(mats):
    print("[2/5] Sculpting Asset 1/4: Player_Knight (~1.85m Heroic T-Pose)...")
    m_steel = mats["SilverBattleSteel"]
    m_gold = mats["RoyalGoldTrim"]
    m_cape = mats["TealHeraldicCape"]
    m_teal = mats["TealPlumeAndCloth"]
    m_leather = mats["WornDarkLeather"]
    m_dark = mats["BlackenedForgedIron"]

    parts = []
    skip_uv = []

    # 1. Legs, Greaves, Winged Knee Cops, Cuisses & Grounded Sabatons
    parts.extend(
        build_armored_sabaton_and_leg(
            "PK",
            hip_x=0.112,
            ankle_x=0.128,
            knee_z=0.505,
            hip_z=0.955,
            scale_bulk=1.00,
            mat_armor=m_steel,
            mat_trim=m_gold,
            mat_leather=m_leather,
            spiked_knee=False,
        )
    )

    # 2. Padded Pelvis / Groin Mail Core (clean Mixamo hip separation)
    pelvis_st = [
        {"center": (0.0, 0.005, 0.885), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.128, "rv": 0.104},
        {"center": (0.0, 0.004, 0.945), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.156, "rv": 0.118},
        {"center": (0.0, 0.002, 1.035), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.154, "rv": 0.116},
    ]
    pelvis = loft_stations("PK_PelvisCore", pelvis_st, segs=20, mat=m_leather)
    add_modifiers(pelvis, subsurf=1)
    parts.append(pelvis)

    # 3. Pleated Emerald-Teal Surcoat Skirt under Waist Belt
    def skirt_profile(theta, s_idx, _extra):
        pleat = 1.0 + (0.045 if s_idx > 0 else 0.01) * math.sin(theta * 14.0)
        return pleat, pleat, 0.0, 0.0

    skirt_st = [
        {"center": (0.0, 0.004, 1.035), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.160, "rv": 0.124},
        {"center": (0.0, 0.005, 0.935), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.194, "rv": 0.148},
        {"center": (0.0, 0.006, 0.840), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.218, "rv": 0.165},
    ]
    skirt = loft_stations("PK_TealSkirt", skirt_st, segs=28, cap_start=False, cap_end=False, mat=m_teal, profile_fn=skirt_profile)
    add_modifiers(skirt, solidify=0.006, bevel_width=0.002, subsurf=1)
    parts.append(skirt)

    # 4. Segmented Multi-Lame Hip Tassets (3 overlapping curved plaques per outer-front hip, revealing teal skirt center)
    for t_i in range(3):
        z_hi = 1.025 - t_i * 0.056
        z_lo = z_hi - 0.064

        def eval_tasset(u, v, zh=z_hi, zl=z_lo, li=t_i):
            ang = (0.10 + u * 0.56) * math.pi
            zz = zh + (zl - zh) * v
            flare = 1.0 + 0.07 * li + 0.06 * v
            rx = 0.174 * flare
            ry = 0.140 * flare
            xx = math.sin(ang) * rx + 0.014
            yy = -math.cos(ang) * ry
            return (xx, yy, zz)

        tasset = build_curved_armor_shell(
            f"PK_Tasset_{t_i}", 10, 4, eval_tasset,
            mat=m_steel, thickness=0.006, bevel=0.002, subsurf=1, mirror_x=True
        )
        parts.append(tasset)

    # 5. Contoured Peascod Cuirass (Breastplate + Backplate + Fauld + Gold Collar Trim)
    cuirass_spec = [
        (0.990, 0.178, 0.138, 0.012, 0.008),  # Flared lower fauld lame
        (1.035, 0.162, 0.126, 0.014, 0.008),  # Waist cinch
        (1.095, 0.158, 0.124, 0.018, 0.010),  # Narrow athletic waist
        (1.190, 0.184, 0.142, 0.024, 0.012),  # Lower ribs
        (1.300, 0.214, 0.160, 0.028, 0.015),  # Mid chest
        (1.395, 0.224, 0.164, 0.025, 0.016),  # Broad pectoral chest
        (1.475, 0.196, 0.142, 0.016, 0.012),  # Upper chest / clavicle
        (1.520, 0.138, 0.114, 0.008, 0.006),  # Neck collar entry
    ]
    cuirass_st = []
    for zz, ru, rv, keel, bsw in cuirass_spec:
        cuirass_st.append({
            "center": (0.0, 0.004, zz),
            "u_axis": (1, 0, 0),
            "v_axis": (0, 1, 0),
            "ru": ru,
            "rv": rv,
            "extra": {"keel": keel, "back_swell": bsw},
        })
    cuirass = loft_stations("PK_Cuirass", cuirass_st, segs=24, mat=m_steel, profile_fn=peascod_torso_profile)
    add_modifiers(cuirass, bevel_width=0.0035, bevel_segs=2, subsurf=1)
    parts.append(cuirass)

    #Layered Steel Neck Gorget + Gold Trim Collar
    gorget_st = [
        {"center": (0.0, 0.002, 1.505), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.144, "rv": 0.120},
        {"center": (0.0, 0.000, 1.555), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.104, "rv": 0.102},
        {"center": (0.0, -0.002, 1.605), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.088, "rv": 0.090},
    ]
    gorget = loft_stations("PK_Gorget", gorget_st, segs=20, mat=m_steel)
    add_modifiers(gorget, bevel_width=0.0025, subsurf=1)
    parts.append(gorget)

    collar_trim_st = [
        {"center": (0.0, 0.002, 1.498), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.148, "rv": 0.124},
        {"center": (0.0, 0.002, 1.514), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.142, "rv": 0.119},
    ]
    collar_trim = loft_stations("PK_CollarGoldTrim", collar_trim_st, segs=20, mat=m_gold)
    add_modifiers(collar_trim, bevel_width=0.0018, subsurf=1)
    parts.append(collar_trim)

    # 6. Leather Waist Belt & Ornate Gold Buckle + Hanging Strap Tongue
    belt_st = [
        {"center": (0.0, 0.004, 1.028), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.169, "rv": 0.135},
        {"center": (0.0, 0.004, 1.074), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.167, "rv": 0.133},
    ]
    belt = loft_stations("PK_WaistBelt", belt_st, segs=24, mat=m_leather)
    add_modifiers(belt, bevel_width=0.003, subsurf=1)
    parts.append(belt)

    # Gold Belt Buckle Frame on -Y front
    bm_bk = bmesh.new()
    bmesh.ops.create_cube(bm_bk, size=1.0)
    for v in bm_bk.verts:
        v.co.x *= 0.064
        v.co.y *= 0.018
        v.co.z *= 0.060
        v.co += Vector((0.0, -0.140, 1.051))
    buckle = new_mesh_object("PK_GoldBuckle", bm_bk, mat=m_gold)
    add_modifiers(buckle, bevel_width=0.004, bevel_segs=2, subsurf=1)
    parts.append(buckle)

    # Hanging leather belt tongue
    tongue_st = [
        {"center": (0.020, -0.142, 1.032), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.018, "rv": 0.006},
        {"center": (0.022, -0.148, 0.945), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.017, "rv": 0.005},
        {"center": (0.023, -0.146, 0.895), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.009, "rv": 0.004},
    ]
    tongue = loft_stations("PK_BeltTongue", tongue_st, segs=10, mat=m_leather)
    add_modifiers(tongue, bevel_width=0.0015, subsurf=1)
    parts.append(tongue)

    # 7. Horizontal T-Pose Arms, Articulated Gauntlets & 3-Lame Curved Pauldrons
    parts.extend(
        build_tpose_arm_and_gauntlet(
            "PK",
            shoulder_x=0.225,
            arm_z=1.445,
            arm_len=0.685,
            scale_bulk=1.00,
            mat_armor=m_steel,
            mat_trim=m_gold,
            mat_leather=m_leather,
            gothic_spiked=False,
        )
    )
    parts.extend(
        build_layered_pauldron(
            "PK",
            shoulder_x=0.225,
            shoulder_z=1.455,
            scale_bulk=1.00,
            mat_armor=m_steel,
            mat_trim=m_gold,
            flared_gothic=False,
        )
    )

    # 8. Domed Medieval Sallet / Close-Helm with Curved Visor Slit, Gold Trim & Flowing Teal Plume
    # Inner dark visor eye-void core so ocular slit has crisp dark depth
    head_core_st = [
        {"center": (0.0, -0.008, 1.600), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.084, "rv": 0.092},
        {"center": (0.0, -0.012, 1.715), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.094, "rv": 0.110},
        {"center": (0.0, -0.006, 1.805), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.080, "rv": 0.096},
    ]
    head_core = loft_stations("PK_VisorShadowCore", head_core_st, segs=18, mat=m_dark)
    add_modifiers(head_core, subsurf=1)
    parts.append(head_core)

    # Main Cranial Helmet Bowl + Swept-Back Flared Neck Guard (Sallet tail on +Y)
    def helm_bowl_profile(theta, s_idx, extra):
        st_sin = math.sin(theta)
        ct = math.cos(theta)
        tail = extra.get("tail", 0.0)
        comb = extra.get("comb", 0.0)
        dv = 0.0
        dz_scale = 1.0
        if st_sin > 0.0 and tail > 0.0:
            # Flared swept-back lobster-tail neck guard on +Y
            dv += tail * (st_sin ** 1.4)
        if comb > 0.0:
            # Raised central medial crest along top-back
            ridge = (1.0 - min(abs(ct) / 0.24, 1.0)) ** 1.8
            dv += comb * ridge * (0.4 if st_sin > 0 else -0.4)
        return 1.0, dz_scale, 0.0, dv

    helm_spec = [
        (1.585, 0.112, 0.128, 0.042, 0.000),  # Flared lower neck guard rim
        (1.630, 0.105, 0.118, 0.022, 0.004),  # Nape cinch
        (1.695, 0.109, 0.124, 0.006, 0.008),  # Mid skull / brow line
        (1.765, 0.104, 0.120, 0.002, 0.012),  # Upper cranium
        (1.822, 0.078, 0.094, 0.000, 0.015),  # Crown dome
        (1.850, 0.028, 0.045, 0.000, 0.010),  # Apex comb (~1.85m!)
    ]
    helm_st = []
    for zz, ru, rv, tail, comb in helm_spec:
        helm_st.append({
            "center": (0.0, 0.004, zz),
            "u_axis": (1, 0, 0),
            "v_axis": (0, 1, 0),
            "ru": ru,
            "rv": rv,
            "extra": {"tail": tail, "comb": comb},
        })
    helm_bowl = loft_stations("PK_HelmBowl", helm_st, segs=24, cap_start=False, cap_end=True, mat=m_steel, profile_fn=helm_bowl_profile)
    add_modifiers(helm_bowl, solidify=0.006, bevel_width=0.0025, subsurf=1)
    parts.append(helm_bowl)

    # Raised Gold Medial Crest & Gold Rim Band on Helmet
    def eval_helm_comb(u, v):
        ang = (-0.42 + v * 1.15) * math.pi * 0.5  # front brow -> top crown -> back nape
        xw = (u - 0.5) * 0.020
        yy = 0.004 + math.sin(ang) * 0.124
        zz = 1.695 + math.cos(ang) * 0.162
        return (xw, yy, zz)

    h_comb = build_curved_armor_shell(
        "PK_HelmGoldComb", 4, 14, eval_helm_comb, mat=m_gold, thickness=0.008, bevel=0.002, subsurf=1
    )
    parts.append(h_comb)

    helm_band_st = [
        {"center": (0.0, 0.012, 1.582), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.116, "rv": 0.146},
        {"center": (0.0, 0.010, 1.596), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.113, "rv": 0.140},
    ]
    helm_band = loft_stations("PK_HelmGoldBand", helm_band_st, segs=24, cap_start=False, cap_end=False, mat=m_gold)
    add_modifiers(helm_band, solidify=0.005, bevel_width=0.0015, subsurf=1)
    parts.append(helm_band)

    # Upper Brow Visor Plate & Lower Bevor/Visor Plate separated by crisp Ocular Slit at Z=1.724
    def eval_upper_visor(u, v):
        ang = (u - 0.5) * math.pi * 0.88
        prow = (1.0 - abs(u - 0.5) * 2.0) ** 1.35 * 0.022
        xx = math.sin(ang) * 0.112
        yy = -math.cos(ang) * 0.126 - prow * (1.0 - v * 0.5)
        zz = 1.730 + v * 0.040 - (1.0 - math.cos(ang)) * 0.010
        return (xx, yy, zz)

    u_visor = build_curved_armor_shell(
        "PK_VisorUpper", 16, 5, eval_upper_visor, mat=m_steel, thickness=0.007, bevel=0.002, subsurf=1
    )
    parts.append(u_visor)

    def eval_lower_visor(u, v):
        ang = (u - 0.5) * math.pi * 0.92
        prow = (1.0 - abs(u - 0.5) * 2.0) ** 1.35 * (0.032 * (1.0 - abs(v - 0.65)))
        taper = 0.86 + 0.16 * v
        xx = math.sin(ang) * 0.112 * taper
        yy = -math.cos(ang) * 0.124 * taper - prow
        zz = 1.608 + v * 0.109  # tops out at 1.717 -> crisp 7mm visor eye slit below 1.730!
        return (xx, yy, zz)

    l_visor = build_curved_armor_shell(
        "PK_VisorLower", 16, 7, eval_lower_visor, mat=m_steel, thickness=0.007, bevel=0.002, subsurf=1
    )
    parts.append(l_visor)

    # Gold Visor Hinge Rosettes on temples + Gold Brow Accent
    def eval_visor_trim(u, v):
        ang = (u - 0.5) * math.pi * 0.88
        prow = (1.0 - abs(u - 0.5) * 2.0) ** 1.35 * 0.023
        xx = math.sin(ang) * 0.114
        yy = -math.cos(ang) * 0.128 - prow
        zz = 1.728 + v * 0.009
        return (xx, yy, zz)

    v_trim = build_curved_armor_shell(
        "PK_VisorGoldTrim", 16, 2, eval_visor_trim, mat=m_gold, thickness=0.005, bevel=0.0015, subsurf=1
    )
    parts.append(v_trim)

    # Layered Flowing Teal Feather Plume arcing from Gold Plume Socket on Helmet Crown
    socket_st = [
        {"center": (0.0, 0.040, 1.832), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.016, "rv": 0.018},
        {"center": (0.0, 0.062, 1.862), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.020, "rv": 0.022},
    ]
    p_socket = loft_stations("PK_PlumeSocket", socket_st, segs=12, mat=m_gold)
    add_modifiers(p_socket, bevel_width=0.002, subsurf=1)
    parts.append(p_socket)

    plume_fronds = [
        (0.000, 0.00, 1.04, 0.045),
        (-0.028, -0.18, 0.96, 0.038),
        (0.028, 0.18, 0.96, 0.038),
        (-0.052, -0.32, 0.84, 0.032),
        (0.052, 0.32, 0.84, 0.032),
    ]
    for f_idx, (fx_off, f_fan, f_len, f_w) in enumerate(plume_fronds):
        def eval_feather(u, v, xo=fx_off, fan=f_fan, ln=f_len, fw=f_w):
            width_env = math.sin(min(max(v, 0.03), 0.98) * math.pi) ** 0.70 * fw
            un = (u - 0.5) * 2.0
            quill_camber = (1.0 - un * un) * 0.010
            xx = xo + fan * (v ** 1.15) * 0.12 + un * width_env
            yy = 0.048 + (v ** 0.90) * 0.275 * ln
            arch_z = math.sin(v * math.pi * 0.68) * 0.088 - (v ** 1.72) * 0.255 * ln
            zz = 1.858 + arch_z + quill_camber
            return (xx, yy, zz)

        frond = build_curved_armor_shell(
            f"PK_PlumeFrond_{f_idx}", 8, 16, eval_feather,
            mat=m_teal, thickness=0.005, bevel=0.0015, subsurf=1
        )
        parts.append(frond)

    # 9. Draped Emerald-Teal Heraldic Cape + Shoulder Mantle + Ornate Gold Cloak Clasps
    cape = build_sculpted_cape(
        "PK_HeraldicCape",
        shoulder_z=1.505,
        hem_z=0.535,
        top_half_w=0.228,
        bot_half_w=0.360,
        y_back_top=0.178,
        y_back_bot=0.258,
        mat_outer=m_cape,
        mat_inner=m_teal,
        fringe_tabs=15,
        tattered=False,
    )
    parts.append(cape)
    skip_uv.append(cape)  # Preserve exact [0,1] heraldic emblem UVs!

    # Draped shoulder mantle collar connecting front clasps over shoulders to back cape
    def eval_mantle(u, v):
        # u from front clasp (-Y) over shoulder top (+Z) to back cape (+Y)
        ang = (-0.28 + u * 1.28) * math.pi * 0.5
        xx = 0.138 + v * 0.082
        yy = math.sin(ang) * (0.146 + 0.012 * v)
        zz = 1.488 + math.cos(ang) * 0.044 - v * 0.010
        return (xx, yy, zz)

    mantle = build_curved_armor_shell(
        "PK_CapeMantle", 12, 5, eval_mantle, mat=m_teal, thickness=0.008, bevel=0.002, subsurf=1, mirror_x=True
    )
    parts.append(mantle)

    # Ornate Gold Circular Cloak Clasps on front upper chest
    clasp_st = [
        {"center": (0.150, -0.138, 1.468), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.026, "rv": 0.026},
        {"center": (0.150, -0.150, 1.468), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.022, "rv": 0.022},
        {"center": (0.150, -0.155, 1.468), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.010, "rv": 0.010},
    ]
    clasp = loft_stations("PK_GoldClasp", clasp_st, segs=16, mat=m_gold)
    add_modifiers(clasp, mirror_x=True, bevel_width=0.002, subsurf=1)
    parts.append(clasp)

    return finalize_and_join_parts("Player_Knight", parts, skip_uv_objs=skip_uv, ground_to_zero=True)


# ---------------------------------------------------------------------------
# ASSET 2: ENEMY_HORNED_KNIGHT (~2.00m BODY/HELM + SWEEPING BULL/DEMON HORNS)
# ---------------------------------------------------------------------------
def build_enemy_horned_knight(mats):
    print("[3/5] Sculpting Asset 2/4: Enemy_Horned_Knight (~2.00m Juggernaut T-Pose)...")
    m_iron = mats["BlackenedForgedIron"]
    m_steel = mats["SilverBattleSteel"]
    m_crimson = mats["CrimsonBattleCloth"]
    m_horn = mats["DarkBullHorn"]
    m_leather = mats["WornDarkLeather"]

    parts = []
    skip_uv = []

    # 1. Heavy Juggernaut Legs, Fluted Greaves, Spiked Knee Poleyns & Grounded Sabatons
    parts.extend(
        build_armored_sabaton_and_leg(
            "EK",
            hip_x=0.132,
            ankle_x=0.150,
            knee_z=0.545,
            hip_z=1.035,
            scale_bulk=1.18,
            mat_armor=m_iron,
            mat_trim=m_steel,
            mat_leather=m_leather,
            spiked_knee=True,
        )
    )

    # 2. Heavy Pelvis Core & Crimson Battle Tabard / Surcoat Skirt
    pelvis_st = [
        {"center": (0.0, 0.006, 0.955), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.150, "rv": 0.122},
        {"center": (0.0, 0.004, 1.030), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.184, "rv": 0.140},
        {"center": (0.0, 0.002, 1.125), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.182, "rv": 0.138},
    ]
    pelvis = loft_stations("EK_PelvisCore", pelvis_st, segs=20, mat=m_leather)
    add_modifiers(pelvis, subsurf=1)
    parts.append(pelvis)

    # Crimson Battle Skirt + Hanging Front & Back Tabard Banners
    def crim_skirt_profile(theta, s_idx, _extra):
        pleat = 1.0 + (0.055 if s_idx > 0 else 0.015) * math.sin(theta * 12.0)
        return pleat, pleat, 0.0, 0.0

    cskirt_st = [
        {"center": (0.0, 0.004, 1.120), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.190, "rv": 0.148},
        {"center": (0.0, 0.005, 0.990), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.232, "rv": 0.175},
        {"center": (0.0, 0.006, 0.875), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.258, "rv": 0.192},
    ]
    cskirt = loft_stations("EK_CrimsonSkirt", cskirt_st, segs=28, cap_start=False, cap_end=False, mat=m_crimson, profile_fn=crim_skirt_profile)
    add_modifiers(cskirt, solidify=0.007, bevel_width=0.002, subsurf=1)
    parts.append(cskirt)

    # Front Crimson Tabard Flap hanging between legs down to knee level (clear of thigh gap)
    def eval_front_tabard(u, v):
        un = (u - 0.5) * 2.0
        half_w = 0.095 + 0.018 * v
        xx = un * half_w
        fold = 0.010 * math.sin(un * math.pi * 3.0) * v
        yy = -0.156 - 0.032 * (v ** 0.85) + fold
        notch = 0.035 * abs(un) if v > 0.88 else 0.0  # Pointed heraldic banner tip
        zz = 1.115 - v * 0.435 + notch
        return (xx, yy, zz)

    f_tabard = build_curved_armor_shell(
        "EK_FrontTabard", 10, 14, eval_front_tabard, mat=m_crimson, thickness=0.007, bevel=0.002, subsurf=1
    )
    parts.append(f_tabard)

    # Heavy Angular Gothic Hip Tassets (3 ridged dark-iron plaques per outer hip, framing front tabard)
    for t_i in range(3):
        z_hi = 1.115 - t_i * 0.064
        z_lo = z_hi - 0.072

        def eval_ek_tasset(u, v, zh=z_hi, zl=z_lo, li=t_i):
            ang = (0.14 + u * 0.56) * math.pi
            zz = zh + (zl - zh) * v
            flare = 1.0 + 0.08 * li + 0.07 * v
            ridge = 0.012 * max(0.0, 1.0 - abs(u - 0.5) * 2.8)
            rx = 0.208 * flare + ridge
            ry = 0.168 * flare + ridge
            xx = math.sin(ang) * rx + 0.018
            yy = -math.cos(ang) * ry
            return (xx, yy, zz)

        tasset = build_curved_armor_shell(
            f"EK_Tasset_{t_i}", 10, 4, eval_ek_tasset,
            mat=m_iron, thickness=0.008, bevel=0.0025, subsurf=1, mirror_x=True
        )
        parts.append(tasset)

    # 3. Broad Fluted Blackened-Steel Cuirass + Crimson Chest Surcoat Overlay
    ek_cuirass_spec = [
        (1.075, 0.208, 0.162, 0.016, 0.010, 0.004),
        (1.125, 0.190, 0.148, 0.018, 0.010, 0.005),
        (1.195, 0.188, 0.146, 0.022, 0.012, 0.006),
        (1.300, 0.222, 0.168, 0.028, 0.015, 0.007),
        (1.425, 0.258, 0.188, 0.032, 0.018, 0.008),
        (1.525, 0.270, 0.192, 0.028, 0.018, 0.006),
        (1.610, 0.232, 0.164, 0.018, 0.014, 0.003),
        (1.660, 0.160, 0.132, 0.008, 0.008, 0.000),
    ]
    ek_cuirass_st = []
    for zz, ru, rv, keel, bsw, flt in ek_cuirass_spec:
        ek_cuirass_st.append({
            "center": (0.0, 0.005, zz),
            "u_axis": (1, 0, 0),
            "v_axis": (0, 1, 0),
            "ru": ru,
            "rv": rv,
            "extra": {"keel": keel, "back_swell": bsw, "flute": flt},
        })
    ek_cuirass = loft_stations("EK_GothicCuirass", ek_cuirass_st, segs=24, mat=m_iron, profile_fn=peascod_torso_profile)
    add_modifiers(ek_cuirass, bevel_width=0.0038, bevel_segs=2, subsurf=1)
    parts.append(ek_cuirass)

    # Tailored Crimson Surcoat Chest Panel layered cleanly outside dark Gothic breastplate (zero clipping!)
    def eval_chest_surcoat(u, v):
        un = (u - 0.5) * 2.0
        v_neck = (1.0 - min(abs(un) * 2.2, 1.0)) * 0.055 * (v ** 2.0)
        zz = 1.125 + v * 0.425 - v_neck
        half_w = 0.118 + 0.032 * v
        xx = un * half_w
        chest_curve = math.sin(v * math.pi * 0.76) * 0.050
        keel = (1.0 - abs(un)) * 0.024
        pleat = 0.004 * math.sin(un * math.pi * 4.0) * (1.0 - v)
        yy = -0.174 - chest_curve - keel + (un * un) * 0.032 + pleat
        return (xx, yy, zz)

    c_surcoat = build_curved_armor_shell(
        "EK_ChestSurcoat", 10, 12, eval_chest_surcoat, mat=m_crimson, thickness=0.006, bevel=0.002, subsurf=1
    )
    parts.append(c_surcoat)

    # Heavy Blackened Gorget + Studded War-Belt & Iron Diamond Shield Buckle
    ek_gorget_st = [
        {"center": (0.0, 0.002, 1.645), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.166, "rv": 0.138},
        {"center": (0.0, 0.000, 1.700), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.118, "rv": 0.114},
        {"center": (0.0, -0.002, 1.748), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.098, "rv": 0.100},
    ]
    ek_gorget = loft_stations("EK_Gorget", ek_gorget_st, segs=20, mat=m_iron)
    add_modifiers(ek_gorget, bevel_width=0.0028, subsurf=1)
    parts.append(ek_gorget)

    ek_belt_st = [
        {"center": (0.0, 0.004, 1.110), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.198, "rv": 0.158},
        {"center": (0.0, 0.004, 1.168), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.196, "rv": 0.156},
    ]
    ek_belt = loft_stations("EK_WarBelt", ek_belt_st, segs=24, mat=m_leather)
    add_modifiers(ek_belt, bevel_width=0.0035, subsurf=1)
    parts.append(ek_belt)

    # Diamond Iron War-Buckle
    bm_ebk = bmesh.new()
    bmesh.ops.create_cube(bm_ebk, size=1.0)
    rot45 = Matrix.Rotation(math.radians(45.0), 4, "Y")
    bmesh.ops.transform(bm_ebk, matrix=rot45, verts=bm_ebk.verts)
    for v in bm_ebk.verts:
        v.co.x *= 0.062
        v.co.y *= 0.022
        v.co.z *= 0.062
        v.co += Vector((0.0, -0.165, 1.140))
    ek_buckle = new_mesh_object("EK_IronBuckle", bm_ebk, mat=m_steel)
    add_modifiers(ek_buckle, bevel_width=0.004, subsurf=1)
    parts.append(ek_buckle)

    # 4. Bulky Juggernaut T-Pose Arms, Clawed Gauntlets & Flared Spiked Gothic Pauldrons
    parts.extend(
        build_tpose_arm_and_gauntlet(
            "EK",
            shoulder_x=0.262,
            arm_z=1.575,
            arm_len=0.735,
            scale_bulk=1.18,
            mat_armor=m_iron,
            mat_trim=m_steel,
            mat_leather=m_leather,
            gothic_spiked=True,
        )
    )
    parts.extend(
        build_layered_pauldron(
            "EK",
            shoulder_x=0.262,
            shoulder_z=1.588,
            scale_bulk=1.18,
            mat_armor=m_iron,
            mat_trim=m_steel,
            flared_gothic=True,
        )
    )

    # 5. Menacing Skull-Barbute Helm (~2.00m Crown) + Two Sweeping Curved Black Bull/Demon Horns!
    # Inner pitch-dark skull face void
    ek_core_st = [
        {"center": (0.0, -0.008, 1.735), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.094, "rv": 0.102},
        {"center": (0.0, -0.014, 1.855), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.104, "rv": 0.118},
        {"center": (0.0, -0.006, 1.950), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.088, "rv": 0.104},
    ]
    ek_core = loft_stations("EK_SkullShadowCore", ek_core_st, segs=18, mat=m_horn)
    add_modifiers(ek_core, subsurf=1)
    parts.append(ek_core)

    # Main Barbute Helmet Cranial Shell (tops right at Z = 2.00m!)
    ek_helm_spec = [
        (1.720, 0.126, 0.142, 0.045, 0.000),
        (1.775, 0.118, 0.132, 0.020, 0.006),
        (1.848, 0.122, 0.138, 0.005, 0.012),
        (1.920, 0.114, 0.130, 0.000, 0.016),
        (1.972, 0.082, 0.100, 0.000, 0.018),
        (2.000, 0.030, 0.048, 0.000, 0.012),
    ]
    ek_helm_st = []
    for zz, ru, rv, tail, comb in ek_helm_spec:
        ek_helm_st.append({
            "center": (0.0, 0.006, zz),
            "u_axis": (1, 0, 0),
            "v_axis": (0, 1, 0),
            "ru": ru,
            "rv": rv,
            "extra": {"tail": tail, "comb": comb},
        })
    ek_helm = loft_stations("EK_BarbuteBowl", ek_helm_st, segs=24, cap_start=False, cap_end=True, mat=m_iron)
    add_modifiers(ek_helm, solidify=0.007, bevel_width=0.0028, subsurf=1)
    parts.append(ek_helm)

    # Silver-Worn Skull Faceplate Mask (fierce V-brow, angular cheekbones & nasal bridge, matching reference!)
    def eval_skull_brow(u, v):
        ang = (u - 0.5) * math.pi * 0.94
        un = abs(u - 0.5) * 2.0
        # Aggressive scowling V-brow dipping sharply at nasal center
        v_dip = (1.0 - un) ** 1.4 * 0.034
        ridge_prow = (1.0 - un) * 0.024
        xx = math.sin(ang) * 0.124
        yy = -math.cos(ang) * 0.138 - ridge_prow
        zz = (1.872 - v_dip) + v * 0.048
        return (xx, yy, zz)

    skull_brow = build_curved_armor_shell(
        "EK_SkullBrow", 18, 5, eval_skull_brow, mat=m_steel, thickness=0.008, bevel=0.0022, subsurf=1
    )
    parts.append(skull_brow)

    # Angular Skull Cheekbone & Jaw Mandible Plates (Mirrored X, leaving menacing orbital eye cutouts & barred mouth)
    def eval_skull_cheek(u, v):
        # u from nasal/mouth side (0.028) around cheek to temple (0.125)
        ang = (0.10 + u * 0.44) * math.pi
        cheek_flare = math.sin(v * math.pi) * 0.016
        xx = math.sin(ang) * (0.124 + cheek_flare)
        yy = -math.cos(ang) * (0.140 + cheek_flare)
        # Dip under orbital eye socket then sweep up at outer temple
        eye_cut = math.sin(u * math.pi * 0.85) * 0.024 * v
        zz = 1.738 + v * (0.112 - eye_cut)
        return (xx, yy, zz)

    skull_cheek = build_curved_armor_shell(
        "EK_SkullCheek", 10, 8, eval_skull_cheek, mat=m_steel, thickness=0.008, bevel=0.0022, subsurf=1, mirror_x=True
    )
    parts.append(skull_cheek)

    # Central Nasal Bridge + Vertical Skull-Teeth Face-Grate Bars
    nasal_st = [
        {"center": (0.0, -0.158, 1.855), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.015, "rv": 0.014},
        {"center": (0.0, -0.166, 1.812), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.019, "rv": 0.016},
        {"center": (0.0, -0.152, 1.790), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.010, "rv": 0.010},
    ]
    nasal = loft_stations("EK_SkullNasal", nasal_st, segs=8, mat=m_steel)
    add_modifiers(nasal, bevel_width=0.0018, subsurf=1)
    parts.append(nasal)

    for tooth_i, tx in enumerate((0.011, 0.031, 0.050)):
        ty = -math.sqrt(max(0.146 ** 2 - tx ** 2, 0.01))
        t_st = [
            {"center": (tx, ty - 0.006, 1.795), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.0065, "rv": 0.008},
            {"center": (tx, ty - 0.003, 1.740), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.0048, "rv": 0.007},
        ]
        tooth = loft_stations(f"EK_SkullTooth_{tooth_i}", t_st, segs=8, mat=m_steel)
        add_modifiers(tooth, mirror_x=True, bevel_width=0.001, subsurf=1)
        parts.append(tooth)

    # TWO LARGE CURVED BLACK BULL / DEMON HORNS sweeping outward, forward, and sharply upward!
    # Riveted Iron Horn Base Collar Sockets
    sock_st = [
        {"center": (0.105, -0.012, 1.900), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.044, "rv": 0.046},
        {"center": (0.136, -0.018, 1.912), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.040, "rv": 0.042},
    ]
    h_sock = loft_stations("EK_HornSocket", sock_st, segs=14, mat=m_iron)
    add_modifiers(h_sock, mirror_x=True, bevel_width=0.0025, subsurf=1)
    parts.append(h_sock)

    # 18-Station 3D Bezier-Swept Bull/Demon Horn
    p0 = Vector((0.118, -0.014, 1.905))
    p1 = Vector((0.265, -0.065, 1.925))
    p2 = Vector((0.325, -0.095, 2.045))
    p3 = Vector((0.258, -0.062, 2.215))

    def eval_bezier(t):
        mt = 1.0 - t
        return (mt ** 3) * p0 + 3 * (mt ** 2) * t * p1 + 3 * mt * (t ** 2) * p2 + (t ** 3) * p3

    horn_pts = [eval_bezier(i / 17.0) for i in range(18)]
    horn_stations = []
    for i, pt in enumerate(horn_pts):
        t = i / 17.0
        if i == 0:
            tang = (horn_pts[1] - horn_pts[0]).normalized()
        elif i == len(horn_pts) - 1:
            tang = (horn_pts[-1] - horn_pts[-2]).normalized()
        else:
            tang = (horn_pts[i + 1] - horn_pts[i - 1]).normalized()

        ref_up = Vector((0.0, 1.0, 0.0))
        ax_u = tang.cross(ref_up).normalized()
        ax_v = ax_u.cross(tang).normalized()

        # Subtle horn growth ring ridges + tapered sharp demon point
        ring_swell = 1.0 + 0.045 * math.sin(t * math.pi * 14.0) * (1.0 - t)
        rad = (0.038 * ((1.0 - t) ** 0.88) + 0.0022) * ring_swell
        horn_stations.append({
            "center": pt,
            "u_axis": ax_u,
            "v_axis": ax_v,
            "ru": rad * 1.06,
            "rv": rad * 0.92,
        })

    horns = loft_stations("EK_DemonHorns", horn_stations, segs=18, mat=m_horn)
    add_modifiers(horns, mirror_x=True, subsurf=1)
    parts.append(horns)

    # Also ensure Enemy tattered cloak clears dark Gothic backplate cleanly
    ek_cloak = build_sculpted_cape(
        "EK_TatteredCloak",
        shoulder_z=1.635,
        hem_z=0.695,
        top_half_w=0.268,
        bot_half_w=0.425,
        y_back_top=0.212,
        y_back_bot=0.315,
        mat_outer=m_crimson,
        mat_inner=m_crimson,
        fringe_tabs=12,
        tattered=True,
    )
    parts.append(ek_cloak)
    skip_uv.append(ek_cloak)

    return finalize_and_join_parts("Enemy_Horned_Knight", parts, skip_uv_objs=skip_uv, ground_to_zero=True)


# ---------------------------------------------------------------------------
# ASSET 3: WEAPON_WARAXE (~1.45m, GRIP ALIGNED ALONG Z AT WORLD ORIGIN 0,0,0)
# ---------------------------------------------------------------------------
def build_weapon_waraxe(mats):
    print("[4/5] Sculpting Asset 3/4: Weapon_WarAxe (~1.45m Battle Axe at Origin 0,0,0)...")
    m_wood = mats["AgedAshWood"]
    m_leather = mats["WornDarkLeather"]
    m_steel = mats["SilverBattleSteel"]
    m_iron = mats["BlackenedForgedIron"]
    m_gold = mats["RoyalGoldTrim"]

    parts = []
    # Total span: Z = -0.55m (pommel finial) to Z = +0.90m (top spear spike) -> 1.45m exact!
    # Main two-handed grip centered around (0, 0, 0).

    # 1. Ergonomic Oval-Section Aged Dark-Wood Haft
    haft_spec = [
        (-0.500, 0.017, 0.023),
        (-0.350, 0.015, 0.020),
        (-0.150, 0.016, 0.022),
        (0.000, 0.017, 0.023),   # World Origin Grip Center!
        (0.180, 0.016, 0.021),
        (0.450, 0.017, 0.024),
        (0.660, 0.019, 0.027),
        (0.765, 0.017, 0.024),
    ]
    haft_st = [
        {"center": (0.0, 0.0, z), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rx, "rv": ry}
        for z, rx, ry in haft_spec
    ]
    haft = loft_stations("WA_WoodHaft", haft_st, segs=18, mat=m_wood)
    add_modifiers(haft, bevel_width=0.0015, subsurf=1)
    parts.append(haft)

    # 2. Ribbed Leather Two-Handed Grip Wraps around (0,0,0) and lower hand
    for wrap_idx, (wz0, wz1) in enumerate(((-0.34, -0.14), (-0.09, 0.16))):
        w_st = []
        n_ribs = 15
        for i in range(n_ribs + 1):
            t = i / float(n_ribs)
            zz = wz0 + t * (wz1 - wz0)
            rib = 1.0 + 0.07 * math.sin(t * n_ribs * math.pi)
            w_st.append({
                "center": (0.0, 0.0, zz),
                "u_axis": (1, 0, 0),
                "v_axis": (0, 1, 0),
                "ru": 0.0182 * rib,
                "rv": 0.0242 * rib,
            })
        wrap = loft_stations(f"WA_LeatherGrip_{wrap_idx}", w_st, segs=18, mat=m_leather)
        add_modifiers(wrap, subsurf=1)
        parts.append(wrap)

    # 3. Faceted Steel Pommel Cap (-0.55m to -0.49m)
    pom_st = [
        {"center": (0.0, 0.0, -0.550), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.006, "rv": 0.008},
        {"center": (0.0, 0.0, -0.528), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.026, "rv": 0.033},
        {"center": (0.0, 0.0, -0.498), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.021, "rv": 0.027},
        {"center": (0.0, 0.0, -0.482), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.019, "rv": 0.025},
    ]
    pommel = loft_stations("WA_SteelPommel", pom_st, segs=8, mat=m_steel)
    add_modifiers(pommel, bevel_width=0.002, subsurf=1)
    parts.append(pommel)

    # 4. Forged Axe Head Socket Collar, Gold Trim Ring & Riveted Side Langets
    sock_st = [
        {"center": (0.0, 0.0, 0.565), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.023, "rv": 0.031},
        {"center": (0.0, 0.0, 0.640), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.027, "rv": 0.036},
        {"center": (0.0, 0.0, 0.745), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.025, "rv": 0.034},
    ]
    socket = loft_stations("WA_HeadSocket", sock_st, segs=14, mat=m_iron)
    add_modifiers(socket, bevel_width=0.0025, subsurf=1)
    parts.append(socket)

    ring_st = [
        {"center": (0.0, 0.0, 0.552), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.024, "rv": 0.032},
        {"center": (0.0, 0.0, 0.568), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.025, "rv": 0.033},
    ]
    g_ring = loft_stations("WA_GoldCollar", ring_st, segs=16, mat=m_gold)
    add_modifiers(g_ring, bevel_width=0.0015, subsurf=1)
    parts.append(g_ring)

    # Riveted Steel Side Langets reinforcing upper wood shaft
    lang_st = [
        {"center": (0.019, 0.0, 0.370), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.0035, "rv": 0.009},
        {"center": (0.020, 0.0, 0.565), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.0045, "rv": 0.013},
    ]
    langets = loft_stations("WA_Langets", lang_st, segs=8, mat=m_steel)
    add_modifiers(langets, mirror_x=True, bevel_width=0.0012, subsurf=1)
    parts.append(langets)

    # 5. Sweeping Crescent Bearded Battle-Axe Blade (facing -Y, hollow-ground beveled razor edge!)
    bm_blade = bmesh.new()
    nu_b, nv_b = 14, 22
    grid_pos = []
    grid_neg = []

    for iv in range(nv_b + 1):
        v = iv / float(nv_b)  # 0 at lower beard tip -> 1 at upper horn tip
        ang = (v - 0.44) * 1.32  # Asymmetric bearded battle-axe arc!
        # Cutting edge (-Y) sweeps out dramatically
        y_edge = -0.235 - 0.055 * math.cos(ang * 1.35)
        z_edge = 0.655 + math.sin(ang) * 0.215 - (1.0 - v) * 0.045

        # Inner neck near socket (-Y = -0.024) narrows cleanly in Z
        vn = (v - 0.5) * 2.0
        y_root = -0.024 - 0.018 * (vn * vn)
        z_root = 0.665 + vn * 0.068

        row_p = []
        row_n = []
        for iu in range(nu_b + 1):
            u = iu / float(nu_b)  # 0 at socket root -> 1 at razor cutting edge
            # Concave bearded cheek sweep
            s_u = u ** 0.88
            yy = y_root + (y_edge - y_root) * s_u
            # Subtle cutout arch under the axe beard (u in 0.2..0.7 at bottom v=0)
            beard_arch = math.sin(u * math.pi) * 0.048 * ((1.0 - v) ** 1.8)
            zz = (z_root + (z_edge - z_root) * (u ** 0.78)) + beard_arch

            # Hollow-ground blade thickness profile: thick forged cheek -> razor bevel edge
            if u < 0.76:
                half_t = 0.0155 * (1.0 - 0.42 * (u / 0.76))
            else:
                bevel_t = (u - 0.76) / 0.24
                half_t = 0.0090 * (1.0 - bevel_t) + 0.0007

            row_p.append(bm_blade.verts.new((half_t, yy, zz)))
            row_n.append(bm_blade.verts.new((-half_t, yy, zz)))
        grid_pos.append(row_p)
        grid_neg.append(row_n)

    # Material slot 0 = BlackenedForgedIron cheek, slot 1 = SilverBattleSteel sharpened bevel!
    for iv in range(nv_b):
        for iu in range(nu_b):
            mat_idx = 1 if iu >= int(nu_b * 0.72) else 0
            f1 = bm_blade.faces.new((grid_pos[iv][iu], grid_pos[iv][iu + 1], grid_pos[iv + 1][iu + 1], grid_pos[iv + 1][iu]))
            f2 = bm_blade.faces.new((grid_neg[iv][iu], grid_neg[iv + 1][iu], grid_neg[iv + 1][iu + 1], grid_neg[iv][iu + 1]))
            f1.material_index = mat_idx
            f2.material_index = mat_idx

    # Stitch top, bottom, root, and sharp cutting edge rims
    for iu in range(nu_b):
        mat_idx = 1 if iu >= int(nu_b * 0.72) else 0
        fb = bm_blade.faces.new((grid_neg[0][iu], grid_neg[0][iu + 1], grid_pos[0][iu + 1], grid_pos[0][iu]))
        ft = bm_blade.faces.new((grid_pos[nv_b][iu], grid_pos[nv_b][iu + 1], grid_neg[nv_b][iu + 1], grid_neg[nv_b][iu]))
        fb.material_index = mat_idx
        ft.material_index = mat_idx

    for iv in range(nv_b):
        fr = bm_blade.faces.new((grid_pos[iv][0], grid_pos[iv + 1][0], grid_neg[iv + 1][0], grid_neg[iv][0]))
        fe = bm_blade.faces.new((grid_neg[iv][nu_b], grid_neg[iv + 1][nu_b], grid_pos[iv + 1][nu_b], grid_pos[iv][nu_b]))
        fr.material_index = 0
        fe.material_index = 1

    blade_obj = new_mesh_object("WA_CrescentBlade", bm_blade, mat=[m_iron, m_steel])
    add_modifiers(blade_obj, bevel_width=0.0012, bevel_segs=2, subsurf=1)
    parts.append(blade_obj)

    # 6. Curved Rear Armor-Piercing Fluke Spike (+Y)
    fluke_st = [
        {"center": (0.0, 0.026, 0.672), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.013, "rv": 0.036},
        {"center": (0.0, 0.088, 0.664), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.009, "rv": 0.021},
        {"center": (0.0, 0.148, 0.642), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.005, "rv": 0.010},
        {"center": (0.0, 0.188, 0.618), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.0015, "rv": 0.002},
    ]
    fluke = loft_stations("WA_RearSpike", fluke_st, segs=8, mat=m_steel)
    add_modifiers(fluke, bevel_width=0.0012, subsurf=1)
    parts.append(fluke)

    # 7. Diamond-Section Top Thrusting Spear Tip (reaches Z = +0.900m -> 1.45m total length!)
    spear_st = [
        {"center": (0.0, 0.0, 0.742), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.020, "rv": 0.028},
        {"center": (0.0, 0.0, 0.805), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.013, "rv": 0.022},
        {"center": (0.0, 0.0, 0.900), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.0015, "rv": 0.002},
    ]
    spear = loft_stations("WA_TopSpear", spear_st, segs=4, mat=m_steel)
    add_modifiers(spear, bevel_width=0.001, subsurf=0, weighted_normal=True)
    parts.append(spear)

    return finalize_and_join_parts("Weapon_WarAxe", parts, ground_to_zero=False)


# ---------------------------------------------------------------------------
# ASSET 4: WEAPON_HEAVYMAUL (~1.60m, GRIP ALIGNED ALONG Z AT WORLD ORIGIN 0,0,0)
# ---------------------------------------------------------------------------
def build_weapon_heavymaul(mats):
    print("[5/5] Sculpting Asset 4/4: Weapon_HeavyMaul (~1.60m Iron War Maul at Origin 0,0,0)...")
    m_wood = mats["AgedAshWood"]
    m_leather = mats["WornDarkLeather"]
    m_iron = mats["BlackenedForgedIron"]
    m_steel = mats["SilverBattleSteel"]

    parts = []
    # Total span: Z = -0.60m (iron counterweight pommel) to Z = +1.00m (top crown spike) -> 1.60m exact!

    # 1. Thick Octagonal-Oval Reinforced Dark Ash Haft
    haft_spec = [
        (-0.545, 0.021, 0.025),
        (-0.350, 0.019, 0.023),
        (0.000, 0.020, 0.024),   # World Origin Grip Center!
        (0.320, 0.021, 0.025),
        (0.650, 0.024, 0.029),
        (0.875, 0.022, 0.026),
    ]
    haft_st = [
        {"center": (0.0, 0.0, z), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rx, "rv": ry}
        for z, rx, ry in haft_spec
    ]
    haft = loft_stations("HM_WoodHaft", haft_st, segs=8, mat=m_wood)
    add_modifiers(haft, bevel_width=0.0022, subsurf=1)
    parts.append(haft)

    # 2. Heavy Leather Two-Handed Grip Sections
    for g_idx, (gz0, gz1) in enumerate(((-0.38, -0.15), (-0.08, 0.18))):
        gst = []
        n_ribs = 14
        for i in range(n_ribs + 1):
            t = i / float(n_ribs)
            zz = gz0 + t * (gz1 - gz0)
            rib = 1.0 + 0.065 * math.sin(t * n_ribs * math.pi)
            gst.append({
                "center": (0.0, 0.0, zz),
                "u_axis": (1, 0, 0),
                "v_axis": (0, 1, 0),
                "ru": 0.0218 * rib,
                "rv": 0.0260 * rib,
            })
        grip = loft_stations(f"HM_LeatherGrip_{g_idx}", gst, segs=16, mat=m_leather)
        add_modifiers(grip, subsurf=1)
        parts.append(grip)

    # 3. Five Riveted Blackened-Iron Reinforcement Bands + Heavy Langet Bars
    for b_idx, bz in enumerate((-0.44, -0.115, 0.24, 0.44, 0.60)):
        bst = [
            {"center": (0.0, 0.0, bz - 0.016), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.0245, "rv": 0.0295},
            {"center": (0.0, 0.0, bz + 0.016), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.0245, "rv": 0.0295},
        ]
        band = loft_stations(f"HM_IronBand_{b_idx}", bst, segs=12, mat=m_iron)
        add_modifiers(band, bevel_width=0.002, subsurf=1)
        parts.append(band)

    lang_st = [
        {"center": (0.023, 0.0, 0.340), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.005, "rv": 0.012},
        {"center": (0.026, 0.0, 0.675), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.006, "rv": 0.016},
    ]
    lang = loft_stations("HM_Langets", lang_st, segs=8, mat=m_iron)
    add_modifiers(lang, mirror_x=True, bevel_width=0.0015, subsurf=1)
    parts.append(lang)

    # 4. Heavy Counterweight Iron Pommel (-0.60m to -0.53m)
    pom_st = [
        {"center": (0.0, 0.0, -0.600), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.012, "rv": 0.014},
        {"center": (0.0, 0.0, -0.572), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.036, "rv": 0.042},
        {"center": (0.0, 0.0, -0.535), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.026, "rv": 0.030},
    ]
    pom = loft_stations("HM_Pommel", pom_st, segs=8, mat=m_iron)
    add_modifiers(pom, bevel_width=0.0025, subsurf=1)
    parts.append(pom)

    # 5. Massive Chamfered Blackened-Steel Hammer Head (spanning Y = -0.22m to +0.20m at Z = 0.77m)
    head_z = 0.775
    maul_head_spec = [
        (-0.215, 0.088, 0.094),  # Front striking crown face (-Y)
        (-0.185, 0.096, 0.102),  # Flanged front collar
        (-0.150, 0.074, 0.080),  # Recessed neck groove
        (-0.085, 0.084, 0.092),  # Front core block
        (0.000, 0.092, 0.100),   # Central shaft socket swell
        (0.085, 0.082, 0.090),   # Rear core block
        (0.145, 0.068, 0.074),   # Rear waist
        (0.195, 0.042, 0.078),   # Beveled rear armor-crushing wedge (+Y)
        (0.215, 0.012, 0.068),   # Rear wedge edge
    ]
    head_st = [
        {"center": (0.0, yy, head_z), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": rx, "rv": rz}
        for yy, rx, rz in maul_head_spec
    ]
    head = loft_stations("HM_MaulHead", head_st, segs=8, mat=m_iron)
    add_modifiers(head, bevel_width=0.0045, bevel_segs=2, weighted_normal=True)
    parts.append(head)

    # Weathered silver-steel flanged striking rim & 3x3 pyramidal armor-tenderizer studs on front face (-Y)
    rim_st = [
        {"center": (0.0, -0.192, head_z), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.098, "rv": 0.104},
        {"center": (0.0, -0.212, head_z), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.092, "rv": 0.098},
    ]
    rim = loft_stations("HM_StrikeRim", rim_st, segs=8, mat=m_steel)
    add_modifiers(rim, bevel_width=0.003, weighted_normal=True)
    parts.append(rim)

    for ix in (-1, 0, 1):
        for iz in (-1, 0, 1):
            sx = ix * 0.036
            sz = head_z + iz * 0.038
            stud_st = [
                {"center": (sx, -0.212, sz), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.015, "rv": 0.015},
                {"center": (sx, -0.236, sz), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.0025, "rv": 0.0025},
            ]
            stud = loft_stations(f"HM_Stud_{ix}_{iz}", stud_st, segs=4, mat=m_steel)
            add_modifiers(stud, bevel_width=0.001, weighted_normal=True)
            parts.append(stud)

    # 6. Top Pyramidal Crown Spike reaching Z = +1.000m (1.60m total length!)
    top_st = [
        {"center": (0.0, 0.0, 0.865), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.036, "rv": 0.040},
        {"center": (0.0, 0.0, 0.915), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.020, "rv": 0.022},
        {"center": (0.0, 0.0, 1.000), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.002, "rv": 0.002},
    ]
    top_spike = loft_stations("HM_TopCrownSpike", top_st, segs=4, mat=m_steel)
    add_modifiers(top_spike, bevel_width=0.0015, weighted_normal=True)
    parts.append(top_spike)

    return finalize_and_join_parts("Weapon_HeavyMaul", parts, ground_to_zero=False)


# ---------------------------------------------------------------------------
# HUMANOID ARMATURE & ANATOMICAL SKIN WEIGHTS (FOR UNITY & MIXAMO)
# ---------------------------------------------------------------------------
def rig_humanoid_knight(mesh_obj, is_enemy=False):
    """Create a clean 19-bone Humanoid Armature and assign smooth anatomical vertex weights."""
    s = 1.18 if is_enemy else 1.00
    hip_x = 0.132 if is_enemy else 0.112
    ankle_x = 0.150 if is_enemy else 0.128
    knee_z = 0.545 if is_enemy else 0.505
    hip_z = 1.035 if is_enemy else 0.955
    shoulder_x = 0.262 if is_enemy else 0.225
    arm_z = 1.575 if is_enemy else 1.445
    arm_len = 0.735 if is_enemy else 0.685
    elbow_x = shoulder_x + arm_len * 0.43
    wrist_x = shoulder_x + arm_len * 0.78
    tip_x = shoulder_x + arm_len
    spine_z = 1.14 if is_enemy else 1.05
    chest_z = 1.38 if is_enemy else 1.27
    neck_z = 1.64 if is_enemy else 1.51
    head_z = 1.75 if is_enemy else 1.61
    top_z = 2.00 if is_enemy else 1.85

    arm_data = bpy.data.armatures.new(f"{mesh_obj.name}_ArmatureData")
    arm_obj = bpy.data.objects.new(f"{mesh_obj.name}_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    activate_only(arm_obj)
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones

    def add_bone(bname, head, tail, parent=None, connect=False):
        b = eb.new(bname)
        b.head = Vector(head)
        b.tail = Vector(tail)
        if parent is not None:
            b.parent = parent
            b.use_connect = connect
        return b

    hips = add_bone("Hips", (0, 0, hip_z), (0, 0, spine_z))
    spine = add_bone("Spine", (0, 0, spine_z), (0, 0, chest_z), hips, True)
    chest = add_bone("Chest", (0, 0, chest_z), (0, 0, neck_z), spine, True)
    neck = add_bone("Neck", (0, 0, neck_z), (0, 0, head_z), chest, True)
    head_b = add_bone("Head", (0, 0, head_z), (0, 0, top_z), neck, True)

    # Articulated 4-bone Cape / Cloak chain parented to Chest for real-time cloth physics in Unity
    c_top_z = 1.61 if is_enemy else 1.48
    c_bot_z = 0.69 if is_enemy else 0.53
    cy_0 = 0.215 if is_enemy else 0.180
    cy_1 = 0.315 if is_enemy else 0.258
    c_parent = chest
    for ci in range(4):
        f0, f1 = ci / 4.0, (ci + 1) / 4.0
        z0 = c_top_z + (c_bot_z - c_top_z) * f0
        z1 = c_top_z + (c_bot_z - c_top_z) * f1
        y0 = cy_0 + (cy_1 - cy_0) * f0
        y1 = cy_0 + (cy_1 - cy_0) * f1
        c_parent = add_bone(f"Cape_0{ci + 1}", (0, y0, z0), (0, y1, z1), c_parent, ci > 0)

    # Articulated 2-bone Helmet Feather Plume chain on Player_Knight
    if not is_enemy:
        pl1 = add_bone("Plume_01", (0, 0.055, 1.86), (0, 0.165, 1.88), head_b, False)
        add_bone("Plume_02", (0, 0.165, 1.88), (0, 0.305, 1.66), pl1, True)

    # +X in Blender facing -Y is Character LEFT; -X is Character RIGHT
    l_sh = add_bone("LeftShoulder", (0.06 * s, 0, arm_z), (shoulder_x, 0, arm_z), chest, False)
    l_ua = add_bone("LeftUpperArm", (shoulder_x, 0, arm_z), (elbow_x, 0, arm_z), l_sh, True)
    l_la = add_bone("LeftLowerArm", (elbow_x, 0, arm_z), (wrist_x, 0, arm_z), l_ua, True)
    add_bone("LeftHand", (wrist_x, 0, arm_z), (tip_x, 0, arm_z), l_la, True)

    r_sh = add_bone("RightShoulder", (-0.06 * s, 0, arm_z), (-shoulder_x, 0, arm_z), chest, False)
    r_ua = add_bone("RightUpperArm", (-shoulder_x, 0, arm_z), (-elbow_x, 0, arm_z), r_sh, True)
    r_la = add_bone("RightLowerArm", (-elbow_x, 0, arm_z), (-wrist_x, 0, arm_z), r_ua, True)
    add_bone("RightHand", (-wrist_x, 0, arm_z), (-tip_x, 0, arm_z), r_la, True)

    kx = (hip_x + ankle_x) * 0.5
    l_ul = add_bone("LeftUpperLeg", (hip_x, 0, hip_z), (kx, 0, knee_z), hips, False)
    l_ll = add_bone("LeftLowerLeg", (kx, 0, knee_z), (ankle_x, 0, 0.065), l_ul, True)
    add_bone("LeftFoot", (ankle_x, 0, 0.065), (ankle_x, -0.15 * s, 0.02), l_ll, True)

    r_ul = add_bone("RightUpperLeg", (-hip_x, 0, hip_z), (-kx, 0, knee_z), hips, False)
    r_ll = add_bone("RightLowerLeg", (-kx, 0, knee_z), (-ankle_x, 0, 0.065), r_ul, True)
    add_bone("RightFoot", (-ankle_x, 0, 0.065), (-ankle_x, -0.15 * s, 0.02), r_ll, True)

    bpy.ops.object.mode_set(mode="OBJECT")

    # Parent mesh to armature with Armature modifier
    mesh_obj.parent = arm_obj
    arm_mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True

    # Extract exact tagged cape & plume vertex sets before removing helper tag groups
    cape_vset = set()
    plume_vset = set()
    vg_cape_tag = mesh_obj.vertex_groups.get("_TAG_CAPE")
    vg_plume_tag = mesh_obj.vertex_groups.get("_TAG_PLUME")
    for v in mesh_obj.data.vertices:
        for g in v.groups:
            if vg_cape_tag is not None and g.group == vg_cape_tag.index and g.weight > 0.5:
                cape_vset.add(v.index)
            elif vg_plume_tag is not None and g.group == vg_plume_tag.index and g.weight > 0.5:
                plume_vset.add(v.index)
    if vg_cape_tag is not None:
        mesh_obj.vertex_groups.remove(vg_cape_tag)
    if vg_plume_tag is not None:
        mesh_obj.vertex_groups.remove(vg_plume_tag)

    bone_names = [b.name for b in arm_data.bones]
    vgroups = {bn: mesh_obj.vertex_groups.new(name=bn) for bn in bone_names}

    def smoothstep(edge0, edge1, val):
        t = max(0.0, min(1.0, (val - edge0) / max(edge1 - edge0, 1e-5)))
        return t * t * (3.0 - 2.0 * t)

    c_top_w = 1.635 if is_enemy else 1.505
    c_bot_w = 0.695 if is_enemy else 0.535

    # Anatomical vertex weight assignment (clean rigid-feel plate bending + silky multi-bone cloth/plume!)
    arm_start_x = shoulder_x - 0.02 * s
    for v in mesh_obj.data.vertices:
        x, y, z = v.co.x, v.co.y, v.co.z
        ax = abs(x)
        weights = {}

        if v.index in cape_vset:
            tc = max(0.0, min(1.0, (c_top_w - z) / max(c_top_w - c_bot_w, 1e-4)))
            if tc < 0.14:
                u = smoothstep(0.0, 0.14, tc)
                weights["Chest"] = 1.0 - u
                weights["Cape_01"] = u
            elif tc < 0.40:
                u = smoothstep(0.14, 0.40, tc)
                weights["Cape_01"] = 1.0 - u
                weights["Cape_02"] = u
            elif tc < 0.68:
                u = smoothstep(0.40, 0.68, tc)
                weights["Cape_02"] = 1.0 - u
                weights["Cape_03"] = u
            else:
                u = smoothstep(0.68, 1.0, tc)
                weights["Cape_03"] = 1.0 - u
                weights["Cape_04"] = u
        elif (not is_enemy) and (v.index in plume_vset):
            tp = max(0.0, min(1.0, (y - 0.05) / 0.26))
            if tp < 0.20:
                u = smoothstep(0.0, 0.20, tp)
                weights["Head"] = 1.0 - u
                weights["Plume_01"] = u
            elif tp < 0.62:
                u = smoothstep(0.20, 0.62, tp)
                weights["Plume_01"] = 1.0 - u
                weights["Plume_02"] = u
            else:
                weights["Plume_02"] = 1.0
        elif ax > arm_start_x and z > (arm_z - 0.16 * s):
            # Arms & Hands (T-Pose along +/-X)
            side = "Left" if x > 0.0 else "Right"
            if ax < shoulder_x + 0.04 * s:
                t_ua = smoothstep(arm_start_x, shoulder_x + 0.04 * s, ax)
                weights[f"{side}Shoulder"] = 1.0 - t_ua * 0.7
                weights[f"{side}UpperArm"] = t_ua * 0.7
            elif ax < elbow_x:
                t_la = smoothstep(elbow_x - 0.04, elbow_x + 0.02, ax)
                weights[f"{side}UpperArm"] = 1.0 - t_la * 0.5
                weights[f"{side}LowerArm"] = t_la * 0.5
            elif ax < wrist_x:
                t_h = smoothstep(wrist_x - 0.03, wrist_x + 0.02, ax)
                weights[f"{side}LowerArm"] = 1.0 - t_h * 0.5
                weights[f"{side}Hand"] = t_h * 0.5
            else:
                weights[f"{side}Hand"] = 1.0
        elif z >= neck_z - 0.02:
            # Neck, Helmet, Visor, Plume, Horns
            t_h = smoothstep(neck_z, head_z + 0.04, z)
            weights["Head"] = t_h
            weights["Neck"] = 1.0 - t_h
        elif z >= hip_z + 0.03:
            # Torso (Hips -> Spine -> Chest)
            if z < chest_z:
                t_sp = smoothstep(hip_z + 0.03, spine_z + 0.10, z)
                weights["Spine"] = t_sp
                weights["Hips"] = 1.0 - t_sp
            else:
                t_ch = smoothstep(chest_z - 0.06, chest_z + 0.10, z)
                weights["Chest"] = t_ch
                weights["Spine"] = 1.0 - t_ch
        elif z >= hip_z - 0.12 and ax < 0.075 * s:
            # Central pelvis/tabard skirt root
            weights["Hips"] = 1.0
        else:
            # Legs & Sabatons
            side = "Left" if x >= 0.0 else "Right"
            if z > knee_z:
                t_hip = smoothstep(hip_z - 0.12, hip_z + 0.04, z)
                weights["Hips"] = t_hip
                weights[f"{side}UpperLeg"] = 1.0 - t_hip
            elif z > 0.10:
                t_knee = smoothstep(knee_z - 0.04, knee_z + 0.04, z)
                weights[f"{side}UpperLeg"] = t_knee
                weights[f"{side}LowerLeg"] = 1.0 - t_knee
            else:
                t_ank = smoothstep(0.06, 0.11, z)
                weights[f"{side}LowerLeg"] = t_ank
                weights[f"{side}Foot"] = 1.0 - t_ank

        for bname, w in weights.items():
            if w > 0.001:
                vgroups[bname].add([v.index], w, "REPLACE")

    return arm_obj


# ---------------------------------------------------------------------------
# UNITY-READY FBX EXPORT & SHOWCASE STUDIO SCENE
# ---------------------------------------------------------------------------
def export_unity_fbx(obj, filename):
    """Export a single asset (plus its Armature if rigged) at (0,0,0) with Unity FBX settings."""
    filepath = os.path.join(EXPORT_DIR, filename)
    root = obj.parent if obj.parent is not None and obj.parent.type == "ARMATURE" else obj
    root.location = (0.0, 0.0, 0.0)
    root.rotation_euler = (0.0, 0.0, 0.0)
    root.scale = (1.0, 1.0, 1.0)

    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    if root != obj:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    obj_types = {"ARMATURE", "MESH"} if root != obj else {"MESH"}
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types=obj_types,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        path_mode="COPY",
        embed_textures=True,
    )
    print(f"  -> Exported FBX: {filepath} ({len(obj.data.polygons)} faces, rigged={root != obj})")
    return filepath


def build_showcase_studio(player_obj, enemy_obj, axe_obj, maul_obj, mats):
    """Arrange all 4 assets side-by-side in a Showcase collection with Golden-Hour studio lighting."""
    showcase_coll = bpy.data.collections.new("Knights_Showcase")
    bpy.context.scene.collection.children.link(showcase_coll)

    studio_coll = bpy.data.collections.new("Studio_Lighting_And_Stage")
    bpy.context.scene.collection.children.link(studio_coll)

    for obj in (player_obj, enemy_obj, axe_obj, maul_obj):
        root = obj.parent if obj.parent is not None else obj
        for target_o in ({root, obj}):
            for c in list(target_o.users_collection):
                c.objects.unlink(target_o)
            showcase_coll.objects.link(target_o)

    # Side-by-side presentation spacing (clear T-pose wingspan clearance + 3/4 angled weapon blades!)
    p_root = player_obj.parent if player_obj.parent is not None else player_obj
    e_root = enemy_obj.parent if enemy_obj.parent is not None else enemy_obj
    p_root.location = (-1.24, 0.0, 0.0)
    axe_obj.location = (-0.30, -0.15, 0.56)
    axe_obj.rotation_euler = (0.0, 0.0, math.radians(-58.0))
    maul_obj.location = (0.30, -0.15, 0.61)
    maul_obj.rotation_euler = (0.0, 0.0, math.radians(38.0))
    e_root.location = (1.28, 0.0, 0.0)

    # Arena Stone Showcase Pedestal Disc
    ped_st = [
        {"center": (0.0, 0.0, -0.085), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 3.05, "rv": 1.95},
        {"center": (0.0, 0.0, -0.015), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 3.00, "rv": 1.90},
        {"center": (0.0, 0.0, 0.000), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.94, "rv": 1.84},
    ]
    pedestal = loft_stations("Arena_Showcase_Plinth", ped_st, segs=48, mat=mats["BlackenedForgedIron"])
    add_modifiers(pedestal, bevel_width=0.008, subsurf=1)
    apply_all_modifiers_and_transforms(pedestal)
    uv_smart_project(pedestal)
    for c in list(pedestal.users_collection):
        c.objects.unlink(pedestal)
    studio_coll.objects.link(pedestal)

    # Warm Golden-Hour World Ambient Bounce
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("GoldenHourStudioWorld")
    wnt = get_world_node_tree(scene.world)
    bg = wnt.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0.14, 0.13, 0.15, 1.0)
        bg.inputs[1].default_value = 1.15

    def add_light(name, ltype, energy, color, loc, rot_deg, size=1.5):
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        if hasattr(ldata, "size"):
            ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        studio_coll.objects.link(lobj)
        lobj.location = loc
        lobj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        return lobj

    # 3-Point Golden-Hour Gladiator Lighting
    add_light("GoldenHour_KeySun", "SUN", 3.6, (1.00, 0.90, 0.74), (-3.0, -3.5, 4.5), (52.0, -18.0, -32.0))
    add_light("WarmSand_FillLight", "AREA", 260.0, (0.95, 0.88, 0.80), (3.2, -3.8, 2.2), (68.0, 0.0, 38.0), size=3.2)
    add_light("CoolSky_RimLight", "AREA", 420.0, (0.72, 0.86, 1.00), (0.0, 3.6, 2.9), (-54.0, 0.0, 0.0), size=3.8)
    add_light("BackCape_KeyLight", "AREA", 240.0, (1.00, 0.92, 0.78), (-2.4, 3.4, 2.3), (-62.0, 0.0, -32.0), size=2.8)

    # Front 3/4 Showcase Camera + Back 3/4 Cape/Heraldry Camera
    def add_cam(name, loc, target, lens=45.0):
        cdata = bpy.data.cameras.new(name)
        cdata.lens = lens
        cobj = bpy.data.objects.new(name, cdata)
        studio_coll.objects.link(cobj)
        cobj.location = Vector(loc)
        direction = Vector(target) - Vector(loc)
        cobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        return cobj

    cam_front = add_cam("Camera_FrontShowcase", (-0.35, -5.55, 1.68), (0.02, 0.0, 1.08), lens=42.0)
    cam_back = add_cam("Camera_BackHeraldry", (-0.35, 5.55, 1.70), (0.02, 0.0, 1.08), lens=42.0)
    scene.camera = cam_front

    # Render Settings (EEVEE clean studio render)
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 960
    scene.render.resolution_percentage = 100
    if hasattr(scene.view_settings, "view_transform"):
        for vt in ("AgX", "Filmic", "Standard"):
            try:
                scene.view_settings.view_transform = vt
                break
            except Exception:
                continue

    return cam_front, cam_back


def render_verification_views(cam_front, cam_back):
    """Render front & back studio showcase PNGs so geometry, UVs, and textures can be inspected."""
    scene = bpy.context.scene
    front_png = os.path.join(RENDER_DIR, "Showcase_Front3Q.png")
    back_png = os.path.join(RENDER_DIR, "Showcase_Back3Q.png")

    try:
        scene.camera = cam_front
        scene.render.filepath = front_png
        bpy.ops.render.render(write_still=True)

        scene.camera = cam_back
        scene.render.filepath = back_png
        bpy.ops.render.render(write_still=True)
    except Exception as exc:
        print(f"  [Info] EEVEE headless render fallback to Cycles ({exc})")
        import addon_utils
        addon_utils.enable("cycles")
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 24
        scene.camera = cam_front
        scene.render.filepath = front_png
        bpy.ops.render.render(write_still=True)
        scene.camera = cam_back
        scene.render.filepath = back_png
        bpy.ops.render.render(write_still=True)
        scene.render.engine = "BLENDER_EEVEE"

    scene.camera = cam_front
    print(f"  -> Rendered preview: {front_png}")
    print(f"  -> Rendered preview: {back_png}")


# ---------------------------------------------------------------------------
# MAIN PIPELINE ENTRYPOINT
# ---------------------------------------------------------------------------
def main():
    print("=" * 72)
    print("STARTING MEDIEVAL GLADIATOR 3D CHARACTER & WEAPON PIPELINE")
    print("=" * 72)
    clear_scene()

    mats = build_all_materials(res=1024)

    # Build all 4 assets at World Origin (0,0,0), rig characters, and export Unity FBXs
    player_knight = build_player_knight(mats)
    rig_humanoid_knight(player_knight, is_enemy=False)
    export_unity_fbx(player_knight, "Player_Knight.fbx")

    enemy_knight = build_enemy_horned_knight(mats)
    rig_humanoid_knight(enemy_knight, is_enemy=True)
    export_unity_fbx(enemy_knight, "Enemy_Horned_Knight.fbx")

    war_axe = build_weapon_waraxe(mats)
    export_unity_fbx(war_axe, "Weapon_WarAxe.fbx")

    heavy_maul = build_weapon_heavymaul(mats)
    export_unity_fbx(heavy_maul, "Weapon_HeavyMaul.fbx")

    # Arrange side-by-side showcase scene, render previews, and save Knights_Showcase.blend
    cam_front, cam_back = build_showcase_studio(player_knight, enemy_knight, war_axe, heavy_maul, mats)
    render_verification_views(cam_front, cam_back)

    # Save Knights_Showcase.blend first, convert paths to clean relative paths, and re-save
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile()
    print("=" * 72)
    print(f"SUCCESS! Saved showcase file: {BLEND_PATH}")
    print(f"Exports folder:               {EXPORT_DIR}")
    print(f"Textures folder:              {TEX_DIR}")
    print("=" * 72)


if __name__ == "__main__":
    main()
