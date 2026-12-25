#!/usr/bin/env python3
"""
generate_equipment_and_chests.py
================================
Run with Blender headless:
  /Applications/Blender.app/Contents/MacOS/Blender --background --python Blender/generate_equipment_and_chests.py

Sculpts high-detail dark-fantasy 3D models (Weapons, Armors, Shields, Helms,
Gloves, Boots, Rings, Amulets, HP/MP Flasks, Monster Drops, and 3-tier
animated Treasure Chests), renders transparent studio PNG icons into
Assets/SoloLeveling/Resources/ItemIcons/, and exports Unity-ready FBX meshes
into Assets/SoloLeveling/Resources/LootMeshes/.
"""

import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
ICON_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources", "ItemIcons")
SLOT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources", "SlotIcons")
MESH_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources", "LootMeshes")
os.makedirs(ICON_DIR, exist_ok=True)
os.makedirs(SLOT_DIR, exist_ok=True)
os.makedirs(MESH_DIR, exist_ok=True)


# ---------------------------------------------------------------------------
# Scene & Material Helpers
# ---------------------------------------------------------------------------

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_make_mat(name, base_color, metallic=0.0, roughness=0.45, emission=None, emission_strength=0.0, transmission=0.0, alpha=1.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if "Alpha" in bsdf.inputs:
            bsdf.inputs["Alpha"].default_value = alpha
        if "Transmission Weight" in bsdf.inputs and transmission > 0.0:
            bsdf.inputs["Transmission Weight"].default_value = transmission
        elif "Transmission" in bsdf.inputs and transmission > 0.0:
            bsdf.inputs["Transmission"].default_value = transmission
        if emission is not None and emission_strength > 0.0:
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = emission_strength
    if alpha < 0.99:
        if hasattr(mat, "blend_method"):
            mat.blend_method = "BLEND"
    return mat


def init_materials():
    return {
        "steel": get_or_make_mat("ForgedSteel", (0.58, 0.62, 0.68), metallic=0.92, roughness=0.26),
        "dark_iron": get_or_make_mat("BlackenedIron", (0.14, 0.15, 0.18), metallic=0.88, roughness=0.38),
        "silver": get_or_make_mat("RunedSilver", (0.78, 0.82, 0.88), metallic=0.96, roughness=0.18),
        "gold": get_or_make_mat("TarnishedGold", (0.82, 0.62, 0.24), metallic=0.94, roughness=0.28),
        "bronze": get_or_make_mat("AntiqueBronze", (0.56, 0.39, 0.19), metallic=0.86, roughness=0.34),
        "oak": get_or_make_mat("AgedOak", (0.24, 0.14, 0.08), metallic=0.0, roughness=0.72),
        "dark_oak": get_or_make_mat("CharredOak", (0.14, 0.09, 0.06), metallic=0.0, roughness=0.76),
        "leather": get_or_make_mat("WornLeather", (0.26, 0.13, 0.07), metallic=0.0, roughness=0.62),
        "dark_leather": get_or_make_mat("ShadowLeather", (0.12, 0.09, 0.10), metallic=0.05, roughness=0.58),
        "moss_cloth": get_or_make_mat("RangerMoss", (0.14, 0.27, 0.14), metallic=0.0, roughness=0.82),
        "shadow_cloth": get_or_make_mat("AbyssCloth", (0.14, 0.09, 0.20), metallic=0.05, roughness=0.74),
        "crimson_cloth": get_or_make_mat("CrimsonSilk", (0.48, 0.08, 0.10), metallic=0.05, roughness=0.64),
        "ivory": get_or_make_mat("BoneIvory", (0.84, 0.78, 0.64), metallic=0.0, roughness=0.42),
        "fur_boar": get_or_make_mat("StormhideFur", (0.20, 0.15, 0.12), metallic=0.0, roughness=0.88),
        "fur_hare": get_or_make_mat("HareFur", (0.58, 0.54, 0.44), metallic=0.0, roughness=0.85),
        "glass": get_or_make_mat("FlaskGlass", (0.82, 0.90, 0.96), metallic=0.10, roughness=0.04, transmission=0.0, alpha=0.22),
        "gem_ruby": get_or_make_mat("RubyGem", (0.68, 0.02, 0.05), metallic=0.22, roughness=0.08, emission=(0.68, 0.02, 0.05), emission_strength=0.65),
        "gem_sapphire": get_or_make_mat("SapphireGem", (0.04, 0.24, 0.85), metallic=0.22, roughness=0.08, emission=(0.05, 0.30, 0.90), emission_strength=0.70),
        "gem_emerald": get_or_make_mat("JadeGem", (0.06, 0.62, 0.24), metallic=0.14, roughness=0.10, emission=(0.08, 0.68, 0.26), emission_strength=0.85),
        "gem_void": get_or_make_mat("VoidCrystal", (0.48, 0.10, 0.85), metallic=0.20, roughness=0.08, emission=(0.55, 0.12, 0.92), emission_strength=1.15),
        "gem_amber": get_or_make_mat("StormAmber", (0.88, 0.48, 0.08), metallic=0.18, roughness=0.10, emission=(0.92, 0.52, 0.10), emission_strength=1.05),
    }


def make_mesh_obj(name, bm, mat, loc=(0, 0, 0), rot=(0, 0, 0), parent=None, bevel_width=0.0, subdiv=0, smooth=True):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    for poly in mesh.polygons:
        poly.use_smooth = smooth

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, "XYZ")
    if mat:
        obj.data.materials.append(mat)
    if parent:
        obj.parent = parent

    if bevel_width > 0.0:
        bev = obj.modifiers.new("Bevel", "BEVEL")
        bev.width = bevel_width
        bev.segments = 2
        bev.limit_method = "ANGLE"

    if subdiv > 0:
        sub = obj.modifiers.new("Subsurf", "SUBSURF")
        sub.levels = subdiv
        sub.render_levels = subdiv

    return obj


def bm_box(sx, sy, sz):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
    return bm


def bm_cyl(r_bot, r_top, height, segs=20):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r_bot, radius2=r_top, depth=height)
    return bm


def bm_sphere(r, segs=20, rings=12, scale=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    return bm


def bm_torus(major_r, minor_r, maj_segs=28, min_segs=12):
    bm = bmesh.new()
    verts_rings = []
    for i in range(maj_segs):
        theta = (i / maj_segs) * math.tau
        c_dir = Vector((math.cos(theta), math.sin(theta), 0.0))
        ring = []
        for j in range(min_segs):
            phi = (j / min_segs) * math.tau
            p = c_dir * (major_r + minor_r * math.cos(phi)) + Vector((0, 0, minor_r * math.sin(phi)))
            ring.append(bm.verts.new(p))
        verts_rings.append(ring)
    for i in range(maj_segs):
        r0 = verts_rings[i]
        r1 = verts_rings[(i + 1) % maj_segs]
        for j in range(min_segs):
            jn = (j + 1) % min_segs
            bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
    return bm


def make_root(name):
    empty = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(empty)
    return empty


def add_rivets(parent, mat, points, r=0.018):
    for idx, pt in enumerate(points):
        make_mesh_obj(f"Rivet_{idx}", bm_sphere(r, 10, 8), mat, loc=pt, parent=parent)


# ---------------------------------------------------------------------------
# 1. WEAPONS (Rich Multi-Part Sculpted Dark Fantasy Gear)
# ---------------------------------------------------------------------------

def build_war_axe(mats, double_blade=False, mythic=False):
    root = make_root("WarAxe" if not double_blade else "Greataxe")
    grip_mat = mats["dark_leather"] if mythic else mats["oak"]
    head_mat = mats["dark_iron"] if mythic else mats["steel"]
    edge_mat = mats["silver"]
    trim_mat = mats["gold"] if not mythic else mats["gem_ruby"]

    # Haft + leather wraps + heavy socket collar + spiked pommel
    make_mesh_obj("Haft", bm_cyl(0.034, 0.038, 1.48, 16), grip_mat, loc=(0, 0, 0.10), parent=root, bevel_width=0.003)
    make_mesh_obj("HeadSocket", bm_box(0.11, 0.095, 0.24), mats["dark_iron"], loc=(0, 0, 0.58), parent=root, bevel_width=0.012)
    make_mesh_obj("SocketTrim", bm_torus(0.064, 0.016, 18, 8), mats["gold"], loc=(0, 0, 0.45), parent=root)
    for z in (-0.42, -0.26, -0.10, 0.34):
        make_mesh_obj(f"Collar_{z:.2f}", bm_cyl(0.044, 0.044, 0.052, 16), mats["bronze"], loc=(0, 0, z), parent=root, bevel_width=0.004)
    make_mesh_obj("Pommel", bm_cyl(0.056, 0.022, 0.13, 12), mats["gold"], loc=(0, 0, -0.66), parent=root, bevel_width=0.005)
    make_mesh_obj("TopSpike", bm_cyl(0.038, 0.002, 0.24, 6), mats["silver"], loc=(0, 0, 0.90), parent=root, smooth=False)

    # Crescent Bearded Axe Head(s) solidly socketed at x_in=0.02 into HeadSocket
    sides = [1, -1] if double_blade else [1]
    for s in sides:
        bm = bmesh.new()
        steps = 10
        prof_front = []
        for i in range(steps + 1):
            t = i / steps
            ang = (t - 0.55) * 1.48  # Bearded downward hook
            r_in = 0.020
            r_out = 0.38 if not double_blade else 0.42
            z_flare = math.sin(ang) * r_out * 1.08
            x_out = (math.cos(ang) * 0.92) * r_out * s
            x_in = r_in * s
            z_in = (t - 0.5) * 0.18
            v_in_f = bm.verts.new((x_in, 0.034, z_in))
            v_in_b = bm.verts.new((x_in, -0.034, z_in))
            v_mid_f = bm.verts.new((x_out * 0.68, 0.022, z_flare * 0.84))
            v_mid_b = bm.verts.new((x_out * 0.68, -0.022, z_flare * 0.84))
            v_edge = bm.verts.new((x_out, 0.0, z_flare))
            prof_front.append((v_in_f, v_mid_f, v_edge, v_mid_b, v_in_b))
        for i in range(steps):
            a = prof_front[i]
            b = prof_front[i + 1]
            for k in range(4):
                bm.faces.new((a[k], b[k], b[k + 1], a[k + 1]))
            bm.faces.new((a[4], b[4], b[0], a[0]))
        bm.faces.new(prof_front[0])
        bm.faces.new(list(reversed(prof_front[-1])))
        make_mesh_obj(f"Blade_{s}", bm, head_mat, loc=(0, 0, 0.58), parent=root, bevel_width=0.003, smooth=False)

        # Inlaid bronze/crimson cheek boss & rivets
        make_mesh_obj(f"CheekBoss_{s}", bm_box(0.11, 0.062, 0.11), mats["bronze"], loc=(s * 0.12, 0, 0.58), parent=root, bevel_width=0.008)
        make_mesh_obj(f"RuneCore_{s}", bm_sphere(0.036, 8, 6, (0.75, 0.55, 1.25)), trim_mat, loc=(s * 0.15, 0.0, 0.58), parent=root, smooth=False)

    if not double_blade:
        make_mesh_obj("BackSpike", bm_cyl(0.038, 0.003, 0.18, 6), edge_mat, loc=(-0.11, 0, 0.58), rot=(0, math.radians(-90), 0), parent=root, smooth=False)
    return root


def build_broadsword(mats):
    root = make_root("Broadsword")
    # Fluted double-edged blade
    bm = bmesh.new()
    segs = 10
    rings = []
    for i in range(segs + 1):
        t = i / segs
        z = -0.22 + t * 1.12
        w = 0.075 * (1.0 - 0.18 * t) if t < 0.85 else 0.075 * 0.82 * ((1.0 - t) / 0.15)
        w = max(0.002, w)
        thick = 0.022 * (1.0 - 0.35 * t)
        v0 = bm.verts.new((-w, 0, z))
        v1 = bm.verts.new((0, thick, z))
        v2 = bm.verts.new((w, 0, z))
        v3 = bm.verts.new((0, -thick, z))
        rings.append((v0, v1, v2, v3))
    for i in range(segs):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(4):
            bm.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    make_mesh_obj("Blade", bm, mats["silver"], parent=root, bevel_width=0.003)

    # Central fuller rune strip
    make_mesh_obj("Fuller", bm_box(0.022, 0.028, 0.65), mats["gold"], loc=(0, 0, 0.16), parent=root, bevel_width=0.002)

    # Swept Gothic Crossguard
    for s in (-1, 1):
        make_mesh_obj(f"GuardWing_{s}", bm_box(0.20, 0.055, 0.042), mats["bronze"],
                      loc=(s * 0.10, 0, -0.23), rot=(0, math.radians(-16 * s), 0), parent=root, bevel_width=0.006)
    make_mesh_obj("GuardGem", bm_sphere(0.036, 12, 10, (1.0, 0.55, 1.2)), mats["gem_sapphire"], loc=(0, 0, -0.23), parent=root)

    # Grip & Pommel
    make_mesh_obj("Grip", bm_cyl(0.026, 0.029, 0.30, 14), mats["leather"], loc=(0, 0, -0.39), parent=root)
    make_mesh_obj("Pommel", bm_sphere(0.050, 14, 10, (1.0, 0.72, 1.15)), mats["gold"], loc=(0, 0, -0.57), parent=root)
    return root


def build_bow(mats, longbow=False):
    root = make_root("Longbow" if longbow else "RecurveBow")
    limb_mat = mats["dark_oak"] if longbow else mats["oak"]
    tip_mat = mats["gem_sapphire"] if longbow else mats["bronze"]
    h = 0.78 if longbow else 0.64

    # Curved laminated limbs
    bm = bmesh.new()
    segs = 22
    rings = []
    for i in range(segs + 1):
        t = (i / segs) * 2.0 - 1.0  # -1..1
        z = t * h
        x = 0.14 - (t * t) * 0.24 + math.cos(t * math.pi * 1.3) * (0.04 if not longbow else 0.02)
        if abs(t) > 0.82:
            x += (abs(t) - 0.82) * 0.35
        r_x = 0.026 * (1.0 - 0.45 * abs(t))
        r_y = 0.032 * (1.0 - 0.42 * abs(t))
        ring = []
        for k in range(8):
            ang = (k / 8.0) * math.tau
            ring.append(bm.verts.new((x + math.cos(ang) * r_x, math.sin(ang) * r_y, z)))
        rings.append(ring)
    for i in range(segs):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(8):
            bm.faces.new((r0[k], r0[(k + 1) % 8], r1[(k + 1) % 8], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    make_mesh_obj("Limbs", bm, limb_mat, parent=root, bevel_width=0.002)

    # Leather Riser Grip + Gold Ferrules
    make_mesh_obj("Riser", bm_cyl(0.036, 0.036, 0.22, 14), mats["leather"], loc=(0.17, 0, 0), parent=root)
    for sz in (-1, 1):
        make_mesh_obj(f"TipCap_{sz}", bm_cyl(0.022, 0.005, 0.09, 10), tip_mat, loc=(-0.06, 0, sz * h), rot=(0, math.radians(-30 * sz), 0), parent=root)

    # Bowstring + Nocked Arrow
    make_mesh_obj("String", bm_cyl(0.005, 0.005, h * 1.94, 8), mats["ivory"], loc=(-0.06, 0, 0), parent=root)
    make_mesh_obj("ArrowShaft", bm_cyl(0.009, 0.009, 0.72, 10), mats["ivory"], loc=(0.18, 0, 0), rot=(0, math.radians(90), 0), parent=root)
    make_mesh_obj("ArrowHead", bm_cyl(0.028, 0.001, 0.11, 4), mats["silver"], loc=(0.56, 0, 0), rot=(0, math.radians(90), 0), parent=root)
    return root


def build_shuriken(mats, blades=4, crimson=False):
    root = make_root("Shuriken")
    blade_mat = mats["dark_iron"] if crimson else mats["silver"]
    core_mat = mats["gem_ruby"] if crimson else mats["gold"]

    make_mesh_obj("HubRing", bm_torus(0.11, 0.026, 24, 10), mats["bronze"], rot=(math.radians(90), 0, 0), parent=root)
    make_mesh_obj("Core", bm_torus(0.075, 0.014, 20, 8), core_mat, rot=(math.radians(90), 0, 0), parent=root)

    for i in range(blades):
        ang = (i / blades) * math.tau
        bm = bmesh.new()
        v_base1 = bm.verts.new((0.10, 0.0, -0.055))
        v_base2 = bm.verts.new((0.10, 0.0, 0.055))
        v_ridge_f = bm.verts.new((0.18, 0.022, 0.0))
        v_ridge_b = bm.verts.new((0.18, -0.022, 0.0))
        v_tip = bm.verts.new((0.40, 0.0, -0.06))
        bm.faces.new((v_base1, v_ridge_f, v_tip))
        bm.faces.new((v_base2, v_tip, v_ridge_f))
        bm.faces.new((v_base1, v_tip, v_ridge_b))
        bm.faces.new((v_base2, v_ridge_b, v_tip))
        bm.faces.new((v_base1, v_base2, v_ridge_f))
        bm.faces.new((v_base2, v_base1, v_ridge_b))
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(ang, 3, "Y"))
        make_mesh_obj(f"StarBlade_{i}", bm, blade_mat, parent=root)
    return root


# ---------------------------------------------------------------------------
# 2. ARMORS, HELMS, SHIELDS, GLOVES, BOOTS
# ---------------------------------------------------------------------------

def build_plate_armor(mats, kind="plate"):
    root = make_root(f"Armor_{kind}")
    main_mat = mats["dark_iron"] if kind == "plate" else (mats["leather"] if kind == "leather" else mats["shadow_cloth"])
    sec_mat = mats["steel"] if kind == "plate" else (mats["dark_leather"] if kind == "leather" else mats["dark_iron"])
    trim_mat = mats["gold"] if kind == "plate" else (mats["bronze"] if kind == "leather" else mats["gem_void"])

    # Angular Contoured Cuirass + Keel + Layered Abdominal Lames
    bm = bmesh.new()
    segs_y = 6
    segs_r = 12
    rings = []
    for iy in range(segs_y + 1):
        t = iy / segs_y
        z = -0.24 + t * 0.56
        rx = 0.22 + 0.07 * math.sin(t * math.pi * 0.85)
        ry = 0.13 + 0.05 * math.sin(t * math.pi)
        ring = []
        for ir in range(segs_r):
            ang = (ir / segs_r) * math.tau
            px = math.cos(ang) * rx
            py = math.sin(ang) * ry
            if py < -0.04 and abs(px) < 0.09:
                py -= 0.035 * (1.0 - abs(px) / 0.09)
            ring.append(bm.verts.new((px, py, z)))
        rings.append(ring)
    for iy in range(segs_y):
        r0, r1 = rings[iy], rings[iy + 1]
        for ir in range(segs_r):
            irn = (ir + 1) % segs_r
            bm.faces.new((r0[ir], r0[irn], r1[irn], r1[ir]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    make_mesh_obj("Cuirass", bm, main_mat, parent=root, bevel_width=0.005, smooth=False)

    # Sternum Keel Trim + Diagonal Leather Straps
    make_mesh_obj("SternumKeel", bm_box(0.032, 0.04, 0.44), trim_mat, loc=(0, -0.175, 0.05), parent=root, bevel_width=0.004)
    for s in (-1, 1):
        make_mesh_obj(f"Strap_{s}", bm_box(0.045, 0.24, 0.36), mats["dark_leather"], loc=(s * 0.13, -0.04, 0.12), rot=(0, math.radians(-16 * s), 0), parent=root, bevel_width=0.004)

    # Multi-Layered Flared Pauldrons + Spikes
    for s in (-1, 1):
        make_mesh_obj(f"PauldronUpper_{s}", bm_box(0.24, 0.24, 0.11), sec_mat, loc=(s * 0.31, 0, 0.24), rot=(0, math.radians(-24 * s), 0), parent=root, bevel_width=0.018)
        make_mesh_obj(f"PauldronLower_{s}", bm_box(0.20, 0.21, 0.08), main_mat, loc=(s * 0.34, 0, 0.14), rot=(0, math.radians(-30 * s), 0), parent=root, bevel_width=0.014)
        make_mesh_obj(f"PauldronTrim_{s}", bm_box(0.25, 0.25, 0.025), trim_mat, loc=(s * 0.31, 0, 0.19), rot=(0, math.radians(-24 * s), 0), parent=root, bevel_width=0.004)
        make_mesh_obj(f"PauldronSpike_{s}", bm_cyl(0.032, 0.003, 0.14, 6), trim_mat, loc=(s * 0.36, 0, 0.33), rot=(0, math.radians(-35 * s), 0), parent=root, smooth=False)

    # Articulated Waist Tassets / Lames
    for idx, lz in enumerate((-0.26, -0.34, -0.42)):
        scale_w = 0.44 + idx * 0.03
        make_mesh_obj(f"Fauld_{idx}", bm_box(scale_w, 0.26, 0.072), sec_mat if idx % 2 == 0 else main_mat, loc=(0, 0, lz), parent=root, bevel_width=0.008)

    # High Gorget Collar & Chest Gem Medallion
    make_mesh_obj("Collar", bm_torus(0.145, 0.028, 20, 10), trim_mat, loc=(0, 0, 0.33), parent=root)
    make_mesh_obj("ChestCrest", bm_sphere(0.048, 8, 6, (0.9, 0.55, 1.35)), mats["gem_ruby"] if kind == "plate" else trim_mat, loc=(0, -0.19, 0.12), parent=root, smooth=False)
    make_mesh_obj("WaistBelt", bm_box(0.46, 0.28, 0.065), mats["dark_leather"], loc=(0, 0, -0.20), parent=root, bevel_width=0.008)
    make_mesh_obj("Buckle", bm_box(0.095, 0.04, 0.085), trim_mat, loc=(0, -0.15, -0.20), parent=root, bevel_width=0.006)
    return root


def build_helm(mats, kind="plate"):
    root = make_root(f"Helm_{kind}")
    if kind == "crown":
        make_mesh_obj("Band", bm_torus(0.22, 0.032, 24, 8), mats["dark_iron"], loc=(0, 0, -0.05), parent=root, smooth=False)
        make_mesh_obj("GoldRim", bm_torus(0.225, 0.014, 24, 8), mats["gold"], loc=(0, 0, -0.02), parent=root)
        for i in range(6):
            ang = (i / 6.0) * math.tau
            h = 0.25 if i % 2 == 0 else 0.16
            make_mesh_obj(f"Spire_{i}", bm_cyl(0.042, 0.004, h, 4), mats["silver"],
                          loc=(math.cos(ang) * 0.21, math.sin(ang) * 0.21, h * 0.5 - 0.02), parent=root, smooth=False)
        make_mesh_obj("CrownBezel", bm_box(0.08, 0.05, 0.10), mats["gold"], loc=(0, -0.23, 0.04), parent=root, bevel_width=0.006)
        make_mesh_obj("CrownGem", bm_sphere(0.045, 6, 5, (0.8, 0.6, 1.4)), mats["gem_void"], loc=(0, -0.25, 0.04), parent=root, smooth=False)
        return root

    main_mat = mats["dark_iron"] if kind == "plate" else (mats["moss_cloth"] if kind == "hood" else mats["shadow_cloth"])
    sec_mat = mats["steel"] if kind == "plate" else mats["dark_leather"]
    trim_mat = mats["gold"] if kind == "plate" else (mats["bronze"] if kind == "hood" else mats["gem_ruby"])

    if kind == "plate":
        # Angular Medieval Barbute / Sallet Helm
        make_mesh_obj("CrownDome", bm_sphere(0.23, 12, 8, (0.90, 1.06, 1.08)), sec_mat, loc=(0, 0.01, 0.06), parent=root, bevel_width=0.004, smooth=False)
        make_mesh_obj("BrowVisor", bm_box(0.36, 0.24, 0.10), main_mat, loc=(0, -0.06, 0.05), rot=(math.radians(12), 0, 0), parent=root, bevel_width=0.012)
        make_mesh_obj("BrowTrim", bm_box(0.37, 0.25, 0.026), trim_mat, loc=(0, -0.06, 0.01), rot=(math.radians(12), 0, 0), parent=root, bevel_width=0.004)
        for s in (-1, 1):
            make_mesh_obj(f"CheekPlate_{s}", bm_box(0.08, 0.22, 0.24), main_mat, loc=(s * 0.15, -0.06, -0.10), rot=(0, math.radians(12 * s), 0), parent=root, bevel_width=0.010)
        make_mesh_obj("NoseGuard", bm_box(0.036, 0.06, 0.17), trim_mat, loc=(0, -0.23, -0.05), parent=root, bevel_width=0.005)
        make_mesh_obj("CrestRidge", bm_box(0.042, 0.36, 0.11), trim_mat, loc=(0, 0.03, 0.25), parent=root, bevel_width=0.008)
        make_mesh_obj("NeckSkirt", bm_cyl(0.24, 0.20, 0.12, 12), sec_mat, loc=(0, 0.04, -0.18), parent=root, smooth=False)
        return root

    bm = bm_sphere(0.24, 16, 12, (0.92, 1.04, 1.08))
    make_mesh_obj("Dome", bm, main_mat, loc=(0, 0, 0.04), parent=root, bevel_width=0.004)
    for s in (-1, 1):
        make_mesh_obj(f"Cheek_{s}", bm_box(0.08, 0.20, 0.22), sec_mat, loc=(s * 0.16, -0.05, -0.10), rot=(0, math.radians(10 * s), 0), parent=root, bevel_width=0.012)
    if kind == "cowl":
        make_mesh_obj("Mask", bm_cyl(0.18, 0.19, 0.14, 14), mats["dark_leather"], loc=(0, -0.04, -0.11), parent=root)
        make_mesh_obj("EyeGlow", bm_box(0.16, 0.04, 0.022), trim_mat, loc=(0, -0.21, 0.02), parent=root)
    else:
        make_mesh_obj("HoodBrim", bm_torus(0.21, 0.032, 24, 10), trim_mat, loc=(0, -0.05, 0.02), rot=(math.radians(72), 0, 0), parent=root)
    return root


def build_shield(mats, tower=False):
    root = make_root("TowerShield" if tower else "Buckler")
    if not tower:
        make_mesh_obj("Plate", bm_cyl(0.32, 0.29, 0.055, 24), mats["oak"], rot=(math.radians(90), 0, 0), parent=root, bevel_width=0.006)
        make_mesh_obj("Rim", bm_torus(0.31, 0.030, 28, 10), mats["bronze"], rot=(math.radians(90), 0, 0), parent=root)
        make_mesh_obj("Boss", bm_sphere(0.11, 16, 10, (1, 0.55, 1)), mats["steel"], loc=(0, -0.03, 0), parent=root)
        add_rivets(root, mats["gold"], [(math.cos(a) * 0.26, -0.03, math.sin(a) * 0.26) for a in [i * math.tau / 8 for i in range(8)]], 0.015)
        return root

    # Tall Gothic Heater/Tower Shield with beveled gold rim & faceted crystal boss
    bm = bmesh.new()
    rows = [(-0.46, 0.05), (-0.28, 0.24), (0.0, 0.30), (0.38, 0.28), (0.46, 0.22)]
    rings = []
    for z, w in rows:
        v0 = bm.verts.new((-w, -0.032, z))
        v1 = bm.verts.new((0, -0.058, z))
        v2 = bm.verts.new((w, -0.032, z))
        v3 = bm.verts.new((w, 0.028, z))
        v4 = bm.verts.new((-w, 0.028, z))
        rings.append((v0, v1, v2, v3, v4))
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(5):
            bm.faces.new((r0[k], r0[(k + 1) % 5], r1[(k + 1) % 5], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    make_mesh_obj("ShieldBody", bm, mats["dark_iron"], parent=root, bevel_width=0.008, smooth=False)
    # Perimeter trim ribs
    make_mesh_obj("TopRim", bm_box(0.46, 0.05, 0.045), mats["gold"], loc=(0, -0.02, 0.44), parent=root, bevel_width=0.006)
    for s in (-1, 1):
        make_mesh_obj(f"SideRim_{s}", bm_box(0.04, 0.05, 0.42), mats["gold"], loc=(s * 0.28, -0.02, 0.18), rot=(0, math.radians(5 * s), 0), parent=root, bevel_width=0.005)
    make_mesh_obj("CrossV", bm_box(0.048, 0.028, 0.80), mats["gold"], loc=(0, -0.058, 0.01), parent=root, bevel_width=0.004)
    make_mesh_obj("CrossH", bm_box(0.48, 0.028, 0.048), mats["gold"], loc=(0, -0.058, 0.14), parent=root, bevel_width=0.004)
    make_mesh_obj("BossRing", bm_torus(0.088, 0.018, 16, 8), mats["bronze"], loc=(0, -0.068, 0.14), rot=(math.radians(90), 0, 0), parent=root)
    make_mesh_obj("CenterGem", bm_sphere(0.064, 8, 5, (1.0, 0.55, 1.3)), mats["gem_sapphire"], loc=(0, -0.075, 0.14), parent=root, smooth=False)
    return root


def build_quiver_or_pouch(mats, quiver=True):
    root = make_root("Quiver" if quiver else "SmokePouch")
    if quiver:
        make_mesh_obj("Tube", bm_cyl(0.095, 0.13, 0.62, 16), mats["leather"], rot=(0, math.radians(-14), 0), parent=root, bevel_width=0.004)
        make_mesh_obj("Rim", bm_torus(0.13, 0.020, 20, 8), mats["bronze"], loc=(-0.075, 0, 0.30), rot=(0, math.radians(-14), 0), parent=root)
        for dx, dy in ((-0.04, 0.02), (0.01, -0.03), (0.04, 0.03), (-0.01, 0.0)):
            make_mesh_obj("Arrow", bm_cyl(0.009, 0.009, 0.36, 8), mats["ivory"], loc=(-0.09 + dx, dy, 0.42), rot=(0, math.radians(-14), 0), parent=root)
            make_mesh_obj("Fletch", bm_box(0.045, 0.008, 0.08), mats["gem_emerald"], loc=(-0.12 + dx, dy, 0.55), rot=(0, math.radians(-14), 0), parent=root)
    else:
        make_mesh_obj("Bag", bm_box(0.32, 0.18, 0.34), mats["dark_leather"], loc=(0, 0, -0.04), parent=root, bevel_width=0.024)
        make_mesh_obj("Flap", bm_box(0.34, 0.20, 0.14), mats["shadow_cloth"], loc=(0, -0.01, 0.10), parent=root, bevel_width=0.018)
        make_mesh_obj("Clasp", bm_box(0.08, 0.04, 0.09), mats["gold"], loc=(0, -0.11, 0.03), parent=root, bevel_width=0.006)
    return root


def build_gloves_or_boots(mats, is_boots=False, plate=True):
    root = make_root("Boots" if is_boots else "Gloves")
    main_mat = mats["steel"] if plate else mats["leather"]
    trim_mat = mats["gold"] if plate else mats["bronze"]

    if not is_boots:
        make_mesh_obj("Cuff", bm_cyl(0.11, 0.14, 0.26, 16), main_mat, loc=(0, 0, -0.12), parent=root, bevel_width=0.006)
        make_mesh_obj("Palm", bm_box(0.20, 0.13, 0.20), main_mat, loc=(0, 0, 0.08), parent=root, bevel_width=0.012)
        for i, fx in enumerate((-0.075, -0.025, 0.025, 0.075)):
            make_mesh_obj(f"Finger_{i}", bm_cyl(0.022, 0.018, 0.16, 10), main_mat, loc=(fx, 0, 0.24), parent=root, bevel_width=0.004)
        make_mesh_obj("KnuckleTrim", bm_box(0.21, 0.14, 0.035), trim_mat, loc=(0, 0, 0.15), parent=root, bevel_width=0.004)
    else:
        make_mesh_obj("Shin", bm_cyl(0.11, 0.14, 0.44, 16), main_mat, loc=(-0.05, 0, 0.06), parent=root, bevel_width=0.006)
        make_mesh_obj("Foot", bm_box(0.34, 0.18, 0.14), main_mat, loc=(0.06, 0, -0.14), parent=root, bevel_width=0.018)
        make_mesh_obj("Sole", bm_box(0.35, 0.19, 0.04), mats["dark_iron"], loc=(0.06, 0, -0.21), parent=root, bevel_width=0.005)
        make_mesh_obj("KneeTrim", bm_torus(0.135, 0.018, 20, 8), trim_mat, loc=(-0.05, 0, 0.25), parent=root)
    return root


# ---------------------------------------------------------------------------
# 3. JEWELRY, FLASKS & MONSTER DROPS
# ---------------------------------------------------------------------------

def build_ring(mats, gem_key="gem_ruby", band_key="gold"):
    root = make_root("Ring")
    make_mesh_obj("Band", bm_torus(0.22, 0.055, 28, 12), mats[band_key], rot=(math.radians(72), 0, 0), parent=root)
    make_mesh_obj("Bezel", bm_cyl(0.09, 0.11, 0.06, 8), mats[band_key], loc=(0, -0.06, 0.23), parent=root, bevel_width=0.005)
    make_mesh_obj("Gem", bm_sphere(0.095, 10, 8, (1.0, 0.8, 1.15)), mats[gem_key], loc=(0, -0.07, 0.26), parent=root)
    return root


def build_amulet(mats, kind="jade"):
    root = make_root("Amulet")
    make_mesh_obj("Chain", bm_torus(0.22, 0.016, 28, 8), mats["gold"], loc=(0, 0, 0.12), rot=(math.radians(90), 0, 0), parent=root)
    if kind == "fang":
        make_mesh_obj("Collar", bm_cyl(0.06, 0.06, 0.08, 12), mats["silver"], loc=(0, 0, -0.10), parent=root)
        make_mesh_obj("Fang", bm_cyl(0.052, 0.004, 0.26, 12), mats["ivory"], loc=(0, 0, -0.25), rot=(0, math.radians(12), 0), parent=root)
    else:
        gem = mats["gem_emerald"] if kind == "jade" else mats["gem_sapphire"]
        make_mesh_obj("Frame", bm_torus(0.13, 0.025, 24, 10), mats["gold"], loc=(0, 0, -0.15), rot=(math.radians(90), 0, 0), parent=root)
        make_mesh_obj("Core", bm_sphere(0.11, 14, 10, (1.0, 0.55, 1.25)), gem, loc=(0, 0, -0.15), parent=root)
    return root


def build_flask(mats, kind="life"):
    root = make_root(f"Flask_{kind}")
    liq_mat = mats["gem_ruby"] if kind == "life" else (mats["gem_sapphire"] if kind == "mana" else mats["gem_void"])
    collar_mat = mats["gold"] if kind != "life" else mats["bronze"]

    # Faceted dark-fantasy glass bottle + deep glowing jewel-liquid core + metal filigree cage + cork stopper
    make_mesh_obj("GlassBulb", bm_sphere(0.24, 10, 8, (1.0, 0.85, 1.15)), mats["glass"], loc=(0, 0, -0.08), parent=root, smooth=False)
    make_mesh_obj("Liquid", bm_sphere(0.19, 10, 8, (1.0, 0.85, 0.95)), liq_mat, loc=(0, 0, -0.11), parent=root, smooth=False)
    make_mesh_obj("Neck", bm_cyl(0.085, 0.075, 0.18, 10), mats["glass"], loc=(0, 0, 0.22), parent=root, smooth=False)
    make_mesh_obj("Collar", bm_torus(0.092, 0.024, 18, 8), collar_mat, loc=(0, 0, 0.24), parent=root)
    make_mesh_obj("Harness", bm_torus(0.23, 0.020, 22, 8), mats["dark_leather"], loc=(0, 0, -0.06), parent=root)
    for ang_deg in (-45, 45):
        make_mesh_obj(f"Cage_{ang_deg}", bm_torus(0.235, 0.012, 20, 6), collar_mat, loc=(0, 0, -0.08), rot=(math.radians(82), 0, math.radians(ang_deg)), parent=root)
    make_mesh_obj("Cork", bm_cyl(0.062, 0.072, 0.11, 12), mats["oak"], loc=(0, 0, 0.35), parent=root, bevel_width=0.004)
    return root


def build_material(mats, kind="tusk"):
    root = make_root(f"Mat_{kind}")
    if kind in ("tusk", "horn"):
        mat = mats["ivory"] if kind == "tusk" else mats["gem_sapphire"]
        make_mesh_obj("Base", bm_cyl(0.095, 0.085, 0.14, 14), mats["bronze"], loc=(-0.05, 0, -0.26), parent=root)
        make_mesh_obj("Horn", bm_cyl(0.082, 0.006, 0.56, 14), mat, loc=(0.03, 0, 0.05), rot=(0, math.radians(18), 0), parent=root)
    elif kind in ("pelt", "fur"):
        m = mats["fur_boar"] if kind == "pelt" else mats["fur_hare"]
        make_mesh_obj("Hide", bm_box(0.46, 0.07, 0.52), m, parent=root, bevel_width=0.025, subdiv=1)
        make_mesh_obj("Strap", bm_box(0.48, 0.08, 0.06), mats["leather"], loc=(0, 0, 0.04), parent=root)
    elif kind == "foot":
        make_mesh_obj("Charm", bm_cyl(0.09, 0.12, 0.38, 12), mats["fur_hare"], loc=(0, 0, -0.04), parent=root, bevel_width=0.02)
        make_mesh_obj("Cap", bm_cyl(0.11, 0.09, 0.10, 12), mats["gold"], loc=(0, 0, 0.18), parent=root)
    elif kind == "shard":
        make_mesh_obj("Shard", bm_cyl(0.20, 0.02, 0.48, 5), mats["gem_amber"], parent=root, bevel_width=0.008)
        make_mesh_obj("Trim", bm_torus(0.16, 0.022, 18, 8), mats["bronze"], rot=(math.radians(65), 0, 0), parent=root)
    else:  # monarch_core
        make_mesh_obj("Core", bm_sphere(0.22, 12, 8), mats["gem_void"], parent=root)
        make_mesh_obj("RingA", bm_torus(0.30, 0.024, 24, 8), mats["dark_iron"], rot=(math.radians(55), math.radians(25), 0), parent=root)
        make_mesh_obj("RingB", bm_torus(0.28, 0.020, 24, 8), mats["gold"], rot=(math.radians(-45), math.radians(60), 0), parent=root)
    return root


# ---------------------------------------------------------------------------
# 4. 3D ANIMATED TREASURE CHESTS (Base + LidPivot)
# ---------------------------------------------------------------------------

def build_treasure_chest(mats, tier="iron"):
    root = make_root(f"TreasureChest_{tier}")
    wood_mat = mats["oak"] if tier == "iron" else (mats["dark_oak"] if tier == "gold" else mats["dark_iron"])
    band_mat = mats["dark_iron"] if tier == "iron" else (mats["gold"] if tier == "gold" else mats["silver"])
    gem_mat = mats["bronze"] if tier == "iron" else (mats["gem_sapphire"] if tier == "gold" else mats["gem_void"])

    # Lower Chest Box (width 1.15, depth 0.74, height 0.46)
    make_mesh_obj("ChestBase", bm_box(1.12, 0.72, 0.46), wood_mat, loc=(0, 0, 0.23), parent=root, bevel_width=0.014)
    # Corner feet & horizontal iron/gold bands
    for sx in (-1, 1):
        make_mesh_obj(f"BandBase_{sx}", bm_box(0.09, 0.76, 0.48), band_mat, loc=(sx * 0.40, 0, 0.23), parent=root, bevel_width=0.008)
        for sy in (-1, 1):
            make_mesh_obj(f"Corner_{sx}_{sy}", bm_box(0.11, 0.11, 0.49), band_mat, loc=(sx * 0.54, sy * 0.34, 0.24), parent=root, bevel_width=0.008)

    # Lockplate on front (-Y)
    make_mesh_obj("LockPlate", bm_box(0.18, 0.05, 0.20), band_mat, loc=(0, -0.37, 0.42), parent=root, bevel_width=0.008)
    make_mesh_obj("LockGem", bm_sphere(0.055, 12, 10, (1.0, 0.6, 1.3)), gem_mat, loc=(0, -0.40, 0.42), parent=root)

    # Hinged Lid Pivot at back top (y = +0.36, z = 0.46) so Unity can rotate X open smoothly!
    lid_pivot = bpy.data.objects.new("LidPivot", None)
    bpy.context.scene.collection.objects.link(lid_pivot)
    lid_pivot.parent = root
    lid_pivot.location = Vector((0, 0.36, 0.46))

    # Arched lid barrel along X axis
    lid_bm = bm_cyl(0.37, 0.37, 1.14, 18)
    bmesh.ops.rotate(lid_bm, verts=lid_bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    # Flatten bottom half below z=0
    for v in lid_bm.verts:
        if v.co.z < 0:
            v.co.z = 0.0
    make_mesh_obj("ChestLid", lid_bm, wood_mat, loc=(0, -0.36, 0.0), parent=lid_pivot, bevel_width=0.010)

    for sx in (-1, 1):
        band_bm = bm_cyl(0.385, 0.385, 0.10, 18)
        bmesh.ops.rotate(band_bm, verts=band_bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
        for v in band_bm.verts:
            if v.co.z < 0:
                v.co.z = 0.0
        make_mesh_obj(f"LidBand_{sx}", band_bm, band_mat, loc=(sx * 0.40, -0.36, 0.0), parent=lid_pivot, bevel_width=0.006)

    return root


# ---------------------------------------------------------------------------
# Studio Lighting, Render & Export
# ---------------------------------------------------------------------------

def setup_studio(scene):
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.04, 0.06, 1.0)
        bg.inputs["Strength"].default_value = 0.9

    def add_light(name, loc, target, energy, color, size=2.4):
        ldata = bpy.data.lights.new(name=name, type="AREA")
        ldata.energy = energy
        ldata.color = color
        ldata.size = size
        lobj = bpy.data.objects.new(name, ldata)
        scene.collection.objects.link(lobj)
        lobj.location = Vector(loc)
        lobj.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        return lobj

    add_light("Key", (-1.8, -2.5, 2.0), (0, 0, 0), 260.0, (1.0, 0.93, 0.82))
    add_light("Fill", (2.2, -2.0, 0.6), (0, 0, 0), 110.0, (0.55, 0.78, 1.0))
    add_light("Rim", (0.2, 2.6, 1.8), (0, 0, 0), 320.0, (0.95, 0.86, 0.72))

    cdata = bpy.data.cameras.new("StudioCam")
    cdata.lens = 52.0
    cobj = bpy.data.objects.new("StudioCam", cdata)
    scene.collection.objects.link(cobj)
    scene.camera = cobj

    import addon_utils
    try:
        addon_utils.enable("cycles")
    except Exception:
        pass
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24
    scene.cycles.use_adaptive_sampling = True
    try:
        scene.cycles.use_denoising = True
    except Exception:
        pass
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transmission_bounces = 4
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    return cobj


def compute_hierarchy_bounds(root_obj):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    pts = []
    for obj in [root_obj] + list(root_obj.children_recursive):
        if obj.type != "MESH":
            continue
        eval_obj = obj.evaluated_get(depsgraph)
        for corner in eval_obj.bound_box:
            pts.append(eval_obj.matrix_world @ Vector(corner))
    if not pts:
        return Vector((0, 0, 0)), Vector((1, 1, 1))
    min_v = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    max_v = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return (min_v + max_v) * 0.5, (max_v - min_v)


def render_icon(root_obj, cam_obj, filename, res_x, res_y, view_rot=(18, 0, -24), out_dir=None):
    scene = bpy.context.scene
    root_obj.rotation_euler = Euler([math.radians(a) for a in view_rot], "XYZ")
    bpy.context.view_layer.update()

    center, size = compute_hierarchy_bounds(root_obj)
    max_dim = max(size.x, size.y, size.z, 0.35)
    aspect = res_x / max(1, res_y)
    dist = max_dim * (1.72 if aspect >= 1.0 else 1.85)
    cam_pos = center + Vector((0.0, -dist, max_dim * 0.14))
    cam_obj.location = cam_pos
    cam_obj.rotation_euler = (center - cam_pos).to_track_quat("-Z", "Y").to_euler()

    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.filepath = os.path.join(out_dir or ICON_DIR, filename)
    bpy.ops.render.render(write_still=True)


def apply_engraved_relief_material(root_obj, mat):
    for obj in [root_obj] + list(root_obj.children_recursive):
        if obj.type != "MESH":
            continue
        obj.data.materials.clear()
        obj.data.materials.append(mat)


def export_fbx(root_obj, fbx_name):
    root_obj.rotation_euler = Euler((0, 0, 0), "XYZ")
    bpy.ops.object.select_all(action="DESELECT")
    for obj in [root_obj] + list(root_obj.children_recursive):
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root_obj
    out_path = os.path.join(MESH_DIR, fbx_name)
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        apply_scale_options="FBX_SCALE_UNITS",
        object_types={"EMPTY", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        axis_forward="-Z",
        axis_up="Y",
    )


def delete_hierarchy(root_obj):
    objs = list(root_obj.children_recursive) + [root_obj]
    for o in objs:
        bpy.data.objects.remove(o, do_unlink=True)


def main():
    clear_scene()
    scene = bpy.context.scene
    mats = init_materials()
    cam = setup_studio(scene)

    specs = [
        # Weapons (export FBX + render icons)
        ("WarAxe", lambda: build_war_axe(mats, double_blade=False, mythic=False), "WarAxe.png", 256, 384, (10, -25, 16), "Weapon_WarAxe_Drop.fbx"),
        ("Greataxe", lambda: build_war_axe(mats, double_blade=True, mythic=True), "Greataxe.png", 256, 384, (12, -18, 14), "Weapon_Greataxe_Drop.fbx"),
        ("Broadsword", lambda: build_broadsword(mats), "Broadsword.png", 192, 384, (10, -22, 18), "Weapon_Broadsword_Drop.fbx"),
        ("RecurveBow", lambda: build_bow(mats, longbow=False), "RecurveBow.png", 256, 384, (14, 0, -22), "Weapon_RecurveBow_Drop.fbx"),
        ("Longbow", lambda: build_bow(mats, longbow=True), "Longbow.png", 256, 384, (14, 0, -22), "Weapon_Longbow_Drop.fbx"),
        ("Shuriken", lambda: build_shuriken(mats, blades=4, crimson=False), "Shuriken.png", 256, 256, (28, 0, -18), "Weapon_Shuriken_Drop.fbx"),
        ("TwinBlades", lambda: build_shuriken(mats, blades=6, crimson=True), "TwinBlades.png", 256, 256, (28, 0, -18), None),

        # Off-Hands
        ("Buckler", lambda: build_shield(mats, tower=False), "Buckler.png", 256, 256, (18, 0, -24), None),
        ("TowerShield", lambda: build_shield(mats, tower=True), "TowerShield.png", 256, 384, (14, 0, -22), "Armor_TowerShield_Drop.fbx"),
        ("Quiver", lambda: build_quiver_or_pouch(mats, quiver=True), "Quiver.png", 192, 384, (16, 0, -22), None),
        ("SmokePouch", lambda: build_quiver_or_pouch(mats, quiver=False), "SmokePouch.png", 256, 256, (18, 0, -24), None),

        # Armors & Helms
        ("PlateArmor", lambda: build_plate_armor(mats, "plate"), "PlateArmor.png", 256, 384, (16, 0, -18), "Armor_Plate_Drop.fbx"),
        ("LeatherJerkin", lambda: build_plate_armor(mats, "leather"), "LeatherJerkin.png", 256, 384, (16, 0, -18), None),
        ("ShadowShroud", lambda: build_plate_armor(mats, "shadow"), "ShadowShroud.png", 256, 384, (16, 0, -18), None),
        ("PlateHelm", lambda: build_helm(mats, "plate"), "PlateHelm.png", 256, 256, (18, 0, -26), "Armor_PlateHelm_Drop.fbx"),
        ("MonarchCrown", lambda: build_helm(mats, "crown"), "MonarchCrown.png", 256, 256, (22, 0, -20), None),
        ("RangerHood", lambda: build_helm(mats, "hood"), "RangerHood.png", 256, 256, (18, 0, -26), None),
        ("NinjaCowl", lambda: build_helm(mats, "cowl"), "NinjaCowl.png", 256, 256, (18, 0, -26), None),
        ("Gauntlets", lambda: build_gloves_or_boots(mats, is_boots=False, plate=True), "Gauntlets.png", 256, 256, (22, 0, -24), None),
        ("Bracers", lambda: build_gloves_or_boots(mats, is_boots=False, plate=False), "Bracers.png", 256, 256, (22, 0, -24), None),
        ("Greaves", lambda: build_gloves_or_boots(mats, is_boots=True, plate=True), "Greaves.png", 256, 256, (18, 0, -26), None),
        ("Boots", lambda: build_gloves_or_boots(mats, is_boots=True, plate=False), "Boots.png", 256, 256, (18, 0, -26), None),

        # Jewelry
        ("IronRing", lambda: build_ring(mats, "gem_emerald", "steel"), "IronRing.png", 256, 256, (22, 0, -24), None),
        ("RubyRing", lambda: build_ring(mats, "gem_ruby", "gold"), "RubyRing.png", 256, 256, (22, 0, -24), None),
        ("SapphireRing", lambda: build_ring(mats, "gem_sapphire", "silver"), "SapphireRing.png", 256, 256, (22, 0, -24), None),
        ("ObsidianRing", lambda: build_ring(mats, "gem_void", "dark_iron"), "ObsidianRing.png", 256, 256, (22, 0, -24), None),
        ("JadeAmulet", lambda: build_amulet(mats, "jade"), "JadeAmulet.png", 256, 256, (16, 0, -14), None),
        ("FangPendant", lambda: build_amulet(mats, "fang"), "FangPendant.png", 256, 256, (16, 0, -14), None),
        ("StormAmulet", lambda: build_amulet(mats, "storm"), "StormAmulet.png", 256, 256, (16, 0, -14), None),

        # Flasks (HP & MP & Elixir)
        ("LifeFlask", lambda: build_flask(mats, "life"), "LifeFlask.png", 256, 384, (16, 0, -18), None),
        ("ManaFlask", lambda: build_flask(mats, "mana"), "ManaFlask.png", 256, 384, (16, 0, -18), None),
        ("AwakeningElixir", lambda: build_flask(mats, "elixir"), "AwakeningElixir.png", 256, 384, (16, 0, -18), None),

        # Monster Drops
        ("BoarTusk", lambda: build_material(mats, "tusk"), "BoarTusk.png", 192, 384, (18, 0, -20), None),
        ("AlphaHorn", lambda: build_material(mats, "horn"), "AlphaHorn.png", 192, 384, (18, 0, -20), None),
        ("BoarPelt", lambda: build_material(mats, "pelt"), "BoarPelt.png", 256, 256, (22, 0, -22), None),
        ("HareFur", lambda: build_material(mats, "fur"), "HareFur.png", 256, 256, (22, 0, -22), None),
        ("RabbitFoot", lambda: build_material(mats, "foot"), "RabbitFoot.png", 256, 256, (18, 0, -18), None),
        ("TemplarShard", lambda: build_material(mats, "shard"), "TemplarShard.png", 256, 256, (22, 0, -22), None),
        ("MonarchCore", lambda: build_material(mats, "core"), "MonarchCore.png", 256, 256, (22, 0, -22), None),

        # 3D Treasure Chests (FBX exports)
        ("ChestIron", lambda: build_treasure_chest(mats, "iron"), None, 0, 0, (0, 0, 0), "TreasureChest_Iron.fbx"),
        ("ChestGold", lambda: build_treasure_chest(mats, "gold"), None, 0, 0, (0, 0, 0), "TreasureChest_Gold.fbx"),
        ("ChestMythic", lambda: build_treasure_chest(mats, "mythic"), None, 0, 0, (0, 0, 0), "TreasureChest_Mythic.fbx"),
    ]

    for label, builder, icon_name, rx, ry, rot_deg, fbx_name in specs:
        obj = builder()
        if fbx_name:
            export_fbx(obj, fbx_name)
        if icon_name:
            render_icon(obj, cam, icon_name, rx, ry, rot_deg)
        delete_hierarchy(obj)
        print(f"[BlenderGear] Built {label}")

    # Sculpted 3D Engraved Bronze-Slate Slot Watermarks for empty Paperdoll sockets
    engraved_mat = get_or_make_mat("EngravedBronzeRelief", (0.48, 0.40, 0.25), metallic=0.68, roughness=0.46)
    slot_specs = [
        ("Slot_Helm.png", lambda: build_helm(mats, "plate"), 256, 256, (10, 0, -18)),
        ("Slot_BodyArmor.png", lambda: build_plate_armor(mats, "plate"), 256, 384, (8, 0, -10)),
        ("Slot_MainHand.png", lambda: build_broadsword(mats), 256, 384, (8, -28, 12)),
        ("Slot_OffHand.png", lambda: build_shield(mats, tower=True), 256, 384, (8, 0, -14)),
        ("Slot_Gloves.png", lambda: build_gloves_or_boots(mats, is_boots=False, plate=True), 256, 256, (16, 0, -18)),
        ("Slot_Boots.png", lambda: build_gloves_or_boots(mats, is_boots=True, plate=True), 256, 256, (12, 0, -20)),
        ("Slot_Ring.png", lambda: build_ring(mats, "gem_ruby", "gold"), 256, 256, (18, 0, -18)),
        ("Slot_Amulet.png", lambda: build_amulet(mats, "jade"), 256, 256, (10, 0, -10)),
        ("Slot_HealthFlask.png", lambda: build_flask(mats, "life"), 256, 384, (10, 0, -12)),
        ("Slot_ManaFlask.png", lambda: build_flask(mats, "mana"), 256, 384, (10, 0, -12)),
    ]
    for s_name, s_builder, rx, ry, rot_deg in slot_specs:
        obj = s_builder()
        apply_engraved_relief_material(obj, engraved_mat)
        render_icon(obj, cam, s_name, rx, ry, rot_deg, out_dir=SLOT_DIR)
        delete_hierarchy(obj)
        print(f"[BlenderSlot] Rendered {s_name}")

    print("DONE: All Blender 3D equipment icons, slot reliefs, and FBX loot/chest meshes generated!")


if __name__ == "__main__":
    main()
