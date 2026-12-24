#!/usr/bin/env python3
"""
generate_wild_rabbit.py
=======================
Generates a stylized, rigged, and animated Wild Rabbit ("Iepure Salbatic") in Blender:
  - Saves Blender/Wild_Rabbit.blend
  - Exports Wild_Rabbit.fbx to Blender/Exports/ and Assets/SoloLeveling/Models/Exports/
  - 6 NLA animation clips:
      1. Rabbit_Hide          (looping crouched stealth pose)
      2. Rabbit_Hop           (looping fast bounding hop)
      3. Rabbit_Ambush_Jump   (explosive surprise pounce)
      4. Rabbit_Quick_Attack  (fast bite & claw swipe)
      5. Rabbit_TakeHit       (hit recoil)
      6. Rabbit_Death         (collapse)
"""

import math
import os
import shutil
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
BLEND_OUT = os.path.join(SCRIPT_DIR, "Wild_Rabbit.blend")
BLEND_EXPORT_DIR = os.path.join(SCRIPT_DIR, "Exports")
UNITY_EXPORT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Models", "Exports")

os.makedirs(BLEND_EXPORT_DIR, exist_ok=True)
os.makedirs(UNITY_EXPORT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.render.fps = 24


def create_material(name, base_color, metallic=0.0, roughness=0.85, emission_color=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission_color is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission_color, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def add_ellipsoid(bm, center, radii, segments=14, rings=10, mat_index=0, rot_euler=(0.0, 0.0, 0.0), vg_name=None, vg_map=None):
    """Creates a smooth ellipsoid in bmesh and records its vertex indices for a vertex group."""
    ret = bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0)
    verts = ret["verts"]
    rot_mat = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    scale_mat = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    trans_mat = Matrix.Translation(Vector(center))
    xf = trans_mat @ rot_mat @ scale_mat

    for v in verts:
        v.co = xf @ v.co

    for f in bm.faces:
        if all(v in verts for v in f.verts):
            f.material_index = mat_index
            f.smooth = True

    if vg_name and vg_map is not None:
        vg_map.setdefault(vg_name, []).extend(verts)
    return verts


def add_tapered_limb(bm, p0, p1, r0, r1, segments=10, mat_index=0, vg_name=None, vg_map=None):
    """Creates a smooth tapered capsule-like limb segment between p0 and p1."""
    v0 = Vector(p0)
    v1 = Vector(p1)
    direction = v1 - v0
    length = direction.length
    if length < 1e-4:
        return []

    ret = bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=r0,
        radius2=r1,
        depth=length,
    )
    verts = ret["verts"]
    mid = (v0 + v1) * 0.5
    quat = Vector((0.0, 0.0, 1.0)).rotation_difference(direction.normalized())
    xf = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()

    for v in verts:
        v.co = xf @ v.co

    for f in bm.faces:
        if all(v in verts for v in f.verts):
            f.material_index = mat_index
            f.smooth = True

    if vg_name and vg_map is not None:
        vg_map.setdefault(vg_name, []).extend(verts)
    return verts


def build_rabbit_mesh_and_weights():
    # Materials (indices 0..5)
    mat_fur_main = create_material("Rabbit_Fur_Main_Mat", (0.24, 0.21, 0.15), roughness=0.86)
    mat_fur_belly = create_material("Rabbit_Fur_Belly_Mat", (0.50, 0.44, 0.35), roughness=0.88)
    mat_ear_tip = create_material("Rabbit_EarTip_Mat", (0.10, 0.09, 0.07), roughness=0.82)
    mat_nose = create_material("Rabbit_Nose_Mat", (0.42, 0.24, 0.22), roughness=0.55)
    mat_eye = create_material("Rabbit_Eye_Mat", (0.95, 0.32, 0.08), roughness=0.20, emission_color=(1.0, 0.30, 0.06), emission_strength=2.4)
    mat_claw = create_material("Rabbit_Claw_Mat", (0.68, 0.63, 0.53), roughness=0.38)

    bm = bmesh.new()
    vg_verts = {}

    # 1. Pelvis / Hindquarters (muscular haunches)
    add_ellipsoid(bm, (0.0, -0.14, 0.19), (0.145, 0.175, 0.145), segments=16, rings=12, mat_index=0, rot_euler=(-0.15, 0, 0), vg_name="Pelvis", vg_map=vg_verts)
    # Fluffy tail
    add_ellipsoid(bm, (0.0, -0.32, 0.22), (0.055, 0.065, 0.060), segments=10, rings=8, mat_index=1, rot_euler=(0.35, 0, 0), vg_name="Tail", vg_map=vg_verts)

    # 2. Spine & Chest (lean, athletic)
    add_ellipsoid(bm, (0.0, 0.01, 0.20), (0.125, 0.145, 0.130), segments=14, rings=10, mat_index=0, rot_euler=(0.08, 0, 0), vg_name="Spine", vg_map=vg_verts)
    add_ellipsoid(bm, (0.0, 0.01, 0.13), (0.095, 0.125, 0.065), segments=12, rings=8, mat_index=1, rot_euler=(0.08, 0, 0), vg_name="Spine", vg_map=vg_verts)
    add_ellipsoid(bm, (0.0, 0.14, 0.23), (0.115, 0.130, 0.125), segments=14, rings=10, mat_index=0, rot_euler=(0.22, 0, 0), vg_name="Chest", vg_map=vg_verts)
    add_ellipsoid(bm, (0.0, 0.16, 0.18), (0.085, 0.095, 0.080), segments=12, rings=8, mat_index=1, rot_euler=(0.25, 0, 0), vg_name="Chest", vg_map=vg_verts)

    # 3. Neck & Head
    add_ellipsoid(bm, (0.0, 0.22, 0.30), (0.075, 0.080, 0.080), segments=12, rings=8, mat_index=0, rot_euler=(0.45, 0, 0), vg_name="Neck", vg_map=vg_verts)
    # Cranium
    add_ellipsoid(bm, (0.0, 0.27, 0.36), (0.092, 0.115, 0.088), segments=16, rings=12, mat_index=0, rot_euler=(-0.10, 0, 0), vg_name="Head", vg_map=vg_verts)
    # Snout / muzzle
    add_ellipsoid(bm, (0.0, 0.37, 0.335), (0.056, 0.068, 0.052), segments=12, rings=10, mat_index=0, rot_euler=(-0.18, 0, 0), vg_name="Head", vg_map=vg_verts)
    # Nose tip
    add_ellipsoid(bm, (0.0, 0.432, 0.340), (0.022, 0.018, 0.016), segments=10, rings=8, mat_index=3, vg_name="Head", vg_map=vg_verts)

    # Jaw & two sharp wild-rabbit fangs
    add_ellipsoid(bm, (0.0, 0.35, 0.295), (0.044, 0.058, 0.026), segments=10, rings=8, mat_index=1, rot_euler=(0.05, 0, 0), vg_name="Jaw", vg_map=vg_verts)
    for sx in (-1.0, 1.0):
        add_tapered_limb(bm, (sx * 0.014, 0.395, 0.305), (sx * 0.014, 0.398, 0.278), 0.007, 0.002, segments=6, mat_index=5, vg_name="Jaw", vg_map=vg_verts)

    # Fierce Eyes
    for sx in (-1.0, 1.0):
        add_ellipsoid(bm, (sx * 0.068, 0.325, 0.382), (0.018, 0.022, 0.020), segments=10, rings=8, mat_index=4, vg_name="Head", vg_map=vg_verts)

    # Long Wild Hare Ears (base + dark tip)
    for side, sx in (("L", -1.0), ("R", 1.0)):
        vg_ear = f"Ear_{side}"
        add_ellipsoid(
            bm,
            (sx * 0.058, 0.20, 0.51),
            (0.032, 0.048, 0.125),
            segments=12,
            rings=10,
            mat_index=0,
            rot_euler=(-0.38, sx * 0.14, sx * 0.12),
            vg_name=vg_ear,
            vg_map=vg_verts,
        )
        add_ellipsoid(
            bm,
            (sx * 0.072, 0.15, 0.61),
            (0.024, 0.036, 0.065),
            segments=10,
            rings=8,
            mat_index=2,
            rot_euler=(-0.42, sx * 0.14, sx * 0.12),
            vg_name=vg_ear,
            vg_map=vg_verts,
        )

    # 4. Hind Legs (powerful springs: Thigh -> Shin -> long Foot + Claws)
    for side, sx in (("L", -1.0), ("R", 1.0)):
        add_ellipsoid(
            bm,
            (sx * 0.145, -0.14, 0.16),
            (0.058, 0.105, 0.088),
            segments=12,
            rings=10,
            mat_index=0,
            rot_euler=(0.45, 0, sx * 0.08),
            vg_name=f"Thigh_{side}",
            vg_map=vg_verts,
        )
        add_tapered_limb(
            bm,
            (sx * 0.145, -0.22, 0.11),
            (sx * 0.140, -0.15, 0.035),
            0.038,
            0.026,
            segments=10,
            mat_index=0,
            vg_name=f"Shin_{side}",
            vg_map=vg_verts,
        )
        add_ellipsoid(
            bm,
            (sx * 0.140, -0.07, 0.024),
            (0.034, 0.105, 0.024),
            segments=10,
            rings=8,
            mat_index=0,
            vg_name=f"Foot_{side}",
            vg_map=vg_verts,
        )
        # 3 claws on hind foot
        for cx in (-0.014, 0.0, 0.014):
            add_tapered_limb(
                bm,
                (sx * 0.140 + cx, 0.025, 0.020),
                (sx * 0.140 + cx, 0.058, 0.008),
                0.007,
                0.002,
                segments=6,
                mat_index=5,
                vg_name=f"Foot_{side}",
                vg_map=vg_verts,
            )

    # 5. Front Legs & Paws + Claws
    for side, sx in (("L", -1.0), ("R", 1.0)):
        add_tapered_limb(
            bm,
            (sx * 0.095, 0.16, 0.17),
            (sx * 0.095, 0.19, 0.065),
            0.036,
            0.025,
            segments=10,
            mat_index=0,
            vg_name=f"FrontLeg_{side}",
            vg_map=vg_verts,
        )
        add_ellipsoid(
            bm,
            (sx * 0.095, 0.22, 0.026),
            (0.028, 0.048, 0.022),
            segments=10,
            rings=8,
            mat_index=0,
            vg_name=f"FrontPaw_{side}",
            vg_map=vg_verts,
        )
        for cx in (-0.012, 0.0, 0.012):
            add_tapered_limb(
                bm,
                (sx * 0.095 + cx, 0.262, 0.020),
                (sx * 0.095 + cx, 0.295, 0.008),
                0.006,
                0.002,
                segments=6,
                mat_index=5,
                vg_name=f"FrontPaw_{side}",
                vg_map=vg_verts,
            )

    # Rotate 180 deg around Z so the Rabbit faces -Y in Blender (matching Boar.blend -> +Z forward in Unity)
    rot_z_180 = Matrix.Rotation(math.pi, 4, "Z")
    bmesh.ops.transform(bm, matrix=rot_z_180, verts=bm.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new("Wild_Rabbit_Mesh")
    bm.to_mesh(mesh)

    for m in (mat_fur_main, mat_fur_belly, mat_ear_tip, mat_nose, mat_eye, mat_claw):
        mesh.materials.append(m)

    obj = bpy.data.objects.new("Wild_Rabbit", mesh)
    bpy.context.collection.objects.link(obj)

    # Assign vertex groups cleanly using vertex indices
    bm.verts.ensure_lookup_table()
    vert_index_map = {v: i for i, v in enumerate(bm.verts)}
    for vg_name, verts in vg_verts.items():
        vg = obj.vertex_groups.new(name=vg_name)
        indices = [vert_index_map[v] for v in verts]
        vg.add(indices, 1.0, "REPLACE")

    bm.free()
    return obj


def build_armature():
    arm_data = bpy.data.armatures.new("Wild_Rabbit_Armature_Data")
    arm_obj = bpy.data.objects.new("Wild_Rabbit_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones

    def make_bone(name, head, tail, parent=None, connected=False):
        b = eb.new(name)
        # Negate X and Y (= 180 deg Z rotation) so the armature faces -Y matching Boar.blend
        b.head = Vector((-head[0], -head[1], head[2]))
        b.tail = Vector((-tail[0], -tail[1], tail[2]))
        if parent is not None:
            b.parent = parent
            b.use_connect = connected
        return b

    b_root = make_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.10, 0.0))
    b_pelvis = make_bone("Pelvis", (0.0, -0.14, 0.19), (0.0, -0.02, 0.20), b_root)
    make_bone("Tail", (0.0, -0.28, 0.21), (0.0, -0.37, 0.24), b_pelvis)

    b_spine = make_bone("Spine", (0.0, -0.02, 0.20), (0.0, 0.11, 0.22), b_pelvis, connected=True)
    b_chest = make_bone("Chest", (0.0, 0.11, 0.22), (0.0, 0.20, 0.27), b_spine, connected=True)
    b_neck = make_bone("Neck", (0.0, 0.20, 0.27), (0.0, 0.25, 0.34), b_chest, connected=True)
    b_head = make_bone("Head", (0.0, 0.25, 0.34), (0.0, 0.42, 0.34), b_neck, connected=True)
    make_bone("Jaw", (0.0, 0.31, 0.30), (0.0, 0.40, 0.29), b_head)

    for side, sx in (("L", -1.0), ("R", 1.0)):
        make_bone(f"Ear_{side}", (sx * 0.05, 0.24, 0.40), (sx * 0.07, 0.14, 0.64), b_head)

        b_thigh = make_bone(f"Thigh_{side}", (sx * 0.14, -0.14, 0.17), (sx * 0.14, -0.21, 0.11), b_pelvis)
        b_shin = make_bone(f"Shin_{side}", (sx * 0.14, -0.21, 0.11), (sx * 0.14, -0.14, 0.03), b_thigh, connected=True)
        make_bone(f"Foot_{side}", (sx * 0.14, -0.14, 0.03), (sx * 0.14, 0.04, 0.02), b_shin, connected=True)

        b_fleg = make_bone(f"FrontLeg_{side}", (sx * 0.095, 0.16, 0.17), (sx * 0.095, 0.19, 0.05), b_chest)
        make_bone(f"FrontPaw_{side}", (sx * 0.095, 0.19, 0.05), (sx * 0.095, 0.28, 0.02), b_fleg, connected=True)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def parent_mesh_to_armature(mesh_obj, arm_obj):
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def key_all_bones(arm_obj, frame):
    for pb in arm_obj.pose.bones:
        pb.keyframe_insert(data_path="location", frame=frame)
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        pb.keyframe_insert(data_path="scale", frame=frame)


def set_rot(arm_obj, name, deg_xyz):
    pb = arm_obj.pose.bones.get(name)
    if pb:
        pb.rotation_euler = tuple(math.radians(a) for a in deg_xyz)


def set_loc(arm_obj, name, loc_xyz):
    pb = arm_obj.pose.bones.get(name)
    if pb:
        pb.location = loc_xyz


def set_scale(arm_obj, name, scale_xyz):
    pb = arm_obj.pose.bones.get(name)
    if pb:
        pb.scale = scale_xyz


def create_animations(arm_obj):
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    actions = []

    # 1. Rabbit_Hide (0..48 loop): crouched flat into grass, ears swept back
    act_hide = bpy.data.actions.new("Rabbit_Hide")
    arm_obj.animation_data.action = act_hide
    for f, dz, ear_pitch in ((0, -0.10, 58), (24, -0.112, 62), (48, -0.10, 58)):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0.0, 0.0, dz))
        set_rot(arm_obj, "Spine", (8, 0, 0))
        set_rot(arm_obj, "Chest", (10, 0, 0))
        set_rot(arm_obj, "Head", (-18, 0, 0))
        set_rot(arm_obj, "Ear_L", (ear_pitch, 0, -14))
        set_rot(arm_obj, "Ear_R", (ear_pitch, 0, 14))
        set_rot(arm_obj, "Thigh_L", (-24, 0, 0))
        set_rot(arm_obj, "Thigh_R", (-24, 0, 0))
        set_rot(arm_obj, "FrontLeg_L", (32, 0, 0))
        set_rot(arm_obj, "FrontLeg_R", (32, 0, 0))
        key_all_bones(arm_obj, f)
    actions.append(act_hide)

    # 2. Rabbit_Hop (0..16 loop): snappy bounding hop
    act_hop = bpy.data.actions.new("Rabbit_Hop")
    arm_obj.animation_data.action = act_hop
    hop_keys = [
        # f, pelvis_z, pelvis_rx, spine_rx, head_rx, thigh_rx, shin_rx, fleg_rx, ear_rx
        (0,  -0.04,  10,  10, -12, -25,  30,  22, 18),
        (4,   0.14, -22, -16,  14,  48, -42, -48, 36),
        (8,   0.18,  -4,  -6,   4,  34, -25, -55, 28),
        (12,  0.04,  18,  12, -10, -35,  40, -18, 20),
        (16, -0.04,  10,  10, -12, -25,  30,  22, 18),
    ]
    for f, pz, prx, srx, hrx, trx, shrx, flrx, erx in hop_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0.0, 0.0, pz))
        set_rot(arm_obj, "Pelvis", (prx, 0, 0))
        set_rot(arm_obj, "Spine", (srx, 0, 0))
        set_rot(arm_obj, "Head", (hrx, 0, 0))
        set_rot(arm_obj, "Ear_L", (erx, 0, -8))
        set_rot(arm_obj, "Ear_R", (erx, 0, 8))
        set_rot(arm_obj, "Thigh_L", (trx, 0, 0))
        set_rot(arm_obj, "Thigh_R", (trx, 0, 0))
        set_rot(arm_obj, "Shin_L", (shrx, 0, 0))
        set_rot(arm_obj, "Shin_R", (shrx, 0, 0))
        set_rot(arm_obj, "FrontLeg_L", (flrx, 0, 0))
        set_rot(arm_obj, "FrontLeg_R", (flrx, 0, 0))
        key_all_bones(arm_obj, f)
    actions.append(act_hop)

    # 3. Rabbit_Ambush_Jump (0..28): coiled spring -> explosive pounce -> fierce land
    act_ambush = bpy.data.actions.new("Rabbit_Ambush_Jump")
    arm_obj.animation_data.action = act_ambush
    ambush_keys = [
        (0,  -0.11,  15,  14, -15, -35,  45,  38, 60,  0),
        (5,   0.18, -30, -20,  12,  58, -48, -68, 45, 28),
        (14,  0.26, -12, -10,   5,  45, -35, -75, 42, 34),
        (22,  0.02,  20,  15, -12, -25,  28, -20, 22, 12),
        (28,  0.00,   0,   0,   0,   0,   0,   0, 12,  0),
    ]
    for f, pz, prx, srx, hrx, trx, shrx, flrx, erx, jrx in ambush_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0.0, 0.0, pz))
        set_rot(arm_obj, "Pelvis", (prx, 0, 0))
        set_rot(arm_obj, "Spine", (srx, 0, 0))
        set_rot(arm_obj, "Head", (hrx, 0, 0))
        set_rot(arm_obj, "Jaw", (jrx, 0, 0))
        set_rot(arm_obj, "Ear_L", (erx, 0, -10))
        set_rot(arm_obj, "Ear_R", (erx, 0, 10))
        set_rot(arm_obj, "Thigh_L", (trx, 0, 0))
        set_rot(arm_obj, "Thigh_R", (trx, 0, 0))
        set_rot(arm_obj, "Shin_L", (shrx, 0, 0))
        set_rot(arm_obj, "Shin_R", (shrx, 0, 0))
        set_rot(arm_obj, "FrontLeg_L", (flrx, 0, 0))
        set_rot(arm_obj, "FrontLeg_R", (flrx, 0, 0))
        key_all_bones(arm_obj, f)
    actions.append(act_ambush)

    # 4. Rabbit_Quick_Attack (0..14): super fast bite + double paw swipe
    act_atk = bpy.data.actions.new("Rabbit_Quick_Attack")
    arm_obj.animation_data.action = act_atk
    for f, py, pz, crx, fl_rx, fr_rx, jrx in (
        (0,  0.00, 0.00,   0,   0,   0,  0),
        (3, -0.04, 0.04, -18, -55, -25, 25),
        (7,  0.12, 0.06,  22, -75, -75, 36),
        (11, 0.04, 0.01,   8, -15, -30,  8),
        (14, 0.00, 0.00,   0,   0,   0,  0),
    ):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0.0, py, pz))
        set_rot(arm_obj, "Chest", (crx, 0, 0))
        set_rot(arm_obj, "Head", (-crx * 0.5, 0, 0))
        set_rot(arm_obj, "Jaw", (jrx, 0, 0))
        set_rot(arm_obj, "FrontLeg_L", (fl_rx, 0, -10))
        set_rot(arm_obj, "FrontLeg_R", (fr_rx, 0, 10))
        set_rot(arm_obj, "Ear_L", (28, 0, -12))
        set_rot(arm_obj, "Ear_R", (28, 0, 12))
        key_all_bones(arm_obj, f)
    actions.append(act_atk)

    # 5. Rabbit_TakeHit (0..14)
    act_hit = bpy.data.actions.new("Rabbit_TakeHit")
    arm_obj.animation_data.action = act_hit
    for f, py, rx, erx in ((0, 0.0, 0, 10), (4, -0.08, -22, 42), (14, 0.0, 0, 10)):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0.0, py, 0.0))
        set_rot(arm_obj, "Pelvis", (rx, 0, 0))
        set_rot(arm_obj, "Head", (-rx * 0.7, 0, 12))
        set_rot(arm_obj, "Ear_L", (erx, 0, -18))
        set_rot(arm_obj, "Ear_R", (erx, 0, 18))
        key_all_bones(arm_obj, f)
    actions.append(act_hit)

    # 6. Rabbit_Death (0..28): tumble onto side
    act_death = bpy.data.actions.new("Rabbit_Death")
    arm_obj.animation_data.action = act_death
    for f, pz, ry, rx, erx in (
        (0,  0.00,  0,  0, 10),
        (10, 0.06, 48, 12, 35),
        (20, -0.06, 86, 8, 58),
        (28, -0.07, 90, 5, 65),
    ):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0.0, 0.0, pz))
        set_rot(arm_obj, "Pelvis", (rx, ry, 0))
        set_rot(arm_obj, "Head", (12, 0, 15))
        set_rot(arm_obj, "Ear_L", (erx, 0, -25))
        set_rot(arm_obj, "Ear_R", (erx, 0, 25))
        set_rot(arm_obj, "Thigh_L", (25, 0, 0))
        set_rot(arm_obj, "Thigh_R", (-15, 0, 0))
        key_all_bones(arm_obj, f)
    actions.append(act_death)

    # Push all actions onto clean NLA tracks
    while len(arm_obj.animation_data.nla_tracks) > 0:
        arm_obj.animation_data.nla_tracks.remove(arm_obj.animation_data.nla_tracks[0])

    for act in actions:
        act.use_fake_user = True
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = act.name
        start_f = int(round(act.frame_range[0]))
        strip = track.strips.new(act.name, start_f, act)
        strip.name = act.name
        track.mute = False

    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    bpy.context.scene.frame_set(0)


def export_fbx(mesh_obj, arm_obj):
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    fbx_blend = os.path.join(BLEND_EXPORT_DIR, "Wild_Rabbit.fbx")
    fbx_unity = os.path.join(UNITY_EXPORT_DIR, "Wild_Rabbit.fbx")

    bpy.ops.export_scene.fbx(
        filepath=fbx_blend,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="AUTO",
        embed_textures=False,
    )
    shutil.copy2(fbx_blend, fbx_unity)
    print(f"SUCCESS: Exported Wild_Rabbit.fbx to:\n  1) {fbx_blend}\n  2) {fbx_unity}")


def main():
    clear_scene()
    mesh_obj = build_rabbit_mesh_and_weights()
    arm_obj = build_armature()
    parent_mesh_to_armature(mesh_obj, arm_obj)
    create_animations(arm_obj)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved {BLEND_OUT}")
    export_fbx(mesh_obj, arm_obj)


if __name__ == "__main__":
    main()
