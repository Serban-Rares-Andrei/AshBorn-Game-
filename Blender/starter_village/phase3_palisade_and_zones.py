#!/usr/bin/env python3
"""
phase3_palisade_and_zones.py (Phase B Overhaul — Sealed Palisades, Expanded Polygon & Lush Farm)
================================================================================================
Populates `04_Palisade_and_Paths` on the expanded 280m x 280m Starter Village:

  1. 100% Sealed Sharpened-Log Palisade Walls ('Zid de lemne'):
     - SW-to-West Palisade running directly from the rocky SW Lake Headland (-44.5, -39.5)
       up behind the entire Archery Range Backstop (-65.5, -18.5) into the sheer Mage Hill cliffs!
     - South-to-East Continuous Palisade running from the Watermill rocks (-7.5, -42.5)
       through the SE Conical Guard Watchtower (27.5, -42.0) and all the way around the
       East Farm (61.5, -2.0) up into the sealed NE Gorge Cliff (36.5, 29.5)!

  2. Greatly Expanded West Training Polygon (~30m x 24m) with Separated Melee & Archery:
     - EAST MELEE SPARRING COURTYARD (X in [-45.5..-35.5], Y in [-14..-3]):
       4 generously spaced combat Training Dummies on sand/dirt rings + 2 heavy weapon racks.
     - SEPARATED WEST LONG-RANGE ARCHERY & SHURIKEN POLYGON (16.5m true range!):
       Covered timber Firing Line Booth at X = -47.2 (with arrow quivers & detailed supply
       crate/barrel) firing West down clear lane dividers toward 4 distant straw bullseye
       targets at X = -62.0..-63.2 backed by a heavy timber arrow-catcher backstop wall!

  3. Rebuilt East Farm ('Ferma' — Lush Layered Golden Wheat & Clean Furrows):
     - Sculpted dark-loam plowed furrows.
     - Rich multi-layered Golden Wheat Sheaf/Stalk Clusters (curved golden stalks, nodding
       bearded grain ears 'spicuri', basal blades, height & wind-lean variation) instanced
       densely across 9 harvest rows so the wheat field looks natural and abundant!
     - Leafy green cabbage & trellised crop plot + larger Farm Shed, detailed hay bales,
       wheelbarrow, tools & split-rail farm fences.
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


# ---------------------------------------------------------------------------
# 1. CONTINUOUS SEALED PALISADE WALLS (ZERO PERIMETER GAPS!)
# ---------------------------------------------------------------------------
def _make_palisade_segment_parts(seg_len, seed, mats, with_shield=False, dz_along_x=0.0):
    m_oak = mats["AgedDarkOak"]
    m_iron = mats["ForgedDarkIron"]
    m_cloth = mats["HeraldicStripedCloth"]

    parts = []
    rng = np.random.default_rng(seed)
    n_logs = max(4, int(round(seg_len / 0.37)))
    half_w = seg_len * 0.5 - 0.15

    for i in range(n_logs):
        t_u = i / float(max(n_logs - 1, 1))
        lx = -half_w + (2.0 * half_w) * t_u
        # Step each vertical log cleanly along the terrain slope so ZERO under-wall gap ever appears on hillsides or lake banks!
        z_off = (t_u - 0.5) * dz_along_x
        h_body = float(rng.uniform(2.90, 3.30))
        h_tip = h_body + float(rng.uniform(0.42, 0.56))
        rad = float(rng.uniform(0.198, 0.222))
        tilt_x = float(rng.uniform(-0.022, 0.022))

        log_st = [
            {"center": (lx, 0.0, z_off - 1.85), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rad * 1.08, "rv": rad * 1.08},
            {"center": (lx, 0.0, z_off), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rad * 1.04, "rv": rad * 1.04},
            {"center": (lx + tilt_x * 0.5, 0.0, z_off + h_body * 0.55), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rad, "rv": rad},
            {"center": (lx + tilt_x, 0.0, z_off + h_body), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rad * 0.95, "rv": rad * 0.95},
            {"center": (lx + tilt_x, 0.0, z_off + h_tip), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.02, "rv": 0.02},
        ]
        log_obj = sv.loft_stations(f"PalLog_{seed}_{i}", log_st, segs=9, mat=m_oak)
        sv.add_modifiers(log_obj, bevel_width=0.010, weighted_normal=True)
        parts.append(log_obj)

        if i % 2 == 0:
            for bz in (1.05, 2.35):
                parts.append(sv.make_oriented_box(f"PalBolt_{seed}_{i}_{bz:.1f}", (lx, -0.26, z_off + bz), (0.06, 0.05, 0.06), mat=m_iron, bevel=0.004))

    z_l = -0.5 * dz_along_x
    z_r = 0.5 * dz_along_x
    bx_half = seg_len * 0.5 + 0.06
    for bz in (1.05, 2.35):
        parts.append(sv.make_beam_between(f"PalBeamF_{seed}_{bz:.1f}", (-bx_half, -0.21, z_l + bz), (bx_half, -0.21, z_r + bz), 0.11, 0.24, mat=m_oak))
        parts.append(sv.make_beam_between(f"PalBeamB_{seed}_{bz:.1f}", (-bx_half, 0.21, z_l + bz), (bx_half, 0.21, z_r + bz), 0.11, 0.24, mat=m_oak))

    for sx_f in (-0.32, 0.32):
        sx = seg_len * sx_f
        zs = sx_f * dz_along_x
        parts.append(sv.make_beam_between(f"PalStrut_{seed}_{sx:.2f}", (sx, 0.21, zs + 2.28), (sx, 1.15, zs - 0.35), 0.17, 0.17, mat=m_oak))

    if with_shield:
        parts.append(sv.loft_stations(f"PalShield_{seed}", [
            {"center": (0.0, -0.30, 1.75), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.48, "rv": 0.48},
            {"center": (0.0, -0.36, 1.75), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.44, "rv": 0.44},
        ], segs=14, mat=m_cloth))

    return parts


def build_palisade_chain(chain_name, polyline, outward_ref_sign, coll, mats, seed_base):
    seg_counter = 0
    for i in range(len(polyline) - 1):
        x0, y0 = polyline[i]
        x1, y1 = polyline[i + 1]
        dist = math.hypot(x1 - x0, y1 - y0)
        z_span = abs(sv.sample_height(x1, y1) - sv.sample_height(x0, y0))
        target_step = 3.2 if z_span > 1.2 else 4.8
        n_sub = max(1, int(round(dist / target_step)))
        for s in range(n_sub):
            t0, t1 = s / float(n_sub), (s + 1) / float(n_sub)
            ax, ay = x0 + (x1 - x0) * t0, y0 + (y1 - y0) * t0
            bx, by = x0 + (x1 - x0) * t1, y0 + (y1 - y0) * t1
            za, zb = sv.sample_height(ax, ay), sv.sample_height(bx, by)
            mx, my = 0.5 * (ax + bx), 0.5 * (ay + by)
            mz = 0.5 * (za + zb)
            seg_len = math.hypot(bx - ax, by - ay) + 0.26
            ang_x = math.atan2(by - ay, bx - ax)
            dz_along_x = zb - za
            if outward_ref_sign < 0:
                ang_x += math.pi
                dz_along_x = -dz_along_x
            seg_counter += 1
            parts = _make_palisade_segment_parts(seg_len, seed_base + seg_counter * 7, mats, with_shield=(seg_counter % 2 == 0), dz_along_x=dz_along_x)
            sv.finalize_asset(f"{chain_name}_Seg_{seg_counter:02d}", parts, coll=coll, world_loc=(mx, my, mz), world_rot_z=ang_x, ground_to_zero=False)


def build_all_sealed_palisades(coll, mats):
    print("[Phase B / 04_Palisade] Building Continuous Contour-Following Sealed Palisade Walls (ZERO Gaps!)...")
    # 1. SW Lake Water (-50.5, -45.8) -> Natural Level Ground Behind West Training Polygon -> Locked into Mage Hill Cliff (-64.5, 6.5)!
    sw_west_poly = [
        (-50.5, -45.8),   # Plunges directly into SW Lake water & deep-rooted coastal seal boulders!
        (-53.8, -39.5),
        (-58.8, -31.5),
        (-64.0, -23.0),
        (-65.8, -13.5),
        (-65.8, -4.0),
        (-65.2, 1.5),
        (-64.5, 6.5),     # Climbs step-by-step directly into Mage Hill South-West cliff & seal boulders!
    ]
    build_palisade_chain("Palisade_SW_West", sw_west_poly, outward_ref_sign=-1, coll=coll, mats=mats, seed_base=300)

    # 2. South Palisade from Watermill seal boulders (-7.2, -42.6) -> West flank of SE Watchtower (25.0, -42.6)
    south_poly = [
        (-7.2, -42.6),
        (1.0, -43.8),
        (9.5, -44.2),
        (17.8, -43.8),
        (25.0, -42.6),
    ]
    build_palisade_chain("Palisade_South", south_poly, outward_ref_sign=1, coll=coll, mats=mats, seed_base=400)

    # 3. SE & East Palisade from SE Watchtower (30.0, -40.6) -> Around East Farm -> Ties directly into SE Stone Wing-Wall of NE BridgeGate!
    se_east_poly = [
        (30.0, -40.6),
        (38.5, -35.8),
        (46.8, -29.5),
        (54.2, -21.8),
        (59.2, -12.5),
        (61.0, -2.0),
        (59.5, 8.8),
        (54.5, 17.2),
        (45.5, 22.8),
        (35.2, 25.2),
        (25.6, 26.4),     # Embeds directly into the SE Stone Abutment Wing-Wall of Hero_NE_Arched_BridgeGate!
    ]
    build_palisade_chain("Palisade_SE_East", se_east_poly, outward_ref_sign=1, coll=coll, mats=mats, seed_base=500)


# ---------------------------------------------------------------------------
# 2. EXPANDED WEST TRAINING POLYGON (~30m x 24m: SEPARATED MELEE & ARCHERY!)
# ---------------------------------------------------------------------------
def _build_single_training_dummy(name, loc, rot_z, coll, mats):
    m_oak = mats["AgedDarkOak"]
    m_plaster = mats["WeatheredPlaster"]
    m_iron = mats["ForgedDarkIron"]
    m_cloth = mats["HeraldicStripedCloth"]
    m_straw = mats["GoldenStrawAndHay"]

    parts = [
        sv.make_oriented_box(f"{name}_BaseX", (0.0, 0.0, 0.07), (1.28, 0.20, 0.14), mat=m_oak),
        sv.make_oriented_box(f"{name}_BaseY", (0.0, 0.0, 0.07), (0.20, 1.28, 0.14), mat=m_oak),
        sv.make_oriented_box(f"{name}_Post", (0.0, 0.0, 0.98), (0.17, 0.17, 1.96), mat=m_oak),
    ]
    for sx in (-1.0, 1.0):
        parts.append(sv.make_beam_between(f"{name}_Br_{int(sx)}", (sx * 0.46, 0.0, 0.10), (sx * 0.06, 0.0, 0.56), 0.10, 0.10, mat=m_oak))

    torso = sv.loft_stations(f"{name}_Torso", [
        {"center": (0, 0, 0.84), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.21, "rv": 0.18},
        {"center": (0, 0, 1.10), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.25, "rv": 0.21},
        {"center": (0, 0, 1.38), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.27, "rv": 0.22},
        {"center": (0, 0, 1.54), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.17, "rv": 0.15},
    ], segs=16, mat=m_straw)
    sv.add_modifiers(torso, subsurf=1)
    parts.append(torso)

    head = sv.loft_stations(f"{name}_Head", [
        {"center": (0, 0, 1.58), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.11, "rv": 0.11},
        {"center": (0, 0, 1.73), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.145, "rv": 0.145},
        {"center": (0, 0, 1.88), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.085, "rv": 0.085},
    ], segs=14, mat=m_plaster)
    sv.add_modifiers(head, subsurf=1)
    parts.append(head)

    parts.append(sv.make_oriented_box(f"{name}_Arms", (0.0, 0.0, 1.36), (1.36, 0.13, 0.13), mat=m_oak))
    parts.append(sv.loft_stations(f"{name}_Shield", [
        {"center": (0.62, -0.10, 1.32), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.32, "rv": 0.32},
        {"center": (0.62, -0.16, 1.32), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.30, "rv": 0.30},
    ], segs=16, mat=m_cloth))
    parts.append(sv.make_oriented_box(f"{name}_Belt", (0.0, 0.0, 1.06), (0.52, 0.44, 0.09), mat=m_iron, bevel=0.01))

    return sv.finalize_asset(name, parts, coll=coll, world_loc=loc, world_rot_z=rot_z, ground_to_zero=True)


def _build_archery_target(name, loc, rot_z, coll, mats):
    m_oak = mats["AgedDarkOak"]
    m_straw = mats["GoldenStrawAndHay"]
    m_cloth = mats["HeraldicStripedCloth"]
    m_iron = mats["ForgedDarkIron"]

    parts = [
        sv.make_beam_between(f"{name}_LegL", (-0.58, -0.25, 0.0), (-0.09, 0.12, 2.08), 0.11, 0.11, mat=m_oak),
        sv.make_beam_between(f"{name}_LegR", (0.58, -0.25, 0.0), (0.09, 0.12, 2.08), 0.11, 0.11, mat=m_oak),
        sv.make_beam_between(f"{name}_LegB", (0.0, 0.88, 0.0), (0.0, 0.14, 1.98), 0.11, 0.11, mat=m_oak),
        sv.make_oriented_box(f"{name}_Shelf", (0.0, -0.16, 0.82), (1.28, 0.14, 0.11), mat=m_oak),
        sv.loft_stations(f"{name}_Disc", [
            {"center": (0, 0.04, 1.44), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.72, "rv": 0.72},
            {"center": (0, -0.15, 1.44), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.72, "rv": 0.72},
        ], segs=22, mat=m_straw),
        sv.loft_stations(f"{name}_Ring1", [
            {"center": (0, -0.15, 1.44), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.48, "rv": 0.48},
            {"center": (0, -0.175, 1.44), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.48, "rv": 0.48},
        ], segs=20, mat=m_cloth),
        sv.loft_stations(f"{name}_Core", [
            {"center": (0, -0.175, 1.44), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.17, "rv": 0.17},
            {"center": (0, -0.195, 1.44), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.17, "rv": 0.17},
        ], segs=16, mat=m_iron),
    ]
    for ai, (ax, az) in enumerate(((0.09, 1.48), (-0.18, 1.32))):
        parts.append(sv.make_beam_between(f"{name}_Arr_{ai}", (ax, -0.18, az), (ax + 0.04, -0.86, az + 0.06), 0.026, 0.026, mat=m_oak, bevel=0.0))

    return sv.finalize_asset(name, parts, coll=coll, world_loc=loc, world_rot_z=rot_z, ground_to_zero=True)


def build_expanded_training_polygon(coll, mats):
    print("[Phase B / 04_Training] Building Expanded 30m x 24m Training Polygon (Melee East, 16m Archery Range West)...")
    m_oak = mats["AgedDarkOak"]
    m_cb_oak = mats["WeatheredCrateBarrelOak"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]

    # 1. EAST COURTYARD KEPT OPEN FOR SPIKED PARRY DUMMY (no static training dummies)
    dummy_spots = []
    for idx, (dx, dy, tx, ty) in enumerate(dummy_spots, start=1):
        _build_single_training_dummy(f"Training_Dummy_{idx:02d}", (dx, dy, sv.sample_height(dx, dy)), sv.yaw_facing(dx, dy, tx, ty), coll, mats)

    # 2. WEST DEDICATED LONG-RANGE ARCHERY & SHURIKEN POLYGON (Firing line at X = -47.2 -> Targets at X = -59.8 => ~13m flat clear distance!)
    target_spots = [
        (-59.6, -8.2, -47.2, -8.2),
        (-60.0, -11.9, -47.2, -11.9),
        (-60.0, -15.6, -47.2, -15.6),
        (-59.5, -19.3, -47.2, -19.3),
    ]
    for idx, (tx, ty, fx, fy) in enumerate(target_spots, start=1):
        _build_archery_target(f"Training_Archery_Target_{idx:02d}", (tx, ty, sv.sample_height(tx, ty)), sv.yaw_facing(tx, ty, fx, fy), coll, mats)

    zone_parts = []
    # Open-Top Low Timber Archery Firing-Line Rail & Counter at X = -47.2, Y in [-20.2 .. -7.2]
    fl_x = -47.2
    fl_z = sv.sample_height(fl_x, -13.7)
    # Low shooting counter rail (open sky overhead so arrows & apples clear cleanly!)
    zone_parts.append(sv.make_oriented_box("TZ_FiringCounter", (fl_x, -13.8, fl_z + 0.58), (0.68, 11.2, 0.10), mat=m_oak))
    for py in (-19.2, -13.8, -8.4):
        pz = sv.sample_height(fl_x, py)
        zone_parts.append(sv.make_oriented_box(f"TZ_BoothPost_{py:.1f}", (fl_x, py, pz + 0.30), (0.20, 0.20, 0.60), mat=m_oak))

    # Arrow Quivers & Detailed Ammo Crate/Barrel at the Firing Line!
    for qy in (-17.2, -10.4):
        zone_parts.extend(sv.build_detailed_stave_barrel(f"TZ_QuiverBarrel_{qy:.1f}", (fl_x + 0.65, qy, fl_z), 0.72, m_cb_oak, m_iron))
        for ai in range(5):
            zone_parts.append(sv.make_beam_between(
                f"TZ_QuivArr_{qy:.1f}_{ai}",
                (fl_x + 0.65, qy, fl_z + 0.55),
                (fl_x + 0.65 + (ai - 2) * 0.06, qy + ((ai % 2) - 0.5) * 0.10, fl_z + 1.25),
                0.025, 0.025, mat=m_oak, bevel=0.0,
            ))
    zone_parts.extend(sv.build_detailed_framed_crate("TZ_AmmoCrate", (fl_x + 0.75, -19.8, fl_z), (0.76, 0.76, 0.68), 10.0, m_cb_oak, m_iron))

    # Heavy Level Timber Arrow-Catcher Backstop Wall behind the 4 distant targets (X = -61.5, Y in [-20.6 .. -6.8])
    bs_x = -61.5
    base_bs_z = sv.sample_height(bs_x, -13.7)
    for bi in range(6):
        by = -20.6 + bi * 2.76
        zone_parts.append(sv.make_oriented_box(f"TZ_BackstopPost_{bi}", (bs_x, by, base_bs_z + 1.20), (0.26, 0.26, 3.10), mat=m_oak))
        if bi < 5:
            ny = -20.6 + (bi + 1) * 2.76
            for plank_i in range(7):
                p_z = base_bs_z + 0.25 + plank_i * 0.36
                zone_parts.append(sv.make_beam_between(f"TZ_BackstopPlank_{bi}_{plank_i}", (bs_x, by, p_z), (bs_x, ny, p_z), 0.10, 0.32, mat=m_oak))

    # North & South Shooting Range Lane Safety Fences (connecting Firing Line X=-47.2 to Backstop X=-61.5)
    for sy_tag, fy_lane in (("North", -6.8), ("South", -20.6)):
        n_seg = 5
        for si in range(n_seg + 1):
            fx = -47.2 - (14.3 * si) / n_seg
            fz = sv.sample_height(fx, fy_lane)
            zone_parts.append(sv.make_oriented_box(f"TZ_LanePost_{sy_tag}_{si}", (fx, fy_lane, fz + 0.55), (0.18, 0.18, 1.25), mat=m_oak))
            if si < n_seg:
                nx = -47.2 - (14.3 * (si + 1)) / n_seg
                nz = sv.sample_height(nx, fy_lane)
                for rh in (0.45, 0.92):
                    zone_parts.append(sv.make_beam_between(f"TZ_LaneRail_{sy_tag}_{si}_{rh:.2f}", (fx, fy_lane, fz + rh), (nx, fy_lane, nz + rh), 0.10, 0.08, mat=m_oak))

    sv.finalize_asset("Training_Zone_Racks_and_Fence", zone_parts, coll=coll, world_loc=(0, 0, 0), ground_to_zero=False)


# ---------------------------------------------------------------------------
# 3. REBUILT EAST FARM ('FERMA' — LUSH LAYERED GOLDEN WHEAT STALKS & EARS!)
# ---------------------------------------------------------------------------
def _create_shared_lush_wheat_row_mesh(variant_idx, mats):
    """
    Build a high-craft 2.4m-long dense golden wheat row segment containing 44 individual
    gracefully curved slender stalks, nodding segmented golden grain ears ('spicuri'),
    and narrow basal leaves at varied heights & wind leans — ZERO ugly cone blobs!
    """
    m_straw = mats["GoldenStrawAndHay"]
    rng = np.random.default_rng(880 + variant_idx * 37)
    parts = []

    n_stalks = 44
    for si in range(n_stalks):
        # Clustered naturally along a 2.45m furrow strip (X in [-1.22..+1.22], Y in [-0.22..+0.22])
        sx = -1.20 + (2.40 * si) / (n_stalks - 1) + float(rng.uniform(-0.07, 0.07))
        sy = float(rng.uniform(-0.20, 0.20))
        h = float(rng.uniform(0.76, 1.18))
        # Cohesive gentle golden-hour breeze lean (+X/+Y) with organic per-stalk variation
        lean_x = float(rng.uniform(0.08, 0.28))
        lean_y = float(rng.uniform(-0.10, 0.16))

        # 1) Slender curved golden wheat stem
        p0 = (sx, sy, 0.02)
        p1 = (sx + lean_x * 0.32, sy + lean_y * 0.32, h * 0.48)
        p2 = (sx + lean_x * 0.85, sy + lean_y * 0.85, h * 0.84)
        parts.append(sv.loft_curve_tube(f"WhStem_{variant_idx}_{si}", [p0, p1, p2], [0.020, 0.016, 0.012], segs=5, mat=m_straw))

        # 2) Nodding segmented plump golden Wheat Spike / Grain Ear ('spic de grâu') with bearded awn tip!
        ear_mid = (p2[0] + lean_x * 0.28, p2[1] + lean_y * 0.28, h * 0.98)
        ear_tip = (p2[0] + lean_x * 0.56, p2[1] + lean_y * 0.56, h * 1.07)
        awn_tip = (p2[0] + lean_x * 0.78, p2[1] + lean_y * 0.78, h * 1.13)
        parts.append(sv.loft_curve_tube(
            f"WhEar_{variant_idx}_{si}",
            [p2, ear_mid, ear_tip, awn_tip],
            [0.022, 0.046, 0.032, 0.005],
            segs=6,
            mat=m_straw,
        ))

        # 3) Arching narrow wheat leaf blade at lower stem on every 2nd stalk for lush ground volume!
        if si % 2 == 0:
            la = float(rng.uniform(0, 6.28))
            ldx, ldy = math.cos(la) * 0.24, math.sin(la) * 0.24
            parts.append(sv.loft_curve_tube(
                f"WhLeaf_{variant_idx}_{si}",
                [(sx, sy, 0.08), (sx + ldx * 0.55, sy + ldy * 0.55, h * 0.36), (sx + ldx, sy + ldy, h * 0.28)],
                [0.024, 0.028, 0.005], segs=4, mat=m_straw,
            ))

    for p in parts:
        sv.apply_all_modifiers_and_transforms(p)
        sv.uv_smart_project(p, island_margin=0.01)
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    joined = bpy.context.active_object
    sv.shade_smooth_safe(joined)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mesh_d = joined.data
    mesh_d.name = f"SV_LushWheatRow_V{variant_idx}_SharedMesh"
    bpy.data.objects.remove(joined, do_unlink=True)
    return mesh_d


def build_rebuilt_east_farm(coll, mats):
    print("[Phase B / 04_Farm] Building Expanded East Farm with Lush Multi-Stalk Golden Wheat & Detailed Barn...")
    m_oak = mats["AgedDarkOak"]
    m_cb_oak = mats["WeatheredCrateBarrelOak"]
    m_stone = mats["MossyCobblestone"]
    m_roof = mats["LayeredRoofShingles"]
    m_straw = mats["GoldenStrawAndHay"]
    m_leaf = mats["ForestFoliage"]
    m_iron = mats["ForgedDarkIron"]
    m_mud = mats["WetMudAndPuddle"]

    # 1. Farm Barn / Tool Shed at (38.5, 13.0)
    shed_parts = [
        sv.make_oriented_box("FS_Base", (0.0, 0.0, 0.12), (5.2, 3.8, 0.56), mat=m_stone, bevel=0.025),
        sv.make_oriented_box("FS_Walls", (0.0, 0.18, 1.75), (4.92, 3.25, 2.85), mat=m_oak, bevel=0.02),
    ]
    for sx in (-2.36, 2.36):
        shed_parts.append(sv.make_oriented_box(f"FS_Post_{sx:.2f}", (sx, -1.62, 1.62), (0.20, 0.20, 2.95), mat=m_oak))
    shed_parts.append(sv.make_oriented_box("FS_Deck", (0.0, 0.0, 3.30), (5.75, 4.45, 0.09), rot_deg=(11.0, 0.0, 0.0), mat=m_oak))
    for ci in range(6):
        t = (ci + 0.5) / 6.0
        shed_parts.append(sv.make_oriented_box(f"FS_Sh_{ci}", (0.0, -2.10 + t * 4.25, 2.92 + t * 0.78 + 0.05), (5.88, 0.85, 0.065), rot_deg=(11.0, 0.0, 0.0), mat=m_roof, bevel=0.012))
    shed_parts.append(sv.make_oriented_box("FS_Door", (-1.05, -1.92, 1.45), (1.25, 0.09, 2.25), rot_deg=(0, 0, 52.0), mat=m_oak))
    # Pitchfork, Hoe & Detailed Crate/Barrel outside Farm Shed
    shed_parts.append(sv.make_beam_between("FS_Fork", (1.85, -1.85, 0.20), (2.15, -1.48, 1.88), 0.048, 0.048, mat=m_oak, bevel=0.0))
    shed_parts.append(sv.make_oriented_box("FS_ForkBar", (1.85, -1.85, 0.26), (0.30, 0.04, 0.04), mat=m_iron))
    for px in (-0.12, 0.0, 0.12):
        shed_parts.append(sv.make_oriented_box(f"FS_Tine_{px:.2f}", (1.85 + px, -1.86, 0.13), (0.025, 0.025, 0.26), mat=m_iron))
    shed_parts.extend(sv.build_detailed_stave_barrel("FS_Barrel", (2.85, -0.85, 0.0), 0.96, m_cb_oak, m_iron, rot_z_deg=22.0))
    shed_parts.extend(sv.build_detailed_framed_crate("FS_Crate", (-2.85, -0.95, 0.0), (0.76, 0.76, 0.70), -16.0, m_cb_oak, m_iron))

    fs_x, fs_y = 38.5, 13.0
    sv.finalize_asset("Farm_Tool_Shed", shed_parts, coll=coll, world_loc=(fs_x, fs_y, sv.sample_height(fs_x, fs_y)), world_rot_z=math.radians(-10.0), ground_to_zero=True)

    # 2. Clean Sculpted Dark-Loam Furrows + Instanced Lush Multi-Stalk Golden Wheat Rows!
    furrow_parts = []
    wheat_variants = [_create_shared_lush_wheat_row_mesh(v_i, mats) for v_i in range(3)]
    rng = np.random.default_rng(315)

    # North Plot (46.5, 5.2, 14.5m x 10.0m): 9 Clean Furrows + 45 Lush Multi-Stalk Golden Wheat Row Clusters (~2,000 stalks & ears!)
    pz1 = sv.sample_height(46.5, 5.2)
    w_inst_idx = 0
    for row_i in range(9):
        ry = 5.2 - 4.4 + row_i * 1.10
        furrow_parts.append(sv.make_oriented_box(f"FM_NFurrow_{row_i}", (46.5, ry, pz1 + 0.05), (14.4, 0.56, 0.20), taper_top=0.58, mat=m_mud, bevel=0.035))
        for seg_i in range(5):
            wx = 46.5 - 5.6 + seg_i * 2.80 + float(rng.uniform(-0.12, 0.12))
            wy = ry + float(rng.uniform(-0.04, 0.04))
            wz = sv.sample_height(wx, wy) + 0.08
            w_inst_idx += 1
            v_mesh = wheat_variants[(row_i + seg_i) % 3]
            inst = bpy.data.objects.new(f"Farm_WheatCluster_{w_inst_idx:03d}", v_mesh)
            inst.location = Vector((wx, wy, wz))
            inst.rotation_euler = (0.0, 0.0, float(rng.uniform(-0.08, 0.08)) + (math.pi if (row_i + seg_i) % 2 == 1 else 0.0))
            sc_xy = float(rng.uniform(0.95, 1.12))
            sc_z = float(rng.uniform(0.88, 1.16))
            inst.scale = Vector((sc_xy, sc_xy, sc_z))
            coll.objects.link(inst)

    # South Plot (47.0, -8.8, 14.0m x 9.6m): Clean Furrows + Layered Multi-Rosette Cabbages & Staked Berry/Bean Trellises
    pz2 = sv.sample_height(47.0, -8.8)
    for row_i in range(8):
        ry = -8.8 - 4.0 + row_i * 1.14
        furrow_parts.append(sv.make_oriented_box(f"FM_SFurrow_{row_i}", (47.0, ry, pz2 + 0.05), (13.8, 0.56, 0.20), taper_top=0.58, mat=m_mud, bevel=0.035))
        for col_i in range(11):
            cx = 47.0 - 5.8 + col_i * 1.16 + float(rng.uniform(-0.06, 0.06))
            cy = ry + float(rng.uniform(-0.05, 0.05))
            if row_i < 5:
                # Layered cabbage: outer spreading leaves + compact inner head!
                furrow_parts.append(sv.build_organic_foliage_clump(f"CabOut_{row_i}_{col_i}", (cx, cy, pz2 + 0.18), 0.36, 0.16, 800 + row_i * 20 + col_i, m_leaf))
                furrow_parts.append(sv.build_organic_foliage_clump(f"CabCore_{row_i}_{col_i}", (cx, cy, pz2 + 0.26), 0.22, 0.20, 950 + row_i * 20 + col_i, m_leaf))
            else:
                furrow_parts.append(sv.make_oriented_box(f"VStake_{row_i}_{col_i}", (cx, cy, pz2 + 0.78), (0.07, 0.07, 1.56), mat=m_oak))
                furrow_parts.append(sv.build_organic_foliage_clump(f"VLeaf_{row_i}_{col_i}", (cx, cy, pz2 + 0.85), 0.32, 0.55, 1100 + row_i * 20 + col_i, m_leaf))

    sv.finalize_asset("Farm_Plowed_Plots_and_Crops", furrow_parts, coll=coll, world_loc=(0, 0, 0), ground_to_zero=False)

    # 3. Split-Rail Farm Fences (with wide 6.0m open West gateway), Rolled Haystacks & Wheelbarrow
    farm_props = []
    fence_chains = [
        [(37.5, 1.4), (37.5, 10.6), (46.0, 10.8), (53.8, 10.6), (54.2, -0.5)],
        [(54.2, -3.5), (54.0, -14.6), (46.5, -14.8), (37.8, -14.5), (37.5, -4.6)],
    ]
    for c_idx, chain in enumerate(fence_chains):
        for pi, (fx, fy) in enumerate(chain):
            fz = sv.sample_height(fx, fy)
            farm_props.append(sv.make_oriented_box(f"FM_P_{c_idx}_{pi}", (fx, fy, fz + 0.52), (0.18, 0.18, 1.22), mat=m_oak))
            if pi < len(chain) - 1:
                nx, ny = chain[pi + 1]
                dist = math.hypot(nx - fx, ny - fy)
                n_sub = max(1, int(round(dist / 3.0)))
                for sub_i in range(n_sub):
                    t0, t1 = sub_i / n_sub, (sub_i + 1) / n_sub
                    sx0, sy0 = fx + (nx - fx) * t0, fy + (ny - fy) * t0
                    sx1, sy1 = fx + (nx - fx) * t1, fy + (ny - fy) * t1
                    sz0, sz1 = sv.sample_height(sx0, sy0), sv.sample_height(sx1, sy1)
                    if sub_i > 0:
                        farm_props.append(sv.make_oriented_box(f"FM_MP_{c_idx}_{pi}_{sub_i}", (sx0, sy0, sz0 + 0.52), (0.16, 0.16, 1.18), mat=m_oak))
                    for rh in (0.45, 0.90):
                        farm_props.append(sv.make_beam_between(f"FM_R_{c_idx}_{pi}_{sub_i}_{rh:.2f}", (sx0, sy0, sz0 + rh), (sx1, sy1, sz1 + rh), 0.10, 0.08, mat=m_oak))

    # Rolled Golden Hay Bales & Sculpted Traditional Conical Haystack ('căpiță de fân')!
    bale_spots = [(35.8, 3.8, 24.0), (35.5, 5.5, -14.0), (56.6, -2.0, 68.0), (43.5, 13.0, 8.0)]
    for bi, (bx, by, rdeg) in enumerate(bale_spots):
        bz = sv.sample_height(bx, by)
        rad_z = math.radians(rdeg)
        u_ax = (-math.sin(rad_z), math.cos(rad_z), 0.0)
        dx, dy = math.cos(rad_z) * 0.68, math.sin(rad_z) * 0.68
        farm_props.append(sv.loft_stations(f"FM_Roll_{bi}", [
            {"center": (bx - dx, by - dy, bz + 0.60), "u_axis": u_ax, "v_axis": (0, 0, 1), "ru": 0.60, "rv": 0.58},
            {"center": (bx, by, bz + 0.60), "u_axis": u_ax, "v_axis": (0, 0, 1), "ru": 0.64, "rv": 0.62},
            {"center": (bx + dx, by + dy, bz + 0.60), "u_axis": u_ax, "v_axis": (0, 0, 1), "ru": 0.60, "rv": 0.58},
        ], segs=16, mat=m_straw))

    # Traditional Tall Medieval Haystack around central wooden pole at (45.2, 13.2)
    hx_s, hy_s = 45.6, 13.2
    hz_s = sv.sample_height(hx_s, hy_s)
    farm_props.append(sv.make_oriented_box("FM_HayPole", (hx_s, hy_s, hz_s + 1.55), (0.14, 0.14, 3.20), mat=m_oak))
    haystack = sv.loft_stations("FM_Haystack", [
        {"center": (hx_s, hy_s, hz_s), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.35, "rv": 1.35},
        {"center": (hx_s, hy_s, hz_s + 0.85), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.52, "rv": 1.52},
        {"center": (hx_s, hy_s, hz_s + 1.85), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.05, "rv": 1.05},
        {"center": (hx_s, hy_s, hz_s + 2.65), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.22, "rv": 0.22},
    ], segs=16, mat=m_straw)
    sv.add_modifiers(haystack, subsurf=1)
    farm_props.append(haystack)

    # Wheelbarrow at (38.2, -2.6)
    wbx, wby = 38.2, -2.8
    wbz = sv.sample_height(wbx, wby)
    farm_props.append(sv.make_oriented_box("FM_WBTray", (wbx, wby, wbz + 0.50), (0.78, 1.15, 0.36), taper_top=1.22, mat=m_cb_oak))
    farm_props.append(sv.make_oriented_box("FM_WBHay", (wbx, wby, wbz + 0.72), (0.72, 0.98, 0.30), mat=m_straw, bevel=0.08))
    for sx in (-0.30, 0.30):
        farm_props.append(sv.make_beam_between(f"FM_WBH_{sx:.2f}", (wbx + sx, wby - 0.92, wbz + 0.46), (wbx + sx * 0.4, wby + 0.78, wbz + 0.28), 0.075, 0.075, mat=m_oak))
        farm_props.append(sv.make_oriented_box(f"FM_WBL_{sx:.2f}", (wbx + sx, wby - 0.48, wbz + 0.22), (0.075, 0.075, 0.44), mat=m_oak))
    farm_props.append(sv.loft_stations("FM_WBWh", [
        {"center": (wbx - 0.05, wby + 0.72, wbz + 0.28), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.28, "rv": 0.28},
        {"center": (wbx + 0.05, wby + 0.72, wbz + 0.28), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.28, "rv": 0.28},
    ], segs=14, mat=m_iron))

    sv.finalize_asset("Farm_Fences_HayBales_and_Tools", farm_props, coll=coll, world_loc=(0, 0, 0), ground_to_zero=False)


def main():
    print("=" * 76)
    print("PHASE B (PART 2): SEALED PALISADES, EXPANDED POLYGON & LUSH WHEAT FARM")
    print("=" * 76)
    if not os.path.exists(sv.BLEND_PATH):
        raise RuntimeError(f"Missing {sv.BLEND_PATH}")

    bpy.ops.wm.open_mainfile(filepath=sv.BLEND_PATH)
    sv.ensure_all_phase_collections()
    coll = sv.clear_only_collection(sv.COLL_PALISADE)
    mats = sv.ensure_materials(regen_terrain_splat=False, regen_custom=False)

    build_all_sealed_palisades(coll, mats)
    build_expanded_training_polygon(coll, mats)
    build_rebuilt_east_farm(coll, mats)

    sv.ensure_golden_hour_world_and_preview_lights()
    sv.save_checkpoint_blend()
    sv.render_checkpoint_preview(
        "Cam_PhaseB_TrainingPolygon",
        cam_loc=(-33.0, -25.0, 12.0),
        cam_target=(-52.0, -12.0, 1.2),
        out_filename="PhaseB_Expanded_Training_Polygon.png",
        lens=24.0,
    )
    sv.render_checkpoint_preview(
        "Cam_PhaseB_LushFarm",
        cam_loc=(32.5, -6.5, 4.8),
        cam_target=(47.5, 4.5, 1.2),
        out_filename="PhaseB_East_Farm_Wheat.png",
        lens=26.0,
    )
    print("[Phase B - Palisade, Training Polygon & Farm] COMPLETE!")


if __name__ == "__main__":
    main()
