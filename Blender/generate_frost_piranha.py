#!/usr/bin/env python3
"""
generate_frost_piranha.py
=========================
Generates a stylized, rigged, textured, and animated Frost Piranha ("Piranha de Gheata")
matching the Zone 2 Frostlands concept sketch in Blender 5.3:
  - Saves Blender/Frost_Piranha.blend
  - Exports Frost_Piranha.fbx to Blender/Exports/ and Assets/SoloLeveling/Models/Exports/
  - Generates seamless Piranha_Scale_Albedo.png & Piranha_Scale_Normal.png in Blender/Textures/ & Unity
  - Renders 4 verification views to Temp/piranha_renders/
  - 5 NLA animation clips (bite-only enemy):
      1. Piranha_Swim_Idle    (looping gentle S-curve swim + pectoral flutter)
      2. Piranha_Swim_Chase   (looping fast aggressive darting swim + jaw snaps)
      3. Piranha_Bite_Attack  (lunge forward + wide downward jaw open + vicious snap shut)
      4. Piranha_TakeHit      (hit recoil + fin flare)
      5. Piranha_Death        (roll belly-up & float limp)
"""

import math
import os
import shutil
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
BLEND_OUT = os.path.join(SCRIPT_DIR, "Frost_Piranha.blend")
BLEND_EXPORT_DIR = os.path.join(SCRIPT_DIR, "Exports")
BLEND_TEX_DIR = os.path.join(SCRIPT_DIR, "Textures")
UNITY_EXPORT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Models", "Exports")
UNITY_TEX_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Textures", "Piranha")
RENDER_OUT_DIR = os.path.join(PROJECT_ROOT, "Temp", "piranha_renders")

for d in (BLEND_EXPORT_DIR, BLEND_TEX_DIR, UNITY_EXPORT_DIR, UNITY_TEX_DIR, RENDER_OUT_DIR):
    os.makedirs(d, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.render.fps = 24


def generate_piranha_scale_textures(size=256):
    """Generates overlapping diamond fish-scale Albedo and Normal PNGs for realistic icy piranha flanks."""
    albedo_path = os.path.join(BLEND_TEX_DIR, "Piranha_Scale_Albedo.png")
    normal_path = os.path.join(BLEND_TEX_DIR, "Piranha_Scale_Normal.png")

    img_alb = bpy.data.images.new("Piranha_Scale_Albedo", width=size, height=size, alpha=False)
    img_nrm = bpy.data.images.new("Piranha_Scale_Normal", width=size, height=size, alpha=False)

    heights = [0.0] * (size * size)
    alb_pixels = [0.0] * (size * size * 4)

    cols = 14.0
    rows = 10.0

    for y in range(size):
        v = y / float(size)
        for x in range(size):
            u = x / float(size)

            # Staggered diamond fish scales
            row_f = v * rows
            row_i = int(math.floor(row_f))
            stagger = 0.5 if (row_i % 2 == 1) else 0.0
            su = ((u * cols + stagger) % 1.0) - 0.5
            sv = (row_f % 1.0) - 0.5
            dist = math.sqrt(su * su * 1.15 + sv * sv)

            rim = max(0.0, 1.0 - max(0.0, dist - 0.25) / 0.32)
            scale_dome = max(0.0, 1.0 - dist * 1.65)
            h = 0.45 * scale_dome + 0.35 * rim
            heights[y * size + x] = h

            # Vertical gradient along UV V: dark slate-blue back (v=1), silver-ice flank (v=0.5), pale belly (v=0)
            # Note: torso UV maps v from 0 (belly) -> 1 (dorsal ridge)
            back_t = max(0.0, min(1.0, (v - 0.58) / 0.36))
            belly_t = max(0.0, min(1.0, (0.36 - v) / 0.32))

            base_r, base_g, base_b = 0.32, 0.49, 0.62
            if back_t > 0.0:
                base_r = base_r * (1.0 - back_t) + 0.09 * back_t
                base_g = base_g * (1.0 - back_t) + 0.17 * back_t
                base_b = base_b * (1.0 - back_t) + 0.25 * back_t
            if belly_t > 0.0:
                base_r = base_r * (1.0 - belly_t) + 0.72 * belly_t
                base_g = base_g * (1.0 - belly_t) + 0.83 * belly_t
                base_b = base_b * (1.0 - belly_t) + 0.90 * belly_t

            shade = 0.78 + 0.34 * h
            idx4 = (y * size + x) * 4
            alb_pixels[idx4 + 0] = min(1.0, base_r * shade)
            alb_pixels[idx4 + 1] = min(1.0, base_g * shade)
            alb_pixels[idx4 + 2] = min(1.0, base_b * shade)
            alb_pixels[idx4 + 3] = 1.0

    nrm_pixels = [0.0] * (size * size * 4)
    strength = 2.6
    for y in range(size):
        yd = (y - 1 + size) % size
        yu = (y + 1) % size
        for x in range(size):
            xl = (x - 1 + size) % size
            xr = (x + 1) % size
            hl = heights[y * size + xl]
            hr = heights[y * size + xr]
            hd = heights[yd * size + x]
            hu = heights[yu * size + x]
            nx = (hl - hr) * strength
            ny = (hd - hu) * strength
            nz = 1.0
            inv = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
            idx4 = (y * size + x) * 4
            nrm_pixels[idx4 + 0] = (nx * inv) * 0.5 + 0.5
            nrm_pixels[idx4 + 1] = (ny * inv) * 0.5 + 0.5
            nrm_pixels[idx4 + 2] = (nz * inv) * 0.5 + 0.5
            nrm_pixels[idx4 + 3] = 1.0

    img_alb.pixels = alb_pixels
    img_alb.filepath_raw = albedo_path
    img_alb.file_format = "PNG"
    img_alb.save()

    img_nrm.pixels = nrm_pixels
    img_nrm.filepath_raw = normal_path
    img_nrm.file_format = "PNG"
    img_nrm.colorspace_settings.name = "Non-Color"
    img_nrm.save()

    shutil.copy2(albedo_path, os.path.join(UNITY_TEX_DIR, "Piranha_Scale_Albedo.png"))
    shutil.copy2(normal_path, os.path.join(UNITY_TEX_DIR, "Piranha_Scale_Normal.png"))
    return img_alb, img_nrm


def create_textured_scale_material(name, img_alb, img_nrm):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Metallic"].default_value = 0.24
        bsdf.inputs["Roughness"].default_value = 0.34

        tex_alb = nt.nodes.new("ShaderNodeTexImage")
        tex_alb.image = img_alb
        nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

        tex_nrm = nt.nodes.new("ShaderNodeTexImage")
        tex_nrm.image = img_nrm
        nrm_map = nt.nodes.new("ShaderNodeNormalMap")
        nrm_map.inputs["Strength"].default_value = 0.85
        nt.links.new(tex_nrm.outputs["Color"], nrm_map.inputs["Color"])
        nt.links.new(nrm_map.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def create_material(name, base_color, metallic=0.0, roughness=0.55, emission_color=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission_color is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission_color, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def assign_verts_to_vg(verts, vg_name, vg_map):
    if vg_name and vg_map is not None:
        vg_map.setdefault(vg_name, []).extend(verts)


def add_ellipsoid(bm, center, radii, segments=16, rings=12, mat_index=0, rot_euler=(0.0, 0.0, 0.0), vg_name=None, vg_map=None):
    ret = bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0)
    verts = ret["verts"]
    rot_mat = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    scale_mat = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    trans_mat = Matrix.Translation(Vector(center))
    xf = trans_mat @ rot_mat @ scale_mat

    for v in verts:
        v.co = xf @ v.co

    vset = set(verts)
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_index
            f.smooth = True

    assign_verts_to_vg(verts, vg_name, vg_map)
    return verts


def add_sculpted_piranha_torso(bm, uv_layer, vg_map):
    """
    Continuous laterally-compressed piranha body along +Y (head = +Y, tail = -Y)
    with clean UV mapping (U = length, V = belly->dorsal) so the procedural scale
    texture wraps smoothly with zero seam/staircase artifacts.
    """
    rings_def = [
        (-0.34, 0.016, 0.044, 0.252, "Tail_Base"),
        (-0.27, 0.028, 0.070, 0.256, "Tail_Base"),
        (-0.19, 0.048, 0.106, 0.262, "Body_Mid"),
        (-0.10, 0.072, 0.146, 0.268, "Body_Mid"),
        ( 0.00, 0.088, 0.168, 0.272, "Body_Center"),
        ( 0.10, 0.092, 0.172, 0.275, "Body_Center"),
        ( 0.19, 0.084, 0.154, 0.275, "Head"),
        ( 0.27, 0.070, 0.126, 0.274, "Head"),
        ( 0.34, 0.054, 0.088, 0.276, "Head"),
        ( 0.38, 0.036, 0.052, 0.282, "Head"),
    ]
    ang_segs = 20
    ring_verts = []

    for r_idx, (y, rx, rz, zc, vg) in enumerate(rings_def):
        row = []
        u_coord = (y + 0.36) / 0.78 * 1.4
        for i in range(ang_segs):
            # Start angle at -PI/2 (bottom belly) so V cleanly goes 0 (belly) -> 1 (dorsal) -> 0
            ang = -math.pi * 0.5 + (i / float(ang_segs)) * math.pi * 2.0
            sx = math.cos(ang)
            sz = math.sin(ang)
            keel = 0.86 if sz > 0.45 else 1.0
            px = sx * rx * keel
            pz = zc + sz * rz
            v = bm.verts.new((px, y, pz))
            v_coord = 0.5 + 0.5 * sz  # 0 at belly, 1 at dorsal crest!
            row.append((v, u_coord, v_coord))
            assign_verts_to_vg([v], vg, vg_map)
        ring_verts.append(row)

    for r in range(len(ring_verts) - 1):
        row0 = ring_verts[r]
        row1 = ring_verts[r + 1]
        for i in range(ang_segs):
            inext = (i + 1) % ang_segs
            v00, u00, w00 = row0[i]
            v01, u01, w01 = row0[inext]
            v11, u11, w11 = row1[inext]
            v10, u10, w10 = row1[i]
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True
            f.material_index = 0  # Textured Piranha_BodyScale_Mat!
            uvs = ((u00, w00), (u01, w01), (u11, w11), (u10, w10))
            for loop, uv in zip(f.loops, uvs):
                loop[uv_layer].uv = uv

    # Rounded snout front cap (blends smoothly above upper jaw)
    snout_tip = bm.verts.new((0.0, 0.398, 0.282))
    assign_verts_to_vg([snout_tip], "Head", vg_map)
    last_row = ring_verts[-1]
    for i in range(ang_segs):
        inext = (i + 1) % ang_segs
        v0, u0, w0 = last_row[i]
        v1, u1, w1 = last_row[inext]
        f = bm.faces.new((v0, v1, snout_tip))
        f.smooth = True
        f.material_index = 0
        for loop, uv in zip(f.loops, ((u0, w0), (u1, w1), (1.42, 0.55))):
            loop[uv_layer].uv = uv

    tail_tip = bm.verts.new((0.0, -0.37, 0.252))
    assign_verts_to_vg([tail_tip], "Tail_Base", vg_map)
    first_row = ring_verts[0]
    for i in range(ang_segs):
        inext = (i + 1) % ang_segs
        v0, u0, w0 = first_row[i]
        v1, u1, w1 = first_row[inext]
        f = bm.faces.new((v1, v0, tail_tip))
        f.smooth = True
        f.material_index = 0
        for loop, uv in zip(f.loops, ((u1, w1), (u0, w0), (0.0, 0.5))):
            loop[uv_layer].uv = uv


def add_ice_fin_shard(bm, p_base_a, p_base_b, p_tip, thickness=0.012, mat_index=3, vg_name=None, vg_map=None):
    va = Vector(p_base_a)
    vb = Vector(p_base_b)
    vt = Vector(p_tip)
    mid = (va + vb + vt) / 3.0

    va_l = bm.verts.new((va.x - thickness, va.y, va.z))
    va_r = bm.verts.new((va.x + thickness, va.y, va.z))
    vb_l = bm.verts.new((vb.x - thickness, vb.y, vb.z))
    vb_r = bm.verts.new((vb.x + thickness, vb.y, vb.z))
    vt_c = bm.verts.new((vt.x, vt.y, vt.z))
    vm_l = bm.verts.new((mid.x - thickness * 1.15, mid.y, mid.z))
    vm_r = bm.verts.new((mid.x + thickness * 1.15, mid.y, mid.z))

    verts = [va_l, va_r, vb_l, vb_r, vt_c, vm_l, vm_r]
    tris = [
        (va_l, vb_l, vm_l), (vb_l, vt_c, vm_l), (vt_c, va_l, vm_l),
        (vb_r, va_r, vm_r), (vt_c, vb_r, vm_r), (va_r, vt_c, vm_r),
        (va_l, va_r, vt_c), (vb_r, vb_l, vt_c),
        (va_r, va_l, vb_l), (va_r, vb_l, vb_r),
    ]
    for tri in tris:
        try:
            f = bm.faces.new(tri)
            f.material_index = mat_index
            f.smooth = False
        except ValueError:
            pass
    assign_verts_to_vg(verts, vg_name, vg_map)
    return verts


def add_curved_tooth(bm, base_pos, tip_pos, base_r=0.009, mat_index=4, vg_name=None, vg_map=None):
    v0 = Vector(base_pos)
    v1 = Vector(tip_pos)
    d = v1 - v0
    length = d.length
    if length < 1e-4:
        return
    ret = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=True, segments=6, radius1=base_r, radius2=0.001, depth=length)
    verts = ret["verts"]
    mid = (v0 + v1) * 0.5
    quat = Vector((0.0, 0.0, 1.0)).rotation_difference(d.normalized())
    xf = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
    for v in verts:
        v.co = xf @ v.co
    vset = set(verts)
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_index
            f.smooth = False
    assign_verts_to_vg(verts, vg_name, vg_map)


def build_piranha_mesh_and_weights():
    img_alb, img_nrm = generate_piranha_scale_textures(256)

    # Materials (indices 0..6):
    # 0: Textured Armored Scales (back/flank/belly gradient + fish scale normal map)
    # 1: Pale icy under-jaw
    # 2: Deep dark slate-teal brow & armor plates
    # 3: Bright crystalline ice fins
    # 4: Razor ivory/ice fangs
    # 5: Dark mouth interior
    # 6: Glowing frost-cyan eyes
    mat_scale = create_textured_scale_material("Piranha_BodyScale_Mat", img_alb, img_nrm)
    mat_belly = create_material("Piranha_Belly_Mat", (0.68, 0.79, 0.86), metallic=0.05, roughness=0.48)
    mat_dorsal = create_material("Piranha_DorsalDark_Mat", (0.11, 0.19, 0.27), metallic=0.18, roughness=0.40)
    mat_icefin = create_material("Piranha_IceCrystalFin_Mat", (0.58, 0.86, 0.98), metallic=0.08, roughness=0.18, emission_color=(0.30, 0.75, 0.95), emission_strength=0.45)
    mat_fang = create_material("Piranha_Fang_Mat", (0.88, 0.94, 0.99), metallic=0.05, roughness=0.22)
    mat_mouth = create_material("Piranha_MouthInterior_Mat", (0.14, 0.05, 0.08), metallic=0.0, roughness=0.75)
    mat_eye = create_material("Piranha_Eye_Mat", (0.35, 0.95, 1.00), metallic=0.0, roughness=0.15, emission_color=(0.35, 0.95, 1.00), emission_strength=2.8)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    vg_verts = {}

    # 1. Main Sculpted Textured Torso
    add_sculpted_piranha_torso(bm, uv_layer, vg_verts)

    # 2. Fierce Angled Brow Ridges, Sleek Gill Operculum Plates & Recessed Mouth Cavity
    for side, sx in (("L", -1.0), ("R", 1.0)):
        # Sharp angry V-angled brow ridge over each eye
        add_ice_fin_shard(
            bm,
            (sx * 0.042, 0.345, 0.326),
            (sx * 0.055, 0.270, 0.348),
            (sx * 0.072, 0.245, 0.362),
            thickness=0.011,
            mat_index=2,
            vg_name="Head",
            vg_map=vg_verts,
        )
        # Sleek, tucked cheek/gill armor plate (flares out during bite!)
        add_ellipsoid(
            bm,
            (sx * 0.068, 0.215, 0.258),
            (0.013, 0.054, 0.078),
            segments=12,
            rings=8,
            mat_index=2,
            rot_euler=(0.08, sx * 0.12, sx * -0.14),
            vg_name=f"Gill_{side}",
            vg_map=vg_verts,
        )
        # Fierce glowing frost-cyan eye + dark orbital ring
        add_ellipsoid(bm, (sx * 0.056, 0.305, 0.308), (0.015, 0.024, 0.022), segments=10, rings=8, mat_index=2, vg_name="Head", vg_map=vg_verts)
        add_ellipsoid(bm, (sx * 0.062, 0.308, 0.308), (0.011, 0.018, 0.018), segments=12, rings=8, mat_index=6, vg_name="Head", vg_map=vg_verts)

    # Recessed dark mouth interior palate (tucked cleanly inside upper & lower jaws)
    add_ellipsoid(bm, (0.0, 0.315, 0.252), (0.032, 0.058, 0.026), segments=10, rings=8, mat_index=5, rot_euler=(-0.05, 0, 0), vg_name="Head", vg_map=vg_verts)

    # 3. Upper Razor Fangs (widened slightly along upper jaw rim)
    upper_teeth_pts = [
        ( 0.000, 0.388, 0.256,  0.000, 0.384, 0.226, 0.008),
        (-0.018, 0.380, 0.254, -0.019, 0.376, 0.224, 0.009),
        ( 0.018, 0.380, 0.254,  0.019, 0.376, 0.224, 0.009),
        (-0.034, 0.362, 0.250, -0.035, 0.358, 0.225, 0.008),
        ( 0.034, 0.362, 0.250,  0.035, 0.358, 0.225, 0.008),
        (-0.044, 0.338, 0.246, -0.044, 0.334, 0.226, 0.007),
        ( 0.044, 0.338, 0.246,  0.044, 0.334, 0.226, 0.007),
    ]
    for bx, by, bz, tx, ty, tz, r in upper_teeth_pts:
        add_curved_tooth(bm, (bx, by, bz), (tx, ty, tz), base_r=r, mat_index=4, vg_name="Head", vg_map=vg_verts)

    # 4. Prominent Underbite Lower Jaw + Lower Razor Fangs
    add_ellipsoid(bm, (0.0, 0.345, 0.194), (0.052, 0.102, 0.036), segments=14, rings=10, mat_index=1, rot_euler=(-0.18, 0, 0), vg_name="Jaw_Lower", vg_map=vg_verts)
    add_ellipsoid(bm, (0.0, 0.338, 0.214), (0.036, 0.064, 0.015), segments=10, rings=8, mat_index=5, rot_euler=(-0.16, 0, 0), vg_name="Jaw_Lower", vg_map=vg_verts)

    lower_teeth_pts = [
        ( 0.000, 0.416, 0.220,  0.000, 0.410, 0.256, 0.009),
        (-0.018, 0.408, 0.217, -0.018, 0.402, 0.253, 0.010),
        ( 0.018, 0.408, 0.217,  0.018, 0.402, 0.253, 0.010),
        (-0.035, 0.386, 0.212, -0.035, 0.380, 0.244, 0.009),
        ( 0.035, 0.386, 0.212,  0.035, 0.380, 0.244, 0.009),
        (-0.045, 0.358, 0.207, -0.045, 0.352, 0.236, 0.007),
        ( 0.045, 0.358, 0.207,  0.045, 0.352, 0.236, 0.007),
    ]
    for bx, by, bz, tx, ty, tz, r in lower_teeth_pts:
        add_curved_tooth(bm, (bx, by, bz), (tx, ty, tz), base_r=r, mat_index=4, vg_name="Jaw_Lower", vg_map=vg_verts)

    # 5. Jagged Crystalline Ice Dorsal Fin (5 sharp crystal spikes along the back)
    dorsal_shards = [
        ((0.0,  0.14, 0.415), (0.0,  0.07, 0.420), (0.0,  0.05, 0.540)),
        ((0.0,  0.08, 0.420), (0.0,  0.00, 0.418), (0.0, -0.04, 0.595)),
        ((0.0,  0.01, 0.415), (0.0, -0.07, 0.398), (0.0, -0.12, 0.565)),
        ((0.0, -0.06, 0.395), (0.0, -0.14, 0.370), (0.0, -0.20, 0.510)),
        ((0.0, -0.13, 0.365), (0.0, -0.20, 0.335), (0.0, -0.26, 0.435)),
    ]
    for a, b, tip in dorsal_shards:
        add_ice_fin_shard(bm, a, b, tip, thickness=0.014, mat_index=3, vg_name="Dorsal_Fin", vg_map=vg_verts)

    add_ice_fin_shard(bm, (0.0, -0.22, 0.325), (0.0, -0.28, 0.305), (0.0, -0.32, 0.365), thickness=0.008, mat_index=3, vg_name="Tail_Base", vg_map=vg_verts)

    # 6. Pelvic & Anal Ice Fins
    add_ice_fin_shard(bm, (0.0,  0.03, 0.112), (0.0, -0.05, 0.122), (0.0, -0.08, 0.035), thickness=0.009, mat_index=3, vg_name="Body_Center", vg_map=vg_verts)
    add_ice_fin_shard(bm, (0.0, -0.09, 0.130), (0.0, -0.21, 0.165), (0.0, -0.24, 0.065), thickness=0.010, mat_index=3, vg_name="Body_Mid", vg_map=vg_verts)

    # 7. Pectoral Ice-Blade Fins
    for side, sx in (("L", -1.0), ("R", 1.0)):
        add_ice_fin_shard(
            bm,
            (sx * 0.078, 0.15, 0.215),
            (sx * 0.074, 0.08, 0.195),
            (sx * 0.225, -0.01, 0.145),
            thickness=0.008,
            mat_index=3,
            vg_name=f"Pectoral_{side}",
            vg_map=vg_verts,
        )
        add_ice_fin_shard(
            bm,
            (sx * 0.076, 0.11, 0.202),
            (sx * 0.068, 0.04, 0.188),
            (sx * 0.185, -0.06, 0.175),
            thickness=0.007,
            mat_index=3,
            vg_name=f"Pectoral_{side}",
            vg_map=vg_verts,
        )

    # 8. Forked Jagged Ice Tail Fin
    add_ice_fin_shard(bm, (0.0, -0.34, 0.275), (0.0, -0.36, 0.245), (0.0, -0.56, 0.435), thickness=0.011, mat_index=3, vg_name="Tail_Fin", vg_map=vg_verts)
    add_ice_fin_shard(bm, (0.0, -0.34, 0.260), (0.0, -0.36, 0.235), (0.0, -0.50, 0.320), thickness=0.009, mat_index=3, vg_name="Tail_Fin", vg_map=vg_verts)
    add_ice_fin_shard(bm, (0.0, -0.35, 0.250), (0.0, -0.36, 0.235), (0.0, -0.48, 0.240), thickness=0.008, mat_index=3, vg_name="Tail_Fin", vg_map=vg_verts)
    add_ice_fin_shard(bm, (0.0, -0.34, 0.240), (0.0, -0.36, 0.220), (0.0, -0.55, 0.075), thickness=0.011, mat_index=3, vg_name="Tail_Fin", vg_map=vg_verts)

    # Rotate 180 deg around Z so Piranha faces -Y in Blender (mapping cleanly to +Z forward in Unity FBX!)
    rot_z_180 = Matrix.Rotation(math.pi, 4, "Z")
    bmesh.ops.transform(bm, matrix=rot_z_180, verts=bm.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new("Frost_Piranha_Mesh")
    bm.to_mesh(mesh)

    for m in (mat_scale, mat_belly, mat_dorsal, mat_icefin, mat_fang, mat_mouth, mat_eye):
        mesh.materials.append(m)

    obj = bpy.data.objects.new("Frost_Piranha", mesh)
    bpy.context.collection.objects.link(obj)

    bm.verts.ensure_lookup_table()
    vert_index_map = {v: i for i, v in enumerate(bm.verts)}
    for vg_name, verts in vg_verts.items():
        vg = obj.vertex_groups.new(name=vg_name)
        indices = [vert_index_map[v] for v in verts]
        vg.add(indices, 1.0, "REPLACE")

    bm.free()
    return obj


def build_armature():
    arm_data = bpy.data.armatures.new("Frost_Piranha_Armature_Data")
    arm_obj = bpy.data.objects.new("Frost_Piranha_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones

    def make_bone(name, head, tail, parent=None, connected=False):
        b = eb.new(name)
        b.head = Vector((-head[0], -head[1], head[2]))
        b.tail = Vector((-tail[0], -tail[1], tail[2]))
        if parent is not None:
            b.parent = parent
            b.use_connect = connected
        return b

    b_root = make_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.12, 0.0))
    b_body = make_bone("Body_Center", (0.0, 0.04, 0.27), (0.0, 0.16, 0.27), b_root)
    b_head = make_bone("Head", (0.0, 0.16, 0.27), (0.0, 0.39, 0.28), b_body, connected=True)
    # Jaw_Lower local +X tilts jaw DOWNWARD when positive!
    make_bone("Jaw_Lower", (0.0, 0.25, 0.21), (0.0, 0.41, 0.20), b_head)

    make_bone("Dorsal_Fin", (0.0, 0.02, 0.41), (0.0, -0.06, 0.56), b_body)

    b_mid = make_bone("Body_Mid", (0.0, -0.02, 0.27), (0.0, -0.18, 0.26), b_body)
    b_tail_base = make_bone("Tail_Base", (0.0, -0.18, 0.26), (0.0, -0.35, 0.25), b_mid, connected=True)
    make_bone("Tail_Fin", (0.0, -0.35, 0.25), (0.0, -0.55, 0.25), b_tail_base, connected=True)

    for side, sx in (("L", -1.0), ("R", 1.0)):
        make_bone(f"Gill_{side}", (sx * 0.065, 0.26, 0.26), (sx * 0.085, 0.15, 0.25), b_head)
        make_bone(f"Pectoral_{side}", (sx * 0.075, 0.12, 0.20), (sx * 0.21, -0.01, 0.15), b_body)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def parent_mesh_to_armature(mesh_obj, arm_obj):
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def key_all_bones(arm_obj, frame):
    for pb in arm_obj.pose.bones:
        pb.keyframe_insert(data_path="location", frame=frame)
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        pb.keyframe_insert(data_path="scale", frame=frame)


def set_rot(arm_obj, name, deg_xyz):
    pb = arm_obj.pose.bones.get(name)
    if pb:
        pb.rotation_euler = tuple(math.radians(a) for a in deg_xyz)


def set_loc(arm_obj, name, loc_xyz):
    pb = arm_obj.pose.bones.get(name)
    if pb:
        pb.location = loc_xyz


def create_animations(arm_obj):
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    actions = []

    # Note on bone axes after 180-deg Z orientation:
    # Jaw_Lower positive X rotation (+deg) opens the jaw DOWNWARD!
    # Head negative X rotation (-deg) pitches snout UPWARD!

    # 1. Piranha_Swim_Idle (0..32 loop)
    act_idle = bpy.data.actions.new("Piranha_Swim_Idle")
    arm_obj.animation_data.action = act_idle
    for f, phase in ((0, 0.0), (8, 1.0), (16, 0.0), (24, -1.0), (32, 0.0)):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Body_Center", (phase * 0.008, 0.0, math.sin(f / 32.0 * math.pi * 2.0) * 0.015))
        set_rot(arm_obj, "Body_Center", (0.0, 0.0, phase * 5.0))
        set_rot(arm_obj, "Head", (0.0, 0.0, -phase * 3.5))
        set_rot(arm_obj, "Body_Mid", (0.0, 0.0, -phase * 11.0))
        set_rot(arm_obj, "Tail_Base", (0.0, 0.0, -phase * 16.0))
        set_rot(arm_obj, "Tail_Fin", (0.0, 0.0, -phase * 22.0))
        set_rot(arm_obj, "Dorsal_Fin", (0.0, phase * 5.0, 0.0))
        set_rot(arm_obj, "Jaw_Lower", (abs(phase) * 7.0 + 3.0, 0.0, 0.0))
        set_rot(arm_obj, "Pectoral_L", (phase * 14.0, 0.0, -phase * 12.0))
        set_rot(arm_obj, "Pectoral_R", (-phase * 14.0, 0.0, -phase * 12.0))
        key_all_bones(arm_obj, f)
    actions.append(act_idle)

    # 2. Piranha_Swim_Chase (0..16 loop)
    act_chase = bpy.data.actions.new("Piranha_Swim_Chase")
    arm_obj.animation_data.action = act_chase
    for f, phase, jaw_open in ((0, 0.0, 6.0), (4, 1.0, 20.0), (8, 0.0, 4.0), (12, -1.0, 18.0), (16, 0.0, 6.0)):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Body_Center", (phase * 0.018, 0.0, 0.0))
        set_rot(arm_obj, "Body_Center", (0.0, 0.0, phase * 9.0))
        set_rot(arm_obj, "Head", (-4.0, 0.0, -phase * 6.0))
        set_rot(arm_obj, "Body_Mid", (0.0, 0.0, -phase * 18.0))
        set_rot(arm_obj, "Tail_Base", (0.0, 0.0, -phase * 26.0))
        set_rot(arm_obj, "Tail_Fin", (0.0, 0.0, -phase * 34.0))
        set_rot(arm_obj, "Jaw_Lower", (jaw_open, 0.0, 0.0))
        set_rot(arm_obj, "Gill_L", (0.0, 0.0, -7.0))
        set_rot(arm_obj, "Gill_R", (0.0, 0.0, 7.0))
        set_rot(arm_obj, "Pectoral_L", (phase * 20.0, 0.0, -14.0))
        set_rot(arm_obj, "Pectoral_R", (-phase * 20.0, 0.0, 14.0))
        key_all_bones(arm_obj, f)
    actions.append(act_chase)

    # 3. Piranha_Bite_Attack (0..18): coil back -> lunge forward jaws wide open (+48 deg) -> snap CHOMP!
    act_bite = bpy.data.actions.new("Piranha_Bite_Attack")
    arm_obj.animation_data.action = act_bite
    bite_keys = [
        # f, fwd_y, up_z, body_rx, head_rx, jaw_rx, gill_z, tail_z, pect_rx
        (0,   0.00,  0.00,   0.0,   0.0,   3.0,  0.0,   0.0,   0.0),
        (4,  -0.07, -0.02, -10.0, -12.0,  32.0, 10.0,  20.0, -25.0),
        (7,   0.15,  0.05,   8.0, -16.0,  48.0, 16.0, -32.0,  22.0),  # Wide open downward jaw lunge!
        (10,  0.24,  0.02,  14.0,   8.0,  -2.0,  8.0,  18.0,  34.0),  # Violent CHOMP shut!
        (14,  0.08,  0.00,   4.0,   4.0,   8.0,  3.0, -10.0,  10.0),
        (18,  0.00,  0.00,   0.0,   0.0,   3.0,  0.0,   0.0,   0.0),
    ]
    for f, by, bz, brx, hrx, jrx, gz, tz, prx in bite_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Body_Center", (0.0, -by, bz))
        set_rot(arm_obj, "Body_Center", (brx, 0.0, 0.0))
        set_rot(arm_obj, "Head", (hrx, 0.0, 0.0))
        set_rot(arm_obj, "Jaw_Lower", (jrx, 0.0, 0.0))
        set_rot(arm_obj, "Gill_L", (0.0, 0.0, -gz))
        set_rot(arm_obj, "Gill_R", (0.0, 0.0, gz))
        set_rot(arm_obj, "Body_Mid", (0.0, 0.0, tz * 0.5))
        set_rot(arm_obj, "Tail_Base", (0.0, 0.0, tz * 0.8))
        set_rot(arm_obj, "Tail_Fin", (0.0, 0.0, tz))
        set_rot(arm_obj, "Pectoral_L", (prx, 0.0, -14.0))
        set_rot(arm_obj, "Pectoral_R", (prx, 0.0, 14.0))
        key_all_bones(arm_obj, f)
    actions.append(act_bite)

    # 4. Piranha_TakeHit (0..12)
    act_hit = bpy.data.actions.new("Piranha_TakeHit")
    arm_obj.animation_data.action = act_hit
    for f, dy, rz, ry, jrx in ((0, 0.0, 0.0, 0.0, 3.0), (4, 0.06, -24.0, 18.0, 26.0), (12, 0.0, 0.0, 0.0, 3.0)):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Body_Center", (0.0, dy, 0.0))
        set_rot(arm_obj, "Body_Center", (0.0, ry, rz))
        set_rot(arm_obj, "Head", (-8.0, 0.0, -rz * 0.5))
        set_rot(arm_obj, "Jaw_Lower", (jrx, 0.0, 0.0))
        set_rot(arm_obj, "Tail_Fin", (0.0, 0.0, rz * 1.1))
        key_all_bones(arm_obj, f)
    actions.append(act_hit)

    # 5. Piranha_Death (0..24)
    act_death = bpy.data.actions.new("Piranha_Death")
    arm_obj.animation_data.action = act_death
    for f, dz, ry, rx, jrx in (
        (0,   0.00,   0.0,  0.0,  3.0),
        (8,   0.03,  65.0, 10.0, 22.0),
        (16,  0.01, 132.0,  6.0, 18.0),
        (24, -0.02, 165.0,  4.0, 16.0),
    ):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Body_Center", (0.0, 0.0, dz))
        set_rot(arm_obj, "Body_Center", (rx, ry, 0.0))
        set_rot(arm_obj, "Jaw_Lower", (jrx, 0.0, 0.0))
        set_rot(arm_obj, "Body_Mid", (0.0, 0.0, 8.0))
        set_rot(arm_obj, "Tail_Fin", (0.0, 0.0, 12.0))
        key_all_bones(arm_obj, f)
    actions.append(act_death)

    while len(arm_obj.animation_data.nla_tracks) > 0:
        arm_obj.animation_data.nla_tracks.remove(arm_obj.animation_data.nla_tracks[0])

    for act in actions:
        act.use_fake_user = True
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = act.name
        start_f = int(round(act.frame_range[0]))
        strip = track.strips.new(act.name, start_f, act)
        strip.name = act.name
        track.mute = False

    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    bpy.context.scene.frame_set(0)


def render_verification_views(arm_obj):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 960
    scene.render.resolution_y = 640
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("PreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.12, 0.19, 0.27, 1.0)
        bg.inputs["Strength"].default_value = 1.1

    sun_data = bpy.data.lights.new("KeySun", type="SUN")
    sun_data.energy = 3.2
    sun_obj = bpy.data.objects.new("KeySun", sun_data)
    sun_obj.rotation_euler = Euler((math.radians(52), math.radians(15), math.radians(38)), "XYZ")
    bpy.context.collection.objects.link(sun_obj)

    fill_data = bpy.data.lights.new("CoolFill", type="AREA")
    fill_data.energy = 60.0
    fill_data.color = (0.65, 0.85, 1.0)
    fill_obj = bpy.data.objects.new("CoolFill", fill_data)
    fill_obj.location = (-1.4, -1.2, 0.9)
    bpy.context.collection.objects.link(fill_obj)

    cam_data = bpy.data.cameras.new("VerifyCam")
    cam_data.lens = 45.0
    cam_obj = bpy.data.objects.new("VerifyCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    target = Vector((0.0, -0.02, 0.27))

    def aim_and_render(cam_pos, out_name):
        cam_obj.location = Vector(cam_pos)
        direction = target - cam_obj.location
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(RENDER_OUT_DIR, out_name)
        bpy.ops.render.render(write_still=True)

    reset_pose(arm_obj)
    aim_and_render((1.25, 0.05, 0.34), "01_side_profile.png")
    aim_and_render((0.82, -0.95, 0.44), "02_three_quarter_front.png")

    arm_obj.animation_data.action = bpy.data.actions.get("Piranha_Bite_Attack")
    scene.frame_set(7)
    bpy.context.view_layer.update()
    aim_and_render((0.72, -0.92, 0.36), "03_bite_attack_open.png")

    arm_obj.animation_data.action = bpy.data.actions.get("Piranha_Swim_Chase")
    scene.frame_set(4)
    bpy.context.view_layer.update()
    aim_and_render((0.15, -0.35, 1.35), "04_top_swim_curve.png")

    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    scene.frame_set(0)
    for tmp in (cam_obj, sun_obj, fill_obj):
        bpy.data.objects.remove(tmp, do_unlink=True)


def export_fbx(mesh_obj, arm_obj):
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    fbx_blend = os.path.join(BLEND_EXPORT_DIR, "Frost_Piranha.fbx")
    fbx_unity = os.path.join(UNITY_EXPORT_DIR, "Frost_Piranha.fbx")

    bpy.ops.export_scene.fbx(
        filepath=fbx_blend,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="AUTO",
        embed_textures=False,
    )
    shutil.copy2(fbx_blend, fbx_unity)
    print(f"SUCCESS: Exported Frost_Piranha.fbx to:\n  1) {fbx_blend}\n  2) {fbx_unity}")


def main():
    clear_scene()
    mesh_obj = build_piranha_mesh_and_weights()
    arm_obj = build_armature()
    parent_mesh_to_armature(mesh_obj, arm_obj)
    create_animations(arm_obj)
    render_verification_views(arm_obj)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved {BLEND_OUT}")
    export_fbx(mesh_obj, arm_obj)


if __name__ == "__main__":
    main()
