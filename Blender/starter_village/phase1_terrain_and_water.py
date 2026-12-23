#!/usr/bin/env python3
"""
phase1_terrain_and_water.py (Phase A Overhaul)
==============================================
Populates `01_Terrain_and_Water`:
  1. Expanded 280m x 280m StarterVillage_Terrain (~1.8x larger village footprint,
     320x320 high-res quads = 102,400 quads, organic SW Lake coastline with coves
     and rocky headlands, sealed West/NW & East cliff escarpments, expanded Training
     Polygon & Farm terraces, and natural feathered beaten-dirt roads with ZERO
     square stone tiles!).
  2. StarterVillage_Water_LakeAndRiver at Z = -1.45m with baked `WaterData` vertex
     colors (R = shoreline & obstacle foam ring, G = shallow-to-deep water depth
     gradient) so both Blender and Unity's StylizedWaterURP shader render vivid
     emerald-to-sapphire water with crisp white shoreline & bridge/piling foam!
  3. Subtle Irregular Partially-Buried Natural Fieldstones (organic sculpted stones
     sunk 85% into road shoulders — zero square blocks!).
"""

import math
import os
import sys
import bpy
import bmesh
import numpy as np
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import sv_common as sv


def reset_clean_v2_scene_for_expanded_scale():
    """
    Because Phase A expands the entire village scale by ~1.8x (from 180m to 280m) and
    eliminates the central well & lakeside tent, clear old V1 objects across collections
    so no tiny unscaled V1 objects remain stranded in the middle of the new roads/rivers!
    """
    if os.path.exists(sv.BLEND_PATH):
        bpy.ops.wm.open_mainfile(filepath=sv.BLEND_PATH)
    sv.ensure_all_phase_collections()
    for cname in sv.ALL_PHASE_COLLECTIONS:
        sv.clear_only_collection(cname)


def build_sculpted_terrain(coll, mats):
    print("[Phase A / 01_Terrain] Sculpting 280m x 280m StarterVillage_Terrain (320x320 grid -> 102,400 smooth quads)...")
    grid_n = 320
    lin = np.linspace(-sv.TERRAIN_HALF, sv.TERRAIN_HALF, grid_n + 1, dtype=np.float32)
    xx, yy = np.meshgrid(lin, lin)
    zz = sv.eval_terrain_height_grid(xx, yy)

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
            for lp, uv in zip(f.loops, ((u0, v0), (u1, v0), (u1, v1), (u0, v1))):
                lp[uv_layer].uv = uv

    terrain = sv.new_mesh_object("StarterVillage_Terrain", bm, mat=mats["StarterVillageTerrainSplat"], coll=coll)
    sv.activate_only(terrain)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return terrain


def build_water_surfaces_with_foam_and_depth(coll, mats):
    """
    Build high-resolution subdivided water surface mesh at Z = -1.45m with baked
    vertex colors (`WaterData`: R = shoreline & obstacle foam, G = normalized depth,
    B = river flow hint) so water is unmistakably visible, rich, and foamy along shores!
    """
    print("[Phase A / 01_Water] Building vivid Lake & River Water Mesh with Shoreline & Obstacle Foam...")
    grid_n = 240  # ~1.16m vertex spacing for smooth organic shoreline foam contours!
    lin = np.linspace(-sv.TERRAIN_HALF, sv.TERRAIN_HALF, grid_n + 1, dtype=np.float32)
    xx, yy = np.meshgrid(lin, lin)
    terr_z = sv.eval_terrain_height_grid(xx, yy)

    # Tight localized splash/foam rings only around heavy stone piers/waterwheel (NO white rings around wooden dock pilings!)
    foam_obstacles = [
        (29.5, 35.5, 1.8),     # NE Arched Bridge stone piers
        (-9.4, -42.0, 2.2),    # Watermill paddle wheel splash zone
    ]

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("WaterData")
    v_map = {}
    v_color_cache = {}

    def get_vert_and_col(ix, iy):
        key = (ix, iy)
        if key not in v_map:
            wx = float(xx[iy, ix])
            wy = float(yy[iy, ix])
            tz = float(terr_z[iy, ix])
            wz = sv.WATER_LEVEL + 0.025 * math.sin(wx * 0.35 + wy * 0.28)
            v_map[key] = bm.verts.new((wx, wy, wz))

            # Water depth below WATER_LEVEL (0 at shoreline, 1 at >= 2.3m deep)
            depth = max(0.0, sv.WATER_LEVEL - tz)
            depth_norm = min(1.0, depth / 2.25)

            # Soft, organic broken shoreline foam band (capped & modulated so zero harsh white outline!)
            foam_noise = 0.5 + 0.5 * math.sin(wx * 0.55 - wy * 0.48) * math.cos(wx * 0.27 + wy * 0.61)
            shore_foam = (max(0.0, 1.0 - depth / (0.45 + 0.28 * foam_noise)) ** 1.6) * (0.45 + 0.35 * foam_noise)

            obs_foam = 0.0
            for ox, oy, orad in foam_obstacles:
                d_obs = math.hypot(wx - ox, wy - oy)
                if d_obs < orad:
                    obs_foam = max(obs_foam, (1.0 - d_obs / orad) ** 1.8 * 0.62)

            foam_r = min(0.78, max(shore_foam, obs_foam))
            # River vs Lake open-water flow hint in Blue channel (1.0 = river, 0.25 = lake; >0 distinguishes open water from 0.0 puddles!)
            is_river = 1.0 if wy > -12.0 else 0.25
            v_color_cache[key] = (foam_r, depth_norm, is_river, 1.0)

        return v_map[key], v_color_cache[key]

    uv_tile = 11.0
    for iy in range(grid_n):
        for ix in range(grid_n):
            min_corner = min(
                float(terr_z[iy, ix]),
                float(terr_z[iy, ix + 1]),
                float(terr_z[iy + 1, ix + 1]),
                float(terr_z[iy + 1, ix]),
            )
            # Extend 0.55m under the sloped shoreline terrain so zero water-to-bank seam ever appears!
            if min_corner > sv.WATER_LEVEL + 0.55:
                continue

            v00, c00 = get_vert_and_col(ix, iy)
            v10, c10 = get_vert_and_col(ix + 1, iy)
            v11, c11 = get_vert_and_col(ix + 1, iy + 1)
            v01, c01 = get_vert_and_col(ix, iy + 1)
            f = bm.faces.new((v00, v10, v11, v01))
            for lp, vtx, vcol in zip(f.loops, (v00, v10, v11, v01), (c00, c10, c11, c01)):
                lp[uv_layer].uv = (vtx.co.x / uv_tile, vtx.co.y / uv_tile)
                lp[col_layer] = vcol

    water = sv.new_mesh_object("StarterVillage_Water_LakeAndRiver", bm, mat=mats["VillageWaterSurface"], coll=coll)
    sv.activate_only(water)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return water


def build_natural_buried_road_pebbles(coll, mats):
    """
    Optional subtle organic detail: ~26 irregularly sculpted rounded natural fieldstones
    buried 85% into road edges (protruding only 2-3cm, NEVER square tiles or grids!).
    """
    print("[Phase A / 01_Paths] Embedding sparse irregular natural fieldstones along dirt road shoulders...")
    m_stone = mats["MossyForestStone"]
    rng = np.random.default_rng(119)
    parts = []

    road_edge_spots = [
        (-8.5, 14.5), (-18.5, 27.5), (-29.5, 36.5),
        (5.5, 24.5), (17.5, 29.5),
        (-15.5, 2.5), (-26.5, 1.5),
        (19.5, 1.8), (30.5, -0.4),
        (-0.5, -14.5), (-6.5, -27.5), (-20.5, -37.2),
        (8.5, -25.5), (19.5, -34.0),
    ]
    for idx, (bx, by) in enumerate(road_edge_spots):
        for j in range(2):
            ox = bx + float(rng.uniform(-2.2, 2.2))
            oy = by + float(rng.uniform(-2.2, 2.2))
            oz = sv.sample_height(ox, oy)
            if oz < sv.WATER_LEVEL + 0.6:
                continue
            bm = bmesh.new()
            bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
            rx = float(rng.uniform(0.28, 0.52))
            ry = float(rng.uniform(0.22, 0.44))
            rz = float(rng.uniform(0.12, 0.18))
            rot_z = float(rng.uniform(0.0, math.pi * 2.0))
            cs, sn = math.cos(rot_z), math.sin(rot_z)
            for v in bm.verts:
                wob = 1.0 + 0.16 * math.sin(v.co.x * 3.5 + idx) * math.cos(v.co.y * 3.2 + j)
                lx = v.co.x * rx * wob
                ly = v.co.y * ry * wob
                lz = v.co.z * rz * wob
                v.co = Vector((ox + lx * cs - ly * sn, oy + lx * sn + ly * cs, oz + lz - rz * 0.72))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            parts.append(sv.new_mesh_object(f"EmbeddedRoadStone_{idx}_{j}", bm, mat=m_stone))

    return sv.finalize_asset(
        "Village_Natural_Embedded_RoadStones",
        parts,
        coll=coll,
        world_loc=(0.0, 0.0, 0.0),
        ground_to_zero=False,
    )


def build_sealed_perimeter_cliff_boulders(coll, mats):
    """
    Natural, deeply-rooted 3D perimeter rock outcrops (ZERO flat-sliced bottoms, ZERO rocks
    stranded in the NE river channel, and ZERO artificial mountain behind the Training Zone!).
    Seals the SW Lake palisade-to-water junction, accents the West Palisade & Mage Hill flank,
    and anchors the dry South-East bluff behind the NE Arched BridgeGate.
    """
    print("[Phase A / 01_Perimeter] Sculpting deep-rooted natural perimeter boulders (zero flat cuts!)...")
    m_rock = mats["MossyForestStone"]
    rng = np.random.default_rng(144)
    parts = []

    # 1. SW Lake Shore & Palisade-to-Water Seal Outcrops (natural low-to-medium coastal rocks plunging deep into lake bed!)
    lake_seal_rocks = [
        (-48.8, -44.2, 2.3, 1.9, 1.85),
        (-50.8, -46.2, 2.6, 2.2, 2.05),
        (-53.2, -47.8, 2.5, 2.0, 1.75),
        (-58.5, -46.5, 2.4, 1.9, 1.55),
        (-67.0, -49.2, 2.9, 2.3, 1.85),
        (-76.5, -53.5, 3.2, 2.5, 2.05),
        (-36.8, -41.8, 1.8, 1.5, 1.15),
        (-23.5, -41.8, 1.6, 1.3, 0.95),
        (-6.2, -42.8, 2.6, 2.2, 2.25),   # Seals gap between Watermill wheel & South Palisade!
        (-3.2, -43.2, 2.4, 2.0, 2.15),
    ]

    # 2. Natural Forest Rock Outcrops nestled along the West Palisade & locking into Mage Hill's cliffs (NO giant mountain wall!)
    west_seal_rocks = [
        (-55.2, -37.2, 2.0, 1.6, 1.45),
        (-62.2, -28.0, 2.2, 1.8, 1.65),
        (-67.5, -19.5, 2.3, 1.8, 1.70),
        (-67.8, -8.5, 2.1, 1.7, 1.55),
        (-67.2, 0.8, 2.5, 2.0, 2.15),
        (-65.8, 6.2, 2.8, 2.3, 2.75),    # Locks West Palisade cleanly into Mage Hill South-West cliff!
        (-72.5, 24.0, 3.6, 2.9, 4.20),   # Rear NW cliff behind Mage Tower into NW River Gorge
        (-67.5, 35.0, 3.8, 3.0, 4.40),
        (-60.0, 43.5, 3.7, 3.0, 4.20),
        (-52.5, 48.0, 3.4, 2.8, 3.80),
    ]

    # 3. Dry-Land NE Bluff Outcrops strictly SOUTH of the NE River bank (ZERO rocks inside the river channel!)
    ne_seal_rocks = [
        (33.0, 24.2, 2.3, 1.9, 1.95),
        (41.5, 22.8, 2.7, 2.2, 2.35),
        (49.5, 19.5, 2.9, 2.3, 2.50),
    ]

    all_rocks = lake_seal_rocks + west_seal_rocks + ne_seal_rocks
    for idx, (cx, cy, rx, ry, rz) in enumerate(all_rocks):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
        planes = []
        for _ in range(7):
            nv = Vector(rng.normal(0.0, 1.0, size=3)).normalized()
            if abs(nv.z) > 0.72:
                nv.z *= 0.45
                nv.normalize()
            planes.append((nv, float(rng.uniform(0.74, 0.92))))
        rot_z = float(rng.uniform(0.0, math.pi * 2.0))
        cs, sn = math.cos(rot_z), math.sin(rot_z)
        center_gz = sv.sample_height(cx, cy)

        for v in bm.verts:
            p = Vector(v.co)
            for nv, dv in planes:
                pr = p.dot(nv)
                if pr > dv:
                    p -= nv * ((pr - dv) * 0.45)
            crag = 1.0 + 0.12 * math.sin(p.x * 3.8 + idx) * math.cos(p.y * 3.5) * math.cos(p.z * 2.6 - idx * 0.5)
            root_taper = 1.0 - 0.16 * max(0.0, -p.z)
            lx = p.x * rx * crag * root_taper
            ly = p.y * ry * crag * root_taper
            wx = cx + lx * cs - ly * sn
            wy = cy + lx * sn + ly * cs
            local_gz = sv.sample_height(wx, wy)
            clamped_delta = max(-1.1, min(1.1, local_gz - center_gz))
            # Keep coastal/shoreline boulders proud of WATER_LEVEL so none skim water as thin hollow slivers
            effective_center_z = max(center_gz, sv.WATER_LEVEL - 0.65)
            base_z = effective_center_z + 0.35 * clamped_delta - 0.12
            deep_floor = min(local_gz, center_gz, sv.WATER_LEVEL - 1.80) - 1.50
            upper_h = rz * crag
            lower_h = max(rz * 1.45, (base_z - deep_floor))
            t_low = max(0.0, min(1.0, -p.z * 1.5))
            eff_h = upper_h * (1.0 - t_low) + lower_h * t_low
            wz = base_z + p.z * eff_h
            v.co = Vector((wx, wy, wz))

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        robj = sv.new_mesh_object(f"PerimeterCliffRock_{idx}", bm, mat=m_rock)
        sv.add_modifiers(robj, bevel_width=0.04, bevel_segs=1, weighted_normal=True)
        parts.append(robj)

    return sv.finalize_asset(
        "StarterVillage_Perimeter_CliffRocks",
        parts,
        coll=coll,
        world_loc=(0.0, 0.0, 0.0),
        ground_to_zero=False,
    )


def main():
    print("=" * 76)
    print("PHASE A: EXPANDING VILLAGE 1.8x, ORGANIC LAKE, SEALED PERIMETER, ROADS & WATER")
    print("=" * 76)
    reset_clean_v2_scene_for_expanded_scale()

    coll = sv.clear_only_collection(sv.COLL_TERRAIN)
    mats = sv.ensure_materials(regen_terrain_splat=True, regen_custom=True)

    build_sculpted_terrain(coll, mats)
    build_water_surfaces_with_foam_and_depth(coll, mats)
    build_natural_buried_road_pebbles(coll, mats)
    build_sealed_perimeter_cliff_boulders(coll, mats)

    sv.ensure_golden_hour_world_and_preview_lights()
    sv.save_checkpoint_blend()
    sv.render_checkpoint_preview(
        "Cam_PhaseA_Aerial",
        cam_loc=(-10.0, -125.0, 92.0),
        cam_target=(-8.0, 10.0, 1.0),
        out_filename="PhaseA_Expanded_Terrain_Water_Roads.png",
        lens=24.0,
    )
    print("[Phase A] Terrain, Organic Lake, Sealed Cliffs, Natural Dirt Roads & Water COMPLETE!")


if __name__ == "__main__":
    main()
