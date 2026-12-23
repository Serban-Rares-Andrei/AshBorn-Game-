#!/usr/bin/env python3
"""
phase6_props_and_lights.py (Phase C Overhaul — NO Central Fountain, Detailed Barrels & Crates!)
===============================================================================================
Populates `06_Props_and_Lights` on the expanded 280m x 280m Starter Village:
  - NO central fountain/well! The central crossroads at (2.0, 3.0) stays wide open,
    natural, and breathable!
  - Striped Merchant Stall set cleanly back on the NE plaza shoulder (11.8, 10.5)
    stocked with high-detail 14-stave riveted-iron barrels & framed crates!
  - 2 Spoked-Wheel Medieval Wooden Cargo Carts loaded with detailed stave barrels & crates.
  - 4 Directional Wooden Signposts at major road forks.
  - 18 Timber & Wrought-Iron Street Lanterns along the expanded avenues.
  - 9 Yard Clusters of HIGH-DETAIL 14-Stave Riveted Barrels, Relief-Framed Beveled Crates,
    and Covered Firewood Stacks beside the 9 houses & watermill.
  - Showcase Cameras & High-Res Verification Renders!
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import sv_common as sv


def _add_point_light(name, loc, energy, color, radius, coll, cast_shadow=True):
    ld = bpy.data.lights.new(name, type="POINT")
    ld.energy = energy
    ld.color = color
    if hasattr(ld, "use_shadow"):
        ld.use_shadow = cast_shadow
    if hasattr(ld, "shadow_soft_size"):
        ld.shadow_soft_size = radius
    lo = bpy.data.objects.new(name, ld)
    lo.location = Vector(loc)
    coll.objects.link(lo)
    return lo


def build_market_stall_detailed(coll, mats):
    print("[Phase C / 06_Props] Building Plaza Shoulder Market Stall with Detailed Barrels & Crates (NO Central Well!)...")
    m_oak = mats["AgedDarkOak"]
    m_cb_oak = mats["WeatheredCrateBarrelOak"]
    m_iron = mats["ForgedDarkIron"]
    m_cloth = mats["HeraldicStripedCloth"]

    ms_parts, skip_uv = [], []
    for sx in (-1.65, 1.65):
        ms_parts.append(sv.make_oriented_box(f"MS_PF_{sx}", (sx, -0.90, 1.20), (0.15, 0.15, 2.45), mat=m_oak))
        ms_parts.append(sv.make_oriented_box(f"MS_PB_{sx}", (sx, 0.90, 1.42), (0.15, 0.15, 2.88), mat=m_oak))
        ms_parts.append(sv.make_beam_between(f"MS_Rf_{sx}", (sx, -1.16, 2.34), (sx, 1.08, 2.85), 0.13, 0.13, mat=m_oak))
    ms_parts.append(sv.make_oriented_box("MS_Top", (0.0, -0.58, 0.96), (3.55, 0.85, 0.09), mat=m_cb_oak))
    ms_parts.append(sv.make_oriented_box("MS_Front", (0.0, -0.88, 0.50), (3.25, 0.07, 0.92), mat=m_cb_oak))

    bm_a = bmesh.new()
    uv_l = bm_a.loops.layers.uv.new("UVMap")
    nu, nv = 16, 8
    grid = []
    for iv in range(nv + 1):
        fv = iv / float(nv)
        row = []
        for iu in range(nu + 1):
            fu = iu / float(nu)
            sag = -0.075 * math.sin(fv * math.pi) * (0.4 + 0.6 * math.sin(fu * math.pi))
            row.append(bm_a.verts.new(((fu - 0.5) * 3.75, -1.20 + fv * 2.35, 2.32 + fv * 0.54 + sag)))
        grid.append(row)
    for iv in range(nv):
        for iu in range(nu):
            f = bm_a.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))
            for lp, uv in zip(f.loops, ((iu / nu, 0.56 + 0.4 * (iv / nv)), ((iu + 1) / nu, 0.56 + 0.4 * (iv / nv)), ((iu + 1) / nu, 0.56 + 0.4 * ((iv + 1) / nv)), (iu / nu, 0.56 + 0.4 * ((iv + 1) / nv)))):
                lp[uv_l].uv = uv
    awn = sv.new_mesh_object("MS_Awning", bm_a, mat=m_cloth)
    sv.add_modifiers(awn, solidify=0.02, subsurf=1)
    ms_parts.append(awn)
    skip_uv.append(awn)

    # Stocked with Detailed 14-Stave Riveted Barrels & Framed Relief Crates!
    ms_parts.extend(sv.build_detailed_stave_barrel("MS_Barrel1", (1.28, 0.35, 0.0), 1.0, m_cb_oak, m_iron, rot_z_deg=15.0))
    ms_parts.extend(sv.build_detailed_stave_barrel("MS_Barrel2", (2.15, -0.35, 0.0), 0.90, m_cb_oak, m_iron, rot_z_deg=-25.0))
    ms_parts.extend(sv.build_detailed_framed_crate("MS_Crate1", (-1.05, 0.35, 0.0), (0.74, 0.74, 0.68), 12.0, m_cb_oak, m_iron))
    ms_parts.extend(sv.build_detailed_framed_crate("MS_Crate2", (-0.20, 0.40, 0.0), (0.58, 0.58, 0.54), -9.0, m_cb_oak, m_iron))

    mx, my = 12.8, 10.6
    sv.finalize_asset(
        "Prop_Plaza_Market_Stall", ms_parts, coll=coll,
        world_loc=(mx, my, sv.sample_height(mx, my)),
        world_rot_z=sv.yaw_facing(mx, my, 2.0, 3.0),
        skip_uv_objs=skip_uv, ground_to_zero=True,
    )


def build_wooden_cargo_cart(name, loc, rot_z, coll, mats):
    m_oak = mats["AgedDarkOak"]
    m_cb_oak = mats["WeatheredCrateBarrelOak"]
    m_iron = mats["ForgedDarkIron"]
    m_straw = mats["GoldenStrawAndHay"]

    parts = []
    r_wh = 0.64
    axle_z = r_wh
    parts.append(sv.make_oriented_box(f"{name}_Axle", (0.0, 0.0, axle_z), (2.02, 0.15, 0.15), mat=m_oak))
    parts.append(sv.make_oriented_box(f"{name}_Bed", (0.0, 0.10, axle_z + 0.15), (1.50, 2.48, 0.11), mat=m_cb_oak))

    for sx in (-1.0, 1.0):
        wx = sx * 0.92
        n_sp = 10
        for si in range(n_sp):
            a0, a1 = (2.0 * math.pi * si) / n_sp, (2.0 * math.pi * (si + 1)) / n_sp
            p0 = (wx, math.cos(a0) * r_wh, axle_z + math.sin(a0) * r_wh)
            p1 = (wx, math.cos(a1) * r_wh, axle_z + math.sin(a1) * r_wh)
            parts.append(sv.make_beam_between(f"{name}_WRim_{int(sx)}_{si}", p0, p1, 0.10, 0.12, mat=m_oak))
            parts.append(sv.make_beam_between(f"{name}_WSpk_{int(sx)}_{si}", (wx, 0.0, axle_z), p0, 0.065, 0.065, mat=m_oak))
        parts.append(sv.loft_stations(f"{name}_WHub_{int(sx)}", [
            {"center": (wx - 0.11, 0, axle_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.15, "rv": 0.15},
            {"center": (wx + 0.11, 0, axle_z), "u_axis": (0, 1, 0), "v_axis": (0, 0, 1), "ru": 0.15, "rv": 0.15},
        ], segs=10, mat=m_iron))

        for py in (-1.00, -0.32, 0.36, 1.05):
            parts.append(sv.make_oriented_box(f"{name}_Stk_{int(sx)}_{py:.2f}", (sx * 0.72, py, axle_z + 0.54), (0.08, 0.08, 0.72), mat=m_oak))
        for rz in (axle_z + 0.44, axle_z + 0.80):
            parts.append(sv.make_oriented_box(f"{name}_Rail_{int(sx)}_{rz:.2f}", (sx * 0.72, 0.10, rz), (0.06, 2.48, 0.10), mat=m_cb_oak))
        parts.append(sv.make_beam_between(f"{name}_Shf_{int(sx)}", (sx * 0.48, -1.10, axle_z + 0.12), (sx * 0.40, -2.65, 0.12), 0.09, 0.09, mat=m_oak))

    # Loaded with High-Detail Stave Barrel & Framed Relief Crate!
    parts.extend(sv.build_detailed_stave_barrel(f"{name}_CBarrel", (-0.30, 0.48, axle_z + 0.20), 0.88, m_cb_oak, m_iron, rot_z_deg=20.0))
    parts.extend(sv.build_detailed_framed_crate(f"{name}_CCrate", (0.34, 0.45, axle_z + 0.20), (0.62, 0.64, 0.58), -8.0, m_cb_oak, m_iron))
    parts.append(sv.make_oriented_box(f"{name}_CHay", (0.0, -0.48, axle_z + 0.44), (1.16, 0.86, 0.48), mat=m_straw, bevel=0.08))

    return sv.finalize_asset(name, parts, coll=coll, world_loc=loc, world_rot_z=rot_z, ground_to_zero=True)


def _make_3d_sign_text_mesh(obj_name, label_text, board_center_x, face_y, board_z, rot_z_deg, is_back_face, mat_text):
    """
    Creates crisp, bold 3D raised medieval painted lettering on a wooden signpost board face,
    with fast planar UVs so both Front (-Y) and Back (+Y) sides read cleanly left-to-right!
    """
    cd = bpy.data.curves.new(name=f"{obj_name}_Curve", type="FONT")
    cd.body = label_text
    # Auto-fit character size so long labels ("DRAGON BRIDGE") and short labels ("EAST FARM") fill the plank crisply!
    char_count = max(len(label_text), 7)
    cd.size = min(0.142, 1.34 / float(char_count))
    cd.space_character = 1.03
    cd.extrude = 0.0055
    cd.offset = 0.0024
    cd.resolution_u = 3
    cd.align_x = "CENTER"
    cd.align_y = "CENTER"

    txt_obj = bpy.data.objects.new(obj_name, cd)
    bpy.context.scene.collection.objects.link(txt_obj)
    sv.activate_only(txt_obj)
    bpy.ops.object.convert(target="MESH")
    bpy.data.curves.remove(cd)

    txt_obj.data.materials.clear()
    txt_obj.data.materials.append(mat_text)

    # Orient upright on board face: Front (-Y) uses Rx(+90 deg); Back (+Y) uses Rz(180 deg) @ Rx(+90 deg) so text reads L->R from back too!
    bm_t = bmesh.new()
    bm_t.from_mesh(txt_obj.data)
    rot_face = Matrix.Rotation(math.radians(90.0), 4, "X")
    if is_back_face:
        rot_face = Matrix.Rotation(math.radians(180.0), 4, "Z") @ rot_face
    bmesh.ops.transform(bm_t, matrix=rot_face, verts=bm_t.verts)
    bmesh.ops.translate(bm_t, vec=Vector((board_center_x, face_y, board_z)), verts=bm_t.verts)
    bmesh.ops.transform(bm_t, matrix=Matrix.Rotation(math.radians(rot_z_deg), 4, "Z"), verts=bm_t.verts)

    uv_l = bm_t.loops.layers.uv.get("UVMap") or bm_t.loops.layers.uv.new("UVMap")
    for f in bm_t.faces:
        for lp in f.loops:
            lp[uv_l].uv = (lp.vert.co.x * 0.65 + 0.5, lp.vert.co.z * 0.65 + 0.5)
    bmesh.ops.recalc_face_normals(bm_t, faces=bm_t.faces)
    bm_t.to_mesh(txt_obj.data)
    bm_t.free()
    txt_obj.data.update()
    return txt_obj


def build_signpost(name, loc, board_specs, coll, mats):
    m_oak = mats["AgedDarkOak"]
    m_cb_oak = mats["WeatheredCrateBarrelOak"]
    m_stone = mats["MossyCobblestone"]
    m_iron = mats["ForgedDarkIron"]
    m_letter = mats["WeatheredPlaster"]  # High-contrast warm ivory-parchment paint against dark oak plank!

    parts = [
        sv.make_oriented_box(f"{name}_Base", (0.0, 0.0, 0.12), (0.58, 0.58, 0.46), taper_top=0.76, mat=m_stone, bevel=0.02),
        sv.make_oriented_box(f"{name}_Post", (0.0, 0.0, 1.40), (0.18, 0.18, 2.68), taper_top=0.88, mat=m_oak, bevel=0.014),
        sv.make_oriented_box(f"{name}_PostCap", (0.0, 0.0, 2.76), (0.23, 0.23, 0.08), taper_top=0.65, mat=m_iron, bevel=0.010),
    ]
    skip_uv = []

    top_board_z = 2.42 if len(board_specs) >= 4 else 2.32
    for idx, (ang_z, label_text) in enumerate(board_specs):
        sz = top_board_z - idx * 0.34
        # Forged-iron mounting collar around the oak post for each directional plank
        parts.append(sv.make_oriented_box(f"{name}_Collar_{idx}", (0.0, 0.0, sz), (0.21, 0.21, 0.09), rot_deg=(0, 0, ang_z), mat=m_iron, bevel=0.006))

        # 1) Outer beveled weathered-oak directional arrow board
        bm_s = bmesh.new()
        w, h, t = 1.48, 0.30, 0.052
        pts_2d = [(-0.12, -h * 0.5), (w * 0.82, -h * 0.5), (w, 0.0), (w * 0.82, h * 0.5), (-0.12, h * 0.5)]
        fv = [bm_s.verts.new((px, -t * 0.5, pz)) for px, pz in pts_2d]
        bv = [bm_s.verts.new((px, t * 0.5, pz)) for px, pz in pts_2d]
        bm_s.faces.new(fv)
        bm_s.faces.new(list(reversed(bv)))
        for k in range(len(fv)):
            nk = (k + 1) % len(fv)
            bm_s.faces.new((fv[k], bv[k], bv[nk], fv[nk]))
        bmesh.ops.transform(bm_s, matrix=Matrix.Rotation(math.radians(ang_z), 4, "Z"), verts=bm_s.verts)
        bmesh.ops.translate(bm_s, vec=Vector((0.0, 0.0, sz)), verts=bm_s.verts)
        brd = sv.new_mesh_object(f"{name}_Brd_{idx}", bm_s, mat=m_cb_oak)
        sv.add_modifiers(brd, bevel_width=0.008, weighted_normal=True)
        parts.append(brd)

        # 2) Dark-stained oak inner nameplate backing on both faces for maximum lettering contrast!
        bm_p = bmesh.new()
        pw0, pw1, ph, pt = 0.145, w * 0.80, h * 0.76, t + 0.006
        p_pts = [(pw0, -ph * 0.5), (pw1, -ph * 0.5), (pw1 + 0.11, 0.0), (pw1, ph * 0.5), (pw0, ph * 0.5)]
        pfv = [bm_p.verts.new((px, -pt * 0.5, pz)) for px, pz in p_pts]
        pbv = [bm_p.verts.new((px, pt * 0.5, pz)) for px, pz in p_pts]
        bm_p.faces.new(pfv)
        bm_p.faces.new(list(reversed(pbv)))
        for k in range(len(pfv)):
            nk = (k + 1) % len(pfv)
            bm_p.faces.new((pfv[k], pbv[k], pbv[nk], pfv[nk]))
        bmesh.ops.transform(bm_p, matrix=Matrix.Rotation(math.radians(ang_z), 4, "Z"), verts=bm_p.verts)
        bmesh.ops.translate(bm_p, vec=Vector((0.0, 0.0, sz)), verts=bm_p.verts)
        plq = sv.new_mesh_object(f"{name}_Plq_{idx}", bm_p, mat=m_oak)
        parts.append(plq)

        # 3) Crisp 3D Raised Legible Painted Lettering on BOTH Front (-Y) and Back (+Y) faces (100% clear of post collar)!
        text_cx = 0.685
        face_offset = pt * 0.5 + 0.0025
        txt_front = _make_3d_sign_text_mesh(f"{name}_TxtF_{idx}", label_text, text_cx, -face_offset, sz, ang_z, False, m_letter)
        txt_back = _make_3d_sign_text_mesh(f"{name}_TxtB_{idx}", label_text, text_cx, face_offset, sz, ang_z, True, m_letter)
        parts.extend([txt_front, txt_back])
        skip_uv.extend([txt_front, txt_back])

    return sv.finalize_asset(name, parts, coll=coll, world_loc=loc, skip_uv_objs=skip_uv, ground_to_zero=False)


def build_street_lanterns_and_lights(coll, mats):
    print("[Phase C / 06_Lights] Placing 18 Street Lanterns & Hero Accent Lights...")
    m_stone = mats["MossyCobblestone"]
    m_oak = mats["AgedDarkOak"]
    m_iron = mats["ForgedDarkIron"]
    m_glow = mats["WarmAmberGlow"]

    l_parts = [
        sv.make_oriented_box("SL_Base", (0.0, 0.0, 0.14), (0.54, 0.54, 0.60), taper_top=0.82, mat=m_stone, bevel=0.02),
        sv.make_oriented_box("SL_Post", (0.0, 0.0, 1.98), (0.21, 0.21, 3.25), taper_top=0.80, mat=m_oak, bevel=0.015),
        sv.make_oriented_box("SL_Arm", (0.0, -0.46, 3.40), (0.13, 1.02, 0.13), mat=m_oak),
        sv.make_beam_between("SL_Brace", (0.0, -0.06, 2.88), (0.0, -0.66, 3.35), 0.095, 0.095, mat=m_oak),
        sv.make_beam_between("SL_Chain", (0.0, -0.86, 3.35), (0.0, -0.86, 3.10), 0.04, 0.04, mat=m_iron, bevel=0.0),
        sv.loft_stations("SL_Cap", [{"center": (0, -0.86, 3.00), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.22, "rv": 0.22}, {"center": (0, -0.86, 3.14), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.04, "rv": 0.04}], segs=6, mat=m_iron),
        sv.loft_stations("SL_Glass", [{"center": (0, -0.86, 2.66), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.14, "rv": 0.14}, {"center": (0, -0.86, 3.00), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.17, "rv": 0.17}], segs=6, mat=m_glow),
        sv.loft_stations("SL_Bot", [{"center": (0, -0.86, 2.58), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.05, "rv": 0.05}, {"center": (0, -0.86, 2.66), "u_axis": (1, 0, 0), "v_axis": (0, 1, 0), "ru": 0.17, "rv": 0.17}], segs=6, mat=m_iron),
    ]
    for p in l_parts:
        sv.apply_all_modifiers_and_transforms(p)
        sv.uv_smart_project(p, island_margin=0.012)
    bpy.ops.object.select_all(action="DESELECT")
    for p in l_parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = l_parts[0]
    bpy.ops.object.join()
    sl_tmp = bpy.context.active_object
    sv.shade_smooth_safe(sl_tmp)
    sl_mesh = sl_tmp.data
    sl_mesh.name = "Prop_Street_Lantern_SharedMesh"
    bpy.data.objects.remove(sl_tmp, do_unlink=True)

    # All strictly on road shoulders (distance >= 4.2m from road centerline!)
    lantern_spots = [
        (-8.8, 9.2, 2.0, 3.0),
        (11.8, -4.5, 2.0, 3.0),
        (-6.8, -7.8, 2.0, 3.0),
        (-10.5, 19.2, -13.5, 22.0),
        (-21.5, 31.8, -25.5, 33.0),
        (-33.0, 38.8, -36.5, 43.0),
        (3.8, 21.5, -0.5, 23.0),
        (19.5, 33.5, 21.0, 31.0),
        (-18.5, -2.5, -18.5, 1.5),
        (-28.5, 4.8, -31.5, 0.8),
        (-49.5, 17.5, -52.5, 15.5),
        (-34.5, -8.5, -39.5, -8.5),
        (23.5, -3.2, 23.5, 1.0),
        (33.5, -5.2, 34.5, -1.0),
        (-4.8, -19.5, -1.5, -19.5),
        (-11.2, -31.5, -8.0, -31.0),
        (-25.5, -41.8, -25.5, -38.5),
        (18.5, -36.5, 21.5, -35.0),
    ]
    for idx, (lx, ly, tx, ty) in enumerate(lantern_spots, start=1):
        lz = sv.sample_height(lx, ly)
        rz = sv.yaw_facing(lx, ly, tx, ty)
        inst = bpy.data.objects.new(f"Prop_Street_Lantern_{idx:02d}", sl_mesh)
        inst.location = Vector((lx, ly, lz))
        inst.rotation_euler = (0.0, 0.0, rz)
        coll.objects.link(inst)

        bulb_x = lx + math.sin(rz) * 0.86
        bulb_y = ly - math.cos(rz) * 0.86
        _add_point_light(f"Light_Lantern_{idx:02d}", (bulb_x, bulb_y, lz + 2.80), 105.0, (1.00, 0.72, 0.36), 0.25, coll, cast_shadow=False)

    # Hero Landmark Accent Lights
    _add_point_light("Light_MageTower_ArcaneOrb", (-60.8, 22.2, 5.60 + 18.45), 620.0, (0.20, 0.96, 0.88), 1.25, coll)
    _add_point_light("Light_Blacksmith_ForgeHearth", (-4.8, 38.3, 1.95), 360.0, (1.00, 0.46, 0.12), 0.55, coll)
    _add_point_light("Light_SE_Watchtower_Beacon", (27.5, -42.0, 10.2), 280.0, (1.00, 0.66, 0.28), 0.55, coll)


def build_high_detail_yard_barrels_and_crates(coll, mats):
    """
    Populate 9 rich yard & lane clusters using ONLY our high-detail 14-stave riveted-iron
    barrels and relief-framed beveled crates (+ covered firewood log stacks)!
    """
    print("[Phase C / 06_CratesBarrels] Building High-Detail Stave Barrels (Riveted Hoops) & Framed Relief Crates...")
    m_cb_oak = mats["WeatheredCrateBarrelOak"]
    m_oak = mats["AgedDarkOak"]
    m_iron = mats["ForgedDarkIron"]
    m_roof = mats["LayeredRoofShingles"]

    # Exportable modular showcase clusters + individual hero prop placement
    # Every cluster sits >= 5.3m from house centers so ZERO barrel or crate touches any wall!
    yard_clusters = [
        ("Prop_BarrelCrate_Cluster_01", -12.6, 15.6, 25.0),
        ("Prop_BarrelCrate_Cluster_02", -7.2, -18.6, -18.0),
        ("Prop_BarrelCrate_Cluster_03", 15.6, 20.4, 38.0),
        ("Prop_BarrelCrate_Cluster_04", 26.2, -9.2, -28.0),
        ("Prop_BarrelCrate_Cluster_05", 15.5, -33.8, 14.0),
        ("Prop_BarrelCrate_Cluster_06", -20.4, -24.8, 52.0),
        ("Prop_BarrelCrate_Cluster_07", -18.6, -38.8, 18.0),
        ("Prop_BarrelCrate_Cluster_08", -21.2, 25.4, -32.0),
        ("Prop_BarrelCrate_Cluster_09", 31.6, 10.4, 22.0),
    ]

    for c_name, cx, cy, rdeg in yard_clusters:
        cz = sv.sample_height(cx, cy)
        c_parts = []
        # Build in local cluster space around (0,0,0) so pivot is cleanly at base!
        c_parts.extend(sv.build_detailed_stave_barrel(f"{c_name}_BarA", (-0.42, 0.15, 0.0), 1.02, m_cb_oak, m_iron, rot_z_deg=rdeg))
        c_parts.extend(sv.build_detailed_stave_barrel(f"{c_name}_BarB", (0.32, -0.22, 0.0), 0.90, m_cb_oak, m_iron, rot_z_deg=rdeg + 42.0))
        c_parts.extend(sv.build_detailed_framed_crate(f"{c_name}_CrtA", (-1.22, -0.10, 0.0), (0.78, 0.78, 0.72), rdeg + 12.0, m_cb_oak, m_iron))
        c_parts.extend(sv.build_detailed_framed_crate(f"{c_name}_CrtB", (-1.18, -0.08, 0.72), (0.56, 0.56, 0.52), rdeg - 19.0, m_cb_oak, m_iron))
        sv.finalize_asset(c_name, c_parts, coll=coll, world_loc=(cx, cy, cz), world_rot_z=0.0, ground_to_zero=True)

    # 3 Authentic Covered Timber Firewood Shelters (Woodsheds / Lemnării) — clear of house walls, with grounded posts & round/split logs!
    m_bark = mats["RoughTreeBark"]
    fw_parts = []
    firewood_spots = [
        (-24.2, 8.6, 18.0),
        (28.2, 20.0, -32.0),
        (-31.2, -24.5, 38.0),
    ]
    for fi, (fx, fy, rdeg) in enumerate(firewood_spots):
        fz = sv.sample_height(fx, fy)
        rad = math.radians(rdeg)
        cs, sn = math.cos(rad), math.sin(rad)

        def to_fw(lx, ly, lz):
            return (fx + lx * cs - ly * sn, fy + lx * sn + ly * cs, fz + lz)

        # 1) Grounded oak sleeper skids resting into the earth so logs never float on uneven ground
        for sx_sk in (-0.64, 0.64):
            fw_parts.append(sv.make_beam_between(
                f"FW_Skid_{fi}_{sx_sk:.2f}",
                to_fw(sx_sk, -0.48, 0.03),
                to_fw(sx_sk, 0.48, 0.03),
                0.14, 0.14, mat=m_oak, bevel=0.012,
            ))

        # 2) 4 Sturdy Grounded Corner Support Posts + Front/Back Roof Purlins + Side Retaining Crossbars
        z_front_top, z_back_top = 1.38, 1.14
        for sx_p in (-0.96, 0.96):
            fw_parts.append(sv.make_beam_between(f"FW_PostF_{fi}_{sx_p:.2f}", to_fw(sx_p, -0.50, -0.22), to_fw(sx_p, -0.50, z_front_top), 0.13, 0.13, mat=m_oak, bevel=0.010))
            fw_parts.append(sv.make_beam_between(f"FW_PostB_{fi}_{sx_p:.2f}", to_fw(sx_p, 0.50, -0.22), to_fw(sx_p, 0.50, z_back_top), 0.13, 0.13, mat=m_oak, bevel=0.010))
            # Side retaining rails holding the stacked round logs inside the shelter
            for rz_rail in (0.38, 0.76):
                fw_parts.append(sv.make_beam_between(f"FW_SideRail_{fi}_{sx_p:.2f}_{rz_rail:.2f}", to_fw(sx_p, -0.48, rz_rail), to_fw(sx_p, 0.48, rz_rail), 0.07, 0.09, mat=m_oak))
            # Sloped side rafters supporting the roof
            fw_parts.append(sv.make_beam_between(f"FW_Rafter_{fi}_{sx_p:.2f}", to_fw(sx_p, -0.64, z_front_top + 0.03), to_fw(sx_p, 0.64, z_back_top - 0.03), 0.10, 0.11, mat=m_oak))

        fw_parts.append(sv.make_beam_between(f"FW_PurlinF_{fi}", to_fw(-1.06, -0.50, z_front_top), to_fw(1.06, -0.50, z_front_top), 0.11, 0.11, mat=m_oak))
        fw_parts.append(sv.make_beam_between(f"FW_PurlinB_{fi}", to_fw(-1.06, 0.50, z_back_top), to_fw(1.06, 0.50, z_back_top), 0.11, 0.11, mat=m_oak))

        # 3) Properly Pitched 4-Course Layered Shingle Lean-To Roof (built in local frame so zero Euler twist!)
        for ci in range(4):
            tf = (ci + 0.5) / 4.0
            ry_c = -0.64 + tf * 1.28
            rz_c = (z_front_top + 0.10) * (1.0 - tf) + (z_back_top - 0.02) * tf + (3 - ci) * 0.012
            bm_rf = bmesh.new()
            bmesh.ops.create_cube(bm_rf, size=1.0)
            for v in bm_rf.verts:
                v.co.x *= 2.24
                v.co.y *= 0.38
                v.co.z *= 0.055
            bmesh.ops.transform(bm_rf, matrix=Matrix.Rotation(math.radians(-11.0), 4, "X"), verts=bm_rf.verts)
            bmesh.ops.translate(bm_rf, vec=Vector((0.0, ry_c, rz_c)), verts=bm_rf.verts)
            bmesh.ops.transform(bm_rf, matrix=Matrix.Rotation(rad, 4, "Z"), verts=bm_rf.verts)
            bmesh.ops.translate(bm_rf, vec=Vector((fx, fy, fz)), verts=bm_rf.verts)
            rf_o = sv.new_mesh_object(f"FW_ShingleCourse_{fi}_{ci}", bm_rf, mat=m_roof)
            sv.add_modifiers(rf_o, bevel_width=0.009, weighted_normal=True)
            fw_parts.append(rf_o)

        # 4) Honeycombed Stacks of Natural Round Bark Logs & Split Wedge Firewood Billets (NO square chocolate-bar cubes!)
        row_counts = (6, 5, 6, 4)
        for row, n_col in enumerate(row_counts):
            lz = 0.18 + row * 0.185
            x_start = -0.5 * (n_col - 1) * 0.235
            for col in range(n_col):
                jit_x = 0.014 * math.sin(fi * 5 + row * 3 + col * 7)
                jit_len = 0.035 * math.cos(fi * 3 + row * 7 + col * 5)
                lx = x_start + col * 0.235 + jit_x
                r_log = 0.108 + 0.010 * math.sin(row * 4 + col * 3)
                y0_l, y1_l = -0.44 - jit_len, 0.44 + jit_len
                u_ax = (cs, sn, 0.0)
                v_ax = (0.0, 0.0, 1.0)
                is_split = ((row + col + fi) % 2 == 1)

                def billet_profile(theta, _s_idx, _ex, split_flag=is_split, ang_off=(row * 1.1 + col * 0.7)):
                    # Half-split firewood wedges flatten one chord face; whole round logs have subtle organic bark knots!
                    knot = 1.0 + 0.06 * math.sin(theta * 3.0 + ang_off)
                    if split_flag and math.sin(theta + ang_off) > 0.28:
                        return knot * 0.92, knot * 0.58, 0.0, 0.0
                    return knot, knot, 0.0, 0.0

                # Bark cylinder body + crisp lighter heartwood cut end-caps
                fw_parts.append(sv.loft_stations(f"FW_Bark_{fi}_{row}_{col}", [
                    {"center": to_fw(lx, y0_l + 0.015, lz), "u_axis": u_ax, "v_axis": v_ax, "ru": r_log, "rv": r_log},
                    {"center": to_fw(lx, y1_l - 0.015, lz), "u_axis": u_ax, "v_axis": v_ax, "ru": r_log * 0.97, "rv": r_log * 0.97},
                ], segs=9, cap_start=False, cap_end=False, mat=m_bark, profile_fn=billet_profile))
                for end_s, y_cap in ((-1, y0_l), (1, y1_l)):
                    fw_parts.append(sv.loft_stations(f"FW_CutEnd_{fi}_{row}_{col}_{end_s}", [
                        {"center": to_fw(lx, y_cap, lz), "u_axis": u_ax, "v_axis": v_ax, "ru": r_log * 0.92, "rv": r_log * 0.92},
                        {"center": to_fw(lx, y_cap - end_s * 0.018, lz), "u_axis": u_ax, "v_axis": v_ax, "ru": r_log * 0.95, "rv": r_log * 0.95},
                    ], segs=9, cap_start=True, cap_end=True, mat=m_cb_oak, profile_fn=billet_profile))

    sv.finalize_asset("Prop_Village_Firewood_Stacks", fw_parts, coll=coll, world_loc=(0, 0, 0), ground_to_zero=False)


def setup_showcase_cameras_and_renders(coll):
    print("[Phase C / 06_Renders] Rendering 6 High-Res V2 Verification Views...")
    cam_specs = [
        ("Cam_01_Aerial_ExpandedVillage", (-12.0, -126.0, 92.0), (-8.0, 12.0, 1.5), 24.0, "V2_01_Aerial_Expanded_Village.png"),
        ("Cam_02_Winged_Dragon_Bridge", (-24.0, 26.0, 7.2), (-43.5, 62.0, 5.5), 24.0, "V2_02_Winged_Bone_Dragon_Bridge.png"),
        ("Cam_03_Open_Crossroads_And_Crates", (-10.4, 13.0, 1.95), (-13.2, 15.6, 0.52), 34.0, "V2_03_Detailed_Barrels_And_Crates_Close.png"),
        ("Cam_04_Blacksmith_Forge_Close", (-5.8, 28.5, 3.2), (-3.8, 37.5, 1.8), 28.0, "V2_04_Blacksmith_Brick_Forge.png"),
        ("Cam_05_Expanded_Training_And_MageTower", (-31.0, -24.0, 10.5), (-53.0, -6.0, 4.5), 24.0, "V2_05_Training_Polygon_And_MageTower.png"),
        ("Cam_06_Organic_Lakeside_Watermill_Dock", (-46.0, -76.0, 14.5), (-22.0, -38.0, 1.5), 26.0, "V2_06_Organic_Lake_And_Water.png"),
    ]
    for c_name, c_loc, c_tgt, c_lens, out_png in cam_specs:
        sv.render_checkpoint_preview(c_name, c_loc, c_tgt, out_png, lens=c_lens)

    for old_c in ("Cam_PhaseA_Aerial", "Cam_PhaseB_DragonBridge_VillageView", "Cam_PhaseB_DragonBridge_SkullFront", "Cam_PhaseB_Blacksmith_Close", "Cam_PhaseB_TrainingPolygon", "Cam_PhaseB_LushFarm"):
        if old_c in bpy.data.objects:
            cd = bpy.data.objects[old_c].data
            bpy.data.objects.remove(bpy.data.objects[old_c], do_unlink=True)
            if cd and cd.users == 0:
                bpy.data.cameras.remove(cd)

    bpy.context.scene.camera = bpy.data.objects.get("Cam_01_Aerial_ExpandedVillage")


def main():
    print("=" * 76)
    print("PHASE C (PART 3): DETAILED BARRELS & CRATES, PROPS, LIGHTS & RENDERS")
    print("=" * 76)
    if not os.path.exists(sv.BLEND_PATH):
        raise RuntimeError(f"Missing {sv.BLEND_PATH}")

    bpy.ops.wm.open_mainfile(filepath=sv.BLEND_PATH)
    sv.ensure_all_phase_collections()
    coll = sv.clear_only_collection(sv.COLL_PROPS)
    mats = sv.ensure_materials(regen_terrain_splat=False, regen_custom=False)

    sv.ensure_golden_hour_world_and_preview_lights()
    build_market_stall_detailed(coll, mats)

    build_wooden_cargo_cart("Prop_Wooden_Cart_Market", (15.5, -3.5, sv.sample_height(15.5, -3.5)), math.radians(28.0), coll, mats)
    build_wooden_cargo_cart("Prop_Wooden_Cart_Blacksmith", (-10.5, 33.2, sv.sample_height(-10.5, 33.2)), math.radians(-48.0), coll, mats)

    sign_specs = [
        ("Prop_Signpost_01_CentralCrossroads", (-7.2, 8.8), (
            (131.0, "DRAGON BRIDGE"),
            (80.0, "BLACKSMITH"),
            (-168.0, "TRAINING YARD"),
            (-11.0, "EAST FARM"),
        )),
        ("Prop_Signpost_02_DragonBridge", (-29.5, 41.2), (
            (120.0, "NORTH WILDS"),
            (-50.0, "VILLAGE PLAZA"),
        )),
        ("Prop_Signpost_03_MageHillAndTraining", (-28.5, -4.2), (
            (140.0, "MAGE TOWER"),
            (-158.0, "TRAINING YARD"),
            (13.0, "VILLAGE PLAZA"),
        )),
        ("Prop_Signpost_04_SouthFork", (4.8, -16.5), (
            (-128.0, "LAKE & MILL"),
            (-48.0, "WATCHTOWER"),
            (98.0, "VILLAGE PLAZA"),
        )),
    ]
    for s_name, (sx, sy), board_specs in sign_specs:
        build_signpost(s_name, (sx, sy, sv.sample_height(sx, sy)), board_specs, coll, mats)

    build_street_lanterns_and_lights(coll, mats)
    build_high_detail_yard_barrels_and_crates(coll, mats)
    setup_showcase_cameras_and_renders(coll)

    sv.save_checkpoint_blend()
    print("[Phase C - Props, Detailed Barrels/Crates & Lights] COMPLETE!")


if __name__ == "__main__":
    main()
