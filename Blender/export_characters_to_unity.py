#!/usr/bin/env python3
"""
export_characters_to_unity.py
=============================
Exports an armature + its skinned meshes from a .blend file into Unity-ready FBX
with clean NLA strips for all specified actions.
"""

import os
import shutil
import sys
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
BLEND_EXPORT_DIR = os.path.join(SCRIPT_DIR, "Exports")
UNITY_EXPORT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Models", "Exports")

os.makedirs(BLEND_EXPORT_DIR, exist_ok=True)
os.makedirs(UNITY_EXPORT_DIR, exist_ok=True)

CONFIGS = {
    "Arcas.blend": {
        "fbx_name": "Medieval_Archer.fbx",
        "armature": "Medieval_Archer_Armature",
        "meshes": ["Medieval_Archer", "Archer_Bow", "Archer_Quiver"],
        "actions": ["Archer_Idle", "Archer_Walk", "Archer_Run", "Archer_Aim_Shoot", "Archer_Dash_Roll", "Archer_Rain_Q"],
    },
    "Ninja.blend": {
        "fbx_name": "Shadow_Ninja.fbx",
        "armature": "Shadow_Ninja_Armature",
        "meshes": ["Shadow_Ninja", "Ninja_Back_Shuriken", "Ninja_Held_Shuriken", "Ninja_Smoke_Origin", "Ninja_Smoke_Arrival"],
        "actions": ["Ninja_Idle", "Ninja_Walk", "Ninja_Run", "Ninja_Throw_Shuriken", "Ninja_Dash_Teleport_Unity", "Ninja_Jump_Flip", "Ninja_Reload_Shuriken", "Ninja_GiantShuriken_R"],
    },
    "Bow.blend": {
        "fbx_name": "Medieval_Bow.fbx",
        "armature": "Medieval_Bow_Armature",
        "meshes": ["Medieval_Bow", "Bow_Arrow"],
        "actions": ["Bow_Idle", "Bow_Draw", "Bow_Hold_Aim", "Bow_Release_Shoot"],
    },
    "shuriken.blend": {
        "fbx_name": "Ninja_Shuriken.fbx",
        "armature": "Ninja_Shuriken_Armature",
        "meshes": ["Ninja_Shuriken", "Shuriken_Spin_FX"],
        "actions": ["Shuriken_Idle_Pickup", "Shuriken_Spin_Flight", "Shuriken_Impact_Embed"],
    },
    "magician.blend": {
        "fbx_name": "Wizard_NPC.fbx",
        "armature": "Wizard_NPC_Armature",
        "meshes": ["Wizard_NPC", "Wizard_Staff", "Wizard_Villain_Aura"],
        "actions": ["Wizard_NPC_Idle", "Wizard_Give_Quest", "Wizard_Quest_Talk", "Wizard_Secret_Villain_Reveal"],
    },
}


def main():
    blend_file = os.path.basename(bpy.data.filepath)
    if blend_file not in CONFIGS:
        raise RuntimeError(f"Unsupported blend file: {blend_file}")

    cfg = CONFIGS[blend_file]
    if bpy.context.active_object and bpy.context.active_object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    arm = bpy.data.objects.get(cfg["armature"])
    if arm is None:
        raise RuntimeError(f"Armature '{cfg['armature']}' not found in {blend_file}")

    arm.location = (0.0, 0.0, 0.0)
    arm.rotation_euler = (0.0, 0.0, 0.0)
    arm.scale = (1.0, 1.0, 1.0)

    if arm.animation_data is None:
        arm.animation_data_create()

    while len(arm.animation_data.nla_tracks) > 0:
        arm.animation_data.nla_tracks.remove(arm.animation_data.nla_tracks[0])

    for act_name in cfg["actions"]:
        act = bpy.data.actions.get(act_name)
        if act is None:
            raise RuntimeError(f"Missing action '{act_name}' in {blend_file}")
        act.use_fake_user = True
        track = arm.animation_data.nla_tracks.new()
        track.name = act_name
        start_frame = int(round(act.frame_range[0]))
        strip = track.strips.new(act_name, start_frame, act)
        strip.name = act_name
        track.mute = False

    arm.animation_data.action = None
    bpy.context.scene.frame_set(0)

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for m_name in cfg["meshes"]:
        m_obj = bpy.data.objects.get(m_name)
        if m_obj is None:
            raise RuntimeError(f"Missing mesh '{m_name}' in {blend_file}")
        m_obj.hide_viewport = False
        m_obj.hide_render = False
        m_obj.select_set(True)

    bpy.context.view_layer.objects.active = arm

    fbx_blend_out = os.path.join(BLEND_EXPORT_DIR, cfg["fbx_name"])
    fbx_unity_out = os.path.join(UNITY_EXPORT_DIR, cfg["fbx_name"])

    bpy.ops.export_scene.fbx(
        filepath=fbx_blend_out,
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

    shutil.copy2(fbx_blend_out, fbx_unity_out)
    print(f"SUCCESS: Exported {cfg['fbx_name']} -> {fbx_unity_out}")


if __name__ == "__main__":
    main()
