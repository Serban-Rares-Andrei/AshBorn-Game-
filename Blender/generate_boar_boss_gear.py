#!/usr/bin/env python3
"""
generate_boar_boss_gear.py
==========================
Run headless with Blender 5.3:
  "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python Blender/generate_boar_boss_gear.py

Sculpts 4 custom Gorgoroth (Boar Boss) themed 3D equipment pieces:
  1. Weapon_BoarTuskAxe_Drop.fbx       + BoarTuskAxe.png       (Knight: Obsidian boar-skull & twin siege-tusk war axe)
  2. Weapon_BoarTuskBow_Drop.fbx       + BoarTuskBow.png       (Archer: Twin giant curved boar-tusk limbs & fur-wrapped skull riser bow)
  3. Weapon_BoarTuskShuriken_Drop.fbx  + BoarTuskShuriken.png  (Ninja: 4-fang curved boar-tusk cyclone shuriken with fur & nose-ring hub)
  4. Armor_BoarFur_Drop.fbx            + BoarFurArmor.png      (All Classes: Shaggy dark Stormhide boar-fur mantle, tusk pauldrons & leather/obsidian cuirass)

Also renders a 2x2 verification contact sheet to Blender/Renders/boar_boss_gear_sheet.png.
"""

import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
ICON_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources", "ItemIcons")
MESH_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources", "LootMeshes")
EQUIPPED_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources", "EquippedMeshes")
RENDER_DIR = os.path.join(SCRIPT_DIR, "Renders")

os.makedirs(ICON_DIR, exist_ok=True)
os.makedirs(MESH_DIR, exist_ok=True)
os.makedirs(EQUIPPED_DIR, exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_make_mat(name, base_color, metallic=0.0, roughness=0.5, emission=None, emission_strength=0.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission is not None and emission_strength > 0.0:
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def init_boar_materials():
    return {
        "obsidian_iron": get_or_make_mat("Boar_ObsidianIron", (0.10, 0.10, 0.13), metallic=0.88, roughness=0.34),
        "forged_edge": get_or_make_mat("Boar_ForgedSteelEdge", (0.64, 0.67, 0.72), metallic=0.95, roughness=0.20),
        "ivory_tusk": get_or_make_mat("Boar_SiegeIvory", (0.86, 0.79, 0.63), metallic=0.04, roughness=0.36),
        "tusk_root": get_or_make_mat("Boar_TuskRootDark", (0.42, 0.33, 0.22), metallic=0.02, roughness=0.58),
        "boar_fur": get_or_make_mat("Boar_StormFur", (0.11, 0.072, 0.048), metallic=0.0, roughness=0.92),
        "boar_fur_tip": get_or_make_mat("Boar_GrizzledFur", (0.21, 0.145, 0.098), metallic=0.0, roughness=0.88),
        "boar_mane": get_or_make_mat("Boar_BristleMane", (0.055, 0.038, 0.030), metallic=0.0, roughness=0.95),
        "dark_leather": get_or_make_mat("Boar_DarkLeather", (0.22, 0.11, 0.06), metallic=0.02, roughness=0.64),
        "bronze_ring": get_or_make_mat("Boar_BronzeGold", (0.74, 0.52, 0.20), metallic=0.90, roughness=0.28),
        "molten_rune": get_or_make_mat(
            "Boar_StormRuneGlow",
            (1.0, 0.46, 0.12),
            metallic=0.10,
            roughness=0.15,
            emission=(1.0, 0.42, 0.10),
            emission_strength=2.2,
        ),
        "storm_sinew": get_or_make_mat(
            "Boar_StormSinew",
            (0.95, 0.76, 0.42),
            metallic=0.15,
            roughness=0.25,
            emission=(0.95, 0.58, 0.18),
            emission_strength=1.1,
        ),
        "spin_blur": get_or_make_mat(
            "Boar_SpinBlur_Mat",
            (1.0, 0.48, 0.14),
            metallic=0.0,
            roughness=0.20,
            emission=(1.0, 0.40, 0.12),
            emission_strength=2.0,
        ),
    }


def make_root(name):
    empty = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(empty)
    return empty


def make_mesh_obj(name, bm, mat, loc=(0, 0, 0), rot=(0, 0, 0), parent=None, bevel_width=0.0, smooth=True):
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

    return obj


def bm_box(sx, sy, sz):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
    return bm


def bm_cyl(r_bot, r_top, height, segs=18):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r_bot, radius2=r_top, depth=height)
    return bm


def bm_sphere(r, segs=16, rings=10, scale=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    return bm


def bm_torus(major_r, minor_r, maj_segs=24, min_segs=10):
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


def bm_curved_tusk(points, radii, segs=12, ridge_sharpness=0.14):
    """Sweeps an organic curved boar tusk along 3D spline control points."""
    bm = bmesh.new()
    rings = []
    up_hint = Vector((0.0, 1.0, 0.0))

    for idx, (pt, rad) in enumerate(zip(points, radii)):
        p = Vector(pt)
        if idx < len(points) - 1:
            tangent = (Vector(points[idx + 1]) - p).normalized()
        else:
            tangent = (p - Vector(points[idx - 1])).normalized()

        if abs(tangent.dot(up_hint)) > 0.92:
            side = Vector((1.0, 0.0, 0.0)).cross(tangent).normalized()
        else:
            side = up_hint.cross(tangent).normalized()
        binorm = tangent.cross(side).normalized()

        ring = []
        for k in range(segs):
            ang = (k / segs) * math.tau
            # Subtle triangular ivory ridge common to wild boar tusks
            ridge = 1.0 + ridge_sharpness * math.cos(ang * 3.0)
            r_eff = max(0.002, rad * ridge)
            v_pos = p + (side * math.cos(ang) + binorm * math.sin(ang)) * r_eff
            ring.append(bm.verts.new(v_pos))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(segs):
            kn = (k + 1) % segs
            bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))

    bm.faces.new(list(reversed(rings[0])))
    tip_center = Vector(points[-1]) + (Vector(points[-1]) - Vector(points[-2])).normalized() * max(0.006, radii[-1] * 0.8)
    v_tip = bm.verts.new(tip_center)
    last_ring = rings[-1]
    for k in range(segs):
        kn = (k + 1) % segs
        bm.faces.new((last_ring[k], last_ring[kn], v_tip))

    return bm


def add_fur_tuft_cluster(parent, name_prefix, center, normal_dir, count, radius_spread, tuft_len, tuft_rad, mat):
    """Adds layered sculpted conical boar-fur tufts radiating outward for unmistakable shaggy pelt texture."""
    n = Vector(normal_dir).normalized()
    ref = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))
    t1 = n.cross(ref).normalized()
    t2 = n.cross(t1).normalized()

    for i in range(count):
        ang = (i / max(1, count)) * math.tau + (i * 0.618)
        r_off = radius_spread * (0.35 + 0.65 * ((i * 37 % 11) / 10.0))
        base = Vector(center) + (t1 * math.cos(ang) + t2 * math.sin(ang)) * r_off
        flare_dir = (n + (t1 * math.cos(ang) + t2 * math.sin(ang)) * 0.42 + Vector((0, 0, -0.35))).normalized()
        tip = base + flare_dir * (tuft_len * (0.82 + 0.32 * ((i % 3) / 2.0)))
        mid = (base + tip) * 0.5 + t1 * (0.012 * math.sin(i * 2.1))
        bm = bm_curved_tusk([base, mid, tip], [tuft_rad, tuft_rad * 0.65, 0.003], segs=7, ridge_sharpness=0.22)
        make_mesh_obj(f"{name_prefix}_{i}", bm, mat, parent=parent, smooth=True)


# ---------------------------------------------------------------------------
# 1. KNIGHT WEAPON: Gorgoroth Stormtusk War Axe
# ---------------------------------------------------------------------------
def build_boar_war_axe(mats):
    root = make_root("BoarTuskAxe")

    # Heavy haft wrapped in dark leather & shaggy boar-fur grip bands
    make_mesh_obj("HaftCore", bm_cyl(0.036, 0.042, 1.54, 16), mats["obsidian_iron"], loc=(0, 0, 0.12), parent=root, bevel_width=0.003)
    make_mesh_obj("LeatherGripLower", bm_cyl(0.041, 0.043, 0.46, 16), mats["dark_leather"], loc=(0, 0, -0.22), parent=root)
    make_mesh_obj("FurGripWrap", bm_cyl(0.052, 0.055, 0.26, 14), mats["boar_fur"], loc=(0, 0, 0.18), parent=root)
    add_fur_tuft_cluster(root, "HaftFurTuftF", (0, -0.045, 0.20), (0, -1, -0.3), 7, 0.045, 0.11, 0.020, mats["boar_fur"])
    add_fur_tuft_cluster(root, "HaftFurTuftB", (0, 0.045, 0.20), (0, 1, -0.3), 7, 0.045, 0.11, 0.020, mats["boar_fur"])

    for z_ring in (-0.46, -0.01, 0.32):
        make_mesh_obj(f"BronzeCollar_{z_ring:.2f}", bm_torus(0.046, 0.012, 18, 8), mats["bronze_ring"], loc=(0, 0, z_ring), parent=root)

    # Curved Ivory Tusk Pommel + Bronze Nose-Ring Loop at bottom
    pommel_pts = [(0, 0, -0.62), (-0.02, 0, -0.71), (-0.07, 0, -0.79)]
    make_mesh_obj("PommelCap", bm_cyl(0.058, 0.046, 0.09, 14), mats["bronze_ring"], loc=(0, 0, -0.62), parent=root, bevel_width=0.004)
    make_mesh_obj("PommelTusk", bm_curved_tusk(pommel_pts, [0.040, 0.026, 0.005], segs=10), mats["ivory_tusk"], parent=root)

    # Sculpted Obsidian Boar-Skull Axe Housing at z = 0.58
    make_mesh_obj("BoarSkullBlock", bm_box(0.18, 0.15, 0.28), mats["obsidian_iron"], loc=(0, 0, 0.58), parent=root, bevel_width=0.020)
    make_mesh_obj("BoarBrowPlate", bm_box(0.22, 0.18, 0.11), mats["obsidian_iron"], loc=(-0.02, 0, 0.67), rot=(0, math.radians(-10), 0), parent=root, bevel_width=0.016)
    make_mesh_obj("BoarSnoutBridge", bm_box(0.16, 0.12, 0.16), mats["obsidian_iron"], loc=(-0.11, 0, 0.56), rot=(0, math.radians(14), 0), parent=root, bevel_width=0.015)

    # Glowing Molten Storm Boar Eyes on both sides of the skull housing
    for sy in (-1, 1):
        make_mesh_obj(
            f"SkullGlowEye_{sy}",
            bm_sphere(0.026, 10, 8, (1.25, 0.65, 0.85)),
            mats["molten_rune"],
            loc=(-0.03, sy * 0.082, 0.64),
            parent=root,
        )

    # Heavy Bronze Nose-Ring hanging from the boar snout back-side (-X)
    make_mesh_obj(
        "SkullNoseRing",
        bm_torus(0.062, 0.015, 20, 8),
        mats["bronze_ring"],
        loc=(-0.19, 0, 0.51),
        rot=(0, math.radians(75), 0),
        parent=root,
    )

    # Dorsal Boar Mane Bristle Crest + Basalt Top Spear Spike
    add_fur_tuft_cluster(root, "SkullMane", (-0.02, 0, 0.74), (-0.3, 0, 1.0), 9, 0.06, 0.16, 0.026, mats["boar_mane"])
    make_mesh_obj("TopTuskSpike", bm_curved_tusk([(0, 0, 0.71), (0.02, 0, 0.86), (0.05, 0, 0.99)], [0.044, 0.026, 0.004], 10), mats["ivory_tusk"], parent=root)

    # Wicked Jagged Basalt-Steel Crescent Cleaver Blade (+X primary cutting edge)
    bm = bmesh.new()
    steps = 12
    prof = []
    for i in range(steps + 1):
        t = i / steps
        ang = (t - 0.56) * 1.56  # Deep bearded hook at bottom, swept horn at top
        r_out = 0.44 + (0.035 if i in (3, 7, 10) else 0.0)  # Subtle savage serration
        z_flare = math.sin(ang) * r_out * 1.14
        x_out = math.cos(ang) * 0.94 * r_out
        x_in = 0.05
        z_in = (t - 0.5) * 0.22
        v_if = bm.verts.new((x_in, 0.040, z_in))
        v_mf = bm.verts.new((x_out * 0.66, 0.026, z_flare * 0.84))
        v_ed = bm.verts.new((x_out, 0.0, z_flare))
        v_mb = bm.verts.new((x_out * 0.66, -0.026, z_flare * 0.84))
        v_ib = bm.verts.new((x_in, -0.040, z_in))
        prof.append((v_if, v_mf, v_ed, v_mb, v_ib))
    for i in range(steps):
        a, b = prof[i], prof[i + 1]
        for k in range(4):
            bm.faces.new((a[k], b[k], b[k + 1], a[k + 1]))
        bm.faces.new((a[4], b[4], b[0], a[0]))
    bm.faces.new(prof[0])
    bm.faces.new(list(reversed(prof[-1])))
    make_mesh_obj("ObsidianCleaverBlade", bm, mats["obsidian_iron"], loc=(0, 0, 0.58), parent=root, bevel_width=0.003, smooth=False)

    # Silver-steel honed outer bevel strip + glowing molten rune vein inside blade cheek
    bm_edge = bmesh.new()
    edge_prof = []
    for i in range(steps + 1):
        t = i / steps
        ang = (t - 0.56) * 1.56
        r_in_e = 0.36 + (0.025 if i in (3, 7, 10) else 0.0)
        r_out_e = 0.455 + (0.038 if i in (3, 7, 10) else 0.0)
        z_in_e = math.sin(ang) * r_in_e * 1.12
        x_in_e = math.cos(ang) * 0.94 * r_in_e
        z_out_e = math.sin(ang) * r_out_e * 1.14
        x_out_e = math.cos(ang) * 0.94 * r_out_e
        vf = bm_edge.verts.new((x_in_e, 0.017, z_in_e))
        ve = bm_edge.verts.new((x_out_e, 0.0, z_out_e))
        vb = bm_edge.verts.new((x_in_e, -0.017, z_in_e))
        edge_prof.append((vf, ve, vb))
    for i in range(steps):
        a, b = edge_prof[i], edge_prof[i + 1]
        bm_edge.faces.new((a[0], b[0], b[1], a[1]))
        bm_edge.faces.new((a[1], b[1], b[2], a[2]))
        bm_edge.faces.new((a[2], b[2], b[0], a[0]))
    bm_edge.faces.new(edge_prof[0])
    bm_edge.faces.new(list(reversed(edge_prof[-1])))
    make_mesh_obj("HonedSteelEdge", bm_edge, mats["forged_edge"], loc=(0, 0, 0.58), parent=root, smooth=False)
    make_mesh_obj("BladeRuneCore", bm_box(0.14, 0.088, 0.048), mats["molten_rune"], loc=(0.16, 0, 0.58), parent=root, bevel_width=0.006)

    # Twin Colossal Curved Ivory Siege Tusks flanking & framing the axe head + rear gore tusk!
    for sy in (-1, 1):
        upper_tusk = [
            (0.04, sy * 0.065, 0.63),
            (0.18, sy * 0.095, 0.72),
            (0.33, sy * 0.075, 0.86),
            (0.42, sy * 0.040, 0.99),
        ]
        make_mesh_obj(f"UpperSiegeTusk_{sy}", bm_curved_tusk(upper_tusk, [0.040, 0.032, 0.020, 0.004], 12), mats["ivory_tusk"], parent=root)
        make_mesh_obj(f"TuskBronzeBand_{sy}", bm_torus(0.042, 0.010, 14, 8), mats["bronze_ring"], loc=(0.06, sy * 0.068, 0.64), rot=(0, math.radians(55), 0), parent=root)

    rear_tusk = [
        (-0.14, 0.0, 0.57),
        (-0.28, 0.0, 0.61),
        (-0.39, 0.0, 0.72),
    ]
    make_mesh_obj("RearGoreTusk", bm_curved_tusk(rear_tusk, [0.046, 0.030, 0.005], 12), mats["ivory_tusk"], parent=root)

    return root


# ---------------------------------------------------------------------------
# 2. ARCHER WEAPON: Gorgoroth Tusklimb Greatbow
# ---------------------------------------------------------------------------
def build_boar_tusk_bow(mats, include_arrow=True, include_string=True):
    root = make_root("BoarTuskBow")

    # Central Riser sculpted like an angled Obsidian Boar Skull + thick Stormhide Fur grip wraps
    make_mesh_obj("RiserCore", bm_cyl(0.038, 0.038, 0.30, 14), mats["dark_leather"], loc=(0.16, 0, 0), parent=root)
    make_mesh_obj("RiserSkullCrown", bm_box(0.13, 0.14, 0.14), mats["obsidian_iron"], loc=(0.20, 0, 0.05), rot=(0, math.radians(-12), 0), parent=root, bevel_width=0.018)
    make_mesh_obj("RiserSnoutWedge", bm_cyl(0.068, 0.040, 0.13, 8), mats["obsidian_iron"], loc=(0.27, 0, 0.01), rot=(0, math.radians(100), 0), parent=root, smooth=False)
    make_mesh_obj("RiserBrowCrest", bm_box(0.09, 0.16, 0.055), mats["bronze_ring"], loc=(0.21, 0, 0.11), rot=(0, math.radians(-18), 0), parent=root, bevel_width=0.008)

    add_fur_tuft_cluster(root, "RiserFurTop", (0.17, 0, 0.15), (0.5, 0, 0.85), 11, 0.055, 0.14, 0.023, mats["boar_fur_tip"])
    add_fur_tuft_cluster(root, "RiserFurBot", (0.17, 0, -0.14), (0.5, 0, -0.85), 11, 0.055, 0.14, 0.023, mats["boar_fur_tip"])

    for sy in (-1, 1):
        make_mesh_obj(f"BowSkullEye_{sy}", bm_sphere(0.020, 10, 8, (1.25, 0.65, 0.75)), mats["molten_rune"], loc=(0.23, sy * 0.066, 0.055), parent=root)
        cheek_tusk = [(0.25, sy * 0.048, -0.01), (0.31, sy * 0.072, 0.03), (0.36, sy * 0.062, 0.10)]
        make_mesh_obj(f"RiserCheekFang_{sy}", bm_curved_tusk(cheek_tusk, [0.020, 0.013, 0.003], 9), mats["ivory_tusk"], parent=root)

    make_mesh_obj("RiserNoseRing", bm_torus(0.046, 0.011, 18, 8), mats["bronze_ring"], loc=(0.33, 0, -0.03), rot=(0, math.radians(78), 0), parent=root)

    # Smoothly subdivided Colossal Curved Ivory Boar Siege-Tusk Limbs (12 spline steps per limb!)
    for sz in (1, -1):
        limb_pts = []
        limb_radii = []
        n_steps = 12
        for idx in range(n_steps + 1):
            u = idx / n_steps
            z = sz * (0.12 + u * 0.73)
            # Swept recurve boar-tusk profile
            x = 0.16 + math.sin(u * math.pi * 0.82) * 0.085 - (u ** 2.15) * 0.255
            r = 0.055 * (1.0 - 0.78 * (u ** 1.25))
            limb_pts.append((x, 0.0, z))
            limb_radii.append(max(0.010, r))
        make_mesh_obj(f"IvoryTuskLimb_{sz}", bm_curved_tusk(limb_pts, limb_radii, segs=14), mats["ivory_tusk"], parent=root)

        # Bronze & Obsidian Limb Ferrules + Outer Fang Spines
        make_mesh_obj(
            f"LimbSocketCollar_{sz}",
            bm_cyl(0.062, 0.056, 0.085, 14),
            mats["bronze_ring"],
            loc=(0.17, 0, sz * 0.15),
            rot=(0, math.radians(-14 * sz), 0),
            parent=root,
            bevel_width=0.004,
        )
        make_mesh_obj(
            f"MidLimbBand_{sz}",
            bm_cyl(0.044, 0.041, 0.065, 14),
            mats["obsidian_iron"],
            loc=(0.20, 0, sz * 0.44),
            rot=(0, math.radians(8 * sz), 0),
            parent=root,
            bevel_width=0.004,
        )
        barb_pts = [
            (0.21, 0.0, sz * 0.43),
            (0.29, 0.0, sz * 0.51),
            (0.35, 0.0, sz * 0.61),
        ]
        make_mesh_obj(f"OuterFangBarb_{sz}", bm_curved_tusk(barb_pts, [0.024, 0.015, 0.003], 10), mats["ivory_tusk"], parent=root)

    # Glowing Storm-Sinew Bowstring + Optional Nocked Boar-Fang Arrow (hidden when held in Archer's hand)
    if include_string:
        make_mesh_obj("StormBowstring", bm_cyl(0.006, 0.006, 1.66, 8), mats["storm_sinew"], loc=(-0.08, 0, 0), parent=root)
    if include_arrow:
        make_mesh_obj("ArrowShaft", bm_cyl(0.010, 0.010, 0.80, 10), mats["obsidian_iron"], loc=(0.21, 0, 0), rot=(0, math.radians(90), 0), parent=root)
        make_mesh_obj("ArrowTuskHead", bm_cyl(0.034, 0.002, 0.14, 6), mats["ivory_tusk"], loc=(0.64, 0, 0), rot=(0, math.radians(90), 0), parent=root, smooth=False)
        make_mesh_obj("ArrowRuneRing", bm_torus(0.018, 0.006, 12, 6), mats["molten_rune"], loc=(0.56, 0, 0), rot=(0, math.radians(90), 0), parent=root)

    return root


# ---------------------------------------------------------------------------
# 3. NINJA WEAPON: Gorgoroth Quad-Tusk Cyclone Shuriken
# ---------------------------------------------------------------------------
def build_boar_tusk_shuriken(mats):
    root = make_root("BoarTuskShuriken")

    # Central Hub: Bronze Boar Nose-Ring + Obsidian Rim + Shaggy Fur Collar + Glowing Molten Core
    make_mesh_obj("BronzeHubRing", bm_torus(0.115, 0.026, 24, 10), mats["bronze_ring"], rot=(math.radians(90), 0, 0), parent=root)
    make_mesh_obj("ObsidianInnerRing", bm_torus(0.082, 0.020, 20, 8), mats["obsidian_iron"], rot=(math.radians(90), 0, 0), parent=root)
    make_mesh_obj("MoltenCoreEye", bm_torus(0.056, 0.012, 18, 8), mats["molten_rune"], rot=(math.radians(90), 0, 0), parent=root)

    # Dark Boar Fur tufts ringing the 4 cardinal hub sockets
    for i in range(8):
        ang = (i / 8.0) * math.tau
        dir_xz = Vector((math.cos(ang), 0.0, math.sin(ang)))
        p0 = dir_xz * 0.095
        p1 = dir_xz * 0.165 + Vector((0, 0.022 if i % 2 == 0 else -0.022, 0))
        bm_f = bm_curved_tusk([p0, (p0 + p1) * 0.5, p1], [0.024, 0.016, 0.003], 7)
        make_mesh_obj(f"HubFurTuft_{i}", bm_f, mats["boar_fur"], parent=root)

    # 4 Swept Curved Ivory Boar-Tusk Blades + Obsidian Razor Spine Barbs
    for i in range(4):
        ang = (i / 4.0) * math.tau
        rot_m = Matrix.Rotation(ang, 3, "Y")

        raw_pts = [
            Vector((0.105, 0.0, 0.015)),
            Vector((0.205, 0.0, 0.045)),
            Vector((0.315, 0.0, 0.020)),
            Vector((0.425, 0.0, -0.065)),
        ]
        pts = [rot_m @ p for p in raw_pts]
        bm_tusk = bm_curved_tusk(pts, [0.044, 0.036, 0.024, 0.004], segs=10, ridge_sharpness=0.18)
        make_mesh_obj(f"CurvedTuskBlade_{i}", bm_tusk, mats["ivory_tusk"], parent=root)

        # Obsidian-steel razor dorsal fin along the outer edge of each tusk
        bm_fin = bmesh.new()
        v0 = bm_fin.verts.new(rot_m @ Vector((0.13, 0.0, 0.042)))
        v1 = bm_fin.verts.new(rot_m @ Vector((0.26, 0.016, 0.088)))
        v2 = bm_fin.verts.new(rot_m @ Vector((0.26, -0.016, 0.088)))
        v3 = bm_fin.verts.new(rot_m @ Vector((0.39, 0.0, -0.025)))
        bm_fin.faces.new((v0, v1, v3))
        bm_fin.faces.new((v0, v3, v2))
        bm_fin.faces.new((v0, v2, v1))
        bm_fin.faces.new((v1, v2, v3))
        make_mesh_obj(f"ObsidianEdgeFin_{i}", bm_fin, mats["obsidian_iron"], parent=root, smooth=False)

        # Bronze collar socket where each tusk meets the central ring
        soc_p = rot_m @ Vector((0.115, 0.0, 0.018))
        make_mesh_obj(
            f"TuskSocket_{i}",
            bm_sphere(0.046, 10, 8, (1.0, 0.65, 1.0)),
            mats["bronze_ring"],
            loc=soc_p,
            parent=root,
        )

    return root


# ---------------------------------------------------------------------------
# 4. ALL-CLASS ARMOR: Gorgoroth Stormhide Boar-Fur Armor
# ---------------------------------------------------------------------------
def build_boar_fur_armor(mats):
    root = make_root("BoarFurArmor")

    # Contoured Dark Stormhide Fur-Backed Cuirass Torso (hollow/dark neck top so silhouette reads as real wearable armor!)
    bm = bmesh.new()
    segs_y = 7
    segs_r = 14
    rings = []
    for iy in range(segs_y + 1):
        t = iy / segs_y
        z = -0.22 + t * 0.54
        rx = 0.21 + 0.085 * math.sin(t * math.pi * 0.82)
        ry = 0.125 + 0.052 * math.sin(t * math.pi)
        ring = []
        for ir in range(segs_r):
            ang = (ir / segs_r) * math.tau
            px = math.cos(ang) * rx
            py = math.sin(ang) * ry
            if py < -0.04 and abs(px) < 0.10:
                py -= 0.036 * (1.0 - abs(px) / 0.10)
            ring.append(bm.verts.new((px, py, z)))
        rings.append(ring)
    for iy in range(segs_y):
        r0, r1 = rings[iy], rings[iy + 1]
        for ir in range(segs_r):
            irn = (ir + 1) % segs_r
            bm.faces.new((r0[ir], r0[irn], r1[irn], r1[ir]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    make_mesh_obj("FurPeltTorso", bm, mats["boar_fur"], parent=root, bevel_width=0.006, smooth=True)

    # Dark recessed neck cavity at top of torso so neck opening looks deep & authentic
    make_mesh_obj("NeckCavity", bm_cyl(0.125, 0.135, 0.06, 16), mats["boar_mane"], loc=(0, 0.01, 0.31), parent=root)

    # Segmented Volcanic Obsidian Carapace Chest Guard (3 overlapping V-ribbed plates + bronze sternum keel)
    for idx, (pz, pw, ph) in enumerate([(0.17, 0.36, 0.11), (0.07, 0.32, 0.10), (-0.03, 0.27, 0.09)]):
        for s in (-1, 1):
            make_mesh_obj(
                f"CarapaceRib_{idx}_{s}",
                bm_box(pw * 0.52, 0.065, ph),
                mats["obsidian_iron"],
                loc=(s * pw * 0.23, -0.155, pz),
                rot=(math.radians(6), math.radians(-10 * s), math.radians(-12 * s)),
                parent=root,
                bevel_width=0.010,
            )
    make_mesh_obj("SternumBronzeKeel", bm_box(0.042, 0.048, 0.34), mats["bronze_ring"], loc=(0, -0.178, 0.07), parent=root, bevel_width=0.005)
    make_mesh_obj("ChestStormGem", bm_sphere(0.034, 10, 8, (0.85, 0.55, 1.35)), mats["molten_rune"], loc=(0, -0.196, 0.13), parent=root, smooth=False)

    # Crossed Leather Harness Straps with Bronze Rivets
    for s in (-1, 1):
        make_mesh_obj(
            f"CrossLeatherStrap_{s}",
            bm_box(0.052, 0.27, 0.38),
            mats["dark_leather"],
            loc=(s * 0.135, -0.02, 0.13),
            rot=(0, math.radians(-20 * s), 0),
            parent=root,
            bevel_width=0.005,
        )

    # Open U-Shaped Shaggy Boar-Fur Mantle Collar (wraps back & sides, open V-front!)
    for i in range(13):
        u = i / 12.0
        # Sweep from front-left (-125 deg) around the back (+90 deg) to front-right (-55 deg)
        ang = math.radians(-35.0 + u * 250.0)
        cx = math.cos(ang) * 0.195
        cy = math.sin(ang) * 0.155 + 0.02
        cz = 0.30 + math.sin(u * math.pi) * 0.055
        mat_choice = mats["boar_fur_tip"] if i % 2 == 0 else mats["boar_fur"]
        make_mesh_obj(
            f"MantlePeltClump_{i}",
            bm_sphere(0.082, 10, 8, (1.15, 1.05, 0.85)),
            mat_choice,
            loc=(cx, cy, cz),
            parent=root,
        )
        out_dir = Vector((math.cos(ang), math.sin(ang), -0.45)).normalized()
        tuft_tip = Vector((cx, cy, cz)) + out_dir * (0.16 + 0.04 * (i % 2))
        make_mesh_obj(
            f"MantleSpikyTuft_{i}",
            bm_curved_tusk([Vector((cx, cy, cz)), (Vector((cx, cy, cz)) + tuft_tip) * 0.5, tuft_tip], [0.036, 0.022, 0.004], 8),
            mats["boar_fur_tip"] if i % 3 == 0 else mats["boar_fur"],
            parent=root,
        )

    # Jagged Black Dorsal Boar-Mane Crest down the back + thick fur cape pelt
    add_fur_tuft_cluster(root, "BackPeltCape", (0.0, 0.17, 0.11), (0.0, 0.85, -0.50), 20, 0.22, 0.25, 0.036, mats["boar_fur"])
    add_fur_tuft_cluster(root, "DorsalSpineMane", (0.0, 0.17, 0.33), (0.0, 0.45, 0.88), 11, 0.09, 0.20, 0.028, mats["boar_mane"])

    # Layered Obsidian & Boar-Fur Shoulder Pauldrons with Colossal Curved Ivory Siege Tusks!
    for s in (-1, 1):
        make_mesh_obj(
            f"PauldronUpperPlate_{s}",
            bm_box(0.24, 0.24, 0.085),
            mats["obsidian_iron"],
            loc=(s * 0.30, 0.0, 0.26),
            rot=(0, math.radians(-24 * s), 0),
            parent=root,
            bevel_width=0.016,
        )
        make_mesh_obj(
            f"PauldronLowerPlate_{s}",
            bm_box(0.21, 0.21, 0.068),
            mats["obsidian_iron"],
            loc=(s * 0.34, 0.0, 0.17),
            rot=(0, math.radians(-32 * s), 0),
            parent=root,
            bevel_width=0.012,
        )
        make_mesh_obj(
            f"PauldronBronzeRim_{s}",
            bm_box(0.25, 0.25, 0.024),
            mats["bronze_ring"],
            loc=(s * 0.30, 0.0, 0.22),
            rot=(0, math.radians(-24 * s), 0),
            parent=root,
            bevel_width=0.004,
        )
        add_fur_tuft_cluster(
            root,
            f"ShoulderFurFringe_{s}",
            (s * 0.35, 0.0, 0.14),
            (s * 0.82, -0.12, -0.55),
            13,
            0.11,
            0.17,
            0.028,
            mats["boar_fur_tip"],
        )
        # Sweeping Curved Ivory Boar Siege Tusk + secondary lower fang on each pauldron!
        p_tusk = [
            (s * 0.28, -0.02, 0.28),
            (s * 0.39, -0.05, 0.34),
            (s * 0.48, -0.07, 0.45),
            (s * 0.52, -0.06, 0.57),
        ]
        make_mesh_obj(f"PauldronSiegeTusk_{s}", bm_curved_tusk(p_tusk, [0.044, 0.034, 0.021, 0.004], 12), mats["ivory_tusk"], parent=root)
        make_mesh_obj(
            f"PauldronTuskCollar_{s}",
            bm_torus(0.046, 0.011, 14, 8),
            mats["bronze_ring"],
            loc=(s * 0.29, -0.02, 0.28),
            rot=(0, math.radians(60 * s), 0),
            parent=root,
        )

    # Heavy Studded War-Belt + Obsidian Boar-Snout Buckle + Hanging Bronze Nose-Ring
    make_mesh_obj("WarBelt", bm_box(0.46, 0.28, 0.082), mats["dark_leather"], loc=(0, 0, -0.18), parent=root, bevel_width=0.010)
    make_mesh_obj("BeltSkullBuckle", bm_box(0.11, 0.055, 0.105), mats["obsidian_iron"], loc=(0, -0.155, -0.175), parent=root, bevel_width=0.010)
    make_mesh_obj("BeltBronzeTrim", bm_box(0.125, 0.042, 0.025), mats["bronze_ring"], loc=(0, -0.155, -0.13), parent=root, bevel_width=0.004)
    make_mesh_obj("BeltNoseRing", bm_torus(0.042, 0.010, 18, 8), mats["bronze_ring"], loc=(0, -0.182, -0.22), rot=(math.radians(82), 0, 0), parent=root)

    # Individual Layered Fur-Pelt & Leather Fauld Tasset Strips around the waist!
    num_tassets = 10
    for it in range(num_tassets):
        ang = (it / num_tassets) * math.tau
        # Leave small front center gap under the nose-ring buckle
        tx = math.cos(ang) * 0.22
        ty = math.sin(ang) * 0.145
        rot_z = ang + math.pi * 0.5
        t_mat = mats["dark_leather"] if it % 2 == 0 else mats["boar_fur"]
        make_mesh_obj(
            f"WaistTassetStrip_{it}",
            bm_box(0.11, 0.035, 0.20),
            t_mat,
            loc=(tx, ty, -0.30),
            rot=(math.radians(-10), 0, rot_z),
            parent=root,
            bevel_width=0.006,
        )
        tip_dir = Vector((math.cos(ang) * 0.35, math.sin(ang) * 0.35, -0.92)).normalized()
        p0 = Vector((tx, ty, -0.34))
        p1 = p0 + tip_dir * 0.14
        make_mesh_obj(
            f"TassetFurTail_{it}",
            bm_curved_tusk([p0, (p0 + p1) * 0.5, p1], [0.030, 0.019, 0.004], 7),
            mats["boar_fur_tip"] if it % 2 == 0 else mats["boar_fur"],
            parent=root,
        )

    return root


# ---------------------------------------------------------------------------
# Studio Lighting, Transparent Icon Rendering & FBX Export
# ---------------------------------------------------------------------------
def setup_studio(scene):
    engine_enum = scene.render.bl_rna.properties["engine"].enum_items.keys()
    if "BLENDER_EEVEE_NEXT" in engine_enum:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    elif "BLENDER_EEVEE" in engine_enum:
        scene.render.engine = "BLENDER_EEVEE"

    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    world = bpy.data.worlds.new("BoarGearStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.20, 0.18, 0.17, 1.0)
        bg.inputs[1].default_value = 0.75

    def add_light(name, ltype, energy, color, loc, rot_deg):
        ldata = bpy.data.lights.new(name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        lobj = bpy.data.objects.new(name, ldata)
        scene.collection.objects.link(lobj)
        lobj.location = Vector(loc)
        lobj.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        return lobj

    add_light("KeyLight", "AREA", 210.0, (1.0, 0.94, 0.86), (2.4, -2.8, 2.6), (52, 0, 38))
    add_light("FillLight", "AREA", 95.0, (0.76, 0.86, 1.0), (-2.6, -2.2, 1.3), (65, 0, -46))
    add_light("RimLight", "AREA", 190.0, (1.0, 0.68, 0.36), (0.0, 2.8, 2.3), (-48, 0, 180))

    cam_data = bpy.data.cameras.new("IconCam")
    cam_data.lens = 65.0
    cam_obj = bpy.data.objects.new("IconCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def compute_hierarchy_bounds(root_obj):
    bpy.context.view_layer.update()
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    found = False
    for obj in [root_obj] + list(root_obj.children_recursive):
        if obj.type != "MESH":
            continue
        found = True
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector(corner)
            min_v.x = min(min_v.x, wc.x)
            min_v.y = min(min_v.y, wc.y)
            min_v.z = min(min_v.z, wc.z)
            max_v.x = max(max_v.x, wc.x)
            max_v.y = max(max_v.y, wc.y)
            max_v.z = max(max_v.z, wc.z)
    if not found:
        return Vector((0, 0, 0)), Vector((1, 1, 1))
    return (min_v + max_v) * 0.5, (max_v - min_v)


def render_icon(root_obj, cam_obj, filename, res_x, res_y, rot_deg, out_dir=None):
    scene = bpy.context.scene
    root_obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
    center, size = compute_hierarchy_bounds(root_obj)

    aspect = res_x / float(res_y)
    fov = cam_obj.data.angle
    fov_h = 2.0 * math.atan(math.tan(fov * 0.5) * min(1.0, aspect))
    fov_v = 2.0 * math.atan(math.tan(fov * 0.5) / max(1.0, aspect))

    span_x = max(size.x, size.y * 0.55)
    span_z = max(size.z, size.y * 0.45)
    dist_h = (span_x * 0.58) / max(0.15, math.tan(fov_h * 0.5))
    dist_v = (span_z * 0.58) / max(0.15, math.tan(fov_v * 0.5))
    dist = max(dist_h, dist_v, 0.9) * 1.16

    view_dir = Vector((0.0, -1.0, 0.20)).normalized()
    cam_pos = center + view_dir * dist
    cam_obj.location = cam_pos
    cam_obj.rotation_euler = (center - cam_pos).to_track_quat("-Z", "Y").to_euler()

    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.filepath = os.path.join(out_dir or ICON_DIR, filename)
    bpy.ops.render.render(write_still=True)


def export_fbx(root_obj, fbx_name, out_dir=None):
    root_obj.location = Vector((0, 0, 0))
    root_obj.rotation_euler = Euler((0, 0, 0), "XYZ")
    bpy.ops.object.select_all(action="DESELECT")
    for obj in [root_obj] + list(root_obj.children_recursive):
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root_obj
    out_path = os.path.join(out_dir or MESH_DIR, fbx_name)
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


def bake_hierarchy_into_single_mesh(root_obj, mesh_name, transform_4x4):
    """Applies modifiers, joins multi-part weapon meshes with all materials preserved,
    applies a pre-aligned 4x4 transform directly to vertices, and returns one clean Mesh object."""
    children = [o for o in root_obj.children_recursive if o.type == "MESH"]
    bpy.context.view_layer.update()

    # Apply bevel/modifiers cleanly before join
    for obj in children:
        bpy.ops.object.select_all(action="DESELECT")
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        for mod in list(obj.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)

    # Clear parent while keeping transforms so join merges clean world-space parts
    for obj in children:
        wmat = obj.matrix_world.copy()
        obj.parent = None
        obj.matrix_world = wmat

    bpy.data.objects.remove(root_obj, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    for obj in children:
        obj.select_set(True)
    joined = children[0]
    joined.name = mesh_name
    bpy.context.view_layer.objects.active = joined
    if len(children) > 1:
        bpy.ops.object.join()

    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for v in joined.data.vertices:
        v.co = transform_4x4 @ v.co
    joined.data.update()
    return joined


def export_equipped_boar_weapons(mats):
    # 1. Knight Equipped BoarTuskAxe:
    #    Matches Weapon_WarAxe.fbx: haft along +Z (-0.55..+0.90), grip near 0, cutting blade facing -Y!
    axe_root = build_boar_war_axe(mats)
    axe_xf = (
        Matrix.Translation(Vector((0.0, 0.0, -0.04)))
        @ Matrix.Scale(0.95, 4)
        @ Matrix.Rotation(math.radians(-90.0), 4, "Z")
    )
    axe_mesh = bake_hierarchy_into_single_mesh(axe_root, "Weapon_BoarTuskAxe_Equipped", axe_xf)
    export_fbx(axe_mesh, "Weapon_BoarTuskAxe_Equipped.fbx", out_dir=EQUIPPED_DIR)
    bpy.data.objects.remove(axe_mesh, do_unlink=True)
    print("[BoarBossGear] Exported EquippedMeshes/Weapon_BoarTuskAxe_Equipped.fbx")

    # 2. Archer Equipped BoarTuskBow (no static arrow or rigid string — live pulled string rendered in Unity!):
    #    Pre-aligned for Unity Hand_L bone-local (X=thin, Y_fbx=-limbs -> Hand_L Z, Z_fbx=forward -> Hand_L +Y)
    bow_root = build_boar_tusk_bow(mats, include_arrow=False, include_string=False)
    perm_bow = Matrix((
        (0.0, 1.0, 0.0, 0.0),
        (0.0, 0.0, 1.0, 0.0),
        (1.0, 0.0, 0.0, 0.0),
        (0.0, 0.0, 0.0, 1.0),
    ))  # maps (X_fwd, Y_thin, Z_limb) -> (Y_thin, Z_limb, X_fwd), det=+1
    bow_xf = (
        Matrix.Translation(Vector((0.011, 0.012, -0.14)))
        @ Matrix.Scale(0.76, 4)
        @ perm_bow
    )
    bow_mesh = bake_hierarchy_into_single_mesh(bow_root, "Weapon_BoarTuskBow_Equipped", bow_xf)
    export_fbx(bow_mesh, "Weapon_BoarTuskBow_Equipped.fbx", out_dir=EQUIPPED_DIR)
    bpy.data.objects.remove(bow_mesh, do_unlink=True)
    print("[BoarBossGear] Exported EquippedMeshes/Weapon_BoarTuskBow_Equipped.fbx")

    # 3. Ninja Equipped BoarTuskShuriken:
    #    Pre-aligned for Unity Held_Shuriken bone-local (X=thin, Y-Z plane = blades, radius ~0.11m)
    star_root = build_boar_tusk_shuriken(mats)
    star_xf = (
        Matrix.Scale(0.26, 4)
        @ Matrix.Rotation(math.radians(90.0), 4, "Z")
    )
    star_mesh = bake_hierarchy_into_single_mesh(star_root, "Weapon_BoarTuskShuriken_Equipped", star_xf)
    export_fbx(star_mesh, "Weapon_BoarTuskShuriken_Equipped.fbx", out_dir=EQUIPPED_DIR)
    bpy.data.objects.remove(star_mesh, do_unlink=True)
    print("[BoarBossGear] Exported EquippedMeshes/Weapon_BoarTuskShuriken_Equipped.fbx")

    # 4. Ninja Thrown Projectile BoarTuskShuriken:
    #    Pre-aligned flat in Unity X-Z horizontal disc (Y=thin thickness) so Projectile.cs Y-spin
    #    rotates cleanly like a razor throwing star (~0.46m diameter) with subtle spin-slash ring!
    proj_root = build_boar_tusk_shuriken(mats)
    bm_ring = bmesh.new()
    segs_r = 36
    ring_in = []
    ring_out = []
    for i in range(segs_r):
        ang = (i / segs_r) * math.tau
        c, s = math.cos(ang), math.sin(ang)
        ring_in.append(bm_ring.verts.new((c * 0.30, 0.0, s * 0.30)))
        ring_out.append(bm_ring.verts.new((c * 0.445, 0.0, s * 0.445)))
    for i in range(segs_r):
        in_n = (i + 1) % segs_r
        bm_ring.faces.new((ring_in[i], ring_out[i], ring_out[in_n], ring_in[in_n]))
    make_mesh_obj("BoarSpinSlashFX", bm_ring, mats["spin_blur"], parent=proj_root, smooth=True)

    proj_xf = (
        Matrix.Scale(0.54, 4)
        @ Matrix.Rotation(math.radians(90.0), 4, "X")
    )
    proj_mesh = bake_hierarchy_into_single_mesh(proj_root, "Weapon_BoarTuskShuriken_Proj", proj_xf)
    export_fbx(proj_mesh, "Weapon_BoarTuskShuriken_Proj.fbx", out_dir=EQUIPPED_DIR)
    bpy.data.objects.remove(proj_mesh, do_unlink=True)
    print("[BoarBossGear] Exported EquippedMeshes/Weapon_BoarTuskShuriken_Proj.fbx")


def delete_hierarchy(root_obj):
    objs = list(root_obj.children_recursive) + [root_obj]
    for o in objs:
        bpy.data.objects.remove(o, do_unlink=True)


def render_showcase_lineup(mats, cam_obj):
    scene = bpy.context.scene
    scene.render.film_transparent = False
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.06, 0.055, 0.07, 1.0)
        bg.inputs[1].default_value = 1.0

    axe = build_boar_war_axe(mats)
    axe.location = Vector((-1.65, 0.0, -0.15))
    axe.rotation_euler = Euler((math.radians(8), math.radians(-20), math.radians(12)), "XYZ")

    bow = build_boar_tusk_bow(mats)
    bow.location = Vector((-0.55, 0.0, 0.0))
    bow.rotation_euler = Euler((math.radians(8), 0.0, math.radians(-18)), "XYZ")

    star = build_boar_tusk_shuriken(mats)
    star.location = Vector((0.55, 0.0, 0.05))
    star.rotation_euler = Euler((math.radians(52), 0.0, math.radians(-18)), "XYZ")
    star.scale = Vector((1.25, 1.25, 1.25))

    armor = build_boar_fur_armor(mats)
    armor.location = Vector((1.65, 0.0, 0.05))
    armor.rotation_euler = Euler((math.radians(10), 0.0, math.radians(-18)), "XYZ")
    armor.scale = Vector((1.35, 1.35, 1.35))

    cam_obj.location = Vector((0.0, -5.6, 0.95))
    cam_obj.rotation_euler = (Vector((0.0, 0.0, 0.12)) - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 720
    out_sheet = os.path.join(RENDER_DIR, "boar_boss_gear_lineup.png")
    scene.render.filepath = out_sheet
    bpy.ops.render.render(write_still=True)

    for obj in (axe, bow, star, armor):
        delete_hierarchy(obj)
    print(f"[BoarBossGear] Rendered lineup preview -> {out_sheet}")


def main():
    clear_scene()
    scene = bpy.context.scene
    mats = init_boar_materials()
    cam = setup_studio(scene)

    specs = [
        ("BoarTuskAxe", lambda: build_boar_war_axe(mats), "BoarTuskAxe.png", 256, 384, (10, -24, 15), "Weapon_BoarTuskAxe_Drop.fbx"),
        ("BoarTuskBow", lambda: build_boar_tusk_bow(mats), "BoarTuskBow.png", 256, 384, (14, 0, -20), "Weapon_BoarTuskBow_Drop.fbx"),
        ("BoarTuskShuriken", lambda: build_boar_tusk_shuriken(mats), "BoarTuskShuriken.png", 256, 256, (45, 0, -18), "Weapon_BoarTuskShuriken_Drop.fbx"),
        ("BoarFurArmor", lambda: build_boar_fur_armor(mats), "BoarFurArmor.png", 256, 384, (14, 0, -18), "Armor_BoarFur_Drop.fbx"),
    ]

    for label, builder, icon_name, rx, ry, rot_deg, fbx_name in specs:
        obj = builder()
        export_fbx(obj, fbx_name)
        render_icon(obj, cam, icon_name, rx, ry, rot_deg)
        delete_hierarchy(obj)
        print(f"[BoarBossGear] Exported {fbx_name} & rendered {icon_name}")

    render_showcase_lineup(mats, cam)
    export_equipped_boar_weapons(mats)
    print("DONE: All 4 Gorgoroth Boar Boss 3D items + icons + equipped meshes generated!")


if __name__ == "__main__":
    main()
