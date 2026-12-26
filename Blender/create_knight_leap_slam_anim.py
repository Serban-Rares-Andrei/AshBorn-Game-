#!/usr/bin/env python3
"""
create_knight_leap_slam_anim.py
===============================
Authors the Knight R-skill ("Two-Handed Overhead Leap Execution / Slam")
keyframed animation on Player_Knight_Armature inside Knights_Showcase.blend
without disturbing showcase placement or the existing Knight_Whirlwind_Q action.

Exports:
  - Blender/Exports/Knight_LeapSlam_R.fbx
  - Assets/SoloLeveling/Models/Exports/Knight_LeapSlam_R.fbx
  - Assets/SoloLeveling/Resources/KnightLeapSlamClip.json

Optional verification renders (pass `-- --render-preview <out_dir>`):
  Renders 3-quarter studio frames at Crouch (fr 8), Apex (fr 19), and Impact (fr 27)
  with Weapon_WarAxe temporarily attached to RightHand using the exact Unity grip offset.

Usage:
  blender -b Knights_Showcase.blend --python create_knight_leap_slam_anim.py
"""

import json
import math
import os
import shutil
import sys
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
BLEND_PATH = os.path.join(SCRIPT_DIR, "Knights_Showcase.blend")
EXPORT_DIR = os.path.join(SCRIPT_DIR, "Exports")
UNITY_EXPORT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Models", "Exports")
UNITY_RESOURCES_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources")

os.makedirs(EXPORT_DIR, exist_ok=True)
os.makedirs(UNITY_EXPORT_DIR, exist_ok=True)
os.makedirs(UNITY_RESOURCES_DIR, exist_ok=True)

ACTION_NAME = "Knight_LeapSlam_R"
FPS = 30
FRAME_START = 0
FRAME_END = 38  # 39 frames @ 30 FPS = 1.2667s

# Basis transform: Blender (-X, +Z, -Y) -> Unity (+X right, +Y up, +Z forward)
M_B2U = Matrix(((-1.0, 0.0, 0.0), (0.0, 0.0, 1.0), (0.0, -1.0, 0.0)))
M_U2B = M_B2U.transposed()

ANIM_BONES = [
    "Hips",
    "Spine",
    "Chest",
    "Neck",
    "Head",
    "LeftShoulder",
    "LeftUpperArm",
    "LeftLowerArm",
    "LeftHand",
    "RightShoulder",
    "RightUpperArm",
    "RightLowerArm",
    "RightHand",
    "LeftUpperLeg",
    "LeftLowerLeg",
    "LeftFoot",
    "RightUpperLeg",
    "RightLowerLeg",
    "RightFoot",
]

# Pre-drop rotations applied by BlenderKnightRigHelper.cs in Unity space
PRE_DROP_EULER_UNITY = {
    "LeftUpperArm": (0.0, 0.0, 90.0),
    "LeftLowerArm": (0.0, 0.0, 90.0),
    "LeftHand": (0.0, 0.0, 90.0),
    "RightUpperArm": (0.0, 0.0, -90.0),
    "RightLowerArm": (0.0, 0.0, -90.0),
    "RightHand": (0.0, 0.0, -90.0),
}


def b2u_rot_matrix(mat_3x3):
    return M_B2U @ mat_3x3 @ M_B2U.transposed()


def u2b_rot_matrix(mat_3x3):
    return M_U2B @ mat_3x3 @ M_U2B.transposed()


def b2u_vec(v):
    return Vector((-v.x, v.z, -v.y))


def u2b_vec(v):
    return Vector((-v.x, -v.z, v.y))


def quat_unity_Euler_deg(deg_xyz):
    rx, ry, rz = (math.radians(a) for a in deg_xyz)
    return Euler((rx, ry, rz), "YXZ").to_quaternion()


def smooth01(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def eval_piecewise_vec(frame, knots):
    """Smooth Hermite/Catmull-like piecewise smoothstep interpolation across (frame, Vector) knots."""
    if frame <= knots[0][0]:
        return Vector(knots[0][1])
    if frame >= knots[-1][0]:
        return Vector(knots[-1][1])
    for i in range(len(knots) - 1):
        f0, v0 = knots[i]
        f1, v1 = knots[i + 1]
        if f0 <= frame <= f1:
            u = smooth01((frame - f0) / max(1e-5, float(f1 - f0)))
            return Vector(v0).lerp(Vector(v1), u)
    return Vector(knots[-1][1])


def set_bone_key(arm, bone_name, frame, rot_deg=None, loc_xyz=None):
    pb = arm.pose.bones.get(bone_name)
    if pb is None:
        return
    pb.rotation_mode = "XYZ"
    if rot_deg is not None:
        pb.rotation_euler = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ")
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
    if loc_xyz is not None:
        pb.location = Vector(loc_xyz)
        pb.keyframe_insert(data_path="location", frame=frame)


def build_arm_bone_matrix(bone_head, bone_dir, pole_exterior, is_left):
    """
    Constructs a pose-bone armature-space 4x4 matrix with +Y_bone along bone_dir
    and elbow couter (+Y_world in T-pose) facing outward along pole_exterior.
      - Left arm:  -X_bone is exterior (+X_bone is interior flexion)
      - Right arm: +X_bone is exterior (-X_bone is interior flexion)
    """
    y_axis = bone_dir.normalized()
    ext = pole_exterior - pole_exterior.dot(y_axis) * y_axis
    if ext.length < 1e-5:
        ext = Vector((0.0, 1.0, 0.0))
        ext = ext - ext.dot(y_axis) * y_axis
    ext.normalize()

    x_axis = (-ext) if is_left else ext
    z_axis = x_axis.cross(y_axis).normalized()
    x_axis = y_axis.cross(z_axis).normalized()

    mat3 = Matrix((
        (x_axis.x, y_axis.x, z_axis.x),
        (x_axis.y, y_axis.y, z_axis.y),
        (x_axis.z, y_axis.z, z_axis.z),
    ))
    mat4 = mat3.to_4x4()
    mat4.translation = bone_head
    return mat4


def solve_two_bone_arm(arm, side, wrist_target, pole_hint_world):
    """
    Solves analytical 2-bone IK for Right or Left UpperArm + LowerArm in armature space,
    updating pose bone matrices cleanly so Hand.head reaches wrist_target.
    Returns (actual_wrist_pos, forearm_dir, reach_ratio).
    """
    is_left = (side == "Left")
    upper_pb = arm.pose.bones[f"{side}UpperArm"]
    lower_pb = arm.pose.bones[f"{side}LowerArm"]
    hand_pb = arm.pose.bones[f"{side}Hand"]

    l1 = (arm.data.bones[f"{side}LowerArm"].head_local - arm.data.bones[f"{side}UpperArm"].head_local).length
    l2 = (arm.data.bones[f"{side}Hand"].head_local - arm.data.bones[f"{side}LowerArm"].head_local).length

    bpy.context.view_layer.update()
    p_shoulder = upper_pb.head.copy()
    st = wrist_target - p_shoulder
    raw_dist = st.length
    max_reach = (l1 + l2) * 0.988
    min_reach = abs(l1 - l2) + 0.03
    d = max(min_reach, min(raw_dist, max_reach))
    dir_sw = st.normalized() if raw_dist > 1e-5 else Vector((0.0, -1.0, 0.0))

    cos_a = max(-1.0, min(1.0, (l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d)))
    sin_a = math.sqrt(max(0.0, 1.0 - cos_a * cos_a))

    pole_perp = pole_hint_world - pole_hint_world.dot(dir_sw) * dir_sw
    if pole_perp.length < 1e-5:
        fallback = Vector((1.0 if is_left else -1.0, 0.5, 0.0))
        pole_perp = fallback - fallback.dot(dir_sw) * dir_sw
    pole_perp.normalize()

    u_dir = (dir_sw * cos_a + pole_perp * sin_a).normalized()
    p_elbow = p_shoulder + u_dir * l1
    p_wrist_solved = p_shoulder + dir_sw * d
    f_dir = (p_wrist_solved - p_elbow).normalized()

    # Outward elbow direction for couter alignment
    bend_ext = u_dir - f_dir
    if bend_ext.length < 0.08:
        bend_ext = pole_perp
    else:
        bend_ext = (bend_ext.normalized() * 0.75 + pole_perp * 0.25).normalized()

    upper_pb.rotation_mode = "QUATERNION"
    upper_pb.matrix = build_arm_bone_matrix(p_shoulder, u_dir, bend_ext, is_left)
    bpy.context.view_layer.update()

    lower_pb.rotation_mode = "QUATERNION"
    lower_pb.matrix = build_arm_bone_matrix(lower_pb.head.copy(), f_dir, bend_ext, is_left)
    bpy.context.view_layer.update()

    return hand_pb.head.copy(), f_dir, raw_dist / (l1 + l2)


def build_hand_matrix_from_unity_pivot(hand_head, pivot_rot_u, rest_rot_u, pre_drop_u):
    """
    Converts desired Unity Pivot_*Hand world rotation (where +Z_u = shaft, -Y_u = finger-curl/blade)
    into the exact Blender PoseBone 4x4 matrix.
    """
    r_b_u = pivot_rot_u @ pre_drop_u @ rest_rot_u
    mat3_b = u2b_rot_matrix(r_b_u.to_matrix())
    mat4 = mat3_b.to_4x4()
    mat4.translation = hand_head
    return mat4


def make_unity_pivot_rot(shaft_b, blade_b):
    """
    Builds Unity Quaternion for Pivot_*Hand given shaft (+Z_u) and blade/knuckle (+Y_u = -blade_u)
    directions expressed in Blender space.
    """
    z_u = b2u_vec(shaft_b).normalized()
    neg_y_u = b2u_vec(blade_b).normalized()
    y_u = -neg_y_u
    y_u = (y_u - y_u.dot(z_u) * z_u)
    if y_u.length < 1e-5:
        y_u = Vector((0.0, 1.0, 0.0)) - Vector((0.0, 1.0, 0.0)).dot(z_u) * z_u
    y_u.normalize()
    x_u = y_u.cross(z_u).normalized()
    y_u = z_u.cross(x_u).normalized()

    mat_u = Matrix((
        (x_u.x, y_u.x, z_u.x),
        (x_u.y, y_u.y, z_u.y),
        (x_u.z, y_u.z, z_u.z),
    ))
    return mat_u.to_quaternion()


def parse_preview_dir():
    if "--" not in sys.argv:
        return None
    extra = sys.argv[sys.argv.index("--") + 1:]
    for i, tok in enumerate(extra):
        if tok == "--render-preview" and i + 1 < len(extra):
            return extra[i + 1]
    return None


def main():
    preview_dir = parse_preview_dir()

    if os.path.basename(bpy.data.filepath) != "Knights_Showcase.blend":
        bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    if bpy.context.active_object and bpy.context.active_object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    arm = bpy.data.objects.get("Player_Knight_Armature")
    mesh = bpy.data.objects.get("Player_Knight")
    axe_obj = bpy.data.objects.get("Weapon_WarAxe")
    if arm is None or mesh is None:
        raise RuntimeError("Player_Knight_Armature / Player_Knight not found in Knights_Showcase.blend")

    # Preserve original placement & existing actions/NLA in showcase blend
    orig_arm_loc = arm.location.copy()
    orig_mesh_loc = mesh.location.copy()

    arm.location = (0.0, 0.0, 0.0)
    if mesh.parent != arm:
        mesh.location = orig_mesh_loc - orig_arm_loc

    if arm.animation_data is None:
        arm.animation_data_create()

    # Keep Knight_Whirlwind_Q safe with fake user!
    whirlwind_act = bpy.data.actions.get("Knight_Whirlwind_Q")
    if whirlwind_act is not None:
        whirlwind_act.use_fake_user = True

    # Mute any existing NLA tracks while authoring and baking Knight_LeapSlam_R
    saved_nla_mutes = []
    for tr in arm.animation_data.nla_tracks:
        saved_nla_mutes.append((tr, tr.mute))
        tr.mute = True

    old_act = bpy.data.actions.get(ACTION_NAME)
    if old_act is not None:
        for tr in list(arm.animation_data.nla_tracks):
            if tr.name == ACTION_NAME or any(s.action == old_act for s in tr.strips):
                arm.animation_data.nla_tracks.remove(tr)
        bpy.data.actions.remove(old_act)

    act = bpy.data.actions.new(name=ACTION_NAME)
    act.use_fake_user = True
    arm.animation_data.action = act

    for pb in arm.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)

    bpy.context.scene.render.fps = FPS
    bpy.context.scene.frame_start = FRAME_START
    bpy.context.scene.frame_end = FRAME_END

    # -----------------------------------------------------------------------
    # 1. AUTHOR CORE BODY, TORSO, HEAD, CLAVICLES & LEGS KEYFRAMES (0..38)
    #    Phases:
    #      0..8   (0%..21%) : Anticipation & Deep Coiled Two-Handed Crouch
    #      8..21  (21%..55%): Explosive Launch & Overhead Apex Hang-Time
    #      21..27 (55%..71%): Violent Overhead Two-Handed Slam Descent (Hit @ 27)
    #      27..38 (71%..100%): Heavy Impact Knee Compression, Axe Rip & Recovery
    # -----------------------------------------------------------------------

    # Frame 0: Ready Combat Stance (matches Knight_Whirlwind_Q start/end)
    set_bone_key(arm, "Hips", 0, rot_deg=(3, 0, 0), loc_xyz=(0.0, -0.02, 0.0))
    set_bone_key(arm, "Spine", 0, rot_deg=(4, 0, 0))
    set_bone_key(arm, "Chest", 0, rot_deg=(5, 0, 0))
    set_bone_key(arm, "Neck", 0, rot_deg=(0, 0, 0))
    set_bone_key(arm, "Head", 0, rot_deg=(-6, 0, 0))
    set_bone_key(arm, "RightShoulder", 0, rot_deg=(-4, 0, 0))
    set_bone_key(arm, "LeftShoulder", 0, rot_deg=(-4, 0, 0))
    set_bone_key(arm, "LeftUpperLeg", 0, rot_deg=(-10, 0, 0))
    set_bone_key(arm, "LeftLowerLeg", 0, rot_deg=(16, 0, 0))
    set_bone_key(arm, "LeftFoot", 0, rot_deg=(-3, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 0, rot_deg=(8, 0, 0))
    set_bone_key(arm, "RightLowerLeg", 0, rot_deg=(14, 0, 0))
    set_bone_key(arm, "RightFoot", 0, rot_deg=(-18, 0, 0))

    # Frame 4: Left hand sweeps across to lock onto lower WarAxe haft; knees begin loading
    set_bone_key(arm, "Hips", 4, rot_deg=(11, -10, 0), loc_xyz=(0.0, -0.12, -0.02))
    set_bone_key(arm, "Spine", 4, rot_deg=(10, -7, 2))
    set_bone_key(arm, "Chest", 4, rot_deg=(11, -9, 3))
    set_bone_key(arm, "Neck", 4, rot_deg=(-4, 7, 0))
    set_bone_key(arm, "Head", 4, rot_deg=(-14, 14, -2))
    set_bone_key(arm, "RightShoulder", 4, rot_deg=(-3, -6, -8))
    set_bone_key(arm, "LeftShoulder", 4, rot_deg=(-2, 10, 14))
    set_bone_key(arm, "LeftUpperLeg", 4, rot_deg=(-28, 0, 4))
    set_bone_key(arm, "LeftLowerLeg", 4, rot_deg=(46, 0, 0))
    set_bone_key(arm, "LeftFoot", 4, rot_deg=(-14, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 4, rot_deg=(-10, 0, -5))
    set_bone_key(arm, "RightLowerLeg", 4, rot_deg=(36, 0, 0))
    set_bone_key(arm, "RightFoot", 4, rot_deg=(-18, 0, 0))

    # Frame 8 (21.1%): Deep Coiled Crouch — loaded spring before vertical leap
    set_bone_key(arm, "Hips", 8, rot_deg=(18, -15, 0), loc_xyz=(0.0, -0.22, -0.04))
    set_bone_key(arm, "Spine", 8, rot_deg=(14, -9, 3))
    set_bone_key(arm, "Chest", 8, rot_deg=(16, -11, 4))
    set_bone_key(arm, "Neck", 8, rot_deg=(-8, 10, 0))
    set_bone_key(arm, "Head", 8, rot_deg=(-22, 20, -3))
    set_bone_key(arm, "RightShoulder", 8, rot_deg=(-4, -10, -12))
    set_bone_key(arm, "LeftShoulder", 8, rot_deg=(-2, 12, 18))
    set_bone_key(arm, "LeftUpperLeg", 8, rot_deg=(-44, -4, 6))
    set_bone_key(arm, "LeftLowerLeg", 8, rot_deg=(72, 0, 0))
    set_bone_key(arm, "LeftFoot", 8, rot_deg=(-22, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 8, rot_deg=(-18, 5, -7))
    set_bone_key(arm, "RightLowerLeg", 8, rot_deg=(58, 0, 0))
    set_bone_key(arm, "RightFoot", 8, rot_deg=(-26, 0, 0))

    # Frame 12 (31.6%): Explosive Upward Launch — full triple-extension through hips/knees/ankles
    set_bone_key(arm, "Hips", 12, rot_deg=(-4, -5, 0), loc_xyz=(0.0, 0.05, 0.02))
    set_bone_key(arm, "Spine", 12, rot_deg=(-5, -3, 0))
    set_bone_key(arm, "Chest", 12, rot_deg=(-7, -4, 0))
    set_bone_key(arm, "Neck", 12, rot_deg=(6, 4, 0))
    set_bone_key(arm, "Head", 12, rot_deg=(12, 6, 0))
    set_bone_key(arm, "RightShoulder", 12, rot_deg=(10, -4, 8))
    set_bone_key(arm, "LeftShoulder", 12, rot_deg=(10, 4, 10))
    set_bone_key(arm, "LeftUpperLeg", 12, rot_deg=(12, -3, 4))
    set_bone_key(arm, "LeftLowerLeg", 12, rot_deg=(14, 0, 0))
    set_bone_key(arm, "LeftFoot", 12, rot_deg=(26, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 12, rot_deg=(20, 4, -4))
    set_bone_key(arm, "RightLowerLeg", 12, rot_deg=(12, 0, 0))
    set_bone_key(arm, "RightFoot", 12, rot_deg=(30, 0, 0))

    # Frame 17 (44.7%): Rising into Overhead Apex — spine arches back, knees tuck mid-air
    set_bone_key(arm, "Hips", 17, rot_deg=(-9, -3, 0), loc_xyz=(0.0, 0.07, 0.01))
    set_bone_key(arm, "Spine", 17, rot_deg=(-11, -3, 0))
    set_bone_key(arm, "Chest", 17, rot_deg=(-14, -4, 0))
    set_bone_key(arm, "Neck", 17, rot_deg=(12, 3, 0))
    set_bone_key(arm, "Head", 17, rot_deg=(24, 5, 0))
    set_bone_key(arm, "RightShoulder", 17, rot_deg=(20, -4, 8))
    set_bone_key(arm, "LeftShoulder", 17, rot_deg=(20, 4, 8))
    set_bone_key(arm, "LeftUpperLeg", 17, rot_deg=(-46, -5, 5))
    set_bone_key(arm, "LeftLowerLeg", 17, rot_deg=(78, 0, 0))
    set_bone_key(arm, "LeftFoot", 17, rot_deg=(16, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 17, rot_deg=(18, 6, -5))
    set_bone_key(arm, "RightLowerLeg", 17, rot_deg=(52, 0, 0))
    set_bone_key(arm, "RightFoot", 17, rot_deg=(22, 0, 0))

    # Frame 21 (55.3%): Peak Apex Hang-Time — maximum backward coil, WarAxe high over/behind head
    set_bone_key(arm, "Hips", 21, rot_deg=(-11, -4, 0), loc_xyz=(0.0, 0.08, 0.0))
    set_bone_key(arm, "Spine", 21, rot_deg=(-13, -3, 0))
    set_bone_key(arm, "Chest", 21, rot_deg=(-16, -5, 0))
    set_bone_key(arm, "Neck", 21, rot_deg=(14, 4, 0))
    set_bone_key(arm, "Head", 21, rot_deg=(28, 6, 0))
    set_bone_key(arm, "RightShoulder", 21, rot_deg=(22, -4, 8))
    set_bone_key(arm, "LeftShoulder", 21, rot_deg=(22, 4, 8))
    set_bone_key(arm, "LeftUpperLeg", 21, rot_deg=(-50, -5, 6))
    set_bone_key(arm, "LeftLowerLeg", 21, rot_deg=(82, 0, 0))
    set_bone_key(arm, "LeftFoot", 21, rot_deg=(18, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 21, rot_deg=(22, 6, -6))
    set_bone_key(arm, "RightLowerLeg", 21, rot_deg=(56, 0, 0))
    set_bone_key(arm, "RightFoot", 21, rot_deg=(24, 0, 0))

    # Frame 24 (63.2%): Mid-Slam Core Crunch — violent downward torso whip
    set_bone_key(arm, "Hips", 24, rot_deg=(10, 3, 0), loc_xyz=(0.0, -0.02, 0.03))
    set_bone_key(arm, "Spine", 24, rot_deg=(12, 4, -2))
    set_bone_key(arm, "Chest", 24, rot_deg=(15, 5, -2))
    set_bone_key(arm, "Neck", 24, rot_deg=(-4, -3, 0))
    set_bone_key(arm, "Head", 24, rot_deg=(-8, -5, 0))
    set_bone_key(arm, "RightShoulder", 24, rot_deg=(8, 4, 12))
    set_bone_key(arm, "LeftShoulder", 24, rot_deg=(6, 6, 12))
    set_bone_key(arm, "LeftUpperLeg", 24, rot_deg=(-34, -4, 5))
    set_bone_key(arm, "LeftLowerLeg", 24, rot_deg=(44, 0, 0))
    set_bone_key(arm, "LeftFoot", 24, rot_deg=(-6, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 24, rot_deg=(12, 5, -5))
    set_bone_key(arm, "RightLowerLeg", 24, rot_deg=(30, 0, 0))
    set_bone_key(arm, "RightFoot", 24, rot_deg=(8, 0, 0))

    # Frame 27 (71.1%): VIOLENT OVERHEAD SLAM IMPACT — axe cleaves down vertically into target
    set_bone_key(arm, "Hips", 27, rot_deg=(18, 5, 0), loc_xyz=(0.0, -0.16, 0.05))
    set_bone_key(arm, "Spine", 27, rot_deg=(17, 5, -2))
    set_bone_key(arm, "Chest", 27, rot_deg=(21, 6, -3))
    set_bone_key(arm, "Neck", 27, rot_deg=(-10, -4, 0))
    set_bone_key(arm, "Head", 27, rot_deg=(-20, -6, 0))
    set_bone_key(arm, "RightShoulder", 27, rot_deg=(-4, 6, 16))
    set_bone_key(arm, "LeftShoulder", 27, rot_deg=(-4, 8, 16))
    set_bone_key(arm, "LeftUpperLeg", 27, rot_deg=(-42, -5, 7))
    set_bone_key(arm, "LeftLowerLeg", 27, rot_deg=(62, 0, 0))
    set_bone_key(arm, "LeftFoot", 27, rot_deg=(-16, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 27, rot_deg=(14, 6, -7))
    set_bone_key(arm, "RightLowerLeg", 27, rot_deg=(42, 0, 0))
    set_bone_key(arm, "RightFoot", 27, rot_deg=(-22, 0, 0))

    # Frame 30 (78.9%): Heavy Ground Impact Compression — knees absorb massive downward force
    set_bone_key(arm, "Hips", 30, rot_deg=(21, 5, 0), loc_xyz=(0.0, -0.23, 0.05))
    set_bone_key(arm, "Spine", 30, rot_deg=(18, 4, -2))
    set_bone_key(arm, "Chest", 30, rot_deg=(22, 5, -2))
    set_bone_key(arm, "Neck", 30, rot_deg=(-12, -3, 0))
    set_bone_key(arm, "Head", 30, rot_deg=(-22, -5, 0))
    set_bone_key(arm, "RightShoulder", 30, rot_deg=(-6, 6, 14))
    set_bone_key(arm, "LeftShoulder", 30, rot_deg=(-6, 8, 14))
    set_bone_key(arm, "LeftUpperLeg", 30, rot_deg=(-48, -5, 8))
    set_bone_key(arm, "LeftLowerLeg", 30, rot_deg=(74, 0, 0))
    set_bone_key(arm, "LeftFoot", 30, rot_deg=(-22, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 30, rot_deg=(16, 6, -8))
    set_bone_key(arm, "RightLowerLeg", 30, rot_deg=(52, 0, 0))
    set_bone_key(arm, "RightFoot", 30, rot_deg=(-26, 0, 0))

    # Frame 33 (86.8%): Wrenching / Ripping the WarAxe out of the ground/target
    set_bone_key(arm, "Hips", 33, rot_deg=(10, -3, 0), loc_xyz=(0.0, -0.10, 0.02))
    set_bone_key(arm, "Spine", 33, rot_deg=(9, -3, 1))
    set_bone_key(arm, "Chest", 33, rot_deg=(10, -4, 2))
    set_bone_key(arm, "Neck", 33, rot_deg=(-4, 2, 0))
    set_bone_key(arm, "Head", 33, rot_deg=(-12, 4, 0))
    set_bone_key(arm, "RightShoulder", 33, rot_deg=(-4, -2, 6))
    set_bone_key(arm, "LeftShoulder", 33, rot_deg=(-4, 4, 10))
    set_bone_key(arm, "LeftUpperLeg", 33, rot_deg=(-24, -2, 4))
    set_bone_key(arm, "LeftLowerLeg", 33, rot_deg=(38, 0, 0))
    set_bone_key(arm, "LeftFoot", 33, rot_deg=(-10, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 33, rot_deg=(12, 3, -4))
    set_bone_key(arm, "RightLowerLeg", 33, rot_deg=(26, 0, 0))
    set_bone_key(arm, "RightFoot", 33, rot_deg=(-20, 0, 0))

    # Frame 38 (100%): Smooth return to Ready Combat Stance
    set_bone_key(arm, "Hips", 38, rot_deg=(3, 0, 0), loc_xyz=(0.0, -0.02, 0.0))
    set_bone_key(arm, "Spine", 38, rot_deg=(4, 0, 0))
    set_bone_key(arm, "Chest", 38, rot_deg=(5, 0, 0))
    set_bone_key(arm, "Neck", 38, rot_deg=(0, 0, 0))
    set_bone_key(arm, "Head", 38, rot_deg=(-6, 0, 0))
    set_bone_key(arm, "RightShoulder", 38, rot_deg=(-4, 0, 0))
    set_bone_key(arm, "LeftShoulder", 38, rot_deg=(-4, 0, 0))
    set_bone_key(arm, "LeftUpperLeg", 38, rot_deg=(-10, 0, 0))
    set_bone_key(arm, "LeftLowerLeg", 38, rot_deg=(16, 0, 0))
    set_bone_key(arm, "LeftFoot", 38, rot_deg=(-3, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 38, rot_deg=(8, 0, 0))
    set_bone_key(arm, "RightLowerLeg", 38, rot_deg=(14, 0, 0))
    set_bone_key(arm, "RightFoot", 38, rot_deg=(-18, 0, 0))

    # -----------------------------------------------------------------------
    # 2. SOLVE EXACT TWO-HANDED WARAXE GRIP & BAKE BOTH ARMS (Frames 0..38)
    #    Blender coords: -X = Right, +X = Left, -Y = Forward, +Y = Back, +Z = Up
    # -----------------------------------------------------------------------
    rest_rot_u = {}
    rest_hips_pos_u = None
    for bname in ANIM_BONES:
        b = arm.data.bones.get(bname)
        rest_rot_u[bname] = b2u_rot_matrix(b.matrix_local.to_3x3()).to_quaternion()
        if bname == "Hips":
            rest_hips_pos_u = b2u_vec(b.head_local)

    pre_drop_q = {k: quat_unity_Euler_deg(v) for k, v in PRE_DROP_EULER_UNITY.items()}

    # Right wrist trajectory in Blender armature space (-X right, -Y forward, +Z up)
    right_wrist_knots = [
        (0,  (-0.34, -0.30, 1.05)),   # Ready one-handed right stance
        (4,  (-0.22, -0.36, 1.13)),   # Bringing axe in front of chest for two-handed grip
        (8,  (-0.22, -0.39, 1.11)),   # Deep crouch: clear in front of chest, coiled right
        (12, (-0.11, -0.32, 1.56)),   # Explosive upward drive in front of visor
        (17, (-0.06,  0.18, 1.88)),   # Entering overhead apex (high above helmet)
        (21, (-0.05,  0.24, 1.90)),   # Peak apex hang: hands high above/behind helmet crest
        (24, (-0.07, -0.44, 1.52)),   # Violent overhead whip forward-down
        (27, (-0.06, -0.53, 0.91)),   # SLAM IMPACT: driving shaft downward in front
        (30, (-0.06, -0.54, 0.83)),   # Heavy compression follow-through
        (33, (-0.20, -0.44, 1.08)),   # Ripping WarAxe free
        (38, (-0.34, -0.30, 1.05)),   # Return to ready stance
    ]

    # WarAxe shaft unit direction (from pommel -> axe head) in Blender space
    axe_shaft_knots = [
        (0,  ( 0.04, -0.82,  0.57)),  # Ready forward-up carry
        (4,  (-0.34, -0.10,  0.93)),  # Angled cleanly outside right shoulder for left hand pickup
        (8,  (-0.42,  0.18,  0.89)),  # Coiled crouch: blade outside/behind right shoulder, pommel forward-center
        (12, (-0.14, -0.05,  0.99)),  # Sweeping skyward
        (17, (-0.04,  0.74,  0.67)),  # Cocking back over helmet
        (21, (-0.03,  0.83,  0.56)),  # Full overhead cocked-back apex (blade high behind crest!)
        (24, ( 0.08, -0.78,  0.62)),  # Whipping over the top toward centerline
        (27, ( 0.17, -0.82, -0.55)),  # SLAM IMPACT: blade dead-center in front, pommel clears right flank!
        (30, ( 0.17, -0.78, -0.60)),  # Buried deep on impact compression
        (33, ( 0.06, -0.84,  0.18)),  # Wrenched upward out of earth
        (38, ( 0.04, -0.82,  0.57)),  # Ready forward-up carry
    ]

    # WarAxe blade cutting-edge direction in Blender space (kept in clean vertical cleavage plane)
    axe_blade_knots = [
        (0,  ( 0.02, -0.57, -0.82)),
        (4,  (-0.15, -0.85, -0.50)),
        (8,  (-0.18, -0.88, -0.44)),
        (12, (-0.05, -0.96, -0.26)),
        (17, (-0.02, -0.65,  0.76)),  # At apex, cutting edge faces forward-up toward target arc
        (21, (-0.02, -0.51,  0.86)),
        (24, (-0.02, -0.60, -0.80)),  # Sweeping forward-down
        (27, (-0.02,  0.57, -0.82)),  # At impact, cutting edge bites downward (-Z) into target!
        (30, (-0.02,  0.62, -0.78)),
        (33, (-0.02, -0.18, -0.98)),
        (38, ( 0.02, -0.57, -0.82)),
    ]

    # Free-arm ready stance left wrist position (Frames 0 and 38)
    free_left_wrist = Vector((0.35, -0.24, 1.07))

    arm_bake_bones = [
        "RightUpperArm", "RightLowerArm", "RightHand",
        "LeftUpperArm", "LeftLowerArm", "LeftHand",
    ]
    baked_arm_quats = {b: [] for b in arm_bake_bones}

    max_r_ratio = 0.0
    max_l_ratio = 0.0

    for fr in range(FRAME_START, FRAME_END + 1):
        bpy.context.scene.frame_set(fr)
        bpy.context.view_layer.update()

        rw_target = eval_piecewise_vec(fr, right_wrist_knots)
        shaft_dir = eval_piecewise_vec(fr, axe_shaft_knots).normalized()
        blade_dir = eval_piecewise_vec(fr, axe_blade_knots).normalized()
        # Orthogonalize blade_dir against shaft_dir
        blade_dir = (blade_dir - blade_dir.dot(shaft_dir) * shaft_dir).normalized()

        # Solve Right Arm 2-bone IK (elbow outward-right-back)
        r_pole = Vector((-0.85, 0.45, -0.25)).normalized()
        rw_pos, r_forearm, r_ratio = solve_two_bone_arm(arm, "Right", rw_target, r_pole)
        max_r_ratio = max(max_r_ratio, r_ratio)

        # Orient RightHand to exact Unity Pivot_RightHand weapon frame
        rh_pb = arm.pose.bones["RightHand"]
        rh_pb.rotation_mode = "QUATERNION"
        rh_piv_u = make_unity_pivot_rot(shaft_dir, blade_dir)
        rh_pb.matrix = build_hand_matrix_from_unity_pivot(
            rw_pos, rh_piv_u, rest_rot_u["RightHand"], pre_drop_q["RightHand"]
        )
        bpy.context.view_layer.update()

        # Exact LeftHandAxeGrip position computed directly from Unity BlenderKnightRigHelper offsets:
        # weaponObj localPos = (0, -0.03, -0.14), localRot = Euler(90, 0, 0), LeftHandAxeGrip = (0, -0.28, 0)
        # => in Pivot_RightHand space: (0, -0.03, -0.38..-0.42) along lower leather haft
        grip_offset_piv_u = Vector((0.0, -0.03, -0.33))
        grip_world_u = b2u_vec(rw_pos) + (rh_piv_u @ grip_offset_piv_u)
        grip_world_b = u2b_vec(grip_world_u)

        # Two-handed grip blend weight: 0 at fr 0, 1 across fr 4..33, 0 at fr 38
        if fr < 4:
            two_hand_w = smooth01(fr / 4.0)
        elif fr <= 33:
            two_hand_w = 1.0
        else:
            two_hand_w = 1.0 - smooth01((fr - 33.0) / 5.0)

        # Offset left wrist slightly outward-left/up from shaft center so fingers wrap around the haft
        palm_back_hint = (Vector((0.35, -0.25, 0.20)) - shaft_dir * 0.2).normalized()
        left_grip_wrist = grip_world_b + palm_back_hint * 0.025

        # Keep clear arc around front of chest during transition frames 1..3 and 34..37
        lw_target = free_left_wrist.lerp(left_grip_wrist, two_hand_w)
        if 0.05 < two_hand_w < 0.95:
            lw_target.y -= 0.06 * math.sin(two_hand_w * math.pi)

        # Outward-left elbow pole ensures left forearm & elbow stay completely clear of chest & helmet
        l_pole = Vector((0.88, 0.36, -0.28)).normalized()
        lw_pos, l_forearm, l_ratio = solve_two_bone_arm(arm, "Left", lw_target, l_pole)
        if two_hand_w > 0.5:
            max_l_ratio = max(max_l_ratio, l_ratio)

        # Orient LeftHand so closed gauntlet wraps around shaft_dir during two-handed phase
        lh_pb = arm.pose.bones["LeftHand"]
        lh_pb.rotation_mode = "QUATERNION"
        free_l_shaft = Vector((-0.10, -0.82, 0.56)).normalized()
        free_l_knuckle = Vector((-0.85, 0.20, -0.45)).normalized()
        grip_l_knuckle = (l_forearm - l_forearm.dot(shaft_dir) * shaft_dir)
        if grip_l_knuckle.length < 1e-5:
            grip_l_knuckle = blade_dir
        grip_l_knuckle.normalize()

        l_shaft = free_l_shaft.lerp(shaft_dir, two_hand_w).normalized()
        l_knuckle = free_l_knuckle.lerp(grip_l_knuckle, two_hand_w).normalized()
        lh_piv_u = make_unity_pivot_rot(l_shaft, l_knuckle)
        lh_pb.matrix = build_hand_matrix_from_unity_pivot(
            lw_pos, lh_piv_u, rest_rot_u["LeftHand"], pre_drop_q["LeftHand"]
        )
        bpy.context.view_layer.update()

        for bname in arm_bake_bones:
            pb = arm.pose.bones[bname]
            q = pb.rotation_quaternion.copy()
            if baked_arm_quats[bname] and baked_arm_quats[bname][-1].dot(q) < 0.0:
                q = -q
            baked_arm_quats[bname].append(q)

    # Insert continuous quaternion keyframes for all 6 arm bones
    for fr in range(FRAME_START, FRAME_END + 1):
        for bname in arm_bake_bones:
            pb = arm.pose.bones[bname]
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = baked_arm_quats[bname][fr - FRAME_START]
            pb.keyframe_insert(data_path="rotation_quaternion", frame=fr)

    print(f"Two-Handed IK solved cleanly across frames {FRAME_START}..{FRAME_END} "
          f"(max reach ratio R={max_r_ratio:.3f}, L={max_l_ratio:.3f})")

    # -----------------------------------------------------------------------
    # 3. OPTIONAL VERIFICATION RENDERS WITH WARAXE IN BOTH HANDS
    # -----------------------------------------------------------------------
    if preview_dir is not None and axe_obj is not None:
        os.makedirs(preview_dir, exist_ok=True)
        orig_axe_mat = axe_obj.matrix_world.copy()
        scene = bpy.context.scene

        hidden_for_preview = []
        for extra_name in ("Enemy_Horned_Knight", "Enemy_Horned_Knight_Armature", "Weapon_HeavyMaul"):
            eo = bpy.data.objects.get(extra_name)
            if eo is not None and not eo.hide_render:
                hidden_for_preview.append(eo)
                eo.hide_render = True

        # Temporary 3/4 inspection camera focused squarely on Player_Knight at origin
        cam_data = bpy.data.cameras.new("Temp_LeapSlam_VerifyCam")
        cam_data.lens = 44.0
        cam_obj = bpy.data.objects.new("Temp_LeapSlam_VerifyCam", cam_data)
        bpy.context.scene.collection.objects.link(cam_obj)
        orig_cam = scene.camera
        orig_res = (scene.render.resolution_x, scene.render.resolution_y)
        scene.render.resolution_x = 960
        scene.render.resolution_y = 960

        axe_rot_offset_u = quat_unity_Euler_deg((90.0, 0.0, 0.0))
        axe_pos_offset_u = Vector((0.0, -0.03, -0.14))

        preview_frames = [
            (8,  "leap_slam_1_crouch.png", (-2.15, -2.55, 1.35), (0.0, -0.18, 1.05)),
            (21, "leap_slam_2_apex.png",   (-2.25, -2.65, 1.75), (0.0, -0.10, 1.42)),
            (27, "leap_slam_3_impact.png", (-2.25, -2.60, 1.35), (0.0, -0.35, 0.95)),
        ]
        for p_fr, p_name, c_loc, c_tgt in preview_frames:
            scene.frame_set(p_fr)
            bpy.context.view_layer.update()

            pb_rh = arm.pose.bones["RightHand"]
            r_rh_u = b2u_rot_matrix(pb_rh.matrix.to_3x3()).to_quaternion()
            r_piv_rh_u = r_rh_u @ rest_rot_u["RightHand"].inverted() @ pre_drop_q["RightHand"].inverted()
            p_piv_rh_u = b2u_vec(pb_rh.head)

            p_axe_u = p_piv_rh_u + (r_piv_rh_u @ axe_pos_offset_u)
            r_axe_u = r_piv_rh_u @ axe_rot_offset_u

            mat_axe_b = u2b_rot_matrix(r_axe_u.to_matrix()).to_4x4()
            mat_axe_b.translation = u2b_vec(p_axe_u)
            axe_obj.matrix_world = mat_axe_b

            cam_obj.location = Vector(c_loc)
            cam_obj.rotation_euler = (Vector(c_tgt) - Vector(c_loc)).to_track_quat("-Z", "Y").to_euler()
            scene.camera = cam_obj
            out_png = os.path.join(preview_dir, p_name)
            scene.render.filepath = out_png
            bpy.ops.render.render(write_still=True)
            print(f"Rendered verification frame {p_fr} -> {out_png}")

        for eo in hidden_for_preview:
            eo.hide_render = False
        axe_obj.matrix_world = orig_axe_mat
        scene.camera = orig_cam
        scene.render.resolution_x, scene.render.resolution_y = orig_res
        bpy.context.scene.collection.objects.unlink(cam_obj)

    # -----------------------------------------------------------------------
    # 4. SAMPLE EVALUATED BLENDER POSES -> EXACT UNITY PIVOT_* DELTAS JSON
    # -----------------------------------------------------------------------
    tracks = {bname: [] for bname in ANIM_BONES}
    prev_track_q = {}
    hips_offsets = []

    bpy.context.view_layer.update()
    for fr in range(FRAME_START, FRAME_END + 1):
        bpy.context.scene.frame_set(fr)
        bpy.context.view_layer.update()

        anim_rot_u = {}
        for bname in ANIM_BONES:
            pb = arm.pose.bones[bname]
            anim_rot_u[bname] = b2u_rot_matrix(pb.matrix.to_3x3()).to_quaternion()
            if bname == "Hips":
                hp_u = b2u_vec(pb.head) - rest_hips_pos_u
                hips_offsets.append({"x": round(hp_u.x, 5), "y": round(hp_u.y, 5), "z": round(hp_u.z, 5)})

        for bname in ANIM_BONES:
            b = arm.data.bones[bname]
            p_name = b.parent.name if b.parent else None

            if p_name and p_name in anim_rot_u:
                r_p0 = rest_rot_u[p_name]
                r_p_t = anim_rot_u[p_name]
            else:
                r_p0 = Quaternion((1.0, 0.0, 0.0, 0.0))
                r_p_t = Quaternion((1.0, 0.0, 0.0, 0.0))

            r_b0 = rest_rot_u[bname]
            r_b_t = anim_rot_u[bname]

            d_tpose = r_p0 @ r_p_t.inverted() @ r_b_t @ r_b0.inverted()

            pd = pre_drop_q.get(bname)
            p_pd = pre_drop_q.get(p_name) if p_name else None
            if pd is not None and p_pd is None:
                d_final = d_tpose @ pd.inverted()
            elif pd is not None and p_pd is not None:
                d_final = p_pd @ d_tpose @ p_pd.inverted()
            else:
                d_final = d_tpose

            d_final.normalize()
            if bname in prev_track_q and prev_track_q[bname].dot(d_final) < 0.0:
                d_final = -d_final
            prev_track_q[bname] = d_final.copy()

            tracks[bname].append({
                "x": round(d_final.x, 5),
                "y": round(d_final.y, 5),
                "z": round(d_final.z, 5),
                "w": round(d_final.w, 5),
            })

    clip_payload = {
        "name": ACTION_NAME,
        "fps": FPS,
        "frameCount": FRAME_END - FRAME_START + 1,
        "duration": round((FRAME_END - FRAME_START) / float(FPS), 4),
        "hipsOffsets": hips_offsets,
        "tracks": [{"bone": bname, "rotations": tracks[bname]} for bname in ANIM_BONES],
    }
    json_path = os.path.join(UNITY_RESOURCES_DIR, "KnightLeapSlamClip.json")
    with open(json_path, "w", encoding="utf-8") as f:
        json.dump(clip_payload, f)
    print(f"Wrote sampled Blender clip JSON -> {json_path} ({clip_payload['frameCount']} frames, {clip_payload['duration']}s)")

    # -----------------------------------------------------------------------
    # 5. EXPORT KNIGHT_LEAPSLAM_R.FBX & RESTORE SHOWCASE CLEANLY
    # -----------------------------------------------------------------------
    leap_track = arm.animation_data.nla_tracks.new()
    leap_track.name = ACTION_NAME
    strip = leap_track.strips.new(ACTION_NAME, FRAME_START, act)
    strip.name = ACTION_NAME
    leap_track.mute = False
    arm.animation_data.action = None
    bpy.context.scene.frame_set(0)

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm

    fbx_out = os.path.join(EXPORT_DIR, f"{ACTION_NAME}.fbx")
    unity_fbx_out = os.path.join(UNITY_EXPORT_DIR, f"{ACTION_NAME}.fbx")

    bpy.ops.export_scene.fbx(
        filepath=fbx_out,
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
    shutil.copy2(fbx_out, unity_fbx_out)
    print(f"Exported Blender FBX animation -> {unity_fbx_out}")

    # Restore previously existing NLA track mute states and mute LeapSlam overlay
    # so Knights_Showcase.blend keeps both actions & original showcase pose at (-1.24, 0, 0)!
    leap_track.mute = True
    for tr, orig_mute in saved_nla_mutes:
        tr.mute = orig_mute
    bpy.context.scene.frame_end = 72
    bpy.context.scene.frame_set(0)

    # Remove temporary preview camera datablocks cleanly before saving .blend
    tmp_cam_obj = bpy.data.objects.get("Temp_LeapSlam_VerifyCam")
    if tmp_cam_obj is not None:
        bpy.data.objects.remove(tmp_cam_obj, do_unlink=True)
    tmp_cam_data = bpy.data.cameras.get("Temp_LeapSlam_VerifyCam")
    if tmp_cam_data is not None:
        bpy.data.cameras.remove(tmp_cam_data, do_unlink=True)

    arm.location = orig_arm_loc
    mesh.location = orig_mesh_loc
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"Saved action '{ACTION_NAME}' (preserving 'Knight_Whirlwind_Q') inside {BLEND_PATH}")


if __name__ == "__main__":
    main()
