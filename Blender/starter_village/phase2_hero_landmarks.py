#!/usr/bin/env python3
"""
phase2_hero_landmarks.py (Phase B Overhaul)
===========================================
Populates `02_Hero_Landmarks` on the expanded 280m x 280m Starter Village:

  1. Hero_Dragon_Skeleton_Bridge (Nord-Vest — COMPLETE REBUILD):
     - ZERO WOOD: Not a single wooden plank or beam! The player walks directly on
       the colossal fossilized Dragon Vertebrae (29 broad, subtly flattened & worn
       dorsal bone tables ~3.5m wide with smooth walkable bone marrow core & lateral
       neural-spine bone curbs).
     - ANATOMICAL SKULL ALIGNMENT: Neck rises at the northern end into the OCCIPITAL
       base (-Y) of the colossal Elder-Dragon Skull, so the horned cranium, deep eye
       sockets, and long fanged Dragon Snout/Maxilla project NATURALLY FORWARD (+Y)
       in continuation of the spine & neck (never turned backwards!), roaring open
       above the 4.8m-wide x 4.9m-tall exit threshold!
     - FIRM GROUNDED ANCHORING: Both ends of the skeleton plunge deep into earthen/rock
       embankments (buried Pelvic Girdle + curled Tail + mossy boulders on Village bank;
       buried Scapulae + Lower Mandibles + boulders on North bank) with smooth <13 deg
       transitions directly onto the dirt roads.
     - UNFOLDED DRAGON WING SKELETONS: Symmetrical colossal skeletal Dragon Wings
       (Humerus -> Radius/Ulna -> Carpal Thumb-Claw -> 4 sweeping 18m Wing-Finger
       Phalanges) arched dramatically on both sides of the bridge over the river gorge!

  2. Hero_Blacksmith_Forge & Hero_NE_Arched_BridgeGate (Nord & Nord-Est):
     - Authentic firebrick & stone masonry forge (`KilnedForgeBrick`) with a deep
       recessed arched firebox, heaped dark charcoal & glowing incandescent ember bed,
       3D sculpted licking flames, tapered brick chimney, double-chambered leather/oak
       bellows (`foale`) piped into the hearth, anvil with red-hot iron blade, tongs
       (`clești`), hammers, tool rack, and a detailed 14-stave riveted-iron quenching
       barrel (`butoi de călire`) filled with water right beside the anvil!
     - Closed fortified NE Arched Stone-and-Timber Gatehouse sealing the NE border.

  3. Hero_Mage_Tower & Hero_MageHill_Staircase (Vest, on expanded Z=5.60m plateau).
  4. Hero_Watermill_House & Hero_Lakeside_Wooden_Dock (Sud-Vest, on organic lake shore).
  5. Hero_SE_Guard_Watchtower (Sud-Est, integrated into expanded SE palisade).
"""

import math
import os
import sys
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Euler, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import sv_common as sv


# ---------------------------------------------------------------------------
# 1. COLOSSAL WINGED BONE-ONLY DRAGON SKELETON BRIDGE (NORD-VEST)
# ---------------------------------------------------------------------------
def build_dragon_skeleton_bridge(coll, mats):
    print("[Phase B] Sculpting Colossal Winged Bone-Only Hero_Dragon_Skeleton_Bridge (ZERO wood!)...")
    m_bone = mats["AncientDragonBone"]
    m_rock = mats["MossyForestStone"]

    parts = []
    rng = np.random.default_rng(202)

    p_vil = Vector((sv.DRAGON_BRIDGE_VILLAGE_XY[0], sv.DRAGON_BRIDGE_VILLAGE_XY[1], 0.0))
    p_mid = Vector((sv.DRAGON_BRIDGE_CENTER_XY[0], sv.DRAGON_BRIDGE_CENTER_XY[1], 0.0))
    p_nth = Vector((sv.DRAGON_BRIDGE_NORTH_XY[0], sv.DRAGON_BRIDGE_NORTH_XY[1], 0.0))

    bridge_dir = (p_nth - p_vil).normalized()
    bridge_rot_z = math.atan2(-bridge_dir.x, bridge_dir.y)
    half_span = (p_nth - p_vil).length * 0.5  # ~15.98m (31.95m main gorge span!)

    z_vil = max(1.36, sv.sample_height(p_vil.x, p_vil.y) + 0.08)  # ~1.36m
    z_nth = max(1.26, sv.sample_height(p_nth.x, p_nth.y) + 0.36)  # ~1.26m (gentle ramp onto low North bank!)
    z_apex = 3.95

    def local_to_world_xy(lx, ly):
        cs, sn = math.cos(bridge_rot_z), math.sin(bridge_rot_z)
        return (p_mid.x + lx * cs - ly * sn, p_mid.y + lx * sn + ly * cs)

    def spine_walk_z(y_local):
        """
        Continuous smooth bone causeway profile:
          - For y in [-half_span .. +half_span]: graceful parabolic arch peaking at z_apex=3.95m (max slope < 12 deg!).
          - For |y| > half_span (up to +-5.8m into banks): slopes smoothly INTO the terrain earth (-0.28m below ground at ends)
            so both bridgeheads anchor flush into the dirt roads with zero step or floating lip!
        """
        if y_local < -half_span:
            t_b = min(1.0, (-half_span - y_local) / 5.8)
            wx, wy = local_to_world_xy(0.0, y_local)
            gz = sv.sample_height(wx, wy)
            return float(z_vil * (1.0 - t_b) + (gz - 0.28) * t_b)
        if y_local > half_span:
            t_b = min(1.0, (y_local - half_span) / 5.8)
            wx, wy = local_to_world_xy(0.0, y_local)
            gz = sv.sample_height(wx, wy)
            return float(z_nth * (1.0 - t_b) + (gz - 0.28) * t_b)
        u = (y_local + half_span) / (2.0 * half_span)
        lin_z = z_vil * (1.0 - u) + z_nth * u
        arch = 4.0 * u * (1.0 - u) * (z_apex - 0.5 * (z_vil + z_nth))
        return float(lin_z + arch)

    # A. Continuous Walkable Fossilized Spine Core (guarantees silk-smooth CharacterController collision & zero gaps between vertebrae!)
    y_start = -half_span - 5.4
    y_end = half_span + 5.4
    n_core = 38
    core_stations = []
    for ci in range(n_core + 1):
        yl = y_start + (y_end - y_start) * (ci / float(n_core))
        dz = spine_walk_z(yl)
        end_taper = 1.0 - 0.22 * max(0.0, (abs(yl) - half_span) / 5.4)
        core_stations.append({
            "center": (0.0, yl, dz - 0.26),
            "u_axis": (1.0, 0.0, 0.0),
            "v_axis": (0.0, 0.0, 1.0),
            "ru": 1.66 * end_taper,
            "rv": 0.25,
        })

    def flat_dorsal_core_profile(theta, _idx, _extra):
        # Flatten the top (sin(theta) > 0) into a broad natural bone plateau at dz - 0.015m!
        st = math.sin(theta)
        sv_m = 0.96 if st > 0.0 else 1.55
        return 1.0, sv_m, 0.0, 0.0

    spine_core = sv.loft_stations("DB_WalkableSpineBoneCore", core_stations, segs=18, mat=m_bone, profile_fn=flat_dorsal_core_profile)
    parts.append(spine_core)

    # B. 29 Colossal Articulated Dragon Vertebrae (Broad Flattened Dorsal Bone Tables — ZERO WOOD!)
    n_vert = 29
    for vi in range(n_vert):
        fv = vi / float(n_vert - 1)
        yl = (y_start + 0.5) + fv * ((y_end - 0.5) - (y_start + 0.5))
        dz = spine_walk_z(yl)
        eps = 0.30
        pitch_deg = math.degrees(math.atan2(spine_walk_z(yl + eps) - spine_walk_z(yl - eps), 2.0 * eps))

        # Swell massively across thoracic chest over the river, taper slightly at sacral (-Y) & cervical (+Y) banks
        swell = 0.80 + 0.36 * math.sin(fv * math.pi)
        table_w = 1.78 * (0.86 + 0.16 * math.sin(fv * math.pi))

        # 1) Sculpted Flattened Dorsal Bone Table of each Vertebra (what the knight literally walks on!)
        def vertebra_table_profile(theta, s_i, _ex):
            st = math.sin(theta)
            ct = math.cos(theta)
            # Subtle anatomical butterfly/hourglass waist in middle ring (s_i == 1) and flat worn top!
            waist = 0.91 if s_i == 1 else 1.00
            # Very gentle central median furrow (-2cm) & smooth beveled fossil shoulders so top looks 100% like real bone, never a plank!
            top_flat = (0.72 + 0.10 * (ct * ct)) if st > 0.0 else 1.35
            return waist, top_flat, 0.0, 0.0

        v_len = ((y_end - y_start) / n_vert) * 0.54
        vt_st = [
            {"center": (0.0, yl - v_len, dz - 0.24), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": table_w * 0.96, "rv": 0.32},
            {"center": (0.0, yl, dz - 0.22), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": table_w, "rv": 0.34},
            {"center": (0.0, yl + v_len, dz - 0.24), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": table_w * 0.96, "rv": 0.32},
        ]
        v_table = sv.loft_stations(f"DB_VertebraTable_{vi}", vt_st, segs=16, mat=m_bone, profile_fn=vertebra_table_profile)
        sv.add_modifiers(v_table, bevel_width=0.025, weighted_normal=True)
        parts.append(v_table)

        # 2) Massive Deep Ventral Centrum Drum underneath each vertebra
        c_rad = 1.05 * swell
        c_st = [
            {"center": (0.0, yl - v_len * 0.9, dz - 0.92 * swell), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": c_rad * 0.88, "rv": c_rad * 0.72},
            {"center": (0.0, yl, dz - 0.86 * swell), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": c_rad * 1.15, "rv": c_rad * 0.86},
            {"center": (0.0, yl + v_len * 0.9, dz - 0.92 * swell), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": c_rad * 0.88, "rv": c_rad * 0.72},
        ]
        parts.append(sv.loft_stations(f"DB_VentralCentrum_{vi}", c_st, segs=12, mat=m_bone))

        # 3) Sweeping Lateral Transverse Bone Processes + Split Dorsal Neural Curb Ridges along outer edges (X = +-table_w)
        if 2 <= vi <= n_vert - 3:
            for sx in (-1.0, 1.0):
                tp_pts = [
                    (sx * (table_w * 0.65), yl, dz - 0.48),
                    (sx * (table_w + 0.75 * swell), yl - 0.18, dz - 0.22),
                    (sx * (table_w + 1.48 * swell), yl - 0.38, dz + 0.18),
                    (sx * (table_w + 1.92 * swell), yl - 0.56, dz + 0.62),
                ]
                tp_obj = sv.loft_curve_tube(
                    f"DB_Transverse_{vi}_{int(sx)}", tp_pts,
                    [0.42 * swell, 0.31 * swell, 0.20 * swell, 0.06], segs=8, mat=m_bone
                )
                sv.add_modifiers(tp_obj, subsurf=1)
                parts.append(tp_obj)

                # Low sculpted articular bone curb horn framing outer edge of bone walkway (keeps 3.2m center wide open!)
                curb_pts = [
                    (sx * (table_w - 0.08), yl + 0.10, dz - 0.08),
                    (sx * (table_w + 0.14), yl - 0.12, dz + 0.26 * swell),
                    (sx * (table_w + 0.28), yl - 0.32, dz + 0.58 * swell),
                ]
                parts.append(sv.loft_curve_tube(f"DB_BoneCurb_{vi}_{int(sx)}", curb_pts, [0.22, 0.14, 0.04], segs=7, mat=m_bone))

    # C. Grounded Stone Bridgehead Abutments, River Gorge Masonry Piers & Ventral Keel Arch
    # 1) Continuous Ventral Sternum / Keel Arch cradling the entire spine from bank to bank (eliminates mid-air look!)
    keel_stations = []
    n_keel = 26
    for ki in range(n_keel + 1):
        ky = -16.8 + 33.6 * (ki / float(n_keel))
        kz = spine_walk_z(ky)
        arch_depth = 1.05 + 0.35 * math.cos((ky / 16.8) * math.pi * 0.5)
        keel_stations.append({
            "center": (0.0, ky, kz - arch_depth * 0.55),
            "u_axis": (1.0, 0.0, 0.0),
            "v_axis": (0.0, 0.0, 1.0),
            "ru": 1.38,
            "rv": arch_depth * 0.52,
        })
    keel_obj = sv.loft_stations("DB_SternumKeelArch", keel_stations, segs=12, mat=m_bone)
    sv.add_modifiers(keel_obj, bevel_width=0.03, weighted_normal=True)
    parts.append(keel_obj)

    # 2) Twin pairs of Deep-Rooted Mossy Stone River Piers (shoreline banks +-13.2m & mid-river piers +-6.2m)
    #    Rising solidly from riverbed z=-5.0m up to cradle the dragon spine & ventral centrum!
    pier_specs = [
        # (y_center, half_w_top, half_w_bot, half_len_top, half_len_bot, has_rib_braces)
        (-13.2, 2.55, 3.85, 2.25, 3.25, False),
        ( -6.2, 1.95, 3.05, 1.35, 2.25, True),
        (  6.2, 1.95, 3.05, 1.35, 2.25, True),
        ( 13.2, 2.55, 3.85, 2.25, 3.25, False),
    ]
    for p_idx, (py_c, hw_t, hw_b, hl_t, hl_b, add_braces) in enumerate(pier_specs):
        spine_z = spine_walk_z(py_c)
        top_z = spine_z - 0.58
        bot_z = -5.05
        n_rings = 7
        pier_stations = []
        for ri in range(n_rings):
            ft = ri / float(n_rings - 1)
            pz = bot_z + (top_z - bot_z) * ft
            cap_flange = 1.06 if ri == n_rings - 1 else 1.0
            ru = (hw_b * (1.0 - ft) + hw_t * ft) * cap_flange
            rv = (hl_b * (1.0 - ft) + hl_t * ft) * cap_flange
            if ri == 0:
                ru *= 1.10
                rv *= 1.10
            pier_stations.append({
                "center": (0.0, py_c, pz),
                "u_axis": (1.0, 0.0, 0.0),
                "v_axis": (0.0, 1.0, 0.0),
                "ru": ru,
                "rv": rv,
            })

        def masonry_pier_profile(theta, s_i, _ex, idx=p_idx):
            st = math.sin(theta)
            ct = math.cos(theta)
            # Squared stone-pier silhouette with rugged rocky corners so it reads as monumental carved rock!
            sq = (abs(ct) ** 4 + abs(st) ** 4) ** (-0.25)
            sq = min(1.24, sq)
            wob = 1.0 + 0.06 * math.sin(theta * 5.0 + idx * 1.3 + s_i * 0.9)
            return sq * wob, sq * wob, 0.0, 0.0

        pier_obj = sv.loft_stations(
            f"DB_RiverGorgePier_{p_idx}", pier_stations, segs=16, mat=m_rock, profile_fn=masonry_pier_profile
        )
        sv.add_modifiers(pier_obj, bevel_width=0.04, bevel_segs=1, weighted_normal=True)
        parts.append(pier_obj)

        # Heavy Curved Stone Collar hugging ONLY the ventral bone underside (stays strictly below walkable vertebrae!)
        collar_pts = [
            (-hw_t * 0.95, py_c, top_z - 0.85),
            (-hw_t * 0.55, py_c, top_z - 0.08),
            ( 0.0,         py_c, top_z + 0.02),
            ( hw_t * 0.55, py_c, top_z - 0.08),
            ( hw_t * 0.95, py_c, top_z - 0.85),
        ]
        parts.append(sv.loft_curve_tube(f"DB_PierCollar_{p_idx}", collar_pts, [0.40, 0.48, 0.52, 0.48, 0.40], segs=10, mat=m_rock))

        if add_braces:
            # Continuous Heavy Ventral Bone Buttresses curving cleanly OUTSIDE the pier rock wall into submerged stone shoulders!
            for sx in (-1.0, 1.0):
                brace_pts = [
                    (sx * 1.45, py_c, spine_z - 0.45),
                    (sx * 2.55, py_c, spine_z - 1.55),
                    (sx * 2.95, py_c, sv.WATER_LEVEL - 0.25),
                    (sx * 3.10, py_c, -3.45),
                ]
                br_obj = sv.loft_curve_tube(f"DB_PierRibBrace_{p_idx}_{int(sx)}", brace_pts, [0.44, 0.36, 0.32, 0.26], segs=9, mat=m_bone)
                sv.add_modifiers(br_obj, subsurf=1)
                parts.append(br_obj)

    # 3) Symmetrical Grounded Stone Causeway Aprons at BOTH Banks (South y=-20.8..-13.2 & North y=+13.2..+20.8)
    #    Cradles the bone vertebrae from underneath down to riverbed/bank depth (-4.85m) without poking through bone top!
    for end_tag, y_a, y_b in (("South", -20.8, -13.2), ("North", 13.2, 20.8)):
        apron_st = []
        n_ap = 8
        for ai in range(n_ap + 1):
            ft = ai / float(n_ap)
            ay = y_a + (y_b - y_a) * ft
            az = spine_walk_z(ay)
            top_ap = az - 0.44
            bot_ap = -4.85
            mid_z = 0.5 * (top_ap + bot_ap)
            half_h = 0.5 * (top_ap - bot_ap)
            taper = 0.90 + 0.14 * math.sin(ft * math.pi)
            apron_st.append({
                "center": (0.0, ay, mid_z),
                "u_axis": (1.0, 0.0, 0.0),
                "v_axis": (0.0, 0.0, 1.0),
                "ru": 2.32 * taper,
                "rv": half_h,
            })

        def causeway_profile(theta, _s_i, _ex):
            ct = math.cos(theta)
            st = math.sin(theta)
            # Broad flat road-bed top, sturdy battered masonry sides widening slightly at base
            w_scale = 1.0 + 0.24 * max(0.0, -st)
            h_scale = 1.0 if st >= 0.0 else 1.02
            sq = (abs(ct) ** 6 + abs(st) ** 6) ** (-1.0 / 6.0)
            return min(1.16, sq) * w_scale, min(1.12, sq) * h_scale, 0.0, 0.0

        ap_obj = sv.loft_stations(f"DB_AbutmentApron_{end_tag}", apron_st, segs=16, mat=m_rock, profile_fn=causeway_profile)
        sv.add_modifiers(ap_obj, bevel_width=0.04, bevel_segs=1, weighted_normal=True)
        parts.append(ap_obj)

    # 4) Village Bank (-Y): Colossal Pelvic Ilium Hip-Crests & Curling Caudal Tail anchored cleanly on flanks
    for sx in (-1.0, 1.0):
        ilium_pts = [
            (sx * 1.6, -half_span - 0.5, z_vil - 0.45),
            (sx * 3.5, -half_span - 1.8, z_vil + 0.40),
            (sx * 4.8, -half_span - 3.4, z_vil + 0.80),
            (sx * 4.4, -half_span - 5.2, z_vil - 0.55),
            (sx * 3.2, -half_span - 6.4, z_vil - 1.65),
        ]
        il_obj = sv.loft_curve_tube(f"DB_PelvicIlium_{int(sx)}", ilium_pts, [0.62, 0.86, 0.92, 0.72, 0.45], segs=10, mat=m_bone)
        sv.add_modifiers(il_obj, subsurf=1)
        parts.append(il_obj)

    # Half-buried Caudal Tail sweeping to the right (+X >= 2.5m, completely clear of the approach road!)
    tail_pts = [
        (2.4, -half_span - 2.6, z_vil - 0.45),
        (4.4, -half_span - 4.6, z_vil - 0.15),
        (6.8, -half_span - 5.6, z_vil + 0.15),
        (9.0, -half_span - 5.0, z_vil + 0.35),
        (10.5, -half_span - 3.4, z_vil + 0.72),
        (11.1, -half_span - 1.6, z_vil + 1.20),
    ]
    tail_obj = sv.loft_curve_tube("DB_BuriedCaudalTail", tail_pts, [0.66, 0.52, 0.38, 0.26, 0.15, 0.04], segs=10, mat=m_bone)
    sv.add_modifiers(tail_obj, subsurf=1)
    parts.append(tail_obj)

    # 5) Symmetrical Deep-Rooted Natural Mossy Cliff Boulders anchoring BOTH bridgeheads cleanly around x=0
    anchor_rock_specs = [
        # Village abutment flanking boulders (symmetrical +-3.95m, rooted all the way to riverbed -4.8m!)
        (-3.95, -half_span + 0.8, 1.85, 2.2, 1.9),
        ( 3.95, -half_span + 0.8, 1.85, 2.2, 1.9),
        (-4.25, -half_span - 2.2, 2.05, 2.0, 1.5),
        ( 4.25, -half_span - 2.2, 2.05, 2.0, 1.5),
        # North abutment flanking boulders (symmetrical +-3.95m, rooted deep into bank & riverbed!)
        (-3.95, half_span - 0.8, 1.90, 2.2, 1.9),
        ( 3.95, half_span - 0.8, 1.90, 2.2, 1.9),
        (-4.35, half_span + 2.2, 2.10, 2.1, 1.6),
        ( 4.35, half_span + 2.2, 2.10, 2.1, 1.6),
    ]
    for r_i, (rx_c, ry_c, rsx, rsy, rsz) in enumerate(anchor_rock_specs):
        bm_r = bmesh.new()
        bmesh.ops.create_icosphere(bm_r, subdivisions=3, radius=1.0)
        planes = [(Vector(rng.normal(0.0, 1.0, size=3)).normalized(), float(rng.uniform(0.64, 0.88))) for _ in range(6)]
        wx_c, wy_c = local_to_world_xy(rx_c, ry_c)
        center_gz = sv.sample_height(wx_c, wy_c)

        for v in bm_r.verts:
            p = Vector(v.co)
            for nv, dv in planes:
                pr = p.dot(nv)
                if pr > dv:
                    p -= nv * ((pr - dv) * 0.72)
            wob = 1.0 + 0.11 * math.sin(p.x * 3.6 + r_i) * math.cos(p.y * 3.1 - r_i)
            root_taper = 1.0 - 0.16 * max(0.0, -p.z)
            lx = rx_c + p.x * rsx * wob * root_taper
            ly = ry_c + p.y * rsy * wob * root_taper
            wx_v, wy_v = local_to_world_xy(lx, ly)
            local_gz = sv.sample_height(wx_v, wy_v)

            if p.z >= 0.0:
                vz = max(center_gz, local_gz) - 0.12 + (p.z * rsz * wob)
            else:
                deep_floor = min(local_gz, center_gz, sv.WATER_LEVEL - 1.95) - 1.55
                top_anchor = max(center_gz, local_gz) - 0.12
                vz = top_anchor + p.z * max(rsz * 1.35, (top_anchor - deep_floor))
            v.co = Vector((lx, ly, vz))

        ro = sv.new_mesh_object(f"DB_AnchorBoulder_{r_i}", bm_r, mat=m_rock)
        sv.add_modifiers(ro, bevel_width=0.035, bevel_segs=1, weighted_normal=True)
        parts.append(ro)

    # D. Colossal Ribcage Cathedral Arches (anchored cleanly into Spine Costal Sockets — ZERO floating rib ends or sticks!)
    rib_ys = [-10.0, -7.5, -5.0, -2.5, 0.0, 2.5, 5.0, 7.5, 10.0]
    for r_idx, ry in enumerate(rib_ys):
        dz = spine_walk_z(ry)
        arch_s = 0.76 + 0.30 * math.cos((ry / 11.2) * math.pi * 0.5)
        for sx in (-1.0, 1.0):
            w_max = 5.4 + 1.1 * arch_s
            h_max = 5.8 + 2.0 * arch_s
            tip_ang = math.radians(78.0 + (3.5 if r_idx % 2 == 0 else -3.5))
            rib_pts, rib_rads = [], []
            # Point 0 anchors solidly INSIDE the spine ventral centrum / keel arch!
            rib_pts.append((sx * 1.25, ry, dz - 0.42))
            rib_rads.append(0.50 * arch_s)
            for ki in range(1, 12):
                ft = ki / 11.0
                # Smooth rising sweep from ang=0 deg (horizontal out of spine costal socket) up to ~78 deg cathedral apex!
                ang = tip_ang * ft
                rx_p = sx * (1.25 + (w_max - 1.25) * math.sin(ang * 0.92 + 0.14) * (1.0 - 0.16 * ft))
                rz_p = (dz - 0.42) + h_max * (math.sin(ang) ** 1.08) * 0.88
                ry_p = ry - 0.28 * math.sin(ft * math.pi) + 0.12 * ft
                rib_pts.append((rx_p, ry_p, rz_p))
                rib_rads.append((0.46 * (1.0 - 0.84 * (ft ** 1.25)) + 0.05) * arch_s)
            rib_o = sv.loft_curve_tube(f"DB_GiantRib_{r_idx}_{int(sx)}", rib_pts, rib_rads, segs=10, mat=m_bone)
            sv.add_modifiers(rib_o, subsurf=1)
            parts.append(rib_o)

    # E. CENTERED SPECTACULAR UNFOLDED DRAGON WING SKELETONS ON BOTH SIDES!
    #    Centered over the river gorge (sh_y = +0.8m) and mounted OUTSIDE the ribcage (x = +-3.6m)
    #    so they never poke inside the ribs or stab awkwardly into the water!
    sh_y = 0.8
    sh_z = spine_walk_z(sh_y)
    for sx in (-1.0, 1.0):
        # 1) Massive Flared Scapula (Shoulder Blade) mounting smoothly outside the ribcage walls
        scap_pts = [
            (sx * 2.1, sh_y - 1.8, sh_z - 0.25),
            (sx * 3.8, sh_y - 0.4, sh_z + 0.85),
            (sx * 4.4, sh_y + 1.2, sh_z + 1.75),
        ]
        scap = sv.loft_curve_tube(f"DB_WingScapula_{int(sx)}", scap_pts, [0.46, 0.72, 0.58], segs=10, mat=m_bone)
        sv.add_modifiers(scap, subsurf=1)
        parts.append(scap)

        # 2) Heavy Wing Humerus sweeping outward, slightly back & boldly upward
        shoulder_pt = (sx * 4.2, sh_y + 0.8, sh_z + 1.55)
        elbow_pt = (sx * 10.2, sh_y - 2.2, sh_z + 5.25)
        hum_mid = (sx * 7.2, sh_y - 0.8, sh_z + 3.25)
        hum = sv.loft_curve_tube(f"DB_WingHumerus_{int(sx)}", [shoulder_pt, hum_mid, elbow_pt], [0.60, 0.48, 0.55], segs=11, mat=m_bone)
        sv.add_modifiers(hum, subsurf=1)
        parts.append(hum)

        # Elbow olecranon bone spike
        parts.append(sv.loft_curve_tube(
            f"DB_WingElbowSpur_{int(sx)}",
            [elbow_pt, (sx * 11.0, sh_y - 3.4, sh_z + 4.75), (sx * 11.5, sh_y - 4.3, sh_z + 4.15)],
            [0.34, 0.19, 0.04], segs=8, mat=m_bone,
        ))

        # 3) Dual Forearm Wing Bones (Radius + Ulna) sweeping upward & forward to the Carpal Wrist!
        wrist_pt = (sx * 16.2, sh_y + 2.8, sh_z + 10.6)
        rad_mid = (sx * 13.1, sh_y + 0.4, sh_z + 8.2)
        uln_mid = (sx * 13.5, sh_y - 0.2, sh_z + 7.7)
        for b_tag, m_pt, r0, r1 in (("Radius", rad_mid, 0.35, 0.33), ("Ulna", uln_mid, 0.39, 0.35)):
            fa = sv.loft_curve_tube(f"DB_Wing{b_tag}_{int(sx)}", [elbow_pt, m_pt, wrist_pt], [r0, r0 * 0.85, r1], segs=10, mat=m_bone)
            sv.add_modifiers(fa, subsurf=1)
            parts.append(fa)

        # 4) Hooked Carpal Wing-Thumb Talon at the apex wrist joint!
        thumb_pts = [
            wrist_pt,
            (sx * 17.0, sh_y + 4.4, sh_z + 11.8),
            (sx * 17.4, sh_y + 5.7, sh_z + 11.4),
            (sx * 17.1, sh_y + 6.5, sh_z + 10.4),
        ]
        parts.append(sv.loft_curve_tube(f"DB_WingThumbClaw_{int(sx)}", thumb_pts, [0.32, 0.22, 0.13, 0.03], segs=8, mat=m_bone))

        # 5) 4 Colossal Arching Wing-Finger Phalanges soaring cleanly ABOVE the water (swept high & wide like open wings!)
        finger_specs = [
            ((sx * 20.5, sh_y + 2.0, sh_z + 10.6), (sx * 23.6, sh_y - 0.6, sh_z + 7.4), (sx * 25.0, sh_y - 3.2,  4.8), 0.42),
            ((sx * 19.6, sh_y - 1.2, sh_z +  9.4), (sx * 22.0, sh_y - 4.8, sh_z + 6.0), (sx * 23.0, sh_y - 8.2,  3.8), 0.38),
            ((sx * 18.0, sh_y - 3.6, sh_z +  8.0), (sx * 19.6, sh_y - 7.8, sh_z + 4.8), (sx * 20.0, sh_y - 11.4, 3.0), 0.34),
            ((sx * 15.6, sh_y - 5.0, sh_z +  6.4), (sx * 16.4, sh_y - 9.2, sh_z + 3.6), (sx * 16.2, sh_y - 12.8, 2.4), 0.29),
        ]
        for f_idx, (m1, m2, tip, br) in enumerate(finger_specs):
            f_obj = sv.loft_curve_tube(
                f"DB_WingFinger_{int(sx)}_{f_idx}",
                [wrist_pt, m1, m2, tip],
                [br, br * 0.80, br * 0.54, 0.07],
                segs=10,
                mat=m_bone,
            )
            sv.add_modifiers(f_obj, subsurf=1)
            parts.append(f_obj)

    # F. NATURALLY ALIGNED COLOSSAL ELDER-DRAGON SKULL AT NORTHERN EXIT (+Y FORWARD!)
    #    - Occiput (back of skull) connects naturally to the bifurcated cervical neck arches at y = half_span - 1.2m.
    #    - Wide brow, deep eye orbits & swept-back horns sit above y = half_span + 0.5m (Z = z_nth + 5.3m).
    #    - Long tapered fanged Dragon Snout/Maxilla projects NATURALLY FORWARD (+Y) to y = half_span + 5.8m,
    #      tilted slightly upward (+14 deg) in a mighty frozen roar!
    #    - Lower Mandible jaws hinge at the back of the skull and angle wide & downward into the earth on left & right
    #      of the exit road (X = +-3.1m -> 5.2m clear road width & 4.9m clear vertical headroom!).
    sk_base_y = half_span - 0.4
    sk_base_z = z_nth + 5.35

    # Bifurcated Cervical Neck Arch Pillars connecting the thoracic spine smoothly up into the occipital base of the skull!
    for sx in (-1.0, 1.0):
        neck_pts = [
            (sx * 2.05, half_span - 3.6, spine_walk_z(half_span - 3.6) - 0.25),
            (sx * 2.85, half_span - 2.2, z_nth + 2.10),
            (sx * 2.65, half_span - 1.0, z_nth + 4.10),
            (sx * 1.55, sk_base_y, sk_base_z - 0.15),
        ]
        nk = sv.loft_curve_tube(f"DB_CervicalNeckArch_{int(sx)}", neck_pts, [0.72, 0.64, 0.60, 0.68], segs=10, mat=m_bone)
        sv.add_modifiers(nk, subsurf=1)
        parts.append(nk)

    def dragon_cranium_profile(theta, s_idx, _extra):
        # Sharp dorsal sagittal bone crest on top (+sin), wide zygomatic/brow cheekbones (+-cos), hollow palate underneath (-sin)!
        crest = 1.0 + 0.26 * (max(0.0, math.sin(theta)) ** 2.0) - 0.32 * (max(0.0, -math.sin(theta)) ** 1.4)
        cheek = 1.0 + (0.22 if s_idx in (1, 2) else 0.08) * math.cos(theta * 2.0)
        return cheek, crest, 0.0, 0.0

    # Ordered strictly from OCCIPUT (back, -Y connected to neck) -> BROW/ORBITS -> ELONGATED SNOUT TIP (forward, +Y)!
    cranium_st = [
        {"center": (0.0, sk_base_y - 0.6, sk_base_z - 0.25), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 1.85, "rv": 1.05},  # 0: Occipital base (connects to neck!)
        {"center": (0.0, sk_base_y + 0.9, sk_base_z + 0.25), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 2.75, "rv": 1.45},  # 1: Wide temporal & horn vault
        {"center": (0.0, sk_base_y + 2.4, sk_base_z + 0.45), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 2.35, "rv": 1.28},  # 2: Supraorbital brow ridge
        {"center": (0.0, sk_base_y + 4.1, sk_base_z + 0.55), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 1.45, "rv": 0.92},  # 3: Mid-maxilla bridge
        {"center": (0.0, sk_base_y + 5.7, sk_base_z + 0.62), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.98, "rv": 0.68},  # 4: Anterior nostril snout
        {"center": (0.0, sk_base_y + 6.6, sk_base_z + 0.52), "u_axis": (1, 0, 0), "v_axis": (0, 0, 1), "ru": 0.46, "rv": 0.38},  # 5: Premaxilla snout tip (+Y forward!)
    ]
    cranium = sv.loft_stations("DB_SkullCraniumForward", cranium_st, segs=18, mat=m_bone, profile_fn=dragon_cranium_profile)
    sv.add_modifiers(cranium, subsurf=1)
    parts.append(cranium)

    # Forward Nasal Horn on the Snout Tip (+Y)
    parts.append(sv.loft_curve_tube(
        "DB_ForwardNasalHorn",
        [(0.0, sk_base_y + 5.5, sk_base_z + 0.95), (0.0, sk_base_y + 6.3, sk_base_z + 1.55), (0.0, sk_base_y + 6.7, sk_base_z + 2.15)],
        [0.28, 0.16, 0.03], segs=8, mat=m_bone,
    ))

    for sx in (-1.0, 1.0):
        # Sculpted Supraorbital Brow Ridge & Zygomatic Cheek Arch framing deep unmistakable Eye Sockets facing forward-outward!
        brow_pts = [
            (sx * 2.55, sk_base_y + 0.9, sk_base_z + 0.35),
            (sx * 2.75, sk_base_y + 2.1, sk_base_z + 0.72),
            (sx * 2.05, sk_base_y + 3.4, sk_base_z + 0.45),
        ]
        cheek_pts = [
            (sx * 2.60, sk_base_y + 0.7, sk_base_z - 0.35),
            (sx * 2.55, sk_base_y + 2.1, sk_base_z - 0.48),
            (sx * 1.85, sk_base_y + 3.4, sk_base_z - 0.12),
        ]
        for tag, pts_b, r_b in (("Brow", brow_pts, [0.36, 0.42, 0.28]), ("Cheek", cheek_pts, [0.32, 0.28, 0.24])):
            bo = sv.loft_curve_tube(f"DB_Skull{tag}_{int(sx)}", pts_b, r_b, segs=9, mat=m_bone)
            sv.add_modifiers(bo, subsurf=1)
            parts.append(bo)

        # Colossal Elder-Dragon Crown Horns sweeping naturally BACKWARD & UPWARD (-Y / +-X / +Z) from the temporal cranium!
        horn_pts = [
            (sx * 2.05, sk_base_y + 0.8, sk_base_z + 0.75),
            (sx * 3.55, sk_base_y - 0.6, sk_base_z + 2.05),
            (sx * 4.95, sk_base_y - 2.4, sk_base_z + 3.85),
            (sx * 5.65, sk_base_y - 4.2, sk_base_z + 5.75),
            (sx * 5.05, sk_base_y - 5.6, sk_base_z + 7.35),
        ]
        ho = sv.loft_curve_tube(f"DB_CrownHorn_{int(sx)}", horn_pts, [0.72, 0.54, 0.38, 0.21, 0.045], segs=11, twist=1.2, mat=m_bone)
        sv.add_modifiers(ho, subsurf=1)
        parts.append(ho)

        # Secondary Cheek Spikes flaring outward & back
        parts.append(sv.loft_curve_tube(
            f"DB_JugalHorn_{int(sx)}",
            [(sx * 2.55, sk_base_y + 0.5, sk_base_z - 0.25), (sx * 3.85, sk_base_y - 0.6, sk_base_z - 0.15), (sx * 4.75, sk_base_y - 1.6, sk_base_z + 0.25)],
            [0.36, 0.22, 0.04], segs=8, mat=m_bone,
        ))

        # Roaring Open Lower Mandible Jaws hinging at the temporal joint (sk_base_y + 0.4) and extending FORWARD (+Y) & DOWN into the rocky earth flanks!
        mand_pts = [
            (sx * 2.55, sk_base_y + 0.4, sk_base_z - 0.45),
            (sx * 3.15, sk_base_y + 1.4, z_nth + 2.85),
            (sx * 3.20, sk_base_y + 3.0, z_nth + 1.05),
            (sx * 2.85, sk_base_y + 5.0, z_nth - 0.55),
            (sx * 2.35, sk_base_y + 6.4, z_nth - 1.15),
        ]
        mo = sv.loft_curve_tube(f"DB_LowerMandible_{int(sx)}", mand_pts, [0.62, 0.56, 0.52, 0.44, 0.30], segs=10, mat=m_bone)
        sv.add_modifiers(mo, subsurf=1)
        parts.append(mo)

        # Upper Maxillary Fangs curving down along the forward snout (all Z >= z_nth + 4.35m, far above the 1.85m knight!)
        for f_i, (fy_off, fx_w, flen) in enumerate(((1.8, 2.05, 0.72), (2.9, 1.65, 0.98), (4.0, 1.28, 0.86), (5.1, 0.92, 0.95), (6.0, 0.55, 0.68))):
            fy = sk_base_y + fy_off
            fz = sk_base_z - 0.12 + (fy_off / 6.5) * 0.35
            parts.append(sv.loft_curve_tube(
                f"DB_UpperFang_{int(sx)}_{f_i}",
                [(sx * fx_w, fy, fz), (sx * fx_w * 0.96, fy + 0.12, fz - flen)],
                [0.18, 0.025], segs=7, mat=m_bone,
            ))

        # Lower Mandible Fangs erupting upward from the grounded jawbones flanking the exit road (X = +-2.8m..3.1m)
        for f_i, (fy_off, fx_w, fz_b, flen) in enumerate(((3.2, 3.05, 1.05, 0.75), (4.4, 2.90, 0.25, 0.88), (5.6, 2.55, -0.10, 0.95))):
            parts.append(sv.loft_curve_tube(
                f"DB_LowerFang_{int(sx)}_{f_i}",
                [(sx * fx_w, sk_base_y + fy_off, z_nth + fz_b), (sx * (fx_w - 0.12), sk_base_y + fy_off + 0.10, z_nth + fz_b + flen)],
                [0.17, 0.025], segs=7, mat=m_bone,
            ))

    return sv.finalize_asset(
        "Hero_Dragon_Skeleton_Bridge",
        parts,
        coll=coll,
        world_loc=(p_mid.x, p_mid.y, 0.0),
        world_rot_z=bridge_rot_z,
        ground_to_zero=False,
    )


# ---------------------------------------------------------------------------
# 2. AUTHENTIC BRICK/STONE BLACKSMITH FORGE & CLOSED NE ARCHED GATEHOUSE
# ---------------------------------------------------------------------------
def build_blacksmith_and_ne_arch(coll, mats):
    print("[Phase B] Sculpting Authentic Brick/Stone Hero_Blacksmith_Forge (Recessed Firebox, Bellows, Tongs, Quench Barrel) & NE Arch...")
    m_stone = mats["MossyCobblestone"]
    m_brick = mats["KilnedForgeBrick"]
    m_oak = mats["AgedDarkOak"]
    m_cb_oak = mats["WeatheredCrateBarrelOak"]
    m_plaster = mats["WeatheredPlaster"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]
    m_leather = mats["WeatheredCrateBarrelOak"]
    m_water = mats["VillageWaterSurface"]

    parts = []
    # Broad paved stone foundation apron (11.2m x 7.0m, deeply grounded)
    parts.append(sv.make_oriented_box("BF_Foundation", (0.0, 0.0, -0.12), (11.2, 7.0, 0.88), mat=m_stone, bevel=0.03))

    # Enclosed Smithy Workshop House on East half (X in [0.8 .. 5.0])
    parts.append(sv.make_oriented_box("BF_ShopPlinth", (2.90, 0.20, 0.68), (4.20, 5.60, 0.76), mat=m_stone, bevel=0.025))
    parts.append(sv.make_oriented_box("BF_ShopBody", (2.90, 0.20, 2.52), (4.05, 5.45, 3.05), mat=m_plaster, bevel=0.02))
    for sx in (0.90, 4.90):
        for sy in (-2.50, 2.90):
            parts.append(sv.make_oriented_box(f"BF_Corner_{sx:.1f}_{sy:.1f}", (sx, sy, 2.30), (0.24, 0.24, 3.95), mat=m_oak))
    parts.extend(sv.build_arched_door("BF_Door", -2.52, 0.32, 1.32, 2.38, m_oak, m_iron, m_stone, offset_x=2.75))
    parts.extend(sv.build_recessed_window("BF_WinF", (4.15, -2.52, 2.32), "-Y", 0.96, 1.08, m_oak, m_glow, shuttered=True))
    parts.extend(sv.build_recessed_window("BF_WinE", (4.94, 0.20, 2.35), "+X", 1.25, 1.15, m_oak, m_glow))

    shop_roof = sv.build_pitched_layered_roof("BF_ShopRoof", 4.3, 5.7, 4.02, 5.95, overhang=0.48, courses=7, mat_shingle=m_roof, mat_timber=m_oak)
    for p in shop_roof:
        p.location.x += 2.90
        p.location.y += 0.20
    parts.extend(shop_roof)

    # Open-Fronted Extended Forge Porch Canopy (X in [-5.2 .. +0.9])
    for idx, (px, py) in enumerate(((-4.95, -2.85), (-2.15, -2.85), (0.55, -2.85), (-4.95, 2.85), (0.55, 2.85))):
        hp = 3.15 if py < 0 else 4.05
        parts.append(sv.make_oriented_box(f"BF_Plinth_{idx}", (px, py, 0.48), (0.42, 0.42, 0.34), mat=m_stone))
        parts.append(sv.make_oriented_box(f"BF_Post_{idx}", (px, py, 0.32 + hp * 0.5), (0.26, 0.26, hp), mat=m_oak))
    parts.append(sv.make_oriented_box("BF_PorchDeck", (-2.15, 0.02, 3.68), (6.05, 6.15, 0.10), rot_deg=(8.8, 0.0, 0.0), mat=m_oak))
    for ci in range(8):
        t = (ci + 0.5) / 8.0
        parts.append(sv.make_oriented_box(
            f"BF_PorchShingle_{ci}", (-2.15, -2.98 + t * 6.02, 3.24 + t * 0.94 + 0.05),
            (6.18, 0.92, 0.065), rot_deg=(8.8, 0.0, 0.0), mat=m_roof, bevel=0.012
        ))

    # --- TRUE RECESSED STONE & FIREBRICK FORGE FURNACE ('Forjă adevărată din piatră/cărămidă cu vatră adâncită') ---
    fx, fy = -1.75, 1.85
    # Heavy stone lower plinth + stepped brick hearth table (Z = 0.32 .. 1.12m)
    parts.append(sv.make_oriented_box("BF_ForgeStoneBase", (fx, fy, 0.68), (2.75, 1.95, 0.78), mat=m_stone, bevel=0.03))
    parts.append(sv.make_oriented_box("BF_ForgeBrickTable", (fx, fy, 1.14), (2.86, 2.05, 0.18), mat=m_brick, bevel=0.02))

    # Deep Recessed Firebox Walls (Left, Right & Back firebrick walls framing a hollow 1.55m x 1.15m recessed fire chamber!)
    parts.append(sv.make_oriented_box("BF_FireboxWallL", (fx - 1.05, fy + 0.05, 1.88), (0.62, 1.75, 1.35), mat=m_brick, bevel=0.02))
    parts.append(sv.make_oriented_box("BF_FireboxWallR", (fx + 1.05, fy + 0.05, 1.88), (0.62, 1.75, 1.35), mat=m_brick, bevel=0.02))
    parts.append(sv.make_oriented_box("BF_FireboxBack", (fx, fy + 0.68, 1.95), (1.55, 0.52, 1.50), mat=m_brick, bevel=0.02))
    # Front Raised Brick Curb Lip holding the coals inside the recessed basin
    parts.append(sv.make_oriented_box("BF_FireboxCurb", (fx, fy - 0.76, 1.32), (1.56, 0.24, 0.24), mat=m_brick, bevel=0.018))

    # Brick Segmental Arch Voussoirs spanning the front of the recessed firebox (Z = 2.28..2.65m)
    for ai in range(7):
        ang = math.radians(-52.0 + (104.0 * ai) / 6.0)
        ax = fx + math.sin(ang) * 0.88
        az = 1.95 + math.cos(ang) * 0.68
        parts.append(sv.make_oriented_box(
            f"BF_FireArchBrick_{ai}", (ax, fy - 0.62, az), (0.34, 0.48, 0.28),
            rot_deg=(0.0, math.degrees(ang), 0.0), mat=m_brick, bevel=0.014
        ))

    # Tapered Brick Smoke Hood + Solid Tall Brick-and-Stone Chimney Stack rising cleanly above the roof!
    parts.append(sv.make_oriented_box("BF_BrickHood", (fx, fy + 0.08, 3.05), (2.55, 1.75, 1.05), taper_top=0.50, mat=m_brick, bevel=0.025))
    parts.append(sv.make_oriented_box("BF_ChimneyShaft", (fx, fy + 0.22, 5.15), (1.22, 1.22, 3.45), mat=m_brick, bevel=0.025))
    parts.append(sv.make_oriented_box("BF_ChimneyStoneBand", (fx, fy + 0.22, 4.35), (1.34, 1.34, 0.24), mat=m_stone, bevel=0.02))
    parts.append(sv.make_oriented_box("BF_ChimneyCrown", (fx, fy + 0.22, 6.95), (1.42, 1.42, 0.28), mat=m_stone, bevel=0.02))

    # 3D Heaped Bed of Dark Charcoal Lumps + Glowing Incandescent Ember Chunks + Stylized 3D Flame Tongues inside Firebox!
    rng_f = np.random.default_rng(771)
    # Base glowing coal mound
    coal_bed = sv.loft_stations("BF_IncandescentBed", [
        {"center": (fx, fy - 0.05, 1.22), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.72, "rv": 0.56},
        {"center": (fx, fy - 0.02, 1.44), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.54, "rv": 0.42},
        {"center": (fx, fy + 0.02, 1.54), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.24, "rv": 0.18},
    ], segs=14, mat=m_glow)
    parts.append(coal_bed)

    # 22 sculpted dark charcoal & white-hot ember chunks scattered across the coal bed
    for ci in range(22):
        ang = float(rng_f.uniform(0, 6.28))
        rad_c = float(rng_f.uniform(0.08, 0.62))
        cx_c = fx + math.cos(ang) * rad_c
        cy_c = fy - 0.05 + math.sin(ang) * rad_c * 0.75
        cz_c = 1.38 + (1.0 - rad_c / 0.68) * 0.15
        is_hot = (ci % 3 != 0) or (rad_c < 0.34)
        parts.append(sv.make_oriented_box(
            f"BF_CoalChunk_{ci}", (cx_c, cy_c, cz_c),
            (float(rng_f.uniform(0.11, 0.20)), float(rng_f.uniform(0.09, 0.18)), float(rng_f.uniform(0.08, 0.14))),
            rot_deg=(float(rng_f.uniform(-25, 25)), float(rng_f.uniform(-25, 25)), float(rng_f.uniform(0, 180))),
            mat=m_glow if is_hot else m_iron,
            bevel=0.025,
        ))

    # 5 Sculpted Stylized 3D Licking Flame Tongues curling upward inside the firebox!
    flame_specs = [
        (0.0, 0.0, 0.62, 0.18),
        (-0.26, -0.08, 0.48, 0.14),
        (0.24, -0.06, 0.52, 0.15),
        (-0.14, 0.16, 0.55, 0.14),
        (0.18, 0.14, 0.44, 0.12),
    ]
    for fl_i, (ox, oy, fh, fr) in enumerate(flame_specs):
        sway_x = 0.09 * (1 if fl_i % 2 == 0 else -1)
        fl_pts = [
            (fx + ox, fy + oy, 1.44),
            (fx + ox + sway_x, fy + oy + 0.04, 1.44 + fh * 0.45),
            (fx + ox - sway_x * 0.6, fy + oy + 0.08, 1.44 + fh * 0.82),
            (fx + ox + sway_x * 0.3, fy + oy + 0.10, 1.44 + fh),
        ]
        parts.append(sv.loft_curve_tube(f"BF_StylizedFlame_{fl_i}", fl_pts, [fr, fr * 0.72, fr * 0.35, 0.015], segs=8, mat=m_glow))

    # Iron poker rod & glowing heated bar sticking out of the coals
    parts.append(sv.make_beam_between("BF_FirePoker", (fx + 0.15, fy - 0.15, 1.46), (fx + 0.45, fy - 1.25, 1.15), 0.035, 0.035, mat=m_iron, bevel=0.0))

    # --- DOUBLE-CHAMBERED BLACKSMITH BELLOWS ('Foale') ON WEST SIDE OF FORGE (X = -3.95, Y = 1.75) ---
    bx_bel, by_bel = -3.95, 1.80
    # Timber support frame
    for sy_b in (-0.48, 0.48):
        parts.append(sv.make_oriented_box(f"BF_BellowPost_{sy_b:.2f}", (bx_bel - 0.45, by_bel + sy_b, 0.92), (0.14, 0.14, 1.25), mat=m_oak))
    # Teardrop wooden bottom/center/top bellows paddles + accordion pleated leather chambers + iron blast nozzle entering firebox!
    for pz_b, tilt_y in ((1.12, -8.0), (1.42, 0.0), (1.72, 10.0)):
        parts.append(sv.make_oriented_box(
            f"BF_BellowPaddle_{pz_b:.2f}", (bx_bel, by_bel, pz_b),
            (1.38, 0.88, 0.06), rot_deg=(0.0, tilt_y, 0.0), taper_top=0.85, mat=m_oak, bevel=0.012
        ))
    for pleat_z in (1.20, 1.32, 1.50, 1.62):
        parts.append(sv.loft_stations(f"BF_BellowLeather_{pleat_z:.2f}", [
            {"center": (bx_bel - 0.55, by_bel, pleat_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.38, "rv": 0.08},
            {"center": (bx_bel + 0.48, by_bel, pleat_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.16, "rv": 0.07},
        ], segs=10, mat=m_leather))
    # Forged-iron tuyere blast pipe feeding air straight into left firebox wall + pumping lever pole!
    parts.append(sv.make_beam_between("BF_TuyerePipe", (bx_bel + 0.58, by_bel, 1.42), (fx - 1.25, by_bel, 1.42), 0.11, 0.11, mat=m_iron))
    parts.append(sv.make_beam_between("BF_BellowLever", (bx_bel - 0.65, by_bel, 1.85), (bx_bel + 0.15, by_bel - 0.85, 1.45), 0.08, 0.08, mat=m_oak))

    # --- ANVIL ON OAK STUMP + RED-HOT STEEL BLADE + TONGS ('Clești') + HAMMER + DETAILED QUENCHING BARREL ('Butoi de călire') ---
    ax_s, ay_s = -1.75, -0.55
    parts.append(sv.loft_curve_tube("BF_AnvilStump", [(ax_s, ay_s, 0.30), (ax_s, ay_s, 0.96)], [0.38, 0.33], segs=12, root_flare=0.25, mat=m_oak))
    parts.append(sv.make_oriented_box("BF_AnvilFoot", (ax_s, ay_s, 1.04), (0.54, 0.34, 0.16), taper_top=0.72, mat=m_iron))
    parts.append(sv.make_oriented_box("BF_AnvilBody", (ax_s, ay_s, 1.24), (0.68, 0.28, 0.26), mat=m_iron))
    parts.append(sv.loft_stations("BF_AnvilHorn", [
        {"center": (ax_s + 0.34, ay_s, 1.26), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.12, "rv": 0.11},
        {"center": (ax_s + 0.74, ay_s, 1.28), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.02, "rv": 0.02},
    ], segs=10, mat=m_iron))

    # Glowing Red-Hot Forged Sword Blank on Anvil + Blacksmith Cross-Peen Hammer + Forged Iron Tongs ('clești')!
    parts.append(sv.make_oriented_box("BF_HotIngot", (ax_s + 0.05, ay_s + 0.02, 1.38), (0.52, 0.07, 0.025), rot_deg=(0, 0, 14), mat=m_glow, bevel=0.004))
    # Tongs gripping the hot ingot
    parts.append(sv.make_beam_between("BF_TongA", (ax_s - 0.18, ay_s - 0.04, 1.38), (ax_s - 0.65, ay_s - 0.32, 1.36), 0.025, 0.025, mat=m_iron, bevel=0.0))
    parts.append(sv.make_beam_between("BF_TongB", (ax_s - 0.18, ay_s + 0.02, 1.38), (ax_s - 0.62, ay_s - 0.20, 1.36), 0.025, 0.025, mat=m_iron, bevel=0.0))
    # Smith's Hammer resting on anvil heel
    parts.append(sv.make_oriented_box("BF_HammerHaft", (ax_s - 0.20, ay_s + 0.08, 1.39), (0.04, 0.36, 0.04), rot_deg=(0, 0, -24), mat=m_oak, bevel=0.004))
    parts.append(sv.make_oriented_box("BF_HammerHead", (ax_s - 0.13, ay_s + 0.22, 1.40), (0.15, 0.07, 0.07), rot_deg=(0, 0, -24), mat=m_iron, bevel=0.006))

    # Detailed 14-Stave Riveted-Iron Water Quenching Barrel ('butoi de călire lângă nicovală') right beside the anvil!
    parts.extend(sv.build_detailed_stave_barrel(
        "BF_QuenchBarrel", (ax_s + 0.95, ay_s - 0.25, 0.32), 1.05, m_cb_oak, m_iron, rot_z_deg=18.0, open_top_water_mat=m_water
    ))
    # Second closed supply barrel & detailed framed tool crate under porch
    parts.extend(sv.build_detailed_stave_barrel("BF_SupplyBarrel", (-4.35, -1.85, 0.32), 0.98, m_cb_oak, m_iron, rot_z_deg=-32.0))
    parts.extend(sv.build_detailed_framed_crate("BF_IronCrate", (-4.30, -0.85, 0.32), (0.74, 0.74, 0.68), 14.0, m_cb_oak, m_iron))

    # Smithy Wall Tool Board (hanging tongs, hammers & forged blades on shop west wall X = +0.86)
    parts.append(sv.make_oriented_box("BF_ToolRackBar", (0.84, 0.35, 1.95), (0.08, 2.25, 0.14), mat=m_oak))
    for ti, ty_t in enumerate((-0.45, -0.05, 0.35, 0.75, 1.15)):
        if ti % 2 == 0:
            # Hanging iron tongs
            parts.append(sv.make_beam_between(f"BF_WallTongL_{ti}", (0.80, ty_t - 0.04, 1.95), (0.78, ty_t - 0.08, 1.28), 0.028, 0.028, mat=m_iron, bevel=0.0))
            parts.append(sv.make_beam_between(f"BF_WallTongR_{ti}", (0.80, ty_t + 0.04, 1.95), (0.78, ty_t + 0.08, 1.28), 0.028, 0.028, mat=m_iron, bevel=0.0))
        else:
            # Hanging smithing hammer
            parts.append(sv.make_oriented_box(f"BF_WallHamHaft_{ti}", (0.79, ty_t, 1.65), (0.04, 0.04, 0.52), mat=m_oak))
            parts.append(sv.make_oriented_box(f"BF_WallHamHead_{ti}", (0.79, ty_t, 1.92), (0.08, 0.22, 0.08), mat=m_iron))

    # Stacked Split Firewood Pile under East eaves (X = +5.25)
    for row in range(4):
        for li in range(5 - (row % 2)):
            ly = -0.95 + li * 0.32 + (row % 2) * 0.16
            lz = 0.44 + row * 0.25
            parts.append(sv.loft_stations(f"BF_Firewood_{row}_{li}", [
                {"center": (4.95, ly, lz), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.13, "rv": 0.13},
                {"center": (5.85, ly, lz), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.12, "rv": 0.12},
            ], segs=8, mat=m_oak))

    bf_x, bf_y = sv.BLACKSMITH_XY
    bf_z = sv.sample_height(bf_x, bf_y)
    sv.finalize_asset(
        "Hero_Blacksmith_Forge",
        parts,
        coll=coll,
        world_loc=(bf_x, bf_y, bf_z - 0.30),
        world_rot_z=math.radians(6.0),
        ground_to_zero=False,
    )

    # --- COMPLETE REBUILD: FORTIFIED NE ARCHED STONE-AND-TIMBER BRIDGE GATEHOUSE (29.5, 35.5) ---
    # Spans bank-to-bank (25.0m total length, yl in [-12.5 .. +12.5]) from dry Village road (Z=0.54m)
    # across the NE River channel (water at Z=-1.45m, riverbed Z=-4.5m) onto the dry NE Forest bank (Z=0.38m),
    # with deep-rooted V-prow cutwater piers, continuous masonry barrel-vault arch, smooth arched cobblestone deck,
    # tie-in wing walls meeting Palisade_SE_East with zero gaps, and a locked half-timbered gatehouse tower!
    m_fstone = mats["MossyForestStone"]
    ne_parts = []
    ne_rot_rad = math.radians(-38.0)

    def bridge_deck_z(yl):
        # Smooth C1-continuous arched roadway deck: 0.45m at Village entry (-12.5) -> 2.18m crown (0.0) -> 0.30m at NE bank (+12.5)
        u = max(0.0, min(1.0, (yl + 12.5) / 25.0))
        base_lin = 0.45 * (1.0 - u) + 0.30 * u
        arch_rise = 1.80 * (math.sin(u * math.pi) ** 1.15)
        return base_lin + arch_rise

    def arch_intrados_z(yl):
        # Clear river-spanning masonry barrel-vault underside for yl in [-5.8 .. +5.8] (crown at Z=+1.58m, well above -1.45m water!)
        ay = min(1.0, abs(yl) / 5.8)
        return -1.40 + 2.98 * math.sqrt(max(0.0, 1.0 - ay * ay))

    bridge_half_w = 2.35  # 4.70m total masonry width, 3.82m clear cobblestone roadway between parapets!

    # 1) Continuous Watertight Masonry Bridge Spandrel Body + Barrel-Vault Arch + Smooth Arched Roadway Deck!
    #    Built as a clean longitudinal bmesh extrusion along 29 stations so ZERO stepped staircase blocks or gaps exist!
    y_stations = np.linspace(-12.5, 12.5, 33)
    bm_br = bmesh.new()
    sec_rings = []
    for yl in y_stations:
        yl_f = float(yl)
        z_top = bridge_deck_z(yl_f)
        # Outside the 11.6m central river arch (|yl| >= 5.8), masonry plunges solidly down to Z=-4.85m (deep below riverbed & banks!)
        z_bot = arch_intrados_z(yl_f) if abs(yl_f) < 5.8 else -4.85
        # 8-vertex closed cross-section: flat road crown, beveled curb shoulders, vertical stone facades, vaulted underside
        ring = [
            bm_br.verts.new((-bridge_half_w, yl_f, z_bot)),
            bm_br.verts.new(( bridge_half_w, yl_f, z_bot)),
            bm_br.verts.new(( bridge_half_w, yl_f, z_top - 0.04)),
            bm_br.verts.new(( bridge_half_w - 0.12, yl_f, z_top)),
            bm_br.verts.new((-bridge_half_w + 0.12, yl_f, z_top)),
            bm_br.verts.new((-bridge_half_w, yl_f, z_top - 0.04)),
        ]
        sec_rings.append(ring)

    n_ring = len(sec_rings[0])
    for si in range(len(sec_rings) - 1):
        r0, r1 = sec_rings[si], sec_rings[si + 1]
        for k in range(n_ring):
            nk = (k + 1) % n_ring
            bm_br.faces.new((r0[k], r0[nk], r1[nk], r1[k]))
    bm_br.faces.new(list(reversed(sec_rings[0])))
    bm_br.faces.new(sec_rings[-1])
    br_core = sv.new_mesh_object("NE_MasonryArchCore", bm_br, mat=m_stone)
    sv.add_modifiers(br_core, bevel_width=0.022, weighted_normal=True)
    ne_parts.append(br_core)

    # 2) Projecting Radial Cut-Stone Arch Voussoir Rings & Central Keystone on Both River Facades (East +X & West -X)
    n_vous = 15
    for vi in range(n_vous):
        t_v = (vi + 0.5) / float(n_vous)
        ang = math.pi * (1.0 - t_v)  # pi -> 0 across [-5.8 .. +5.8]
        vy = math.cos(ang) * 5.65
        vz = -1.40 + math.sin(ang) * 3.05
        is_keystone = (vi == n_vous // 2)
        v_thick = 0.58 if is_keystone else 0.46
        v_width = 5.02 if is_keystone else 4.90
        ne_parts.append(sv.make_oriented_box(
            f"NE_ArchVoussoir_{vi}",
            (0.0, vy, vz),
            (v_width, 0.78, v_thick),
            rot_deg=(math.degrees(ang - math.pi * 0.5), 0.0, 0.0),
            mat=m_fstone if is_keystone else m_stone,
            bevel=0.022,
        ))

    # 3) Deep-Rooted V-Prowed Stone Cutwater River Piers (Starlings) at yl = +-6.35m plunging to Z = -4.95m!
    for sy_p in (-1.0, 1.0):
        py_c = sy_p * 6.35
        pz_top = bridge_deck_z(py_c) + 0.12
        for sx_p in (-1.0, 1.0):
            # Pointed triangular cutwater buttress projecting upstream (-X) and downstream (+X)
            bm_cw = bmesh.new()
            x_in = sx_p * (bridge_half_w - 0.10)
            x_tip = sx_p * (bridge_half_w + 0.95)
            p_base = [
                bm_cw.verts.new((x_in, py_c - 1.15, -4.95)),
                bm_cw.verts.new((x_tip, py_c, -4.95)),
                bm_cw.verts.new((x_in, py_c + 1.15, -4.95)),
            ]
            p_top = [
                bm_cw.verts.new((x_in, py_c - 0.95, pz_top)),
                bm_cw.verts.new((x_tip * 0.92, py_c, pz_top - 0.15)),
                bm_cw.verts.new((x_in, py_c + 0.95, pz_top)),
            ]
            if sx_p < 0:
                p_base.reverse()
                p_top.reverse()
            for k in range(3):
                nk = (k + 1) % 3
                bm_cw.faces.new((p_base[k], p_base[nk], p_top[nk], p_top[k]))
            bm_cw.faces.new(list(reversed(p_base)))
            bm_cw.faces.new(p_top)
            cw_o = sv.new_mesh_object(f"NE_Cutwater_{int(sy_p)}_{int(sx_p)}", bm_cw, mat=m_fstone)
            sv.add_modifiers(cw_o, bevel_width=0.025, weighted_normal=True)
            ne_parts.append(cw_o)

    # 4) Continuous Arched Stone Bridge Parapet Walls + Beveled Stone Coping + Entry Terminal Pilasters & Tie-In Wing Walls!
    parapet_segs = 12
    for sx in (-1.0, 1.0):
        px = sx * (bridge_half_w - 0.22)
        for pi in range(parapet_segs):
            y0 = -11.8 + (23.6 * pi) / parapet_segs
            y1 = -11.8 + (23.6 * (pi + 1)) / parapet_segs
            z0 = bridge_deck_z(y0)
            z1 = bridge_deck_z(y1)
            ne_parts.append(sv.make_beam_between(f"NE_Parapet_{int(sx)}_{pi}", (px, y0, z0 + 0.44), (px, y1, z1 + 0.44), 0.42, 0.96, mat=m_stone, bevel=0.018))
            ne_parts.append(sv.make_beam_between(f"NE_Coping_{int(sx)}_{pi}", (px, y0 - 0.03, z0 + 0.95), (px, y1 + 0.03, z1 + 0.95), 0.52, 0.14, mat=m_fstone, bevel=0.016))

        # Flared stone entry pillars at Village (-11.8) & NE (+11.8) ends
        for sy_e, end_y in ((-1, -11.85), (1, 11.85)):
            ez = bridge_deck_z(end_y)
            ne_parts.append(sv.make_oriented_box(f"NE_EndPillar_{int(sx)}_{sy_e}", (sx * (bridge_half_w - 0.10), end_y, ez - 0.40), (0.78, 0.78, 3.25), mat=m_fstone, bevel=0.025))
            ne_parts.append(sv.make_oriented_box(f"NE_EndCap_{int(sx)}_{sy_e}", (sx * (bridge_half_w - 0.10), end_y, ez + 1.28), (0.92, 0.92, 0.22), taper_top=0.72, mat=m_stone, bevel=0.018))

    # Grounded SE & SW Stone Wing-Walls sealing the bridge embankment & tying directly into Palisade_SE_East at world (25.6, 26.4)!
    ne_parts.append(sv.make_beam_between("NE_SE_PalisadeTieWing", (bridge_half_w - 0.15, -8.2, -1.20), (bridge_half_w + 1.45, -10.4, -1.20), 0.68, 5.40, mat=m_stone, bevel=0.025))
    ne_parts.append(sv.make_beam_between("NE_SW_RiverBankWing", (-bridge_half_w + 0.15, -8.2, -1.20), (-bridge_half_w - 1.35, -9.8, -1.20), 0.68, 5.10, mat=m_stone, bevel=0.025))

    # 5) Fortified Medieval Stone-and-Timber Gatehouse Tower astride the Bridge Crown (yl in [+0.6 .. +4.4])
    gh_y = 2.50
    gh_z = bridge_deck_z(gh_y)  # ~2.09m
    # Twin massive stone gatehouse bastion towers flanking the roadway (plunging all the way to Z=-4.95m riverbed!)
    for sx in (-1.0, 1.0):
        tx = sx * 2.48
        bast_top = gh_z + 4.05
        bast_bot = -4.95
        ne_parts.append(sv.make_oriented_box(f"NE_GateBastion_{int(sx)}", (tx, gh_y, (bast_top + bast_bot) * 0.5), (1.36, 3.85, bast_top - bast_bot), mat=m_stone, bevel=0.028))
        ne_parts.append(sv.make_oriented_box(f"NE_BastionBelt_{int(sx)}", (tx, gh_y, gh_z + 3.95), (1.50, 4.00, 0.24), mat=m_fstone, bevel=0.020))
        # Timber corbels supporting upper overhanging watch-chamber
        for cy_off in (-1.35, 0.0, 1.35):
            ne_parts.append(sv.make_beam_between(
                f"NE_Corbel_{int(sx)}_{cy_off:.1f}",
                (sx * 1.85, gh_y + cy_off, gh_z + 3.35),
                (sx * 1.45, gh_y + cy_off, gh_z + 4.15),
                0.20, 0.22, mat=m_oak,
            ))

    # Stone Portal Archway spanning between the twin gatehouse bastions (clear opening 3.60m wide x 3.40m tall)
    for ai in range(9):
        ang = math.radians(-70.0 + (140.0 * ai) / 8.0)
        ax = math.sin(ang) * 2.02
        az = gh_z + 2.15 + math.cos(ang) * 1.42
        ne_parts.append(sv.make_oriented_box(
            f"NE_PortalArch_{ai}", (ax, gh_y - 1.55, az), (0.58, 0.76, 0.46),
            rot_deg=(0.0, math.degrees(ang), 0.0), mat=m_fstone, bevel=0.018,
        ))
    ne_parts.append(sv.make_oriented_box("NE_PortalSpandrel", (0.0, gh_y, gh_z + 3.78), (4.10, 3.75, 0.62), mat=m_stone, bevel=0.022))

    # Half-Timbered Upper Guardhouse Watch-Chamber above the Portal (Z = gh_z + 4.10 .. gh_z + 6.55)
    ch_z0 = gh_z + 4.08
    ch_h = 2.45
    ne_parts.append(sv.make_oriented_box("NE_WatchChamber", (0.0, gh_y, ch_z0 + ch_h * 0.5), (6.15, 4.15, ch_h), mat=m_plaster, bevel=0.020))
    for sx in (-3.06, -1.05, 1.05, 3.06):
        for sy_f in (-2.06, 2.06):
            ne_parts.append(sv.make_oriented_box(f"NE_TimberStud_{sx:.1f}_{sy_f:.1f}", (sx, gh_y + sy_f, ch_z0 + ch_h * 0.5), (0.20, 0.20, ch_h + 0.08), mat=m_oak))
    for hz in (ch_z0 + 0.08, ch_z0 + ch_h - 0.08):
        ne_parts.append(sv.make_oriented_box(f"NE_BeamF_{hz:.2f}", (0.0, gh_y - 2.07, hz), (6.32, 0.18, 0.18), mat=m_oak))
        ne_parts.append(sv.make_oriented_box(f"NE_BeamB_{hz:.2f}", (0.0, gh_y + 2.07, hz), (6.32, 0.18, 0.18), mat=m_oak))
    # Glowing narrow watch windows overlooking the village approach
    for wx_w in (-1.95, 0.0, 1.95):
        ne_parts.extend(sv.build_recessed_window(f"NE_WatchWin_{wx_w:.1f}", (wx_w, gh_y - 2.07, ch_z0 + 1.25), "-Y", 0.72, 0.98, m_oak, m_glow))

    # Pitched Layered-Shingle Gatehouse Gable Roof oriented crosswise across the bridge
    gh_roof = sv.build_pitched_layered_roof("NE_GateRoof", 4.35, 6.35, ch_z0 + ch_h, ch_z0 + ch_h + 2.25, overhang=0.46, courses=7, mat_shingle=m_roof, mat_timber=m_oak)
    for p in gh_roof:
        p.rotation_euler.z += math.radians(90.0)
        p.location.y += gh_y
    ne_parts.extend(gh_roof)

    # 6) Sealed Heavy Double Oak-Plank Gate Doors + Iron Strap Hinges + Lowered Wrought-Iron Portcullis (100% impassable NE border!)
    gate_y = gh_y - 0.35
    for leaf_s in (-1.0, 1.0):
        ne_parts.append(sv.make_oriented_box(f"NE_OakGateLeaf_{int(leaf_s)}", (leaf_s * 0.92, gate_y + 0.28, gh_z + 1.62), (1.82, 0.16, 3.40), mat=m_oak, bevel=0.014))
        for hz_s in (gh_z + 0.65, gh_z + 1.65, gh_z + 2.65):
            ne_parts.append(sv.make_oriented_box(f"NE_GateStrap_{int(leaf_s)}_{hz_s:.1f}", (leaf_s * 0.95, gate_y + 0.18, hz_s), (1.72, 0.05, 0.11), mat=m_iron, bevel=0.005))
    ne_parts.append(sv.make_oriented_box("NE_GateLockBar", (0.0, gate_y + 0.14, gh_z + 1.48), (3.55, 0.14, 0.18), mat=m_oak, bevel=0.010))

    for gi in range(9):
        gx = -1.68 + gi * 0.42
        ne_parts.append(sv.make_oriented_box(f"NE_PortcullisBar_{gi}", (gx, gate_y - 0.22, gh_z + 1.72), (0.11, 0.11, 3.55), mat=m_iron))
    for gz_c in (gh_z + 0.72, gh_z + 1.72, gh_z + 2.72):
        ne_parts.append(sv.make_oriented_box(f"NE_PortcullisCross_{gz_c:.1f}", (0.0, gate_y - 0.22, gz_c), (3.65, 0.16, 0.12), mat=m_iron))

    sv.finalize_asset(
        "Hero_NE_Arched_BridgeGate",
        ne_parts,
        coll=coll,
        world_loc=(sv.NE_ARCH_XY[0], sv.NE_ARCH_XY[1], 0.0),
        world_rot_z=ne_rot_rad,
        ground_to_zero=False,
    )


# ---------------------------------------------------------------------------
# 3. MAGE TOWER & GRAND HILL STAIRCASE (VEST, EXPANDED Z=5.60m PLATEAU)
# ---------------------------------------------------------------------------
def build_mage_tower_and_stairs(coll, mats):
    print("[Phase B] Sculpting Hero_Mage_Tower & Grand Hero_MageHill_Staircase (Vest)...")
    m_stone = mats["MossyCobblestone"]
    m_fstone = mats["MossyForestStone"]
    m_plaster = mats["WeatheredPlaster"]
    m_oak = mats["AgedDarkOak"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]
    m_arcane = mats["ArcaneCrystalGlow"]

    parts = []

    # 1. Hollow Lower Sanctum Wall (C-arc from +X doorway jamb around back to -X doorway jamb, z=-0.55..3.45m)
    #    giving a spacious 7.7m-diameter (r=3.85m), 5.2m-tall enterable interior with a 2.30m wide open doorway at -Y!
    door_half_w = 1.15
    door_top_z = 3.42
    r_in = 3.85
    wall_levels = [
        (-0.55, 4.72),
        ( 0.26, 4.62),
        ( 1.95, 4.50),
        ( 3.42, 4.38),
    ]
    n_arc = 28
    bm_wall = bmesh.new()
    in_rings = []
    out_rings = []
    for wz, r_out in wall_levels:
        ang_in = math.asin(min(0.95, door_half_w / r_in))
        ang_out = math.asin(min(0.95, door_half_w / r_out))
        t_in0 = -math.pi * 0.5 + ang_in
        t_in1 = math.pi * 1.5 - ang_in
        t_out0 = -math.pi * 0.5 + ang_out
        t_out1 = math.pi * 1.5 - ang_out

        ir = []
        orr = []
        for ai in range(n_arc + 1):
            ft = ai / float(n_arc)
            ti = t_in0 + (t_in1 - t_in0) * ft
            to = t_out0 + (t_out1 - t_out0) * ft
            ir.append(bm_wall.verts.new((math.cos(ti) * r_in, math.sin(ti) * r_in, wz)))
            orr.append(bm_wall.verts.new((math.cos(to) * r_out, math.sin(to) * r_out, wz)))
        in_rings.append(ir)
        out_rings.append(orr)

    for li in range(len(wall_levels) - 1):
        ir0, ir1 = in_rings[li], in_rings[li + 1]
        or0, or1 = out_rings[li], out_rings[li + 1]
        for ai in range(n_arc):
            # Outer wall face (outward normal)
            bm_wall.faces.new((or0[ai], or0[ai + 1], or1[ai + 1], or1[ai]))
            # Inner sanctum wall face (inward normal facing chamber center)
            bm_wall.faces.new((ir0[ai + 1], ir0[ai], ir1[ai], ir1[ai + 1]))
        # Right & Left doorway vertical stone jamb reveal faces
        bm_wall.faces.new((ir0[0], or0[0], or1[0], ir1[0]))
        bm_wall.faces.new((or0[-1], ir0[-1], ir1[-1], or1[-1]))

    # Top lintel ring cap & bottom sill ring cap
    for ai in range(n_arc):
        bm_wall.faces.new((out_rings[-1][ai], out_rings[-1][ai + 1], in_rings[-1][ai + 1], in_rings[-1][ai]))
        bm_wall.faces.new((in_rings[0][ai], in_rings[0][ai + 1], out_rings[0][ai + 1], out_rings[0][ai]))

    bmesh.ops.recalc_face_normals(bm_wall, faces=bm_wall.faces)
    lower_shell = sv.new_mesh_object("MT_SanctumLowerWalls", bm_wall, mat=m_stone)
    sv.add_modifiers(lower_shell, bevel_width=0.018, weighted_normal=True)
    parts.append(lower_shell)

    # 2. Upper Tower Drum (z=3.38m -> 12.15m) + Interior Sanctum Ceiling Slab closing overhead at z=5.45m
    upper_st = [
        {"center": (0, 0, 3.38),  "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 4.38, "rv": 4.38},
        {"center": (0, 0, 5.45),  "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 4.18, "rv": 4.18},
        {"center": (0, 0, 6.75),  "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 3.25, "rv": 3.25},
        {"center": (0, 0, 12.15), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.88, "rv": 2.88},
    ]
    upper_shaft = sv.loft_stations("MT_UpperShaft", upper_st, segs=18, mat=m_stone)
    sv.add_modifiers(upper_shaft, bevel_width=0.02, weighted_normal=True)
    parts.append(upper_shaft)

    # Walkable Stone Sanctum Floor + Smooth Doorway Threshold Slab (z = 0.26m flush with top step!)
    parts.append(sv.loft_stations("MT_SanctumFloor", [
        {"center": (0, 0, -0.55), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 4.25, "rv": 4.25},
        {"center": (0, 0,  0.26), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 4.25, "rv": 4.25},
    ], segs=24, mat=m_stone))
    parts.append(sv.make_oriented_box("MT_DoorThreshold", (0.0, -4.05, 0.08), (2.75, 1.35, 0.36), mat=m_fstone, bevel=0.02))

    # 3. 6 Exterior Buttresses rotated at 0, 60, 120, 180, 240, 300 deg (240 & 300 frame the -Y doorway cleanly!)
    for bi in range(6):
        ang = math.radians(bi * 60.0)
        parts.append(sv.make_oriented_box(
            f"MT_Buttress_{bi}", (math.cos(ang) * 4.38, math.sin(ang) * 4.38, 2.35), (0.86, 1.24, 5.25),
            rot_deg=(0, 0, math.degrees(ang) + 90), taper_top=0.68, mat=m_fstone, bevel=0.025
        ))

    # Central Two-Tier Octagonal Dais inside the Sanctum (holds the 5-Emerald Stone Monolith!)
    parts.append(sv.loft_stations("MT_SanctumDais_0", [
        {"center": (0, 0, 0.24), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.68, "rv": 1.68},
        {"center": (0, 0, 0.40), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.56, "rv": 1.56},
    ], segs=8, mat=m_fstone))
    parts.append(sv.loft_stations("MT_SanctumDais_1", [
        {"center": (0, 0, 0.38), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.22, "rv": 1.22},
        {"center": (0, 0, 0.56), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.12, "rv": 1.12},
    ], segs=8, mat=m_fstone))

    for rz, rr in ((5.50, 4.30), (8.50, 3.22), (12.15, 3.06)):
        parts.append(sv.loft_stations(f"MT_Ring_{rz:.1f}", [
            {"center": (0, 0, rz - 0.16), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rr, "rv": rr},
            {"center": (0, 0, rz + 0.16), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": rr * 0.98, "rv": rr * 0.98},
        ], segs=16, mat=m_fstone))

    # Front Entrance Steps climbing cleanly up to threshold z = 0.26m
    for si in range(3):
        parts.append(sv.make_oriented_box(
            f"MT_Step_{si}", (0.0, -4.62 - si * 0.46, 0.04 + (2 - si) * 0.08), (2.85 + si * 0.28, 0.62, 0.22), mat=m_fstone
        ))

    # Open Stone Portal Frame + Arched Voussoir Header + Twin Oak Doors ALWAYS SWUNG WIDE OPEN INWARD!
    for sx in (-1.0, 1.0):
        parts.append(sv.make_oriented_box(f"MT_PortalJamb_{int(sx)}", (sx * 1.42, -4.22, 1.85), (0.58, 0.98, 3.32), mat=m_fstone, bevel=0.03))
    parts.append(sv.make_oriented_box("MT_PortalHeader", (0.0, -4.18, 3.68), (3.42, 1.06, 0.56), mat=m_fstone, bevel=0.03))

    # Twin Heavy Oak-and-Iron Double Door Leaves permanently swung open ~115 deg inward inside the sanctum!
    for sx in (-1.0, 1.0):
        door_yaw = sx * -115.0
        hinge_x = sx * 1.12
        hinge_y = -3.72
        rad = math.radians(door_yaw)
        # Swing leaf center from hinge inward toward chamber flanking wall
        leaf_cx = hinge_x + (-sx) * math.cos(rad) * 0.56
        leaf_cy = hinge_y + abs(math.sin(rad)) * 0.56
        parts.append(sv.make_oriented_box(
            f"MT_OpenDoorLeaf_{int(sx)}", (leaf_cx, leaf_cy, 1.76), (1.12, 0.11, 3.00),
            rot_deg=(0, 0, door_yaw), mat=m_oak, bevel=0.012
        ))
        for hz in (0.78, 1.76, 2.74):
            parts.append(sv.make_oriented_box(
                f"MT_OpenDoorHinge_{int(sx)}_{hz:.1f}", (leaf_cx, leaf_cy, hz), (0.96, 0.14, 0.09),
                rot_deg=(0, 0, door_yaw), mat=m_iron, bevel=0.004
            ))

    hood = sv.build_pitched_layered_roof("MT_Hood", 3.4, 1.35, 3.92, 4.82, overhang=0.30, courses=4, mat_shingle=m_roof, mat_timber=m_oak)
    for p in hood:
        p.location.y -= 4.25
    parts.extend(hood)

    # Helper: Pointed-Arch Gothic Mage Window oriented outward along local angle `ang_rad` (or +X/+Y/-X/-Y)
    def add_gothic_window(prefix, wx, wy, wz, yaw_rad, width, height, frame_mat, glass_mat, add_tracery=True, arch_depth=0.18):
        # Local frame: +Y = outward normal, X = horizontal across window, Z = vertical up
        rot_z = Matrix.Rotation(yaw_rad, 3, "Z")
        base_pos = Vector((wx, wy, wz))

        def place_win_part(suffix, lx, ly, lz, sx, sy, sz, mat, tilt_y=0.0):
            p = base_pos + (rot_z @ Vector((lx, ly, lz)))
            o = sv.make_oriented_box(
                f"{prefix}_{suffix}",
                tuple(p),
                (sx, sy, sz),
                rot_deg=(0.0, tilt_y, math.degrees(yaw_rad)),
                mat=mat,
                bevel=0.008,
            )
            parts.append(o)

        rect_h = height * 0.62
        arch_h = height * 0.38
        hw = width * 0.50

        # 1) Carved projecting stone/oak windowsill & chamfered jambs
        place_win_part("Sill", 0.0, arch_depth * 0.55, -height * 0.50 - 0.04, width + 0.28, arch_depth + 0.14, 0.11, frame_mat)
        place_win_part("Apron", 0.0, arch_depth * 0.30, -height * 0.50 - 0.13, width + 0.12, arch_depth * 0.7, 0.09, frame_mat)
        place_win_part("JambL", -hw - 0.05, arch_depth * 0.32, -height * 0.50 + rect_h * 0.50, 0.12, arch_depth, rect_h + 0.04, frame_mat)
        place_win_part("JambR",  hw + 0.05, arch_depth * 0.32, -height * 0.50 + rect_h * 0.50, 0.12, arch_depth, rect_h + 0.04, frame_mat)

        # 2) Pointed Gothic Arch Hood (left & right curving stone/oak ribs meeting at apex keystone)
        spring_z = -height * 0.50 + rect_h
        apex_z = height * 0.50
        n_seg = 4
        for side_s in (-1.0, 1.0):
            pts = []
            for k in range(n_seg + 1):
                t = k / float(n_seg)
                ax = side_s * hw * (1.0 - t * t * 0.96)
                az = spring_z + arch_h * math.sin(t * math.pi * 0.5)
                pts.append((ax, az))
            for k in range(n_seg):
                x0, z0 = pts[k]
                x1, z1 = pts[k + 1]
                p0 = base_pos + (rot_z @ Vector((x0 + side_s * 0.05, arch_depth * 0.34, z0)))
                p1 = base_pos + (rot_z @ Vector((x1 + side_s * 0.03, arch_depth * 0.34, z1)))
                parts.append(sv.make_beam_between(
                    f"{prefix}_Arch_{int(side_s)}_{k}", tuple(p0), tuple(p1),
                    0.12, arch_depth * 0.92, mat=frame_mat, bevel=0.008
                ))
        place_win_part("Keystone", 0.0, arch_depth * 0.42, apex_z + 0.04, 0.13, arch_depth + 0.05, 0.16, frame_mat)

        # 3) Recessed pointed-arch stained-glass pane fitted cleanly inside the jambs & arch
        bm_glass = bmesh.new()
        profile = [
            (-hw + 0.02, -height * 0.50 + 0.02),
            ( hw - 0.02, -height * 0.50 + 0.02),
        ]
        for k in range(n_seg + 1):
            t = k / float(n_seg)
            ax = (hw - 0.02) * (1.0 - t * t * 0.96)
            az = spring_z + (arch_h - 0.02) * math.sin(t * math.pi * 0.5)
            profile.append((ax, az))
        for k in range(n_seg - 1, -1, -1):
            t = k / float(n_seg)
            ax = -(hw - 0.02) * (1.0 - t * t * 0.96)
            az = spring_z + (arch_h - 0.02) * math.sin(t * math.pi * 0.5)
            profile.append((ax, az))

        vf = [bm_glass.verts.new((px, 0.01, pz)) for px, pz in profile]
        vb = [bm_glass.verts.new((px, 0.06, pz)) for px, pz in profile]
        bm_glass.faces.new(vf)
        bm_glass.faces.new(list(reversed(vb)))
        for k in range(len(profile)):
            nk = (k + 1) % len(profile)
            bm_glass.faces.new((vf[k], vf[nk], vb[nk], vb[k]))
        bmesh.ops.transform(bm_glass, matrix=rot_z.to_4x4(), verts=bm_glass.verts)
        bmesh.ops.translate(bm_glass, vec=base_pos, verts=bm_glass.verts)
        bmesh.ops.recalc_face_normals(bm_glass, faces=bm_glass.faces)
        glass_obj = sv.new_mesh_object(f"{prefix}_Pane", bm_glass, mat=glass_mat)
        parts.append(glass_obj)

        # 4) Forged-iron Gothic mullions, transoms & rose-tracery ring across the pane
        if add_tracery:
            # Central vertical mullion & springer transom bar
            place_win_part("MullionC", 0.0, 0.075, -0.02, 0.042, 0.06, height * 0.92, m_iron)
            place_win_part("TransomS", 0.0, 0.075, spring_z, width * 0.94, 0.06, 0.042, m_iron)
            if width >= 0.72:
                place_win_part("MullionL", -hw * 0.48, 0.072, -height * 0.50 + rect_h * 0.5, 0.030, 0.05, rect_h * 0.96, m_iron)
                place_win_part("MullionR",  hw * 0.48, 0.072, -height * 0.50 + rect_h * 0.5, 0.030, 0.05, rect_h * 0.96, m_iron)
            # Horizontal glazing bars dividing lower panes cleanly
            for f_bar in (0.28, 0.58):
                bz = -height * 0.50 + rect_h * f_bar
                place_win_part(f"Bar_{f_bar:.2f}", 0.0, 0.072, bz, width * 0.92, 0.045, 0.028, m_iron)
            # Rose-tracery octagonal iron medallion centered in upper pointed arch head
            rose_z = spring_z + arch_h * 0.42
            rose_r = min(hw * 0.44, arch_h * 0.36)
            for rk in range(6):
                ra0 = math.radians(rk * 60.0)
                ra1 = math.radians((rk + 1) * 60.0)
                rp0 = base_pos + (rot_z @ Vector((math.cos(ra0) * rose_r, 0.08, rose_z + math.sin(ra0) * rose_r)))
                rp1 = base_pos + (rot_z @ Vector((math.cos(ra1) * rose_r, 0.08, rose_z + math.sin(ra1) * rose_r)))
                parts.append(sv.make_beam_between(f"{prefix}_Rose_{rk}", tuple(rp0), tuple(rp1), 0.024, 0.04, mat=m_iron, bevel=0.003))

    # Oriel Projecting Bay Window (+X): Gothic Arched Bay Window with warm candlelight & wrought-iron tracery
    parts.append(sv.make_beam_between("MT_OrielCorb", (2.75, 0.0, 5.80), (3.75, 0.0, 7.10), 0.50, 0.50, mat=m_fstone))
    parts.append(sv.make_oriented_box("MT_OrielBody", (3.45, 0.0, 8.55), (1.28, 1.82, 2.68), mat=m_plaster, bevel=0.02))
    add_gothic_window("MT_OrielWin", 4.07, 0.0, 8.66, math.radians(-90.0), 0.92, 1.56, m_oak, m_glow, add_tracery=True, arch_depth=0.16)
    or_roof = sv.build_pitched_layered_roof("MT_OrielRoof", 1.48, 1.95, 9.88, 10.85, overhang=0.28, courses=4, mat_shingle=m_roof, mat_timber=m_oak)
    for p in or_roof:
        p.location.x += 3.45
    parts.extend(or_roof)

    for ci in range(12):
        ca = (2.0 * math.pi * ci) / 12.0
        parts.append(sv.make_beam_between(f"MT_Corb_{ci}", (math.cos(ca) * 2.80, math.sin(ca) * 2.80, 11.15), (math.cos(ca) * 3.65, math.sin(ca) * 3.65, 12.35), 0.22, 0.24, mat=m_oak))

    parts.append(sv.loft_stations("MT_Gal", [
        {"center": (0, 0, 12.25), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 3.70, "rv": 3.70},
        {"center": (0, 0, 15.05), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 3.58, "rv": 3.58},
    ], segs=12, mat=m_plaster))

    # Upper Observatory Gallery: Pointed-Arch Gothic Windows with oak/iron tracery replacing plain blue slabs
    for ci in range(12):
        ca = (2.0 * math.pi * ci) / 12.0
        parts.append(sv.make_oriented_box(f"MT_GPost_{ci}", (math.cos(ca) * 3.66, math.sin(ca) * 3.66, 13.65), (0.24, 0.24, 2.85), rot_deg=(0, 0, math.degrees(ca) + 90), mat=m_oak))
        if ci % 2 == 0:
            ma = ca + math.pi / 12.0
            add_gothic_window(
                f"MT_GWin_{ci}",
                math.cos(ma) * 3.51, math.sin(ma) * 3.51, 13.68,
                ma - math.pi * 0.5,
                0.90, 1.62, m_oak, m_glow, add_tracery=True, arch_depth=0.14
            )

    # Slender Gothic Lancet Windows around the upper stone shaft (seated cleanly above MT_Ring_8.5 with zero overlap)
    for li, l_deg in enumerate((25.0, 115.0, 210.0, 315.0)):
        la = math.radians(l_deg)
        add_gothic_window(
            f"MT_ShaftLancet_{li}",
            math.cos(la) * 2.97, math.sin(la) * 2.97, 9.92,
            la - math.pi * 0.5,
            0.52, 1.36, m_fstone, m_glow, add_tracery=True, arch_depth=0.25
        )

    for ti in range(4):
        f0, f1 = ti / 4.0, (ti + 1.15) / 4.0
        parts.append(sv.loft_stations(f"MT_Collar_{ti}", [
            {"center": (0, 0, 14.95 + f0 * 1.65), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 4.18 * (1.0 - f0 * 0.46), "rv": 4.18 * (1.0 - f0 * 0.46)},
            {"center": (0, 0, 14.95 + f1 * 1.65), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 4.18 * (1.0 - f1 * 0.46), "rv": 4.18 * (1.0 - f1 * 0.46)},
        ], segs=16, mat=m_roof))

    orb_cz = 18.45
    for pi in range(4):
        pa = math.radians(45.0 + pi * 90.0)
        dx, dy = math.cos(pa), math.sin(pa)
        parts.append(sv.loft_curve_tube(f"MT_Prong_{pi}", [
            (dx * 2.20, dy * 2.20, 16.30), (dx * 2.55, dy * 2.55, 17.55), (dx * 2.08, dy * 2.08, 19.05), (dx * 1.18, dy * 1.18, 20.45)
        ], [0.38, 0.30, 0.21, 0.10], segs=8, mat=m_fstone))

    # Carved Spire Stone Chalice / Cradle Seat directly below the living rotating blue sphere (18.45m)
    parts.append(sv.loft_stations("MT_SpireChalice", [
        {"center": (0, 0, 16.20), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.65, "rv": 1.65},
        {"center": (0, 0, 16.58), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.12, "rv": 1.12},
        {"center": (0, 0, 16.82), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 1.38, "rv": 1.38},
        {"center": (0, 0, 16.92), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.92, "rv": 0.92},
    ], segs=12, mat=m_fstone))
    parts.append(sv.make_oriented_box("MT_SpireIronRing", (0.0, 0.0, 16.84), (2.78, 2.78, 0.14), mat=m_iron, bevel=0.02))

    # Concealed 2cm anchor preserving ArcaneCrystalGlow at slot 7; actual dynamic rotating blue orb + astrolabe rings spawn in Unity!
    parts.append(sv.make_oriented_box("MT_ArcaneSlotAnchor", (0.0, 0.0, 15.60), (0.03, 0.03, 0.03), mat=m_arcane))

    # Interior Sanctum Pilasters + Warm Wall Sconces + Arcane Wall Rune Panels
    # (Placed after Oriel/Gallery so material slot order remains identical 0..7)
    for pi in range(5):
        ang = math.radians(-30.0 + pi * 60.0)
        px = math.cos(ang) * 3.68
        py = math.sin(ang) * 3.68
        parts.append(sv.make_oriented_box(
            f"MT_InnerPilaster_{pi}", (px, py, 1.95), (0.44, 0.44, 3.45),
            rot_deg=(0, 0, math.degrees(ang) + 90), mat=m_fstone, bevel=0.02
        ))
        sx_s = math.cos(ang) * 3.42
        sy_s = math.sin(ang) * 3.42
        parts.append(sv.make_oriented_box(
            f"MT_InnerSconceArm_{pi}", (sx_s, sy_s, 2.25), (0.14, 0.28, 0.14),
            rot_deg=(0, 0, math.degrees(ang) + 90), mat=m_iron
        ))
        parts.append(sv.make_oriented_box(
            f"MT_InnerSconceGlow_{pi}", (sx_s, sy_s, 2.42), (0.20, 0.20, 0.26),
            rot_deg=(0, 0, math.degrees(ang) + 90), mat=m_glow, bevel=0.01
        ))

    for ri in range(4):
        ang = math.radians(0.0 + ri * 60.0)
        add_gothic_window(
            f"MT_InnerGothicWin_{ri}",
            math.cos(ang) * 3.84, math.sin(ang) * 3.84, 2.08,
            ang + math.pi * 0.5,
            0.78, 1.54, m_fstone, m_glow, add_tracery=True, arch_depth=0.16
        )

    # ------------------------------------------------------------------
    # SCULPTED ORGANIC SANCTUARY STONE WITH 5 LAID-FLAT EMERALD CRADLES
    # ------------------------------------------------------------------
    # Tilted flat top plane centered at (0, 0, 1.20) pitched +18 deg toward -Y doorway
    altar_origin = Vector((0.0, 0.0, 1.20))
    tilt_rad = math.radians(18.0)
    rot_altar = Euler((tilt_rad, 0.0, 0.0), "XYZ").to_matrix()
    altar_normal = (rot_altar @ Vector((0.0, 0.0, 1.0))).normalized()

    def to_altar_world(u, v, h=0.0):
        return altar_origin + (rot_altar @ Vector((u, v, h)))

    # 1) Organic fractured ritual boulder sculpted from high-detail icosphere and cleaved flat on top
    bm_rock = bmesh.new()
    bmesh.ops.create_icosphere(bm_rock, subdivisions=3, radius=1.0)
    for vtx in bm_rock.verts:
        nx, ny, nz = vtx.co.x, vtx.co.y, vtx.co.z
        # Elongate into broad natural stone mass (wide X, deep Y, heavy waist height)
        p = Vector((nx * 1.04, ny * 0.86, nz * 0.56))
        # Deterministic organic crags, stratified ridges & rough-hewn facets
        ridge = (
            0.105 * math.sin(nx * 4.3 + ny * 2.1 + 0.7) * math.cos(nz * 3.8 - nx * 1.5)
            + 0.065 * math.cos(ny * 6.4 - nx * 3.7)
            + 0.040 * math.sin((nx + ny + nz) * 8.5)
        )
        side_bulge = max(0.0, 1.0 - abs(nz)) * 0.08 * math.cos(math.atan2(ny, nx) * 5.0 + 0.4)
        p += p.normalized() * (ridge + side_bulge)
        p.z += 0.90  # Center mass between dais top (0.56) and sliced crown (~1.28)
        # Anchor bottom solidly inside dais (no floating underside)
        if p.z < 0.52:
            p.z = 0.52
        # Cleave & plane the upper face into a gently-sloped laid-flat stone altar table (h <= 0.0)
        rel = p - altar_origin
        h_above = rel.dot(altar_normal)
        if h_above > -0.02:
            # Slightly domed bevel rim toward edges, clean flat carved table in center
            radial_table = math.sqrt((rel.x / 0.92) ** 2 + (rel.y / 0.74) ** 2)
            max_h = 0.0 if radial_table < 0.82 else -0.045 * (radial_table - 0.82)
            if h_above > max_h:
                p -= altar_normal * (h_above - max_h)
        vtx.co = p
    bmesh.ops.recalc_face_normals(bm_rock, faces=bm_rock.faces)
    rock_obj = sv.new_mesh_object("MT_SanctumBoulder", bm_rock, mat=m_fstone)
    sv.add_modifiers(rock_obj, bevel_width=0.012, weighted_normal=True)
    parts.append(rock_obj)

    # 2) Flanking natural base anchor stones wedged around the boulder base on MT_SanctumDais_1
    for ai in range(7):
        aa = math.radians(ai * (360.0 / 7.0) + 18.0)
        dist_r = 0.84 + 0.10 * math.sin(ai * 2.1)
        bm_sub = bmesh.new()
        bmesh.ops.create_icosphere(bm_sub, subdivisions=2, radius=0.26)
        for vtx in bm_sub.verts:
            vtx.co.x *= 1.18 + 0.15 * math.sin(ai + vtx.co.y * 3.0)
            vtx.co.y *= 0.95 + 0.12 * math.cos(ai * 1.7 + vtx.co.x * 3.5)
            vtx.co.z *= 0.68
            vtx.co += vtx.co.normalized() * (0.04 * math.sin(vtx.co.x * 7.0 + vtx.co.y * 5.0))
        bmesh.ops.recalc_face_normals(bm_sub, faces=bm_sub.faces)
        sub_obj = sv.new_mesh_object(f"MT_AltarWedgeRock_{ai}", bm_sub, mat=m_stone)
        sub_obj.location = (math.cos(aa) * dist_r, math.sin(aa) * dist_r * 0.82, 0.60)
        sub_obj.rotation_euler = (0.12 * math.sin(ai), 0.14 * math.cos(ai), aa)
        parts.append(sub_obj)

    # 3) Forged dark-iron ritual clamps pinning the boulder to the dais
    for ci, c_ang_deg in enumerate((42.0, 138.0, 222.0, 318.0)):
        ca = math.radians(c_ang_deg)
        p_bot_c = (math.cos(ca) * 1.02, math.sin(ca) * 0.84, 0.54)
        p_top_c = (math.cos(ca) * 0.86, math.sin(ca) * 0.70, 0.98)
        parts.append(sv.make_beam_between(f"MT_AltarClamp_{ci}", p_bot_c, p_top_c, 0.11, 0.08, mat=m_iron, bevel=0.01))

    # 4) Central carved stone & iron focal medallion + 5 deeply chiseled laid-flat emerald cradles
    hub_u, hub_v = 0.0, -0.22

    # Hexagonal recessed stone-and-iron focal hub
    bm_hub = bmesh.new()
    for k in range(8):
        ka = math.radians(k * 45.0)
        bm_hub.verts.new((math.cos(ka) * 0.165, math.sin(ka) * 0.165, -0.015))
        bm_hub.verts.new((math.cos(ka) * 0.145, math.sin(ka) * 0.145, 0.026))
    bm_hub.verts.ensure_lookup_table()
    for k in range(8):
        nk = (k + 1) % 8
        bm_hub.faces.new((bm_hub.verts[k * 2], bm_hub.verts[nk * 2], bm_hub.verts[nk * 2 + 1], bm_hub.verts[k * 2 + 1]))
    bm_hub.faces.new([bm_hub.verts[k * 2 + 1] for k in range(8)])
    bmesh.ops.transform(bm_hub, matrix=rot_altar.to_4x4(), verts=bm_hub.verts)
    bmesh.ops.translate(bm_hub, vec=to_altar_world(hub_u, hub_v, 0.0), verts=bm_hub.verts)
    bmesh.ops.recalc_face_normals(bm_hub, faces=bm_hub.faces)
    hub_obj = sv.new_mesh_object("MT_AltarFocalMedallion", bm_hub, mat=m_iron)
    sv.add_modifiers(hub_obj, bevel_width=0.005)
    parts.append(hub_obj)

    socket_uv = [
        (-0.54, -0.14),
        (-0.29,  0.14),
        ( 0.00,  0.29),
        ( 0.29,  0.14),
        ( 0.54, -0.14),
    ]
    for si, (su, sv_coord) in enumerate(socket_uv):
        du = su - hub_u
        dv = sv_coord - hub_v
        dlen = max(0.01, math.hypot(du, dv))
        ux, vx = du / dlen, dv / dlen
        # Stop conduit bar cleanly at medallion edge & outside socket rim (never crossing inside socket!)
        p_hub_edge = to_altar_world(hub_u + ux * 0.135, hub_v + vx * 0.135, 0.006)
        p_sock_rim = to_altar_world(su - ux * 0.148, sv_coord - vx * 0.148, 0.006)
        parts.append(sv.make_beam_between(
            f"MT_AltarConduit_{si}", tuple(p_hub_edge), tuple(p_sock_rim),
            0.032, 0.020, mat=m_iron, bevel=0.004
        ))

        # Deeply recessed hexagonal stone cradle ring (thick chiseled rim at h=+0.036, sunken socket pit at h=-0.016)
        bm_cradle = bmesh.new()
        r_base, r_rim, r_well = 0.168, 0.142, 0.098
        v_bot_o, v_top_o, v_top_i, v_pit = [], [], [], []
        for k in range(6):
            ka = math.radians(k * 60.0)
            v_bot_o.append(bm_cradle.verts.new((math.cos(ka) * r_base, math.sin(ka) * r_base, -0.028)))
            v_top_o.append(bm_cradle.verts.new((math.cos(ka) * r_rim, math.sin(ka) * r_rim, 0.036)))
            v_top_i.append(bm_cradle.verts.new((math.cos(ka) * r_well, math.sin(ka) * r_well, 0.026)))
            v_pit.append(bm_cradle.verts.new((math.cos(ka) * (r_well * 0.88), math.sin(ka) * (r_well * 0.88), -0.012)))
        for k in range(6):
            nk = (k + 1) % 6
            bm_cradle.faces.new((v_bot_o[k], v_bot_o[nk], v_top_o[nk], v_top_o[k]))
            bm_cradle.faces.new((v_top_o[k], v_top_o[nk], v_top_i[nk], v_top_i[k]))
            bm_cradle.faces.new((v_top_i[k], v_top_i[nk], v_pit[nk], v_pit[k]))
        bm_cradle.faces.new(v_pit)
        bmesh.ops.transform(bm_cradle, matrix=rot_altar.to_4x4(), verts=bm_cradle.verts)
        bmesh.ops.translate(bm_cradle, vec=to_altar_world(su, sv_coord, 0.0), verts=bm_cradle.verts)
        bmesh.ops.recalc_face_normals(bm_cradle, faces=bm_cradle.faces)
        cradle_obj = sv.new_mesh_object(f"MT_SocketStoneCollar_{si}", bm_cradle, mat=m_stone)
        sv.add_modifiers(cradle_obj, bevel_width=0.005)
        parts.append(cradle_obj)

        # 6 tapered forged-iron claw prongs curving inward around the rim of each emerald well
        for pk in range(6):
            pka = math.radians(pk * 60.0)
            p_c0 = to_altar_world(su + math.cos(pka) * 0.138, sv_coord + math.sin(pka) * 0.138, 0.022)
            p_c1 = to_altar_world(su + math.cos(pka) * 0.108, sv_coord + math.sin(pka) * 0.108, 0.072)
            parts.append(sv.make_beam_between(
                f"MT_SocketIronClaw_{si}_{pk}", tuple(p_c0), tuple(p_c1),
                0.024, 0.020, mat=m_iron, bevel=0.004
            ))

    tx, ty = -60.8, 22.2
    tz = sv.sample_height(tx, ty)
    sv.finalize_asset("Hero_Mage_Tower", parts, coll=coll, world_loc=(tx, ty, tz - 0.05), world_rot_z=sv.yaw_facing(tx, ty, sv.STAIR_TOP_XY[0], sv.STAIR_TOP_XY[1]), ground_to_zero=False)

    # Grand 26-Step Staircase (4.4m clear width!) from STAIR_TOP_XY (-45.5, 10.2) to STAIR_BOT_XY (-31.5, 0.8)
    # Flush step noses & recessed cheek-wall balustrades paired with smooth ramp + smooth side-wall colliders in Unity!
    st_parts = []
    p_top = Vector((sv.STAIR_TOP_XY[0], sv.STAIR_TOP_XY[1], sv.MAGE_HILL_TOP_Z))
    z_bot = sv.sample_height(sv.STAIR_BOT_XY[0], sv.STAIR_BOT_XY[1])
    p_bot = Vector((sv.STAIR_BOT_XY[0], sv.STAIR_BOT_XY[1], z_bot))
    vec_2d = Vector((p_bot.x - p_top.x, p_bot.y - p_top.y, 0.0))
    run_len = vec_2d.length
    stair_yaw = math.atan2(-vec_2d.x, vec_2d.y)

    n_steps = 26
    tread_w = 4.40
    step_run = run_len / float(n_steps)
    tread_d = step_run * 1.18

    # Top flush plateau landing threshold slab so there is zero gap at the top crest (Z = MAGE_HILL_TOP_Z)
    st_parts.append(sv.make_oriented_box("MHS_TopLanding", (0.0, -0.26, sv.MAGE_HILL_TOP_Z - 0.55), (tread_w, 0.68, 1.10), mat=m_stone, bevel=0.022))

    for si in range(n_steps):
        f_front = (si + 1.0) / float(n_steps)
        yl_front = f_front * run_len
        yl_center = yl_front - tread_d * 0.5
        zl = sv.MAGE_HILL_TOP_Z * (1.0 - f_front) + z_bot * f_front
        st_parts.append(sv.make_oriented_box(f"MHS_Step_{si}", (0.0, yl_center, zl - 0.55), (tread_w, tread_d, 1.10), mat=m_stone, bevel=0.022))
        # Oak nosing trim sits 100% FLUSH with step top zl (no upward lip) and strictly inside clear width tread_w!
        st_parts.append(sv.make_oriented_box(f"MHS_Nose_{si}", (0.0, yl_front - 0.055, zl - 0.055), (tread_w - 0.02, 0.12, 0.11), mat=m_oak, bevel=0.010))

    for sx in (-1.0, 1.0):
        # Smooth stone cheek walls with clean inner plane at |X| = tread_w * 0.5 (2.20m); posts & rails sit centered on wall top
        px = sx * (tread_w * 0.5 + 0.27)
        st_parts.append(sv.make_beam_between(f"MHS_Wall_{int(sx)}", (px, -0.50, sv.MAGE_HILL_TOP_Z + 0.22), (px, run_len + 0.45, z_bot + 0.22), 0.54, 1.45, mat=m_fstone, bevel=0.026))
        st_parts.append(sv.make_beam_between(f"MHS_Rail_{int(sx)}", (px, -0.30, sv.MAGE_HILL_TOP_Z + 1.00), (px, run_len + 0.25, z_bot + 1.00), 0.15, 0.13, mat=m_oak, bevel=0.012))
        for pi in range(6):
            fp = pi / 5.0
            st_parts.append(sv.make_oriented_box(f"MHS_Post_{int(sx)}_{pi}", (px, fp * run_len, sv.MAGE_HILL_TOP_Z * (1.0 - fp) + z_bot * fp + 0.50), (0.20, 0.20, 1.08), mat=m_oak))

    sv.finalize_asset("Hero_MageHill_Staircase", st_parts, coll=coll, world_loc=(p_top.x, p_top.y, 0.0), world_rot_z=stair_yaw, ground_to_zero=False)


# ---------------------------------------------------------------------------
# 4. LAKESIDE WATERMILL & WOODEN DOCK (SUD-VEST) + 5. SE GUARD WATCHTOWER
# ---------------------------------------------------------------------------
def build_watermill_dock_and_watchtower(coll, mats):
    print("[Phase B] Sculpting Hero_Watermill_House, Hero_Lakeside_Wooden_Dock & Hero_SE_Guard_Watchtower...")
    m_stone = mats["MossyCobblestone"]
    m_plaster = mats["WeatheredPlaster"]
    m_oak = mats["AgedDarkOak"]
    m_cb_oak = mats["WeatheredCrateBarrelOak"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]
    m_cloth = mats["HeraldicStripedCloth"]

    # --- WATERMILL HOUSE (-13.5, -40.5) ---
    wm_parts = []
    wx, ly = 6.8, 5.6
    wm_parts.append(sv.make_oriented_box("WM_Base", (0.0, 0.0, -1.05), (wx + 0.40, ly + 0.40, 3.35), mat=m_stone, bevel=0.03))
    wm_parts.append(sv.make_oriented_box("WM_Body", (0.0, 0.0, 2.45), (wx, ly, 3.65), mat=m_plaster, bevel=0.02))
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            wm_parts.append(sv.make_oriented_box(f"WM_P_{sx}_{sy}", (sx * wx * 0.5, sy * ly * 0.5, 2.45), (0.25, 0.25, 3.70), mat=m_oak))
    for hz in (0.72, 2.35, 4.18):
        wm_parts.append(sv.make_oriented_box(f"WM_BF_{hz:.1f}", (0.0, -ly * 0.5, hz), (wx + 0.16, 0.16, 0.16), mat=m_oak))
        wm_parts.append(sv.make_oriented_box(f"WM_BB_{hz:.1f}", (0.0, ly * 0.5, hz), (wx + 0.16, 0.16, 0.16), mat=m_oak))
        wm_parts.append(sv.make_oriented_box(f"WM_BL_{hz:.1f}", (-wx * 0.5, 0.0, hz), (0.16, ly + 0.16, 0.16), mat=m_oak))
        wm_parts.append(sv.make_oriented_box(f"WM_BR_{hz:.1f}", (wx * 0.5, 0.0, hz), (0.16, ly + 0.16, 0.16), mat=m_oak))

    wm_parts.append(sv.make_oriented_box("WM_Step", (0.0, ly * 0.5 + 0.34, 0.22), (1.95, 0.68, 0.55), mat=m_stone))
    wm_parts.extend(sv.build_arched_door("WM_Door", ly * 0.5, 0.44, 1.32, 2.36, m_oak, m_iron, m_stone))
    wm_parts.extend(sv.build_recessed_window("WM_WN", (-2.05, ly * 0.5, 2.35), "+Y", 1.08, 1.15, m_oak, m_glow, shuttered=True))
    wm_parts.extend(sv.build_recessed_window("WM_WS", (-1.30, -ly * 0.5, 2.35), "-Y", 1.18, 1.18, m_oak, m_glow, shuttered=True))
    wm_parts.extend(sv.build_recessed_window("WM_WW", (-wx * 0.5, 0.0, 2.35), "-X", 1.18, 1.18, m_oak, m_glow))
    wm_parts.extend(sv.build_pitched_layered_roof("WM_Roof", wx, ly, 4.25, 7.05, overhang=0.50, courses=8, mat_shingle=m_roof, mat_timber=m_oak))
    wm_parts.append(sv.make_oriented_box("WM_Chimney", (-2.25, 0.90, 4.00), (0.92, 0.92, 7.20), mat=m_stone, bevel=0.025))

    wh_x, wh_y, wh_z = wx * 0.5 + 0.64, -1.45, 0.35
    r_wheel = 2.68
    wm_parts.append(sv.loft_stations("WM_Axle", [
        {"center": (wx * 0.5 - 0.35, wh_y, wh_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.24, "rv": 0.24},
        {"center": (wh_x + 0.58, wh_y, wh_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.22, "rv": 0.22},
    ], segs=12, mat=m_oak))
    wm_parts.append(sv.make_oriented_box("WM_OuterPier", (wh_x + 0.72, wh_y, -1.25), (0.68, 1.05, 3.60), mat=m_stone))
    for side_x in (wh_x - 0.26, wh_x + 0.26):
        for pi in range(16):
            a0, a1 = (2.0 * math.pi * pi) / 16, (2.0 * math.pi * (pi + 1)) / 16
            p0 = (side_x, wh_y + math.cos(a0) * r_wheel, wh_z + math.sin(a0) * r_wheel)
            p1 = (side_x, wh_y + math.cos(a1) * r_wheel, wh_z + math.sin(a1) * r_wheel)
            wm_parts.append(sv.make_beam_between(f"WM_Rim_{side_x:.2f}_{pi}", p0, p1, 0.11, 0.24, mat=m_oak))
            if pi % 2 == 0:
                wm_parts.append(sv.make_beam_between(f"WM_Spk_{side_x:.2f}_{pi}", (side_x, wh_y, wh_z), p0, 0.10, 0.16, mat=m_oak))
    for pi in range(16):
        ang = (2.0 * math.pi * pi) / 16
        wm_parts.append(sv.make_oriented_box(
            f"WM_Pad_{pi}", (wh_x, wh_y + math.cos(ang) * (r_wheel + 0.06), wh_z + math.sin(ang) * (r_wheel + 0.06)),
            (0.64, 0.48, 0.075), rot_deg=(math.degrees(ang) + 22.0, 0.0, 0.0), mat=m_oak
        ))
    wm_parts.append(sv.make_oriented_box("WM_Flume", (wh_x, 1.55, 3.18), (0.66, 4.15, 0.36), rot_deg=(-4.0, 0.0, 0.0), mat=m_oak))
    sv.finalize_asset("Hero_Watermill_House", wm_parts, coll=coll, world_loc=(sv.WATERMILL_XY[0], sv.WATERMILL_XY[1], 0.0), world_rot_z=math.radians(-8.0), ground_to_zero=False)

    # --- LAKESIDE WOODEN DOCK / PONTON (-30.5, -42.5) ---
    dk_parts = []
    z_shore = sv.sample_height(sv.DOCK_SHORE_XY[0], sv.DOCK_SHORE_XY[1] + 0.8)
    z_deck = -0.58
    for ri in range(9):
        fr = (ri + 0.5) / 9.0
        dk_parts.append(sv.make_oriented_box(
            f"DK_Ramp_{ri}", (0.0, 1.0 - fr * 3.0, z_shore * (1.0 - fr) + z_deck * fr),
            (3.35, 0.36, 0.10), rot_deg=(14.0, 0.0, 0.0), mat=m_oak, bevel=0.01
        ))
    for sx in (-1.40, 0.0, 1.40):
        dk_parts.append(sv.make_oriented_box(f"DK_Str_{sx:.2f}", (sx, -6.4, z_deck - 0.15), (0.22, 9.2, 0.22), mat=m_oak))
    rng_d = np.random.default_rng(209)
    for pi in range(26):
        py = -2.15 - pi * 0.345
        pw = 5.10 if pi >= 19 else 3.55
        dk_parts.append(sv.make_oriented_box(
            f"DK_Plank_{pi}", (float(rng_d.uniform(-0.03, 0.03)), py, z_deck),
            (pw, 0.31, 0.10), rot_deg=(0, 0, float(rng_d.uniform(-0.8, 0.8))), mat=m_oak, bevel=0.01
        ))
    piling_coords = [(-1.72, -2.2), (1.72, -2.2), (-1.72, -5.2), (1.72, -5.2), (-1.72, -8.2), (1.72, -8.2), (-2.45, -8.6), (2.45, -8.6), (-2.45, -10.8), (2.45, -10.8)]
    for idx, (px, py) in enumerate(piling_coords):
        top_z = z_deck + (1.05 if idx in (0, 5, 8, 9) else 0.52)
        dk_parts.append(sv.loft_stations(f"DK_Pile_{idx}", [
            {"center": (px, py, -4.35), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.21, "rv": 0.21},
            {"center": (px, py, top_z), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.18, "rv": 0.18},
        ], segs=10, mat=m_oak))
    dk_parts.append(sv.make_oriented_box("DK_LPost", (-2.32, -10.75, z_deck + 1.45), (0.16, 0.16, 2.75), mat=m_oak))
    dk_parts.append(sv.make_oriented_box("DK_LArm", (-1.88, -10.75, z_deck + 2.72), (0.95, 0.11, 0.11), mat=m_oak))
    dk_parts.append(sv.loft_stations("DK_LGlow", [
        {"center": (-1.48, -10.75, z_deck + 2.25), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.13, "rv": 0.13},
        {"center": (-1.48, -10.75, z_deck + 2.56), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.16, "rv": 0.16},
    ], segs=6, mat=m_glow))
    # High-detail framed crate & stave barrel on dock corner!
    dk_parts.extend(sv.build_detailed_framed_crate("DK_Crate", (1.88, -9.85, z_deck + 0.05), (0.68, 0.68, 0.62), 14.0, m_cb_oak, m_iron))
    dk_parts.extend(sv.build_detailed_stave_barrel("DK_Barrel", (1.92, -8.95, z_deck + 0.05), 0.92, m_cb_oak, m_iron, rot_z_deg=-20.0))

    sv.finalize_asset("Hero_Lakeside_Wooden_Dock", dk_parts, coll=coll, world_loc=(sv.DOCK_SHORE_XY[0], sv.DOCK_SHORE_XY[1], 0.0), world_rot_z=math.radians(5.0), ground_to_zero=False)

    # --- SE CONICAL GUARD WATCHTOWER (27.5, -42.0) ---
    wt_parts = []
    wt_parts.append(sv.loft_stations("WT_Base", [
        {"center": (0, 0, -1.05), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.85, "rv": 2.85},
        {"center": (0, 0, 0.50), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.65, "rv": 2.65},
        {"center": (0, 0, 4.85), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.25, "rv": 2.25},
    ], segs=12, mat=m_stone))
    wt_parts.append(sv.loft_stations("WT_Mid", [
        {"center": (0, 0, 4.85), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.18, "rv": 2.18},
        {"center": (0, 0, 8.25), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.10, "rv": 2.10},
    ], segs=12, mat=m_plaster))
    for pi in range(8):
        ang = (2.0 * math.pi * pi) / 8.0
        wt_parts.append(sv.make_oriented_box(f"WT_Stud_{pi}", (math.cos(ang) * 2.16, math.sin(ang) * 2.16, 6.55), (0.22, 0.22, 3.45), rot_deg=(0, 0, math.degrees(ang) + 90), mat=m_oak))
        wt_parts.append(sv.make_beam_between(f"WT_Corb_{pi}", (math.cos(ang) * 2.08, math.sin(ang) * 2.08, 7.45), (math.cos(ang) * 2.78, math.sin(ang) * 2.78, 8.40), 0.20, 0.20, mat=m_oak))
    wt_parts.append(sv.loft_stations("WT_Floor", [
        {"center": (0, 0, 8.25), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.85, "rv": 2.85},
        {"center": (0, 0, 9.55), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 2.88, "rv": 2.88},
    ], segs=12, mat=m_oak))
    for pi in range(8):
        ang = (2.0 * math.pi * pi) / 8.0
        wt_parts.append(sv.make_oriented_box(f"WT_RPost_{pi}", (math.cos(ang) * 2.64, math.sin(ang) * 2.64, 9.55), (0.20, 0.20, 2.15), rot_deg=(0, 0, math.degrees(ang) + 90), mat=m_oak))
        if pi % 2 == 0:
            ma = ang + math.pi / 8.0
            wt_parts.append(sv.make_oriented_box(f"WT_Shield_{pi}", (math.cos(ma) * 2.94, math.sin(ma) * 2.94, 9.00), (0.68, 0.08, 0.80), rot_deg=(0, 0, math.degrees(ma) + 90), mat=m_cloth))
    wt_parts.append(sv.loft_stations("WT_Beacon", [
        {"center": (0, 0, 9.05), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.48, "rv": 0.48},
        {"center": (0, 0, 9.85), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.36, "rv": 0.36},
    ], segs=10, mat=m_glow))

    wt_parts.append(sv.make_oriented_box("WT_Plat", (-2.95, -0.50, 3.05), (1.55, 2.05, 0.24), mat=m_oak))
    for lx in (-3.60, -2.30):
        wt_parts.append(sv.make_oriented_box(f"WT_Leg_{lx:.2f}", (lx, -1.35, 1.35), (0.22, 0.22, 3.45), mat=m_oak))
    wt_parts.extend(sv.build_arched_door("WT_Door", -2.18, 3.15, 1.12, 2.15, m_oak, m_iron, m_stone))
    for si in range(10):
        fs = si / 9.0
        wt_parts.append(sv.make_oriented_box(f"WT_Step_{si}", (-2.95, -1.60 - (1.0 - fs) * 3.55, 0.22 + fs * 2.80), (1.38, 0.44, 0.13), mat=m_oak))
    wt_parts.extend(sv.build_conical_layered_roof("WT_Spire", (0.0, 0.0), 10.45, 14.15, 3.48, tiers=7, segs=16, mat_shingle=m_roof, mat_timber=m_oak, mat_iron=m_iron))

    wtx, wty = sv.WATCHTOWER_XY
    wtz = sv.sample_height(wtx, wty)
    sv.finalize_asset("Hero_SE_Guard_Watchtower", wt_parts, coll=coll, world_loc=(wtx, wty, wtz), world_rot_z=sv.yaw_facing(wtx, wty, 2.0, -4.0), ground_to_zero=False)


def main():
    print("=" * 76)
    print("PHASE B (PART 1): HERO LANDMARKS — WINGED BONE DRAGON BRIDGE & BRICK FORGE")
    print("=" * 76)
    if not os.path.exists(sv.BLEND_PATH):
        raise RuntimeError(f"Missing {sv.BLEND_PATH}")

    bpy.ops.wm.open_mainfile(filepath=sv.BLEND_PATH)
    sv.ensure_all_phase_collections()
    coll = sv.clear_only_collection(sv.COLL_LANDMARKS)
    mats = sv.ensure_materials(regen_terrain_splat=False, regen_custom=False)

    build_dragon_skeleton_bridge(coll, mats)
    build_blacksmith_and_ne_arch(coll, mats)
    build_mage_tower_and_stairs(coll, mats)
    build_watermill_dock_and_watchtower(coll, mats)

    sv.ensure_golden_hour_world_and_preview_lights()
    sv.save_checkpoint_blend()
    sv.render_checkpoint_preview(
        "Cam_PhaseB_DragonBridge_VillageView",
        cam_loc=(-24.0, 26.0, 7.2),
        cam_target=(-43.5, 62.0, 5.5),
        out_filename="PhaseB_DragonBridge_Wings_And_BoneSpine.png",
        lens=24.0,
    )
    sv.render_checkpoint_preview(
        "Cam_PhaseB_DragonBridge_SkullFront",
        cam_loc=(-53.5, 89.0, 6.2),
        cam_target=(-45.5, 68.0, 5.2),
        out_filename="PhaseB_DragonSkull_ForwardOrientation.png",
        lens=26.0,
    )
    sv.render_checkpoint_preview(
        "Cam_PhaseB_Blacksmith_Close",
        cam_loc=(-5.8, 28.5, 3.2),
        cam_target=(-3.8, 37.5, 1.8),
        out_filename="PhaseB_Blacksmith_Forge_Close.png",
        lens=28.0,
    )
    print("[Phase B - Landmarks] COMPLETE!")


if __name__ == "__main__":
    main()
