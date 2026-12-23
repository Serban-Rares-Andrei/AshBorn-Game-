#!/usr/bin/env python3
"""
create_knight_whirlwind_anim.py
================================
Authors the Knight Q-skill ("Cyclone Cleave / Axe Whirlwind") keyframed
animation directly on Player_Knight_Armature inside Knights_Showcase.blend,
exports Unity-ready Knight_Whirlwind_Q.fbx, and writes exact Pivot_* delta
curves into Assets/SoloLeveling/Resources/KnightWhirlwindClip.json.

Usage:
  blender -b Knights_Showcase.blend --python create_knight_whirlwind_anim.py
"""

import json
import math
import os
import shutil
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

ACTION_NAME = "Knight_Whirlwind_Q"
FPS = 30
FRAME_START = 0
FRAME_END = 72

# Same basis transform as export_starter_village_to_unity.py:
# Blender (-X, +Z, -Y) -> Unity (+X right, +Y up, +Z forward)
M_B2U = Matrix(((-1.0, 0.0, 0.0), (0.0, 0.0, 1.0), (0.0, -1.0, 0.0)))

# Tracked body & limb bones driven by CharacterRigAnimator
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


def b2u_vec(v):
    return Vector((-v.x, v.z, -v.y))


def quat_unity_Euler_deg(deg_xyz):
    # Matches Unity Quaternion.Euler(x, y, z) (YXZ intrinsic)
    rx, ry, rz = (math.radians(a) for a in deg_xyz)
    e = Euler((rx, ry, rz), "YXZ")
    return e.to_quaternion()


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


def main():
    if os.path.basename(bpy.data.filepath) != "Knights_Showcase.blend":
        bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    if bpy.context.active_object and bpy.context.active_object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    arm = bpy.data.objects.get("Player_Knight_Armature")
    mesh = bpy.data.objects.get("Player_Knight")
    if arm is None or mesh is None:
        raise RuntimeError("Player_Knight_Armature / Player_Knight not found in Knights_Showcase.blend")

    # Preserve original placement in showcase blend and restore at end
    orig_arm_loc = arm.location.copy()
    orig_mesh_loc = mesh.location.copy()
    mesh_delta = orig_mesh_loc - orig_arm_loc

    # Temporarily place armature cleanly at origin for FBX & pose baking
    arm.location = (0.0, 0.0, 0.0)
    mesh.location = mesh_delta

    if arm.animation_data is None:
        arm.animation_data_create()

    # Replace existing action cleanly
    old_act = bpy.data.actions.get(ACTION_NAME)
    if old_act is not None:
        bpy.data.actions.remove(old_act)

    while len(arm.animation_data.nla_tracks) > 0:
        arm.animation_data.nla_tracks.remove(arm.animation_data.nla_tracks[0])

    act = bpy.data.actions.new(name=ACTION_NAME)
    act.use_fake_user = True
    arm.animation_data.action = act

    # Clear all pose bones first
    for pb in arm.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)

    bpy.context.scene.render.fps = FPS
    bpy.context.scene.frame_start = FRAME_START
    bpy.context.scene.frame_end = FRAME_END

    # -----------------------------------------------------------------------
    # KEYFRAME FULL-BODY 720-DEGREE AXE WHIRLWIND ANIMATION (Frames 0..42, 30fps)
    # Bone local axes verified on Player_Knight_Armature:
    #   Hips/Spine/Chest/Neck/Head: X=Left, Y=Up(spin!), Z=Fwd
    #   RightArm: X=Back(+ lowers arm toward body), Y=BoneLen, Z=Up(- sweeps fwd, + sweeps back)
    #   LeftArm:  X=Fwd(+ lowers arm toward body), Y=BoneLen, Z=Up(+ sweeps fwd, - sweeps back)
    #   Legs:     X=Left(+ swings fwd, - back), Y=Down, Z=Back
    #   Knees:    X=Left(- bends shin back naturally)
    # -----------------------------------------------------------------------

    # Frame 0: Ready combat stance (-X arms lower arms; -X legs forward, +X knees bend back, +X torso lean fwd)
    set_bone_key(arm, "Hips", 0, rot_deg=(3, 0, 0), loc_xyz=(0, -0.02, 0))
    set_bone_key(arm, "Spine", 0, rot_deg=(4, 0, 0))
    set_bone_key(arm, "Chest", 0, rot_deg=(5, 0, 0))
    set_bone_key(arm, "Head", 0, rot_deg=(-6, 0, 0))
    set_bone_key(arm, "RightShoulder", 0, rot_deg=(-4, 0, 0))
    set_bone_key(arm, "RightUpperArm", 0, rot_deg=(-58, 0, -24))
    set_bone_key(arm, "RightLowerArm", 0, rot_deg=(0, 0, -34))
    set_bone_key(arm, "RightHand", 0, rot_deg=(10, 0, -10))
    set_bone_key(arm, "LeftShoulder", 0, rot_deg=(-4, 0, 0))
    set_bone_key(arm, "LeftUpperArm", 0, rot_deg=(-58, 0, 18))
    set_bone_key(arm, "LeftLowerArm", 0, rot_deg=(0, 0, 32))
    set_bone_key(arm, "LeftUpperLeg", 0, rot_deg=(-10, 0, 0))
    set_bone_key(arm, "LeftLowerLeg", 0, rot_deg=(16, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 0, rot_deg=(8, 0, 0))
    set_bone_key(arm, "RightLowerLeg", 0, rot_deg=(14, 0, 0))

    # Frame 5: Deep coiled crouch windup (pulls war axe back right, braces legs)
    set_bone_key(arm, "Hips", 5, rot_deg=(10, -48, 0), loc_xyz=(0, -0.15, 0))
    set_bone_key(arm, "Spine", 5, rot_deg=(10, -24, 6))
    set_bone_key(arm, "Chest", 5, rot_deg=(12, -28, 8))
    set_bone_key(arm, "Head", 5, rot_deg=(-18, 42, -4))
    set_bone_key(arm, "RightShoulder", 5, rot_deg=(-6, 0, -18))
    set_bone_key(arm, "RightUpperArm", 5, rot_deg=(-22, -16, 36))
    set_bone_key(arm, "RightLowerArm", 5, rot_deg=(0, 0, -48))
    set_bone_key(arm, "RightHand", 5, rot_deg=(0, -18, -14))
    set_bone_key(arm, "LeftShoulder", 5, rot_deg=(-4, 0, 14))
    set_bone_key(arm, "LeftUpperArm", 5, rot_deg=(-40, 0, 48))
    set_bone_key(arm, "LeftLowerArm", 5, rot_deg=(0, 0, 68))
    set_bone_key(arm, "LeftUpperLeg", 5, rot_deg=(-32, 0, 6))
    set_bone_key(arm, "LeftLowerLeg", 5, rot_deg=(52, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 5, rot_deg=(18, 0, -8))
    set_bone_key(arm, "RightLowerLeg", 5, rot_deg=(36, 0, 0))

    # Frames 10 -> 62: Extended 2.4s 1080-deg (3 full revolutions) Axe Whirlwind Spin!
    spin_keys = [
        (10,   60,  -0.06, 12,  24, -22),
        (18,  260,  -0.04, 14,  28, -26),
        (27,  480,  -0.04, 15,  30, -28),
        (36,  695,  -0.04, 15,  30, -28),
        (45,  890,  -0.05, 14,  26, -24),
        (54, 1020,  -0.06, 13,  22, -20),
        (62, 1085,  -0.08, 12,  18, -18),
    ]
    for fr, hips_yaw, hip_y, pitch_fwd, chest_twist, arm_sweep in spin_keys:
        set_bone_key(arm, "Hips", fr, rot_deg=(pitch_fwd, hips_yaw, 5), loc_xyz=(0, hip_y, 0))
        set_bone_key(arm, "Spine", fr, rot_deg=(10, chest_twist * 0.5, -4))
        set_bone_key(arm, "Chest", fr, rot_deg=(12, chest_twist, -6))
        set_bone_key(arm, "Head", fr, rot_deg=(-16, -chest_twist * 0.6, 0))
        # Extend war axe cleanly outward at horizontal cleave height
        set_bone_key(arm, "RightShoulder", fr, rot_deg=(-4, 0, -8))
        set_bone_key(arm, "RightUpperArm", fr, rot_deg=(-14, -20, arm_sweep))
        set_bone_key(arm, "RightLowerArm", fr, rot_deg=(0, 0, -14))
        set_bone_key(arm, "RightHand", fr, rot_deg=(0, 12, -20))
        # Counterbalance left arm extended outward opposite
        set_bone_key(arm, "LeftShoulder", fr, rot_deg=(-4, 0, 8))
        set_bone_key(arm, "LeftUpperArm", fr, rot_deg=(-26, 0, -24))
        set_bone_key(arm, "LeftLowerArm", fr, rot_deg=(0, 0, 22))
        # Wide grounded spinning stance
        set_bone_key(arm, "LeftUpperLeg", fr, rot_deg=(-22, -6, 12))
        set_bone_key(arm, "LeftLowerLeg", fr, rot_deg=(36, 0, 0))
        set_bone_key(arm, "RightUpperLeg", fr, rot_deg=(14, 8, -12))
        set_bone_key(arm, "RightLowerLeg", fr, rot_deg=(28, 0, 0))

    # Frame 67: Follow-through impact plant & deceleration
    set_bone_key(arm, "Hips", 67, rot_deg=(8, 1096, -3), loc_xyz=(0, -0.10, 0))
    set_bone_key(arm, "Spine", 67, rot_deg=(8, 12, 3))
    set_bone_key(arm, "Chest", 67, rot_deg=(10, 16, 4))
    set_bone_key(arm, "Head", 67, rot_deg=(-14, -18, 0))
    set_bone_key(arm, "RightShoulder", 67, rot_deg=(-2, 0, -4))
    set_bone_key(arm, "RightUpperArm", 67, rot_deg=(-44, -12, -46))
    set_bone_key(arm, "RightLowerArm", 67, rot_deg=(0, 0, -26))
    set_bone_key(arm, "RightHand", 67, rot_deg=(6, 0, -14))
    set_bone_key(arm, "LeftUpperArm", 67, rot_deg=(-48, 0, 24))
    set_bone_key(arm, "LeftLowerArm", 67, rot_deg=(0, 0, 38))
    set_bone_key(arm, "LeftUpperLeg", 67, rot_deg=(-24, 0, 8))
    set_bone_key(arm, "LeftLowerLeg", 67, rot_deg=(40, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 67, rot_deg=(14, 0, -6))
    set_bone_key(arm, "RightLowerLeg", 67, rot_deg=(24, 0, 0))

    # Frame 72: Smooth return to combat stance (1080 == 0 deg facing forward)
    set_bone_key(arm, "Hips", 72, rot_deg=(3, 1080, 0), loc_xyz=(0, -0.02, 0))
    set_bone_key(arm, "Spine", 72, rot_deg=(4, 0, 0))
    set_bone_key(arm, "Chest", 72, rot_deg=(5, 0, 0))
    set_bone_key(arm, "Head", 72, rot_deg=(-6, 0, 0))
    set_bone_key(arm, "RightShoulder", 72, rot_deg=(-4, 0, 0))
    set_bone_key(arm, "RightUpperArm", 72, rot_deg=(-58, 0, -24))
    set_bone_key(arm, "RightLowerArm", 72, rot_deg=(0, 0, -34))
    set_bone_key(arm, "RightHand", 72, rot_deg=(10, 0, -10))
    set_bone_key(arm, "LeftShoulder", 72, rot_deg=(-4, 0, 0))
    set_bone_key(arm, "LeftUpperArm", 72, rot_deg=(-58, 0, 18))
    set_bone_key(arm, "LeftLowerArm", 72, rot_deg=(0, 0, 32))
    set_bone_key(arm, "LeftUpperLeg", 72, rot_deg=(-10, 0, 0))
    set_bone_key(arm, "LeftLowerLeg", 72, rot_deg=(16, 0, 0))
    set_bone_key(arm, "RightUpperLeg", 72, rot_deg=(8, 0, 0))
    set_bone_key(arm, "RightLowerLeg", 72, rot_deg=(14, 0, 0))

    # -----------------------------------------------------------------------
    # SAMPLE EVALUATED BLENDER POSES -> EXACT UNITY PIVOT_* DELTAS JSON
    # -----------------------------------------------------------------------
    depsgraph = bpy.context.evaluated_depsgraph_get()
    rest_rot_u = {}
    rest_hips_pos_u = None
    for bname in ANIM_BONES:
        b = arm.data.bones.get(bname)
        rest_rot_u[bname] = b2u_rot_matrix(b.matrix_local.to_3x3()).to_quaternion()
        if bname == "Hips":
            rest_hips_pos_u = b2u_vec(b.head_local)

    pre_drop_q = {k: quat_unity_Euler_deg(v) for k, v in PRE_DROP_EULER_UNITY.items()}

    tracks = {bname: [] for bname in ANIM_BONES}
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

            # Raw pivot delta in characterRoot space (relative to T-pose FBX rest)
            d_tpose = r_p0 @ r_p_t.inverted() @ r_b_t @ r_b0.inverted()

            # Account for BlenderKnightRigHelper's +/-90 Z arm pre-drop
            pd = pre_drop_q.get(bname)
            p_pd = pre_drop_q.get(p_name) if p_name else None
            if pd is not None and p_pd is None:
                # Root of dropped subtree (LeftUpperArm / RightUpperArm)
                d_final = d_tpose @ pd.inverted()
            elif pd is not None and p_pd is not None:
                # Descendants inside dropped subtree (LowerArm / Hand)
                d_final = p_pd @ d_tpose @ p_pd.inverted()
            else:
                d_final = d_tpose

            d_final.normalize()
            tracks[bname].append({"x": round(d_final.x, 5), "y": round(d_final.y, 5), "z": round(d_final.z, 5), "w": round(d_final.w, 5)})

    clip_payload = {
        "name": ACTION_NAME,
        "fps": FPS,
        "frameCount": FRAME_END - FRAME_START + 1,
        "duration": round((FRAME_END - FRAME_START) / float(FPS), 4),
        "hipsOffsets": hips_offsets,
        "tracks": [{"bone": bname, "rotations": tracks[bname]} for bname in ANIM_BONES],
    }
    json_path = os.path.join(UNITY_RESOURCES_DIR, "KnightWhirlwindClip.json")
    with open(json_path, "w", encoding="utf-8") as f:
        json.dump(clip_payload, f)
    print(f"Wrote sampled Blender clip JSON -> {json_path} ({clip_payload['frameCount']} frames, {clip_payload['duration']}s)")

    # Push action cleanly into NLA track for Unity FBX export
    track = arm.animation_data.nla_tracks.new()
    track.name = ACTION_NAME
    strip = track.strips.new(ACTION_NAME, FRAME_START, act)
    strip.name = ACTION_NAME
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

    # Restore showcase transform & save Knights_Showcase.blend cleanly
    arm.location = orig_arm_loc
    mesh.location = orig_mesh_loc
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"Saved action '{ACTION_NAME}' inside {BLEND_PATH}")


if __name__ == "__main__":
    main()
