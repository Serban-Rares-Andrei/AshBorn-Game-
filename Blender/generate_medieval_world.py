#!/usr/bin/env python3
"""
generate_medieval_world.py
==========================
Procedural 3D Medieval Village & Dark Monster-Infested Forest Pipeline
for Blender 4.2+ / 5.x -> Unity URP.

Generates 20 Unity-ready modular environment FBX assets (19 architecture/forest/prop
prefabs centered cleanly at world origin 0,0,0 + 160m x 160m sculpted World_Terrain_Ground),
synthesizes programmatic PBR PNG texture sets (Albedo, Normal, Roughness, Metallic +
Unity MetallicSmoothness) including a 2048x2048 splat-baked terrain texture, assembles
the complete playable world in Medieval_World_Showcase.blend with Golden Hour lighting,
and exports world_layout.json with Unity-converted transforms and monster clearing data.

Usage:
  blender --background --python generate_medieval_world.py
"""

import json
import math
import os
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Matrix, Euler


# ---------------------------------------------------------------------------
# PATHS & OUTPUT DIRECTORIES
# ---------------------------------------------------------------------------
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
ENV_EXPORT_DIR = os.path.join(SCRIPT_DIR, "Exports", "Environment")
TEX_DIR = os.path.join(ENV_EXPORT_DIR, "Textures")
RENDER_DIR = os.path.join(SCRIPT_DIR, "Renders")
BLEND_PATH = os.path.join(SCRIPT_DIR, "Medieval_World_Showcase.blend")
LAYOUT_JSON_PATH = os.path.join(ENV_EXPORT_DIR, "world_layout.json")

for _d in (SCRIPT_DIR, ENV_EXPORT_DIR, TEX_DIR, RENDER_DIR):
    os.makedirs(_d, exist_ok=True)


# ---------------------------------------------------------------------------
# WORLD TOPOLOGY CONSTANTS (160m x 160m PLAYABLE VALLEY)
# ---------------------------------------------------------------------------
TERRAIN_SIZE = 160.0
TERRAIN_HALF = 80.0
VILLAGE_RADIUS = 27.5

# Gate angles in Blender XY (0 rad = +X East, -pi/2 = -Y South)
GATE_ANGLES = [
    -math.pi * 0.5,           # South Main Gate: (0.0, -27.5)
    math.radians(24.0),       # East-Northeast Forest Gate: (25.12, 11.19)
]

# 3 Flat Monster Combat Clearings (~18m-19m flat diameter) nestled in surrounding forest hills
MONSTER_CLEARINGS = [
    {
        "id": "Clearing_01_Outskirts_Ruins",
        "rank_tier": "E-D Rank",
        "bx": -35.0,
        "by": -46.0,
        "radius": 9.2,
    },
    {
        "id": "Clearing_02_Ancient_Shrine",
        "rank_tier": "C-B Rank",
        "bx": 39.0,
        "by": -39.0,
        "radius": 9.5,
    },
    {
        "id": "Clearing_03_Monarch_Grove",
        "rank_tier": "A-S Rank",
        "bx": 42.0,
        "by": 41.0,
        "radius": 10.0,
    },
]

# Walkable Dirt Trail Polylines in Blender (x, y) coordinates
TRAIL_POLYLINES = [
    # South Gate avenue from central plaza -> South Gate -> fork
    [(0.0, -11.0), (0.0, -27.5), (0.0, -36.5)],
    # Fork West -> Clearing 1 (-35, -46)
    [(0.0, -36.5), (-12.5, -41.0), (-24.0, -44.5), (-35.0, -46.0)],
    # Fork East -> Clearing 2 (39, -39)
    [(0.0, -36.5), (13.0, -39.5), (26.5, -40.5), (39.0, -39.0)],
    # East Gate avenue from central plaza -> East Gate -> Clearing 3 (42, 41)
    [
        (10.0, 4.5),
        (25.12, 11.19),
        (33.5, 16.5),
        (39.0, 27.5),
        (42.0, 41.0),
    ],
    # Deep Forest Hunting Loop connecting Clearing 2 -> Clearing 3
    [(39.0, -39.0), (48.0, -19.0), (50.5, 3.0), (47.5, 22.5), (42.0, 41.0)],
]


# ---------------------------------------------------------------------------
# BLENDER 5.x SAFE HELPERS & GEOMETRY CORE
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for coll in (
        bpy.data.meshes,
        bpy.data.materials,
        bpy.data.images,
        bpy.data.lights,
        bpy.data.cameras,
        bpy.data.collections,
    ):
        for block in list(coll):
            if block.users == 0:
                coll.remove(block)


def get_material_node_tree(mat):
    nt = mat.node_tree
    if nt is None:
        mat.use_nodes = True
        nt = mat.node_tree
    return nt


def get_world_node_tree(world):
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
    activate_only(obj)
    bpy.ops.object.shade_smooth()


def new_mesh_object(name, bm, mat=None):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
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
    mirror_y=False,
    solidify=0.0,
    bevel_width=0.0,
    bevel_segs=2,
    subsurf=0,
    weighted_normal=False,
):
    if mirror_x or mirror_y:
        m = obj.modifiers.new("Mirror", "MIRROR")
        m.use_axis[0] = mirror_x
        m.use_axis[1] = mirror_y
        m.merge_threshold = 0.002

    if solidify != 0.0:
        s = obj.modifiers.new("Solidify", "SOLIDIFY")
        s.thickness = solidify
        s.offset = -1.0
        s.use_even_offset = False
        s.use_rim = True

    if bevel_width > 0.0:
        b = obj.modifiers.new("Bevel", "BEVEL")
        b.width = bevel_width
        b.segments = bevel_segs
        b.limit_method = "ANGLE"
        b.angle_limit = math.radians(34.0)
        b.use_clamp_overlap = True
        b.miter_outer = "MITER_SHARP"

    if subsurf > 0:
        sub = obj.modifiers.new("Subsurf", "SUBSURF")
        sub.levels = subsurf
        sub.render_levels = subsurf

    if weighted_normal:
        if bevel_width <= 0.0:
            b = obj.modifiers.new("BevelWN", "BEVEL")
            b.width = 0.008
            b.segments = 1
            b.limit_method = "ANGLE"
            b.angle_limit = math.radians(34.0)
            b.use_clamp_overlap = True
            b.miter_outer = "MITER_SHARP"
        wn = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        wn.keep_sharp = True


def uv_smart_project(obj, island_margin=0.012):
    activate_only(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=island_margin, correct_aspect=True)
    bpy.ops.object.mode_set(mode="OBJECT")


def apply_all_modifiers_and_transforms(obj):
    activate_only(obj)
    for mod in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def finalize_modular_asset(asset_name, parts, skip_uv_objs=None, ground_to_zero=False):
    """Apply modifiers, Smart UV unwrap parts, join into single modular prefab mesh, clean n-gons."""
    skip_set = set(skip_uv_objs or [])
    for p in parts:
        apply_all_modifiers_and_transforms(p)
        if p not in skip_set:
            uv_smart_project(p, island_margin=0.012)

    if len(parts) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for p in parts:
            p.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        joined = bpy.context.active_object
    else:
        joined = parts[0]
        activate_only(joined)
    joined.name = asset_name
    joined.data.name = f"{asset_name}_Mesh"

    if ground_to_zero:
        min_z = min(v.co.z for v in joined.data.vertices)
        if abs(min_z) > 1e-5:
            for v in joined.data.vertices:
                v.co.z -= min_z
            joined.data.update()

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
# GEOMETRIC BUILDING BLOCKS (BEVELED BEAMS, LOFTED TUBES, ORGANIC FOLIAGE)
# ---------------------------------------------------------------------------
def make_oriented_box(name, center, size, rot_deg=(0.0, 0.0, 0.0), taper_top=1.0, mat=None, bevel=0.015):
    """Create a beveled architectural block/beam/plank with optional top taper."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    for v in bm.verts:
        t = taper_top if v.co.z > 0 else 1.0
        v.co.x *= sx * t
        v.co.y *= sy * t
        v.co.z *= sz
    if any(abs(a) > 1e-4 for a in rot_deg):
        rot_m = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(bm, matrix=rot_m, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    obj = new_mesh_object(name, bm, mat=mat)
    if bevel > 0.0:
        add_modifiers(obj, bevel_width=bevel, bevel_segs=2, weighted_normal=True)
    return obj


def make_beam_between(name, p0, p1, width, depth, mat=None, bevel=0.012):
    """Create a structural timber beam spanning cleanly between two 3D points."""
    v0 = Vector(p0)
    v1 = Vector(p1)
    diff = v1 - v0
    length = diff.length
    mid = (v0 + v1) * 0.5
    z_dir = diff.normalized()
    ref = Vector((0.0, 1.0, 0.0)) if abs(z_dir.y) < 0.92 else Vector((1.0, 0.0, 0.0))
    x_dir = ref.cross(z_dir).normalized()
    y_dir = z_dir.cross(x_dir).normalized()

    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        local = x_dir * (v.co.x * width) + y_dir * (v.co.y * depth) + z_dir * (v.co.z * length)
        v.co = mid + local
    obj = new_mesh_object(name, bm, mat=mat)
    if bevel > 0.0:
        add_modifiers(obj, bevel_width=bevel, bevel_segs=1, weighted_normal=True)
    return obj


def loft_stations(name, stations, segs=16, cap_start=True, cap_end=True, mat=None, profile_fn=None):
    """Loft a smooth surface through 3D cross-section stations."""
    bm = bmesh.new()
    rings = []
    for s_idx, st in enumerate(stations):
        c = Vector(st["center"])
        ax_u = Vector(st.get("u_axis", (1.0, 0.0, 0.0))).normalized()
        ax_v = Vector(st.get("v_axis", (0.0, 1.0, 0.0))).normalized()
        ru = float(st["ru"])
        rv = float(st["rv"])
        extra = st.get("extra", {})

        ring = []
        for i in range(segs):
            theta = (2.0 * math.pi * i) / segs
            su, sv, du, dv = (1.0, 1.0, 0.0, 0.0)
            if profile_fn is not None:
                su, sv, du, dv = profile_fn(theta, s_idx, extra)
            lu = math.cos(theta) * ru * su + du
            lv = math.sin(theta) * rv * sv + dv
            ring.append(bm.verts.new(c + ax_u * lu + ax_v * lv))
        rings.append(ring)

    for r_idx in range(len(rings) - 1):
        r0, r1 = rings[r_idx], rings[r_idx + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))

    if cap_start and rings:
        c0 = bm.verts.new(sum((v.co for v in rings[0]), Vector()) / segs)
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((rings[0][ni], rings[0][i], c0))

    if cap_end and rings:
        c1 = bm.verts.new(sum((v.co for v in rings[-1]), Vector()) / segs)
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((rings[-1][i], rings[-1][ni], c1))

    return new_mesh_object(name, bm, mat=mat)


def loft_curve_tube(name, points, radii, segs=10, root_flare=0.0, root_lobes=5, twist=0.0, mat=None, cap_end=True):
    """Loft an organic tree trunk / branch / horn along a 3D point list with optional root flares."""
    pts = [Vector(p) for p in points]
    stations = []
    n = len(pts)
    for i, pt in enumerate(pts):
        t = i / max(n - 1, 1)
        if i == 0:
            tang = (pts[1] - pts[0]).normalized()
        elif i == n - 1:
            tang = (pts[-1] - pts[-2]).normalized()
        else:
            tang = (pts[i + 1] - pts[i - 1]).normalized()

        ref = Vector((0.0, 1.0, 0.0)) if abs(tang.y) < 0.92 else Vector((1.0, 0.0, 0.0))
        ax_u = ref.cross(tang).normalized()
        ax_v = tang.cross(ax_u).normalized()

        r = radii[i]
        stations.append({
            "center": pt,
            "u_axis": ax_u,
            "v_axis": ax_v,
            "ru": r,
            "rv": r,
            "extra": {"t": t, "flare": root_flare * max(0.0, 1.0 - t / 0.28) ** 1.8, "lobes": root_lobes, "twist": twist * t},
        })

    def trunk_profile(theta, _idx, extra):
        fl = extra["flare"]
        tw = extra["twist"]
        lobes = extra["lobes"]
        knot = 1.0 + 0.07 * math.sin(theta * 3.0 + tw * 2.5) + 0.04 * math.cos(theta * 5.0 - tw)
        flare_mul = 1.0 + fl * (0.55 + 0.45 * math.cos(theta * lobes + tw))
        s = knot * flare_mul
        return s, s, 0.0, 0.0

    return loft_stations(name, stations, segs=segs, cap_start=True, cap_end=cap_end, mat=mat, profile_fn=trunk_profile)


def build_pitched_layered_roof(name, width_x, length_y, eaves_z, ridge_z, overhang=0.42, courses=7, mat_shingle=None, mat_timber=None):
    """
    Build an overhanging medieval pitched gable roof with physical layered shingle step courses,
    gable fascia bargeboards, exposed purlin ends, and a dark-oak ridge beam!
    """
    parts = []
    half_w = width_x * 0.5 + overhang
    half_l = length_y * 0.5 + overhang
    rise = ridge_z - eaves_z

    # Solid sloped roof deck core underneath shingle courses
    bm_deck = bmesh.new()
    v_fl = bm_deck.verts.new((-half_w + 0.06, -half_l + 0.06, eaves_z - 0.06))
    v_fr = bm_deck.verts.new((half_w - 0.06, -half_l + 0.06, eaves_z - 0.06))
    v_br = bm_deck.verts.new((half_w - 0.06, half_l - 0.06, eaves_z - 0.06))
    v_bl = bm_deck.verts.new((-half_w + 0.06, half_l - 0.06, eaves_z - 0.06))
    v_rf = bm_deck.verts.new((0.0, -half_l + 0.06, ridge_z - 0.04))
    v_rb = bm_deck.verts.new((0.0, half_l - 0.06, ridge_z - 0.04))

    bm_deck.faces.new((v_fl, v_fr, v_br, v_bl))  # underside soffit
    bm_deck.faces.new((v_fl, v_bl, v_rb, v_rf))  # left slope
    bm_deck.faces.new((v_fr, v_rf, v_rb, v_br))  # right slope
    bm_deck.faces.new((v_fl, v_rf, v_fr))        # front gable triangle
    bm_deck.faces.new((v_br, v_rb, v_bl))        # back gable triangle
    deck = new_mesh_object(f"{name}_Deck", bm_deck, mat=mat_timber)
    add_modifiers(deck, bevel_width=0.015, weighted_normal=True)
    parts.append(deck)

    # Stepped overlapping layered shingle slabs on both left (-X) and right (+X) slopes
    slope_angle = math.atan2(rise, half_w)
    slope_len = math.hypot(half_w, rise)
    course_len = (slope_len / courses) * 1.14

    for side in (-1.0, 1.0):
        for c_i in range(courses):
            t0 = c_i / float(courses)
            t_mid = (c_i + 0.5) / float(courses)
            cx = side * half_w * (1.0 - t_mid)
            # Subtle medieval roof sag along Y and stepped overlap offset normal to roof
            cz = eaves_z + rise * t_mid + 0.038 + (c_i % 2) * 0.004
            rot_y = side * math.degrees(slope_angle)
            slab = make_oriented_box(
                f"{name}_Shingle_{int(side)}_{c_i}",
                center=(cx, 0.0, cz),
                size=(course_len, half_l * 2.0, 0.055),
                rot_deg=(0.0, rot_y, 0.0),
                mat=mat_shingle,
                bevel=0.012,
            )
            parts.append(slab)

    # Protruding dark-oak gable bargeboards (front & back) + central ridge beam
    parts.append(make_oriented_box(
        f"{name}_RidgeBeam", (0.0, 0.0, ridge_z + 0.05), (0.18, half_l * 2.0 + 0.16, 0.16), mat=mat_timber, bevel=0.018
    ))
    for gy in (-half_l + 0.04, half_l - 0.04):
        parts.append(make_beam_between(
            f"{name}_BargeL_{gy:.1f}", (-half_w - 0.04, gy, eaves_z - 0.04), (0.0, gy, ridge_z + 0.06), 0.14, 0.16, mat=mat_timber
        ))
        parts.append(make_beam_between(
            f"{name}_BargeR_{gy:.1f}", (half_w + 0.04, gy, eaves_z - 0.04), (0.0, gy, ridge_z + 0.06), 0.14, 0.16, mat=mat_timber
        ))

    return parts


def build_recessed_window(name, center, normal_axis, width, height, mat_timber, mat_glow, shuttered=False):
    """Build a recessed medieval window frame with sill, timber mullions, glowing amber glass & optional shutters."""
    parts = []
    cx, cy, cz = center
    # normal_axis in {'-Y', '+Y', '-X', '+X'}
    along_x = normal_axis in ("-Y", "+Y")
    sign = -1.0 if normal_axis in ("-Y", "-X") else 1.0

    def place_local(lx, ly_out, lz, sx, sy_depth, sz, mat, rot_z=0.0):
        if along_x:
            pos = (cx + lx, cy + sign * ly_out, cz + lz)
            dims = (sx, sy_depth, sz)
            rz = rot_z
        else:
            pos = (cx + sign * ly_out, cy + lx, cz + lz)
            dims = (sy_depth, sx, sz)
            rz = rot_z
        return make_oriented_box(f"{name}_P", pos, dims, rot_deg=(0.0, 0.0, rz), mat=mat, bevel=0.010)

    # Glowing warm-amber window pane slightly proud of wall surface
    parts.append(place_local(0.0, 0.025, 0.0, width * 0.86, 0.04, height * 0.86, mat_glow))

    # Protruding outer oak frame (top lintel, bottom protruding sill, left/right jambs)
    parts.append(place_local(0.0, 0.065, height * 0.5 + 0.04, width + 0.20, 0.14, 0.11, mat_timber))
    parts.append(place_local(0.0, 0.085, -height * 0.5 - 0.04, width + 0.26, 0.18, 0.10, mat_timber))
    parts.append(place_local(-width * 0.5 - 0.04, 0.06, 0.0, 0.10, 0.13, height, mat_timber))
    parts.append(place_local(width * 0.5 + 0.04, 0.06, 0.0, 0.10, 0.13, height, mat_timber))

    # Cross mullions
    parts.append(place_local(0.0, 0.055, 0.0, 0.05, 0.08, height * 0.88, mat_timber))
    parts.append(place_local(0.0, 0.055, 0.06, width * 0.88, 0.08, 0.05, mat_timber))

    if shuttered:
        sw = width * 0.46
        parts.append(place_local(-width * 0.5 - sw * 0.5 - 0.08, 0.075, 0.0, sw, 0.05, height * 0.94, mat_timber))
        parts.append(place_local(width * 0.5 + sw * 0.5 + 0.08, 0.075, 0.0, sw, 0.05, height * 0.94, mat_timber))

    return parts


def build_organic_foliage_clump(name, center, radius_xy, radius_z, seed, mat_foliage):
    """Create a richly sculpted multi-lobed broadleaf foliage cluster (matte painterly canopy bough)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    rng = np.random.default_rng(seed)
    p1, p2, p3 = rng.uniform(0.0, 6.28, size=3)

    for v in bm.verts:
        nx, ny, nz = v.co.x, v.co.y, v.co.z
        # Multi-frequency billowing leaf-tuft displacement so clumps look leafy, never like smooth pebbles
        macro_lobe = (
            1.0
            + 0.24 * math.sin(nx * 2.9 + p1) * math.cos(ny * 2.6 + p2)
            + 0.17 * math.cos(nz * 3.4 + p3)
        )
        leaf_tufts = 0.09 * math.sin(nx * 8.5 + ny * 7.2 + p2) * math.cos(nz * 8.0 - p1)
        disp = macro_lobe + leaf_tufts
        z_shape = radius_z * (0.64 if nz < 0.0 else 1.04)
        v.co = Vector(center) + Vector((nx * radius_xy * disp, ny * radius_xy * disp, nz * z_shape * disp))

    obj = new_mesh_object(name, bm, mat=mat_foliage)
    return obj


# ---------------------------------------------------------------------------
# PROGRAMMATIC NUMPY PBR ENVIRONMENT TEXTURE SYNTHESIS
# ---------------------------------------------------------------------------
def spectral_noise(res, fx_scale=1.0, fy_scale=1.0, power=1.65, min_freq=2.0, max_freq=220.0, seed=1):
    rng = np.random.default_rng(seed)
    fy = np.fft.fftfreq(res)[:, None] * res
    fx = np.fft.fftfreq(res)[None, :] * res
    freq = np.sqrt((fx / max(fx_scale, 1e-4)) ** 2 + (fy / max(fy_scale, 1e-4)) ** 2)
    mask = (freq >= min_freq) & (freq <= max_freq)
    amp = np.zeros_like(freq)
    amp[mask] = 1.0 / np.maximum(freq[mask], 1.0) ** power
    phase = rng.uniform(0.0, 2.0 * np.pi, size=(res, res))
    field = np.fft.ifft2(amp * (np.cos(phase) + 1j * np.sin(phase))).real
    lo, hi = float(field.min()), float(field.max())
    if hi - lo < 1e-8:
        return np.full((res, res), 0.5, dtype=np.float32)
    return ((field - lo) / (hi - lo)).astype(np.float32)


def srgb_to_linear(arr):
    c = np.clip(arr, 0.0, 1.0)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4).astype(np.float32)


def height_to_normal(height_map, strength=2.6):
    dx = (np.roll(height_map, -1, axis=1) - np.roll(height_map, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height_map, -1, axis=0) - np.roll(height_map, 1, axis=0)) * 0.5 * strength
    nx, ny = -dx, -dy
    nz = np.ones_like(height_map, dtype=np.float32)
    inv = 1.0 / np.maximum(np.sqrt(nx * nx + ny * ny + nz * nz), 1e-6)
    return np.clip(np.stack([nx * inv * 0.5 + 0.5, ny * inv * 0.5 + 0.5, nz * inv * 0.5 + 0.5], axis=-1), 0.0, 1.0).astype(np.float32)


def save_rgba_png(filepath, rgb_or_gray, alpha=None, is_data=False):
    rgb = np.repeat(rgb_or_gray[:, :, None], 3, axis=-1) if rgb_or_gray.ndim == 2 else rgb_or_gray
    h, w, _ = rgb.shape
    a = np.ones((h, w, 1), dtype=np.float32) if alpha is None else (alpha[:, :, None] if alpha.ndim == 2 else alpha)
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


def create_pbr_material(name, albedo_srgb, metallic_map, roughness_map, height_map, normal_strength=2.5, emission_strength=0.0):
    albedo_lin = srgb_to_linear(albedo_srgb)
    normal_rgb = height_to_normal(height_map, strength=normal_strength)
    smoothness = np.clip(1.0 - roughness_map, 0.02, 0.98)

    img_alb = save_rgba_png(os.path.join(TEX_DIR, f"{name}_Albedo.png"), albedo_lin, is_data=False)
    img_nrm = save_rgba_png(os.path.join(TEX_DIR, f"{name}_Normal.png"), normal_rgb, is_data=True)
    img_rgh = save_rgba_png(os.path.join(TEX_DIR, f"{name}_Roughness.png"), roughness_map, is_data=True)
    img_met = save_rgba_png(os.path.join(TEX_DIR, f"{name}_Metallic.png"), metallic_map, is_data=True)

    ao = np.clip(0.80 + 0.20 * height_map, 0.0, 1.0)
    save_rgba_png(
        os.path.join(TEX_DIR, f"{name}_UnityMetallicSmoothness.png"),
        np.stack([metallic_map, ao, height_map], axis=-1),
        alpha=smoothness,
        is_data=True,
    )

    mat = bpy.data.materials.new(name=name)
    nt = get_material_node_tree(mat)
    nodes, links = nt.nodes, nt.links
    nodes.clear()

    out_node = nodes.new("ShaderNodeOutputMaterial")
    out_node.location = (420, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

    tex_alb = nodes.new("ShaderNodeTexImage")
    tex_alb.image = img_alb
    tex_alb.location = (-360, 260)
    links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    if emission_strength > 0.0 and "Emission Color" in bsdf.inputs:
        links.new(tex_alb.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    tex_met = nodes.new("ShaderNodeTexImage")
    tex_met.image = img_met
    tex_met.location = (-360, 20)
    links.new(tex_met.outputs["Color"], bsdf.inputs["Metallic"])

    tex_rgh = nodes.new("ShaderNodeTexImage")
    tex_rgh.image = img_rgh
    tex_rgh.location = (-360, -220)
    links.new(tex_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    tex_nrm = nodes.new("ShaderNodeTexImage")
    tex_nrm.image = img_nrm
    tex_nrm.location = (-620, -480)
    nrm_node = nodes.new("ShaderNodeNormalMap")
    nrm_node.location = (-300, -480)
    links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
    links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


# ---------------------------------------------------------------------------
# TERRAIN HEIGHT & TRAIL/CLEARING DISTANCE FIELDS (VECTORIZED + SCALAR)
# ---------------------------------------------------------------------------
def eval_trail_distance_grid(xx, yy):
    """Compute minimum distance from 2D points (xx, yy) to all walkable dirt trail polylines."""
    min_d = np.full_like(xx, 999.0, dtype=np.float32)
    for poly in TRAIL_POLYLINES:
        for i in range(len(poly) - 1):
            ax, ay = poly[i]
            bx, by = poly[i + 1]
            vx, vy = bx - ax, by - ay
            seg_len2 = max(vx * vx + vy * vy, 1e-6)
            t = np.clip(((xx - ax) * vx + (yy - ay) * vy) / seg_len2, 0.0, 1.0)
            px = ax + t * vx
            py = ay + t * vy
            d = np.sqrt((xx - px) ** 2 + (yy - py) ** 2)
            min_d = np.minimum(min_d, d)
    return min_d


def eval_terrain_height_grid(xx, yy):
    """
    Analytic 160m x 160m valley terrain height field:
      - Dead-flat central village plateau (r <= 29.5m -> Z = 0.0m)
      - Smooth rolling forest hills + outer perimeter ridge
      - 3 flat ~18m-20m diameter monster combat clearings blended smoothly into hills
      - Gentle leveled trail beds along paths
    """
    r_center = np.sqrt(xx * xx + yy * yy)

    # Base rolling medieval forest hills
    hills = (
        1.55 * np.sin(xx * 0.055 + 0.4) * np.cos(yy * 0.052 - 0.3)
        + 0.95 * np.cos((xx * 0.038 - yy * 0.042) + 1.1)
        + 0.45 * np.sin(xx * 0.115) * np.sin(yy * 0.108)
        + 1.65
    )

    # Outer valley enclosure hills near edge of 160m x 160m map
    edge_dist = np.maximum(np.abs(xx), np.abs(yy))
    outer_rim = np.clip((edge_dist - 60.0) / 20.0, 0.0, 1.0) ** 1.75 * 5.8
    raw_h = np.maximum(hills, 0.15) + outer_rim

    # Flatten central village plateau (r <= 29.5m is strictly Z=0.0, smooth blend 29.5m..41m)
    village_blend = np.clip((r_center - 29.5) / 11.5, 0.0, 1.0)
    village_smooth = village_blend * village_blend * (3.0 - 2.0 * village_blend)
    h = raw_h * village_smooth

    # Flatten each of the 3 Monster Combat Clearings to its natural hill anchor elevation
    for cl in MONSTER_CLEARINGS:
        cx, cy, rad = cl["bx"], cl["by"], cl["radius"]
        # Anchor height at clearing center
        c_hills = (
            1.55 * math.sin(cx * 0.055 + 0.4) * math.cos(cy * 0.052 - 0.3)
            + 0.95 * math.cos((cx * 0.038 - cy * 0.042) + 1.1)
            + 0.45 * math.sin(cx * 0.115) * math.sin(cy * 0.108)
            + 1.65
        )
        cl_h = max(c_hills, 0.8)
        d_cl = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
        cl_blend = np.clip((d_cl - rad) / 6.5, 0.0, 1.0)
        cl_smooth = cl_blend * cl_blend * (3.0 - 2.0 * cl_blend)
        h = cl_h * (1.0 - cl_smooth) + h * cl_smooth

    # Smooth micro-bumps along trails so dirt roads feel worn & walkable
    d_trail = eval_trail_distance_grid(xx, yy)
    trail_w = 1.0 - np.clip((d_trail - 1.8) / 2.6, 0.0, 1.0)
    h = h - 0.10 * (trail_w * village_smooth)
    return h.astype(np.float32)


def sample_terrain_height(x, y):
    arr_x = np.array([[x]], dtype=np.float32)
    arr_y = np.array([[y]], dtype=np.float32)
    return float(eval_terrain_height_grid(arr_x, arr_y)[0, 0])


def sample_trail_distance(x, y):
    arr_x = np.array([[x]], dtype=np.float32)
    arr_y = np.array([[y]], dtype=np.float32)
    return float(eval_trail_distance_grid(arr_x, arr_y)[0, 0])


def build_environment_materials():
    """Synthesize all 11 Unity-ready PBR texture sets (including 2048x2048 splat-baked terrain)."""
    print("[1/5] Synthesizing Environment PBR Textures (1024x1024 + 2048x2048 Terrain Splat)...")
    mats = {}
    res = 1024
    v, u = np.mgrid[0:res, 0:res].astype(np.float32) / float(res)
    zero_met = np.zeros((res, res), dtype=np.float32)

    # 1. WeatheredPlaster (Warm medieval lime plaster walls)
    trowel = spectral_noise(res, 1.4, 1.0, 1.65, 4, 80, 101)
    stain = spectral_noise(res, 1.0, 1.0, 2.1, 2, 16, 102)
    p_val = 0.78 + 0.08 * (trowel - 0.5) - 0.13 * stain
    plaster_alb = np.stack([p_val * 1.03, p_val * 0.98, p_val * 0.88], axis=-1)
    plaster_rgh = np.clip(0.80 + 0.12 * stain - 0.05 * trowel, 0.65, 0.95)
    plaster_hgt = np.clip(0.52 + 0.28 * (trowel - 0.5) - 0.16 * stain, 0.0, 1.0)
    mats["WeatheredPlaster"] = create_pbr_material("WeatheredPlaster", plaster_alb, zero_met, plaster_rgh, plaster_hgt, 2.1)

    # 2. AgedDarkOak (Half-timber beams, doors, palisade logs, stalls, barrels)
    grain = spectral_noise(res, 1.2, 20.0, 1.45, 6, 240, 201)
    wobble = spectral_noise(res, 1.0, 3.0, 2.0, 2, 16, 202)
    rings = np.sin((u * 16.0 + wobble * 2.2) * 2.0 * np.pi) * 0.5 + 0.5
    oak_v = 0.25 + 0.09 * rings + 0.05 * (grain - 0.5)
    oak_alb = np.stack([oak_v * 1.28, oak_v * 0.88, oak_v * 0.58], axis=-1)
    oak_rgh = np.clip(0.58 + 0.15 * (1.0 - rings) + 0.06 * (1.0 - grain), 0.42, 0.82)
    oak_hgt = np.clip(0.50 + 0.28 * (grain - 0.5) + 0.20 * (rings - 0.5), 0.0, 1.0)
    mats["AgedDarkOak"] = create_pbr_material("AgedDarkOak", oak_alb, zero_met, oak_rgh, oak_hgt, 2.6)

    # 3. LayeredRoofShingles (Weathered charcoal-slate & cedar roof shingle courses with subtle moss)
    rows = 12.0
    row_id = np.floor(v * rows)
    row_v = (v * rows) % 1.0
    col_u = ((u + (row_id % 2.0) * 0.5 / 8.0) * 8.0) % 1.0
    gap_u = np.clip(np.minimum(col_u, 1.0 - col_u) * 28.0, 0.0, 1.0)
    step_v = np.clip(row_v * 8.0, 0.0, 1.0) * (0.72 + 0.28 * (1.0 - row_v))
    sh_noise = spectral_noise(res, 1.5, 4.0, 1.6, 5, 140, 301)
    moss_patch = np.clip(spectral_noise(res, 1.0, 1.0, 2.0, 3, 24, 302) - 0.64, 0.0, 1.0) * 2.4

    sh_base = (0.24 + 0.08 * (sh_noise - 0.5)) * (0.55 + 0.45 * gap_u * step_v)
    sh_alb = np.stack([
        sh_base * 0.96 * (1.0 - moss_patch) + 0.22 * moss_patch,
        sh_base * 0.98 * (1.0 - moss_patch) + 0.31 * moss_patch,
        sh_base * 1.05 * (1.0 - moss_patch) + 0.16 * moss_patch,
    ], axis=-1)
    sh_rgh = np.clip(0.66 + 0.18 * moss_patch + 0.10 * (1.0 - step_v), 0.48, 0.92)
    sh_hgt = np.clip(0.20 + 0.62 * gap_u * step_v + 0.15 * (sh_noise - 0.5), 0.0, 1.0)
    mats["LayeredRoofShingles"] = create_pbr_material("LayeredRoofShingles", sh_alb, zero_met, sh_rgh, sh_hgt, 3.2)

    # 4. MossyCobblestone (Foundations, chimneys, village well, gate piers)
    c_wobble = spectral_noise(res, 1.0, 1.0, 1.9, 3, 22, 401)
    cu = (u * 7.0 + (np.floor(v * 9.0) % 2.0) * 0.5 + 0.18 * (c_wobble - 0.5)) % 1.0
    cv = (v * 9.0 + 0.18 * (c_wobble - 0.5)) % 1.0
    stone_cell = np.clip(1.0 - ((cu - 0.5) ** 2 + (cv - 0.5) ** 2) * 3.1, 0.0, 1.0) ** 0.55
    rock_detail = spectral_noise(res, 1.0, 1.0, 1.55, 8, 180, 402)
    mortar_moss = np.clip((1.0 - stone_cell) * (0.4 + 0.9 * c_wobble) - 0.35, 0.0, 1.0)

    cb_v = 0.22 + 0.28 * stone_cell + 0.10 * (rock_detail - 0.5)
    cb_alb = np.stack([
        cb_v * 1.04 * (1.0 - mortar_moss) + 0.21 * mortar_moss,
        cb_v * 1.00 * (1.0 - mortar_moss) + 0.30 * mortar_moss,
        cb_v * 0.93 * (1.0 - mortar_moss) + 0.15 * mortar_moss,
    ], axis=-1)
    cb_rgh = np.clip(0.74 + 0.14 * (1.0 - stone_cell) + 0.08 * mortar_moss, 0.58, 0.94)
    cb_hgt = np.clip(0.18 + 0.65 * stone_cell + 0.16 * (rock_detail - 0.5), 0.0, 1.0)
    mats["MossyCobblestone"] = create_pbr_material("MossyCobblestone", cb_alb, zero_met, cb_rgh, cb_hgt, 3.4)

    # 5. RoughTreeBark (Fissured dark medieval oak & pine bark)
    fissure = spectral_noise(res, 1.0, 10.0, 1.55, 5, 160, 501)
    bark_macro = spectral_noise(res, 1.0, 3.0, 1.9, 2, 24, 502)
    ridges = np.abs(np.sin((u * 14.0 + bark_macro * 2.5) * np.pi)) ** 0.7
    b_moss = np.clip(bark_macro - 0.66, 0.0, 1.0) * 2.2
    bk_v = 0.17 + 0.11 * ridges + 0.06 * (fissure - 0.5)
    bk_alb = np.stack([
        bk_v * 1.18 * (1.0 - b_moss) + 0.18 * b_moss,
        bk_v * 0.96 * (1.0 - b_moss) + 0.27 * b_moss,
        bk_v * 0.78 * (1.0 - b_moss) + 0.14 * b_moss,
    ], axis=-1)
    bk_rgh = np.clip(0.84 - 0.08 * ridges + 0.08 * b_moss, 0.68, 0.96)
    bk_hgt = np.clip(0.22 + 0.55 * ridges + 0.22 * (fissure - 0.5), 0.0, 1.0)
    mats["RoughTreeBark"] = create_pbr_material("RoughTreeBark", bk_alb, zero_met, bk_rgh, bk_hgt, 3.4)

    # 6. ForestFoliage (Stylized matte multi-tone olive/forest-emerald leaf clusters — no plastic shine!)
    leaf_clump = spectral_noise(res, 1.0, 1.0, 1.5, 10, 180, 601)
    leaf_fine = spectral_noise(res, 1.0, 1.0, 1.3, 30, 320, 602)
    sun_tint = spectral_noise(res, 1.0, 1.0, 2.0, 2, 18, 603)
    fol_r = 0.14 + 0.12 * sun_tint + 0.07 * (leaf_clump - 0.5)
    fol_g = 0.29 + 0.15 * sun_tint + 0.10 * (leaf_clump - 0.5) + 0.05 * (leaf_fine - 0.5)
    fol_b = 0.12 + 0.04 * (1.0 - sun_tint) + 0.04 * (leaf_clump - 0.5)
    fol_alb = np.stack([fol_r, fol_g, fol_b], axis=-1)
    fol_rgh = np.clip(0.82 - 0.06 * leaf_clump + 0.08 * (1.0 - leaf_fine), 0.72, 0.94)
    fol_hgt = np.clip(0.30 + 0.46 * leaf_clump + 0.24 * leaf_fine, 0.0, 1.0)
    mats["ForestFoliage"] = create_pbr_material("ForestFoliage", fol_alb, zero_met, fol_rgh, fol_hgt, 3.2)

    # 7. PineNeedleFoliage (Deeper cool spruce/pine needle tone for contrast with oaks)
    pine_alb = np.stack([fol_r * 0.76, fol_g * 0.82, fol_b * 1.14], axis=-1)
    mats["PineNeedleFoliage"] = create_pbr_material("PineNeedleFoliage", pine_alb, zero_met, fol_rgh, fol_hgt, 3.4)

    # 8. MossyForestStone (Sculpted boulders & ancient forest ruins)
    crag = spectral_noise(res, 1.0, 1.0, 1.65, 5, 130, 801)
    strata = spectral_noise(res, 3.5, 1.0, 1.8, 3, 45, 802)
    rmoss = np.clip(spectral_noise(res, 1.0, 1.0, 1.95, 2, 20, 803) - 0.46, 0.0, 1.0) * 1.85
    rmoss = np.clip(rmoss, 0.0, 1.0)
    st_v = 0.42 + 0.14 * (crag - 0.5) + 0.08 * (strata - 0.5)
    st_alb = np.stack([
        st_v * 1.02 * (1.0 - rmoss) + 0.20 * rmoss,
        st_v * 1.00 * (1.0 - rmoss) + 0.31 * rmoss,
        st_v * 0.94 * (1.0 - rmoss) + 0.14 * rmoss,
    ], axis=-1)
    st_rgh = np.clip(0.76 + 0.12 * rmoss - 0.06 * crag, 0.58, 0.94)
    st_hgt = np.clip(0.50 + 0.32 * (crag - 0.5) + 0.18 * (strata - 0.5), 0.0, 1.0)
    mats["MossyForestStone"] = create_pbr_material("MossyForestStone", st_alb, zero_met, st_rgh, st_hgt, 3.0)

    # 9. ForgedDarkIron (Anvil, braziers, gate straps, lantern cages, weapon blades)
    peen = spectral_noise(res, 1.0, 1.0, 1.6, 8, 90, 901)
    wear = np.clip(spectral_noise(res, 6.0, 1.4, 1.5, 5, 120, 902) - 0.65, 0.0, 1.0) * 1.6
    ir_v = 0.24 + 0.06 * (peen - 0.5) + 0.32 * wear
    ir_alb = np.stack([ir_v, ir_v * 1.01, ir_v * 1.05], axis=-1)
    ir_met = np.clip(0.84 + 0.10 * wear, 0.72, 0.96)
    ir_rgh = np.clip(0.42 - 0.14 * wear + 0.08 * (1.0 - peen), 0.22, 0.62)
    ir_hgt = np.clip(0.50 + 0.26 * (peen - 0.5), 0.0, 1.0)
    mats["ForgedDarkIron"] = create_pbr_material("ForgedDarkIron", ir_alb, ir_met, ir_rgh, ir_hgt, 2.2)

    # 10. HeraldicStripedCloth (Woven medieval awning & crimson/gold/teal banner fabric)
    weave = 0.5 + 0.5 * np.sin((u * 240.0 + v * 240.0) * 2.0 * np.pi)
    stripe = np.sin(u * 6.0 * 2.0 * np.pi)
    is_stripe = np.clip(stripe * 8.0 + 0.5, 0.0, 1.0)
    # Upper half V>0.5: Emerald-Teal & Warm Cream awning; Lower half V<=0.5: Crimson & Gold heraldry
    top_half = (v >= 0.5).astype(np.float32)
    c_teal = np.stack([np.full_like(u, 0.08), np.full_like(u, 0.32), np.full_like(u, 0.31)], axis=-1)
    c_cream = np.stack([np.full_like(u, 0.82), np.full_like(u, 0.77), np.full_like(u, 0.64)], axis=-1)
    c_crim = np.stack([np.full_like(u, 0.46), np.full_like(u, 0.09), np.full_like(u, 0.10)], axis=-1)
    c_gold = np.stack([np.full_like(u, 0.84), np.full_like(u, 0.66), np.full_like(u, 0.26)], axis=-1)

    awn_rgb = c_teal * is_stripe[:, :, None] + c_cream * (1.0 - is_stripe[:, :, None])
    ban_rgb = c_crim * (1.0 - 0.25 * is_stripe[:, :, None]) + c_gold * (0.25 * is_stripe[:, :, None])
    cl_alb = (awn_rgb * top_half[:, :, None] + ban_rgb * (1.0 - top_half[:, :, None])) * (0.92 + 0.12 * weave[:, :, None])
    cl_rgh = np.full((res, res), 0.80, dtype=np.float32)
    cl_hgt = np.clip(0.40 + 0.28 * weave, 0.0, 1.0)
    mats["HeraldicStripedCloth"] = create_pbr_material("HeraldicStripedCloth", cl_alb, zero_met, cl_rgh, cl_hgt, 2.2)

    # 11. WarmAmberGlow (Cottage window panes, street lanterns, blacksmith embers, braziers, campfires)
    ember_n = spectral_noise(512, 1.0, 1.0, 1.7, 3, 45, 1101)
    em_alb = np.stack([
        0.96 - 0.10 * (1.0 - ember_n),
        0.58 + 0.24 * ember_n,
        0.16 + 0.14 * ember_n,
    ], axis=-1)
    em_rgh = np.full((512, 512), 0.28, dtype=np.float32)
    em_met = np.zeros((512, 512), dtype=np.float32)
    mats["WarmAmberGlow"] = create_pbr_material(
        "WarmAmberGlow", em_alb, em_met, em_rgh, ember_n, normal_strength=1.2, emission_strength=3.2
    )

    # 12. WorldTerrainSplat (2048x2048 High-Res Splat-Baked Terrain Albedo + Normal + Roughness!)
    tres = 2048
    tv, tu = np.mgrid[0:tres, 0:tres].astype(np.float32) / float(tres)
    wx = (tu - 0.5) * TERRAIN_SIZE
    wy = (tv - 0.5) * TERRAIN_SIZE
    r_cent = np.sqrt(wx * wx + wy * wy)
    d_tr = eval_trail_distance_grid(wx, wy)

    macro_n = spectral_noise(tres, 1.0, 1.0, 1.85, 3, 48, 1201)
    micro_n = spectral_noise(tres, 1.0, 1.0, 1.45, 16, 360, 1202)
    # High-frequency irregular flagstone & radial cobblestone masonry pattern (no large blurry polka dots!)
    stone_hi = spectral_noise(tres, 1.0, 1.0, 1.25, 90, 680, 1203)
    rad_rings = 0.5 + 0.5 * np.sin((r_cent * 18.0 + 1.8 * (macro_n - 0.5)) * 2.0 * np.pi)
    ang_grid = 0.5 + 0.5 * np.sin((np.arctan2(wy, wx) * np.maximum(r_cent, 1.0) * 16.0 + 2.2 * stone_hi) * 2.0 * np.pi)
    cobble_pat = np.clip(0.55 * stone_hi + 0.25 * rad_rings + 0.20 * ang_grid, 0.0, 1.0)

    # Layer colours (sRGB)
    grass_rgb = np.stack([
        0.17 + 0.08 * macro_n + 0.04 * (micro_n - 0.5),
        0.28 + 0.10 * macro_n + 0.05 * (micro_n - 0.5),
        0.13 + 0.04 * macro_n,
    ], axis=-1)
    village_turf_rgb = np.stack([
        0.31 + 0.07 * macro_n,
        0.33 + 0.07 * macro_n,
        0.20 + 0.04 * macro_n,
    ], axis=-1)
    dirt_rgb = np.stack([
        0.44 + 0.08 * (macro_n - 0.5) + 0.05 * (micro_n - 0.5),
        0.35 + 0.06 * (macro_n - 0.5) + 0.04 * (micro_n - 0.5),
        0.24 + 0.05 * (macro_n - 0.5),
    ], axis=-1)
    plaza_cobble_rgb = np.stack([
        0.48 + 0.12 * (cobble_pat - 0.5) + 0.06 * (micro_n - 0.5),
        0.45 + 0.11 * (cobble_pat - 0.5) + 0.06 * (micro_n - 0.5),
        0.40 + 0.10 * (cobble_pat - 0.5),
    ], axis=-1)

    # Blend weights
    w_village = 1.0 - np.clip((r_cent - 25.0) / 5.5, 0.0, 1.0)
    w_plaza = 1.0 - np.clip((r_cent - 12.5) / 3.0, 0.0, 1.0)
    # Subtle stone ring inlay at r=9.5m and r=13.2m matching gladiator compass aesthetic!
    ring_inlay = np.clip(1.0 - np.abs(r_cent - 9.5) / 0.55, 0.0, 1.0) + np.clip(1.0 - np.abs(r_cent - 13.2) / 0.55, 0.0, 1.0)
    w_plaza = np.clip(w_plaza + 0.6 * ring_inlay, 0.0, 1.0)

    w_trail = 1.0 - np.clip((d_tr - 1.85 + 0.45 * (macro_n - 0.5)) / 1.55, 0.0, 1.0)

    w_clearing = np.zeros_like(r_cent)
    for cl in MONSTER_CLEARINGS:
        dc = np.sqrt((wx - cl["bx"]) ** 2 + (wy - cl["by"]) ** 2)
        wc = 1.0 - np.clip((dc - (cl["radius"] - 1.2) + 0.8 * (macro_n - 0.5)) / 2.8, 0.0, 1.0)
        w_clearing = np.maximum(w_clearing, wc)

    terr_alb = grass_rgb * (1.0 - w_village[:, :, None]) + village_turf_rgb * w_village[:, :, None]
    combat_dirt = dirt_rgb * 0.88 + plaza_cobble_rgb * 0.12
    terr_alb = terr_alb * (1.0 - 0.78 * w_clearing[:, :, None]) + combat_dirt * (0.78 * w_clearing[:, :, None])
    terr_alb = terr_alb * (1.0 - w_trail[:, :, None]) + dirt_rgb * w_trail[:, :, None]
    terr_alb = terr_alb * (1.0 - w_plaza[:, :, None]) + plaza_cobble_rgb * w_plaza[:, :, None]

    terr_hgt = np.clip(0.45 + 0.25 * (micro_n - 0.5) + 0.22 * w_plaza * (cobble_pat - 0.5) - 0.10 * w_trail, 0.0, 1.0)
    terr_rgh = np.clip(0.88 - 0.12 * w_plaza - 0.05 * w_trail + 0.05 * (1.0 - micro_n), 0.68, 0.96)
    terr_met = np.zeros((tres, tres), dtype=np.float32)
    mats["WorldTerrainSplat"] = create_pbr_material("WorldTerrainSplat", terr_alb, terr_met, terr_rgh, terr_hgt, 2.8)

    return mats


# ---------------------------------------------------------------------------
# PART 1A — MODULAR VILLAGE ARCHITECTURE & PROPS (PROPERLY SCALED TO 1.85m KNIGHT)
# ---------------------------------------------------------------------------
def build_arched_door(prefix, center_y, z_base, width, height, mat_oak, mat_iron, mat_stone):
    """Build a ~2.3m tall medieval arched oak plank door with stone/timber surround & iron hinges."""
    parts = []
    # Stone/oak jamb surround
    parts.append(make_oriented_box(f"{prefix}_DoorL", (-width * 0.5 - 0.08, center_y, z_base + height * 0.5), (0.16, 0.22, height), mat=mat_stone, bevel=0.015))
    parts.append(make_oriented_box(f"{prefix}_DoorR", (width * 0.5 + 0.08, center_y, z_base + height * 0.5), (0.16, 0.22, height), mat=mat_stone, bevel=0.015))
    parts.append(make_oriented_box(f"{prefix}_DoorLintel", (0.0, center_y - 0.02, z_base + height + 0.09), (width + 0.36, 0.26, 0.18), mat=mat_oak, bevel=0.015))
    # Oak door leaf (slightly recessed)
    parts.append(make_oriented_box(f"{prefix}_DoorLeaf", (0.0, center_y + 0.03, z_base + height * 0.5), (width, 0.09, height), mat=mat_oak, bevel=0.010))
    # Forged iron strap hinges & ring handle
    for hz in (z_base + 0.48, z_base + height - 0.52):
        parts.append(make_oriented_box(f"{prefix}_Hinge_{hz:.1f}", (-width * 0.18, center_y - 0.02, hz), (width * 0.62, 0.03, 0.08), mat=mat_iron, bevel=0.005))
    parts.append(make_oriented_box(f"{prefix}_Handle", (width * 0.34, center_y - 0.03, z_base + 1.05), (0.09, 0.05, 0.14), mat=mat_iron, bevel=0.006))
    return parts


def build_house_small_cottage(mats):
    """1. House_Small_Cottage (~5.4m x 4.6m, stone base, half-timber plaster, 2.3m door, glowing windows, shingle roof)."""
    m_plaster = mats["WeatheredPlaster"]
    m_oak = mats["AgedDarkOak"]
    m_stone = mats["MossyCobblestone"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    wx, ly = 5.4, 4.6
    base_h = 0.62
    wall_h = 3.15
    eaves_z = base_h + wall_h

    # Stone foundation plinth + front stone doorstep
    parts.append(make_oriented_box("SC_StoneBase", (0.0, 0.0, base_h * 0.5), (wx + 0.24, ly + 0.24, base_h), mat=m_stone, bevel=0.025))
    parts.append(make_oriented_box("SC_DoorStep", (0.0, -ly * 0.5 - 0.26, 0.16), (1.65, 0.52, 0.32), mat=m_stone, bevel=0.02))

    # Main plaster wall core + gable triangle cores
    parts.append(make_oriented_box("SC_PlasterBody", (0.0, 0.0, base_h + wall_h * 0.5), (wx, ly, wall_h), mat=m_plaster, bevel=0.02))

    # Protruding dark-oak corner posts, sill/eaves wall-plates, intermediate studs & diagonal braces
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            parts.append(make_oriented_box(
                f"SC_CornerPost_{sx}_{sy}",
                (sx * wx * 0.5, sy * ly * 0.5, base_h + wall_h * 0.5),
                (0.22, 0.22, wall_h + 0.06),
                mat=m_oak,
            ))
    for hz in (base_h + 0.08, base_h + 1.45, eaves_z - 0.08):
        parts.append(make_oriented_box(f"SC_BeamF_{hz:.1f}", (0.0, -ly * 0.5, hz), (wx + 0.14, 0.16, 0.16), mat=m_oak))
        parts.append(make_oriented_box(f"SC_BeamB_{hz:.1f}", (0.0, ly * 0.5, hz), (wx + 0.14, 0.16, 0.16), mat=m_oak))
        parts.append(make_oriented_box(f"SC_BeamL_{hz:.1f}", (-wx * 0.5, 0.0, hz), (0.16, ly + 0.14, 0.16), mat=m_oak))
        parts.append(make_oriented_box(f"SC_BeamR_{hz:.1f}", (wx * 0.5, 0.0, hz), (0.16, ly + 0.14, 0.16), mat=m_oak))

    # Diagonal corner timber braces on front (-Y)
    parts.append(make_beam_between("SC_DiagFL", (-wx * 0.5, -ly * 0.5 - 0.01, base_h + 1.45), (-wx * 0.5 + 1.15, -ly * 0.5 - 0.01, eaves_z - 0.08), 0.13, 0.14, mat=m_oak))
    parts.append(make_beam_between("SC_DiagFR", (wx * 0.5, -ly * 0.5 - 0.01, base_h + 1.45), (wx * 0.5 - 1.15, -ly * 0.5 - 0.01, eaves_z - 0.08), 0.13, 0.14, mat=m_oak))

    # Front ~2.32m tall arched wooden door (-Y)
    parts.extend(build_arched_door("SC", -ly * 0.5, 0.30, 1.24, 2.32, m_oak, m_iron, m_stone))

    # Recessed warm-amber glowing windows (front, left, right, back)
    parts.extend(build_recessed_window("SC_WinF", (1.62, -ly * 0.5, base_h + 1.55), "-Y", 0.96, 1.12, m_oak, m_glow))
    parts.extend(build_recessed_window("SC_WinL", (-wx * 0.5, 0.0, base_h + 1.55), "-X", 1.10, 1.12, m_oak, m_glow))
    parts.extend(build_recessed_window("SC_WinR", (wx * 0.5, 0.0, base_h + 1.55), "+X", 1.10, 1.12, m_oak, m_glow))
    parts.extend(build_recessed_window("SC_WinB", (0.0, ly * 0.5, base_h + 1.55), "+Y", 1.20, 1.12, m_oak, m_glow))

    # Overhanging Pitched Layered-Shingle Roof + Stone Chimney Stack
    parts.extend(build_pitched_layered_roof("SC_Roof", wx, ly, eaves_z, eaves_z + 2.25, overhang=0.46, courses=7, mat_shingle=m_roof, mat_timber=m_oak))

    parts.append(make_oriented_box("SC_ChimneyShaft", (-wx * 0.34, 0.65, 3.25), (0.82, 0.82, 6.50), mat=m_stone, bevel=0.025))
    parts.append(make_oriented_box("SC_ChimneyCap", (-wx * 0.34, 0.65, 6.56), (0.98, 0.98, 0.22), mat=m_stone, bevel=0.02))

    return finalize_modular_asset("House_Small_Cottage", parts, ground_to_zero=True)


def build_house_twostory_timber(mats):
    """2. House_TwoStory_Timber (Jettying overhanging 2nd floor, angled X-braces, shuttered windows, chimney)."""
    m_plaster = mats["WeatheredPlaster"]
    m_oak = mats["AgedDarkOak"]
    m_stone = mats["MossyCobblestone"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    w1, l1 = 6.2, 5.0
    base_h = 0.68
    f1_h = 3.15
    z_jetty = base_h + f1_h  # 3.83m
    jetty = 0.42
    w2, l2 = w1 + jetty * 2.0, l1 + jetty * 2.0
    f2_h = 3.20
    eaves_z = z_jetty + f2_h  # 7.03m

    # Ground Floor Stone Base + Plaster Core + Doorway
    parts.append(make_oriented_box("TS_StoneBase", (0.0, 0.0, base_h * 0.5), (w1 + 0.26, l1 + 0.26, base_h), mat=m_stone, bevel=0.025))
    parts.append(make_oriented_box("TS_Step", (0.0, -l1 * 0.5 - 0.28, 0.17), (1.85, 0.56, 0.34), mat=m_stone, bevel=0.02))
    parts.append(make_oriented_box("TS_Floor1", (0.0, 0.0, base_h + f1_h * 0.5), (w1, l1, f1_h), mat=m_plaster, bevel=0.02))
    parts.extend(build_arched_door("TS", -l1 * 0.5, 0.32, 1.38, 2.38, m_oak, m_iron, m_stone))

    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            parts.append(make_oriented_box(f"TS_P1_{sx}_{sy}", (sx * w1 * 0.5, sy * l1 * 0.5, base_h + f1_h * 0.5), (0.24, 0.24, f1_h), mat=m_oak))

    # Sculpted Dark-Oak Jetty Corbel Brackets supporting overhanging 2nd story
    for bx in (-2.4, -1.2, 0.0, 1.2, 2.4):
        for sy in (-1.0, 1.0):
            parts.append(make_beam_between(
                f"TS_Corbel_{bx}_{sy}",
                (bx, sy * (l1 * 0.5 - 0.04), z_jetty - 0.72),
                (bx, sy * (l2 * 0.5 - 0.06), z_jetty + 0.04),
                0.15, 0.16, mat=m_oak,
            ))

    # Overhanging 2nd Floor (Jettying) + Rich Half-Timber Framing & Angled Cross-Braces
    parts.append(make_oriented_box("TS_JettyPlate", (0.0, 0.0, z_jetty + 0.08), (w2 + 0.16, l2 + 0.16, 0.22), mat=m_oak, bevel=0.02))
    parts.append(make_oriented_box("TS_Floor2", (0.0, 0.0, z_jetty + f2_h * 0.5), (w2, l2, f2_h), mat=m_plaster, bevel=0.02))

    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            parts.append(make_oriented_box(f"TS_P2_{sx}_{sy}", (sx * w2 * 0.5, sy * l2 * 0.5, z_jetty + f2_h * 0.5), (0.24, 0.24, f2_h), mat=m_oak))

    for hz in (z_jetty + 1.15, eaves_z - 0.08):
        parts.append(make_oriented_box(f"TS_F2BeamF_{hz:.1f}", (0.0, -l2 * 0.5, hz), (w2 + 0.14, 0.16, 0.16), mat=m_oak))
        parts.append(make_oriented_box(f"TS_F2BeamB_{hz:.1f}", (0.0, l2 * 0.5, hz), (w2 + 0.14, 0.16, 0.16), mat=m_oak))
        parts.append(make_oriented_box(f"TS_F2BeamL_{hz:.1f}", (-w2 * 0.5, 0.0, hz), (0.16, l2 + 0.14, 0.16), mat=m_oak))
        parts.append(make_oriented_box(f"TS_F2BeamR_{hz:.1f}", (w2 * 0.5, 0.0, hz), (0.16, l2 + 0.14, 0.16), mat=m_oak))

    # Signature Medieval Angled X-Cross Timber Braces on 2nd Story Facade
    for cx_b in (-2.45, 2.45):
        parts.append(make_beam_between(f"TS_XA_{cx_b}", (cx_b - 0.65, -l2 * 0.5 - 0.02, z_jetty + 0.15), (cx_b + 0.65, -l2 * 0.5 - 0.02, z_jetty + 1.12), 0.11, 0.12, mat=m_oak))
        parts.append(make_beam_between(f"TS_XB_{cx_b}", (cx_b + 0.65, -l2 * 0.5 - 0.02, z_jetty + 0.15), (cx_b - 0.65, -l2 * 0.5 - 0.02, z_jetty + 1.12), 0.11, 0.12, mat=m_oak))

    # Shuttered Glowing Windows (Ground + Upper Floors)
    parts.extend(build_recessed_window("TS_W1L", (-1.95, -l1 * 0.5, base_h + 1.58), "-Y", 0.95, 1.15, m_oak, m_glow, shuttered=True))
    parts.extend(build_recessed_window("TS_W1R", (1.95, -l1 * 0.5, base_h + 1.58), "-Y", 0.95, 1.15, m_oak, m_glow, shuttered=True))
    parts.extend(build_recessed_window("TS_W2C", (0.0, -l2 * 0.5, z_jetty + 1.95), "-Y", 1.35, 1.25, m_oak, m_glow, shuttered=True))
    parts.extend(build_recessed_window("TS_W2SideL", (-w2 * 0.5, 0.0, z_jetty + 1.95), "-X", 1.25, 1.22, m_oak, m_glow, shuttered=True))
    parts.extend(build_recessed_window("TS_W2SideR", (w2 * 0.5, 0.0, z_jetty + 1.95), "+X", 1.25, 1.22, m_oak, m_glow, shuttered=True))

    # Steep Overhanging Layered-Shingle Roof + Tall Stone Chimney
    parts.extend(build_pitched_layered_roof("TS_Roof", w2, l2, eaves_z, eaves_z + 2.75, overhang=0.48, courses=8, mat_shingle=m_roof, mat_timber=m_oak))
    parts.append(make_oriented_box("TS_Chimney", (w1 * 0.36, 0.85, 5.15), (0.94, 0.94, 10.30), mat=m_stone, bevel=0.025))
    parts.append(make_oriented_box("TS_ChimneyCap", (w1 * 0.36, 0.85, 10.38), (1.12, 1.12, 0.24), mat=m_stone, bevel=0.02))

    return finalize_modular_asset("House_TwoStory_Timber", parts, ground_to_zero=True)


def build_blacksmith_forge(mats):
    """3. Building_Blacksmith_Forge (Open-fronted smithy, glowing stone hearth, anvil on stump, trough, weapon rack)."""
    m_stone = mats["MossyCobblestone"]
    m_oak = mats["AgedDarkOak"]
    m_plaster = mats["WeatheredPlaster"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    # Stone paved smithy floor deck (7.4m x 5.4m)
    parts.append(make_oriented_box("BF_Floor", (0.0, 0.0, 0.16), (7.4, 5.4, 0.32), mat=m_stone, bevel=0.03))

    # Rear enclosed workshop half (X in [0.4..3.5])
    parts.append(make_oriented_box("BF_ShopStone", (1.95, 0.15, 0.65), (3.1, 4.7, 0.70), mat=m_stone, bevel=0.025))
    parts.append(make_oriented_box("BF_ShopWall", (1.95, 0.15, 2.35), (3.0, 4.6, 2.80), mat=m_plaster, bevel=0.02))
    parts.extend(build_arched_door("BF", -2.15 + 0.0, 0.32, 1.18, 2.25, m_oak, m_iron, m_stone))
    # Shift door parts over to shop side X=+1.95
    for p in parts[-6:]:
        p.location.x += 1.95
    parts.extend(build_recessed_window("BF_WinR", (3.46, 0.15, 2.20), "+X", 1.10, 1.05, m_oak, m_glow))
    parts.extend(build_pitched_layered_roof("BF_MainRoof", 3.2, 4.8, 3.72, 5.35, overhang=0.42, courses=6, mat_shingle=m_roof, mat_timber=m_oak))
    for p in parts[-(6 * 2 + 4):]:
        p.location.x += 1.95
        p.location.y += 0.15

    # Open-fronted Timber Smithy Porch (X in [-3.5..0.5]) with Slanted Lean-To Shingled Roof
    post_coords = [(-3.35, -2.25), (-0.45, -2.25), (-3.35, 2.25), (-0.45, 2.25)]
    for idx, (px, py) in enumerate(post_coords):
        h_post = 2.95 if py < 0 else 3.65
        parts.append(make_oriented_box(f"BF_PostPlinth_{idx}", (px, py, 0.44), (0.36, 0.36, 0.28), mat=m_stone))
        parts.append(make_oriented_box(f"BF_Post_{idx}", (px, py, 0.32 + h_post * 0.5), (0.24, 0.24, h_post), mat=m_oak))

    # Solid timber lean-to soffit deck + weather-tight overlapping shingle courses (+8.9 deg slope!)
    parts.append(make_oriented_box(
        "BF_LeanDeck", (-1.85, 0.02, 3.38), (3.82, 4.95, 0.08), rot_deg=(8.9, 0.0, 0.0), mat=m_oak, bevel=0.015
    ))
    for c_i in range(7):
        t = (c_i + 0.5) / 7.0
        cy = -2.42 + t * 4.92
        cz = 3.04 + t * 0.77 + 0.05
        parts.append(make_oriented_box(
            f"BF_LeanShingle_{c_i}", (-1.85, cy, cz), (3.92, 0.86, 0.06), rot_deg=(8.9, 0.0, 0.0), mat=m_roof, bevel=0.012
        ))
    parts.append(make_beam_between("BF_LeanBeamL", (-3.55, -2.45, 2.98), (-3.55, 2.50, 3.76), 0.18, 0.18, mat=m_oak))
    parts.append(make_beam_between("BF_LeanBeamR", (-0.15, -2.45, 2.98), (-0.15, 2.50, 3.76), 0.18, 0.18, mat=m_oak))

    # Massive Stone Forge Hearth / Furnace + Chimney Hood + Glowing Ember Bed!
    parts.append(make_oriented_box("BF_HearthBase", (-1.95, 1.55, 0.82), (1.95, 1.45, 1.02), mat=m_stone, bevel=0.03))
    parts.append(make_oriented_box("BF_HearthBack", (-1.95, 2.05, 2.15), (1.85, 0.55, 1.70), mat=m_stone, bevel=0.03))
    parts.append(make_oriented_box("BF_HearthHood", (-1.95, 1.62, 2.85), (1.75, 1.25, 0.85), taper_top=0.55, mat=m_stone, bevel=0.025))
    parts.append(make_oriented_box("BF_ForgeChimney", (-1.95, 1.85, 4.45), (0.95, 0.95, 2.65), mat=m_stone, bevel=0.025))
    parts.append(make_oriented_box("BF_GlowingEmbers", (-1.95, 1.45, 1.36), (1.25, 0.85, 0.14), mat=m_glow, bevel=0.02))

    # Forged-Iron Horn Anvil on Oak Tree Stump
    stump = loft_curve_tube(
        "BF_AnvilStump",
        [(-1.85, -0.35, 0.30), (-1.85, -0.35, 0.62), (-1.85, -0.35, 0.92)],
        [0.34, 0.30, 0.29],
        segs=12,
        root_flare=0.22,
        mat=m_oak,
    )
    parts.append(stump)
    parts.append(make_oriented_box("BF_AnvilBase", (-1.85, -0.35, 1.00), (0.48, 0.28, 0.16), taper_top=0.72, mat=m_iron, bevel=0.012))
    parts.append(make_oriented_box("BF_AnvilBody", (-1.85, -0.35, 1.18), (0.58, 0.24, 0.22), mat=m_iron, bevel=0.015))
    # Tapered Anvil Horn (+X)
    horn_st = [
        {"center": (-1.56, -0.35, 1.20), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.10, "rv": 0.09},
        {"center": (-1.24, -0.35, 1.22), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.02, "rv": 0.02},
    ]
    parts.append(loft_stations("BF_AnvilHorn", horn_st, segs=10, mat=m_iron))

    # Quenching Water Trough + Timber Weapon Rack with Forged Steel Blades
    parts.append(make_oriented_box("BF_Trough", (-3.05, 0.15, 0.56), (0.62, 1.35, 0.52), mat=m_oak, bevel=0.015))
    parts.append(make_oriented_box("BF_TroughWater", (-3.05, 0.15, 0.79), (0.46, 1.18, 0.08), mat=m_iron, bevel=0.005))

    parts.append(make_oriented_box("BF_RackL", (-0.65, -1.65, 0.85), (0.10, 0.45, 1.10), mat=m_oak))
    parts.append(make_oriented_box("BF_RackR", (0.25, -1.65, 0.85), (0.10, 0.45, 1.10), mat=m_oak))
    parts.append(make_oriented_box("BF_RackBar", (-0.20, -1.65, 1.22), (1.05, 0.08, 0.08), mat=m_oak))
    for bx in (-0.48, -0.20, 0.08):
        parts.append(make_oriented_box(f"BF_RackSword_{bx:.2f}", (bx, -1.62, 0.96), (0.07, 0.02, 1.15), rot_deg=(8.0, 0.0, 0.0), mat=m_iron, bevel=0.003))

    return finalize_modular_asset("Building_Blacksmith_Forge", parts, ground_to_zero=True)


def build_prop_village_well(mats):
    """4. Prop_Village_Well (Mossy cobblestone ring, wooden posts, miniature shingle roof, winch & hanging bucket)."""
    m_stone = mats["MossyCobblestone"]
    m_oak = mats["AgedDarkOak"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]

    parts = []
    # Stepped circular stone plinth + hollow masonry well wall (4 concentric coursed stone rings)
    base_st = [
        {"center": (0, 0, 0.00), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.38, "rv": 1.38},
        {"center": (0, 0, 0.18), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.32, "rv": 1.32},
    ]
    parts.append(loft_stations("VW_BaseStep", base_st, segs=16, mat=m_stone))

    bm_wall = bmesh.new()
    segs = 20
    r_out, r_in, h_wall = 0.98, 0.72, 0.96
    rings_o, rings_i = [], []
    for iz, zz in enumerate((0.16, 0.56, h_wall)):
        swell = 1.03 if iz == 1 else 1.0
        ro = [bm_wall.verts.new((math.cos(2 * math.pi * i / segs) * r_out * swell, math.sin(2 * math.pi * i / segs) * r_out * swell, zz)) for i in range(segs)]
        ri = [bm_wall.verts.new((math.cos(2 * math.pi * i / segs) * r_in, math.sin(2 * math.pi * i / segs) * r_in, zz)) for i in range(segs)]
        rings_o.append(ro)
        rings_i.append(ri)
    for k in range(2):
        for i in range(segs):
            ni = (i + 1) % segs
            bm_wall.faces.new((rings_o[k][i], rings_o[k][ni], rings_o[k + 1][ni], rings_o[k + 1][i]))
            bm_wall.faces.new((rings_i[k][ni], rings_i[k][i], rings_i[k + 1][i], rings_i[k + 1][ni]))
    for i in range(segs):
        ni = (i + 1) % segs
        bm_wall.faces.new((rings_o[2][i], rings_o[2][ni], rings_i[2][ni], rings_i[2][i]))
    well_wall = new_mesh_object("VW_StoneWall", bm_wall, mat=m_stone)
    add_modifiers(well_wall, bevel_width=0.02, subsurf=1)
    parts.append(well_wall)

    # Dark water plane deep inside well
    water_st = [
        {"center": (0, 0, 0.34), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.71, "rv": 0.71},
        {"center": (0, 0, 0.38), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.71, "rv": 0.71},
    ]
    parts.append(loft_stations("VW_Water", water_st, segs=16, mat=m_iron))

    # Support Posts, Winch Axle, Iron Crank, Rope & Hanging Iron-Banded Wooden Bucket
    for sx in (-1.0, 1.0):
        parts.append(make_oriented_box(f"VW_Post_{sx}", (sx * 0.85, 0.0, 1.72), (0.16, 0.16, 1.65), mat=m_oak))
        parts.append(make_beam_between(f"VW_Brace_{sx}", (sx * 0.85, 0.0, 2.05), (sx * 0.42, 0.0, 2.48), 0.11, 0.11, mat=m_oak))

    winch_st = [
        {"center": (-0.82, 0, 2.05), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.11, "rv": 0.11},
        {"center": (0.82, 0, 2.05), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.11, "rv": 0.11},
    ]
    parts.append(loft_stations("VW_WinchDrum", winch_st, segs=12, mat=m_oak))
    parts.append(make_oriented_box("VW_CrankArm", (0.98, 0.0, 1.92), (0.05, 0.05, 0.32), mat=m_iron, bevel=0.005))
    parts.append(make_oriented_box("VW_CrankGrip", (1.10, 0.0, 1.78), (0.24, 0.05, 0.05), mat=m_iron, bevel=0.005))

    # Rope + Hanging Bucket
    parts.append(make_beam_between("VW_Rope", (0.0, 0.0, 2.05), (0.0, 0.0, 1.28), 0.035, 0.035, mat=m_oak, bevel=0.0))
    bkt_st = [
        {"center": (0, 0, 0.96), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.15, "rv": 0.15},
        {"center": (0, 0, 1.28), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.19, "rv": 0.19},
    ]
    parts.append(loft_stations("VW_Bucket", bkt_st, segs=12, mat=m_oak))
    hoop_st = [
        {"center": (0, 0, 1.18), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.195, "rv": 0.195},
        {"center": (0, 0, 1.22), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.198, "rv": 0.198},
    ]
    parts.append(loft_stations("VW_BucketHoop", hoop_st, segs=12, mat=m_iron))

    # Miniature Pitched Shingle Canopy Roof
    parts.extend(build_pitched_layered_roof("VW_Roof", 1.75, 1.55, 2.48, 3.32, overhang=0.32, courses=4, mat_shingle=m_roof, mat_timber=m_oak))

    return finalize_modular_asset("Prop_Village_Well", parts, ground_to_zero=True)


def build_barrel(prefix, center, scale, mat_oak, mat_iron):
    """Build a bulging curved wooden stave barrel with forged iron hoops."""
    cx, cy, cz = center
    h = 0.86 * scale
    r0, r_mid = 0.25 * scale, 0.31 * scale
    st = [
        {"center": (cx, cy, cz), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r0, "rv": r0},
        {"center": (cx, cy, cz + h * 0.28), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_mid * 0.96, "rv": r_mid * 0.96},
        {"center": (cx, cy, cz + h * 0.50), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_mid, "rv": r_mid},
        {"center": (cx, cy, cz + h * 0.72), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_mid * 0.96, "rv": r_mid * 0.96},
        {"center": (cx, cy, cz + h), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r0, "rv": r0},
    ]
    parts = [loft_stations(f"{prefix}_Body", st, segs=14, mat=mat_oak)]
    for hz, hr in ((0.18, r0 * 1.07), (0.82, r0 * 1.07)):
        hst = [
            {"center": (cx, cy, cz + h * hz - 0.02), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": hr, "rv": hr},
            {"center": (cx, cy, cz + h * hz + 0.02), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": hr, "rv": hr},
        ]
        parts.append(loft_stations(f"{prefix}_Hoop_{hz:.2f}", hst, segs=14, mat=mat_iron))
    return parts


def build_prop_market_stall(mats):
    """5. Prop_Market_Stall (Timber frame, plank counter, sloped striped woven fabric awning, crates & barrels)."""
    m_oak = mats["AgedDarkOak"]
    m_cloth = mats["HeraldicStripedCloth"]
    m_iron = mats["ForgedDarkIron"]

    parts = []
    # Four corner timber posts (front taller or back taller -> sloped forward toward -Y street)
    for sx in (-1.55, 1.55):
        parts.append(make_oriented_box(f"MS_PostF_{sx}", (sx, -0.88, 1.18), (0.14, 0.14, 2.36), mat=m_oak))
        parts.append(make_oriented_box(f"MS_PostB_{sx}", (sx, 0.88, 1.38), (0.14, 0.14, 2.76), mat=m_oak))
        parts.append(make_beam_between(f"MS_Rafter_{sx}", (sx, -1.12, 2.28), (sx, 1.05, 2.76), 0.12, 0.12, mat=m_oak))

    # Front merchant counter table + lower shelf planks
    parts.append(make_oriented_box("MS_CounterTop", (0.0, -0.58, 0.94), (3.32, 0.82, 0.08), mat=m_oak))
    parts.append(make_oriented_box("MS_CounterFront", (0.0, -0.88, 0.48), (3.06, 0.06, 0.88), mat=m_oak))

    # Sloped Woven Striped Fabric Awning with Natural Cloth Sag & Scalloped Front Valance
    bm_awn = bmesh.new()
    uv_l = bm_awn.loops.layers.uv.new("UVMap")
    nu, nv = 18, 10
    grid = []
    for iv in range(nv + 1):
        v = iv / float(nv)
        yy = -1.18 + v * 2.28
        zz_base = 2.26 + v * 0.52
        row = []
        for iu in range(nu + 1):
            u = iu / float(nu)
            xx = (u - 0.5) * 3.48
            sag = -0.075 * math.sin(v * math.pi) * (0.4 + 0.6 * math.sin(u * math.pi))
            valance = -0.14 * (1.0 - v / 0.12) * (0.6 + 0.4 * abs(math.sin(u * 6.0 * math.pi))) if v < 0.12 else 0.0
            row.append(bm_awn.verts.new((xx, yy, zz_base + sag + valance)))
        grid.append(row)

    for iv in range(nv):
        for iu in range(nu):
            f = bm_awn.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))
            # Map into upper half (V in [0.55..0.98]) of HeraldicStripedCloth -> Emerald-Teal & Cream stripes!
            uvs = [
                (iu / nu, 0.55 + 0.42 * (iv / nv)),
                ((iu + 1) / nu, 0.55 + 0.42 * (iv / nv)),
                ((iu + 1) / nu, 0.55 + 0.42 * ((iv + 1) / nv)),
                (iu / nu, 0.55 + 0.42 * ((iv + 1) / nv)),
            ]
            for lp, uv in zip(f.loops, uvs):
                lp[uv_l].uv = uv

    awning = new_mesh_object("MS_StripedAwning", bm_awn, mat=m_cloth)
    add_modifiers(awning, solidify=0.018, subsurf=1)
    parts.append(awning)

    # Framed Wooden Crates & Iron-Hooped Barrels
    parts.append(make_oriented_box("MS_Crate1", (-0.95, 0.35, 0.34), (0.68, 0.68, 0.68), rot_deg=(0, 0, 12), mat=m_oak, bevel=0.018))
    parts.append(make_oriented_box("MS_Crate2", (-0.25, 0.42, 0.28), (0.56, 0.56, 0.56), rot_deg=(0, 0, -8), mat=m_oak, bevel=0.016))
    parts.append(make_oriented_box("MS_CounterBox", (-0.75, -0.56, 1.10), (0.52, 0.38, 0.24), rot_deg=(0, 0, 6), mat=m_oak, bevel=0.012))
    parts.extend(build_barrel("MS_Barrel1", (1.05, 0.38, 0.0), 1.0, m_oak, m_iron))
    parts.extend(build_barrel("MS_Barrel2", (1.88, -0.35, 0.0), 0.88, m_oak, m_iron))

    return finalize_modular_asset("Prop_Market_Stall", parts, skip_uv_objs=[awning], ground_to_zero=True)


def build_wall_palisade_segment(mats):
    """6. Wall_Palisade_Segment (4.0m wide sharpened timber log palisade with iron-bolted crossbeams)."""
    m_oak = mats["AgedDarkOak"]
    m_iron = mats["ForgedDarkIron"]

    parts = []
    # 11 logs across 4.0m width (-1.82m to +1.82m, log diameter ~0.38m -> slight tight overlap)
    rng = np.random.default_rng(606)
    n_logs = 11
    for i in range(n_logs):
        lx = -1.82 + (3.64 * i) / (n_logs - 1)
        h_body = float(rng.uniform(2.55, 2.88))
        h_tip = h_body + float(rng.uniform(0.36, 0.48))
        rad = float(rng.uniform(0.185, 0.205))
        tilt_x = float(rng.uniform(-0.025, 0.025))

        log_st = [
            {"center": (lx, 0.0, 0.0), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rad * 1.06, "rv": rad * 1.06},
            {"center": (lx + tilt_x * 0.5, 0.0, h_body * 0.55), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rad, "rv": rad},
            {"center": (lx + tilt_x, 0.0, h_body), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rad * 0.96, "rv": rad * 0.96},
            {"center": (lx + tilt_x, 0.0, h_tip), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.018, "rv": 0.018},
        ]
        log_obj = loft_stations(f"WP_Log_{i}", log_st, segs=9, mat=m_oak)
        add_modifiers(log_obj, bevel_width=0.012, weighted_normal=True)
        parts.append(log_obj)

        # Forged-iron square bolts on front (-Y) and back (+Y) crossbeams
        for bz in (0.95, 2.15):
            parts.append(make_oriented_box(f"WP_BoltF_{i}_{bz:.1f}", (lx, -0.25, bz), (0.06, 0.05, 0.06), mat=m_iron, bevel=0.005))

    # Horizontal Dark-Oak Crossbeams & Rear Angled Timber Buttresses (+Y inside village)
    for bz in (0.95, 2.15):
        parts.append(make_oriented_box(f"WP_CrossF_{bz:.1f}", (0.0, -0.19, bz), (4.04, 0.10, 0.22), mat=m_oak))
        parts.append(make_oriented_box(f"WP_CrossB_{bz:.1f}", (0.0, 0.19, bz), (4.04, 0.10, 0.22), mat=m_oak))

    for sx in (-1.35, 1.35):
        parts.append(make_beam_between(f"WP_Strut_{sx}", (sx, 0.18, 2.08), (sx, 0.98, 0.04), 0.16, 0.16, mat=m_oak))

    return finalize_modular_asset("Wall_Palisade_Segment", parts, ground_to_zero=True)


def build_gate_village_entrance(mats):
    """7. Gate_Village_Entrance (Stone-and-timber arched gate, open iron-banded doors, crimson/gold banners, braziers)."""
    m_stone = mats["MossyCobblestone"]
    m_oak = mats["AgedDarkOak"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_cloth = mats["HeraldicStripedCloth"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    skip_uv = []
    # Clear 3.4m wide central roadway (X in [-1.7..+1.7]), flanked by heavy stone & timber gate towers
    for sx in (-1.0, 1.0):
        px = sx * 2.55
        parts.append(make_oriented_box(f"GV_PierBase_{sx}", (px, 0.0, 0.55), (1.75, 1.95, 1.10), mat=m_stone, bevel=0.03))
        parts.append(make_oriented_box(f"GV_PierMid_{sx}", (px, 0.0, 2.55), (1.52, 1.68, 3.00), mat=m_stone, bevel=0.03))
        parts.append(make_oriented_box(f"GV_PierCap_{sx}", (px, 0.0, 4.18), (1.68, 1.84, 0.32), mat=m_stone, bevel=0.025))
        # Timber framing posts flanking the archway
        parts.append(make_oriented_box(f"GV_TimberIn_{sx}", (sx * 1.76, 0.0, 2.15), (0.26, 1.74, 4.30), mat=m_oak))
        parts.append(make_beam_between(f"GV_ArchKnee_{sx}", (sx * 1.76, 0.0, 3.15), (sx * 0.92, 0.0, 4.18), 0.24, 1.45, mat=m_oak))

        # Double Iron-Banded Wooden Doors swung open ~72 deg inward (+Y) into the village!
        door_hinge_x = sx * 1.68
        open_ang = sx * 72.0
        door_cx = door_hinge_x - sx * math.cos(math.radians(72.0)) * 0.82
        door_cy = 0.15 + math.sin(math.radians(72.0)) * 0.82
        parts.append(make_oriented_box(
            f"GV_OpenDoor_{sx}", (door_cx, door_cy, 1.82), (1.64, 0.14, 3.55), rot_deg=(0, 0, open_ang), mat=m_oak, bevel=0.015
        ))
        for hz in (0.65, 1.82, 2.98):
            parts.append(make_oriented_box(
                f"GV_DoorStrap_{sx}_{hz:.1f}", (door_cx, door_cy, hz), (1.58, 0.18, 0.11), rot_deg=(0, 0, open_ang), mat=m_iron, bevel=0.008
            ))

        # Hanging Medieval Crimson & Gold Heraldic Banner on front (-Y) pier face
        bm_ban = bmesh.new()
        uv_l = bm_ban.loops.layers.uv.new("UVMap")
        nu_b, nv_b = 10, 14
        bgrid = []
        for iv in range(nv_b + 1):
            v = iv / float(nv_b)
            row = []
            for iu in range(nu_b + 1):
                u = iu / float(nu_b)
                un = (u - 0.5) * 2.0
                bx = px + un * 0.44
                by = -0.92 - 0.03 * math.sin(v * math.pi) + 0.018 * math.sin(un * math.pi * 3.0) * v
                tail = -0.22 * (1.0 - abs(un)) if v > 0.85 else 0.0
                bz = 3.85 - v * 1.95 + tail
                row.append(bm_ban.verts.new((bx, by, bz)))
            bgrid.append(row)
        for iv in range(nv_b):
            for iu in range(nu_b):
                f = bm_ban.faces.new((bgrid[iv][iu], bgrid[iv][iu + 1], bgrid[iv + 1][iu + 1], bgrid[iv + 1][iu]))
                # Lower half V in [0.04..0.46] of HeraldicStripedCloth -> Crimson & Gold heraldry!
                uvs = [
                    (iu / nu_b, 0.04 + 0.42 * (1.0 - iv / nv_b)),
                    ((iu + 1) / nu_b, 0.04 + 0.42 * (1.0 - iv / nv_b)),
                    ((iu + 1) / nu_b, 0.04 + 0.42 * (1.0 - (iv + 1) / nv_b)),
                    (iu / nu_b, 0.04 + 0.42 * (1.0 - (iv + 1) / nv_b)),
                ]
                for lp, uv in zip(f.loops, uvs):
                    lp[uv_l].uv = uv
        banner = new_mesh_object(f"GV_Banner_{sx}", bm_ban, mat=m_cloth)
        add_modifiers(banner, solidify=0.014, subsurf=1)
        parts.append(banner)
        skip_uv.append(banner)
        parts.append(make_oriented_box(f"GV_BannerRod_{sx}", (px, -0.92, 3.88), (1.04, 0.06, 0.06), mat=m_iron, bevel=0.006))

        # Flanking Forged-Iron Fire Brazier on Stone Pedestal (-Y outer entrance)
        bx_br, by_br = sx * 2.55, -1.48
        parts.append(make_oriented_box(f"GV_BrazierPed_{sx}", (bx_br, by_br, 0.48), (0.62, 0.62, 0.96), taper_top=0.82, mat=m_stone, bevel=0.02))
        bowl_st = [
            {"center": (bx_br, by_br, 0.96), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.18, "rv": 0.18},
            {"center": (bx_br, by_br, 1.18), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.42, "rv": 0.42},
            {"center": (bx_br, by_br, 1.34), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.46, "rv": 0.46},
        ]
        parts.append(loft_stations(f"GV_BrazierBowl_{sx}", bowl_st, segs=12, mat=m_iron))
        ember_st = [
            {"center": (bx_br, by_br, 1.28), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.38, "rv": 0.38},
            {"center": (bx_br, by_br, 1.48), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.16, "rv": 0.16},
        ]
        parts.append(loft_stations(f"GV_BrazierFire_{sx}", ember_st, segs=10, mat=m_glow))

    # Overhead Timber Watch-Bridge Lintel & Pitched Shingled Gatehouse Roof
    parts.append(make_oriented_box("GV_ArchBeam", (0.0, 0.0, 4.35), (6.95, 1.72, 0.44), mat=m_oak, bevel=0.025))
    parts.extend(build_pitched_layered_roof("GV_GateRoof", 6.8, 1.9, 4.55, 5.75, overhang=0.45, courses=5, mat_shingle=m_roof, mat_timber=m_oak))

    return finalize_modular_asset("Gate_Village_Entrance", parts, skip_uv_objs=skip_uv, ground_to_zero=True)


def build_prop_training_dummy(mats):
    """8a. Prop_Training_Dummy (~1.88m wooden combat dummy with burlap/padded torso, practice shield & cross-base)."""
    m_oak = mats["AgedDarkOak"]
    m_plaster = mats["WeatheredPlaster"]
    m_iron = mats["ForgedDarkIron"]
    m_cloth = mats["HeraldicStripedCloth"]

    parts = []
    # Crossed timber ground base + angled braces + center post
    parts.append(make_oriented_box("TD_BaseX", (0.0, 0.0, 0.07), (1.18, 0.18, 0.14), mat=m_oak))
    parts.append(make_oriented_box("TD_BaseY", (0.0, 0.0, 0.07), (0.18, 1.18, 0.14), mat=m_oak))
    for sx in (-1.0, 1.0):
        parts.append(make_beam_between(f"TD_Brace_{sx}", (sx * 0.42, 0.0, 0.10), (sx * 0.06, 0.0, 0.52), 0.09, 0.09, mat=m_oak))
    parts.append(make_oriented_box("TD_Post", (0.0, 0.0, 0.94), (0.15, 0.15, 1.88), mat=m_oak))

    # Stuffed Burlap/Straw Torso & Head + Iron Shoulder Straps
    torso_st = [
        {"center": (0, 0, 0.82), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.19, "rv": 0.16},
        {"center": (0, 0, 1.05), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.23, "rv": 0.19},
        {"center": (0, 0, 1.32), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.25, "rv": 0.20},
        {"center": (0, 0, 1.48), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.16, "rv": 0.14},
    ]
    torso = loft_stations("TD_Torso", torso_st, segs=16, mat=m_plaster)
    add_modifiers(torso, subsurf=1)
    parts.append(torso)

    head_st = [
        {"center": (0, 0, 1.54), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.10, "rv": 0.10},
        {"center": (0, 0, 1.68), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.13, "rv": 0.13},
        {"center": (0, 0, 1.82), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.08, "rv": 0.08},
    ]
    head = loft_stations("TD_Head", head_st, segs=14, mat=m_plaster)
    add_modifiers(head, subsurf=1)
    parts.append(head)

    # Crossbar arms + Iron-rimmed wooden practice target shield on left arm
    parts.append(make_oriented_box("TD_Arms", (0.0, 0.0, 1.32), (1.28, 0.12, 0.12), mat=m_oak))
    sh_st = [
        {"center": (0.58, -0.10, 1.28), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.28, "rv": 0.28},
        {"center": (0.58, -0.15, 1.28), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.26, "rv": 0.26},
    ]
    parts.append(loft_stations("TD_Shield", sh_st, segs=16, mat=m_cloth))
    parts.append(make_oriented_box("TD_Belt", (0.0, 0.0, 1.02), (0.48, 0.40, 0.09), mat=m_iron, bevel=0.01))

    return finalize_modular_asset("Prop_Training_Dummy", parts, ground_to_zero=True)


def build_prop_street_lantern(mats):
    """8b. Prop_Street_Lantern (~3.45m medieval timber lamp post with wrought-iron bracket & glowing lantern)."""
    m_stone = mats["MossyCobblestone"]
    m_oak = mats["AgedDarkOak"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    parts.append(make_oriented_box("SL_StoneBase", (0.0, 0.0, 0.24), (0.52, 0.52, 0.48), taper_top=0.82, mat=m_stone, bevel=0.02))
    parts.append(make_oriented_box("SL_Post", (0.0, 0.0, 1.88), (0.20, 0.20, 3.05), taper_top=0.80, mat=m_oak, bevel=0.015))
    parts.append(make_oriented_box("SL_Arm", (0.0, -0.44, 3.22), (0.12, 0.96, 0.12), mat=m_oak))
    parts.append(make_beam_between("SL_Brace", (0.0, -0.06, 2.72), (0.0, -0.62, 3.18), 0.09, 0.09, mat=m_oak))
    parts.append(make_beam_between("SL_Chain", (0.0, -0.82, 3.18), (0.0, -0.82, 2.94), 0.04, 0.04, mat=m_iron, bevel=0.0))

    # Hexagonal Iron Lantern Cap, Base & Glowing Warm-Amber Glass Core
    cap_st = [
        {"center": (0, -0.82, 2.86), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.21, "rv": 0.21},
        {"center": (0, -0.82, 2.98), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.04, "rv": 0.04},
    ]
    parts.append(loft_stations("SL_LanternCap", cap_st, segs=6, mat=m_iron))
    glass_st = [
        {"center": (0, -0.82, 2.54), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.13, "rv": 0.13},
        {"center": (0, -0.82, 2.86), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.16, "rv": 0.16},
    ]
    parts.append(loft_stations("SL_LanternGlass", glass_st, segs=6, mat=m_glow))
    bot_st = [
        {"center": (0, -0.82, 2.46), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.05, "rv": 0.05},
        {"center": (0, -0.82, 2.54), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.16, "rv": 0.16},
    ]
    parts.append(loft_stations("SL_LanternBase", bot_st, segs=6, mat=m_iron))

    return finalize_modular_asset("Prop_Street_Lantern", parts, ground_to_zero=True)


# ---------------------------------------------------------------------------
# PART 1B — FOREST TREES, BOULDERS, ANCIENT RUINS & HUNTING PROPS
# ---------------------------------------------------------------------------
def build_oak_tree(asset_name, height, twist_amt, lean_xy, clump_specs, limb_specs, mats, seed_base):
    """Build a sculpted broadleaf oak tree with root flares, twisted trunk, forked branches & irregular foliage clumps."""
    m_bark = mats["RoughTreeBark"]
    m_leaf = mats["ForestFoliage"]

    parts = []
    trunk_h = height * 0.56
    lx, ly = lean_xy
    trunk_pts = [
        (0.0, 0.0, -0.15),
        (lx * 0.15, ly * 0.15, trunk_h * 0.22),
        (lx * 0.48, ly * 0.42, trunk_h * 0.52),
        (lx * 0.82, ly * 0.78, trunk_h * 0.80),
        (lx, ly, trunk_h),
    ]
    r_base = height * 0.048
    trunk_r = [r_base * 1.15, r_base * 0.86, r_base * 0.72, r_base * 0.58, r_base * 0.44]
    trunk = loft_curve_tube(
        f"{asset_name}_Trunk", trunk_pts, trunk_r, segs=11, root_flare=0.62, root_lobes=6, twist=twist_amt, mat=m_bark
    )
    add_modifiers(trunk, subsurf=1)
    parts.append(trunk)

    # Forked main branches & secondary boughs
    for b_idx, (start_t, end_xyz, r_mul) in enumerate(limb_specs):
        sx = lx * start_t
        sy = ly * start_t
        sz = trunk_h * start_t
        ex, ey, ez = end_xyz
        mx = (sx + ex) * 0.5 + 0.25 * math.sin(b_idx * 2.1)
        my = (sy + ey) * 0.5 + 0.25 * math.cos(b_idx * 1.7)
        mz = (sz + ez) * 0.5 + 0.35
        b_pts = [(sx, sy, sz), (mx, my, mz), (ex, ey, ez)]
        b_rad = [r_base * r_mul, r_base * r_mul * 0.62, r_base * r_mul * 0.22]
        limb = loft_curve_tube(f"{asset_name}_Limb_{b_idx}", b_pts, b_rad, segs=8, twist=0.8, mat=m_bark)
        parts.append(limb)

    # Layered irregular displaced organic foliage canopy clusters
    for c_idx, (cx, cy, cz, rxy, rz) in enumerate(clump_specs):
        parts.append(build_organic_foliage_clump(f"{asset_name}_Canopy_{c_idx}", (cx, cy, cz), rxy, rz, seed_base + c_idx * 13, m_leaf))

    return finalize_modular_asset(asset_name, parts, ground_to_zero=False)


def build_tree_oak_large(mats):
    """9a. Tree_Oak_Large (~11.8m tall majestic broadleaf oak with rich multi-layered bough crown)."""
    limbs = [
        (0.68, (-2.65, -1.75, 7.15), 0.45),
        (0.72, (2.75, -1.45, 7.45), 0.43),
        (0.78, (1.75, 2.55, 7.75), 0.41),
        (0.82, (-2.05, 2.25, 7.95), 0.39),
        (0.88, (0.15, -2.35, 8.25), 0.35),
        (0.96, (0.25, 0.15, 9.35), 0.36),
    ]
    clumps = [
        (-2.85, -1.85, 7.35, 2.15, 1.32),
        (-1.65, -2.55, 7.05, 1.65, 1.05),
        (2.85, -1.50, 7.65, 2.15, 1.32),
        (2.25, 0.65, 7.45, 1.75, 1.12),
        (1.80, 2.65, 7.95, 2.20, 1.35),
        (-0.35, 2.75, 7.65, 1.75, 1.12),
        (-2.15, 2.30, 8.10, 2.10, 1.30),
        (-2.75, 0.35, 7.55, 1.70, 1.10),
        (0.15, -2.45, 8.35, 1.95, 1.22),
        (-0.15, 0.15, 9.45, 2.65, 1.55),
        (1.35, 0.75, 9.05, 2.05, 1.28),
        (-1.35, -0.55, 8.95, 2.05, 1.28),
        (0.05, 0.10, 10.55, 1.95, 1.22),
    ]
    return build_oak_tree("Tree_Oak_Large", 11.8, 1.5, (0.28, -0.18), clumps, limbs, mats, seed_base=900)


def build_tree_oak_twisted(mats):
    """9b. Tree_Oak_Twisted (~9.0m gnarled dark-forest twisted oak)."""
    limbs = [
        (0.58, (-2.35, 0.95, 5.25), 0.47),
        (0.68, (2.25, -1.35, 5.75), 0.44),
        (0.80, (-0.85, -2.15, 6.15), 0.39),
        (0.94, (1.05, 1.65, 6.85), 0.36),
    ]
    clumps = [
        (-2.45, 1.00, 5.55, 1.95, 1.18),
        (-1.65, 2.15, 5.35, 1.45, 0.95),
        (2.35, -1.40, 5.95, 1.95, 1.20),
        (1.95, 0.45, 5.80, 1.50, 0.98),
        (-0.90, -2.20, 6.35, 1.85, 1.12),
        (1.10, 1.70, 7.10, 1.95, 1.18),
        (-0.25, 0.10, 7.60, 2.25, 1.35),
        (0.45, -0.20, 8.35, 1.65, 1.05),
    ]
    return build_oak_tree("Tree_Oak_Twisted", 9.0, 2.9, (-0.65, 0.42), clumps, limbs, mats, seed_base=950)


def build_tree_pine_tall(mats):
    """10. Tree_Pine_Tall (~12.8m lush dark-forest pine with 11 overlapping drooping bough tiers — NO solid cones!)."""
    m_bark = mats["RoughTreeBark"]
    m_pine = mats["PineNeedleFoliage"]

    parts = []
    trunk_pts = [
        (0.0, 0.0, -0.15),
        (0.08, -0.05, 2.8),
        (0.16, 0.04, 6.2),
        (0.10, 0.08, 9.6),
        (0.03, 0.02, 12.65),
    ]
    trunk_r = [0.46, 0.34, 0.24, 0.14, 0.03]
    trunk = loft_curve_tube("TP_Trunk", trunk_pts, trunk_r, segs=10, root_flare=0.55, root_lobes=5, twist=1.0, mat=m_bark)
    parts.append(trunk)

    rng = np.random.default_rng(1010)
    n_tiers = 11
    for tier in range(n_tiers):
        tf = tier / float(n_tiers - 1)
        tz = 2.15 + tf * 9.85
        # Lush broad lower boughs tapering organically toward pointed spruce crown
        bough_len = (3.25 * ((1.0 - tf * 0.82) ** 0.92)) * float(rng.uniform(0.92, 1.08))
        n_boughs = 7 if tier < 5 else (6 if tier < 9 else 5)
        ang_offset = tier * 0.74

        for bi in range(n_boughs):
            ang = ang_offset + (2.0 * math.pi * bi) / n_boughs + float(rng.uniform(-0.20, 0.20))
            dx, dy = math.cos(ang), math.sin(ang)
            len_i = bough_len * float(rng.uniform(0.84, 1.15))
            droop = (1.15 - tf * 0.65) * float(rng.uniform(0.88, 1.12))

            tx_c = 0.12 * math.sin(tf * math.pi)
            ty_c = 0.05 * math.sin(tf * math.pi)
            p0 = (tx_c, ty_c, tz + 0.15)
            p1 = (tx_c + dx * len_i * 0.48, ty_c + dy * len_i * 0.48, tz - droop * 0.36)
            p2 = (tx_c + dx * len_i * 0.84, ty_c + dy * len_i * 0.84, tz - droop * 0.82)
            p3 = (tx_c + dx * len_i * 1.05, ty_c + dy * len_i * 1.05, tz - droop * 1.05)

            # Thick sculpted drooping needle-bough cluster lofted from trunk outward to ragged bough tip!
            perp_u = (-dy, dx, 0.0)
            w_mid = len_i * 0.46
            h_mid = 0.42 * (1.0 - tf * 0.45)
            bough_st = [
                {"center": p0, "u_axis": perp_u, "v_axis": (0, 0, 1), "ru": w_mid * 0.38, "rv": h_mid * 0.75},
                {"center": p1, "u_axis": perp_u, "v_axis": (0, 0, 1), "ru": w_mid * 1.00, "rv": h_mid * 1.00},
                {"center": p2, "u_axis": perp_u, "v_axis": (0, 0, 1), "ru": w_mid * 0.76, "rv": h_mid * 0.68},
                {"center": p3, "u_axis": perp_u, "v_axis": (0, 0, 1), "ru": w_mid * 0.16, "rv": h_mid * 0.18},
            ]
            parts.append(loft_stations(f"TP_Bough_{tier}_{bi}", bough_st, segs=7, mat=m_pine))

    # Tapered pointed spruce leader tip (never a round ball!)
    tip_st = [
        {"center": (0.03, 0.02, 11.75), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.52, "rv": 0.52},
        {"center": (0.03, 0.02, 12.35), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.28, "rv": 0.28},
        {"center": (0.03, 0.02, 12.95), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.05, "rv": 0.05},
    ]
    parts.append(loft_stations("TP_PointedLeader", tip_st, segs=7, mat=m_pine))
    return finalize_modular_asset("Tree_Pine_Tall", parts, ground_to_zero=False)


def build_sculpted_boulder(asset_name, rx, ry, rz, seed, mats):
    """11. Sculpted angular displaced limestone/granite boulder with faceted cliff planes."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    rng = np.random.default_rng(seed)

    # Generate 7 random geological cleavage planes without slicing flat tops/bottoms
    planes = []
    for _ in range(7):
        n = Vector(rng.normal(0.0, 1.0, size=3)).normalized()
        if abs(n.z) > 0.72:
            n.z *= 0.45
            n.normalize()
        d = float(rng.uniform(0.72, 0.90))
        planes.append((n, d))

    for v in bm.verts:
        p = Vector(v.co)
        for n, d in planes:
            proj = p.dot(n)
            if proj > d:
                p -= n * ((proj - d) * 0.48)
        crag = 1.0 + 0.13 * math.sin(p.x * 4.2 + seed) * math.cos(p.y * 3.8) * math.cos(p.z * 2.4 - seed * 0.3)
        root_taper = 1.0 - 0.15 * max(0.0, -p.z)
        t_low = max(0.0, min(1.0, -p.z * 1.6))
        z_scale = rz * (1.0 - t_low) + (rz * 2.25) * t_low
        z_val = p.z * z_scale * crag
        v.co = Vector((p.x * rx * crag * root_taper, p.y * ry * crag * root_taper, z_val + rz * 0.16))

    rock = new_mesh_object(asset_name, bm, mat=mats["MossyForestStone"])
    add_modifiers(rock, bevel_width=0.03, bevel_segs=1, weighted_normal=True)
    return finalize_modular_asset(asset_name, [rock], ground_to_zero=False)


def build_ruins_stone_arch(mats):
    """12a. Ruins_Stone_Arch (~4.8m wide weathered ancient arena/shrine stone arch)."""
    m_stone = mats["MossyForestStone"]
    parts = []
    for sx in (-1.0, 1.0):
        px = sx * 1.68
        parts.append(make_oriented_box(f"RA_Plinth_{sx}", (px, 0.0, 0.28), (1.15, 1.15, 0.56), mat=m_stone, bevel=0.03))
        col_st = [
            {"center": (px, 0, 0.54), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.40, "rv": 0.40},
            {"center": (px, 0, 2.75), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.35, "rv": 0.35},
        ]
        col = loft_stations(f"RA_Col_{sx}", col_st, segs=10, mat=m_stone)
        add_modifiers(col, bevel_width=0.02, weighted_normal=True)
        parts.append(col)
        parts.append(make_oriented_box(f"RA_Cap_{sx}", (px, 0.0, 2.92), (0.98, 0.98, 0.34), mat=m_stone, bevel=0.025))

    # True trapezoidal wedge voussoir arch blocks spanning seamlessly across the arch (with prominent keystone!)
    n_voussoirs = 11
    r_in = 1.30
    r_out_base = 1.88
    arch_cz = 2.98
    span_step = math.pi / float(n_voussoirs)
    for i in range(n_voussoirs):
        a0 = math.pi - i * span_step - 0.008
        a1 = math.pi - (i + 1) * span_step + 0.008
        is_key = (i == n_voussoirs // 2)
        ro = r_out_base + (0.14 if is_key else 0.0)
        ri = r_in - (0.05 if is_key else 0.0)
        hy = 0.42 if is_key else 0.37

        bm_v = bmesh.new()
        p_in0 = (math.cos(a0) * ri, arch_cz + math.sin(a0) * ri)
        p_in1 = (math.cos(a1) * ri, arch_cz + math.sin(a1) * ri)
        p_out1 = (math.cos(a1) * ro, arch_cz + math.sin(a1) * ro)
        p_out0 = (math.cos(a0) * ro, arch_cz + math.sin(a0) * ro)
        quad2d = [p_in0, p_in1, p_out1, p_out0]

        vf = [bm_v.verts.new((px, -hy, pz)) for px, pz in quad2d]
        vb = [bm_v.verts.new((px, hy, pz)) for px, pz in quad2d]
        bm_v.faces.new(vf)
        bm_v.faces.new(list(reversed(vb)))
        for k in range(4):
            nk = (k + 1) % 4
            bm_v.faces.new((vf[k], vb[k], vb[nk], vf[nk]))
        v_obj = new_mesh_object(f"RA_Voussoir_{i}", bm_v, mat=m_stone)
        add_modifiers(v_obj, bevel_width=0.022, weighted_normal=True)
        parts.append(v_obj)

    return finalize_modular_asset("Ruins_Stone_Arch", parts, ground_to_zero=True)


def build_ruins_broken_pillar(mats):
    """12b. Ruins_Broken_Pillar (Fractured fluted column on stepped plinth + fallen broken drum)."""
    m_stone = mats["MossyForestStone"]
    parts = []
    parts.append(make_oriented_box("RP_Plinth1", (0.0, 0.0, 0.16), (1.28, 1.28, 0.32), mat=m_stone, bevel=0.025))
    parts.append(make_oriented_box("RP_Plinth2", (0.0, 0.0, 0.42), (1.02, 1.02, 0.24), mat=m_stone, bevel=0.02))

    bm_col = bmesh.new()
    segs = 12
    rings = []
    for iz, (zz, rad) in enumerate(((0.52, 0.40), (1.35, 0.38), (2.15, 0.36))):
        ring = []
        for i in range(segs):
            ang = 2.0 * math.pi * i / segs
            # Diagonal fracture cut across top ring
            z_adj = zz + (0.24 * math.cos(ang - 0.6) + 0.08 * math.sin(ang * 3.0) if iz == 2 else 0.0)
            ring.append(bm_col.verts.new((math.cos(ang) * rad, math.sin(ang) * rad, z_adj)))
        rings.append(ring)
    for k in range(2):
        for i in range(segs):
            ni = (i + 1) % segs
            bm_col.faces.new((rings[k][i], rings[k][ni], rings[k + 1][ni], rings[k + 1][i]))
    c_top = bm_col.verts.new((0.0, 0.0, 2.08))
    for i in range(segs):
        ni = (i + 1) % segs
        bm_col.faces.new((rings[2][i], rings[2][ni], c_top))
    col = new_mesh_object("RP_StandingShaft", bm_col, mat=m_stone)
    add_modifiers(col, bevel_width=0.018, weighted_normal=True)
    parts.append(col)

    # Toppled column drum lying partially buried beside the plinth
    drum_st = [
        {"center": (0.72, -0.35, 0.30), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.35, "rv": 0.35},
        {"center": (1.58, 0.12, 0.26), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.34, "rv": 0.34},
    ]
    drum = loft_stations("RP_FallenDrum", drum_st, segs=12, mat=m_stone)
    add_modifiers(drum, bevel_width=0.018, weighted_normal=True)
    parts.append(drum)

    return finalize_modular_asset("Ruins_Broken_Pillar", parts, ground_to_zero=False)


def build_prop_fallen_log(mats):
    """13a. Prop_Fallen_Log (~4.2m mossy fallen forest tree trunk with broken branch stubs)."""
    m_bark = mats["RoughTreeBark"]
    parts = []
    pts = [(-2.05, -0.12, 0.26), (-0.75, 0.08, 0.28), (0.85, 0.05, 0.24), (2.10, -0.10, 0.20)]
    rads = [0.36, 0.31, 0.27, 0.22]
    parts.append(loft_curve_tube("FL_MainTrunk", pts, rads, segs=11, root_flare=0.35, mat=m_bark))
    parts.append(loft_curve_tube("FL_Stub1", [(-0.45, 0.08, 0.32), (-0.15, 0.42, 0.78)], [0.14, 0.06], segs=7, mat=m_bark))
    parts.append(loft_curve_tube("FL_Stub2", [(0.95, 0.04, 0.26), (1.32, -0.36, 0.62)], [0.11, 0.05], segs=7, mat=m_bark))
    return finalize_modular_asset("Prop_Fallen_Log", parts, ground_to_zero=False)


def build_prop_wooden_signpost(mats):
    """13b. Prop_Wooden_Signpost (~2.25m trail signpost with stone base & two pointed direction planks)."""
    m_oak = mats["AgedDarkOak"]
    m_stone = mats["MossyCobblestone"]
    parts = [
        make_oriented_box("WS_Base", (0.0, 0.0, 0.14), (0.48, 0.48, 0.28), taper_top=0.75, mat=m_stone, bevel=0.02),
        make_oriented_box("WS_Post", (0.0, 0.0, 1.18), (0.16, 0.16, 2.15), taper_top=0.86, mat=m_oak, bevel=0.012),
    ]
    for idx, (sz, ang_z, dir_s) in enumerate(((1.92, -18.0, 1.0), (1.64, 34.0, -1.0))):
        bm_s = bmesh.new()
        w, h, t = 0.92, 0.22, 0.045
        pts_2d = [(-0.15 * dir_s, -h * 0.5), (w * 0.75 * dir_s, -h * 0.5), (w * dir_s, 0.0), (w * 0.75 * dir_s, h * 0.5), (-0.15 * dir_s, h * 0.5)]
        f_verts = [bm_s.verts.new((px, -t * 0.5, pz)) for px, pz in pts_2d]
        b_verts = [bm_s.verts.new((px, t * 0.5, pz)) for px, pz in pts_2d]
        if dir_s < 0:
            f_verts.reverse()
            b_verts.reverse()
        bm_s.faces.new(f_verts)
        bm_s.faces.new(list(reversed(b_verts)))
        for k in range(len(f_verts)):
            nk = (k + 1) % len(f_verts)
            bm_s.faces.new((f_verts[k], b_verts[k], b_verts[nk], f_verts[nk]))
        rot_m = Matrix.Rotation(math.radians(ang_z), 4, "Z")
        bmesh.ops.transform(bm_s, matrix=rot_m, verts=bm_s.verts)
        bmesh.ops.translate(bm_s, vec=Vector((0.0, -0.09, sz)), verts=bm_s.verts)
        board = new_mesh_object(f"WS_Board_{idx}", bm_s, mat=m_oak)
        add_modifiers(board, bevel_width=0.008, weighted_normal=True)
        parts.append(board)

    return finalize_modular_asset("Prop_Wooden_Signpost", parts, ground_to_zero=True)


def build_prop_monster_campfire(mats):
    """13c. Prop_Monster_Campfire (Ring of mossy stones, crossed firewood logs, glowing embers & iron tripod)."""
    m_stone = mats["MossyForestStone"]
    m_oak = mats["AgedDarkOak"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    # Stone fire ring (10 irregular boulders)
    rng = np.random.default_rng(1313)
    for i in range(10):
        ang = (2.0 * math.pi * i) / 10.0
        rad = float(rng.uniform(0.66, 0.74))
        sx = math.cos(ang) * rad
        sy = math.sin(ang) * rad
        parts.append(make_oriented_box(
            f"MC_RingStone_{i}", (sx, sy, 0.12), (0.34, 0.26, 0.24),
            rot_deg=(0.0, 0.0, math.degrees(ang) + 90.0), taper_top=0.76, mat=m_stone, bevel=0.025
        ))

    # Glowing ember mound + 5 crossed split logs
    ember_st = [
        {"center": (0, 0, 0.02), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.56, "rv": 0.56},
        {"center": (0, 0, 0.22), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.24, "rv": 0.24},
    ]
    parts.append(loft_stations("MC_EmberBed", ember_st, segs=12, mat=m_glow))

    for i in range(5):
        ang = (2.0 * math.pi * i) / 5.0 + 0.3
        p0 = (math.cos(ang) * 0.54, math.sin(ang) * 0.54, 0.08)
        p1 = (-math.cos(ang) * 0.18, -math.sin(ang) * 0.18, 0.42)
        parts.append(make_beam_between(f"MC_Log_{i}", p0, p1, 0.11, 0.11, mat=m_oak))

    # Forged-iron cooking tripod poles + hanging iron pot/hook over the fire
    apex = (0.0, 0.0, 1.52)
    for i in range(3):
        ang = (2.0 * math.pi * i) / 3.0 + 0.2
        base_pt = (math.cos(ang) * 0.86, math.sin(ang) * 0.86, 0.0)
        parts.append(make_beam_between(f"MC_Tripod_{i}", base_pt, apex, 0.045, 0.045, mat=m_iron, bevel=0.004))
    parts.append(make_beam_between("MC_Chain", apex, (0.0, 0.0, 0.82), 0.03, 0.03, mat=m_iron, bevel=0.0))
    pot_st = [
        {"center": (0, 0, 0.56), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.16, "rv": 0.16},
        {"center": (0, 0, 0.72), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.23, "rv": 0.23},
        {"center": (0, 0, 0.84), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.19, "rv": 0.19},
    ]
    parts.append(loft_stations("MC_Cauldron", pot_st, segs=12, mat=m_iron))

    return finalize_modular_asset("Prop_Monster_Campfire", parts, ground_to_zero=True)


# ---------------------------------------------------------------------------
# PART 1C — WORLD_TERRAIN_GROUND (160m x 160m SCULPTED PLAYABLE TERRAIN)
# ---------------------------------------------------------------------------
def build_world_terrain_ground(mats):
    """14. World_Terrain_Ground (160m x 160m sculpted undulating valley, flat village plateau, trails & 3 clearings)."""
    print("[3/5] Sculpting 160m x 160m World_Terrain_Ground...")
    grid_n = 160  # 1m quad resolution -> 25,600 smooth quads
    lin = np.linspace(-TERRAIN_HALF, TERRAIN_HALF, grid_n + 1, dtype=np.float32)
    xx, yy = np.meshgrid(lin, lin)
    zz = eval_terrain_height_grid(xx, yy)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    v_grid = []
    for iy in range(grid_n + 1):
        row = []
        for ix in range(grid_n + 1):
            row.append(bm.verts.new((float(xx[iy, ix]), float(yy[iy, ix]), float(zz[iy, ix]))))
        v_grid.append(row)

    for iy in range(grid_n):
        v0 = iy / float(grid_n)
        v1 = (iy + 1) / float(grid_n)
        for ix in range(grid_n):
            u0 = ix / float(grid_n)
            u1 = (ix + 1) / float(grid_n)
            f = bm.faces.new((v_grid[iy][ix], v_grid[iy][ix + 1], v_grid[iy + 1][ix + 1], v_grid[iy + 1][ix]))
            uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
            for lp, uv in zip(f.loops, uvs):
                lp[uv_layer].uv = uv

    terrain = new_mesh_object("World_Terrain_Ground", bm, mat=mats["WorldTerrainSplat"])
    activate_only(terrain)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return terrain


# ---------------------------------------------------------------------------
# FBX EXPORT & EXACT BLENDER -> UNITY TRANSFORM CONVERSION
# ---------------------------------------------------------------------------
def export_modular_fbx(obj):
    """Export a modular asset centered at (0,0,0) to Exports/Environment/<Name>.fbx."""
    filepath = os.path.join(ENV_EXPORT_DIR, f"{obj.name}.fbx")
    obj.location = (0.0, 0.0, 0.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)
    activate_only(obj)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        path_mode="COPY",
        embed_textures=True,
    )
    print(f"  -> Exported FBX: {obj.name}.fbx ({len(obj.data.polygons)} faces)")
    return filepath


# Improvised orthogonal basis change mapping Blender (X right, -Y forward, +Z up)
# exported with axis_forward='-Z', axis_up='Y' into Unity left-handed (X, Y up, +Z forward):
#   (x_u, y_u, z_u) = (-x_b, z_b, -y_b)
M_B2U = Matrix(((-1.0, 0.0, 0.0), (0.0, 0.0, 1.0), (0.0, -1.0, 0.0)))


def blender_to_unity_transform(loc_xyz, rot_euler_rad, scale_xyz):
    """Convert Blender world transform into exact Unity Transform position, quaternion, Euler degrees & scale."""
    bx, by, bz = loc_xyz
    unity_pos = [round(-bx, 4), round(bz, 4), round(-by, 4)]

    r_b = Euler(rot_euler_rad, "XYZ").to_matrix()
    r_u = M_B2U @ r_b @ M_B2U.transposed()
    q_u = r_u.to_quaternion()
    # Unity uses intrinsic ZXY Euler order; report both exact Quaternion and XYZ/YXZ Euler degrees
    e_u = r_u.to_euler("YXZ")
    unity_rot_euler = [round(math.degrees(e_u.x), 3), round(math.degrees(e_u.y), 3), round(math.degrees(e_u.z), 3)]
    unity_rot_quat = [round(q_u.x, 5), round(q_u.y, 5), round(q_u.z, 5), round(q_u.w, 5)]

    sx, sy, sz = scale_xyz
    unity_scale = [round(sx, 4), round(sz, 4), round(sy, 4)]
    return unity_pos, unity_rot_euler, unity_rot_quat, unity_scale


# ---------------------------------------------------------------------------
# PART 3 — PLAYABLE WORLD ASSEMBLY, GOLDEN HOUR LIGHTING & LAYOUT JSON
# ---------------------------------------------------------------------------
def assemble_playable_world(prefabs, terrain_obj):
    """Populate the medieval village, palisade, 2 guarded gates, 3 monster clearings, and 105+ forest trees."""
    print("[4/5] Assembling Complete Medieval Village & Dark Forest World...")
    scene = bpy.context.scene

    colls = {}
    for cname in (
        "01_Terrain",
        "02_Village_Architecture",
        "03_Palisade_And_Gates",
        "04_Village_Props",
        "05_Forest_Trees",
        "06_Rocks_Ruins_And_Camps",
        "07_GoldenHour_Lighting",
        "_Modular_Prefab_Templates",
    ):
        c = bpy.data.collections.new(cname)
        scene.collection.children.link(c)
        colls[cname] = c

    # Move terrain into 01_Terrain and hide raw prefab templates cleanly in _Modular_Prefab_Templates
    for c in list(terrain_obj.users_collection):
        c.objects.unlink(terrain_obj)
    colls["01_Terrain"].objects.link(terrain_obj)

    for pf in prefabs.values():
        for c in list(pf.users_collection):
            c.objects.unlink(pf)
        colls["_Modular_Prefab_Templates"].objects.link(pf)
    colls["_Modular_Prefab_Templates"].hide_viewport = True
    colls["_Modular_Prefab_Templates"].hide_render = True

    instances_log = []
    counter = {}

    def spawn(prefab_name, coll_key, loc, rot_rad=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.0)):
        idx = counter.get(prefab_name, 0) + 1
        counter[prefab_name] = idx
        src = prefabs[prefab_name]
        inst = bpy.data.objects.new(f"{prefab_name}_{idx:03d}", src.data)
        inst.location = loc
        inst.rotation_euler = rot_rad
        inst.scale = scale
        colls[coll_key].objects.link(inst)

        u_pos, u_eul, u_quat, u_scl = blender_to_unity_transform(loc, rot_rad, scale)
        instances_log.append({
            "instance_name": inst.name,
            "prefab": prefab_name,
            "unity_position": {"x": u_pos[0], "y": u_pos[1], "z": u_pos[2]},
            "unity_rotation_euler_deg": {"x": u_eul[0], "y": u_eul[1], "z": u_eul[2]},
            "unity_rotation_quaternion": {"x": u_quat[0], "y": u_quat[1], "z": u_quat[2], "w": u_quat[3]},
            "unity_scale": {"x": u_scl[0], "y": u_scl[1], "z": u_scl[2]},
            "blender_position": [round(loc[0], 4), round(loc[1], 4), round(loc[2], 4)],
            "blender_rotation_deg": [round(math.degrees(a), 3) for a in rot_rad],
        })
        return inst

    # Record Terrain itself in layout
    u_pos, u_eul, u_quat, u_scl = blender_to_unity_transform((0, 0, 0), (0, 0, 0), (1, 1, 1))
    instances_log.append({
        "instance_name": "World_Terrain_Ground",
        "prefab": "World_Terrain_Ground",
        "unity_position": {"x": u_pos[0], "y": u_pos[1], "z": u_pos[2]},
        "unity_rotation_euler_deg": {"x": u_eul[0], "y": u_eul[1], "z": u_eul[2]},
        "unity_rotation_quaternion": {"x": u_quat[0], "y": u_quat[1], "z": u_quat[2], "w": u_quat[3]},
        "unity_scale": {"x": u_scl[0], "y": u_scl[1], "z": u_scl[2]},
        "blender_position": [0.0, 0.0, 0.0],
        "blender_rotation_deg": [0.0, 0.0, 0.0],
    })

    def yaw_facing_point(px, py, tx, ty):
        """Local -Y is asset front; compute Blender Z rotation to face (tx, ty) from (px, py)."""
        dx, dy = tx - px, ty - py
        return math.atan2(dx, -dy)

    # 1. Central Village Plaza Well
    spawn("Prop_Village_Well", "04_Village_Props", (0.0, 0.0, 0.0), (0.0, 0.0, 0.25))

    # 2. Village Houses & Blacksmith Forge arranged organically around the plaza (clear of South & East gate avenues!)
    village_buildings = [
        ("Building_Blacksmith_Forge", 136.0, 17.6),
        ("House_TwoStory_Timber", 93.0, 19.0),
        ("House_Small_Cottage", 57.0, 18.2),
        ("House_TwoStory_Timber", -16.0, 18.8),
        ("House_Small_Cottage", -52.0, 18.0),
        ("House_TwoStory_Timber", -128.0, 18.8),
        ("House_Small_Cottage", -164.0, 18.0),
        ("House_Small_Cottage", 168.0, 18.2),
    ]
    for b_prefab, ang_deg, rad in village_buildings:
        ang = math.radians(ang_deg)
        bx = math.cos(ang) * rad
        by = math.sin(ang) * rad
        rz = yaw_facing_point(bx, by, 0.0, 0.0)
        spawn(b_prefab, "02_Village_Architecture", (bx, by, 0.0), (0.0, 0.0, rz))

    # 3. Market Stalls, Training Dummies & Street Lanterns in the Safe Hub
    for st_ang, st_r in ((112.0, 9.4), (-34.0, 9.4), (-146.0, 9.2)):
        a = math.radians(st_ang)
        sx, sy = math.cos(a) * st_r, math.sin(a) * st_r
        spawn("Prop_Market_Stall", "04_Village_Props", (sx, sy, 0.0), (0.0, 0.0, yaw_facing_point(sx, sy, 0.0, 0.0)))

    for dx, dy in ((-7.8, 7.6), (-9.6, 5.8), (-5.8, 9.2)):
        spawn("Prop_Training_Dummy", "04_Village_Props", (dx, dy, 0.0), (0.0, 0.0, yaw_facing_point(dx, dy, 0.0, 0.0)))

    lantern_spots = [
        (-4.8, -4.8, 0.0, 0.0),
        (4.8, -4.8, 0.0, 0.0),
        (-4.8, 4.8, 0.0, 0.0),
        (4.8, 4.8, 0.0, 0.0),
        (-3.2, -16.5, 0.0, -16.5),
        (3.2, -16.5, 0.0, -16.5),
        (14.5, 3.5, 16.0, 7.1),
        (12.2, 8.6, 16.0, 7.1),
    ]
    for lx, ly, tx, ty in lantern_spots:
        spawn("Prop_Street_Lantern", "04_Village_Props", (lx, ly, 0.0), (0.0, 0.0, yaw_facing_point(lx, ly, tx, ty)))

    # 4. Two Guarded Village Gates + Continuous Polygonal Palisade Wall Ring (r = 27.5m)
    for g_ang in GATE_ANGLES:
        gx = math.cos(g_ang) * VILLAGE_RADIUS
        gy = math.sin(g_ang) * VILLAGE_RADIUS
        # Gate local -Y faces outward away from (0,0)
        out_x, out_y = gx * 2.0, gy * 2.0
        spawn("Gate_Village_Entrance", "03_Palisade_And_Gates", (gx, gy, 0.0), (0.0, 0.0, yaw_facing_point(gx, gy, out_x, out_y)))

    n_wall_slots = 44
    gate_half_ang = 3.45 / VILLAGE_RADIUS  # Clear opening for 6.8m wide gatehouse
    for i in range(n_wall_slots):
        ang = -math.pi + (2.0 * math.pi * (i + 0.5)) / n_wall_slots
        near_gate = any(abs(((ang - ga + math.pi) % (2.0 * math.pi)) - math.pi) < gate_half_ang for ga in GATE_ANGLES)
        if near_gate:
            continue
        wx = math.cos(ang) * VILLAGE_RADIUS
        wy = math.sin(ang) * VILLAGE_RADIUS
        spawn("Wall_Palisade_Segment", "03_Palisade_And_Gates", (wx, wy, 0.0), (0.0, 0.0, yaw_facing_point(wx, wy, wx * 2.0, wy * 2.0)))

    # Trail Signposts outside both gates
    for sx, sy, tx, ty in ((3.2, -34.5, 0.0, -28.0), (30.5, 11.2, 25.0, 11.2)):
        sz = sample_terrain_height(sx, sy)
        spawn("Prop_Wooden_Signpost", "06_Rocks_Ruins_And_Camps", (sx, sy, sz), (0.0, 0.0, yaw_facing_point(sx, sy, tx, ty)))

    # 5. Decorate the 3 Forest Monster Combat Clearings (Ancient Ruins, Campfires, Boulders)
    clearings_json = []
    for c_idx, cl in enumerate(MONSTER_CLEARINGS):
        cx, cy, rad = cl["bx"], cl["by"], cl["radius"]
        cz = sample_terrain_height(cx, cy)

        # Direction outward from village center
        dir_ang = math.atan2(cy, cx)
        arch_x = cx + math.cos(dir_ang) * (rad - 1.2)
        arch_y = cy + math.sin(dir_ang) * (rad - 1.2)
        arch_z = sample_terrain_height(arch_x, arch_y)
        spawn("Ruins_Stone_Arch", "06_Rocks_Ruins_And_Camps", (arch_x, arch_y, arch_z), (0.0, 0.0, yaw_facing_point(arch_x, arch_y, cx, cy)))

        # Flanking broken pillars & monster campfire offset inside clearing so center stays open for combat
        for side_s in (-1.0, 1.0):
            p_ang = dir_ang + side_s * 0.85
            px = cx + math.cos(p_ang) * (rad - 1.4)
            py = cy + math.sin(p_ang) * (rad - 1.4)
            spawn("Ruins_Broken_Pillar", "06_Rocks_Ruins_And_Camps", (px, py, sample_terrain_height(px, py)), (0.0, 0.0, p_ang * 1.7))

        fire_ang = dir_ang + 0.45
        fx = cx + math.cos(fire_ang) * 3.4
        fy = cy + math.sin(fire_ang) * 3.4
        spawn("Prop_Monster_Campfire", "06_Rocks_Ruins_And_Camps", (fx, fy, sample_terrain_height(fx, fy)), (0.0, 0.0, c_idx * 1.1))

        u_cpos, _, _, _ = blender_to_unity_transform((cx, cy, cz), (0, 0, 0), (1, 1, 1))
        clearings_json.append({
            "id": cl["id"],
            "rank_tier": cl["rank_tier"],
            "radius": rad,
            "unity_center": {"x": u_cpos[0], "y": u_cpos[1], "z": u_cpos[2]},
            "blender_center": [round(cx, 3), round(cy, 3), round(cz, 3)],
        })

    # 6. Dense Surrounding Monster-Infested Forest (140 Trees + 28 Mossy Boulders + 16 Fallen Logs)
    rng = np.random.default_rng(2026)
    placed_trunks = []
    target_trees = 140
    attempts = 0

    while len(placed_trunks) < target_trees and attempts < 6000:
        attempts += 1
        tx = float(rng.uniform(-75.0, 75.0))
        ty = float(rng.uniform(-75.0, 75.0))
        r_v = math.hypot(tx, ty)

        # Keep clear of village walls, dirt trails, and monster combat clearings!
        if r_v < VILLAGE_RADIUS + 4.0:
            continue
        if sample_trail_distance(tx, ty) < 4.3:
            continue
        if any(math.hypot(tx - cl["bx"], ty - cl["by"]) < cl["radius"] + 2.0 for cl in MONSTER_CLEARINGS):
            continue
        if any((tx - ox) ** 2 + (ty - oy) ** 2 < 4.6 ** 2 for ox, oy in placed_trunks):
            continue

        placed_trunks.append((tx, ty))
        tz = sample_terrain_height(tx, ty) - 0.06
        # Mix oaks closer to trails/meadows and tall pines/twisted oaks deeper in the dark woods
        roll = float(rng.random()) + (r_v - 32.0) * 0.006
        if roll < 0.36:
            t_prefab = "Tree_Oak_Large"
        elif roll < 0.66:
            t_prefab = "Tree_Oak_Twisted"
        else:
            t_prefab = "Tree_Pine_Tall"

        sc = float(rng.uniform(0.84, 1.22))
        rz = float(rng.uniform(0.0, 2.0 * math.pi))
        rx = float(rng.uniform(-0.035, 0.035))
        ry = float(rng.uniform(-0.035, 0.035))
        spawn(t_prefab, "05_Forest_Trees", (tx, ty, tz), (rx, ry, rz), (sc, sc, sc * float(rng.uniform(0.94, 1.08))))

    # Scatter Mossy Boulders & Fallen Logs organically along trail edges, clearing rims & forest floor
    scatter_props = (
        [("Rock_Mossy_Boulder_A", 14), ("Rock_Mossy_Boulder_B", 14), ("Prop_Fallen_Log", 14)]
    )
    placed_props = list(placed_trunks)
    for p_name, p_count in scatter_props:
        made = 0
        tries = 0
        while made < p_count and tries < 1500:
            tries += 1
            px = float(rng.uniform(-70.0, 70.0))
            py = float(rng.uniform(-70.0, 70.0))
            rv = math.hypot(px, py)
            if rv < VILLAGE_RADIUS + 3.0:
                continue
            if sample_trail_distance(px, py) < 3.4:
                continue
            if any(math.hypot(px - cl["bx"], py - cl["by"]) < cl["radius"] - 0.5 for cl in MONSTER_CLEARINGS):
                continue
            if any((px - ox) ** 2 + (py - oy) ** 2 < 3.4 ** 2 for ox, oy in placed_props):
                continue
            placed_props.append((px, py))
            made += 1
            pz = sample_terrain_height(px, py) - 0.05
            sc = float(rng.uniform(0.82, 1.32))
            spawn(p_name, "06_Rocks_Ruins_And_Camps", (px, py, pz), (0.0, 0.0, float(rng.uniform(0.0, 6.28))), (sc, sc, sc))

    # 7. Warm Golden Hour Lighting & Verification Cameras
    if scene.world is None:
        scene.world = bpy.data.worlds.new("GoldenHourWorld")
    wnt = get_world_node_tree(scene.world)
    bg = wnt.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0.24, 0.21, 0.19, 1.0)  # Warm golden-sky hemisphere bounce
        bg.inputs[1].default_value = 0.95

    sun_data = bpy.data.lights.new("GoldenHour_Sun", type="SUN")
    sun_data.energy = 4.2
    sun_data.color = (1.00, 0.89, 0.70)  # #FFE3B3 Golden Hour sunlight
    sun_data.angle = math.radians(2.2)
    sun_obj = bpy.data.objects.new("GoldenHour_Sun", sun_data)
    colls["07_GoldenHour_Lighting"].objects.link(sun_obj)
    sun_obj.location = (-35.0, -40.0, 45.0)
    sun_obj.rotation_euler = tuple(math.radians(a) for a in (55.0, -14.0, -38.0))  # ~35 deg elevation pitch!

    sky_fill = bpy.data.lights.new("Hemisphere_SkyFill", type="SUN")
    sky_fill.energy = 0.85
    sky_fill.color = (0.76, 0.86, 1.00)
    if hasattr(sky_fill, "use_shadow"):
        sky_fill.use_shadow = False
    sky_obj = bpy.data.objects.new("Hemisphere_SkyFill", sky_fill)
    colls["07_GoldenHour_Lighting"].objects.link(sky_obj)
    sky_obj.location = (20.0, 25.0, 40.0)
    sky_obj.rotation_euler = tuple(math.radians(a) for a in (-35.0, 20.0, 140.0))

    def add_cam(name, loc, target, lens=35.0):
        cd = bpy.data.cameras.new(name)
        cd.lens = lens
        cd.clip_end = 500.0
        co = bpy.data.objects.new(name, cd)
        colls["07_GoldenHour_Lighting"].objects.link(co)
        co.location = Vector(loc)
        co.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        return co

    cam_village = add_cam("Camera_VillageSquare", (4.5, -21.5, 6.2), (-1.5, 3.5, 2.2), lens=30.0)
    cam_aerial = add_cam("Camera_WorldAerial", (-22.0, -98.0, 62.0), (4.0, -4.0, 0.0), lens=28.0)
    cl1 = MONSTER_CLEARINGS[0]
    c1z = sample_terrain_height(cl1["bx"], cl1["by"])
    cam_clearing = add_cam("Camera_ForestClearing", (cl1["bx"] + 11.5, cl1["by"] + 9.5, c1z + 5.2), (cl1["bx"] - 2.0, cl1["by"] - 2.0, c1z + 1.4), lens=30.0)
    scene.camera = cam_village

    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 960
    if hasattr(scene.view_settings, "view_transform"):
        for vt in ("AgX", "Filmic", "Standard"):
            try:
                scene.view_settings.view_transform = vt
                break
            except Exception:
                continue

    # 8. Export Exports/Environment/world_layout.json
    layout_payload = {
        "world_name": "SoloLeveling_Medieval_Village_And_Dark_Forest",
        "terrain_size_meters": [TERRAIN_SIZE, TERRAIN_SIZE],
        "coordinate_convention": "Unity Left-Handed (X Right, Y Up, Z Forward) matching FBX axis_forward=-Z, axis_up=Y",
        "village_hub": {
            "unity_center": {"x": 0.0, "y": 0.0, "z": 0.0},
            "palisade_radius": VILLAGE_RADIUS,
            "player_spawn_unity": {"x": 0.0, "y": 0.05, "z": 6.5},
        },
        "monster_clearings": clearings_json,
        "total_placed_instances": len(instances_log),
        "instances": instances_log,
    }
    with open(LAYOUT_JSON_PATH, "w", encoding="utf-8") as f:
        json.dump(layout_payload, f, indent=2)
    print(f"  -> Wrote world layout JSON: {LAYOUT_JSON_PATH} ({len(instances_log)} placed objects)")

    return cam_village, cam_aerial, cam_clearing


def render_world_previews(cam_village, cam_aerial, cam_clearing):
    scene = bpy.context.scene
    views = [
        (cam_village, os.path.join(RENDER_DIR, "World_VillageSquare.png")),
        (cam_aerial, os.path.join(RENDER_DIR, "World_AerialOverview.png")),
        (cam_clearing, os.path.join(RENDER_DIR, "World_ForestClearing.png")),
    ]
    try:
        for cam, path in views:
            scene.camera = cam
            scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            print(f"  -> Rendered preview: {path}")
    except Exception as exc:
        print(f"  [Info] EEVEE headless fallback to Cycles ({exc})")
        import addon_utils
        addon_utils.enable("cycles")
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 20
        for cam, path in views:
            scene.camera = cam
            scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
        scene.render.engine = "BLENDER_EEVEE"
    scene.camera = cam_village


# ---------------------------------------------------------------------------
# MAIN PIPELINE ENTRYPOINT
# ---------------------------------------------------------------------------
def main():
    print("=" * 76)
    print("STARTING MEDIEVAL VILLAGE & DARK MONSTER FOREST ENVIRONMENT PIPELINE")
    print("=" * 76)
    clear_scene()

    mats = build_environment_materials()

    print("[2/5] Sculpting & Exporting 19 Modular Village & Forest Prefabs at Origin (0,0,0)...")
    builders = [
        build_house_small_cottage,
        build_house_twostory_timber,
        build_blacksmith_forge,
        build_prop_village_well,
        build_prop_market_stall,
        build_wall_palisade_segment,
        build_gate_village_entrance,
        build_prop_training_dummy,
        build_prop_street_lantern,
        build_tree_oak_large,
        build_tree_oak_twisted,
        build_tree_pine_tall,
        lambda m: build_sculpted_boulder("Rock_Mossy_Boulder_A", 1.35, 1.15, 0.78, 1101, m),
        lambda m: build_sculpted_boulder("Rock_Mossy_Boulder_B", 0.95, 0.88, 1.25, 1102, m),
        build_ruins_stone_arch,
        build_ruins_broken_pillar,
        build_prop_fallen_log,
        build_prop_wooden_signpost,
        build_prop_monster_campfire,
    ]

    prefabs = {}
    for build_fn in builders:
        obj = build_fn(mats)
        export_modular_fbx(obj)
        obj.hide_viewport = True
        prefabs[obj.name] = obj

    # Unhide modular mesh templates before instancing (collection itself is hidden in showcase)
    for obj in prefabs.values():
        obj.hide_viewport = False

    terrain_obj = build_world_terrain_ground(mats)
    export_modular_fbx(terrain_obj)

    cam_v, cam_a, cam_c = assemble_playable_world(prefabs, terrain_obj)

    print("[5/5] Rendering Verification Views & Saving Medieval_World_Showcase.blend...")
    render_world_previews(cam_v, cam_a, cam_c)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile()

    print("=" * 76)
    print(f"SUCCESS! Saved showcase file: {BLEND_PATH}")
    print(f"Modular FBX exports:          {ENV_EXPORT_DIR}")
    print(f"World layout JSON:            {LAYOUT_JSON_PATH}")
    print("=" * 76)


if __name__ == "__main__":
    main()
