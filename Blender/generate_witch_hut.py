"""
Sculpts a spooky, crooked dark-fantasy Witch's Hut ("Cabanuta de Vrajitoare")
complete with exterior witch coven yard props (skull totems, ritual stone circle,
outdoor bubbling cauldron, witch broom, potion crates, and gnarled dead trees).

Exports upright Y-up FBX (`bake_space_transform=True`) to:
  Assets/SoloLeveling/Resources/LootMeshes/Witch_Hut.fbx
"""

import math
import os
import random
import bpy
import bmesh
from mathutils import Matrix, Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
OUT_PATH = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources", "LootMeshes", "Witch_Hut.fbx")


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, color, metallic=0.0, roughness=0.78, emission=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def init_mats():
    return {
        "charred_wood": make_mat("WitchCharredWood", (0.055, 0.042, 0.045), roughness=0.84),
        "plank_wood": make_mat("WitchDarkPlank", (0.095, 0.068, 0.058), roughness=0.80),
        "moss_stone": make_mat("WitchMossStone", (0.085, 0.095, 0.090), roughness=0.90),
        "roof_slate": make_mat("WitchRoofSlate", (0.045, 0.042, 0.065), roughness=0.72),
        "iron": make_mat("WitchForgedIron", (0.075, 0.078, 0.088), metallic=0.86, roughness=0.44),
        "bronze": make_mat("WitchAgedBronze", (0.36, 0.25, 0.14), metallic=0.82, roughness=0.42),
        "bone": make_mat("WitchSkullBone", (0.58, 0.54, 0.45), roughness=0.68),
        "rug_cloth": make_mat("WitchRitualCloth", (0.20, 0.04, 0.10), roughness=0.88),
        "brew_glow": make_mat("WitchBrewGlow", (0.12, 0.85, 0.30), roughness=0.22, emission=(0.14, 0.96, 0.36), emission_strength=3.0),
        "lantern_glow": make_mat("WitchLanternGlow", (0.98, 0.54, 0.14), roughness=0.18, emission=(1.0, 0.58, 0.16), emission_strength=3.2),
        "violet_glow": make_mat("WitchVioletGlow", (0.54, 0.18, 0.95), roughness=0.20, emission=(0.62, 0.22, 1.0), emission_strength=2.6),
        "crimson_glow": make_mat("WitchCrimsonGlow", (0.85, 0.09, 0.15), roughness=0.20, emission=(0.95, 0.12, 0.18), emission_strength=2.4),
        "wax": make_mat("WitchCandleWax", (0.72, 0.66, 0.54), roughness=0.56),
        "straw": make_mat("WitchBroomStraw", (0.34, 0.26, 0.14), roughness=0.88),
    }


def add_mesh(name, bm, mat, loc=(0, 0, 0), rot=(0, 0, 0), parent=None, bevel=0.0, smooth=False):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    obj.location = loc
    obj.rotation_euler = rot
    bpy.context.scene.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent

    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True

    if bevel > 0.0:
        b = obj.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = 2

    return obj


def bm_box(sx, sy, sz):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts[:])
    return bm


def bm_taper_box(sx_bot, sy_bot, sx_top, sy_top, sz):
    bm = bmesh.new()
    hx_b, hy_b = sx_bot * 0.5, sy_bot * 0.5
    hx_t, hy_t = sx_top * 0.5, sy_top * 0.5
    hz = sz * 0.5
    v = [
        bm.verts.new((-hx_b, -hy_b, -hz)),
        bm.verts.new((hx_b, -hy_b, -hz)),
        bm.verts.new((hx_b, hy_b, -hz)),
        bm.verts.new((-hx_b, hy_b, -hz)),
        bm.verts.new((-hx_t, -hy_t, hz)),
        bm.verts.new((hx_t, -hy_t, hz)),
        bm.verts.new((hx_t, hy_t, hz)),
        bm.verts.new((-hx_t, hy_t, hz)),
    ]
    bm.faces.new((v[0], v[3], v[2], v[1]))
    bm.faces.new((v[4], v[5], v[6], v[7]))
    bm.faces.new((v[0], v[1], v[5], v[4]))
    bm.faces.new((v[1], v[2], v[6], v[5]))
    bm.faces.new((v[2], v[3], v[7], v[6]))
    bm.faces.new((v[3], v[0], v[4], v[7]))
    return bm


def bm_cyl(r1, r2, h, segs=12):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=h)
    return bm


def bm_sphere(r, segs=12, rings=10, scale=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    if scale != (1, 1, 1):
        bmesh.ops.scale(bm, vec=scale, verts=bm.verts[:])
    return bm


def bm_rock(rx, ry, rz, seed=1):
    rng = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    for v in bm.verts:
        n = 0.80 + 0.34 * rng.random()
        v.co.x *= rx * n
        v.co.y *= ry * n
        v.co.z *= rz * (0.85 + 0.25 * rng.random())
        if v.co.z < -rz * 0.4:
            v.co.z = -rz * 0.4
    return bm


def build_witch_skull(name_prefix, parent, mats, loc=(0, 0, 0), rot=(0, 0, 0), scale=1.0):
    skull = bpy.data.objects.new(name_prefix, None)
    skull.location = loc
    skull.rotation_euler = rot
    skull.scale = (scale, scale, scale)
    bpy.context.scene.collection.objects.link(skull)
    skull.parent = parent

    add_mesh(f"{name_prefix}_Cranium", bm_sphere(0.16, 12, 8, (0.92, 1.08, 0.96)), mats["bone"], loc=(0, 0.02, 0.04), parent=skull, smooth=True)
    add_mesh(f"{name_prefix}_Jaw", bm_taper_box(0.13, 0.14, 0.17, 0.18, 0.12), mats["bone"], loc=(0, -0.05, -0.07), parent=skull, bevel=0.015)
    # Dark hollowed eye sockets + glowing tiny ember dots inside
    for sx in (-1, 1):
        add_mesh(f"{name_prefix}_Socket_{sx}", bm_sphere(0.042, 8, 6, (1.0, 0.55, 0.95)), mats["charred_wood"], loc=(sx * 0.058, -0.14, 0.03), parent=skull)
        add_mesh(f"{name_prefix}_Eye_{sx}", bm_sphere(0.018, 6, 5), mats["violet_glow"], loc=(sx * 0.058, -0.155, 0.03), parent=skull)
    return skull


def build_candle_cluster(name_prefix, parent, mats, loc=(0, 0, 0), flame_mat_key="lantern_glow"):
    grp = bpy.data.objects.new(name_prefix, None)
    grp.location = loc
    bpy.context.scene.collection.objects.link(grp)
    grp.parent = parent

    specs = [
        ((0.0, 0.0, 0.11), 0.042, 0.22, (0.03, -0.02, 0.0)),
        ((-0.07, 0.04, 0.075), 0.034, 0.15, (-0.04, 0.03, 0.0)),
        ((0.06, 0.05, 0.055), 0.030, 0.11, (0.02, 0.04, 0.0)),
    ]
    for idx, (cloc, rad, h, crot) in enumerate(specs):
        add_mesh(f"{name_prefix}_Wax_{idx}", bm_cyl(rad * 1.08, rad * 0.92, h, 8), mats["wax"], loc=cloc, rot=crot, parent=grp)
        top_z = cloc[2] + h * 0.5 + 0.025
        add_mesh(f"{name_prefix}_Flame_{idx}", bm_sphere(rad * 0.65, 8, 6, (0.7, 0.7, 1.55)), mats[flame_mat_key], loc=(cloc[0], cloc[1], top_z), parent=grp, smooth=True)
    return grp


def build_gnarled_tree(name_prefix, parent, mats, loc=(0, 0, 0), yaw=0.0, seed=7):
    rng = random.Random(seed)
    tree = bpy.data.objects.new(name_prefix, None)
    tree.location = loc
    tree.rotation_euler = (0, 0, yaw)
    bpy.context.scene.collection.objects.link(tree)
    tree.parent = parent

    # Crooked twisting trunk
    add_mesh(f"{name_prefix}_TrunkBase", bm_cyl(0.46, 0.30, 2.3, 9), mats["charred_wood"], loc=(0, 0, 1.10), rot=(0.08, -0.10, 0.0), parent=tree)
    add_mesh(f"{name_prefix}_TrunkMid", bm_cyl(0.30, 0.18, 2.0, 8), mats["charred_wood"], loc=(-0.18, 0.14, 2.85), rot=(-0.18, 0.22, 0.15), parent=tree)
    add_mesh(f"{name_prefix}_TrunkTop", bm_cyl(0.18, 0.05, 1.6, 7), mats["charred_wood"], loc=(0.12, -0.06, 4.25), rot=(0.24, -0.30, -0.2), parent=tree)

    # Claw-like limbs + hanging skull/lantern charm on one limb
    limb_specs = [
        ((-0.08, 0.06, 2.85), (0.95, 0.2, -0.5), 1.75, 0.11),
        ((0.08, -0.04, 3.20), (-0.85, 0.45, 0.8), 1.65, 0.10),
        ((0.04, 0.12, 3.65), (0.55, -0.95, 1.9), 1.45, 0.085),
        ((-0.12, -0.10, 3.45), (-0.45, -1.05, -2.2), 1.35, 0.085),
    ]
    for i, (bloc, brot, blen, brad) in enumerate(limb_specs):
        add_mesh(f"{name_prefix}_Branch_{i}", bm_cyl(brad, brad * 0.28, blen, 7), mats["charred_wood"], loc=bloc, rot=brot, parent=tree)

    # Dangling glowing cage lantern on front limb
    add_mesh(f"{name_prefix}_HangChain", bm_cyl(0.015, 0.015, 0.65, 6), mats["iron"], loc=(-0.78, -0.55, 2.80), parent=tree)
    add_mesh(f"{name_prefix}_HangOrb", bm_sphere(0.14, 8, 6, (0.9, 0.9, 1.25)), mats["brew_glow"], loc=(-0.78, -0.55, 2.40), parent=tree, smooth=True)

    # Exposed roots gripping earth
    for r in range(4):
        ang = r * math.tau / 4.0 + rng.uniform(-0.25, 0.25)
        add_mesh(f"{name_prefix}_Root_{r}", bm_cyl(0.16, 0.05, 1.15, 7), mats["charred_wood"],
                 loc=(math.cos(ang) * 0.45, math.sin(ang) * 0.45, 0.15),
                 rot=(math.sin(ang) * 1.18, -math.cos(ang) * 1.18, 0), parent=tree)
    return tree


def build_witch_hut(mats):
    root = bpy.data.objects.new("Witch_Hut", None)
    bpy.context.scene.collection.objects.link(root)

    # 1. Foundation Cobble Base + Chunky Stone Steps (-Y is Front!)
    add_mesh("FoundationSkirt", bm_taper_box(6.3, 6.9, 5.7, 6.3, 0.80), mats["moss_stone"], loc=(0, 0, -0.10), parent=root, bevel=0.035)
    add_mesh("FloorPlanks", bm_box(5.4, 5.9, 0.09), mats["plank_wood"], loc=(0, 0, 0.26), parent=root)
    add_mesh("Step1", bm_box(2.75, 0.72, 0.16), mats["moss_stone"], loc=(0, -3.62, 0.06), parent=root, bevel=0.025)
    add_mesh("Step2", bm_box(2.45, 0.62, 0.18), mats["moss_stone"], loc=(0, -3.20, 0.16), parent=root, bevel=0.025)

    # Irregular corner boulders around stone foundation for organic dark-fantasy look
    for bi, (bx, by, br) in enumerate([(-2.85, -3.15, 0.48), (2.85, -3.15, 0.46), (-2.95, 3.10, 0.54), (2.95, 3.05, 0.52)]):
        add_mesh(f"FoundationBoulder_{bi}", bm_rock(br * 1.25, br * 1.1, br * 0.85, seed=30 + bi), mats["moss_stone"], loc=(bx, by, 0.18), parent=root, smooth=True)

    # 2. Crooked Splayed Timber & Stone Walls (Single Walk-In Room, wide open doorway on -Y)
    # Back Wall (+Y) slightly flaring outward as it rises (classic witch-cabin sway!)
    add_mesh("WallBackStone", bm_taper_box(5.7, 0.34, 5.5, 0.28, 0.95), mats["moss_stone"], loc=(0, 2.95, 0.72), parent=root, bevel=0.02)
    add_mesh("WallBackWood", bm_taper_box(5.45, 0.24, 5.95, 0.24, 2.05), mats["plank_wood"], loc=(0, 2.98, 2.18), rot=(math.radians(3.5), 0, 0), parent=root)

    # Side Walls (slightly tilted outward at eaves for menacing witch house silhouette)
    for sx, sname in ((-1, "L"), (1, "R")):
        add_mesh(f"WallSideStone_{sname}", bm_taper_box(0.34, 6.2, 0.28, 6.0, 0.95), mats["moss_stone"], loc=(sx * 2.75, 0, 0.72), parent=root, bevel=0.02)
        add_mesh(f"WallSideWood_{sname}", bm_taper_box(0.24, 5.95, 0.24, 6.35, 2.05), mats["plank_wood"],
                 loc=(sx * 2.82, 0, 2.18), rot=(0, math.radians(sx * -4.2), 0), parent=root)

        # Crooked timber external ribs
        for ry in (-1.5, 0.0, 1.5):
            add_mesh(f"WallRib_{sname}_{ry}", bm_box(0.14, 0.18, 2.95), mats["charred_wood"],
                     loc=(sx * 2.93, ry, 1.68), rot=(0, math.radians(sx * -4.2), 0), parent=root, bevel=0.012)

        # Glowing Gothic Arched Side Window (Emerald Left, Hex-Violet Right)
        add_mesh(f"WindowFrame_{sname}", bm_box(0.32, 0.92, 1.10), mats["charred_wood"],
                 loc=(sx * 2.84, 0.25, 1.92), rot=(0, math.radians(sx * -4.2), 0), parent=root, bevel=0.015)
        pane_mat = mats["brew_glow"] if sx < 0 else mats["violet_glow"]
        add_mesh(f"WindowPane_{sname}", bm_box(0.27, 0.68, 0.86), pane_mat,
                 loc=(sx * 2.84, 0.25, 1.92), rot=(0, math.radians(sx * -4.2), 0), parent=root)
        add_mesh(f"WindowBarV_{sname}", bm_box(0.34, 0.07, 0.90), mats["iron"], loc=(sx * 2.84, 0.25, 1.92), parent=root)
        add_mesh(f"{ 'WindowBarH_' + sname}", bm_box(0.34, 0.72, 0.07), mats["iron"], loc=(sx * 2.84, 0.25, 1.92), parent=root)

    # Front Wall (-Y) with WIDE Walkable Doorway (clear x in [-1.05, +1.05])
    for sx, sname in ((-1, "L"), (1, "R")):
        add_mesh(f"WallFrontStone_{sname}", bm_box(1.90, 0.30, 0.95), mats["moss_stone"], loc=(sx * 1.96, -2.95, 0.72), parent=root, bevel=0.02)
        add_mesh(f"WallFrontWood_{sname}", bm_taper_box(1.85, 0.24, 2.05, 0.24, 2.05), mats["plank_wood"],
                 loc=(sx * 1.98, -2.98, 2.18), rot=(math.radians(-3.5), 0, 0), parent=root)

    # Massive Crooked Timber Doorway Arch, Gable Canopy Porch & Swung-Open Spiked Door
    add_mesh("WallFrontHeader", bm_box(2.50, 0.26, 0.62), mats["plank_wood"], loc=(0, -2.98, 3.05), parent=root)
    add_mesh("DoorPostL", bm_cyl(0.15, 0.12, 2.78, 8), mats["charred_wood"], loc=(-1.12, -2.98, 1.62), rot=(0, math.radians(-3.0), 0), parent=root)
    add_mesh("DoorPostR", bm_cyl(0.15, 0.12, 2.78, 8), mats["charred_wood"], loc=(1.12, -2.98, 1.62), rot=(0, math.radians(2.8), 0), parent=root)
    add_mesh("DoorLintel", bm_box(2.85, 0.34, 0.24), mats["charred_wood"], loc=(0, -3.02, 2.86), rot=(0, math.radians(-2.0), 0), parent=root, bevel=0.015)

    # Pointed Front Entry Porch Canopy (gives instant cottage silhouette!)
    for sx, pname in ((-1, "L"), (1, "R")):
        add_mesh(f"PorchRoof_{pname}", bm_box(1.75, 1.35, 0.12), mats["roof_slate"],
                 loc=(sx * 0.72, -3.55, 3.28), rot=(0, math.radians(sx * 36.0), 0), parent=root, bevel=0.012)
    add_mesh("PorchRidge", bm_box(0.18, 1.50, 0.20), mats["charred_wood"], loc=(0, -3.58, 3.82), parent=root)
    build_witch_skull("PorchSkullCrest", root, mats, loc=(0, -4.18, 3.66), rot=(0, 0, 0), scale=1.25)

    # Note: The cabin door is now exported separately as a rigged & animated FBX (Witch_Hut_Door.fbx)
    # so it can rest wide open, slam shut with the cursed wind blast, and swing open when the Witch dies!

    # Massive Gnarled Corner Posts
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_mesh(f"CornerPost_{sx}_{sy}", bm_cyl(0.20, 0.15, 3.25, 8), mats["charred_wood"],
                     loc=(sx * 2.86, sy * 2.98, 1.75), rot=(math.radians(sy * 3.5), math.radians(-sx * 4.0), 0), parent=root)

    # 3. Tall Steep Crooked Gothic Witch-Hat Roof (54 deg steep slope + flared eaves + spire!)
    for sy, gname in ((-1, "Front"), (1, "Back")):
        bm_g = bmesh.new()
        v1 = bm_g.verts.new((-3.15, sy * 3.05, 3.05))
        v2 = bm_g.verts.new((3.15, sy * 3.05, 3.05))
        v3 = bm_g.verts.new((0.0, sy * 3.05, 6.45))
        bm_g.faces.new((v1, v2, v3) if sy < 0 else (v2, v1, v3))
        bmesh.ops.solidify(bm_g, geom=bm_g.faces[:], thickness=0.22)
        add_mesh(f"Gable_{gname}", bm_g, mats["plank_wood"], parent=root)

    # Steep main roof slopes + curved flared lower eaves + staggered slate shingle tiers
    for sx, rname in ((-1, "L"), (1, "R")):
        # Upper steep slope
        add_mesh(f"RoofBase_{rname}", bm_box(4.65, 7.65, 0.18), mats["roof_slate"],
                 loc=(sx * 1.56, 0.0, 4.72), rot=(0, math.radians(sx * 48.0), 0), parent=root, bevel=0.015)
        # Flared witch-hat lower eave flare
        add_mesh(f"RoofEaveFlare_{rname}", bm_box(1.55, 7.85, 0.14), mats["roof_slate"],
                 loc=(sx * 3.35, 0.0, 3.02), rot=(0, math.radians(sx * 24.0), 0), parent=root, bevel=0.012)
        # Jagged shingle rows for rich silhouette
        for tier in range(5):
            tz = 3.25 + tier * 0.68
            tx = sx * (3.00 - tier * 0.62)
            add_mesh(f"ShingleTier_{rname}_{tier}", bm_box(0.86, 7.75 - tier * 0.08, 0.10),
                     mats["charred_wood"] if tier % 2 == 1 else mats["roof_slate"],
                     loc=(tx, 0.0, tz), rot=(0, math.radians(sx * (46.0 - tier * 1.2)), math.radians(sx * (0.9 if tier % 2 == 0 else -1.1))),
                     parent=root, bevel=0.008)

    # Curved Dragon-Spine Ridge Beam + Tall Crooked Iron Spire + Glowing Violet Witch Crystal!
    add_mesh("RidgeBeam", bm_box(0.28, 8.15, 0.34), mats["charred_wood"], loc=(0, 0, 6.46), rot=(math.radians(1.8), 0, 0), parent=root, bevel=0.018)
    add_mesh("GableSpireBase", bm_cyl(0.26, 0.02, 1.85, 8), mats["charred_wood"], loc=(0, -0.35, 7.15), rot=(math.radians(-6.0), math.radians(4.5), 0), parent=root)
    add_mesh("GableIronFinial", bm_cyl(0.06, 0.01, 1.15, 6), mats["iron"], loc=(0.06, -3.95, 6.72), rot=(math.radians(-18.0), 0, 0), parent=root)
    add_mesh("GableCharm", bm_sphere(0.22, 10, 8, (1.0, 0.55, 1.35)), mats["violet_glow"], loc=(0, -4.15, 5.75), parent=root, smooth=True)

    # Tall Crooked Cobblestone Chimney belching iron crown
    add_mesh("ChimneyBase", bm_taper_box(1.05, 1.10, 0.72, 0.76, 4.45), mats["moss_stone"],
             loc=(-2.38, 1.60, 4.35), rot=(0, math.radians(-5.5), 0), parent=root, bevel=0.03)
    add_mesh("ChimneyCap", bm_box(0.95, 0.98, 0.22), mats["iron"],
             loc=(-2.58, 1.60, 6.62), rot=(0, math.radians(-5.5), 0), parent=root, bevel=0.02)

    # Hanging Swinging Lantern by Doorway + Porch Skull Candle Posts
    add_mesh("LanternBracket", bm_box(0.07, 0.55, 0.07), mats["iron"], loc=(1.42, -3.28, 2.55), parent=root)
    add_mesh("LanternChain", bm_cyl(0.020, 0.020, 0.34, 6), mats["iron"], loc=(1.42, -3.52, 2.38), parent=root)
    add_mesh("LanternCap", bm_cyl(0.22, 0.04, 0.16, 6), mats["iron"], loc=(1.42, -3.52, 2.18), parent=root)
    add_mesh("LanternCore", bm_cyl(0.13, 0.11, 0.28, 6), mats["lantern_glow"], loc=(1.42, -3.52, 1.98), parent=root)

    # 4. Walkable Witch Interior (Corners & Walls; Center & Back-Right stay clear for Gold Chest!)
    add_mesh("WitchRug", bm_cyl(1.50, 1.50, 0.025, 24), mats["rug_cloth"], loc=(0.0, 0.15, 0.31), parent=root)
    add_mesh("WitchRugTrim", bm_cyl(1.56, 1.56, 0.015, 24), mats["violet_glow"], loc=(0.0, 0.15, 0.305), parent=root)

    # Interior Giant Bubbling Cauldron (Back-Left)
    add_mesh("CauldronPot", bm_sphere(0.62, 14, 10, (1.0, 1.0, 0.85)), mats["iron"], loc=(-1.72, 1.85, 0.78), parent=root, smooth=True)
    add_mesh("CauldronRim", bm_cyl(0.50, 0.55, 0.11, 14), mats["iron"], loc=(-1.72, 1.85, 1.15), parent=root)
    add_mesh("CauldronBrew", bm_cyl(0.46, 0.46, 0.06, 14), mats["brew_glow"], loc=(-1.72, 1.85, 1.16), parent=root)
    for leg_i in range(3):
        ang = leg_i * math.tau / 3.0
        add_mesh(f"CauldronLeg_{leg_i}", bm_cyl(0.055, 0.075, 0.46, 8), mats["iron"],
                 loc=(-1.72 + math.cos(ang) * 0.38, 1.85 + math.sin(ang) * 0.38, 0.48), parent=root)

    # Interior Alchemy Table (Right Wall) with Candles, Skulls & Glowing Elixirs
    add_mesh("AlchemyTableTop", bm_box(0.84, 1.75, 0.09), mats["charred_wood"], loc=(2.18, 0.15, 1.04), parent=root, bevel=0.012)
    for lx in (-0.34, 0.34):
        for ly in (-0.72, 0.72):
            add_mesh(f"TableLeg_{lx}_{ly}", bm_box(0.10, 0.10, 0.78), mats["charred_wood"], loc=(2.18 + lx, 0.15 + ly, 0.65), parent=root)
    add_mesh("TableFlaskRed", bm_sphere(0.12, 10, 8, (1, 1, 1.25)), mats["crimson_glow"], loc=(2.08, -0.25, 1.21), parent=root, smooth=True)
    add_mesh("TableFlaskViolet", bm_cyl(0.09, 0.04, 0.26, 8), mats["violet_glow"], loc=(2.22, 0.32, 1.21), parent=root)
    build_candle_cluster("TableCandles", root, mats, loc=(2.12, 0.68, 1.09), flame_mat_key="lantern_glow")
    build_witch_skull("TableSkull", root, mats, loc=(2.16, -0.56, 1.21), rot=(0, 0, math.radians(120)), scale=0.85)

    # 5. CREEPY EXTERIOR WITCH COVEN DECOR AROUND THE CABIN (each YardProp_* grounded dynamically!)
    # (a) 6 Crooked Skull & Candle Totem Stakes framing the yard & approach path
    stake_coords = [
        ("YardProp_SkullTotem_FrontL", (-2.65, -4.65, 0.0), math.radians(-18), True),
        ("YardProp_SkullTotem_FrontR", (2.75, -4.45, 0.0), math.radians(22), False),
        ("YardProp_SkullTotem_SideL", (-4.35, -1.35, 0.0), math.radians(-55), True),
        ("YardProp_SkullTotem_SideR", (4.45, -1.10, 0.0), math.radians(50), False),
        ("YardProp_SkullTotem_BackL", (-3.85, 3.85, 0.0), math.radians(-135), False),
        ("YardProp_SkullTotem_BackR", (3.85, 3.75, 0.0), math.radians(135), True),
    ]
    for sname, sloc, syaw, glow_green in stake_coords:
        totem = bpy.data.objects.new(sname, None)
        totem.location = sloc
        totem.rotation_euler = (0, 0, syaw)
        bpy.context.scene.collection.objects.link(totem)
        totem.parent = root

        add_mesh(f"{sname}_Post", bm_cyl(0.085, 0.055, 2.05, 7), mats["charred_wood"], loc=(0, 0, 0.98), rot=(0.06, -0.05, 0), parent=totem)
        add_mesh(f"{sname}_CrossBar", bm_box(0.76, 0.07, 0.08), mats["charred_wood"], loc=(0, 0, 1.56), rot=(0, 0.10, 0), parent=totem)
        build_witch_skull(f"{sname}_Skull", totem, mats, loc=(0, -0.06, 1.98), rot=(0.12, 0, 0), scale=1.05)
        add_mesh(f"{sname}_HexOrb", bm_sphere(0.11, 8, 6), mats["brew_glow"] if glow_green else mats["violet_glow"], loc=(0.30, -0.05, 1.44), parent=totem, smooth=True)
        add_mesh(f"{sname}_RockBase", bm_rock(0.28, 0.25, 0.18, seed=hash(sname) & 0xFF), mats["moss_stone"], loc=(0, 0, 0.06), parent=totem, smooth=True)

    # (b) Outdoor Bubbling Witch Cauldron + glowing fire pit right outside the porch
    out_cauldron = bpy.data.objects.new("YardProp_OutdoorCauldron", None)
    out_cauldron.location = (-2.65, -3.55, 0.0)
    bpy.context.scene.collection.objects.link(out_cauldron)
    out_cauldron.parent = root

    for ri in range(7):
        rang = ri * math.tau / 7.0
        add_mesh(f"OutCauld_Stone_{ri}", bm_rock(0.24, 0.20, 0.16, seed=70 + ri), mats["moss_stone"],
                 loc=(math.cos(rang) * 0.68, math.sin(rang) * 0.68, 0.06), parent=out_cauldron, smooth=True)
    add_mesh("OutCauld_Embers", bm_cyl(0.46, 0.34, 0.08, 10), mats["lantern_glow"], loc=(0, 0, 0.05), parent=out_cauldron)
    add_mesh("OutCauld_Pot", bm_sphere(0.58, 14, 10, (1.0, 1.0, 0.84)), mats["iron"], loc=(0, 0, 0.56), parent=out_cauldron, smooth=True)
    add_mesh("OutCauld_Rim", bm_cyl(0.48, 0.53, 0.10, 14), mats["iron"], loc=(0, 0, 0.90), parent=out_cauldron)
    add_mesh("OutCauld_Brew", bm_cyl(0.44, 0.44, 0.06, 14), mats["brew_glow"], loc=(0, 0, 0.91), parent=out_cauldron)
    for leg_i in range(3):
        ang = leg_i * math.tau / 3.0
        add_mesh(f"OutCauld_Leg_{leg_i}", bm_cyl(0.05, 0.07, 0.44, 7), mats["iron"],
                 loc=(math.cos(ang) * 0.36, math.sin(ang) * 0.36, 0.24), parent=out_cauldron)

    # (c) Glowing Cursed Ritual Stone Circle in front of the entry steps
    ritual = bpy.data.objects.new("YardProp_RitualCircle", None)
    ritual.location = (0.25, -5.85, 0.0)
    bpy.context.scene.collection.objects.link(ritual)
    ritual.parent = root

    add_mesh("Ritual_RingGlow", bm_cyl(1.68, 1.72, 0.025, 24), mats["violet_glow"], loc=(0, 0, 0.02), parent=ritual)
    add_mesh("Ritual_InnerDark", bm_cyl(1.48, 1.48, 0.030, 24), mats["moss_stone"], loc=(0, 0, 0.022), parent=ritual)
    add_mesh("Ritual_CenterSigil", bm_cyl(0.55, 0.55, 0.035, 6), mats["violet_glow"], loc=(0, 0, 0.025), parent=ritual)
    for si in range(5):
        sang = si * math.tau / 5.0
        sx_p, sy_p = math.cos(sang) * 1.65, math.sin(sang) * 1.65
        add_mesh(f"Ritual_RuneStone_{si}", bm_taper_box(0.32, 0.26, 0.20, 0.16, 0.62), mats["moss_stone"],
                 loc=(sx_p, sy_p, 0.26), rot=(0, 0, sang), parent=ritual, bevel=0.02)
        build_candle_cluster(f"Ritual_Candles_{si}", ritual, mats, loc=(sx_p * 0.85, sy_p * 0.85, 0.04), flame_mat_key="violet_glow")

    # (d) Witch Broomstick + Skull Candle Pile & Potion Crate on the Right of the Porch
    porch_decor = bpy.data.objects.new("YardProp_PorchPotions", None)
    porch_decor.location = (2.15, -3.55, 0.0)
    bpy.context.scene.collection.objects.link(porch_decor)
    porch_decor.parent = root

    # Leaning Witch Broom
    add_mesh("WitchBroom_Handle", bm_cyl(0.035, 0.028, 1.75, 8), mats["plank_wood"], loc=(-0.38, 0.12, 0.85), rot=(math.radians(-16), math.radians(-10), 0), parent=porch_decor)
    add_mesh("WitchBroom_Brush", bm_cyl(0.18, 0.05, 0.45, 10), mats["straw"], loc=(-0.48, 0.22, 0.22), rot=(math.radians(-16), math.radians(-10), 0), parent=porch_decor)
    # Potion Crate + Skulls + Crimson Bottles
    add_mesh("PotionCrate", bm_box(0.75, 0.65, 0.55), mats["charred_wood"], loc=(0.25, -0.05, 0.27), rot=(0, 0, math.radians(-18)), parent=porch_decor, bevel=0.015)
    add_mesh("CrateBottle1", bm_sphere(0.11, 8, 6, (1, 1, 1.25)), mats["crimson_glow"], loc=(0.15, -0.08, 0.65), parent=porch_decor, smooth=True)
    add_mesh("CrateBottle2", bm_cyl(0.08, 0.04, 0.24, 8), mats["brew_glow"], loc=(0.38, 0.02, 0.65), parent=porch_decor)
    build_witch_skull("PorchSkull1", porch_decor, mats, loc=(-0.15, -0.35, 0.13), rot=(0, 0, math.radians(28)), scale=0.95)
    build_candle_cluster("PorchCandles", porch_decor, mats, loc=(0.28, -0.45, 0.0), flame_mat_key="lantern_glow")

    # (e) Two Gnarled Witch Trees with Hanging Glowing Orbs flanking the Cabin
    build_gnarled_tree("YardProp_GnarledTree_L", root, mats, loc=(-4.65, 1.25, 0.0), yaw=math.radians(32), seed=11)
    build_gnarled_tree("YardProp_GnarledTree_R", root, mats, loc=(4.75, 1.45, 0.0), yaw=math.radians(-115), seed=23)

    return root


def export_fbx(root_obj):
    os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in [root_obj] + list(root_obj.children_recursive):
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root_obj
    bpy.ops.export_scene.fbx(
        filepath=OUT_PATH,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
        object_types={"EMPTY", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        axis_forward="-Z",
        axis_up="Y",
    )
    print(f"SUCCESS: Exported Witch_Hut.fbx to {OUT_PATH}")


def main():
    clear_scene()
    mats = init_mats()
    hut = build_witch_hut(mats)
    export_fbx(hut)


if __name__ == "__main__":
    main()
