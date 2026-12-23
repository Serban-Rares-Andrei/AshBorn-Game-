#!/usr/bin/env python3
"""
phase5_foliage_rocks_mud.py (Phase C Overhaul — Expanded 280m Forest, Organic Lake Shore & Mud)
===============================================================================================
Populates `05_Foliage_Rocks_Mud` on the expanded 280m x 280m Starter Village:
  - 165 sculpted Oak & Pine Trees framing the outer dark forest, northern monster bank,
    East hills, and Mage Hill rim.
  - Rich organic Lakeside Vegetation along the entire curved SW Lake shore (dense bushes,
    78 cattail/reed clusters in shallow coves, varied shoreline boulders, and grass tufts —
    completely breaking up any geometric bank lines!).
  - Terrain-conforming Mud Patches & Glossy Rainwater Puddles at key wet approaches.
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


BUILDING_EXCLUSIONS = [
    (-42.0, 58.0, 21.0),   # Winged Dragon Skeleton Bridge
    (-60.8, 22.2, 7.2),    # Mage Tower
    (-38.5, 5.5, 8.5),     # Grand Mage Hill Staircase
    (-49.0, -12.5, 16.5),  # Expanded 30m x 24m Training Polygon
    (-3.0, 36.5, 8.2),     # Blacksmith Forge
    (29.5, 35.5, 7.8),     # NE Arched BridgeGate
    (-13.5, -40.5, 7.2),   # Watermill House
    (-30.5, -47.5, 6.8),   # Lakeside Wooden Dock
    (27.5, -42.0, 5.8),    # SE Guard Watchtower
    (38.5, 13.0, 5.2),     # Farm Barn
    (46.5, 5.2, 9.2),      # Farm North Wheat Plot
    (47.0, -8.8, 9.0),     # Farm South Crop Plot
    (2.0, 3.0, 9.5),       # Open Central Crossroads (NO well!)
    # 9 Village Houses
    (-18.5, 11.5, 6.2),
    (-12.8, -17.5, 6.2),
    (10.5, 18.2, 5.6),
    (20.5, -10.5, 6.0),
    (22.8, 18.5, 5.4),
    (10.2, -33.5, 5.6),
    (-25.8, -26.5, 5.4),
    (-26.5, 23.8, 5.4),
    (26.2, 8.8, 5.4),
]


def is_clear_for_foliage(x, y, min_road_d=4.4, extra_bldg_pad=0.0):
    if sv.sample_road_distance(x, y) < min_road_d:
        return False
    for bx, by, brad in BUILDING_EXCLUSIONS:
        if math.hypot(x - bx, y - by) < (brad + extra_bldg_pad):
            return False
    return True


def _make_template_mesh(name, parts):
    for p in parts:
        sv.apply_all_modifiers_and_transforms(p)
        sv.uv_smart_project(p, island_margin=0.012)
    if len(parts) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for p in parts:
            p.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        joined = bpy.context.active_object
    else:
        joined = parts[0]
        sv.activate_only(joined)

    tri = joined.modifiers.new("CleanNgons", "TRIANGULATE")
    tri.min_vertices = 5
    sv.activate_only(joined)
    bpy.ops.object.modifier_apply(modifier=tri.name)
    sv.shade_smooth_safe(joined)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mesh_data = joined.data
    mesh_data.name = f"{name}_SharedMesh"
    bpy.data.objects.remove(joined, do_unlink=True)
    return mesh_data


def _spawn_mesh_instance(inst_name, mesh_data, coll, loc, rot_rad=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.0)):
    obj = bpy.data.objects.new(inst_name, mesh_data)
    obj.location = Vector(loc)
    obj.rotation_euler = rot_rad
    obj.scale = Vector(scale)
    coll.objects.link(obj)
    return obj


def build_tree_and_foliage_templates(mats):
    m_bark = mats["RoughTreeBark"]
    m_leaf = mats["ForestFoliage"]
    m_pine = mats["PineNeedleFoliage"]
    m_oak = mats["AgedDarkOak"]
    templates = {}

    def make_oak(t_name, height, twist, lean_xy, limbs, clumps, seed_b):
        pts_list = []
        th = height * 0.56
        lx, ly = lean_xy
        t_pts = [(0, 0, -0.45), (lx * 0.15, ly * 0.15, th * 0.22), (lx * 0.48, ly * 0.42, th * 0.52), (lx * 0.82, ly * 0.78, th * 0.80), (lx, ly, th)]
        rb = height * 0.048
        trunk = sv.loft_curve_tube(f"{t_name}_Tr", t_pts, [rb * 1.18, rb * 0.86, rb * 0.72, rb * 0.58, rb * 0.44], segs=11, root_flare=0.62, root_lobes=6, twist=twist, mat=m_bark)
        sv.add_modifiers(trunk, subsurf=1)
        pts_list.append(trunk)
        for bi, (st, exyz, rm) in enumerate(limbs):
            sx, sy, sz = lx * st, ly * st, th * st
            ex, ey, ez = exyz
            mx, my, mz = (sx + ex) * 0.5 + 0.24 * math.sin(bi * 2.1), (sy + ey) * 0.5 + 0.24 * math.cos(bi * 1.7), (sz + ez) * 0.5 + 0.35
            pts_list.append(sv.loft_curve_tube(f"{t_name}_Lb_{bi}", [(sx, sy, sz), (mx, my, mz), (ex, ey, ez)], [rb * rm, rb * rm * 0.62, rb * rm * 0.22], segs=8, twist=0.8, mat=m_bark))
        for ci, (cx, cy, cz, rxy, rz) in enumerate(clumps):
            pts_list.append(sv.build_organic_foliage_clump(f"{t_name}_Cp_{ci}", (cx, cy, cz), rxy, rz, seed_b + ci * 13, m_leaf))
        return _make_template_mesh(t_name, pts_list)

    templates["Oak_Large"] = make_oak(
        "SV_Tree_Oak_Large", 12.2, 1.5, (0.26, -0.18),
        [(0.68, (-2.7, -1.8, 7.4), 0.45), (0.72, (2.8, -1.5, 7.7), 0.43), (0.78, (1.8, 2.6, 8.0), 0.41), (0.82, (-2.1, 2.3, 8.2), 0.39), (0.95, (0.2, 0.1, 9.6), 0.36)],
        [(-2.9, -1.9, 7.6, 2.2, 1.35), (2.9, -1.6, 7.9, 2.2, 1.35), (1.9, 2.7, 8.2, 2.3, 1.4), (-2.2, 2.4, 8.3, 2.2, 1.35), (-0.1, 0.1, 9.8, 2.7, 1.6), (1.4, 0.8, 9.3, 2.1, 1.3), (-1.4, -0.6, 9.2, 2.1, 1.3), (0.0, 0.1, 10.9, 2.0, 1.25)],
        900,
    )
    templates["Oak_Twisted"] = make_oak(
        "SV_Tree_Oak_Twisted", 9.4, 2.8, (-0.65, 0.42),
        [(0.58, (-2.4, 1.0, 5.5), 0.47), (0.68, (2.3, -1.4, 6.0), 0.44), (0.80, (-0.9, -2.2, 6.4), 0.39), (0.94, (1.1, 1.7, 7.2), 0.36)],
        [(-2.5, 1.1, 5.8, 2.0, 1.22), (2.4, -1.5, 6.2, 2.0, 1.25), (-1.0, -2.3, 6.6, 1.9, 1.16), (1.2, 1.8, 7.4, 2.0, 1.22), (-0.2, 0.1, 7.9, 2.3, 1.40)],
        960,
    )

    p_parts = [sv.loft_curve_tube("SV_Pine_Tr", [(0, 0, -0.45), (0.08, -0.05, 3.0), (0.15, 0.04, 6.5), (0.09, 0.07, 10.0), (0.03, 0.02, 13.2)], [0.48, 0.36, 0.25, 0.15, 0.03], segs=10, root_flare=0.55, twist=1.0, mat=m_bark)]
    rng = np.random.default_rng(1010)
    for tier in range(11):
        tf = tier / 10.0
        tz = 2.20 + tf * 10.30
        blen = (3.35 * ((1.0 - tf * 0.82) ** 0.92)) * float(rng.uniform(0.92, 1.08))
        nb = 7 if tier < 5 else (6 if tier < 9 else 5)
        for bi in range(nb):
            ang = tier * 0.74 + (2.0 * math.pi * bi) / nb + float(rng.uniform(-0.18, 0.18))
            dx, dy = math.cos(ang), math.sin(ang)
            li = blen * float(rng.uniform(0.85, 1.14))
            dr = (1.18 - tf * 0.66) * float(rng.uniform(0.88, 1.12))
            perp = (-dy, dx, 0.0)
            wm, hm = li * 0.45, 0.42 * (1.0 - tf * 0.45)
            p_parts.append(sv.loft_stations(f"SV_PB_{tier}_{bi}", [
                {"center": (0, 0, tz + 0.14), "u_axis": perp, "v_axis": (0, 0, 1), "ru": wm * 0.38, "rv": hm * 0.75},
                {"center": (dx * li * 0.48, dy * li * 0.48, tz - dr * 0.36), "u_axis": perp, "v_axis": (0, 0, 1), "ru": wm, "rv": hm},
                {"center": (dx * li * 0.84, dy * li * 0.84, tz - dr * 0.82), "u_axis": perp, "v_axis": (0, 0, 1), "ru": wm * 0.74, "rv": hm * 0.66},
                {"center": (dx * li * 1.05, dy * li * 1.05, tz - dr * 1.05), "u_axis": perp, "v_axis": (0, 0, 1), "ru": wm * 0.15, "rv": hm * 0.16},
            ], segs=7, mat=m_pine))
    p_parts.append(sv.loft_stations("SV_PTip", [
        {"center": (0.03, 0.02, 12.3), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.52, "rv": 0.52},
        {"center": (0.03, 0.02, 13.6), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.05, "rv": 0.05},
    ], segs=7, mat=m_pine))
    templates["Pine_Tall"] = _make_template_mesh("SV_Tree_Pine_Tall", p_parts)

    for b_idx, (rxy, rz, sd) in enumerate(((1.28, 0.90, 501), (0.94, 0.74, 523))):
        bp = [
            sv.build_organic_foliage_clump(f"Bush_{b_idx}_A", (0.0, 0.0, rz * 0.62), rxy, rz, sd, m_leaf),
            sv.build_organic_foliage_clump(f"Bush_{b_idx}_B", (rxy * 0.52, rxy * 0.25, rz * 0.48), rxy * 0.74, rz * 0.78, sd + 5, m_leaf),
            sv.build_organic_foliage_clump(f"Bush_{b_idx}_C", (-rxy * 0.46, -rxy * 0.28, rz * 0.50), rxy * 0.70, rz * 0.74, sd + 11, m_leaf),
        ]
        templates[f"Bush_{b_idx}"] = _make_template_mesh(f"SV_Bush_{b_idx}", bp)

    reed_parts = []
    rng_r = np.random.default_rng(555)
    for ri in range(13):
        rx, ry = float(rng_r.uniform(-0.65, 0.65)), float(rng_r.uniform(-0.65, 0.65))
        rh = float(rng_r.uniform(1.35, 2.05))
        lx_r, ly_r = float(rng_r.uniform(-0.26, 0.26)), float(rng_r.uniform(-0.26, 0.26))
        reed_parts.append(sv.loft_curve_tube(f"Reed_{ri}", [(rx, ry, -0.35), (rx + lx_r * 0.4, ry + ly_r * 0.4, rh * 0.5), (rx + lx_r, ry + ly_r, rh)], [0.035, 0.026, 0.012], segs=6, mat=m_leaf))
        if ri % 2 == 0:
            hx, hy, hz = rx + lx_r * 0.82, ry + ly_r * 0.82, rh * 0.78
            reed_parts.append(sv.loft_stations(f"Cat_{ri}", [
                {"center": (hx, hy, hz - 0.16), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.052, "rv": 0.052},
                {"center": (hx + lx_r * 0.12, hy + ly_r * 0.12, hz + 0.16), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.050, "rv": 0.050},
            ], segs=8, mat=m_oak))
    templates["Reeds"] = _make_template_mesh("SV_Lake_Reeds", reed_parts)

    grass_parts = []
    for gi in range(7):
        ga = (2.0 * math.pi * gi) / 7.0
        gx, gy = math.cos(ga) * 0.15, math.sin(ga) * 0.15
        grass_parts.append(sv.loft_curve_tube(f"Gr_{gi}", [(gx * 0.3, gy * 0.3, -0.05), (gx * 1.4, gy * 1.4, 0.26), (gx * 2.6, gy * 2.6, 0.48)], [0.048, 0.034, 0.008], segs=5, mat=m_leaf))
    templates["GrassTuft"] = _make_template_mesh("SV_Grass_Tuft", grass_parts)

    for bname, rx, ry, rz, sd in (("Boulder_A", 1.55, 1.25, 0.92, 1101), ("Boulder_B", 1.15, 1.00, 1.58, 1102)):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
        rng_b = np.random.default_rng(sd)
        planes = []
        for _ in range(7):
            n_v = Vector(rng_b.normal(0.0, 1.0, size=3)).normalized()
            # Avoid nearly vertical normals that slice boulders flat horizontally on top/bottom
            if abs(n_v.z) > 0.72:
                n_v.z *= 0.45
                n_v.normalize()
            planes.append((n_v, float(rng_b.uniform(0.72, 0.90))))
        for v in bm.verts:
            p = Vector(v.co)
            for n_v, d_v in planes:
                pr = p.dot(n_v)
                if pr > d_v:
                    p -= n_v * ((pr - d_v) * 0.48)
            crag = 1.0 + 0.13 * math.sin(p.x * 4.2 + sd) * math.cos(p.y * 3.8) * math.cos(p.z * 2.4 - sd * 0.3)
            # Full 3D boulder with a deeply rooted natural base (ZERO flat horizontal bottom cut!)
            root_taper = 1.0 - 0.15 * max(0.0, -p.z)
            upper_scale = rz
            lower_scale = rz * 2.35 if bname == "Boulder_A" else rz * 1.65
            t_low = max(0.0, min(1.0, -p.z * 1.6))
            z_scale = upper_scale * (1.0 - t_low) + lower_scale * t_low
            zv = p.z * z_scale * crag + rz * 0.14
            v.co = Vector((p.x * rx * crag * root_taper, p.y * ry * crag * root_taper, zv))
        robj = sv.new_mesh_object(bname, bm, mat=mats["MossyForestStone"])
        sv.add_modifiers(robj, bevel_width=0.035, bevel_segs=1, weighted_normal=True)
        templates[bname] = _make_template_mesh(f"SV_{bname}", [robj])

    fl_parts = [
        sv.loft_curve_tube("FL_Main", [(-2.2, -0.1, 0.26), (-0.75, 0.08, 0.28), (0.9, 0.05, 0.24), (2.25, -0.1, 0.20)], [0.38, 0.32, 0.28, 0.22], segs=11, root_flare=0.35, mat=m_bark),
        sv.loft_curve_tube("FL_Br1", [(-0.4, 0.08, 0.32), (-0.1, 0.45, 0.82)], [0.15, 0.05], segs=7, mat=m_bark),
    ]
    templates["Fallen_Log"] = _make_template_mesh("SV_Fallen_Log", fl_parts)
    return templates


def build_mud_and_puddles(coll, mats):
    print("[Phase C / 05_Mud] Sculpting terrain-conforming Mud Patches & Glossy Rainwater Puddles...")
    m_mud = mats["WetMudAndPuddle"]
    m_water = mats["VillageWaterSurface"]

    puddle_specs = [
        (-34.2, 39.8, 3.2, 2.3, 28.0, True),
        (-30.5, 36.5, 2.3, 1.7, -15.0, True),
        (-49.2, 76.5, 3.0, 2.2, 12.0, True),
        (-14.5, -35.2, 3.2, 2.4, 35.0, True),
        (-23.2, -38.8, 2.7, 2.0, -20.0, True),
        (-30.5, -40.2, 2.9, 2.1, 8.0, True),
        (35.2, -1.4, 3.0, 2.2, 14.0, True),
        (-3.0, 31.2, 2.6, 1.9, -8.0, True),
    ]

    mud_parts, lens_parts = [], []
    for idx, (cx, cy, rx, ry, rot_deg, has_lens) in enumerate(puddle_specs):
        rot_r = math.radians(rot_deg)
        cs, sn = math.cos(rot_r), math.sin(rot_r)

        bm_m = bmesh.new()
        uv_m = bm_m.loops.layers.uv.new("UVMap")
        n_rings, n_segs = 4, 18
        v_center = bm_m.verts.new((cx, cy, sv.sample_height(cx, cy) + 0.024))
        rings = []
        for ri in range(1, n_rings + 1):
            fr = ri / float(n_rings)
            ring = []
            for si in range(n_segs):
                th = (2.0 * math.pi * si) / n_segs
                wob = 1.0 + 0.16 * math.sin(th * 3.0 + idx) + 0.10 * math.cos(th * 5.0 - idx * 1.7)
                lx, ly = math.cos(th) * rx * fr * wob, math.sin(th) * ry * fr * wob
                wx, wy = cx + lx * cs - ly * sn, cy + lx * sn + ly * cs
                wz = sv.sample_height(wx, wy) + 0.024 * (1.0 - fr * fr) + 0.003
                ring.append(bm_m.verts.new((wx, wy, wz)))
            rings.append(ring)

        for si in range(n_segs):
            nsi = (si + 1) % n_segs
            f0 = bm_m.faces.new((v_center, rings[0][si], rings[0][nsi]))
            for lp in f0.loops:
                lp[uv_m].uv = ((lp.vert.co.x - cx) * 0.22 + 0.5, (lp.vert.co.y - cy) * 0.22 + 0.5)
        for ri in range(n_rings - 1):
            for si in range(n_segs):
                nsi = (si + 1) % n_segs
                f = bm_m.faces.new((rings[ri][si], rings[ri + 1][si], rings[ri + 1][nsi], rings[ri][nsi]))
                for lp in f.loops:
                    lp[uv_m].uv = ((lp.vert.co.x - cx) * 0.22 + 0.5, (lp.vert.co.y - cy) * 0.22 + 0.5)
        mud_parts.append(sv.new_mesh_object(f"MudPatch_{idx}", bm_m, mat=m_mud))

        if has_lens:
            bm_w = bmesh.new()
            uv_w = bm_w.loops.layers.uv.new("UVMap")
            col_w = bm_w.loops.layers.color.new("WaterData")
            pz_flat = sv.sample_height(cx, cy) + 0.028
            vc_w = bm_w.verts.new((cx, cy, pz_flat))
            w_mid_ring, w_outer_ring = [], []
            for si in range(n_segs):
                th = (2.0 * math.pi * si) / n_segs
                wob = 1.0 + 0.14 * math.sin(th * 3.0 + idx + 0.5)
                for frac_r, ring_arr, z_lift in ((0.30, w_mid_ring, 0.022), (0.54, w_outer_ring, 0.014)):
                    lx, ly = math.cos(th) * rx * frac_r * wob, math.sin(th) * ry * frac_r * wob
                    wx, wy = cx + lx * cs - ly * sn, cy + lx * sn + ly * cs
                    ring_arr.append(bm_w.verts.new((wx, wy, max(pz_flat - (0.008 if frac_r > 0.4 else 0.0), sv.sample_height(wx, wy) + z_lift))))

            v_alpha_map = {vc_w: 0.88}
            for vm in w_mid_ring:
                v_alpha_map[vm] = 0.68
            for vo in w_outer_ring:
                v_alpha_map[vo] = 0.0

            puddle_faces = []
            for si in range(n_segs):
                nsi = (si + 1) % n_segs
                puddle_faces.append(bm_w.faces.new((vc_w, w_mid_ring[si], w_mid_ring[nsi])))
                puddle_faces.append(bm_w.faces.new((w_mid_ring[si], w_outer_ring[si], w_outer_ring[nsi], w_mid_ring[nsi])))

            for fw in puddle_faces:
                for lp in fw.loops:
                    lp[uv_w].uv = ((lp.vert.co.x - cx) * 0.3 + 0.5, (lp.vert.co.y - cy) * 0.3 + 0.5)
                    # R=0.0 (ZERO foam!), G=0.55 (dark glossy depth), B=0.0 (calm puddle flag -> zero wave bobbing), A=feathered rim!
                    lp[col_w] = (0.0, 0.55, 0.0, v_alpha_map[lp.vert])
            lens_parts.append(sv.new_mesh_object(f"PuddleLens_{idx}", bm_w, mat=m_water))

    sv.finalize_asset("Village_Mud_Patches", mud_parts, coll=coll, world_loc=(0, 0, 0), skip_uv_objs=mud_parts, ground_to_zero=False)
    sv.finalize_asset("Village_Reflective_Puddles", lens_parts, coll=coll, world_loc=(0, 0, 0), skip_uv_objs=lens_parts, ground_to_zero=False)


def populate_foliage_and_rocks(coll, templates):
    print("[Phase C / 05_Foliage] Populating 165 Forest Trees, Lakeside Reeds, Bushes, Boulders & Grass...")
    rng = np.random.default_rng(5055)
    placed_trees = []

    curated_trees = [
        ("Oak_Twisted", -70.0, 25.0, 1.05),
        ("Pine_Tall", -65.5, 32.5, 1.02),
        ("Oak_Twisted", -54.0, 33.8, 0.96),
        ("Oak_Twisted", -72.0, 12.5, 1.00),
        ("Pine_Tall", -74.0, -2.0, 1.12),
        # Dense natural forest backdrop framing the entire West Training Palisade & SW Lake junction (replaces unnatural dirt mound!)
        ("Oak_Large", -69.5, 3.5, 1.08),
        ("Pine_Tall", -69.8, -5.5, 1.14),
        ("Oak_Large", -69.5, -13.5, 1.10),
        ("Pine_Tall", -68.2, -21.5, 1.12),
        ("Oak_Twisted", -63.5, -29.5, 1.06),
        ("Pine_Tall", -57.5, -37.2, 1.08),
        ("Oak_Large", -53.0, -42.2, 1.02),
        ("Pine_Tall", -74.5, -16.5, 1.18),
        ("Oak_Large", -73.0, -27.5, 1.12),
        ("Pine_Tall", -66.5, -37.5, 1.15),
        # NE Bridge & East Palisade woodland backdrop
        ("Oak_Large", 29.5, 22.8, 1.04),
        ("Pine_Tall", 38.5, 23.0, 1.10),
        ("Oak_Large", 46.0, 24.5, 1.05),
        ("Oak_Large", 60.5, 16.5, 1.12),
        ("Pine_Tall", 63.5, 5.5, 1.15),
        ("Oak_Large", 63.8, -6.5, 1.08),
        ("Pine_Tall", 60.2, -19.5, 1.12),
        ("Oak_Twisted", 52.0, -31.5, 1.05),
        ("Oak_Large", -32.8, 12.2, 0.92),
    ]
    t_idx = 0
    for t_key, tx, ty, sc in curated_trees:
        tz = sv.sample_height(tx, ty)
        if tz < sv.WATER_LEVEL + 0.7:
            continue
        t_idx += 1
        placed_trees.append((tx, ty))
        _spawn_mesh_instance(f"Tree_{t_key}_{t_idx:03d}", templates[t_key], coll, (tx, ty, tz - 0.08), (0.0, 0.0, float(rng.uniform(0, 6.28))), (sc, sc, sc))

    attempts = 0
    while len(placed_trees) < 165 and attempts < 8000:
        attempts += 1
        tx = float(rng.uniform(-125.0, 125.0))
        ty = float(rng.uniform(-118.0, 126.0))

        in_forest = (ty > 66.0) or (tx > 61.0) or (tx < -70.0 and ty > -32.0) or (ty < -47.0 and tx > 6.0)
        if not in_forest:
            continue
        tz = sv.sample_height(tx, ty)
        if tz < sv.WATER_LEVEL + 1.1:
            continue
        if not is_clear_for_foliage(tx, ty, min_road_d=5.2, extra_bldg_pad=2.0):
            continue
        if any((tx - ox) ** 2 + (ty - oy) ** 2 < 6.2 ** 2 for ox, oy in placed_trees):
            continue

        placed_trees.append((tx, ty))
        t_idx += 1
        roll = float(rng.random())
        t_key = "Pine_Tall" if (ty > 70.0 and roll < 0.58) or roll < 0.44 else ("Oak_Large" if roll < 0.74 else "Oak_Twisted")
        sc = float(rng.uniform(0.88, 1.32))
        _spawn_mesh_instance(
            f"Tree_{t_key}_{t_idx:03d}", templates[t_key], coll,
            (tx, ty, tz - 0.10),
            (float(rng.uniform(-0.03, 0.03)), float(rng.uniform(-0.03, 0.03)), float(rng.uniform(0, 6.28))),
            (sc, sc, sc * float(rng.uniform(0.94, 1.08))),
        )

    # Dense Hedge Bushes along NE Bridge tie-in, West Training Palisade (zero visual gaps!), Mage Hill rim, East Farm & SW Lake shore!
    bush_polylines = [
        [(26.2, 25.6), (35.0, 24.6), (45.0, 22.0), (53.5, 17.0), (57.5, 12.5)],
        [(58.5, 8.0), (59.5, 0.0), (58.5, -10.0), (54.0, -19.5), (47.0, -27.5)],
        [(-71.5, 16.0), (-71.5, 24.5), (-67.5, 31.5), (-60.0, 34.5), (-51.5, 32.0), (-46.5, 25.5)],
        [(-62.0, -1.5), (-55.0, -2.2), (-48.0, -2.0), (-42.0, -0.8)],
        # Continuous lush bush understorey hugging both sides of the West Training Palisade from SW Lake right up into Mage Hill!
        [(-49.2, -43.5), (-53.2, -38.5), (-58.2, -30.8), (-63.5, -22.5), (-65.2, -13.5), (-65.2, -4.0), (-64.6, 2.5)],
        [(-51.8, -44.2), (-56.0, -38.0), (-61.2, -30.0), (-66.8, -21.5), (-68.0, -12.0), (-67.8, -2.5)],
        # Organic SW Lake Bank bushes (clustering naturally along coves & headlands!)
        [(-84.0, -52.0), (-72.0, -47.5), (-60.0, -44.5), (-46.5, -42.5), (-38.0, -40.2), (-22.0, -39.5)],
    ]
    b_count = 0
    for poly in bush_polylines:
        for i in range(len(poly) - 1):
            x0, y0 = poly[i]
            x1, y1 = poly[i + 1]
            steps = max(2, int(round(math.hypot(x1 - x0, y1 - y0) / 2.2)))
            for s in range(steps):
                ft = s / float(steps)
                bx = x0 + (x1 - x0) * ft + float(rng.uniform(-0.65, 0.65))
                by = y0 + (y1 - y0) * ft + float(rng.uniform(-0.65, 0.65))
                bz = sv.sample_height(bx, by)
                if bz < sv.WATER_LEVEL + 0.38 or sv.sample_road_distance(bx, by) < 3.4:
                    continue
                b_count += 1
                sc = float(rng.uniform(0.90, 1.42))
                _spawn_mesh_instance(
                    f"Bush_Hedge_{b_count:03d}", templates["Bush_0" if b_count % 2 == 0 else "Bush_1"], coll,
                    (bx, by, bz - 0.06), (0.0, 0.0, float(rng.uniform(0, 6.28))), (sc, sc, sc * float(rng.uniform(0.88, 1.15)))
                )

    # Rich Lakeside & Riverbank Reeds / Cattails (85 clusters softening every cove of the SW Lake & River!)
    r_count = 0
    for _ in range(2000):
        if r_count >= 85:
            break
        rx = float(rng.uniform(-110.0, 42.0))
        ry = float(rng.uniform(-75.0, 68.0))
        rz = sv.sample_height(rx, ry)
        if not (sv.WATER_LEVEL - 0.48 <= rz <= sv.WATER_LEVEL + 0.35):
            continue
        if math.hypot(rx - (-30.5), ry - (-47.5)) < 4.4:
            continue
        r_count += 1
        sc = float(rng.uniform(0.92, 1.45))
        _spawn_mesh_instance(
            f"Lake_Reeds_{r_count:03d}", templates["Reeds"], coll,
            (rx, ry, max(rz, sv.WATER_LEVEL - 0.25)),
            (0.0, 0.0, float(rng.uniform(0, 6.28))), (sc, sc, sc),
        )

    # Organic Varied Shoreline Boulders & Forest Fallen Logs (42 scattered rocks/logs!)
    rk_idx = 0
    for _ in range(1600):
        if rk_idx >= 42:
            break
        rx = float(rng.uniform(-105.0, 88.0))
        ry = float(rng.uniform(-68.0, 92.0))
        rz = sv.sample_height(rx, ry)
        # Focus half of rocks right along the natural lake & river shoreline!
        near_shore = (sv.WATER_LEVEL - 0.30 <= rz <= sv.WATER_LEVEL + 1.65)
        if rk_idx < 22 and not near_shore:
            continue
        if rz < sv.WATER_LEVEL - 0.35 or not is_clear_for_foliage(rx, ry, min_road_d=4.4, extra_bldg_pad=1.2):
            continue
        rk_idx += 1
        r_key = "Boulder_A" if rk_idx % 3 != 0 else ("Fallen_Log" if (rk_idx > 22 and rk_idx % 6 == 0) else "Boulder_B")
        sc = float(rng.uniform(0.68, 1.55))
        _spawn_mesh_instance(
            f"ShoreOrForest_Rock_{rk_idx:03d}", templates[r_key], coll,
            (rx, ry, rz - 0.12), (0.0, 0.0, float(rng.uniform(0, 6.28))), (sc, sc, sc)
        )

    # 120 Organic Grass Tufts
    g_idx = 0
    for _ in range(1800):
        if g_idx >= 120:
            break
        gx = float(rng.uniform(-75.0, 65.0))
        gy = float(rng.uniform(-45.0, 75.0))
        gz = sv.sample_height(gx, gy)
        if gz < sv.WATER_LEVEL + 0.50 or not is_clear_for_foliage(gx, gy, min_road_d=3.2, extra_bldg_pad=0.3):
            continue
        g_idx += 1
        sc = float(rng.uniform(0.90, 1.55))
        _spawn_mesh_instance(f"Grass_Tuft_{g_idx:03d}", templates["GrassTuft"], coll, (gx, gy, gz - 0.02), (0.0, 0.0, float(rng.uniform(0, 6.28))), (sc, sc, sc))


def main():
    print("=" * 76)
    print("PHASE C (PART 2): FOLIAGE, ORGANIC LAKE SHORE REEDS/ROCKS & MUD PUDDLES")
    print("=" * 76)
    if not os.path.exists(sv.BLEND_PATH):
        raise RuntimeError(f"Missing {sv.BLEND_PATH}")

    bpy.ops.wm.open_mainfile(filepath=sv.BLEND_PATH)
    sv.ensure_all_phase_collections()
    coll = sv.clear_only_collection(sv.COLL_FOLIAGE)
    mats = sv.ensure_materials(regen_terrain_splat=False, regen_custom=False)

    templates = build_tree_and_foliage_templates(mats)
    build_mud_and_puddles(coll, mats)
    populate_foliage_and_rocks(coll, templates)

    sv.ensure_golden_hour_world_and_preview_lights()
    sv.save_checkpoint_blend()
    print("[Phase C - Foliage & Organic Lake Shore] COMPLETE!")


if __name__ == "__main__":
    main()
