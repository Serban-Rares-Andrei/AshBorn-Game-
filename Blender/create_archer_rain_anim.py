#!/usr/bin/env python3
"""
create_archer_rain_anim.py
==========================
Authors the Archer Q-skill ("Arrow Rain" — raising bow overhead toward the sky,
drawing a skyward volley, releasing upward, and returning to stance) directly on
Medieval_Archer_Armature inside Arcas.blend, then exports Medieval_Archer.fbx
to Assets/SoloLeveling/Models/Exports/Medieval_Archer.fbx.

Usage:
  blender -b Arcas.blend --python create_archer_rain_anim.py
"""

import math
import os
import sys
import bpy
from mathutils import Euler, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)
BLEND_PATH = os.path.join(SCRIPT_DIR, "Arcas.blend")

ACTION_NAME = "Archer_Rain_Q"
FPS = 30
FRAME_START = 0
FRAME_END = 42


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
    if os.path.basename(bpy.data.filepath) != "Arcas.blend":
        bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    if bpy.context.active_object and bpy.context.active_object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    arm = bpy.data.objects.get("Medieval_Archer_Armature")
    if arm is None:
        raise RuntimeError("Medieval_Archer_Armature not found in Arcas.blend")

    if arm.animation_data is None:
        arm.animation_data_create()

    old_act = bpy.data.actions.get(ACTION_NAME)
    if old_act is not None:
        bpy.data.actions.remove(old_act)

    while len(arm.animation_data.nla_tracks) > 0:
        arm.animation_data.nla_tracks.remove(arm.animation_data.nla_tracks[0])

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
    # KEYFRAME ARCHER Q ("SKYWARD ARROW RAIN") ANIMATION (Frames 0..42, 30fps)
    # Verified Arcas.blend bone coordinates:
    #   Blender -Y = Unity Forward, +Z = Up, +X = Character Left
    #   UpperArm_L X=+88 -> forward horizontal, X=+168 -> raised overhead skyward!
    #   Right arm draws string downward/back toward chest/cheek under the raised bow.
    # -----------------------------------------------------------------------

    # Frame 0: Ready combat stance (matches Archer_Idle frame 0)
    set_bone_key(arm, "Hips", 0, rot_deg=(2.0, -8.0, 0.0), loc_xyz=(0.0, 0.0, 0.0))
    set_bone_key(arm, "Spine", 0, rot_deg=(2.0, 4.0, 0.0))
    set_bone_key(arm, "Chest", 0, rot_deg=(2.0, 4.0, 0.0))
    set_bone_key(arm, "Neck", 0, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "Head", 0, rot_deg=(-2.0, 0.0, 0.0))
    set_bone_key(arm, "Cape_1", 0, rot_deg=(2.0, 0.0, 0.0))
    set_bone_key(arm, "Cape_2", 0, rot_deg=(6.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_L", 0, rot_deg=(10.0, 0.0, 6.0))
    set_bone_key(arm, "LowerArm_L", 0, rot_deg=(22.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_L", 0, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_R", 0, rot_deg=(-4.0, 0.0, -6.0))
    set_bone_key(arm, "LowerArm_R", 0, rot_deg=(18.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 0, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 0, rot_deg=(-8.0, 0.0, 3.0))
    set_bone_key(arm, "Shin_L", 0, rot_deg=(12.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 0, rot_deg=(-4.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 0, rot_deg=(8.0, 0.0, -3.0))
    set_bone_key(arm, "Shin_R", 0, rot_deg=(10.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 0, rot_deg=(-10.0, 0.0, 0.0))

    # Frame 8: Sweeping lift — crouch legs slightly, arch torso & gaze upward, raise Bow skyward!
    set_bone_key(arm, "Hips", 8, rot_deg=(4.0, -18.0, 0.0), loc_xyz=(0.0, -0.055, 0.0))
    set_bone_key(arm, "Spine", 8, rot_deg=(-4.0, -8.0, 0.0))
    set_bone_key(arm, "Chest", 8, rot_deg=(-8.0, -12.0, 0.0))
    set_bone_key(arm, "Neck", 8, rot_deg=(-10.0, 14.0, 0.0))
    set_bone_key(arm, "Head", 8, rot_deg=(-20.0, 18.0, -2.0))
    set_bone_key(arm, "Cape_1", 8, rot_deg=(14.0, 0.0, 4.0))
    set_bone_key(arm, "Cape_2", 8, rot_deg=(24.0, 0.0, 10.0))
    set_bone_key(arm, "UpperArm_L", 8, rot_deg=(126.0, -6.0, 24.0))
    set_bone_key(arm, "LowerArm_L", 8, rot_deg=(8.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_L", 8, rot_deg=(0.0, 0.0, -6.0))
    set_bone_key(arm, "UpperArm_R", 8, rot_deg=(106.0, -18.0, -48.0))
    set_bone_key(arm, "LowerArm_R", 8, rot_deg=(96.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 8, rot_deg=(-12.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 8, rot_deg=(-24.0, 0.0, 7.0))
    set_bone_key(arm, "Shin_L", 8, rot_deg=(38.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 8, rot_deg=(-14.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 8, rot_deg=(20.0, 0.0, -7.0))
    set_bone_key(arm, "Shin_R", 8, rot_deg=(26.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 8, rot_deg=(-22.0, 0.0, 0.0))

    # Frame 17: Peak Skyward Full Draw — Bow held high overhead pointing skyward, string drawn tight!
    set_bone_key(arm, "Hips", 17, rot_deg=(3.0, -22.0, 0.0), loc_xyz=(0.0, -0.075, 0.0))
    set_bone_key(arm, "Spine", 17, rot_deg=(-5.0, -10.0, 0.0))
    set_bone_key(arm, "Chest", 17, rot_deg=(-10.0, -14.0, 0.0))
    set_bone_key(arm, "Neck", 17, rot_deg=(-12.0, 18.0, 0.0))
    set_bone_key(arm, "Head", 17, rot_deg=(-24.0, 22.0, -3.0))
    set_bone_key(arm, "Cape_1", 17, rot_deg=(18.0, 0.0, 5.0))
    set_bone_key(arm, "Cape_2", 17, rot_deg=(30.0, 0.0, 12.0))
    set_bone_key(arm, "UpperArm_L", 17, rot_deg=(140.0, -8.0, 20.0))
    set_bone_key(arm, "LowerArm_L", 17, rot_deg=(6.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_L", 17, rot_deg=(4.0, 0.0, -8.0))
    set_bone_key(arm, "UpperArm_R", 17, rot_deg=(88.0, -22.0, -56.0))
    set_bone_key(arm, "LowerArm_R", 17, rot_deg=(116.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 17, rot_deg=(-16.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 17, rot_deg=(-26.0, 0.0, 7.0))
    set_bone_key(arm, "Shin_L", 17, rot_deg=(42.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 17, rot_deg=(-16.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 17, rot_deg=(22.0, 0.0, -7.0))
    set_bone_key(arm, "Shin_R", 17, rot_deg=(28.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 17, rot_deg=(-24.0, 0.0, 0.0))

    # Frame 23: Skyward Release Recoil — explosive upward loose + follow-through!
    set_bone_key(arm, "Hips", 23, rot_deg=(2.0, -14.0, 0.0), loc_xyz=(0.0, -0.025, 0.0))
    set_bone_key(arm, "Spine", 23, rot_deg=(-3.0, -6.0, 0.0))
    set_bone_key(arm, "Chest", 23, rot_deg=(-6.0, -8.0, 0.0))
    set_bone_key(arm, "Neck", 23, rot_deg=(-10.0, 12.0, 0.0))
    set_bone_key(arm, "Head", 23, rot_deg=(-18.0, 14.0, -2.0))
    set_bone_key(arm, "Cape_1", 23, rot_deg=(22.0, 0.0, -4.0))
    set_bone_key(arm, "Cape_2", 23, rot_deg=(36.0, 0.0, -8.0))
    set_bone_key(arm, "UpperArm_L", 23, rot_deg=(146.0, -4.0, 16.0))
    set_bone_key(arm, "LowerArm_L", 23, rot_deg=(4.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_L", 23, rot_deg=(6.0, 0.0, -4.0))
    set_bone_key(arm, "UpperArm_R", 23, rot_deg=(54.0, -14.0, -68.0))
    set_bone_key(arm, "LowerArm_R", 23, rot_deg=(42.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 23, rot_deg=(8.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 23, rot_deg=(-16.0, 0.0, 5.0))
    set_bone_key(arm, "Shin_L", 23, rot_deg=(24.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 23, rot_deg=(-8.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 23, rot_deg=(14.0, 0.0, -5.0))
    set_bone_key(arm, "Shin_R", 23, rot_deg=(16.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 23, rot_deg=(-14.0, 0.0, 0.0))

    # Frame 32: Smooth descent back from skyward pose
    set_bone_key(arm, "Hips", 32, rot_deg=(2.0, -10.0, 0.0), loc_xyz=(0.0, -0.01, 0.0))
    set_bone_key(arm, "Spine", 32, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "Chest", 32, rot_deg=(-2.0, 0.0, 0.0))
    set_bone_key(arm, "Neck", 32, rot_deg=(-4.0, 4.0, 0.0))
    set_bone_key(arm, "Head", 32, rot_deg=(-8.0, 4.0, 0.0))
    set_bone_key(arm, "Cape_1", 32, rot_deg=(8.0, 0.0, 0.0))
    set_bone_key(arm, "Cape_2", 32, rot_deg=(14.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_L", 32, rot_deg=(68.0, -2.0, 14.0))
    set_bone_key(arm, "LowerArm_L", 32, rot_deg=(16.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_L", 32, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_R", 32, rot_deg=(16.0, -6.0, -28.0))
    set_bone_key(arm, "LowerArm_R", 32, rot_deg=(24.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 32, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 32, rot_deg=(-10.0, 0.0, 4.0))
    set_bone_key(arm, "Shin_L", 32, rot_deg=(16.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 32, rot_deg=(-6.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 32, rot_deg=(10.0, 0.0, -4.0))
    set_bone_key(arm, "Shin_R", 32, rot_deg=(12.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 32, rot_deg=(-12.0, 0.0, 0.0))

    # Frame 42: Clean return to Idle Stance
    set_bone_key(arm, "Hips", 42, rot_deg=(2.0, -8.0, 0.0), loc_xyz=(0.0, 0.0, 0.0))
    set_bone_key(arm, "Spine", 42, rot_deg=(2.0, 4.0, 0.0))
    set_bone_key(arm, "Chest", 42, rot_deg=(2.0, 4.0, 0.0))
    set_bone_key(arm, "Neck", 42, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "Head", 42, rot_deg=(-2.0, 0.0, 0.0))
    set_bone_key(arm, "Cape_1", 42, rot_deg=(2.0, 0.0, 0.0))
    set_bone_key(arm, "Cape_2", 42, rot_deg=(6.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_L", 42, rot_deg=(10.0, 0.0, 6.0))
    set_bone_key(arm, "LowerArm_L", 42, rot_deg=(22.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_L", 42, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_R", 42, rot_deg=(-4.0, 0.0, -6.0))
    set_bone_key(arm, "LowerArm_R", 42, rot_deg=(18.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 42, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 42, rot_deg=(-8.0, 0.0, 3.0))
    set_bone_key(arm, "Shin_L", 42, rot_deg=(12.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 42, rot_deg=(-4.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 42, rot_deg=(8.0, 0.0, -3.0))
    set_bone_key(arm, "Shin_R", 42, rot_deg=(10.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 42, rot_deg=(-10.0, 0.0, 0.0))

    # Print verified world-space positions of Hand_L (Bow), Hand_R (String), and Head at key frames
    for fr in (0, 8, 17, 23, 42):
        bpy.context.scene.frame_set(fr)
        bpy.context.view_layer.update()
        hl = arm.matrix_world @ arm.pose.bones["Hand_L"].head
        hr = arm.matrix_world @ arm.pose.bones["Hand_R"].head
        hd = arm.matrix_world @ arm.pose.bones["Head"].head
        print(f"Frame {fr:2d}: Head={tuple(round(v,2) for v in hd)} Hand_L(Bow)={tuple(round(v,2) for v in hl)} Hand_R(String)={tuple(round(v,2) for v in hr)}")

    # Persist action inside Arcas.blend before exporting
    bpy.ops.wm.save_mainfile(filepath=BLEND_PATH)
    print(f"Saved {ACTION_NAME} into {BLEND_PATH}")

    # Run standard Unity FBX exporter
    import export_characters_to_unity
    export_characters_to_unity.main()


if __name__ == "__main__":
    main()
