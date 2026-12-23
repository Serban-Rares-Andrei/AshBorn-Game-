#!/usr/bin/env python3
"""
export_boar_to_unity.py
=======================
Opens Blender/Boar.blend, prepares all 6 NLA animation actions cleanly for Unity FBX export
(Boar_Idle, Boar_Walk_Prowl, Boar_Charge_Loop, Boar_Charge_Attack, Boar_TakeHit, Boar_Death),
selects Dreadfang_Boar_Armature and its 5 skinned child meshes:
  - Dreadfang_Boar
  - Boar_Wounds_Stage1
  - Boar_Wounds_Stage2
  - Boar_Snort_FX
  - Boar_XP_Particles
and exports Dreadfang_Boar.fbx to both Blender/Exports/ and Assets/SoloLeveling/Models/Exports/.
"""

import os
import shutil
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
BLEND_Export_DIR = os.path.join(SCRIPT_DIR, "Exports")
UNITY_EXPORT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Models", "Exports")

os.makedirs(BLEND_Export_DIR, exist_ok=True)
os.makedirs(UNITY_EXPORT_DIR, exist_ok=True)

EXPECTED_MESHES = [
    "Dreadfang_Boar",
    "Boar_Wounds_Stage1",
    "Boar_Wounds_Stage2",
    "Boar_Snort_FX",
    "Boar_XP_Particles",
]

EXPECTED_ACTIONS = [
    "Boar_Idle",
    "Boar_Walk_Prowl",
    "Boar_Charge_Loop",
    "Boar_Charge_Attack",
    "Boar_TakeHit",
    "Boar_Death",
]


def main():
    if bpy.context.active_object and bpy.context.active_object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    arm = bpy.data.objects.get("Dreadfang_Boar_Armature")
    if arm is None:
        raise RuntimeError("Dreadfang_Boar_Armature not found in Boar.blend!")

    # Ensure Armature is at clean rest pose & world origin for export
    arm.location = (0.0, 0.0, 0.0)
    arm.rotation_euler = (0.0, 0.0, 0.0)
    arm.scale = (1.0, 1.0, 1.0)

    if arm.animation_data is None:
        arm.animation_data_create()

    # Clear any stale NLA tracks and push each of the 6 actions onto its own clean NLA track
    # so Blender's FBX exporter writes exact clip names without Armature| prefixes when configured,
    # or clean NLA strips that Unity imports as the 6 exact clips.
    while len(arm.animation_data.nla_tracks) > 0:
        arm.animation_data.nla_tracks.remove(arm.animation_data.nla_tracks[0])

    for act_name in EXPECTED_ACTIONS:
        act = bpy.data.actions.get(act_name)
        if act is None:
            raise RuntimeError(f"Missing expected action: {act_name}")
        act.use_fake_user = True
        track = arm.animation_data.nla_tracks.new()
        track.name = act_name
        start_frame = int(round(act.frame_range[0]))
        strip = track.strips.new(act_name, start_frame, act)
        strip.name = act_name
        track.mute = False

    # Set rest action to Boar_Idle at frame 0 so bind/default pose is clean standing boar (not collapsed Death!)
    idle_act = bpy.data.actions.get("Boar_Idle")
    arm.animation_data.action = None
    bpy.context.scene.frame_set(0)

    # Select ONLY Dreadfang_Boar_Armature + the 5 child meshes (excluding Cube, Camera, Light)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for m_name in EXPECTED_MESHES:
        m_obj = bpy.data.objects.get(m_name)
        if m_obj is None:
            raise RuntimeError(f"Missing expected child mesh: {m_name}")
        m_obj.hide_viewport = False
        m_obj.hide_render = False
        m_obj.select_set(True)

    bpy.context.view_layer.objects.active = arm

    fbx_blend_out = os.path.join(BLEND_Export_DIR, "Dreadfang_Boar.fbx")
    fbx_unity_out = os.path.join(UNITY_EXPORT_DIR, "Dreadfang_Boar.fbx")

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
    print(f"SUCCESS: Exported Dreadfang_Boar.fbx to:\n  1) {fbx_blend_out}\n  2) {fbx_unity_out}")


if __name__ == "__main__":
    main()
