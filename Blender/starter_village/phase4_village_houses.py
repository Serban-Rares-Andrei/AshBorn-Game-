#!/usr/bin/env python3
"""
phase4_village_houses.py (Phase C Overhaul — 1.8x Spacious Layout, NO Lakeside Tent!)
====================================================================================
Populates `03_Village_Houses` on the expanded 280m x 280m Starter Village:
  - 9 organically arranged medieval houses around the spacious open central crossroads,
    lanes, blacksmith avenue, farm road, and lakeside road (with generous 16m-28m
    breathing space between buildings!).
  - Lakeside Tent completely REMOVED per user revision!
"""

import math
import os
import sys
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import sv_common as sv


def _add_deep_foundation_and_step(parts, prefix, wx, ly, base_h, door_x, mat_stone):
    parts.append(sv.make_oriented_box(
        f"{prefix}_DeepPlinth", (0.0, 0.0, (base_h - 0.85) * 0.5),
        (wx + 0.28, ly + 0.28, base_h + 0.85), mat=mat_stone, bevel=0.025
    ))
    parts.append(sv.make_oriented_box(
        f"{prefix}_DoorStep", (door_x, -ly * 0.5 - 0.30, -0.10),
        (1.85, 0.60, 0.84), mat=mat_stone, bevel=0.02
    ))


def build_cottage_cozy_porch(name, loc, rot_z, scale_xyz, coll, mats):
    m_plaster = mats["WeatheredPlaster"]
    m_oak = mats["AgedDarkOak"]
    m_stone = mats["MossyCobblestone"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    wx, ly = 5.8, 4.9
    base_h, wall_h = 0.60, 3.25
    eaves_z = base_h + wall_h

    _add_deep_foundation_and_step(parts, name, wx, ly, base_h, -0.45, m_stone)
    parts.append(sv.make_oriented_box(f"{name}_Walls", (0.0, 0.0, base_h + wall_h * 0.5), (wx, ly, wall_h), mat=m_plaster, bevel=0.02))

    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            parts.append(sv.make_oriented_box(f"{name}_Post_{sx}_{sy}", (sx * wx * 0.5, sy * ly * 0.5, base_h + wall_h * 0.5), (0.24, 0.24, wall_h + 0.06), mat=m_oak))
    for hz in (base_h + 0.08, base_h + 1.50, eaves_z - 0.08):
        parts.append(sv.make_oriented_box(f"{name}_BF_{hz:.1f}", (0.0, -ly * 0.5, hz), (wx + 0.16, 0.16, 0.16), mat=m_oak))
        parts.append(sv.make_oriented_box(f"{name}_BB_{hz:.1f}", (0.0, ly * 0.5, hz), (wx + 0.16, 0.16, 0.16), mat=m_oak))
        parts.append(sv.make_oriented_box(f"{name}_BL_{hz:.1f}", (-wx * 0.5, 0.0, hz), (0.16, ly + 0.16, 0.16), mat=m_oak))
        parts.append(sv.make_oriented_box(f"{name}_BR_{hz:.1f}", (wx * 0.5, 0.0, hz), (0.16, ly + 0.16, 0.16), mat=m_oak))

    parts.append(sv.make_beam_between(f"{name}_DiagL", (-wx * 0.5, -ly * 0.5 - 0.01, base_h + 1.50), (-wx * 0.5 + 1.25, -ly * 0.5 - 0.01, eaves_z - 0.08), 0.13, 0.14, mat=m_oak))
    parts.append(sv.make_beam_between(f"{name}_DiagR", (wx * 0.5, -ly * 0.5 - 0.01, base_h + 1.50), (wx * 0.5 - 1.25, -ly * 0.5 - 0.01, eaves_z - 0.08), 0.13, 0.14, mat=m_oak))

    parts.extend(sv.build_arched_door(name, -ly * 0.5, 0.32, 1.28, 2.36, m_oak, m_iron, m_stone, offset_x=-0.45))
    for px in (-1.40, 0.50):
        parts.append(sv.make_oriented_box(f"{name}_PorchPost_{px:.2f}", (px, -ly * 0.5 - 1.00, 1.25), (0.17, 0.17, 2.52), mat=m_oak))
    parts.append(sv.make_oriented_box(f"{name}_PorchRoof", (-0.45, -ly * 0.5 - 0.58, 2.65), (2.25, 1.32, 0.11), rot_deg=(16.0, 0.0, 0.0), mat=m_roof, bevel=0.015))

    parts.extend(sv.build_recessed_window(f"{name}_WF", (1.55, -ly * 0.5, base_h + 1.58), "-Y", 1.05, 1.15, m_oak, m_glow, shuttered=True))
    parts.extend(sv.build_recessed_window(f"{name}_WL", (-wx * 0.5, 0.0, base_h + 1.58), "-X", 1.14, 1.15, m_oak, m_glow))
    parts.extend(sv.build_recessed_window(f"{name}_WR", (wx * 0.5, 0.0, base_h + 1.58), "+X", 1.14, 1.15, m_oak, m_glow))
    parts.extend(sv.build_recessed_window(f"{name}_WB", (0.2, ly * 0.5, base_h + 1.58), "+Y", 1.24, 1.15, m_oak, m_glow))

    parts.extend(sv.build_pitched_layered_roof(f"{name}_Roof", wx, ly, eaves_z, eaves_z + 2.35, overhang=0.48, courses=7, mat_shingle=m_roof, mat_timber=m_oak))
    parts.append(sv.make_oriented_box(f"{name}_Chimney", (-wx * 0.34, 0.72, 3.35), (0.86, 0.86, 6.70), mat=m_stone, bevel=0.025))
    parts.append(sv.make_oriented_box(f"{name}_ChimneyCap", (-wx * 0.34, 0.72, 6.76), (1.04, 1.04, 0.24), mat=m_stone, bevel=0.02))

    return sv.finalize_asset(name, parts, coll=coll, world_loc=loc, world_rot_z=rot_z, world_scale=scale_xyz, ground_to_zero=False)


def build_house_twostory_jettied(name, loc, rot_z, scale_xyz, coll, mats):
    m_plaster = mats["WeatheredPlaster"]
    m_oak = mats["AgedDarkOak"]
    m_stone = mats["MossyCobblestone"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    w1, l1 = 6.4, 5.2
    base_h, f1_h = 0.66, 3.18
    z_jetty = base_h + f1_h
    jetty = 0.44
    w2, l2 = w1 + jetty * 2.0, l1 + jetty * 2.0
    f2_h = 3.22
    eaves_z = z_jetty + f2_h

    _add_deep_foundation_and_step(parts, name, w1, l1, base_h, 0.0, m_stone)
    parts.append(sv.make_oriented_box(f"{name}_F1", (0.0, 0.0, base_h + f1_h * 0.5), (w1, l1, f1_h), mat=m_plaster, bevel=0.02))
    parts.extend(sv.build_arched_door(name, -l1 * 0.5, 0.34, 1.38, 2.40, m_oak, m_iron, m_stone))

    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            parts.append(sv.make_oriented_box(f"{name}_P1_{sx}_{sy}", (sx * w1 * 0.5, sy * l1 * 0.5, base_h + f1_h * 0.5), (0.25, 0.25, f1_h), mat=m_oak))

    for bx in (-2.4, -1.2, 0.0, 1.2, 2.4):
        for sy in (-1.0, 1.0):
            parts.append(sv.make_beam_between(
                f"{name}_Corbel_{bx:.1f}_{sy}",
                (bx, sy * (l1 * 0.5 - 0.04), z_jetty - 0.75),
                (bx, sy * (l2 * 0.5 - 0.06), z_jetty + 0.04),
                0.16, 0.17, mat=m_oak,
            ))

    parts.append(sv.make_oriented_box(f"{name}_JettyPlate", (0.0, 0.0, z_jetty + 0.08), (w2 + 0.16, l2 + 0.16, 0.22), mat=m_oak))
    parts.append(sv.make_oriented_box(f"{name}_F2", (0.0, 0.0, z_jetty + f2_h * 0.5), (w2, l2, f2_h), mat=m_plaster, bevel=0.02))

    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            parts.append(sv.make_oriented_box(f"{name}_P2_{sx}_{sy}", (sx * w2 * 0.5, sy * l2 * 0.5, z_jetty + f2_h * 0.5), (0.25, 0.25, f2_h), mat=m_oak))
    for hz in (z_jetty + 1.15, eaves_z - 0.08):
        parts.append(sv.make_oriented_box(f"{name}_B2F_{hz:.1f}", (0.0, -l2 * 0.5, hz), (w2 + 0.16, 0.16, 0.16), mat=m_oak))
        parts.append(sv.make_oriented_box(f"{name}_B2B_{hz:.1f}", (0.0, l2 * 0.5, hz), (w2 + 0.16, 0.16, 0.16), mat=m_oak))
        parts.append(sv.make_oriented_box(f"{name}_B2L_{hz:.1f}", (-w2 * 0.5, 0.0, hz), (0.16, l2 + 0.16, 0.16), mat=m_oak))
        parts.append(sv.make_oriented_box(f"{name}_B2R_{hz:.1f}", (w2 * 0.5, 0.0, hz), (0.16, l2 + 0.16, 0.16), mat=m_oak))

    for cx_b in (-2.45, 2.45):
        parts.append(sv.make_beam_between(f"{name}_XA_{cx_b}", (cx_b - 0.65, -l2 * 0.5 - 0.02, z_jetty + 0.15), (cx_b + 0.65, -l2 * 0.5 - 0.02, z_jetty + 1.12), 0.11, 0.12, mat=m_oak))
        parts.append(sv.make_beam_between(f"{name}_XB_{cx_b}", (cx_b + 0.65, -l2 * 0.5 - 0.02, z_jetty + 0.15), (cx_b - 0.65, -l2 * 0.5 - 0.02, z_jetty + 1.12), 0.11, 0.12, mat=m_oak))

    parts.extend(sv.build_recessed_window(f"{name}_W1L", (-2.00, -l1 * 0.5, base_h + 1.58), "-Y", 0.98, 1.16, m_oak, m_glow, shuttered=True))
    parts.extend(sv.build_recessed_window(f"{name}_W1R", (2.00, -l1 * 0.5, base_h + 1.58), "-Y", 0.98, 1.16, m_oak, m_glow, shuttered=True))
    parts.extend(sv.build_recessed_window(f"{name}_W2C", (0.0, -l2 * 0.5, z_jetty + 1.96), "-Y", 1.38, 1.25, m_oak, m_glow, shuttered=True))
    parts.extend(sv.build_recessed_window(f"{name}_W2L", (-w2 * 0.5, 0.0, z_jetty + 1.96), "-X", 1.24, 1.22, m_oak, m_glow, shuttered=True))
    parts.extend(sv.build_recessed_window(f"{name}_W2R", (w2 * 0.5, 0.0, z_jetty + 1.96), "+X", 1.24, 1.22, m_oak, m_glow, shuttered=True))

    parts.extend(sv.build_pitched_layered_roof(f"{name}_Roof", w2, l2, eaves_z, eaves_z + 2.80, overhang=0.50, courses=8, mat_shingle=m_roof, mat_timber=m_oak))
    parts.append(sv.make_oriented_box(f"{name}_Chimney", (w1 * 0.35, 0.88, 5.25), (0.94, 0.94, 10.50), mat=m_stone, bevel=0.025))
    parts.append(sv.make_oriented_box(f"{name}_ChimneyCap", (w1 * 0.35, 0.88, 10.58), (1.12, 1.12, 0.24), mat=m_stone, bevel=0.02))

    return sv.finalize_asset(name, parts, coll=coll, world_loc=loc, world_rot_z=rot_z, world_scale=scale_xyz, ground_to_zero=False)


def build_house_lshape_homestead(name, loc, rot_z, scale_xyz, coll, mats):
    m_plaster = mats["WeatheredPlaster"]
    m_oak = mats["AgedDarkOak"]
    m_stone = mats["MossyCobblestone"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    wx, ly = 6.8, 4.8
    base_h, wall_h = 0.62, 3.30
    eaves_z = base_h + wall_h

    _add_deep_foundation_and_step(parts, name, wx, ly, base_h, -1.45, m_stone)
    parts.append(sv.make_oriented_box(f"{name}_MainBody", (0.0, 0.0, base_h + wall_h * 0.5), (wx, ly, wall_h), mat=m_plaster, bevel=0.02))
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            parts.append(sv.make_oriented_box(f"{name}_MP_{sx}_{sy}", (sx * wx * 0.5, sy * ly * 0.5, base_h + wall_h * 0.5), (0.24, 0.24, wall_h), mat=m_oak))

    main_roof = sv.build_pitched_layered_roof(f"{name}_MainRoof", ly, wx, eaves_z, eaves_z + 2.40, overhang=0.48, courses=7, mat_shingle=m_roof, mat_timber=m_oak)
    for p in main_roof:
        p.rotation_euler.z += math.radians(90.0)
    parts.extend(main_roof)

    ww, wl = 3.4, 3.6
    wcx, wcy = 1.55, -1.95
    parts.append(sv.make_oriented_box(f"{name}_WingPlinth", (wcx, wcy, (base_h - 0.85) * 0.5), (ww + 0.26, wl + 0.26, base_h + 0.85), mat=m_stone, bevel=0.025))
    parts.append(sv.make_oriented_box(f"{name}_WingBody", (wcx, wcy, base_h + wall_h * 0.5), (ww, wl, wall_h), mat=m_plaster, bevel=0.02))
    for sx in (-1.0, 1.0):
        parts.append(sv.make_oriented_box(f"{name}_WP_{sx}", (wcx + sx * ww * 0.5, wcy - wl * 0.5, base_h + wall_h * 0.5), (0.24, 0.24, wall_h), mat=m_oak))

    wing_roof = sv.build_pitched_layered_roof(f"{name}_WingRoof", ww, wl + 0.8, eaves_z, eaves_z + 2.15, overhang=0.44, courses=6, mat_shingle=m_roof, mat_timber=m_oak)
    for p in wing_roof:
        p.location.x += wcx
        p.location.y += wcy + 0.3
    parts.extend(wing_roof)

    parts.extend(sv.build_arched_door(name, -ly * 0.5, 0.32, 1.30, 2.38, m_oak, m_iron, m_stone, offset_x=-1.45))
    parts.extend(sv.build_recessed_window(f"{name}_WingWinF", (wcx, wcy - wl * 0.5, base_h + 1.62), "-Y", 1.18, 1.20, m_oak, m_glow, shuttered=True))
    parts.extend(sv.build_recessed_window(f"{name}_WinL", (-wx * 0.5, 0.0, base_h + 1.62), "-X", 1.22, 1.18, m_oak, m_glow))
    parts.extend(sv.build_recessed_window(f"{name}_WinB", (-0.8, ly * 0.5, base_h + 1.62), "+Y", 1.28, 1.18, m_oak, m_glow))

    parts.append(sv.make_oriented_box(f"{name}_Chimney", (-2.05, 0.80, 3.50), (0.90, 0.90, 7.00), mat=m_stone, bevel=0.025))
    return sv.finalize_asset(name, parts, coll=coll, world_loc=loc, world_rot_z=rot_z, world_scale=scale_xyz, ground_to_zero=False)


def build_cottage_steep_rustic(name, loc, rot_z, scale_xyz, coll, mats):
    m_plaster = mats["WeatheredPlaster"]
    m_oak = mats["AgedDarkOak"]
    m_stone = mats["MossyCobblestone"]
    m_roof = mats["LayeredRoofShingles"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    parts = []
    wx, ly = 5.0, 4.7
    base_h, wall_h = 0.70, 2.95
    eaves_z = base_h + wall_h

    _add_deep_foundation_and_step(parts, name, wx, ly, base_h, 0.0, m_stone)
    parts.append(sv.make_oriented_box(f"{name}_Body", (0.0, 0.0, base_h + wall_h * 0.5), (wx, ly, wall_h), mat=m_plaster, bevel=0.02))
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            parts.append(sv.make_oriented_box(f"{name}_Corner_{sx}_{sy}", (sx * wx * 0.5, sy * ly * 0.5, base_h + wall_h * 0.5), (0.23, 0.23, wall_h), mat=m_oak))

    parts.extend(sv.build_arched_door(name, -ly * 0.5, 0.36, 1.24, 2.30, m_oak, m_iron, m_stone))
    parts.extend(sv.build_recessed_window(f"{name}_WL", (-wx * 0.5, 0.0, base_h + 1.52), "-X", 1.06, 1.08, m_oak, m_glow, shuttered=True))
    parts.extend(sv.build_recessed_window(f"{name}_WR", (wx * 0.5, 0.0, base_h + 1.52), "+X", 1.06, 1.08, m_oak, m_glow))
    parts.extend(sv.build_recessed_window(f"{name}_WGable", (0.0, -ly * 0.5 + 0.04, eaves_z + 1.10), "-Y", 0.76, 0.88, m_oak, m_glow))

    parts.extend(sv.build_pitched_layered_roof(f"{name}_SteepRoof", wx, ly, eaves_z, eaves_z + 3.05, overhang=0.54, courses=8, mat_shingle=m_roof, mat_timber=m_oak))
    parts.append(sv.make_oriented_box(f"{name}_Chimney", (wx * 0.32, 0.68, 3.55), (0.82, 0.82, 7.10), mat=m_stone, bevel=0.025))

    return sv.finalize_asset(name, parts, coll=coll, world_loc=loc, world_rot_z=rot_z, world_scale=scale_xyz, ground_to_zero=False)


def main():
    print("=" * 76)
    print("PHASE C (PART 1): VILLAGE HOUSES ON EXPANDED 1.8x LAYOUT (NO TENT!)")
    print("=" * 76)
    if not os.path.exists(sv.BLEND_PATH):
        raise RuntimeError(f"Missing {sv.BLEND_PATH}")

    bpy.ops.wm.open_mainfile(filepath=sv.BLEND_PATH)
    sv.ensure_all_phase_collections()
    coll = sv.clear_only_collection(sv.COLL_HOUSES)
    mats = sv.ensure_materials(regen_terrain_splat=False, regen_custom=False)

    # Spacious ~1.8x spread around the open central crossroads & village lanes (all clear of roads!)
    house_layout = [
        ("House_01_CenterWest_Homestead", build_house_lshape_homestead, -18.5, 11.5, 2.0, 3.0, (1.02, 1.02, 1.02)),
        ("House_02_CenterSouth_TwoStory", build_house_twostory_jettied, -12.8, -17.5, 1.5, -9.0, (1.04, 1.04, 1.04)),
        ("House_03_NorthPlaza_Cottage", build_cottage_cozy_porch, 10.5, 18.2, 2.0, 6.0, (1.00, 1.00, 1.02)),
        ("House_04_EastCrossroads_TwoStory", build_house_twostory_jettied, 20.5, -10.5, 4.0, -2.0, (0.98, 0.98, 1.00)),
        ("House_05_NorthEast_ArtisanCottage", build_cottage_steep_rustic, 22.8, 18.5, 13.0, 26.5, (1.04, 1.02, 1.05)),
        ("House_06_SouthEast_Cottage", build_cottage_cozy_porch, 10.2, -33.5, 11.0, -23.0, (0.98, 0.98, 1.00)),
        ("House_07_Lakeside_FishermanCottage", build_cottage_steep_rustic, -25.8, -26.5, -14.5, -33.0, (1.00, 1.04, 1.02)),
        ("House_08_BridgeRoad_GuardCottage", build_cottage_steep_rustic, -26.5, 23.8, -18.0, 29.0, (0.96, 0.96, 0.98)),
        ("House_09_FarmRoad_MillerCottage", build_cottage_cozy_porch, 26.2, 8.8, 25.0, 1.2, (0.96, 0.96, 0.98)),
    ]

    for h_name, fn, hx, hy, tx, ty, scl in house_layout:
        hz = sv.sample_height(hx, hy)
        fn(h_name, (hx, hy, hz), sv.yaw_facing(hx, hy, tx, ty), scl, coll, mats)
        print(f"  -> Placed {h_name} at ({hx:.1f}, {hy:.1f}, {hz:.2f})")

    sv.ensure_golden_hour_world_and_preview_lights()
    sv.save_checkpoint_blend()
    print("[Phase C - Village Houses] COMPLETE!")


if __name__ == "__main__":
    main()
