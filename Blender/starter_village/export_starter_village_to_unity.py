#!/usr/bin/env python3
"""
export_starter_village_to_unity.py
====================================
Opens Starter_Village.blend, exports every unique mesh asset cleanly as a
Unity-ready FBX in Exports/StarterVillage/ (deduplicating shared meshes like
trees, bushes, reeds, lanterns, boulders), and writes world_layout_starter.json
with exact Unity-converted transforms (axis_forward=-Z, axis_up=Y) plus all
warm point lights from 06_Props_and_Lights.
"""

import json
import math
import os
import sys
import bpy
from mathutils import Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import sv_common as sv

EXPORT_JSON_PATH = os.path.join(sv.SV_EXPORT_DIR, "world_layout_starter.json")

# Basis change mapping Blender (X right, -Y forward, +Z up) -> Unity Left-Handed (X, Y up, +Z forward)
M_B2U = Matrix(((-1.0, 0.0, 0.0), (0.0, 0.0, 1.0), (0.0, -1.0, 0.0)))


def blender_to_unity_transform(loc_xyz, rot_euler_rad, scale_xyz):
    bx, by, bz = loc_xyz
    unity_pos = [round(-bx, 4), round(bz, 4), round(-by, 4)]

    r_b = rot_euler_rad.to_matrix()
    r_u = M_B2U @ r_b @ M_B2U.transposed()
    q_u = r_u.to_quaternion()
    e_u = r_u.to_euler("YXZ")
    unity_rot_euler = [round(math.degrees(e_u.x), 3), round(math.degrees(e_u.y), 3), round(math.degrees(e_u.z), 3)]
    unity_rot_quat = [round(q_u.x, 5), round(q_u.y, 5), round(q_u.z, 5), round(q_u.w, 5)]

    sx, sy, sz = scale_xyz
    unity_scale = [round(sx, 4), round(sz, 4), round(sy, 4)]
    return unity_pos, unity_rot_euler, unity_rot_quat, unity_scale


def clean_prefab_name(mesh_name):
    name = mesh_name
    for suf in ("_SharedMesh", "_Mesh"):
        if name.endswith(suf):
            name = name[: -len(suf)]
    return name


def export_mesh_datablock_as_fbx(mesh_data, prefab_name):
    filepath = os.path.join(sv.SV_EXPORT_DIR, f"{prefab_name}.fbx")
    tmp_obj = bpy.data.objects.new(f"_ExportTmp_{prefab_name}", mesh_data)
    bpy.context.scene.collection.objects.link(tmp_obj)
    tmp_obj.location = (0.0, 0.0, 0.0)
    tmp_obj.rotation_euler = (0.0, 0.0, 0.0)
    tmp_obj.scale = (1.0, 1.0, 1.0)

    bpy.ops.object.select_all(action="DESELECT")
    tmp_obj.select_set(True)
    bpy.context.view_layer.objects.active = tmp_obj

    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        path_mode="COPY",
        embed_textures=False,
    )
    bpy.data.objects.remove(tmp_obj, do_unlink=True)
    print(f"  -> Exported FBX: {prefab_name}.fbx ({len(mesh_data.polygons)} faces)")
    return filepath


def main():
    print("=" * 74)
    print("EXPORTING STARTER VILLAGE FBX ASSETS & LAYOUT JSON FOR UNITY")
    print("=" * 74)
    if not os.path.exists(sv.BLEND_PATH):
        raise RuntimeError(f"Missing {sv.BLEND_PATH}")

    # Clean stale V1 FBX files so removed assets (well, tent, flagstones) are never left over
    for old_f in os.listdir(sv.SV_EXPORT_DIR):
        if old_f.lower().endswith(".fbx"):
            try:
                os.remove(os.path.join(sv.SV_EXPORT_DIR, old_f))
            except OSError:
                pass

    bpy.ops.wm.open_mainfile(filepath=sv.BLEND_PATH)

    exported_meshes = {}
    instances_log = []
    lights_log = []

    for coll_name in sv.ALL_PHASE_COLLECTIONS:
        coll = bpy.data.collections.get(coll_name)
        if coll is None:
            continue

        for obj in coll.objects:
            if obj.type == "MESH" and obj.data is not None:
                mesh_key = obj.data.name
                if mesh_key not in exported_meshes:
                    prefab_name = clean_prefab_name(mesh_key)
                    # Avoid collisions if two different meshes clean to same name
                    if prefab_name in exported_meshes.values():
                        prefab_name = f"{prefab_name}_{len(exported_meshes)}"
                    export_mesh_datablock_as_fbx(obj.data, prefab_name)
                    exported_meshes[mesh_key] = prefab_name

                prefab_name = exported_meshes[mesh_key]
                u_pos, u_eul, u_quat, u_scl = blender_to_unity_transform(
                    obj.location, obj.rotation_euler, obj.scale
                )
                instances_log.append({
                    "instance_name": obj.name,
                    "prefab": prefab_name,
                    "collection": coll_name,
                    "unity_position": {"x": u_pos[0], "y": u_pos[1], "z": u_pos[2]},
                    "unity_rotation_euler_deg": {"x": u_eul[0], "y": u_eul[1], "z": u_eul[2]},
                    "unity_rotation_quaternion": {"x": u_quat[0], "y": u_quat[1], "z": u_quat[2], "w": u_quat[3]},
                    "unity_scale": {"x": u_scl[0], "y": u_scl[1], "z": u_scl[2]},
                })
            elif obj.type == "LIGHT" and obj.data is not None and obj.data.type == "POINT":
                u_pos, _, _, _ = blender_to_unity_transform(obj.location, obj.rotation_euler, obj.scale)
                c = obj.data.color
                lights_log.append({
                    "name": obj.name,
                    "unity_position": {"x": u_pos[0], "y": u_pos[1], "z": u_pos[2]},
                    "color": {"r": round(c[0], 3), "g": round(c[1], 3), "b": round(c[2], 3)},
                    "energy": round(float(obj.data.energy), 2),
                })

    payload = {
        "world_name": "SoloLeveling_Starter_Village_V2_Expanded",
        "terrain_size_meters": [sv.TERRAIN_SIZE, sv.TERRAIN_SIZE],
        "water_level_y": sv.WATER_LEVEL,
        "player_spawn_unity": {"x": -2.0, "y": 0.45, "z": 5.5},
        "total_unique_prefabs": len(exported_meshes),
        "total_instances": len(instances_log),
        "total_lights": len(lights_log),
        "instances": instances_log,
        "lights": lights_log,
    }
    with open(EXPORT_JSON_PATH, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2)

    print(f"SUCCESS! Exported {len(exported_meshes)} unique FBXs, {len(instances_log)} instances, {len(lights_log)} point lights -> {EXPORT_JSON_PATH}")


if __name__ == "__main__":
    main()
