#!/usr/bin/env python3
"""
create_ninja_giant_shuriken_anim.py
===================================
1. Separates the Giant Back Shuriken mesh islands out of `Shadow_Ninja` into a
   dedicated skinned object `Ninja_Back_Shuriken` (weighted 100% to `Chest` so
   every existing Ninja animation stays identical, while Unity can hide/show
   the back shuriken when the Ninja grabs and throws it).
2. Exports a standalone centered projectile/hand-prop `Ninja_Giant_Shuriken.fbx`
   (lying flat in Blender XY -> Unity XZ) using the exact same geometry and
   materials as the Ninja's back shuriken.
3. Authors the `Ninja_GiantShuriken_R` animation (reach hand over right shoulder
   onto the back shuriken, grip & pull it out wide into a coiled windup, hurl
   it forward explosively, follow-through, and recover cleanly to combat idle)
   on `Shadow_Ninja_Armature` inside `Ninja.blend`.
4. Saves `Ninja.blend` and runs `export_characters_to_unity.main()` to export
   `Shadow_Ninja.fbx` to `Assets/SoloLeveling/Models/Exports/Shadow_Ninja.fbx`.

Usage:
  blender -b Ninja.blend --python create_ninja_giant_shuriken_anim.py
"""

import math
import os
import shutil
import sys
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

BLEND_PATH = os.path.join(SCRIPT_DIR, "Ninja.blend")
BLEND_EXPORT_DIR = os.path.join(SCRIPT_DIR, "Exports")
UNITY_EXPORT_DIR = os.path.normpath(os.path.join(SCRIPT_DIR, "..", "Assets", "SoloLeveling", "Models", "Exports"))

ACTION_NAME = "Ninja_GiantShuriken_R"
FPS = 30
FRAME_START = 0
FRAME_END = 40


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


def separate_back_shuriken_if_needed(arm):
    """Idempotently splits the 5 giant back-shuriken mesh islands into `Ninja_Back_Shuriken`."""
    existing = bpy.data.objects.get("Ninja_Back_Shuriken")
    if existing is not None:
        return existing

    body = bpy.data.objects.get("Shadow_Ninja")
    if body is None:
        raise RuntimeError("Shadow_Ninja mesh object not found in Ninja.blend")

    bpy.ops.object.select_all(action="DESELECT")
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bm.verts.ensure_lookup_table()
    visited = set()
    target_vids = set()
    for v in bm.verts:
        if v.index in visited:
            continue
        stack = [v]
        comp = []
        while stack:
            cur = stack.pop()
            if cur.index in visited:
                continue
            visited.add(cur.index)
            comp.append(cur)
            for e in cur.link_edges:
                ov = e.other_vert(cur)
                if ov.index not in visited:
                    stack.append(ov)
        xs = [c.co.x for c in comp]
        ys = [c.co.y for c in comp]
        if min(ys) > 0.140 and max(ys) < 0.175 and (max(xs) - min(xs)) > 0.05:
            for c in comp:
                target_vids.add(c.index)
    bm.free()

    if len(target_vids) < 30:
        raise RuntimeError(f"Expected ~70 back-shuriken vertices in Shadow_Ninja, found {len(target_vids)}")

    # Select those exact vertices in Edit mode and separate into a new object
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="VERT")
    bpy.ops.mesh.select_all(action="DESELECT")
    bpy.ops.object.mode_set(mode="OBJECT")

    for v in body.data.vertices:
        v.select = (v.index in target_vids)

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.separate(type="SELECTED")
    bpy.ops.object.mode_set(mode="OBJECT")

    separated = [o for o in bpy.context.selected_objects if o != body]
    if len(separated) != 1:
        raise RuntimeError(f"Expected 1 separated Ninja_Back_Shuriken object, got {len(separated)}")

    bs_obj = separated[0]
    bs_obj.name = "Ninja_Back_Shuriken"
    bs_obj.data.name = "Ninja_Back_Shuriken_Mesh"
    bs_obj.parent = arm
    bs_obj.matrix_parent_inverse = body.matrix_parent_inverse.copy()

    # Keep only materials actually referenced by polygons of Ninja_Back_Shuriken
    used_mats = [bs_obj.data.materials[idx] for idx in sorted(set(p.material_index for p in bs_obj.data.polygons))]
    old_to_new = {bs_obj.data.materials[idx].name: new_i for new_i, idx in enumerate(sorted(set(p.material_index for p in bs_obj.data.polygons)))}
    poly_mat_names = [bs_obj.data.materials[p.material_index].name for p in bs_obj.data.polygons]
    bs_obj.data.materials.clear()
    for m in used_mats:
        bs_obj.data.materials.append(m)
    for p, mname in zip(bs_obj.data.polygons, poly_mat_names):
        p.material_index = old_to_new[mname]

    # Ensure clean Armature modifier & Chest=1.0 vertex weight
    has_arm_mod = any(m.type == "ARMATURE" for m in bs_obj.modifiers)
    if not has_arm_mod:
        mod = bs_obj.modifiers.new(name="Armature", type="ARMATURE")
        mod.object = arm
    for vg in bs_obj.vertex_groups:
        if vg.name == "Chest":
            vg.add(list(range(len(bs_obj.data.vertices))), 1.0, "REPLACE")
    print(f"Separated Ninja_Back_Shuriken ({len(bs_obj.data.vertices)} verts, mats={[m.name for m in bs_obj.data.materials]})")
    return bs_obj


def export_standalone_giant_shuriken(bs_obj):
    """Creates a centered flat XY copy of Ninja_Back_Shuriken and exports Ninja_Giant_Shuriken.fbx."""
    os.makedirs(BLEND_EXPORT_DIR, exist_ok=True)
    os.makedirs(UNITY_EXPORT_DIR, exist_ok=True)

    temp = bs_obj.copy()
    temp.data = bs_obj.data.copy()
    temp.name = "Ninja_Giant_Shuriken"
    temp.modifiers.clear()
    temp.vertex_groups.clear()
    temp.parent = None
    bpy.context.collection.objects.link(temp)

    # Center vertices at (0,0,0) and rotate +90 deg around X so it lies flat in XY (Unity XZ spin plane)
    verts = temp.data.vertices
    cx = (min(v.co.x for v in verts) + max(v.co.x for v in verts)) * 0.5
    cy = (min(v.co.y for v in verts) + max(v.co.y for v in verts)) * 0.5
    cz = (min(v.co.z for v in verts) + max(v.co.z for v in verts)) * 0.5
    rot_x90 = Matrix.Rotation(math.radians(90.0), 3, "X")
    for v in verts:
        p = v.co - Vector((cx, cy, cz))
        v.co = rot_x90 @ p
    temp.data.update()

    bpy.ops.object.select_all(action="DESELECT")
    temp.select_set(True)
    bpy.context.view_layer.objects.active = temp

    fbx_blend_out = os.path.join(BLEND_EXPORT_DIR, "Ninja_Giant_Shuriken.fbx")
    fbx_unity_out = os.path.join(UNITY_EXPORT_DIR, "Ninja_Giant_Shuriken.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_blend_out,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
    )
    shutil.copy2(fbx_blend_out, fbx_unity_out)

    mesh_data = temp.data
    bpy.data.objects.remove(temp, do_unlink=True)
    bpy.data.meshes.remove(mesh_data, do_unlink=True)
    print(f"SUCCESS: Exported Ninja_Giant_Shuriken.fbx -> {fbx_unity_out}")


def set_idle_legs_and_core(arm, frame):
    set_bone_key(arm, "Hips", frame, rot_deg=(4.0, -8.0, 0.0), loc_xyz=(0.0, -0.02, 0.0))
    set_bone_key(arm, "Spine", frame, rot_deg=(3.5, 4.0, 0.0))
    set_bone_key(arm, "Chest", frame, rot_deg=(3.5, 5.0, 0.0))
    set_bone_key(arm, "Neck", frame, rot_deg=(-4.0, 0.0, 0.0))
    set_bone_key(arm, "Head", frame, rot_deg=(-6.0, 0.0, 0.0))
    set_bone_key(arm, "Headband_Tail", frame, rot_deg=(6.0, 0.0, 0.0))
    set_bone_key(arm, "Scarf_1", frame, rot_deg=(10.0, 0.0, 0.0))
    set_bone_key(arm, "Scarf_2", frame, rot_deg=(8.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", frame, rot_deg=(-10.0, 0.0, 7.0))
    set_bone_key(arm, "Shin_L", frame, rot_deg=(20.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", frame, rot_deg=(-14.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", frame, rot_deg=(10.0, 0.0, -7.0))
    set_bone_key(arm, "Shin_R", frame, rot_deg=(4.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", frame, rot_deg=(-18.0, 0.0, 0.0))


def build_giant_shuriken_r_action(arm):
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

    # Frame 0: Ninja_Idle combat pose
    set_idle_legs_and_core(arm, 0)
    set_bone_key(arm, "UpperArm_R", 0, rot_deg=(-8.0, -10.0, -12.0))
    set_bone_key(arm, "LowerArm_R", 0, rot_deg=(36.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 0, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_L", 0, rot_deg=(8.0, 14.0, 10.0))
    set_bone_key(arm, "LowerArm_L", 0, rot_deg=(32.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_L", 0, rot_deg=(0.0, 0.0, 0.0))

    # Frame 4: Coiled start of back-reach — swing right shoulder BACK (+Y) cleanly outside torso
    set_bone_key(arm, "Hips", 4, rot_deg=(6.0, 6.0, 0.0), loc_xyz=(0.0, -0.05, 0.0))
    set_bone_key(arm, "Spine", 4, rot_deg=(5.0, 6.0, 0.0))
    set_bone_key(arm, "Chest", 4, rot_deg=(6.0, 10.0, 0.0))
    set_bone_key(arm, "Neck", 4, rot_deg=(-4.0, -10.0, 0.0))
    set_bone_key(arm, "Head", 4, rot_deg=(-6.0, -12.0, 0.0))
    set_bone_key(arm, "Scarf_1", 4, rot_deg=(14.0, -6.0, 0.0))
    set_bone_key(arm, "Scarf_2", 4, rot_deg=(16.0, -8.0, 0.0))
    set_bone_key(arm, "UpperArm_R", 4, rot_deg=(-52.0, -10.0, 12.0))
    set_bone_key(arm, "LowerArm_R", 4, rot_deg=(64.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 4, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_L", 4, rot_deg=(36.0, 16.0, 14.0))
    set_bone_key(arm, "LowerArm_L", 4, rot_deg=(52.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 4, rot_deg=(-16.0, 0.0, 8.0))
    set_bone_key(arm, "Shin_L", 4, rot_deg=(28.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 4, rot_deg=(-16.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 4, rot_deg=(14.0, 0.0, -8.0))
    set_bone_key(arm, "Shin_R", 4, rot_deg=(16.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 4, rot_deg=(-22.0, 0.0, 0.0))

    # Frame 10 & 12: Right hand squarely grips the Giant Shuriken on upper back (solver-verified!)
    for gf in (10, 12):
        set_bone_key(arm, "Hips", gf, rot_deg=(8.0, 10.0, 0.0), loc_xyz=(0.0, -0.065, 0.0))
        set_bone_key(arm, "Spine", gf, rot_deg=(6.0, 8.0, 0.0))
        set_bone_key(arm, "Chest", gf, rot_deg=(8.0, 10.0, 0.0))
        set_bone_key(arm, "Neck", gf, rot_deg=(-5.0, -10.0, 0.0))
        set_bone_key(arm, "Head", gf, rot_deg=(-7.0, -14.0, 0.0))
        set_bone_key(arm, "Headband_Tail", gf, rot_deg=(14.0, 0.0, 0.0))
        set_bone_key(arm, "Scarf_1", gf, rot_deg=(18.0, -4.0, 0.0))
        set_bone_key(arm, "Scarf_2", gf, rot_deg=(20.0, -6.0, 0.0))
        set_bone_key(arm, "UpperArm_R", gf, rot_deg=(-90.0, -20.0, 56.0))
        set_bone_key(arm, "LowerArm_R", gf, rot_deg=(92.0, 0.0, 0.0))
        set_bone_key(arm, "Hand_R", gf, rot_deg=(8.0, -12.0, 0.0))
        set_bone_key(arm, "UpperArm_L", gf, rot_deg=(46.0, 14.0, 18.0))
        set_bone_key(arm, "LowerArm_L", gf, rot_deg=(62.0, 0.0, 0.0))
        set_bone_key(arm, "Thigh_L", gf, rot_deg=(-18.0, 0.0, 8.0))
        set_bone_key(arm, "Shin_L", gf, rot_deg=(30.0, 0.0, 0.0))
        set_bone_key(arm, "Foot_L", gf, rot_deg=(-16.0, 0.0, 0.0))
        set_bone_key(arm, "Thigh_R", gf, rot_deg=(16.0, 0.0, -8.0))
        set_bone_key(arm, "Shin_R", gf, rot_deg=(18.0, 0.0, 0.0))
        set_bone_key(arm, "Foot_R", gf, rot_deg=(-24.0, 0.0, 0.0))

    # Frame 15: Mid pull-out arc — clear the Giant Shuriken wide behind & outside the right shoulder
    set_bone_key(arm, "Hips", 15, rot_deg=(10.0, -12.0, 0.0), loc_xyz=(0.0, -0.08, 0.0))
    set_bone_key(arm, "Spine", 15, rot_deg=(6.0, -10.0, 0.0))
    set_bone_key(arm, "Chest", 15, rot_deg=(7.0, -12.0, -4.0))
    set_bone_key(arm, "Neck", 15, rot_deg=(-4.0, 14.0, 0.0))
    set_bone_key(arm, "Head", 15, rot_deg=(-6.0, 18.0, 0.0))
    set_bone_key(arm, "UpperArm_R", 15, rot_deg=(-52.0, -15.0, -42.0))
    set_bone_key(arm, "LowerArm_R", 15, rot_deg=(74.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 15, rot_deg=(10.0, -14.0, -8.0))
    set_bone_key(arm, "UpperArm_L", 15, rot_deg=(60.0, 22.0, 20.0))
    set_bone_key(arm, "LowerArm_L", 15, rot_deg=(46.0, 0.0, 0.0))

    # Frame 18: Deeply coiled sidearm windup — arm flared wide & high to right (-X)
    set_bone_key(arm, "Hips", 18, rot_deg=(10.0, -28.0, 0.0), loc_xyz=(0.0, -0.095, 0.0))
    set_bone_key(arm, "Spine", 18, rot_deg=(6.0, -20.0, 0.0))
    set_bone_key(arm, "Chest", 18, rot_deg=(6.0, -28.0, -6.0))
    set_bone_key(arm, "Neck", 18, rot_deg=(-4.0, 32.0, 0.0))
    set_bone_key(arm, "Head", 18, rot_deg=(-6.0, 42.0, 0.0))
    set_bone_key(arm, "Headband_Tail", 18, rot_deg=(24.0, -18.0, 0.0))
    set_bone_key(arm, "Scarf_1", 18, rot_deg=(26.0, -20.0, 0.0))
    set_bone_key(arm, "Scarf_2", 18, rot_deg=(32.0, -24.0, 0.0))
    set_bone_key(arm, "UpperArm_R", 18, rot_deg=(26.0, -4.0, -104.0))
    set_bone_key(arm, "LowerArm_R", 18, rot_deg=(54.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 18, rot_deg=(12.0, -18.0, -16.0))
    set_bone_key(arm, "UpperArm_L", 18, rot_deg=(72.0, 26.0, 22.0))
    set_bone_key(arm, "LowerArm_L", 18, rot_deg=(34.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 18, rot_deg=(-28.0, 0.0, 9.0))
    set_bone_key(arm, "Shin_L", 18, rot_deg=(38.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 18, rot_deg=(-18.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 18, rot_deg=(24.0, 0.0, -9.0))
    set_bone_key(arm, "Shin_R", 18, rot_deg=(22.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 18, rot_deg=(-28.0, 0.0, 0.0))

    # Frame 23: Explosive forward release whip (torso snaps left + arm extends straight forward!)
    set_bone_key(arm, "Hips", 23, rot_deg=(12.0, 24.0, 0.0), loc_xyz=(0.0, -0.075, 0.0))
    set_bone_key(arm, "Spine", 23, rot_deg=(10.0, 18.0, 0.0))
    set_bone_key(arm, "Chest", 23, rot_deg=(14.0, 28.0, 6.0))
    set_bone_key(arm, "Neck", 23, rot_deg=(-6.0, -32.0, 0.0))
    set_bone_key(arm, "Head", 23, rot_deg=(-8.0, -38.0, 0.0))
    set_bone_key(arm, "Headband_Tail", 23, rot_deg=(32.0, 14.0, 0.0))
    set_bone_key(arm, "Scarf_1", 23, rot_deg=(36.0, 18.0, 0.0))
    set_bone_key(arm, "Scarf_2", 23, rot_deg=(42.0, 22.0, 0.0))
    set_bone_key(arm, "UpperArm_R", 23, rot_deg=(90.0, 42.0, 6.0))
    set_bone_key(arm, "LowerArm_R", 23, rot_deg=(22.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 23, rot_deg=(-10.0, 12.0, 8.0))
    # Left arm pulls hard back for torque
    set_bone_key(arm, "UpperArm_L", 23, rot_deg=(-36.0, -14.0, 24.0))
    set_bone_key(arm, "LowerArm_L", 23, rot_deg=(44.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 23, rot_deg=(-32.0, 0.0, 7.0))
    set_bone_key(arm, "Shin_L", 23, rot_deg=(36.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 23, rot_deg=(-16.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 23, rot_deg=(28.0, 0.0, -7.0))
    set_bone_key(arm, "Shin_R", 23, rot_deg=(12.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 23, rot_deg=(-22.0, 0.0, 0.0))

    # Frame 29: Follow-through arc across chest
    set_bone_key(arm, "Hips", 29, rot_deg=(10.0, 22.0, 0.0), loc_xyz=(0.0, -0.055, 0.0))
    set_bone_key(arm, "Spine", 29, rot_deg=(8.0, 16.0, 0.0))
    set_bone_key(arm, "Chest", 29, rot_deg=(10.0, 22.0, 4.0))
    set_bone_key(arm, "Neck", 29, rot_deg=(-5.0, -22.0, 0.0))
    set_bone_key(arm, "Head", 29, rot_deg=(-7.0, -26.0, 0.0))
    set_bone_key(arm, "Headband_Tail", 29, rot_deg=(18.0, 10.0, 0.0))
    set_bone_key(arm, "Scarf_1", 29, rot_deg=(22.0, 10.0, 0.0))
    set_bone_key(arm, "Scarf_2", 29, rot_deg=(24.0, 12.0, 0.0))
    set_bone_key(arm, "UpperArm_R", 29, rot_deg=(58.0, 28.0, 42.0))
    set_bone_key(arm, "LowerArm_R", 29, rot_deg=(38.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 29, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_L", 29, rot_deg=(-12.0, 4.0, 18.0))
    set_bone_key(arm, "LowerArm_L", 29, rot_deg=(38.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_L", 29, rot_deg=(-22.0, 0.0, 7.0))
    set_bone_key(arm, "Shin_L", 29, rot_deg=(28.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_L", 29, rot_deg=(-14.0, 0.0, 0.0))
    set_bone_key(arm, "Thigh_R", 29, rot_deg=(18.0, 0.0, -7.0))
    set_bone_key(arm, "Shin_R", 29, rot_deg=(10.0, 0.0, 0.0))
    set_bone_key(arm, "Foot_R", 29, rot_deg=(-18.0, 0.0, 0.0))

    # Frame 40: Clean recovery to Ninja_Idle
    set_idle_legs_and_core(arm, 40)
    set_bone_key(arm, "UpperArm_R", 40, rot_deg=(-8.0, -10.0, -12.0))
    set_bone_key(arm, "LowerArm_R", 40, rot_deg=(36.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_R", 40, rot_deg=(0.0, 0.0, 0.0))
    set_bone_key(arm, "UpperArm_L", 40, rot_deg=(8.0, 14.0, 10.0))
    set_bone_key(arm, "LowerArm_L", 40, rot_deg=(32.0, 0.0, 0.0))
    set_bone_key(arm, "Hand_L", 40, rot_deg=(0.0, 0.0, 0.0))

    # Evaluate Hand_R world position at grab frame (10) vs Giant Back Shuriken world center
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bpy.context.scene.frame_set(10)
    depsgraph.update()
    arm_eval = arm.evaluated_get(depsgraph)
    hand_pos = arm_eval.matrix_world @ arm_eval.pose.bones["Hand_R"].head
    hand_tail = arm_eval.matrix_world @ arm_eval.pose.bones["Hand_R"].tail
    chest_m = arm_eval.matrix_world @ arm_eval.pose.bones["Chest"].matrix
    print(f"FRAME 10 EVAL: Hand_R head={tuple(round(v, 3) for v in hand_pos)}, tail={tuple(round(v, 3) for v in hand_tail)}, Chest origin={tuple(round(v, 3) for v in chest_m.translation)}")
    bpy.context.scene.frame_set(18)
    depsgraph.update()
    hand_pos_18 = arm_eval.matrix_world @ arm_eval.pose.bones["Hand_R"].head
    print(f"FRAME 18 EVAL (Windup): Hand_R head={tuple(round(v, 3) for v in hand_pos_18)}")
    bpy.context.scene.frame_set(23)
    depsgraph.update()
    hand_pos_23 = arm_eval.matrix_world @ arm_eval.pose.bones["Hand_R"].head
    print(f"FRAME 23 EVAL (Release): Hand_R head={tuple(round(v, 3) for v in hand_pos_23)}")


def main():
    if os.path.basename(bpy.data.filepath) != "Ninja.blend":
        bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    if bpy.context.active_object and bpy.context.active_object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    arm = bpy.data.objects.get("Shadow_Ninja_Armature")
    if arm is None:
        raise RuntimeError("Shadow_Ninja_Armature not found in Ninja.blend")
    if arm.animation_data is None:
        arm.animation_data_create()

    bs_obj = separate_back_shuriken_if_needed(arm)
    export_standalone_giant_shuriken(bs_obj)
    build_giant_shuriken_r_action(arm)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"Saved {BLEND_PATH} with Ninja_Back_Shuriken + {ACTION_NAME}")

    import export_characters_to_unity
    export_characters_to_unity.main()


if __name__ == "__main__":
    main()
