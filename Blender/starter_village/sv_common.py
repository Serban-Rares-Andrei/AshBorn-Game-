#!/usr/bin/env python3
"""
sv_common.py (V2 Overhaul — Expanded 1.8x Scale, Organic Lake, Sealed Perimeter)
================================================================================
Shared analytic terrain/water topology (280m x 280m world, ~1.8x expanded village),
natural blended dirt roads (zero square stone tiles), clearly visible stylized
water with shoreline foam & depth tinting, sealed village perimeter cliffs, and
Blender 5.3-safe procedural bmesh modeling helpers.
"""

import math
import os
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Matrix, Euler


# ---------------------------------------------------------------------------
# PATHS & COLLECTION NAMES
# ---------------------------------------------------------------------------
PACKAGE_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_ROOT = os.path.dirname(PACKAGE_DIR)
PROJECT_ROOT = os.path.dirname(BLENDER_ROOT)

EXISTING_ENV_TEX_DIR = os.path.join(BLENDER_ROOT, "Exports", "Environment", "Textures")
SV_EXPORT_DIR = os.path.join(BLENDER_ROOT, "Exports", "StarterVillage")
SV_TEX_DIR = os.path.join(SV_EXPORT_DIR, "Textures")
RENDER_DIR = os.path.join(BLENDER_ROOT, "Renders", "StarterVillage")
BLEND_PATH = os.path.join(BLENDER_ROOT, "Starter_Village.blend")

for _d in (SV_EXPORT_DIR, SV_TEX_DIR, RENDER_DIR):
    os.makedirs(_d, exist_ok=True)

COLL_TERRAIN = "01_Terrain_and_Water"
COLL_LANDMARKS = "02_Hero_Landmarks"
COLL_HOUSES = "03_Village_Houses"
COLL_PALISADE = "04_Palisade_and_Paths"
COLL_FOLIAGE = "05_Foliage_Rocks_Mud"
COLL_PROPS = "06_Props_and_Lights"

ALL_PHASE_COLLECTIONS = [
    COLL_TERRAIN,
    COLL_LANDMARKS,
    COLL_HOUSES,
    COLL_PALISADE,
    COLL_FOLIAGE,
    COLL_PROPS,
]


# ---------------------------------------------------------------------------
# EXPANDED STARTER VILLAGE SPATIAL CONSTANTS (~1.8x LARGER BREATHING ROOM!)
# ---------------------------------------------------------------------------
TERRAIN_SIZE = 280.0
TERRAIN_HALF = 140.0
WATER_LEVEL = -1.45

# Open Central Crossroads (NO fountain/well — natural spacious dirt crossroads!)
PLAZA_CENTER_XY = (2.0, 3.0)

# West Mage Tower Hill & Grand Staircase (~1.8x scaled positions)
MAGE_HILL_CENTER = (-60.0, 21.0)
MAGE_HILL_RADIUS = 14.8
MAGE_HILL_TOP_Z = 5.60
STAIR_TOP_XY = (-45.5, 10.2)
STAIR_BOT_XY = (-31.5, 0.8)

# Dragon Skeleton Bridge (North-West over wide River Gorge — ONLY accessible exit!)
DRAGON_BRIDGE_VILLAGE_XY = (-36.5, 43.0)
DRAGON_BRIDGE_CENTER_XY = (-42.0, 58.0)
DRAGON_BRIDGE_NORTH_XY = (-47.5, 73.0)

# Expanded West Training Polygon (Melee Courtyard East + Long Archery Range West)
TRAINING_CENTER_XY = (-49.0, -12.5)

# Expanded East Farm Terrace
FARM_CENTER_XY = (46.5, -2.0)

# North Blacksmith Forge & Closed NE Arched Gatehouse
BLACKSMITH_XY = (-3.0, 36.5)
NE_ARCH_XY = (29.5, 35.5)

# South-West Lake Landmarks (NO tent!) & South-East Guard Watchtower
WATERMILL_XY = (-13.5, -40.5)
DOCK_SHORE_XY = (-30.5, -42.5)
WATCHTOWER_XY = (27.5, -42.0)

# NW River Gorge -> NE Tributary Ravine centerline polyline
RIVER_POLYLINE = [
    (-142.0, 36.0),
    (-102.0, 40.5),
    (-72.0, 46.5),
    (-42.0, 58.0),
    (-15.0, 63.5),
    (10.0, 55.0),
    (29.5, 35.5),
    (56.0, 22.0),
    (96.0, 10.0),
    (142.0, -2.0),
]

# Natural NW Cliff Shoulder behind Mage Tower Hill plunging into NW River Gorge (NO artificial dirt mountain behind Training Zone!)
SEALED_WEST_RIDGE_POLYLINE = [
    (-68.5, 29.0),
    (-64.0, 39.0),
    (-56.5, 47.0),
]

# Impassable Eastern Bluff well south of NE River bank (keeps NE River channel 100% clear of cliff mounds!)
SEALED_EAST_RIDGE_POLYLINE = [
    (38.5, 24.0),
    (49.5, 19.5),
    (59.5, 14.5),
    (63.5, -2.0),
    (60.0, -18.5),
]

# Natural Organic Beaten-Dirt Road Network Polylines (generous 4.4m - 5.8m widths)
ROAD_POLYLINES = [
    # Organic open central crossroads intersection loops (no rigid circle!)
    [(-6.5, 3.5), (2.0, 3.0), (11.0, 2.2)],
    [(1.5, 11.5), (2.0, 3.0), (1.8, -7.5)],
    [(-6.5, 3.5), (-2.5, 9.5), (1.5, 11.5), (8.2, 8.5), (11.0, 2.2), (7.5, -4.8), (1.8, -7.5), (-4.8, -3.5), (-6.5, 3.5)],
    # Main NW Avenue -> Dragon Skeleton Bridge -> Northern Monster Lands
    [(-2.5, 9.5), (-13.5, 22.0), (-25.5, 33.0), (-36.5, 43.0)],
    [(-47.5, 73.0), (-54.0, 90.0), (-62.0, 112.0), (-68.0, 130.0)],
    # North Road -> Blacksmith Forge -> Rebuilt NE Arched BridgeGate approach ramp
    [(1.5, 11.5), (-0.5, 23.0), (-3.0, 31.5)],
    [(-0.5, 23.0), (12.0, 25.8), (22.2, 26.0)],
    # West Avenue -> Mage Hill Staircase Base & Expanded Training Polygon
    [(-6.5, 3.5), (-19.0, 2.0), (-31.5, 0.8), (-39.5, -5.5), (-45.5, -10.5)],
    # Elevated Mage Hill Path: Staircase Top -> Mage Tower Porch
    [(-45.5, 10.2), (-52.5, 15.5), (-57.0, 19.2)],
    # East Avenue -> Farm Homestead & Barn
    [(11.0, 2.2), (23.0, 1.2), (34.5, -1.0), (40.5, -1.8)],
    [(34.5, -1.0), (36.5, 9.5)],
    # South-West Road -> Watermill & Wooden Lake Pier
    [(1.8, -7.5), (-1.5, -19.5), (-8.0, -31.0), (-13.5, -35.5)],
    [(-13.5, -35.5), (-22.5, -38.0), (-30.5, -40.5)],
    # South-East Road -> Guard Watchtower
    [(-1.5, -19.5), (10.5, -28.5), (23.5, -37.5)],
]

# Mud & Puddle Concentration Hotspots: (x, y, radius, weight)
MUD_HOTSPOTS = [
    (-35.2, 41.2, 7.2, 0.95),    # Dragon Bridge village approach
    (-48.5, 74.8, 6.8, 0.90),    # Dragon Bridge north monster exit
    (-14.5, -36.8, 7.0, 0.95),   # Watermill shore yard
    (-30.5, -40.8, 6.5, 0.95),   # Lakeside Wooden Pier approach
    (35.5, -1.5, 6.5, 0.85),     # East Farm entrance
    (-3.0, 31.8, 5.8, 0.75),     # Blacksmith yard
]


# ---------------------------------------------------------------------------
# VECTORIZED & SCALAR TOPOLOGY / HEIGHTFIELD EVALUATION
# ---------------------------------------------------------------------------
def _smoothstep(edge0, edge1, x):
    denom = np.asarray(edge1 - edge0, dtype=np.float32)
    safe_denom = np.where(np.abs(denom) < 1e-6, np.float32(1e-6), denom)
    t = np.clip((x - edge0) / safe_denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def eval_polyline_distance_and_t(xx, yy, polyline):
    min_d = np.full_like(xx, 999.0, dtype=np.float32)
    best_t = np.zeros_like(xx, dtype=np.float32)

    seg_lens = [
        math.hypot(polyline[i + 1][0] - polyline[i][0], polyline[i + 1][1] - polyline[i][1])
        for i in range(len(polyline) - 1)
    ]
    total_len = max(sum(seg_lens), 1e-6)
    cum = 0.0

    for i in range(len(polyline) - 1):
        ax, ay = polyline[i]
        bx, by = polyline[i + 1]
        vx, vy = bx - ax, by - ay
        slen2 = max(vx * vx + vy * vy, 1e-6)
        t = np.clip(((xx - ax) * vx + (yy - ay) * vy) / slen2, 0.0, 1.0)
        px = ax + t * vx
        py = ay + t * vy
        d = np.sqrt((xx - px) ** 2 + (yy - py) ** 2)
        arc_t = (cum + t * seg_lens[i]) / total_len
        better = d < min_d
        min_d = np.where(better, d, min_d)
        best_t = np.where(better, arc_t, best_t)
        cum += seg_lens[i]

    return min_d, best_t


def eval_road_distance_grid(xx, yy):
    min_d = np.full_like(xx, 999.0, dtype=np.float32)
    for poly in ROAD_POLYLINES:
        d, _ = eval_polyline_distance_and_t(xx, yy, poly)
        min_d = np.minimum(min_d, d)
    return min_d


def eval_lake_mask_grid(xx, yy):
    """
    Truly organic, curved natural lake basin in the South-West quadrant!
    Eliminates any straight horizontal shoreline by using an elliptical-polar basin
    centered at (-58, -88) modulated by multi-frequency rocky headlands, coves, and bays.
    """
    cx, cy = -56.0, -88.0
    dx = (xx - cx) / 68.0
    dy = (yy - cy) / 48.0
    ang = np.arctan2(yy - cy, xx - cx)

    # Multi-harmonic natural bays & rocky peninsulas (zero straight lines anywhere!)
    coast_wobble = (
        0.13 * np.sin(ang * 3.0 + 0.4)
        + 0.09 * np.cos(ang * 5.0 - 0.8)
        + 0.06 * np.sin(ang * 8.0 + 1.5)
        + 0.04 * np.cos(xx * 0.09 + yy * 0.08)
    )
    # Gentle cove indentation right at Wooden Dock (-30.5, -42.5) and Watermill wheel (-10.0, -41.5)
    dock_cove = 0.11 * np.exp(-((xx - (-30.5)) / 9.5) ** 2 - ((yy - (-44.0)) / 9.0) ** 2)
    mill_cove = 0.14 * np.exp(-((xx - (-11.0)) / 8.5) ** 2 - ((yy - (-43.0)) / 8.5) ** 2)
    # Prominent rocky SW headland jutting into lake at (-44.5, -39.5) where SW Palisade terminates!
    headland = -0.10 * np.exp(-((xx - (-45.0)) / 7.5) ** 2 - ((yy - (-39.0)) / 7.5) ** 2)

    r_norm = np.sqrt(dx * dx + dy * dy) - coast_wobble - dock_cove - mill_cove - headland
    # Smooth shoreline transition with natural sloped beach/bank
    mask = 1.0 - _smoothstep(0.84, 1.05, r_norm)
    return mask.astype(np.float32)


def eval_river_info_grid(xx, yy):
    """
    Wide dramatic NW River Gorge under the Dragon Skeleton Bridge (half-width ~11.2m),
    narrowing smoothly East of the Blacksmith into a 4.6m half-width NE Ravine Stream.
    """
    d_riv, arc_t = eval_polyline_distance_and_t(xx, yy, RIVER_POLYLINE)
    # Organic riverbank undulation so river never looks like a ruled canal
    bank_wobble = 1.15 * np.sin(xx * 0.095 + 0.6) * np.cos(yy * 0.085 - 0.3) + 0.65 * np.sin(xx * 0.21 - yy * 0.17)
    narrow_blend = _smoothstep(0.47, 0.65, arc_t)
    half_w = (11.2 * (1.0 - narrow_blend) + 4.6 * narrow_blend) + bank_wobble
    bank_slope_w = 5.6 * (1.0 - 0.32 * narrow_blend)
    r_mask = 1.0 - _smoothstep(half_w - 1.5, half_w + bank_slope_w, d_riv)
    return r_mask.astype(np.float32), half_w.astype(np.float32), d_riv.astype(np.float32)


def eval_terrain_height_grid(xx, yy):
    """
    Master analytic heightfield Z(x, y) for the expanded 280m x 280m Starter Village.
    """
    xx = np.asarray(xx, dtype=np.float32)
    yy = np.asarray(yy, dtype=np.float32)

    # 1. Gentle natural rolling meadow relief inside the expanded village (~0.20m - 0.65m)
    micro = (
        0.18 * np.sin(xx * 0.052 + 0.3) * np.cos(yy * 0.049 - 0.4)
        + 0.09 * np.cos(xx * 0.11 - yy * 0.10)
    )
    h = 0.34 + micro

    # 2. Outer rolling forest hills (North Monster Wilds Y > 70, East Woods X > 58, SE Ridge)
    hills_raw = (
        2.45 * np.sin(xx * 0.036 + 0.7) * np.cos(yy * 0.034 - 0.2)
        + 1.55 * np.cos(xx * 0.025 + yy * 0.028 + 1.3)
        + 0.70 * np.sin(xx * 0.075) * np.sin(yy * 0.070)
        + 3.10
    )
    east_hill_w = _smoothstep(56.0, 78.0, xx)
    north_hill_w = _smoothstep(68.0, 92.0, yy)
    west_hill_w = _smoothstep(-68.0, -92.0, xx) * (1.0 - _smoothstep(-28.0, -48.0, yy))
    se_dist = np.sqrt(np.maximum(xx - 6.0, 0.0) ** 2 + np.maximum(-yy - 28.0, 0.0) ** 2)
    se_ridge_w = _smoothstep(42.0, 66.0, se_dist) * _smoothstep(-8.0, 18.0, xx)
    outer_w = np.clip(np.maximum(np.maximum(east_hill_w, north_hill_w), np.maximum(west_hill_w, se_ridge_w * 0.72)), 0.0, 1.0)
    h = h * (1.0 - outer_w) + (0.55 + np.maximum(hills_raw, 0.4)) * outer_w

    # Outer world mountain rim (|x| or |y| > 108m) except SW lake basin
    edge_d = np.maximum(np.abs(xx), np.abs(yy))
    rim_h = (_smoothstep(106.0, 140.0, edge_d) ** 1.5) * 9.5
    l_mask = eval_lake_mask_grid(xx, yy)
    h = h + rim_h * (1.0 - np.clip(l_mask * 1.8, 0.0, 1.0))

    # 3. Level functional village zones (Expanded Training Polygon, East Farm, Blacksmith, Central Crossroads)
    # Central Crossroads gentle flat clearing around (2.0, 3.0) -> Z = 0.32m
    d_plaza = np.sqrt(((xx - 2.0) / 14.0) ** 2 + ((yy - 3.0) / 13.0) ** 2)
    w_plaza_flat = 1.0 - _smoothstep(0.65, 1.30, d_plaza)
    h = h * (1.0 - w_plaza_flat) + 0.32 * w_plaza_flat

    # Expanded Training Polygon terrace: X in [-64..-34], Y in [-23..-1.5] -> Z = 0.28m
    tz_dx = np.maximum(np.abs(xx - (-49.0)) - 15.0, 0.0)
    tz_dy = np.maximum(np.abs(yy - (-12.2)) - 10.5, 0.0)
    w_train = 1.0 - _smoothstep(0.0, 4.5, np.sqrt(tz_dx * tz_dx + tz_dy * tz_dy))
    h = h * (1.0 - w_train) + 0.28 * w_train

    # Expanded East Farm terrace: X in [+33..+58], Y in [-17..+14] -> Z = 0.42m
    fm_dx = np.maximum(np.abs(xx - 45.5) - 12.2, 0.0)
    fm_dy = np.maximum(np.abs(yy - (-1.5)) - 14.8, 0.0)
    w_farm = 1.0 - _smoothstep(0.0, 5.0, np.sqrt(fm_dx * fm_dx + fm_dy * fm_dy))
    h = h * (1.0 - w_farm) + 0.42 * w_farm

    # North Blacksmith terrace: (-3.0, 36.5) -> Z = 0.55m
    bf_d = np.sqrt(((xx + 3.0) / 9.5) ** 2 + ((yy - 36.0) / 7.5) ** 2)
    w_bf = 1.0 - _smoothstep(0.75, 1.35, bf_d)
    h = h * (1.0 - w_bf) + 0.55 * w_bf

    # 4. West Mage Tower Hill Plateau (Z = 5.60m) + Grand Staircase Ramp
    mh_cx, mh_cy = MAGE_HILL_CENTER
    ang_mh = np.arctan2(yy - mh_cy, xx - mh_cx)
    rad_mod = MAGE_HILL_RADIUS + 0.95 * np.sin(ang_mh * 3.0 + 0.6) + 0.55 * np.cos(ang_mh * 5.0)
    d_mh = np.sqrt(((xx - mh_cx) * 0.95) ** 2 + ((yy - mh_cy) * 0.90) ** 2)
    w_mhill = 1.0 - _smoothstep(rad_mod - 1.0, rad_mod + 6.8, d_mh)
    hill_profile = np.clip(w_mhill + 0.06 * np.sin(w_mhill * math.pi * 2.0) * (w_mhill > 0.05) * (w_mhill < 0.95), 0.0, 1.0)
    h = h * (1.0 - hill_profile) + MAGE_HILL_TOP_Z * hill_profile

    # Sealed Western & Eastern Perimeter Escarpments (blocks accidental escape behind Training Zone, Mage Hill & NE!)
    d_wridge, _ = eval_polyline_distance_and_t(xx, yy, SEALED_WEST_RIDGE_POLYLINE)
    crag_n = 0.65 * np.sin(xx * 0.25 + yy * 0.19) + 0.35 * np.cos(xx * 0.41 - yy * 0.37)
    w_wridge = 1.0 - _smoothstep(2.6, 8.2, d_wridge)
    h = np.maximum(h, (6.4 + crag_n) * w_wridge * (1.0 - np.clip(l_mask * 1.6, 0.0, 1.0)))

    d_eridge, _ = eval_polyline_distance_and_t(xx, yy, SEALED_EAST_RIDGE_POLYLINE)
    w_eridge = 1.0 - _smoothstep(2.2, 7.5, d_eridge)
    h = np.maximum(h, (5.5 + crag_n * 0.8) * w_eridge)

    # Carve/build smooth Grand Staircase Ramp from STAIR_TOP_XY (Z=5.60) -> STAIR_BOT_XY (Z=0.30)
    ax, ay = STAIR_TOP_XY
    bx, by = STAIR_BOT_XY
    svx, svy = bx - ax, by - ay
    slen2 = svx * svx + svy * svy
    st_t = np.clip(((xx - ax) * svx + (yy - ay) * svy) / slen2, 0.0, 1.0)
    st_px = ax + st_t * svx
    st_py = ay + st_t * svy
    st_dist = np.sqrt((xx - st_px) ** 2 + (yy - st_py) ** 2)
    w_stair = 1.0 - _smoothstep(2.4, 4.8, st_dist)
    stair_z = MAGE_HILL_TOP_Z * (1.0 - st_t) + 0.30 * st_t - 0.12 * np.sin(st_t * math.pi)
    h = h * (1.0 - w_stair) + stair_z * w_stair

    # 5. Dragon Skeleton Bridge Natural Earthen & Rock Abutments (smoothly anchored into both banks!)
    for (abx, aby, abz, r_in, r_out) in (
        (DRAGON_BRIDGE_VILLAGE_XY[0], DRAGON_BRIDGE_VILLAGE_XY[1], 1.55, 4.8, 12.5),
        (DRAGON_BRIDGE_NORTH_XY[0], DRAGON_BRIDGE_NORTH_XY[1], 1.75, 5.0, 13.0),
    ):
        dab = np.sqrt((xx - abx) ** 2 + (yy - aby) ** 2)
        wab = 1.0 - _smoothstep(r_in, r_out, dab)
        h = h * (1.0 - wab) + abz * wab

    # 6. Carve NW River Gorge & NE Tributary Stream (keeping bridge abutment tips solid!)
    r_mask, _, _ = eval_river_info_grid(xx, yy)
    river_bed_z = -4.25 + 0.28 * np.sin(xx * 0.18) * np.cos(yy * 0.18)
    h = h * (1.0 - r_mask) + river_bed_z * r_mask

    # 7. Carve Organic South-West Lake ('lac') with natural sloped wading beach & deep basin
    lake_bed_z = -4.45 + 0.28 * np.sin(xx * 0.11 + yy * 0.09)
    h = h * (1.0 - l_mask) + lake_bed_z * l_mask

    # 8. Gentle natural road wear depression (only on dry land above water!)
    dry_mask = np.clip(1.0 - np.maximum(r_mask, l_mask) * 2.2, 0.0, 1.0) * (1.0 - w_stair)
    d_road = eval_road_distance_grid(xx, yy)
    w_road = (1.0 - _smoothstep(2.1, 4.4, d_road)) * dry_mask
    h = h - 0.07 * w_road

    return h.astype(np.float32)


def sample_height(x, y):
    ax = np.array([[x]], dtype=np.float32)
    ay = np.array([[y]], dtype=np.float32)
    return float(eval_terrain_height_grid(ax, ay)[0, 0])


def sample_road_distance(x, y):
    ax = np.array([[x]], dtype=np.float32)
    ay = np.array([[y]], dtype=np.float32)
    return float(eval_road_distance_grid(ax, ay)[0, 0])


def eval_mud_weight_grid(xx, yy):
    w = np.zeros_like(xx, dtype=np.float32)
    for mx, my, mrad, mw in MUD_HOTSPOTS:
        d = np.sqrt((xx - mx) ** 2 + (yy - my) ** 2)
        wi = (1.0 - _smoothstep(mrad * 0.32, mrad, d)) * mw
        w = np.maximum(w, wi)
    return w


# ---------------------------------------------------------------------------
# COLLECTION & SCENE HELPERS (NON-DESTRUCTIVE MODULAR WORKFLOW)
# ---------------------------------------------------------------------------
def ensure_collection(name):
    scene = bpy.context.scene
    coll = bpy.data.collections.get(name)
    if coll is None:
        coll = bpy.data.collections.new(name)
    if coll.name not in scene.collection.children:
        scene.collection.children.link(coll)
    return coll


def ensure_all_phase_collections():
    for cname in ALL_PHASE_COLLECTIONS:
        ensure_collection(cname)


def clear_only_collection(name):
    coll = ensure_collection(name)
    for obj in list(coll.objects):
        data = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if data is not None and data.users == 0:
            if isinstance(data, bpy.types.Mesh):
                bpy.data.meshes.remove(data)
            elif isinstance(data, bpy.types.Light):
                bpy.data.lights.remove(data)
            elif isinstance(data, bpy.types.Camera):
                bpy.data.cameras.remove(data)
    return coll


def link_to_collection(obj, coll):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    coll.objects.link(obj)
    return obj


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


# ---------------------------------------------------------------------------
# BLENDER 5.3 SAFE PROCEDURAL BMESH MODELING HELPERS
# ---------------------------------------------------------------------------
def new_mesh_object(name, bm, mat=None, coll=None):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    target_coll = coll if coll is not None else bpy.context.collection
    target_coll.objects.link(obj)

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


def finalize_asset(
    asset_name,
    parts,
    coll,
    world_loc=(0.0, 0.0, 0.0),
    world_rot_z=0.0,
    world_scale=(1.0, 1.0, 1.0),
    skip_uv_objs=None,
    ground_to_zero=True,
):
    skip_set = set(skip_uv_objs or [])
    for p in parts:
        apply_all_modifiers_and_transforms(p)
        if p not in skip_set:
            uv_smart_project(p, island_margin=0.010)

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

    if ground_to_zero and len(joined.data.vertices) > 0:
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

    link_to_collection(joined, coll)
    joined.location = Vector(world_loc)
    joined.rotation_euler = (0.0, 0.0, world_rot_z)
    joined.scale = Vector(world_scale)
    return joined


def make_oriented_box(name, center, size, rot_deg=(0.0, 0.0, 0.0), taper_top=1.0, mat=None, bevel=0.015):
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
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    length = max(diff.length, 1e-4)
    mid = (v0 + v1) * 0.5
    z_dir = diff.normalized()
    ref = Vector((0.0, 1.0, 0.0)) if abs(z_dir.y) < 0.92 else Vector((1.0, 0.0, 0.0))
    x_dir = ref.cross(z_dir).normalized()
    y_dir = z_dir.cross(x_dir).normalized()

    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = mid + x_dir * (v.co.x * width) + y_dir * (v.co.y * depth) + z_dir * (v.co.z * length)
    obj = new_mesh_object(name, bm, mat=mat)
    if bevel > 0.0:
        add_modifiers(obj, bevel_width=bevel, bevel_segs=1, weighted_normal=True)
    return obj


def loft_stations(name, stations, segs=16, cap_start=True, cap_end=True, mat=None, profile_fn=None):
    bm = bmesh.new()
    rings = []
    for s_idx, st in enumerate(stations):
        c = Vector(st["center"])
        ax_u = Vector(st.get("u_axis", (1.0, 0.0, 0.0))).normalized()
        ax_v = Vector(st.get("v_axis", (0.0, 1.0, 0.0))).normalized()
        ru, rv = float(st["ru"]), float(st["rv"])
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


def loft_curve_tube(name, points, radii, segs=10, root_flare=0.0, root_lobes=5, twist=0.0, mat=None, cap_start=True, cap_end=True):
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
        fl, tw, lobes = extra["flare"], extra["twist"], extra["lobes"]
        knot = 1.0 + 0.07 * math.sin(theta * 3.0 + tw * 2.5) + 0.04 * math.cos(theta * 5.0 - tw)
        flare_mul = 1.0 + fl * (0.55 + 0.45 * math.cos(theta * lobes + tw))
        s = knot * flare_mul
        return s, s, 0.0, 0.0

    return loft_stations(name, stations, segs=segs, cap_start=cap_start, cap_end=cap_end, mat=mat, profile_fn=trunk_profile)


# ---------------------------------------------------------------------------
# DETAILED HERO BARREL (STAVES + RIVETED IRON HOOPS) & FRAMED CRATE HELPERS
# ---------------------------------------------------------------------------
def build_detailed_stave_barrel(prefix, center, scale, mat_stave, mat_iron, rot_z_deg=0.0, open_top_water_mat=None):
    """
    High-detail medieval wooden barrel with 14 individual grooved/crowned oak staves,
    recessed planked heads inside beveled chimes, wooden bung plug, and 4 raised
    forged-iron hoops studded with 3D hemispherical iron rivets!
    """
    cx, cy, cz = center
    h = 0.92 * scale
    r_end = 0.27 * scale
    r_mid = 0.34 * scale
    n_staves = 14
    parts = []

    # 1. Sculpted barrel body with physical V-grooved stave seams around circumference!
    def stave_profile(theta, _s_idx, _extra):
        # 14 distinct rounded staves separated by crisp dark stave grooves!
        stave_phase = (theta / (2.0 * math.pi)) * n_staves
        frac = stave_phase - math.floor(stave_phase)
        edge_dist = min(frac, 1.0 - frac) * 2.0  # 0 at seam between staves, 1 at stave center
        seam_groove = 0.945 + 0.055 * min(1.0, edge_dist * 4.2) ** 0.65
        return seam_groove, seam_groove, 0.0, 0.0

    body_st = [
        {"center": (cx, cy, cz), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_end, "rv": r_end},
        {"center": (cx, cy, cz + h * 0.14), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_end * 1.08, "rv": r_end * 1.08},
        {"center": (cx, cy, cz + h * 0.32), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_mid * 0.97, "rv": r_mid * 0.97},
        {"center": (cx, cy, cz + h * 0.50), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_mid, "rv": r_mid},
        {"center": (cx, cy, cz + h * 0.68), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_mid * 0.97, "rv": r_mid * 0.97},
        {"center": (cx, cy, cz + h * 0.86), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_end * 1.08, "rv": r_end * 1.08},
        {"center": (cx, cy, cz + h), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_end, "rv": r_end},
    ]
    # High circumferential resolution (n_staves * 4 = 56) so every individual stave crown & seam is crisp!
    barrel_mesh = loft_stations(f"{prefix}_Staves", body_st, segs=n_staves * 4, cap_start=True, cap_end=False, mat=mat_stave, profile_fn=stave_profile)
    parts.append(barrel_mesh)

    # Recessed top chime rim & circular-clipped planked head (or water fill for quenching barrels!)
    if open_top_water_mat is not None:
        parts.append(loft_stations(f"{prefix}_QuenchWater", [
            {"center": (cx, cy, cz + h - 0.08 * scale), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_end * 0.88, "rv": r_end * 0.88},
            {"center": (cx, cy, cz + h - 0.035 * scale), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r_end * 0.88, "rv": r_end * 0.88},
        ], segs=20, mat=open_top_water_mat))
    else:
        # 5 circular-clipped oak head planks recessed cleanly below the top chime rim, rotated around (cx, cy)!
        rad_z = math.radians(rot_z_deg)
        cs_z, sn_z = math.cos(rad_z), math.sin(rad_z)
        r_head = r_end * 0.875
        z_head_bot = cz + h - 0.042 * scale
        z_head_top = cz + h - 0.018 * scale
        plank_pitch = (2.0 * r_head) / 5.0
        half_pw = plank_pitch * 0.455  # leaves crisp dark bevel gap between head planks!

        for pi in range(-2, 3):
            x_mid = pi * plank_pitch
            x0 = max(-r_head * 0.98, x_mid - half_pw)
            x1 = min(r_head * 0.98, x_mid + half_pw)
            if x1 - x0 < 0.01 * scale:
                continue
            bm_hp = bmesh.new()
            ny_seg = 6
            top_left, top_right, bot_left, bot_right = [], [], [], []
            for side_x, top_arr, bot_arr in ((x0, top_left, bot_left), (x1, top_right, bot_right)):
                y_max = math.sqrt(max(1e-5, r_head * r_head - side_x * side_x))
                for iy in range(ny_seg + 1):
                    ly = -y_max + (2.0 * y_max * iy) / ny_seg
                    wx = cx + side_x * cs_z - ly * sn_z
                    wy = cy + side_x * sn_z + ly * cs_z
                    top_arr.append(bm_hp.verts.new((wx, wy, z_head_top)))
                    bot_arr.append(bm_hp.verts.new((wx, wy, z_head_bot)))
            for iy in range(ny_seg):
                bm_hp.faces.new((top_left[iy], top_right[iy], top_right[iy + 1], top_left[iy + 1]))
                bm_hp.faces.new((bot_left[iy + 1], bot_right[iy + 1], bot_right[iy], bot_left[iy]))
                bm_hp.faces.new((bot_left[iy], top_left[iy], top_left[iy + 1], bot_left[iy + 1]))
                bm_hp.faces.new((top_right[iy], bot_right[iy], bot_right[iy + 1], top_right[iy + 1]))
            bm_hp.faces.new((bot_left[0], bot_right[0], top_right[0], top_left[0]))
            bm_hp.faces.new((top_left[-1], top_right[-1], bot_right[-1], bot_left[-1]))
            hp_obj = new_mesh_object(f"{prefix}_HeadPlank_{pi}", bm_hp, mat=mat_stave)
            add_modifiers(hp_obj, bevel_width=0.003 * scale, bevel_segs=1, weighted_normal=True)
            parts.append(hp_obj)

    # Raised top & bottom chime bevel rings (protruding cleanly above the recessed planked head!)
    for z_bot_c, z_top_c in (
        (cz - 0.002 * scale, cz + 0.042 * scale),
        (cz + h - 0.042 * scale, cz + h + 0.016 * scale),
    ):
        bm_c = bmesh.new()
        nc = 28
        ro_c, ri_c = r_end * 1.015, r_end * 0.865
        v_bot_o = [bm_c.verts.new((cx + math.cos(2 * math.pi * i / nc) * ro_c, cy + math.sin(2 * math.pi * i / nc) * ro_c, z_bot_c)) for i in range(nc)]
        v_top_o = [bm_c.verts.new((cx + math.cos(2 * math.pi * i / nc) * ro_c, cy + math.sin(2 * math.pi * i / nc) * ro_c, z_top_c)) for i in range(nc)]
        v_top_i = [bm_c.verts.new((cx + math.cos(2 * math.pi * i / nc) * ri_c, cy + math.sin(2 * math.pi * i / nc) * ri_c, z_top_c)) for i in range(nc)]
        v_bot_i = [bm_c.verts.new((cx + math.cos(2 * math.pi * i / nc) * ri_c, cy + math.sin(2 * math.pi * i / nc) * ri_c, z_bot_c)) for i in range(nc)]
        for i in range(nc):
            ni = (i + 1) % nc
            bm_c.faces.new((v_bot_o[i], v_bot_o[ni], v_top_o[ni], v_top_o[i]))
            bm_c.faces.new((v_top_o[i], v_top_o[ni], v_top_i[ni], v_top_i[i]))
            bm_c.faces.new((v_top_i[i], v_top_i[ni], v_bot_i[ni], v_bot_i[i]))
        ch_obj = new_mesh_object(f"{prefix}_Chime_{z_top_c:.2f}", bm_c, mat=mat_stave)
        add_modifiers(ch_obj, bevel_width=0.004 * scale, bevel_segs=1, weighted_normal=True)
        parts.append(ch_obj)

    # 4 Forged-Iron Hoops with 3D Studded Iron Rivets!
    hoop_specs = [
        (0.11, r_end * 1.075),
        (0.31, r_mid * 0.985),
        (0.69, r_mid * 0.985),
        (0.89, r_end * 1.075),
    ]
    for h_idx, (hf, hr) in enumerate(hoop_specs):
        hz = cz + h * hf
        hh = 0.024 * scale
        parts.append(loft_stations(f"{prefix}_Hoop_{h_idx}", [
            {"center": (cx, cy, hz - hh), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": hr, "rv": hr},
            {"center": (cx, cy, hz), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": hr + 0.012 * scale, "rv": hr + 0.012 * scale},
            {"center": (cx, cy, hz + hh), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": hr, "rv": hr},
        ], segs=24, cap_start=False, cap_end=False, mat=mat_iron))

        # 8 raised 3D iron rivets around each hoop!
        n_riv = 8
        for ri in range(n_riv):
            ra = math.radians(rot_z_deg) + (2.0 * math.pi * ri) / n_riv + (h_idx % 2) * 0.2
            rx = cx + math.cos(ra) * (hr + 0.013 * scale)
            ry = cy + math.sin(ra) * (hr + 0.013 * scale)
            parts.append(make_oriented_box(
                f"{prefix}_Rivet_{h_idx}_{ri}",
                (rx, ry, hz),
                (0.024 * scale, 0.024 * scale, 0.022 * scale),
                rot_deg=(0, 0, math.degrees(ra)),
                mat=mat_iron,
                bevel=0.006 * scale,
            ))

    # Side wooden bung cork plug at belly
    ba = math.radians(rot_z_deg + 25.0)
    parts.append(loft_stations(f"{prefix}_Bung", [
        {"center": (cx + math.cos(ba) * (r_mid - 0.01 * scale), cy + math.sin(ba) * (r_mid - 0.01 * scale), cz + h * 0.50), "u_axis": (-math.sin(ba), math.cos(ba), 0), "v_axis": (0, 0, 1), "ru": 0.032 * scale, "rv": 0.032 * scale},
        {"center": (cx + math.cos(ba) * (r_mid + 0.022 * scale), cy + math.sin(ba) * (r_mid + 0.022 * scale), cz + h * 0.50), "u_axis": (-math.sin(ba), math.cos(ba), 0), "v_axis": (0, 0, 1), "ru": 0.026 * scale, "rv": 0.026 * scale},
    ], segs=10, mat=mat_stave))

    return parts


def build_detailed_framed_crate(prefix, base_center, size_xyz, rot_z_deg, mat_wood, mat_iron):
    """
    High-detail medieval cargo crate with recessed individual horizontal planks
    (visible bevel gaps between boards), raised outer corner frame posts & rails,
    protruding diagonal cross-braces on all 4 faces, slatted top planks, and
    riveted forged-iron corner brackets!
    """
    cx, cy, cz_base = base_center
    sx, sy, sz = size_xyz
    cz = cz_base + sz * 0.5
    rad = math.radians(rot_z_deg)
    cs, sn = math.cos(rad), math.sin(rad)

    def to_w(lx, ly, lz):
        return (cx + lx * cs - ly * sn, cy + lx * sn + ly * cs, cz + lz)

    parts = []
    inset = 0.045
    # 1. Recessed individual horizontal planks on all 4 sides + top & bottom (never a flat cube!)
    n_planks = 4
    plank_h = (sz - 0.08) / n_planks
    for pi in range(n_planks):
        lz = -sz * 0.5 + 0.04 + (pi + 0.5) * plank_h
        # Front & Back planks
        for sy_s in (-1.0, 1.0):
            parts.append(make_oriented_box(
                f"{prefix}_PlankFB_{int(sy_s)}_{pi}",
                to_w(0.0, sy_s * (sy * 0.5 - inset), lz),
                (sx - inset * 2.0, 0.036, plank_h * 0.90),
                rot_deg=(0, 0, rot_z_deg),
                mat=mat_wood,
                bevel=0.006,
            ))
        # Left & Right planks
        for sx_s in (-1.0, 1.0):
            parts.append(make_oriented_box(
                f"{prefix}_PlankLR_{int(sx_s)}_{pi}",
                to_w(sx_s * (sx * 0.5 - inset), 0.0, lz),
                (0.036, sy - inset * 2.0, plank_h * 0.90),
                rot_deg=(0, 0, rot_z_deg),
                mat=mat_wood,
                bevel=0.006,
            ))

    # Top & Bottom slatted lid boards
    plank_w = (sx - 0.08) / n_planks
    for pi in range(n_planks):
        lx = -sx * 0.5 + 0.04 + (pi + 0.5) * plank_w
        for sz_s in (-1.0, 1.0):
            parts.append(make_oriented_box(
                f"{prefix}_LidPlank_{int(sz_s)}_{pi}",
                to_w(lx, 0.0, sz_s * (sz * 0.5 - inset * 0.7)),
                (plank_w * 0.90, sy - 0.06, 0.036),
                rot_deg=(0, 0, rot_z_deg),
                mat=mat_wood,
                bevel=0.006,
            ))

    # 2. Raised Outer Timber Frame: 4 Vertical Corner Stiles + 8 Horizontal Top/Bottom Rails
    ft = 0.072
    for sx_s in (-1.0, 1.0):
        for sy_s in (-1.0, 1.0):
            parts.append(make_oriented_box(
                f"{prefix}_CornerStile_{int(sx_s)}_{int(sy_s)}",
                to_w(sx_s * (sx * 0.5 - ft * 0.45), sy_s * (sy * 0.5 - ft * 0.45), 0.0),
                (ft, ft, sz),
                rot_deg=(0, 0, rot_z_deg),
                mat=mat_wood,
                bevel=0.009,
            ))
    for sz_s in (-1.0, 1.0):
        zz = sz_s * (sz * 0.5 - ft * 0.45)
        for sy_s in (-1.0, 1.0):
            parts.append(make_oriented_box(
                f"{prefix}_RailFB_{int(sz_s)}_{int(sy_s)}",
                to_w(0.0, sy_s * (sy * 0.5 - ft * 0.45), zz),
                (sx - ft * 1.6, ft, ft),
                rot_deg=(0, 0, rot_z_deg),
                mat=mat_wood,
                bevel=0.008,
            ))
        for sx_s in (-1.0, 1.0):
            parts.append(make_oriented_box(
                f"{prefix}_RailLR_{int(sz_s)}_{int(sx_s)}",
                to_w(sx_s * (sx * 0.5 - ft * 0.45), 0.0, zz),
                (ft, sy - ft * 1.6, ft),
                rot_deg=(0, 0, rot_z_deg),
                mat=mat_wood,
                bevel=0.008,
            ))

    # 3. Raised Diagonal Timber Cross-Braces on all 4 vertical faces!
    for sy_s in (-1.0, 1.0):
        yy = sy_s * (sy * 0.5 - 0.022)
        parts.append(make_beam_between(
            f"{prefix}_DiagFB_{int(sy_s)}",
            to_w(-sx * 0.5 + ft, yy, -sz * 0.5 + ft),
            to_w(sx * 0.5 - ft, yy, sz * 0.5 - ft),
            0.058, 0.040, mat=mat_wood, bevel=0.007,
        ))
    for sx_s in (-1.0, 1.0):
        xx = sx_s * (sx * 0.5 - 0.022)
        parts.append(make_beam_between(
            f"{prefix}_DiagLR_{int(sx_s)}",
            to_w(xx, -sy * 0.5 + ft, -sz * 0.5 + ft),
            to_w(xx, sy * 0.5 - ft, sz * 0.5 - ft),
            0.058, 0.040, mat=mat_wood, bevel=0.007,
        ))

    # 4. Forged-Iron Corner Reinforcement Brackets with Rivet Studs on top & bottom corners!
    bt = 0.088
    for sx_s in (-1.0, 1.0):
        for sy_s in (-1.0, 1.0):
            for sz_s in (-1.0, 1.0):
                parts.append(make_oriented_box(
                    f"{prefix}_IronCorner_{int(sx_s)}_{int(sy_s)}_{int(sz_s)}",
                    to_w(sx_s * (sx * 0.5 - bt * 0.42), sy_s * (sy * 0.5 - bt * 0.42), sz_s * (sz * 0.5 - bt * 0.42)),
                    (bt, bt, bt),
                    rot_deg=(0, 0, rot_z_deg),
                    mat=mat_iron,
                    bevel=0.005,
                ))

    return parts


def build_pitched_layered_roof(name, width_x, length_y, eaves_z, ridge_z, overhang=0.44, courses=7, mat_shingle=None, mat_timber=None):
    parts = []
    half_w = width_x * 0.5 + overhang
    half_l = length_y * 0.5 + overhang
    rise = ridge_z - eaves_z

    bm_deck = bmesh.new()
    v_fl = bm_deck.verts.new((-half_w + 0.06, -half_l + 0.06, eaves_z - 0.06))
    v_fr = bm_deck.verts.new((half_w - 0.06, -half_l + 0.06, eaves_z - 0.06))
    v_br = bm_deck.verts.new((half_w - 0.06, half_l - 0.06, eaves_z - 0.06))
    v_bl = bm_deck.verts.new((-half_w + 0.06, half_l - 0.06, eaves_z - 0.06))
    v_rf = bm_deck.verts.new((0.0, -half_l + 0.06, ridge_z - 0.04))
    v_rb = bm_deck.verts.new((0.0, half_l - 0.06, ridge_z - 0.04))

    bm_deck.faces.new((v_fl, v_fr, v_br, v_bl))
    bm_deck.faces.new((v_fl, v_bl, v_rb, v_rf))
    bm_deck.faces.new((v_fr, v_rf, v_rb, v_br))
    bm_deck.faces.new((v_fl, v_rf, v_fr))
    bm_deck.faces.new((v_br, v_rb, v_bl))
    deck = new_mesh_object(f"{name}_Deck", bm_deck, mat=mat_timber)
    add_modifiers(deck, bevel_width=0.015, weighted_normal=True)
    parts.append(deck)

    slope_angle = math.atan2(rise, half_w)
    slope_len = math.hypot(half_w, rise)
    course_len = (slope_len / courses) * 1.14

    for side in (-1.0, 1.0):
        for c_i in range(courses):
            t_mid = (c_i + 0.5) / float(courses)
            cx = side * half_w * (1.0 - t_mid)
            cz = eaves_z + rise * t_mid + 0.038 + (c_i % 2) * 0.004
            rot_y = side * math.degrees(slope_angle)
            parts.append(make_oriented_box(
                f"{name}_Shingle_{int(side)}_{c_i}",
                center=(cx, 0.0, cz),
                size=(course_len, half_l * 2.0, 0.055),
                rot_deg=(0.0, rot_y, 0.0),
                mat=mat_shingle,
                bevel=0.012,
            ))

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


def build_conical_layered_roof(name, center_xy, eaves_z, apex_z, eaves_radius, tiers=7, segs=16, mat_shingle=None, mat_timber=None, mat_iron=None):
    cx, cy = center_xy
    parts = []
    rise = apex_z - eaves_z

    soffit_st = [
        {"center": (cx, cy, eaves_z - 0.04), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": eaves_radius * 0.96, "rv": eaves_radius * 0.96},
        {"center": (cx, cy, apex_z - 0.08), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.08, "rv": 0.08},
    ]
    parts.append(loft_stations(f"{name}_Soffit", soffit_st, segs=segs, mat=mat_timber))

    for t_i in range(tiers):
        f0 = t_i / float(tiers)
        f1 = min(1.0, (t_i + 1.18) / float(tiers))
        r0 = eaves_radius * ((1.0 - f0) ** 0.88) + 0.06 * (1.0 - f0)
        r1 = max(0.05, eaves_radius * ((1.0 - f1) ** 0.88))
        z0 = eaves_z + rise * f0
        z1 = eaves_z + rise * f1
        tier_st = [
            {"center": (cx, cy, z0), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r0 + 0.05, "rv": r0 + 0.05},
            {"center": (cx, cy, z0 + 0.06), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r0 + 0.02, "rv": r0 + 0.02},
            {"center": (cx, cy, z1), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": r1, "rv": r1},
        ]
        tier_obj = loft_stations(f"{name}_Tier_{t_i}", tier_st, segs=segs, mat=mat_shingle)
        add_modifiers(tier_obj, bevel_width=0.010, weighted_normal=True)
        parts.append(tier_obj)

    if mat_iron is not None:
        fin_st = [
            {"center": (cx, cy, apex_z - 0.05), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.14, "rv": 0.14},
            {"center": (cx, cy, apex_z + 0.32), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.05, "rv": 0.05},
            {"center": (cx, cy, apex_z + 0.72), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.015, "rv": 0.015},
        ]
        parts.append(loft_stations(f"{name}_Finial", fin_st, segs=8, mat=mat_iron))
    return parts


def build_recessed_window(name, center, normal_axis, width, height, mat_timber, mat_glow, shuttered=False):
    parts = []
    cx, cy, cz = center
    along_x = normal_axis in ("-Y", "+Y")
    sign = -1.0 if normal_axis in ("-Y", "-X") else 1.0

    def place_local(lx, ly_out, lz, sx, sy_depth, sz, mat):
        if along_x:
            pos = (cx + lx, cy + sign * ly_out, cz + lz)
            dims = (sx, sy_depth, sz)
        else:
            pos = (cx + sign * ly_out, cy + lx, cz + lz)
            dims = (sy_depth, sx, sz)
        return make_oriented_box(f"{name}_P", pos, dims, mat=mat, bevel=0.010)

    parts.append(place_local(0.0, 0.025, 0.0, width * 0.86, 0.04, height * 0.86, mat_glow))
    parts.append(place_local(0.0, 0.065, height * 0.5 + 0.04, width + 0.20, 0.14, 0.11, mat_timber))
    parts.append(place_local(0.0, 0.085, -height * 0.5 - 0.04, width + 0.26, 0.18, 0.10, mat_timber))
    parts.append(place_local(-width * 0.5 - 0.04, 0.06, 0.0, 0.10, 0.13, height, mat_timber))
    parts.append(place_local(width * 0.5 + 0.04, 0.06, 0.0, 0.10, 0.13, height, mat_timber))
    parts.append(place_local(0.0, 0.055, 0.0, 0.05, 0.08, height * 0.88, mat_timber))
    parts.append(place_local(0.0, 0.055, 0.06, width * 0.88, 0.08, 0.05, mat_timber))

    if shuttered:
        sw = width * 0.46
        parts.append(place_local(-width * 0.5 - sw * 0.5 - 0.08, 0.075, 0.0, sw, 0.05, height * 0.94, mat_timber))
        parts.append(place_local(width * 0.5 + sw * 0.5 + 0.08, 0.075, 0.0, sw, 0.05, height * 0.94, mat_timber))
    return parts


def build_arched_door(prefix, center_y, z_base, width, height, mat_oak, mat_iron, mat_stone, offset_x=0.0):
    parts = [
        make_oriented_box(f"{prefix}_DoorL", (offset_x - width * 0.5 - 0.08, center_y, z_base + height * 0.5), (0.16, 0.22, height), mat=mat_stone, bevel=0.015),
        make_oriented_box(f"{prefix}_DoorR", (offset_x + width * 0.5 + 0.08, center_y, z_base + height * 0.5), (0.16, 0.22, height), mat=mat_stone, bevel=0.015),
        make_oriented_box(f"{prefix}_DoorLintel", (offset_x, center_y - 0.02, z_base + height + 0.09), (width + 0.36, 0.26, 0.18), mat=mat_oak, bevel=0.015),
        make_oriented_box(f"{prefix}_DoorLeaf", (offset_x, center_y + 0.03, z_base + height * 0.5), (width, 0.09, height), mat=mat_oak, bevel=0.010),
    ]
    for hz in (z_base + 0.48, z_base + height - 0.52):
        parts.append(make_oriented_box(f"{prefix}_Hinge_{hz:.1f}", (offset_x - width * 0.18, center_y - 0.02, hz), (width * 0.62, 0.03, 0.08), mat=mat_iron, bevel=0.005))
    parts.append(make_oriented_box(f"{prefix}_Handle", (offset_x + width * 0.34, center_y - 0.03, z_base + 1.05), (0.09, 0.05, 0.14), mat=mat_iron, bevel=0.006))
    return parts


def build_organic_foliage_clump(name, center, radius_xy, radius_z, seed, mat_foliage):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    rng = np.random.default_rng(seed)
    p1, p2, p3 = rng.uniform(0.0, 6.28, size=3)

    for v in bm.verts:
        nx, ny, nz = v.co.x, v.co.y, v.co.z
        macro_lobe = 1.0 + 0.24 * math.sin(nx * 2.9 + p1) * math.cos(ny * 2.6 + p2) + 0.17 * math.cos(nz * 3.4 + p3)
        leaf_tufts = 0.09 * math.sin(nx * 8.5 + ny * 7.2 + p2) * math.cos(nz * 8.0 - p1)
        disp = macro_lobe + leaf_tufts
        z_shape = radius_z * (0.64 if nz < 0.0 else 1.04)
        v.co = Vector(center) + Vector((nx * radius_xy * disp, ny * radius_xy * disp, nz * z_shape * disp))

    return new_mesh_object(name, bm, mat=mat_foliage)


def yaw_facing(px, py, tx, ty):
    return math.atan2(tx - px, -(ty - py))


# ---------------------------------------------------------------------------
# PBR TEXTURE SYNTHESIS & UPGRADED WATER / ORGANIC ROAD / STAVE WOOD MATERIALS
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


def _wire_pbr_nodes(mat, img_alb, img_met, img_rgh, img_nrm, emission_strength=0.0, alpha_val=1.0, use_water_vcol=False):
    nt = get_material_node_tree(mat)
    nodes, links = nt.nodes, nt.links
    nodes.clear()

    out_node = nodes.new("ShaderNodeOutputMaterial")
    out_node.location = (620, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (260, 0)
    links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

    tex_alb = nodes.new("ShaderNodeTexImage")
    tex_alb.image = img_alb
    tex_alb.location = (-460, 260)

    if use_water_vcol:
        # Blend vertex-color shoreline foam (R) and shallow-to-deep water turquoise/sapphire (G) right in Blender too!
        vcol = nodes.new("ShaderNodeVertexColor")
        vcol.layer_name = "WaterData"
        vcol.location = (-720, 480)
        sep = nodes.new("ShaderNodeSeparateColor")
        sep.location = (-500, 480)
        links.new(vcol.outputs["Color"], sep.inputs["Color"])

        # Shallow emerald-turquoise vs deep cerulean-sapphire mix
        mix_depth = nodes.new("ShaderNodeMix")
        mix_depth.data_type = "RGBA"
        mix_depth.location = (-180, 320)
        mix_depth.inputs[6].default_value = (0.09, 0.44, 0.48, 1.0)  # Shallow clear turquoise
        links.new(tex_alb.outputs["Color"], mix_depth.inputs[7])     # Deep rich river/lake blue-teal
        links.new(sep.outputs["Green"], mix_depth.inputs[0])

        # Bright lacy white shoreline & obstacle foam where Red > 0!
        mix_foam = nodes.new("ShaderNodeMix")
        mix_foam.data_type = "RGBA"
        mix_foam.location = (30, 320)
        links.new(sep.outputs["Red"], mix_foam.inputs[0])
        links.new(mix_depth.outputs[2], mix_foam.inputs[6])
        mix_foam.inputs[7].default_value = (0.92, 0.95, 0.97, 1.0)
        links.new(mix_foam.outputs[2], bsdf.inputs["Base Color"])

        if "IOR" in bsdf.inputs:
            bsdf.inputs["IOR"].default_value = 1.35
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = 0.75
            bsdf.inputs["Coat Roughness"].default_value = 0.04
    else:
        links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    if emission_strength > 0.0 and "Emission Color" in bsdf.inputs:
        links.new(tex_alb.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    if alpha_val < 0.999 and "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha_val
        if hasattr(mat, "surface_render_method"):
            mat.surface_render_method = "BLENDED"

    tex_met = nodes.new("ShaderNodeTexImage")
    tex_met.image = img_met
    tex_met.location = (-460, 20)
    links.new(tex_met.outputs["Color"], bsdf.inputs["Metallic"])

    tex_rgh = nodes.new("ShaderNodeTexImage")
    tex_rgh.image = img_rgh
    tex_rgh.location = (-460, -220)
    links.new(tex_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    tex_nrm = nodes.new("ShaderNodeTexImage")
    tex_nrm.image = img_nrm
    tex_nrm.location = (-680, -480)
    nrm_node = nodes.new("ShaderNodeNormalMap")
    nrm_node.location = (-320, -480)
    nrm_node.inputs["Strength"].default_value = 1.45 if use_water_vcol else 1.0
    links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
    links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def load_existing_pbr_material(name, tex_dir, emission_strength=0.0, alpha_val=1.0, use_water_vcol=False):
    if name in bpy.data.materials:
        return bpy.data.materials[name]

    alb_p = os.path.join(tex_dir, f"{name}_Albedo.png")
    nrm_p = os.path.join(tex_dir, f"{name}_Normal.png")
    rgh_p = os.path.join(tex_dir, f"{name}_Roughness.png")
    met_p = os.path.join(tex_dir, f"{name}_Metallic.png")
    if not all(os.path.exists(p) for p in (alb_p, nrm_p, rgh_p, met_p)):
        return None

    img_alb = bpy.data.images.load(alb_p, check_existing=True)
    img_alb.colorspace_settings.name = "sRGB"
    img_nrm = bpy.data.images.load(nrm_p, check_existing=True)
    img_nrm.colorspace_settings.name = "Non-Color"
    img_rgh = bpy.data.images.load(rgh_p, check_existing=True)
    img_rgh.colorspace_settings.name = "Non-Color"
    img_met = bpy.data.images.load(met_p, check_existing=True)
    img_met.colorspace_settings.name = "Non-Color"

    mat = bpy.data.materials.new(name=name)
    return _wire_pbr_nodes(mat, img_alb, img_met, img_rgh, img_nrm, emission_strength=emission_strength, alpha_val=alpha_val, use_water_vcol=use_water_vcol)


def create_sv_pbr_material(name, albedo_srgb, metallic_map, roughness_map, height_map, normal_strength=2.5, emission_strength=0.0, alpha_val=1.0, force_regen=False, use_water_vcol=False):
    if not force_regen and name in bpy.data.materials:
        return bpy.data.materials[name]
    if not force_regen:
        existing = load_existing_pbr_material(name, SV_TEX_DIR, emission_strength=emission_strength, alpha_val=alpha_val, use_water_vcol=use_water_vcol)
        if existing is not None:
            return existing

    albedo_lin = srgb_to_linear(albedo_srgb)
    normal_rgb = height_to_normal(height_map, strength=normal_strength)
    smoothness = np.clip(1.0 - roughness_map, 0.02, 0.98)

    img_alb = save_rgba_png(os.path.join(SV_TEX_DIR, f"{name}_Albedo.png"), albedo_lin, is_data=False)
    img_nrm = save_rgba_png(os.path.join(SV_TEX_DIR, f"{name}_Normal.png"), normal_rgb, is_data=True)
    img_rgh = save_rgba_png(os.path.join(SV_TEX_DIR, f"{name}_Roughness.png"), roughness_map, is_data=True)
    img_met = save_rgba_png(os.path.join(SV_TEX_DIR, f"{name}_Metallic.png"), metallic_map, is_data=True)

    ao = np.clip(0.80 + 0.20 * height_map, 0.0, 1.0)
    save_rgba_png(
        os.path.join(SV_TEX_DIR, f"{name}_UnityMetallicSmoothness.png"),
        np.stack([metallic_map, ao, height_map], axis=-1),
        alpha=smoothness,
        is_data=True,
    )

    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name=name)
    return _wire_pbr_nodes(mat, img_alb, img_met, img_rgh, img_nrm, emission_strength=emission_strength, alpha_val=alpha_val, use_water_vcol=use_water_vcol)


def ensure_materials(regen_terrain_splat=False, regen_custom=False):
    mats = {}

    existing_specs = [
        ("WeatheredPlaster", 0.0),
        ("AgedDarkOak", 0.0),
        ("LayeredRoofShingles", 0.0),
        ("MossyCobblestone", 0.0),
        ("RoughTreeBark", 0.0),
        ("ForestFoliage", 0.0),
        ("PineNeedleFoliage", 0.0),
        ("MossyForestStone", 0.0),
        ("ForgedDarkIron", 0.0),
        ("HeraldicStripedCloth", 0.0),
        ("WarmAmberGlow", 3.2),
    ]
    for m_name, em in existing_specs:
        loaded = load_existing_pbr_material(m_name, EXISTING_ENV_TEX_DIR, emission_strength=em)
        if loaded is None:
            raise RuntimeError(f"Missing expected base environment texture set for '{m_name}' in {EXISTING_ENV_TEX_DIR}")
        mats[m_name] = loaded

    res = 1024
    v, u = np.mgrid[0:res, 0:res].astype(np.float32) / float(res)
    zero_met = np.zeros((res, res), dtype=np.float32)

    # 1. AncientDragonBone
    b_grain = spectral_noise(res, 1.4, 8.0, 1.55, 6, 180, 3101)
    b_pores = spectral_noise(res, 1.0, 1.0, 1.35, 25, 320, 3102)
    b_stain = spectral_noise(res, 1.0, 1.0, 2.0, 2, 18, 3103)
    b_moss = np.clip(b_stain - 0.68, 0.0, 1.0) * 2.1
    bv = 0.74 + 0.10 * (b_grain - 0.5) + 0.05 * (b_pores - 0.5) - 0.15 * b_stain
    bone_alb = np.stack([
        bv * 1.04 * (1.0 - b_moss) + 0.22 * b_moss,
        bv * 0.99 * (1.0 - b_moss) + 0.31 * b_moss,
        bv * 0.87 * (1.0 - b_moss) + 0.16 * b_moss,
    ], axis=-1)
    bone_rgh = np.clip(0.66 + 0.16 * b_stain - 0.06 * b_grain, 0.48, 0.88)
    bone_hgt = np.clip(0.52 + 0.28 * (b_grain - 0.5) + 0.18 * (b_pores - 0.5), 0.0, 1.0)
    mats["AncientDragonBone"] = create_sv_pbr_material("AncientDragonBone", bone_alb, zero_met, bone_rgh, bone_hgt, 2.8, force_regen=regen_custom)

    # 2. ArcaneCrystalGlow (Deep moody sapphire crystal with subtle glowing royal-blue veins)
    c_swirl = spectral_noise(512, 1.0, 1.0, 1.75, 3, 48, 3201)
    c_vein = np.clip(1.0 - np.abs(c_swirl - 0.52) * 14.0, 0.0, 1.0)
    c_alb = np.stack([
        0.03 + 0.07 * c_swirl + 0.14 * c_vein,
        0.09 + 0.15 * c_swirl + 0.30 * c_vein,
        0.28 + 0.34 * c_swirl + 0.42 * c_vein,
    ], axis=-1)
    mats["ArcaneCrystalGlow"] = create_sv_pbr_material(
        "ArcaneCrystalGlow", c_alb, np.full((512, 512), 0.15, dtype=np.float32),
        np.full((512, 512), 0.24, dtype=np.float32), c_swirl, normal_strength=1.6, emission_strength=1.6, force_regen=regen_custom
    )

    # 3. VillageWaterSurface (Rich, unmistakable deep sapphire-teal water with crisp directional wave ripples!)
    w_wave1 = np.sin((u * 7.0 + v * 3.0 + 0.35 * spectral_noise(res, 1.0, 1.0, 1.8, 2, 16, 3300)) * 2.0 * np.pi) * 0.5 + 0.5
    w_rip1 = spectral_noise(res, 1.4, 2.8, 1.5, 6, 95, 3301)
    w_rip2 = spectral_noise(res, 2.6, 1.2, 1.4, 14, 180, 3302)
    w_hgt = np.clip(0.32 * w_wave1 + 0.38 * w_rip1 + 0.30 * w_rip2, 0.0, 1.0)
    # Vibrant visible river/lake cerulean-emerald palette (never invisible grey!)
    w_alb = np.stack([
        0.06 + 0.08 * w_hgt,
        0.30 + 0.15 * w_hgt,
        0.42 + 0.16 * w_hgt,
    ], axis=-1)
    w_rgh = np.full((res, res), 0.05, dtype=np.float32)
    w_met = np.full((res, res), 0.12, dtype=np.float32)
    mats["VillageWaterSurface"] = create_sv_pbr_material(
        "VillageWaterSurface", w_alb, w_met, w_rgh, w_hgt,
        normal_strength=3.1, alpha_val=0.91, force_regen=(regen_custom or regen_terrain_splat), use_water_vcol=True
    )

    # 4. WetMudAndPuddle
    m_macro = spectral_noise(res, 1.0, 1.0, 1.85, 3, 28, 3401)
    m_fine = spectral_noise(res, 1.0, 1.0, 1.45, 18, 220, 3402)
    puddle = _smoothstep(0.56, 0.64, m_macro)
    mv = (0.20 + 0.07 * (m_fine - 0.5)) * (1.0 - 0.35 * puddle)
    mud_alb = np.stack([mv * 1.16, mv * 0.94, mv * 0.72], axis=-1)
    mud_rgh = np.clip(0.46 * (1.0 - puddle) + 0.07 * puddle + 0.08 * (1.0 - m_fine) * (1.0 - puddle), 0.05, 0.62)
    mud_hgt = np.clip((0.45 + 0.35 * (m_fine - 0.5)) * (1.0 - puddle) + 0.25 * puddle, 0.0, 1.0)
    mats["WetMudAndPuddle"] = create_sv_pbr_material("WetMudAndPuddle", mud_alb, zero_met, mud_rgh, mud_hgt, 2.4, force_regen=regen_custom)

    # 5. GoldenStrawAndHay (Upgraded multi-tone natural golden wheat/straw texture with crisp ear/stalk detail!)
    st_fib = spectral_noise(res, 1.0, 22.0, 1.30, 12, 300, 3501)
    st_var = spectral_noise(res, 1.6, 3.0, 1.85, 3, 28, 3502)
    st_stripes = 0.5 + 0.5 * np.sin((u * 42.0 + 1.6 * (st_var - 0.5)) * 2.0 * np.pi)
    sv_val = 0.56 + 0.16 * (st_fib - 0.5) + 0.11 * (st_var - 0.5) + 0.06 * (st_stripes - 0.5)
    straw_alb = np.stack([sv_val * 1.14, sv_val * 0.91, sv_val * 0.40], axis=-1)
    straw_rgh = np.clip(0.74 + 0.14 * (1.0 - st_fib) - 0.05 * st_stripes, 0.58, 0.92)
    straw_hgt = np.clip(0.48 + 0.34 * (st_fib - 0.5) + 0.16 * (st_stripes - 0.5), 0.0, 1.0)
    mats["GoldenStrawAndHay"] = create_sv_pbr_material("GoldenStrawAndHay", straw_alb, zero_met, straw_rgh, straw_hgt, 3.1, force_regen=regen_custom)

    # 6. WeatheredCrateBarrelOak (Dedicated rich wood-grain, edge-wear & roughness-varied material for Barrels & Crates!)
    w_fib = spectral_noise(res, 1.1, 26.0, 1.40, 8, 280, 3701)
    w_wob = spectral_noise(res, 1.0, 3.5, 1.95, 2, 18, 3702)
    w_wear = np.clip(spectral_noise(res, 2.0, 2.0, 1.7, 4, 48, 3703) - 0.54, 0.0, 1.0) * 1.85
    w_rings = 0.5 + 0.5 * np.sin((u * 18.0 + w_wob * 2.4) * 2.0 * np.pi)
    wv = 0.27 + 0.10 * w_rings + 0.07 * (w_fib - 0.5) + 0.09 * w_wear
    cb_oak_alb = np.stack([wv * 1.30, wv * 0.90, wv * 0.57], axis=-1)
    cb_oak_rgh = np.clip(0.68 - 0.20 * w_wear + 0.14 * (1.0 - w_rings) + 0.06 * (1.0 - w_fib), 0.38, 0.88)
    cb_oak_hgt = np.clip(0.50 + 0.32 * (w_fib - 0.5) + 0.20 * (w_rings - 0.5), 0.0, 1.0)
    mats["WeatheredCrateBarrelOak"] = create_sv_pbr_material("WeatheredCrateBarrelOak", cb_oak_alb, zero_met, cb_oak_rgh, cb_oak_hgt, 3.0, force_regen=regen_custom)

    # 7. ForgeBrickAndEmber (Kilned dark-red/sooty firebrick & glowing coal bed material for Blacksmith!)
    br_row = np.floor(v * 16.0)
    br_v = (v * 16.0) % 1.0
    br_u = ((u + (br_row % 2.0) * 0.5 / 8.0) * 8.0) % 1.0
    mortar = np.minimum(np.minimum(br_u, 1.0 - br_u) * 18.0, np.minimum(br_v, 1.0 - br_v) * 14.0)
    brick_mask = np.clip(mortar, 0.0, 1.0) ** 0.55
    soot = spectral_noise(res, 1.0, 1.0, 1.85, 3, 32, 3801)
    b_det = spectral_noise(res, 1.0, 1.0, 1.45, 14, 200, 3802)
    br_r = (0.36 + 0.12 * (b_det - 0.5) - 0.14 * soot) * brick_mask + 0.24 * (1.0 - brick_mask)
    br_g = (0.18 + 0.06 * (b_det - 0.5) - 0.08 * soot) * brick_mask + 0.22 * (1.0 - brick_mask)
    br_b = (0.14 + 0.04 * (b_det - 0.5) - 0.06 * soot) * brick_mask + 0.20 * (1.0 - brick_mask)
    br_alb = np.stack([br_r, br_g, br_b], axis=-1)
    br_rgh = np.clip(0.80 + 0.10 * soot + 0.06 * (1.0 - brick_mask), 0.65, 0.95)
    br_hgt = np.clip(0.22 + 0.62 * brick_mask + 0.16 * (b_det - 0.5), 0.0, 1.0)
    mats["KilnedForgeBrick"] = create_sv_pbr_material("KilnedForgeBrick", br_alb, zero_met, br_rgh, br_hgt, 3.2, force_regen=regen_custom)

    # 8. StarterVillageTerrainSplat (2048x2048 Organic Blended Dirt Paths, Gravel Variation, Zero Artificial Squares!)
    if not regen_terrain_splat and "StarterVillageTerrainSplat" in bpy.data.materials:
        mats["StarterVillageTerrainSplat"] = bpy.data.materials["StarterVillageTerrainSplat"]
    else:
        tres = 2048
        tv, tu = np.mgrid[0:tres, 0:tres].astype(np.float32) / float(tres)
        wx = (tu - 0.5) * TERRAIN_SIZE
        wy = (tv - 0.5) * TERRAIN_SIZE

        macro_n = spectral_noise(tres, 1.0, 1.0, 1.85, 3, 56, 3601)
        med_n = spectral_noise(tres, 1.0, 1.0, 1.60, 10, 140, 3604)
        micro_n = spectral_noise(tres, 1.0, 1.0, 1.40, 24, 420, 3602)
        pebble_n = spectral_noise(tres, 1.0, 1.0, 1.15, 130, 760, 3603)

        zz = eval_terrain_height_grid(wx, wy)
        d_road = eval_road_distance_grid(wx, wy)
        w_mud = eval_mud_weight_grid(wx, wy)

        # Rich natural terrain layers
        forest_grass = np.stack([
            0.15 + 0.08 * macro_n + 0.04 * (micro_n - 0.5),
            0.27 + 0.10 * macro_n + 0.05 * (micro_n - 0.5),
            0.11 + 0.04 * macro_n,
        ], axis=-1)
        meadow_turf = np.stack([
            0.25 + 0.09 * macro_n + 0.04 * (med_n - 0.5),
            0.34 + 0.09 * macro_n + 0.05 * (micro_n - 0.5),
            0.16 + 0.04 * macro_n,
        ], axis=-1)
        # Multi-tone organic beaten dirt with gravel/pebble flecks & worn center track!
        pebble_fleck = np.clip(pebble_n - 0.66, 0.0, 1.0) * 1.8
        beaten_dirt = np.stack([
            0.43 + 0.09 * (macro_n - 0.5) + 0.06 * (med_n - 0.5) + 0.08 * pebble_fleck,
            0.34 + 0.07 * (macro_n - 0.5) + 0.05 * (med_n - 0.5) + 0.07 * pebble_fleck,
            0.23 + 0.05 * (macro_n - 0.5) + 0.04 * (med_n - 0.5) + 0.07 * pebble_fleck,
        ], axis=-1)
        worn_track_gravel = np.stack([
            0.49 + 0.08 * (med_n - 0.5) + 0.10 * (pebble_n - 0.5),
            0.41 + 0.07 * (med_n - 0.5) + 0.09 * (pebble_n - 0.5),
            0.30 + 0.06 * (med_n - 0.5) + 0.08 * (pebble_n - 0.5),
        ], axis=-1)
        plowed_soil = np.stack([
            0.20 + 0.05 * (micro_n - 0.5),
            0.15 + 0.04 * (micro_n - 0.5),
            0.10 + 0.03 * (micro_n - 0.5),
        ], axis=-1)
        wet_bank_sand_mud = np.stack([
            0.30 + 0.07 * (macro_n - 0.5) + 0.05 * pebble_fleck,
            0.25 + 0.06 * (macro_n - 0.5) + 0.04 * pebble_fleck,
            0.19 + 0.05 * (macro_n - 0.5) + 0.04 * pebble_fleck,
        ], axis=-1)
        cliff_rock = np.stack([
            0.39 + 0.12 * (pebble_n - 0.5) + 0.06 * (med_n - 0.5),
            0.38 + 0.11 * (pebble_n - 0.5) + 0.06 * (med_n - 0.5),
            0.34 + 0.10 * (pebble_n - 0.5) + 0.05 * (med_n - 0.5),
        ], axis=-1)

        r_village = np.sqrt((wx * 0.85) ** 2 + (wy * 0.90) ** 2)
        w_meadow = 1.0 - _smoothstep(44.0, 68.0, r_village)

        dz_dx = (np.roll(zz, -1, axis=1) - np.roll(zz, 1, axis=1)) * (tres / (2.0 * TERRAIN_SIZE))
        dz_dy = (np.roll(zz, -1, axis=0) - np.roll(zz, 1, axis=0)) * (tres / (2.0 * TERRAIN_SIZE))
        slope = np.sqrt(dz_dx * dz_dx + dz_dy * dz_dy)
        w_cliff = _smoothstep(0.42, 0.92, slope)

        # Expanded Training Polygon packed dirt (Melee East + Archery West)
        tz_dx = np.maximum(np.abs(wx - (-49.0)) - 13.8, 0.0)
        tz_dy = np.maximum(np.abs(wy - (-12.2)) - 9.2, 0.0)
        w_train = 1.0 - _smoothstep(0.0, 3.8, np.sqrt(tz_dx * tz_dx + tz_dy * tz_dy))

        # Expanded East Farm plowed dark-loam plots
        p1 = 1.0 - _smoothstep(0.0, 1.8, np.hypot(np.maximum(np.abs(wx - 46.5) - 7.5, 0.0), np.maximum(np.abs(wy - 5.2) - 5.2, 0.0)))
        p2 = 1.0 - _smoothstep(0.0, 1.8, np.hypot(np.maximum(np.abs(wx - 47.0) - 7.2, 0.0), np.maximum(np.abs(wy - (-8.8)) - 5.0, 0.0)))
        w_plowed = np.maximum(p1, p2)

        # Organic soft-feathered beaten-dirt roads & open central crossroads (NO rigid geometric circles or square tiles!)
        edge_noise = 0.95 * (macro_n - 0.5) + 0.65 * (med_n - 0.5)
        d_cross = np.sqrt(((wx - 2.0) * 0.92) ** 2 + ((wy - 3.0) * 0.96) ** 2)
        w_crossroads = 1.0 - _smoothstep(11.8 + edge_noise * 2.6, 16.5 + edge_noise * 3.0, d_cross)
        w_road_outer = 1.0 - _smoothstep(1.95 + edge_noise * 0.95, 4.35 + edge_noise * 1.15, d_road)
        w_road = np.maximum(w_road_outer, w_crossroads)
        # Subtle gravelly center wheel/foot rut variations inside paths
        w_rut = (1.0 - _smoothstep(0.4 + 0.4 * med_n, 1.7 + 0.6 * macro_n, np.abs(d_road - 0.85))) * w_road_outer

        # Wet river/lake sandy-muddy shoreline & riverbed
        w_shore = 1.0 - _smoothstep(WATER_LEVEL - 0.10, WATER_LEVEL + 1.45 + 0.6 * (med_n - 0.5), zz)
        w_mud_total = np.clip(np.maximum(w_shore, w_mud * (0.52 + 0.48 * macro_n)), 0.0, 1.0)

        alb = forest_grass * (1.0 - w_meadow[:, :, None]) + meadow_turf * w_meadow[:, :, None]
        alb = alb * (1.0 - w_cliff[:, :, None]) + cliff_rock * w_cliff[:, :, None]
        alb = alb * (1.0 - w_train[:, :, None] * 0.88) + beaten_dirt * (w_train[:, :, None] * 0.88)
        alb = alb * (1.0 - w_road[:, :, None]) + beaten_dirt * w_road[:, :, None]
        alb = alb * (1.0 - w_rut[:, :, None] * 0.55) + worn_track_gravel * (w_rut[:, :, None] * 0.55)
        alb = alb * (1.0 - w_plowed[:, :, None]) + plowed_soil * w_plowed[:, :, None]
        alb = alb * (1.0 - w_mud_total[:, :, None] * 0.85) + wet_bank_sand_mud * (w_mud_total[:, :, None] * 0.85)

        hgt = np.clip(0.46 + 0.22 * (micro_n - 0.5) + 0.18 * w_road * (pebble_n - 0.5) - 0.08 * w_road, 0.0, 1.0)
        rgh = np.clip(0.88 - 0.06 * w_road - 0.36 * w_mud_total + 0.05 * (1.0 - micro_n), 0.32, 0.96)
        mats["StarterVillageTerrainSplat"] = create_sv_pbr_material(
            "StarterVillageTerrainSplat", alb, np.zeros((tres, tres), dtype=np.float32),
            rgh, hgt, normal_strength=3.0, force_regen=True
        )

    return mats


# ---------------------------------------------------------------------------
# PREVIEW LIGHTING & RENDER HELPER
# ---------------------------------------------------------------------------
def ensure_golden_hour_world_and_preview_lights():
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("GoldenHourWorld")
    wnt = get_world_node_tree(scene.world)
    bg = wnt.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0.34, 0.30, 0.26, 1.0)
        bg.inputs[1].default_value = 1.35

    coll_props = ensure_collection(COLL_PROPS)
    sun_o = bpy.data.objects.get("GoldenHour_Sun")
    if sun_o is None:
        sun_d = bpy.data.lights.new("GoldenHour_Sun", type="SUN")
        sun_o = bpy.data.objects.new("GoldenHour_Sun", sun_d)
        coll_props.objects.link(sun_o)
    sun_o.data.energy = 7.4
    sun_o.data.color = (1.00, 0.89, 0.71)
    sun_o.data.angle = math.radians(2.2)
    sun_o.location = (-55.0, -65.0, 68.0)
    sun_o.rotation_euler = tuple(math.radians(a) for a in (46.0, -16.0, -34.0))

    sky_o = bpy.data.objects.get("Hemisphere_SkyFill")
    if sky_o is None:
        sky_d = bpy.data.lights.new("Hemisphere_SkyFill", type="SUN")
        sky_o = bpy.data.objects.new("Hemisphere_SkyFill", sky_d)
        coll_props.objects.link(sky_o)
    sky_o.data.energy = 1.45
    sky_o.data.color = (0.78, 0.88, 1.00)
    if hasattr(sky_o.data, "use_shadow"):
        sky_o.data.use_shadow = False
    sky_o.location = (35.0, 40.0, 55.0)
    sky_o.rotation_euler = tuple(math.radians(a) for a in (-35.0, 20.0, 140.0))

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


def render_checkpoint_preview(cam_name, cam_loc, cam_target, out_filename, lens=26.0):
    scene = bpy.context.scene
    coll_props = ensure_collection(COLL_PROPS)
    cam_obj = bpy.data.objects.get(cam_name)
    if cam_obj is None:
        cd = bpy.data.cameras.new(cam_name)
        cd.clip_end = 900.0
        cam_obj = bpy.data.objects.new(cam_name, cd)
        coll_props.objects.link(cam_obj)
    cam_obj.data.lens = lens
    cam_obj.location = Vector(cam_loc)
    cam_obj.rotation_euler = (Vector(cam_target) - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler()

    scene.camera = cam_obj
    out_path = os.path.join(RENDER_DIR, out_filename)
    scene.render.filepath = out_path
    try:
        bpy.ops.render.render(write_still=True)
    except Exception as exc:
        print(f"  [Info] EEVEE fallback to Cycles ({exc})")
        import addon_utils
        addon_utils.enable("cycles")
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 16
        bpy.ops.render.render(write_still=True)
        scene.render.engine = "BLENDER_EEVEE"
    print(f"  -> Checkpoint preview rendered: {out_path}")
    return out_path


def save_checkpoint_blend():
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    try:
        bpy.ops.file.make_paths_relative()
        bpy.ops.wm.save_mainfile()
    except Exception:
        bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"  -> Saved checkpoint .blend: {BLEND_PATH}")
