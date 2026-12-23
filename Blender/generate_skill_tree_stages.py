#!/usr/bin/env python3
"""
generate_skill_tree_stages.py
=============================
Builds 6 progressive, thick, muscular 3D Upper World-Tree stages
(Seed -> Sapling -> Growing Tree -> Mature Tree -> Ancient Great-Tree -> Monarch World-Tree)
and 6 progressive 3D Lower Abyssal Root stages
in Blender 5.3, aligned 1:1 with Unity SkillTreeData UI coordinates (1 Blender unit = 100 UI px).

Exports:
  - Blender/SkillTree_Stages.blend
  - Assets/SoloLeveling/Models/Exports/SkillTreeStages.fbx
  - Blender/Renders/SkillTreeStages_Preview.png
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
UNITY_EXPORT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Models", "Exports")
RENDER_DIR = os.path.join(SCRIPT_DIR, "Renders")
BLEND_OUT = os.path.join(SCRIPT_DIR, "SkillTree_Stages.blend")
FBX_OUT = os.path.join(UNITY_EXPORT_DIR, "SkillTreeStages.fbx")
PREVIEW_OUT = os.path.join(RENDER_DIR, "SkillTreeStages_Preview.png")

os.makedirs(UNITY_EXPORT_DIR, exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)


# ---------------------------------------------------------------------------
# CANONICAL NODE POSITIONS (1 unit = 100 UI px, X=right, Y=depth, Z=up)
# ---------------------------------------------------------------------------
HORIZON_Z = -1.14
P_ORIGIN = Vector((0.0, 0.0, -0.88))
P_FORK = Vector((0.0, 0.02, 0.16))

P_L1 = Vector((-1.50, -0.04, 0.82))
P_L2 = Vector((-2.88, 0.06, 1.82))
P_L3a = Vector((-1.86, -0.10, 2.78))
P_L3b = Vector((-4.52, 0.08, 1.98))
P_L4 = Vector((-3.96, -0.06, 2.94))
P_L5 = Vector((-2.76, -0.02, 3.48))

P_R1 = Vector((1.52, -0.04, 0.84))
P_R2 = Vector((2.90, 0.06, 1.80))
P_R3a = Vector((1.88, -0.10, 2.80))
P_R3b = Vector((4.54, 0.08, 2.00))
P_R4 = Vector((3.94, -0.06, 2.92))
P_R5 = Vector((2.76, -0.02, 3.48))

P_ROOT_C1 = Vector((0.0, -0.02, -2.06))
P_ROOT_C2 = Vector((-0.12, 0.06, -3.04))
P_ROOT_L1 = Vector((-1.46, -0.05, -1.92))
P_ROOT_L2 = Vector((-2.78, 0.08, -2.76))
P_ROOT_R1 = Vector((1.48, -0.05, -1.94))
P_ROOT_R2 = Vector((2.80, 0.08, -2.78))


# ---------------------------------------------------------------------------
# MATERIALS
# ---------------------------------------------------------------------------
def make_material(name, base_color, roughness=0.72, metallic=0.0, emission_color=None, emission_strength=0.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission_color is not None and emission_strength > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission_color, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def create_all_materials():
    return {
        "bark_light": make_material("Tree_Bark_Light", (0.31, 0.21, 0.13), roughness=0.78),
        "vein_glow": make_material("Tree_Vein_Glow", (1.0, 0.82, 0.36), roughness=0.22, emission_color=(1.0, 0.80, 0.34), emission_strength=3.6),
        "foliage": make_material("Tree_Foliage_Canopy", (0.32, 0.70, 0.40), roughness=0.48, emission_color=(0.30, 0.76, 0.42), emission_strength=0.82),
        "seed_shell": make_material("Tree_Seed_Shell", (0.38, 0.27, 0.16), roughness=0.54),
        "bark_dark": make_material("Root_Bark_Dark", (0.11, 0.08, 0.16), roughness=0.80),
        "vein_shadow": make_material("Root_Vein_Shadow", (0.58, 0.26, 0.88), roughness=0.24, emission_color=(0.60, 0.24, 0.92), emission_strength=3.1),
    }


# ---------------------------------------------------------------------------
# BMESH PROCEDURAL GEOMETRY HELPERS
# ---------------------------------------------------------------------------
def eval_bezier(p0, p1, p2, p3, t):
    u = 1.0 - t
    return (u * u * u) * p0 + (3.0 * u * u * t) * p1 + (3.0 * u * t * t) * p2 + (t * t * t) * p3


def eval_bezier_tangent(p0, p1, p2, p3, t):
    u = 1.0 - t
    d = 3.0 * u * u * (p1 - p0) + 6.0 * u * t * (p2 - p1) + 3.0 * t * t * (p3 - p2)
    if d.length < 1e-5:
        d = p3 - p0
    if d.length < 1e-5:
        return Vector((0.0, 0.0, 1.0))
    return d.normalized()


def frame_from_tangent(tangent, prev_normal=None):
    if prev_normal is not None:
        n = prev_normal - tangent * prev_normal.dot(tangent)
        if n.length > 1e-4:
            n.normalize()
            b = tangent.cross(n).normalized()
            return n, b
    up_ref = Vector((0.0, 1.0, 0.0)) if abs(tangent.y) < 0.9 else Vector((1.0, 0.0, 0.0))
    n = tangent.cross(up_ref).normalized()
    b = tangent.cross(n).normalized()
    return n, b


def add_organic_tube(
    bm,
    p0,
    p1,
    p2,
    p3,
    r0,
    r1,
    rings=14,
    sides=12,
    mat_index=0,
    rib_amp=0.14,
    rib_freq=6,
    twist_turns=0.8,
    knot_bulge=0.0,
    cap_end=True,
):
    ring_verts = []
    prev_n = None
    for i in range(rings + 1):
        t = i / float(rings)
        pos = eval_bezier(p0, p1, p2, p3, t)
        tan = eval_bezier_tangent(p0, p1, p2, p3, t)
        n, b = frame_from_tangent(tan, prev_n)
        prev_n = n

        base_r = r0 + (r1 - r0) * (t ** 0.82)
        if knot_bulge > 0.0:
            # Subtle muscular swell at start/end joints
            base_r *= 1.0 + knot_bulge * math.exp(-((t - 0.15) / 0.18) ** 2)

        verts_here = []
        for s in range(sides):
            ang = (2.0 * math.pi * s) / float(sides)
            flute = 1.0 + rib_amp * math.sin(ang * rib_freq + t * twist_turns * 2.0 * math.pi)
            r = max(0.006, base_r * flute)
            offset = (n * math.cos(ang) + b * math.sin(ang)) * r
            verts_here.append(bm.verts.new(pos + offset))
        ring_verts.append(verts_here)

    for i in range(rings):
        r_a = ring_verts[i]
        r_b = ring_verts[i + 1]
        for s in range(sides):
            s_next = (s + 1) % sides
            f = bm.faces.new((r_a[s], r_a[s_next], r_b[s_next], r_b[s]))
            f.material_index = mat_index
            f.smooth = True

    if cap_end and r1 > 0.008:
        tip_pos = p3 + eval_bezier_tangent(p0, p1, p2, p3, 1.0) * (r1 * 0.72)
        tip_v = bm.verts.new(tip_pos)
        last_ring = ring_verts[-1]
        for s in range(sides):
            s_next = (s + 1) % sides
            f = bm.faces.new((last_ring[s], last_ring[s_next], tip_v))
            f.material_index = mat_index
            f.smooth = True


def add_vein_ribbon(bm, p0, p1, p2, p3, bark_r0, bark_r1, vein_r0, vein_r1, phase=0.0, twist=1.4, rings=16, mat_index=1):
    """Creates a luminous sap/shadow vein winding visibly along the front-facing bark ridges."""
    prev_n = None
    pts = []
    for i in range(rings + 1):
        t = i / float(rings)
        pos = eval_bezier(p0, p1, p2, p3, t)
        tan = eval_bezier_tangent(p0, p1, p2, p3, t)
        n, b = frame_from_tangent(tan, prev_n)
        prev_n = n
        bark_r = bark_r0 + (bark_r1 - bark_r0) * (t ** 0.82)
        ang = phase + math.sin(t * math.pi * twist) * 0.85
        front_dir = Vector((math.sin(ang) * 0.62, -0.88, math.cos(ang) * 0.25)).normalized()
        pts.append(pos + front_dir * (bark_r * 0.98))

    ring_verts = []
    sides = 6
    for i, pos in enumerate(pts):
        t = i / float(rings)
        tan = (pts[i + 1] - pos).normalized() if i < len(pts) - 1 else (pos - pts[i - 1]).normalized()
        n, b = frame_from_tangent(tan)
        vr = max(0.006, vein_r0 + (vein_r1 - vein_r0) * t)
        vlist = []
        for s in range(sides):
            ang = (2.0 * math.pi * s) / float(sides)
            vlist.append(bm.verts.new(pos + (n * math.cos(ang) + b * math.sin(ang)) * vr))
        ring_verts.append(vlist)

    for i in range(rings):
        ra = ring_verts[i]
        rb = ring_verts[i + 1]
        for s in range(sides):
            sn = (s + 1) % sides
            f = bm.faces.new((ra[s], ra[sn], rb[sn], rb[s]))
            f.material_index = mat_index
            f.smooth = True


def add_leaf_blade(bm, base_pos, direction, length, width, thickness=0.022, mat_index=2):
    d = direction.normalized()
    up_ref = Vector((0.0, -1.0, 0.0)) if abs(d.y) < 0.88 else Vector((0.0, 0.0, 1.0))
    side = d.cross(up_ref).normalized()
    up = side.cross(d).normalized()

    p_base = base_pos
    p_mid = base_pos + d * (length * 0.45) + up * (length * 0.10)
    p_tip = base_pos + d * length - up * (length * 0.06)

    v_base = bm.verts.new(p_base)
    v_left = bm.verts.new(p_mid + side * (width * 0.55))
    v_right = bm.verts.new(p_mid - side * (width * 0.55))
    v_top = bm.verts.new(p_mid + up * thickness)
    v_bot = bm.verts.new(p_mid - up * thickness)
    v_tip = bm.verts.new(p_tip)

    for tri in (
        (v_base, v_left, v_top),
        (v_left, v_tip, v_top),
        (v_base, v_top, v_right),
        (v_top, v_tip, v_right),
        (v_base, v_bot, v_left),
        (v_left, v_bot, v_tip),
        (v_base, v_right, v_bot),
        (v_right, v_tip, v_bot),
    ):
        f = bm.faces.new(tri)
        f.material_index = mat_index
        f.smooth = True


def add_foliage_cluster(bm, center, main_dir, count=10, leaf_len=0.42, leaf_w=0.22, spread=0.92, mat_index=2, seed_offset=0.0):
    d0 = main_dir.normalized()
    up_ref = Vector((0.0, -1.0, 0.0)) if abs(d0.y) < 0.85 else Vector((0.0, 0.0, 1.0))
    s_vec = d0.cross(up_ref).normalized()
    u_vec = s_vec.cross(d0).normalized()

    # 1. Lush volumetric stylized canopy cloud (overlapping organic sculpted foliage puffs)
    puff_radius = leaf_len * 0.72
    puff_offsets = [
        Vector((0.0, 0.05, 0.0)),
        s_vec * (puff_radius * 0.65) + Vector((0.0, 0.08, -puff_radius * 0.15)),
        -s_vec * (puff_radius * 0.65) + Vector((0.0, 0.08, -puff_radius * 0.15)),
        d0 * (puff_radius * 0.45) + Vector((0.0, 0.02, puff_radius * 0.25)),
    ]
    for pi, p_off in enumerate(puff_offsets):
        p_pos = center + p_off
        p_rad = puff_radius * (0.95 if pi == 0 else 0.74)
        ret = bmesh.ops.create_icosphere(
            bm,
            subdivisions=2,
            radius=p_rad,
            matrix=Matrix.Translation(p_pos) @ Matrix.Diagonal((1.22, 0.58, 0.86, 1.0))
        )
        vert_set = set(ret["verts"])
        for v in ret["verts"]:
            nudge = 1.0 + 0.14 * math.sin(v.co.x * 6.5 + seed_offset + pi) * math.cos(v.co.z * 6.0 - seed_offset)
            v.co = p_pos + (v.co - p_pos) * nudge
        for f in bm.faces:
            if all(v in vert_set for v in f.verts):
                f.material_index = mat_index
                f.smooth = True

    # 2. Radiating stylized outer leaf blades framing the canopy volume
    for layer in range(2):
        layer_count = count if layer == 0 else max(6, int(count * 0.7))
        len_mult = 1.12 if layer == 0 else 0.85
        for i in range(layer_count):
            phi = (i / float(max(1, layer_count))) * 2.0 * math.pi + seed_offset + layer * 0.75
            tilt = (0.45 + 0.55 * ((i % 3) / 2.0)) * spread * (1.0 - layer * 0.15)
            ldir = (d0 * (1.0 - 0.28 * tilt) + (s_vec * math.cos(phi) + u_vec * math.sin(phi)) * tilt).normalized()
            lpos = center + ldir * (puff_radius * 0.62) + Vector((0.0, -0.05 * layer, 0.0))
            add_leaf_blade(bm, lpos, ldir, leaf_len * len_mult * (0.90 + 0.24 * (i % 2)), leaf_w * (1.16 - layer * 0.14), 0.022, mat_index=mat_index)


def add_mana_blossom(bm, center, radius=0.075, mat_index=1):
    """Adds a small glowing crystalline blossom/mana bud nestled inside canopy boughs."""
    ret = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=radius, matrix=Matrix.Translation(center))
    vert_set = set(ret["verts"])
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            f.material_index = mat_index
            f.smooth = True


def add_soil_mound(bm, z_level, radius_x, height, mat_index=0):
    rings = 7
    sides = 20
    ring_verts = []
    for r_i in range(rings):
        t = (r_i + 1) / float(rings)
        rad = radius_x * t
        # Smooth bell-curve earth hillock that tapers softly into the ground horizon
        bell = math.exp(-3.2 * t * t) * (1.0 - t * 0.25)
        z = z_level + height * bell
        vlist = []
        for s in range(sides):
            ang = (2.0 * math.pi * s) / float(sides)
            nudge = 1.0 + 0.08 * math.sin(ang * 5.0 + r_i)
            vlist.append(bm.verts.new(Vector((math.cos(ang) * rad * nudge, math.sin(ang) * rad * 0.55 * nudge, z))))
        ring_verts.append(vlist)

    top_v = bm.verts.new(Vector((0.0, 0.0, z_level + height)))
    for s in range(sides):
        sn = (s + 1) % sides
        f = bm.faces.new((top_v, ring_verts[0][sn], ring_verts[0][s]))
        f.material_index = mat_index
        f.smooth = True

    for r_i in range(rings - 1):
        ra = ring_verts[r_i]
        rb = ring_verts[r_i + 1]
        for s in range(sides):
            sn = (s + 1) % sides
            f = bm.faces.new((ra[s], ra[sn], rb[sn], rb[s]))
            f.material_index = mat_index
            f.smooth = True


def branch_ctrl(p0, p3, from_origin=False, is_left=False):
    delta = p3 - p0
    if from_origin:
        c1 = Vector((p0.x + (-0.14 if is_left else 0.14), p0.y - 0.05, p0.z + 1.08))
        c2 = Vector((p3.x * 0.45, p3.y + 0.06, p3.z - 0.30))
    else:
        arch = max(0.16, min(0.44, delta.length * 0.18))
        c1 = p0 + delta * 0.34 + Vector(((-0.46 if is_left else 0.46) * arch, -0.06, arch * 0.74))
        c2 = p0 + delta * 0.72 + Vector((0.0, 0.05, -arch * 0.24))
    return c1, c2


def add_branch_with_vein(bm, p0, p3, r0, r1, from_origin=False, is_left=False, add_vein=True, vein_scale=1.0, sides=11, rings=12):
    c1, c2 = branch_ctrl(p0, p3, from_origin=from_origin, is_left=is_left)
    add_organic_tube(bm, p0, c1, c2, p3, r0, r1, rings=rings, sides=sides, mat_index=0, rib_amp=0.14, twist_turns=0.65, knot_bulge=0.08)
    if add_vein:
        add_vein_ribbon(bm, p0, c1, c2, p3, r0, r1, max(0.014, r0 * 0.20 * vein_scale), max(0.010, r1 * 0.18 * vein_scale), phase=0.35 if is_left else -0.35, rings=rings, mat_index=1)
    return c1, c2


# ---------------------------------------------------------------------------
# BUILD 6 UPPER TREE STAGES (0 = Seed .. 5 = Monarch World-Tree)
# ---------------------------------------------------------------------------
def build_upper_stage(stage_idx, mats):
    bm = bmesh.new()

    # Materials order: 0 = bark_light, 1 = vein_glow, 2 = foliage, 3 = seed_shell
    if stage_idx == 0:
        # STAGE 0: Prominent Ancient Seed with split glowing core and twin sprouting leaves
        add_soil_mound(bm, HORIZON_Z, 0.62, 0.22, mat_index=0)
        seed_base = Vector((0.0, 0.0, HORIZON_Z + 0.04))
        seed_top = Vector((0.0, 0.0, -0.36))
        rings = 14
        sides = 16
        ring_verts = []
        for i in range(1, rings):
            t = i / float(rings)
            z = seed_base.z + (seed_top.z - seed_base.z) * t
            r = 0.40 * math.sin(t * math.pi) * (1.20 - 0.36 * t)
            vlist = []
            for s in range(sides):
                ang = (2.0 * math.pi * s) / float(sides)
                flute = 1.0 + 0.11 * math.cos(ang * 6.0 + t * 1.6)
                vlist.append(bm.verts.new(Vector((math.cos(ang) * r * flute, math.sin(ang) * r * 0.85 * flute, z))))
            ring_verts.append(vlist)
        v_bot = bm.verts.new(seed_base)
        v_top = bm.verts.new(seed_top)
        for s in range(sides):
            sn = (s + 1) % sides
            f1 = bm.faces.new((v_bot, ring_verts[0][s], ring_verts[0][sn]))
            f1.material_index = 3
            f1.smooth = True
            f2 = bm.faces.new((ring_verts[-1][s], v_top, ring_verts[-1][sn]))
            f2.material_index = 3
            f2.smooth = True
        for i in range(len(ring_verts) - 1):
            ra, rb = ring_verts[i], ring_verts[i + 1]
            for s in range(sides):
                sn = (s + 1) % sides
                f = bm.faces.new((ra[s], rb[s], rb[sn], ra[sn]))
                f.material_index = 3
                f.smooth = True

        add_vein_ribbon(
            bm,
            Vector((0.0, 0.0, HORIZON_Z + 0.12)),
            Vector((-0.07, -0.03, -0.82)),
            Vector((0.07, -0.03, -0.58)),
            Vector((0.0, 0.0, -0.34)),
            0.32, 0.10, 0.045, 0.024, rings=12, mat_index=1
        )
        add_foliage_cluster(bm, seed_top + Vector((0.0, -0.02, -0.02)), Vector((0.0, -0.1, 1.0)), count=6, leaf_len=0.34, leaf_w=0.16, spread=0.85, seed_offset=0.2)

    else:
        # Much thicker, grander progression across Stages 1..5!
        thickness_scale = [0.0, 0.92, 1.18, 1.44, 1.72, 2.02][stage_idx]
        mound_r = 0.78 + stage_idx * 0.16
        add_soil_mound(bm, HORIZON_Z, mound_r, 0.16 + stage_idx * 0.025, mat_index=0)

        # Massive gnarled World-Tree trunk flare -> Origin -> Crown Fork
        r_flare = 0.46 * thickness_scale
        r_orig = 0.30 * thickness_scale
        r_fork = 0.25 * thickness_scale

        add_organic_tube(
            bm,
            Vector((0.0, 0.0, HORIZON_Z)),
            Vector((0.0, 0.0, HORIZON_Z + 0.12)),
            Vector((0.0, 0.0, P_ORIGIN.z - 0.08)),
            P_ORIGIN,
            r_flare, r_orig, rings=8, sides=14, mat_index=0, rib_amp=0.18, rib_freq=6, twist_turns=0.35, cap_end=False
        )

        # Sculpted braided buttress roots gripping the earth at the trunk base (all stages 1..5!)
        buttress_count = 2 if stage_idx == 1 else (4 if stage_idx <= 3 else 6)
        for bi in range(buttress_count):
            side_sign = -1.0 if (bi % 2 == 0) else 1.0
            layer_mul = 1.0 - (bi // 2) * 0.20
            z_off = (bi // 2) * 0.12
            add_organic_tube(
                bm,
                Vector((side_sign * r_flare * 1.18 * layer_mul, -0.05 - (bi // 2) * 0.04, HORIZON_Z + 0.02)),
                Vector((side_sign * r_flare * 0.85 * layer_mul, -0.09, HORIZON_Z + 0.26 + z_off)),
                Vector((side_sign * r_orig * 0.56 * layer_mul, -0.05, P_ORIGIN.z + 0.25 + z_off)),
                Vector((side_sign * r_orig * 0.24 * layer_mul, 0.0, P_ORIGIN.z + 0.65 + z_off)),
                r_flare * 0.34 * layer_mul, 0.032, rings=8, sides=8, mat_index=0, rib_amp=0.12, cap_end=True
            )

        top_trunk_end = Vector((0.0, 0.0, 0.04)) if stage_idx == 1 else P_FORK
        add_organic_tube(
            bm,
            P_ORIGIN,
            Vector((-0.11, -0.03, -0.52)),
            Vector((0.09, 0.03, -0.18)),
            top_trunk_end,
            r_orig, r_fork, rings=12, sides=14, mat_index=0, rib_amp=0.17, rib_freq=6, twist_turns=0.80, knot_bulge=0.07, cap_end=(stage_idx == 1)
        )

        # Intertwined twisted wood-bark vines hugging the central trunk for ancient World-Tree silhouette
        if stage_idx >= 2:
            for twist_s in (-1.0, 1.0):
                add_organic_tube(
                    bm,
                    Vector((twist_s * r_orig * 0.55, -0.04, P_ORIGIN.z - 0.10)),
                    Vector((-twist_s * r_orig * 0.72, -0.10, -0.50)),
                    Vector((twist_s * r_fork * 0.68, -0.06, -0.16)),
                    Vector((twist_s * r_fork * 0.45, 0.0, top_trunk_end.z + 0.12)),
                    r_orig * 0.30, r_fork * 0.22, rings=10, sides=8, mat_index=0, rib_amp=0.08, cap_end=False
                )

        # Twin sleek intertwined glowing sap veins nestled into the trunk bark!
        add_vein_ribbon(
            bm,
            Vector((0.0, 0.0, HORIZON_Z + 0.05)),
            Vector((-0.09, -0.03, -0.55)),
            Vector((0.08, -0.02, -0.20)),
            top_trunk_end,
            r_flare * 0.90, r_fork, 0.020 * thickness_scale, 0.015 * thickness_scale,
            phase=0.20, twist=1.5, rings=16, mat_index=1
        )
        if stage_idx >= 2:
            add_vein_ribbon(
                bm,
                Vector((0.0, 0.0, HORIZON_Z + 0.05)),
                Vector((0.09, -0.03, -0.52)),
                Vector((-0.07, -0.02, -0.18)),
                top_trunk_end,
                r_flare * 0.88, r_fork, 0.016 * thickness_scale, 0.012 * thickness_scale,
                phase=-0.40, twist=-1.4, rings=16, mat_index=1
            )

        if stage_idx == 1:
            # STAGE 1: Sturdy Young Sapling with rich dual boughs & lush crown leaves
            shoot_l = P_FORK.lerp(P_L1, 0.68)
            shoot_r = P_FORK.lerp(P_R1, 0.68)
            add_branch_with_vein(bm, top_trunk_end, shoot_l, r_fork * 0.78, 0.055, is_left=True, vein_scale=0.95, sides=10, rings=10)
            add_branch_with_vein(bm, top_trunk_end, shoot_r, r_fork * 0.78, 0.055, is_left=False, vein_scale=0.95, sides=10, rings=10)
            add_foliage_cluster(bm, shoot_l, Vector((-0.8, -0.1, 0.9)), count=9, leaf_len=0.38, leaf_w=0.18, seed_offset=0.2)
            add_foliage_cluster(bm, shoot_r, Vector((0.8, -0.1, 0.9)), count=9, leaf_len=0.38, leaf_w=0.18, seed_offset=1.1)
            add_foliage_cluster(bm, top_trunk_end + Vector((0.0, -0.02, 0.14)), Vector((0.0, -0.1, 1.0)), count=8, leaf_len=0.34, leaf_w=0.16, seed_offset=0.7)

        if stage_idx >= 2:
            # STAGE 2+: Thick muscular primary boughs L1 -> L2 and R1 -> R2
            r_l1 = 0.165 * thickness_scale
            r_l2 = 0.118 * thickness_scale
            add_branch_with_vein(bm, P_FORK, P_L1, r_fork * 0.88, r_l1, is_left=True, vein_scale=1.05, sides=12, rings=12)
            add_branch_with_vein(bm, P_FORK, P_R1, r_fork * 0.88, r_l1, is_left=False, vein_scale=1.05, sides=12, rings=12)

            l2_target = P_L2 if stage_idx >= 3 else P_L1.lerp(P_L2, 0.82)
            r2_target = P_R2 if stage_idx >= 3 else P_R1.lerp(P_R2, 0.82)
            add_branch_with_vein(bm, P_L1, l2_target, r_l1, r_l2, is_left=True, vein_scale=1.0, sides=11, rings=11)
            add_branch_with_vein(bm, P_R1, r2_target, r_l1, r_l2, is_left=False, vein_scale=1.0, sides=11, rings=11)

            # Sturdy lateral offshoot boughs
            twig_l1 = P_L1 + Vector((-1.05, 0.06, -0.06))
            twig_r1 = P_R1 + Vector((1.05, 0.06, -0.06))
            add_branch_with_vein(bm, P_L1, twig_l1, r_l1 * 0.56, 0.036, is_left=True, add_vein=(stage_idx >= 3), sides=8, rings=8)
            add_branch_with_vein(bm, P_R1, twig_r1, r_l1 * 0.56, 0.036, is_left=False, add_vein=(stage_idx >= 3), sides=8, rings=8)

            leaf_sz = 0.42 + stage_idx * 0.055
            add_foliage_cluster(bm, twig_l1, Vector((-0.9, -0.1, 0.4)), count=10, leaf_len=leaf_sz, leaf_w=0.22, seed_offset=0.4)
            add_foliage_cluster(bm, twig_r1, Vector((0.9, -0.1, 0.4)), count=10, leaf_len=leaf_sz, leaf_w=0.22, seed_offset=1.8)
            # Lush canopy bridging mid-boughs so there are no bare gaps
            add_foliage_cluster(bm, P_FORK.lerp(P_L1, 0.72), Vector((-0.6, -0.1, 0.8)), count=8, leaf_len=leaf_sz * 0.85, leaf_w=0.20, seed_offset=0.6)
            add_foliage_cluster(bm, P_FORK.lerp(P_R1, 0.72), Vector((0.6, -0.1, 0.8)), count=8, leaf_len=leaf_sz * 0.85, leaf_w=0.20, seed_offset=2.2)
            add_foliage_cluster(bm, P_L1.lerp(l2_target, 0.60), Vector((-0.7, -0.1, 0.7)), count=9, leaf_len=leaf_sz * 0.90, leaf_w=0.21, seed_offset=1.3)
            add_foliage_cluster(bm, P_R1.lerp(r2_target, 0.60), Vector((0.7, -0.1, 0.7)), count=9, leaf_len=leaf_sz * 0.90, leaf_w=0.21, seed_offset=2.6)

            if stage_idx == 2:
                add_foliage_cluster(bm, l2_target, Vector((-0.8, -0.1, 0.8)), count=11, leaf_len=leaf_sz * 1.05, leaf_w=0.23, seed_offset=0.9)
                add_foliage_cluster(bm, r2_target, Vector((0.8, -0.1, 0.8)), count=11, leaf_len=leaf_sz * 1.05, leaf_w=0.23, seed_offset=2.1)
                add_foliage_cluster(bm, P_FORK + Vector((0.0, 0.04, 0.72)), Vector((0.0, -0.1, 1.0)), count=11, leaf_len=leaf_sz * 1.05, leaf_w=0.23, seed_offset=1.4)

        if stage_idx >= 3:
            # STAGE 3+: Thick Secondary Limbs L3a, L3b, L4 & R3a, R3b, R4
            r_sec = 0.098 * thickness_scale
            r_tip = 0.058 * thickness_scale
            reach_t = 1.0 if stage_idx >= 4 else 0.84

            t_l3a = P_L2.lerp(P_L3a, reach_t)
            t_l3b = P_L2.lerp(P_L3b, reach_t)
            t_l4 = P_L2.lerp(P_L4, reach_t)
            t_r3a = P_R2.lerp(P_R3a, reach_t)
            t_r3b = P_R2.lerp(P_R3b, reach_t)
            t_r4 = P_R2.lerp(P_R4, reach_t)

            add_branch_with_vein(bm, P_L2, t_l3a, r_sec, r_tip, is_left=False, add_vein=True, sides=10, rings=10)
            add_branch_with_vein(bm, P_L2, t_l3b, r_sec, r_tip, is_left=True, add_vein=True, sides=10, rings=10)
            add_branch_with_vein(bm, P_L2, t_l4, r_sec * 1.18, r_tip * 1.18, is_left=True, add_vein=True, sides=10, rings=11)

            add_branch_with_vein(bm, P_R2, t_r3a, r_sec, r_tip, is_left=True, add_vein=True, sides=10, rings=10)
            add_branch_with_vein(bm, P_R2, t_r3b, r_sec, r_tip, is_left=False, add_vein=True, sides=10, rings=10)
            add_branch_with_vein(bm, P_R2, t_r4, r_sec * 1.18, r_tip * 1.18, is_left=False, add_vein=True, sides=10, rings=11)

            leaf_sz = 0.48 + stage_idx * 0.055
            add_foliage_cluster(bm, t_l3a, Vector((0.4, -0.1, 1.0)), count=12, leaf_len=leaf_sz, leaf_w=0.24, seed_offset=0.3)
            add_foliage_cluster(bm, t_l3b, Vector((-1.0, -0.1, 0.3)), count=12, leaf_len=leaf_sz, leaf_w=0.24, seed_offset=1.4)
            add_foliage_cluster(bm, t_r3a, Vector((-0.4, -0.1, 1.0)), count=12, leaf_len=leaf_sz, leaf_w=0.24, seed_offset=2.2)
            add_foliage_cluster(bm, t_r3b, Vector((1.0, -0.1, 0.3)), count=12, leaf_len=leaf_sz, leaf_w=0.24, seed_offset=0.8)

            add_mana_blossom(bm, P_L2 + Vector((0.0, -0.10, 0.10)), 0.065)
            add_mana_blossom(bm, P_R2 + Vector((0.0, -0.10, 0.10)), 0.065)

            if stage_idx == 3:
                add_foliage_cluster(bm, t_l4, Vector((-0.5, -0.1, 0.9)), count=11, leaf_len=leaf_sz, leaf_w=0.24, seed_offset=1.1)
                add_foliage_cluster(bm, t_r4, Vector((0.5, -0.1, 0.9)), count=11, leaf_len=leaf_sz, leaf_w=0.24, seed_offset=2.7)

        if stage_idx >= 4:
            # STAGE 4+: Majestic Crown Boughs L5 & R5 + Interlocking Inner Heartwood Canopy
            r_cap_start = 0.078 * thickness_scale
            r_cap_end = 0.042 * thickness_scale
            cap_t = 1.0 if stage_idx == 5 else 0.78

            t_l5 = P_L4.lerp(P_L5, cap_t)
            t_r5 = P_R4.lerp(P_R5, cap_t)
            add_branch_with_vein(bm, P_L4, t_l5, r_cap_start, r_cap_end, is_left=False, add_vein=True, vein_scale=1.2, sides=9, rings=10)
            add_branch_with_vein(bm, P_R4, t_r5, r_cap_start, r_cap_end, is_left=True, add_vein=True, vein_scale=1.2, sides=9, rings=10)

            ext_l4 = P_L4 + Vector((-0.78, 0.04, 0.62))
            ext_r4 = P_R4 + Vector((0.78, 0.04, 0.62))
            add_branch_with_vein(bm, P_L4, ext_l4, r_cap_start * 0.75, 0.028, is_left=True, add_vein=True, sides=8, rings=8)
            add_branch_with_vein(bm, P_R4, ext_r4, r_cap_start * 0.75, 0.028, is_left=False, add_vein=True, sides=8, rings=8)

            # Thick inner cathedral arches springing from the main fork into the heart of the crown
            inner_l = P_FORK + Vector((-0.92, 0.08, 2.05))
            inner_r = P_FORK + Vector((0.92, 0.08, 2.05))
            add_branch_with_vein(bm, P_FORK, inner_l, r_fork * 0.52, 0.036, is_left=True, add_vein=True, sides=9, rings=10)
            add_branch_with_vein(bm, P_FORK, inner_r, r_fork * 0.52, 0.036, is_left=False, add_vein=True, sides=9, rings=10)

            leaf_sz = 0.62 if stage_idx == 4 else 0.72
            add_foliage_cluster(bm, ext_l4, Vector((-0.7, -0.1, 0.8)), count=14, leaf_len=leaf_sz, leaf_w=0.28, seed_offset=0.5)
            add_foliage_cluster(bm, ext_r4, Vector((0.7, -0.1, 0.8)), count=14, leaf_len=leaf_sz, leaf_w=0.28, seed_offset=1.9)
            add_foliage_cluster(bm, inner_l, Vector((-0.3, -0.1, 1.0)), count=12, leaf_len=leaf_sz * 0.92, leaf_w=0.26, seed_offset=0.2)
            add_foliage_cluster(bm, inner_r, Vector((0.3, -0.1, 1.0)), count=12, leaf_len=leaf_sz * 0.92, leaf_w=0.26, seed_offset=1.5)
            add_foliage_cluster(bm, t_l5, Vector((0.3, -0.1, 1.0)), count=14, leaf_len=leaf_sz * 1.10, leaf_w=0.29, seed_offset=0.9)
            add_foliage_cluster(bm, t_r5, Vector((-0.3, -0.1, 1.0)), count=14, leaf_len=leaf_sz * 1.10, leaf_w=0.29, seed_offset=2.4)
            add_foliage_cluster(bm, P_L2.lerp(P_L4, 0.52), Vector((-0.6, -0.1, 0.8)), count=11, leaf_len=leaf_sz * 0.86, leaf_w=0.24, seed_offset=1.2)
            add_foliage_cluster(bm, P_R2.lerp(P_R4, 0.52), Vector((0.6, -0.1, 0.8)), count=11, leaf_len=leaf_sz * 0.86, leaf_w=0.24, seed_offset=2.8)

            add_mana_blossom(bm, inner_l + Vector((0.0, -0.12, 0.08)), 0.075)
            add_mana_blossom(bm, inner_r + Vector((0.0, -0.12, 0.08)), 0.075)

        if stage_idx == 5:
            # STAGE 5: Monarch World-Tree — Towering central apex crown + luminous blossoms!
            spire_l = P_L5 + Vector((0.88, 0.04, 0.65))
            spire_r = P_R5 + Vector((-0.88, 0.04, 0.65))
            crown_center = Vector((0.0, 0.04, 4.02))
            inner_l_tip = P_FORK + Vector((-0.92, 0.08, 2.05))
            inner_r_tip = P_FORK + Vector((0.92, 0.08, 2.05))
            add_branch_with_vein(bm, P_L5, spire_l, 0.068, 0.026, is_left=False, add_vein=True, vein_scale=1.3, sides=8, rings=8)
            add_branch_with_vein(bm, P_R5, spire_r, 0.068, 0.026, is_left=True, add_vein=True, vein_scale=1.3, sides=8, rings=8)
            add_branch_with_vein(bm, inner_l_tip, crown_center, 0.044, 0.020, is_left=False, add_vein=True, vein_scale=1.1, sides=8, rings=8)
            add_branch_with_vein(bm, inner_r_tip, crown_center, 0.044, 0.020, is_left=True, add_vein=True, vein_scale=1.1, sides=8, rings=8)

            add_foliage_cluster(bm, spire_l, Vector((0.4, -0.1, 0.9)), count=15, leaf_len=0.78, leaf_w=0.30, seed_offset=0.1)
            add_foliage_cluster(bm, spire_r, Vector((-0.4, -0.1, 0.9)), count=15, leaf_len=0.78, leaf_w=0.30, seed_offset=1.6)
            add_foliage_cluster(bm, crown_center, Vector((0.0, -0.1, 1.0)), count=18, leaf_len=0.84, leaf_w=0.32, seed_offset=0.8)
            add_foliage_cluster(bm, Vector((0.0, 0.06, 3.05)), Vector((0.0, -0.1, 1.0)), count=15, leaf_len=0.74, leaf_w=0.28, seed_offset=2.1)
            add_foliage_cluster(bm, Vector((-1.45, 0.05, 3.35)), Vector((-0.3, -0.1, 1.0)), count=13, leaf_len=0.68, leaf_w=0.26, seed_offset=0.4)
            add_foliage_cluster(bm, Vector((1.45, 0.05, 3.35)), Vector((0.3, -0.1, 1.0)), count=13, leaf_len=0.68, leaf_w=0.26, seed_offset=1.9)

            add_mana_blossom(bm, crown_center + Vector((0.0, -0.14, 0.05)), 0.095)
            add_mana_blossom(bm, P_L5 + Vector((0.1, -0.12, 0.12)), 0.075)
            add_mana_blossom(bm, P_R5 + Vector((-0.1, -0.12, 0.12)), 0.075)

    mesh = bpy.data.meshes.new(f"Tree_Stage_{stage_idx}_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(f"Tree_Stage_{stage_idx}", mesh)
    bpy.context.scene.collection.objects.link(obj)
    for m_key in ("bark_light", "vein_glow", "foliage", "seed_shell"):
        obj.data.materials.append(mats[m_key])
    return obj


# ---------------------------------------------------------------------------
# BUILD 6 LOWER ROOT STAGES (0 = Seed Rootlet .. 5 = Sovereign Void-Roots)
# ---------------------------------------------------------------------------
def add_root_curve(bm, p0, p1, p2, p3, r0, r1, add_vein=True, vein_scale=1.0, sides=10, rings=12):
    add_organic_tube(bm, p0, p1, p2, p3, r0, r1, rings=rings, sides=sides, mat_index=0, rib_amp=0.16, rib_freq=6, twist_turns=0.85, knot_bulge=0.06)
    if add_vein:
        add_vein_ribbon(bm, p0, p1, p2, p3, r0, r1, max(0.012, r0 * 0.22 * vein_scale), max(0.008, r1 * 0.18 * vein_scale), phase=0.25, twist=1.4, rings=rings, mat_index=1)


def build_root_stage(stage_idx, mats):
    bm = bmesh.new()

    base = Vector((0.0, 0.0, HORIZON_Z + 0.03))
    scale = [0.68, 0.85, 1.04, 1.25, 1.48, 1.72][stage_idx]

    if stage_idx == 0:
        # STAGE 0: Prominent embryonic radicle + twin anchor tendrils
        add_root_curve(
            bm, base,
            Vector((-0.05, -0.02, -1.32)), Vector((0.05, 0.02, -1.52)), Vector((-0.03, 0.0, -1.72)),
            0.15, 0.028, add_vein=True, vein_scale=0.9, sides=9, rings=9
        )
        add_root_curve(
            bm, base,
            Vector((-0.18, -0.03, -1.28)), Vector((-0.34, 0.02, -1.42)), Vector((-0.48, 0.02, -1.56)),
            0.085, 0.016, add_vein=False, sides=8, rings=8
        )
        add_root_curve(
            bm, base,
            Vector((0.18, -0.03, -1.28)), Vector((0.34, 0.02, -1.42)), Vector((0.48, 0.02, -1.56)),
            0.085, 0.016, add_vein=False, sides=8, rings=8
        )

    else:
        c1_target = base.lerp(P_ROOT_C1, 0.84 if stage_idx == 1 else 1.0)
        r_c0 = 0.25 * scale
        r_c1 = 0.14 * scale
        add_root_curve(
            bm, base,
            Vector((-0.08, -0.03, -1.48)), Vector((0.09, 0.03, -1.80)), c1_target,
            r_c0, r_c1, add_vein=True, vein_scale=1.0, sides=11, rings=11
        )

        lat_t = 0.72 if stage_idx == 1 else 1.0
        l1_target = base.lerp(P_ROOT_L1, lat_t)
        r1_target = base.lerp(P_ROOT_R1, lat_t)
        r_lat0 = 0.18 * scale
        r_lat1 = 0.095 * scale

        add_root_curve(
            bm, Vector((-0.10, 0.0, HORIZON_Z)),
            Vector((-0.58, -0.05, -1.28)), Vector((-1.06, 0.03, -1.64)), l1_target,
            r_lat0, r_lat1, add_vein=True, vein_scale=0.95, sides=10, rings=11
        )
        add_root_curve(
            bm, Vector((0.10, 0.0, HORIZON_Z)),
            Vector((0.58, -0.05, -1.28)), Vector((1.08, 0.03, -1.66)), r1_target,
            r_lat0, r_lat1, add_vein=True, vein_scale=0.95, sides=10, rings=11
        )

        if stage_idx >= 2:
            add_root_curve(
                bm, P_ROOT_L1,
                Vector((-1.32, -0.05, -2.35)), Vector((-1.15, 0.04, -2.75)), Vector((-0.95, 0.04, -3.26 if stage_idx >= 4 else -2.88)),
                r_lat1 * 0.72, 0.022, add_vein=(stage_idx >= 3), sides=8, rings=9
            )
            add_root_curve(
                bm, P_ROOT_R1,
                Vector((1.34, -0.05, -2.38)), Vector((1.18, 0.04, -2.78)), Vector((0.96, 0.04, -3.28 if stage_idx >= 4 else -2.90)),
                r_lat1 * 0.72, 0.022, add_vein=(stage_idx >= 3), sides=8, rings=9
            )

        if stage_idx >= 3:
            deep_t = 0.78 if stage_idx == 3 else 1.0
            c2_target = P_ROOT_C1.lerp(P_ROOT_C2, deep_t)
            l2_target = P_ROOT_L1.lerp(P_ROOT_L2, deep_t)
            r2_target = P_ROOT_R1.lerp(P_ROOT_R2, deep_t)

            add_root_curve(
                bm, P_ROOT_C1,
                Vector((0.10, -0.05, -2.42)), Vector((-0.22, 0.05, -2.74)), c2_target,
                r_c1, 0.068 * scale, add_vein=True, vein_scale=1.05, sides=10, rings=11
            )
            add_root_curve(
                bm, P_ROOT_L1,
                Vector((-1.98, -0.05, -2.02)), Vector((-2.28, 0.06, -2.62)), l2_target,
                r_lat1, 0.062 * scale, add_vein=True, vein_scale=1.0, sides=9, rings=11
            )
            add_root_curve(
                bm, P_ROOT_R1,
                Vector((2.00, -0.05, -2.04)), Vector((2.30, 0.06, -2.64)), r2_target,
                r_lat1, 0.062 * scale, add_vein=True, vein_scale=1.0, sides=9, rings=11
            )

        if stage_idx >= 4:
            tip_scale = 1.0 if stage_idx == 4 else 1.25
            add_root_curve(
                bm, P_ROOT_C2,
                Vector((-0.24, -0.04, -3.32)), Vector((0.04, 0.04, -3.55)), Vector((0.14, 0.02, -3.76)),
                0.072 * tip_scale, 0.018, add_vein=True, sides=8, rings=8
            )
            add_root_curve(
                bm, P_ROOT_C2,
                Vector((-0.34, 0.02, -3.26)), Vector((-0.58, -0.04, -3.48)), Vector((-0.76, 0.04, -3.68)),
                0.062 * tip_scale, 0.016, add_vein=True, sides=8, rings=8
            )
            add_root_curve(
                bm, P_ROOT_L2,
                Vector((-3.24, -0.03, -2.96)), Vector((-3.72, 0.04, -3.22)), Vector((-4.18, 0.06, -3.46)),
                0.058 * tip_scale, 0.016, add_vein=True, sides=8, rings=8
            )
            add_root_curve(
                bm, P_ROOT_R2,
                Vector((3.26, -0.03, -2.98)), Vector((3.74, 0.04, -3.24)), Vector((4.20, 0.06, -3.48)),
                0.058 * tip_scale, 0.016, add_vein=True, sides=8, rings=8
            )

        if stage_idx == 5:
            add_root_curve(
                bm, Vector((-0.10, -0.05, HORIZON_Z - 0.05)),
                Vector((-0.48, -0.09, -1.95)), Vector((-0.62, 0.07, -2.65)), Vector((-0.38, -0.02, -3.40)),
                0.105, 0.024, add_vein=True, vein_scale=1.2, sides=8, rings=11
            )
            add_root_curve(
                bm, Vector((0.10, -0.05, HORIZON_Z - 0.05)),
                Vector((0.48, -0.09, -1.98)), Vector((0.64, 0.07, -2.68)), Vector((0.40, -0.02, -3.42)),
                0.105, 0.024, add_vein=True, vein_scale=1.2, sides=8, rings=11
            )

    mesh = bpy.data.meshes.new(f"Root_Stage_{stage_idx}_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(f"Root_Stage_{stage_idx}", mesh)
    bpy.context.scene.collection.objects.link(obj)
    for m_key in ("bark_dark", "vein_shadow"):
        obj.data.materials.append(mats[m_key])
    return obj


# ---------------------------------------------------------------------------
# MAIN BUILD, PREVIEW RENDER & FBX EXPORT
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def render_stages_preview(upper_objs, root_objs):
    scene = bpy.context.scene
    spacing = 10.6
    for i in range(6):
        x_off = (i - 2.5) * spacing
        upper_objs[i].location = Vector((x_off, 0.0, 0.0))
        root_objs[i].location = Vector((x_off, 0.0, 0.0))

    def add_sun(name, rot_deg, energy, color):
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        scene.collection.objects.link(lo)

    add_sun("KeySun", (58.0, 12.0, -28.0), 3.2, (1.0, 0.95, 0.86))
    add_sun("RimSun", (-42.0, 0.0, 155.0), 1.6, (0.55, 0.72, 1.0))

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 64.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    cam_obj.location = Vector((0.0, -20.0, 0.15))
    cam_obj.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    world = bpy.data.worlds.new("DarkShowcaseWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.025, 0.028, 0.042, 1.0)
        bg.inputs[1].default_value = 1.0
    scene.world = world

    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 640
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = PREVIEW_OUT
    try:
        bpy.ops.render.render(write_still=True)
    except Exception:
        import addon_utils
        addon_utils.enable("cycles")
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 12
        bpy.ops.render.render(write_still=True)

    for i in range(6):
        upper_objs[i].location = Vector((0.0, 0.0, 0.0))
        root_objs[i].location = Vector((0.0, 0.0, 0.0))

    for obj in list(bpy.data.objects):
        if obj.type in ("LIGHT", "CAMERA"):
            bpy.data.objects.remove(obj, do_unlink=True)


def main():
    clear_scene()
    mats = create_all_materials()

    upper_objs = [build_upper_stage(i, mats) for i in range(6)]
    root_objs = [build_root_stage(i, mats) for i in range(6)]

    render_stages_preview(upper_objs, root_objs)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)

    bpy.ops.object.select_all(action="DESELECT")
    for obj in upper_objs + root_objs:
        obj.hide_viewport = False
        obj.hide_render = False
        obj.select_set(True)
    bpy.context.view_layer.objects.active = upper_objs[0]

    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        path_mode="AUTO",
        embed_textures=False,
    )

    print(f"SUCCESS: Saved {BLEND_OUT}")
    print(f"SUCCESS: Exported {FBX_OUT}")
    print(f"SUCCESS: Rendered {PREVIEW_OUT}")


if __name__ == "__main__":
    main()
