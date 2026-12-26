#!/usr/bin/env python3
"""
generate_witch_ambush_assets.py
===============================
Generates 3 dark-fantasy rigged & animated Blender assets for the Witch's Hut Ambush & Mini-Cutscene:

1) Witch_Hut_Door.blend -> Witch_Hut_Door.fbx
   - Rigged cabin door (hinge at X=0, panel spans -X to -2.18m, height 2.46m, faces -Y -> +Z outward in Unity).
   - Separate child mesh `Door_ArcaneSeal` for the glowing cursed rune lock while the Witch is alive.
   - 4 Baked NLA Animations:
       * Door_Open_Idle    (loop: invitingly open inside the cabin before entering)
       * Door_Slam_Close   (violently slams shut with wind impact + knocker bounce)
       * Door_Locked_Idle  (loop: sealed shut & trembling with dark magic)
       * Door_Unlock_Open  (creaks & swings wide open once the Witch Mini-Boss is defeated)

2) Witch_Wind_Gust.blend -> Witch_Wind_Gust.fbx
   - Stylized 3D dark-fantasy supernatural emerald-teal wind vortex & gale blades blowing outward (-Y -> +Z in Unity).
   - Baked NLA Animation:
       * Wind_Blast_Surge  (erupts from doorway, spirals 720 deg & surges 7.5m forward to hurl the player back!)

3) Witch_Mysterious_Smoke.blend -> Witch_Mysterious_Smoke.fbx
   - Volumetric dark-obsidian, coven-plum & emerald-core billowing smoke cloud + parting smoke tendrils.
   - Baked NLA Animation:
       * Smoke_Apparition_Burst (erupts in front of closed door, swirls up 2.7m, and parts like curtains as the Witch appears!)

Also renders Blender/Renders/Witch_Ambush_VFX_Showcase.png via CPU Cycles to visually verify all 3 assets + Witch!
"""

import math
import os
import random
import shutil
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)

DOOR_BLEND_OUT = os.path.join(SCRIPT_DIR, "Witch_Hut_Door.blend")
WIND_BLEND_OUT = os.path.join(SCRIPT_DIR, "Witch_Wind_Gust.blend")
SMOKE_BLEND_OUT = os.path.join(SCRIPT_DIR, "Witch_Mysterious_Smoke.blend")
WITCH_BLEND_PATH = os.path.join(SCRIPT_DIR, "Witch_MiniBoss.blend")

BLEND_EXPORT_DIR = os.path.join(SCRIPT_DIR, "Exports")
UNITY_EXPORT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Models", "Exports")
RENDER_DIR = os.path.join(SCRIPT_DIR, "Renders")

os.makedirs(BLEND_EXPORT_DIR, exist_ok=True)
os.makedirs(UNITY_EXPORT_DIR, exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.render.fps = 24


def create_material(name, base_color, metallic=0.0, roughness=0.76, emission_color=None, emission_strength=0.0, alpha=1.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if "Alpha" in bsdf.inputs:
            bsdf.inputs["Alpha"].default_value = alpha
        if emission_color is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission_color, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


class SkinnedBuilder:
    def __init__(self, name, materials):
        self.name = name
        self.materials = materials
        self.bm = bmesh.new()
        self.vg_verts = {}

    def _record(self, verts, mat_index, vg_name, smooth=True):
        vset = set(verts)
        for f in self.bm.faces:
            if all(v in vset for v in f.verts):
                f.material_index = mat_index
                f.smooth = smooth
        if vg_name:
            self.vg_verts.setdefault(vg_name, []).extend(verts)

    def add_box(self, center, size_xyz, rot_deg, mat_index, vg_name, bevel_top=1.0, smooth=False):
        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = ret["verts"]
        rot = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        scl = Matrix.Diagonal((size_xyz[0], size_xyz[1], size_xyz[2], 1.0))
        xf = Matrix.Translation(Vector(center)) @ rot @ scl
        for v in verts:
            if v.co.z > 0 and bevel_top != 1.0:
                v.co.x *= bevel_top
                v.co.y *= bevel_top
            v.co = xf @ v.co
        self._record(verts, mat_index, vg_name, smooth=smooth)
        return verts

    def add_ellipsoid(self, center, radii, mat_index, vg_name, segs=14, rings=10, rot_deg=(0, 0, 0), noise_amp=0.0, seed=1):
        rng = random.Random(seed)
        ret = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=rings, radius=1.0)
        verts = ret["verts"]
        rot = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        scl = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
        xf = Matrix.Translation(Vector(center)) @ rot @ scl
        c_vec = Vector(center)
        for v in verts:
            p = xf @ v.co
            if noise_amp > 0.0:
                d = p - c_vec
                if d.length > 1e-4:
                    n = (rng.random() - 0.5) * 2.0 * noise_amp
                    p += d.normalized() * n
            v.co = p
        self._record(verts, mat_index, vg_name, smooth=True)
        return verts

    def add_tapered(self, p0, p1, r0, r1, mat_index, vg_name, segs=10):
        v0, v1 = Vector(p0), Vector(p1)
        d = v1 - v0
        if d.length < 1e-4:
            return []
        ret = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=d.length)
        verts = ret["verts"]
        mid = (v0 + v1) * 0.5
        quat = Vector((0, 0, 1)).rotation_difference(d.normalized())
        xf = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
        for v in verts:
            v.co = xf @ v.co
        self._record(verts, mat_index, vg_name, smooth=True)
        return verts

    def add_swept_ribbon(self, pts, radii_xy, mat_index, vg_name, segs=10):
        """Sweeps an aerodynamic flattened ribbon/tube along 3D curve points."""
        rings = []
        all_verts = []
        for idx, (pt, rxy) in enumerate(zip(pts, radii_xy)):
            p = Vector(pt)
            if idx < len(pts) - 1:
                tangent = (Vector(pts[idx + 1]) - p).normalized()
            else:
                tangent = (p - Vector(pts[idx - 1])).normalized()
            if tangent.length < 1e-4:
                tangent = Vector((0, -1, 0))
            up_ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.85 else Vector((1, 0, 0))
            side = tangent.cross(up_ref).normalized()
            binorm = tangent.cross(side).normalized()

            rx, ry = rxy if isinstance(rxy, (tuple, list)) else (rxy, rxy)
            ring = []
            for s in range(segs):
                ang = (s / segs) * math.tau
                off = side * (math.cos(ang) * rx) + binorm * (math.sin(ang) * ry)
                v = self.bm.verts.new(p + off)
                ring.append(v)
                all_verts.append(v)
            rings.append(ring)

        for ri in range(len(rings) - 1):
            rA, rB = rings[ri], rings[ri + 1]
            for s in range(segs):
                s2 = (s + 1) % segs
                f = self.bm.faces.new((rA[s], rA[s2], rB[s2], rB[s]))
                f.material_index = mat_index
                f.smooth = True

        if len(rings[0]) >= 3:
            fs = self.bm.faces.new(list(reversed(rings[0])))
            fs.material_index = mat_index
        if len(rings[-1]) >= 3:
            fe = self.bm.faces.new(rings[-1])
            fe.material_index = mat_index

        if vg_name:
            self.vg_verts.setdefault(vg_name, []).extend(all_verts)
        return all_verts

    def finalize(self, arm_obj):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        mesh = bpy.data.meshes.new(self.name + "_Mesh")
        self.bm.to_mesh(mesh)
        for m in self.materials:
            mesh.materials.append(m)

        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(obj)

        self.bm.verts.ensure_lookup_table()
        vmap = {v: i for i, v in enumerate(self.bm.verts)}
        for vg_name, vlist in self.vg_verts.items():
            vg = obj.vertex_groups.new(name=vg_name)
            idxs = list({vmap[v] for v in vlist if v in vmap})
            if idxs:
                vg.add(idxs, 1.0, "REPLACE")

        self.bm.free()
        obj.parent = arm_obj
        mod = obj.modifiers.new(name="Armature", type="ARMATURE")
        mod.object = arm_obj
        mod.use_vertex_groups = True
        return obj


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def key_all(arm_obj, frame):
    for pb in arm_obj.pose.bones:
        pb.keyframe_insert(data_path="location", frame=frame)
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        pb.keyframe_insert(data_path="scale", frame=frame)


def set_rot(arm_obj, name, deg):
    pb = arm_obj.pose.bones.get(name)
    if pb:
        pb.rotation_euler = tuple(math.radians(a) for a in deg)


def set_loc(arm_obj, name, loc):
    pb = arm_obj.pose.bones.get(name)
    if pb:
        pb.location = loc


def set_scl(arm_obj, name, scl):
    pb = arm_obj.pose.bones.get(name)
    if pb:
        pb.scale = scl


def bake_actions_to_nla(arm_obj, actions):
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()
    while len(arm_obj.animation_data.nla_tracks) > 0:
        arm_obj.animation_data.nla_tracks.remove(arm_obj.animation_data.nla_tracks[0])

    for act in actions:
        act.use_fake_user = True
        tr = arm_obj.animation_data.nla_tracks.new()
        tr.name = act.name
        st = tr.strips.new(act.name, int(round(act.frame_range[0])), act)
        st.name = act.name
        tr.mute = False

    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    bpy.context.scene.frame_set(0)


def export_fbx(arm_obj, fbx_name):
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    for ch in arm_obj.children:
        if ch.type == "MESH":
            ch.hide_viewport = False
            ch.hide_render = False
            ch.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    fbx_blend = os.path.join(BLEND_EXPORT_DIR, fbx_name)
    fbx_unity = os.path.join(UNITY_EXPORT_DIR, fbx_name)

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
    print(f"SUCCESS: Exported {fbx_name} -> {fbx_unity}")


# ==============================================================================
# 1. ANIMATED CABIN DOOR (Witch_Hut_Door.fbx)
# ==============================================================================

def build_cabin_door():
    clear_scene()
    mats = [
        create_material("Door_DarkPlank_Mat",   (0.095, 0.064, 0.050), roughness=0.78),
        create_material("Door_CharredOak_Mat",  (0.048, 0.036, 0.038), roughness=0.84),
        create_material("Door_ForgedIron_Mat",  (0.110, 0.115, 0.135), metallic=0.86, roughness=0.40),
        create_material("Door_AgedBronze_Mat",  (0.640, 0.440, 0.175), metallic=0.88, roughness=0.32),
        create_material("Door_SkullBone_Mat",   (0.750, 0.700, 0.570), roughness=0.46),
        create_material(
            "Door_ArcaneSeal_Mat",
            (0.140, 0.980, 0.380),
            roughness=0.16,
            emission_color=(0.160, 1.000, 0.420),
            emission_strength=6.8,
        ),
        create_material(
            "Door_HexRune_Mat",
            (0.580, 0.200, 0.980),
            roughness=0.18,
            emission_color=(0.640, 0.220, 1.000),
            emission_strength=5.2,
        ),
    ]

    arm_data = bpy.data.armatures.new("Witch_Hut_Door_Armature_Data")
    arm_obj = bpy.data.objects.new("Witch_Hut_Door_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    b_root = eb.new("Door_Root")
    b_root.head = Vector((0, 0, 0))
    b_root.tail = Vector((0, -0.3, 0))

    # Hinge pivot at X=0, Z=0..2.45; door panel spans X in [0 .. -2.16] (so in Unity it spans +X across doorway!)
    b_hinge = eb.new("Door_Hinge")
    b_hinge.head = Vector((0, 0, 0.0))
    b_hinge.tail = Vector((0, 0, 1.25))
    b_hinge.parent = b_root

    b_knocker = eb.new("Door_Knocker")
    b_knocker.head = Vector((-1.10, -0.09, 1.38))
    b_knocker.tail = Vector((-1.10, -0.10, 1.16))
    b_knocker.parent = b_hinge

    bpy.ops.object.mode_set(mode="OBJECT")

    # Main Heavy Spiked Cabin Door Mesh
    door = SkinnedBuilder("Witch_Hut_Door_Panel", mats)
    door_w = 2.16
    door_h = 2.48
    plank_count = 6
    pw = door_w / plank_count

    for i in range(plank_count):
        cx = -(i + 0.5) * pw
        mat_i = 0 if i % 2 == 0 else 1
        door.add_box((cx, 0.0, door_h * 0.5), (pw * 0.96, 0.11, door_h), (0, 0, 0), mat_i, "Door_Hinge", smooth=False)

    # Heavy charred perimeter stiles & diagonal back Z-brace
    door.add_box((-door_w * 0.5, 0.06, 2.26), (door_w * 0.94, 0.06, 0.18), (0, 0, 0), 1, "Door_Hinge")
    door.add_box((-door_w * 0.5, 0.06, 0.24), (door_w * 0.94, 0.06, 0.18), (0, 0, 0), 1, "Door_Hinge")
    door.add_box((-door_w * 0.5, 0.06, 1.25), (door_w * 0.96, 0.055, 0.16), (0, -42, 0), 1, "Door_Hinge")

    # 3 Forged Iron Strap Hinges + Iron Pyramid Studs & Spike Bosses on Exterior (-Y)
    for bz in (0.42, 1.24, 2.06):
        door.add_box((-door_w * 0.46, -0.065, bz), (door_w * 0.88, 0.032, 0.11), (0, 0, 0), 2, "Door_Hinge")
        door.add_tapered((0.0, -0.02, bz - 0.09), (0.0, -0.02, bz + 0.09), 0.042, 0.042, 2, "Door_Hinge", 10)
        for rx in (-0.28, -0.78, -1.28, -1.78):
            door.add_tapered((rx, -0.075, bz), (rx, -0.145, bz), 0.032, 0.005, 2, "Door_Hinge", 6)

    # Heavy Bronze Latch Handle on outer edge (-X = -1.92)
    door.add_box((-1.92, -0.08, 1.16), (0.10, 0.04, 0.28), (0, 0, 0), 3, "Door_Hinge")
    door.add_tapered((-1.92, -0.09, 1.22), (-1.92, -0.18, 1.14), 0.022, 0.016, 3, "Door_Hinge", 8)

    # Coven Skull Mount + Swinging Heavy Bronze Knocker Ring (on Door_Knocker bone!)
    door.add_ellipsoid((-1.10, -0.095, 1.44), (0.11, 0.08, 0.12), 4, "Door_Hinge", 12, 10)
    door.add_box((-1.10, -0.090, 1.33), (0.11, 0.07, 0.08), (0, 0, 0), 4, "Door_Hinge")
    for sx in (-1, 1):
        door.add_ellipsoid((-1.10 + sx * 0.04, -0.16, 1.44), (0.022, 0.012, 0.022), 5, "Door_Hinge", 8, 6)

    for ri in range(12):
        a1 = (ri / 12.0) * math.tau
        a2 = ((ri + 1) / 12.0) * math.tau
        p1 = (-1.10 + math.cos(a1) * 0.13, -0.115, 1.24 + math.sin(a1) * 0.13)
        p2 = (-1.10 + math.cos(a2) * 0.13, -0.115, 1.24 + math.sin(a2) * 0.13)
        door.add_tapered(p1, p2, 0.022, 0.022, 3, "Door_Knocker", 8)

    door.finalize(arm_obj)

    # Separate Cursed Arcane Lock Seal Mesh (glows across closed door while Witch is alive!)
    seal = SkinnedBuilder("Door_ArcaneSeal", mats)
    # Glowing emerald ritual ring + crossing hex bars sealing the door
    for ri in range(16):
        a1 = (ri / 16.0) * math.tau
        a2 = ((ri + 1) / 16.0) * math.tau
        p1 = (-1.08 + math.cos(a1) * 0.62, -0.11, 1.28 + math.sin(a1) * 0.62)
        p2 = (-1.08 + math.cos(a2) * 0.62, -0.11, 1.28 + math.sin(a2) * 0.62)
        seal.add_tapered(p1, p2, 0.026, 0.026, 5, "Door_Hinge", 8)

    seal.add_box((-1.08, -0.115, 1.28), (1.58, 0.025, 0.055), (0, 28, 0), 5, "Door_Hinge")
    seal.add_box((-1.08, -0.115, 1.28), (1.58, 0.025, 0.055), (0, -28, 0), 6, "Door_Hinge")
    seal.finalize(arm_obj)

    # Animations (-96 deg around bone-local Y swings door INWARD into +Y inside the cabin; 0 deg seals doorway!)
    # Note: Door_Hinge points straight up (+Z world), so its bone-local Y axis is the vertical hinge pivot.
    arm_obj.animation_data_create()
    actions = []

    # 1. Door_Open_Idle (0..36 loop): resting wide open inside the cabin with subtle eerie creak
    act_open = bpy.data.actions.new("Door_Open_Idle")
    arm_obj.animation_data.action = act_open
    for f, ry in ((0, -96.0), (18, -93.0), (36, -96.0)):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Door_Hinge", (0, ry, 0))
        key_all(arm_obj, f)
    actions.append(act_open)

    # 2. Door_Slam_Close (0..32): ominous pull -> violent gust slams door shut + knocker bounces on impact!
    act_slam = bpy.data.actions.new("Door_Slam_Close")
    arm_obj.animation_data.action = act_slam
    for f, ry, krx in (
        (0,  -96.0,   0.0),
        (8,  -80.0,  10.0),
        (15, -26.0,  26.0),
        (19,   3.0, -46.0),
        (23,  -2.4,  10.0),
        (27,   0.8, -16.0),
        (32,   0.0,   0.0),
    ):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Door_Hinge", (0, ry, 0))
        set_rot(arm_obj, "Door_Knocker", (krx, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_slam)

    # 3. Door_Locked_Idle (0..32 loop): sealed shut with subtle dark-magic vibration
    act_locked = bpy.data.actions.new("Door_Locked_Idle")
    arm_obj.animation_data.action = act_locked
    for f, ry in ((0, 0.0), (16, -0.4), (32, 0.0)):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Door_Hinge", (0, ry, 0))
        key_all(arm_obj, f)
    actions.append(act_locked)

    # 4. Door_Unlock_Open (0..34): seal breaks when Witch dies -> door creaks & swings wide open!
    act_unlock = bpy.data.actions.new("Door_Unlock_Open")
    arm_obj.animation_data.action = act_unlock
    for f, ry, krx in (
        (0,    0.0,   0.0),
        (8,  -14.0, -10.0),
        (20, -64.0, -16.0),
        (29, -99.0,   6.0),
        (34, -96.0,   0.0),
    ):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Door_Hinge", (0, ry, 0))
        set_rot(arm_obj, "Door_Knocker", (krx, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_unlock)

    bake_actions_to_nla(arm_obj, actions)
    bpy.ops.wm.save_as_mainfile(filepath=DOOR_BLEND_OUT)
    export_fbx(arm_obj, "Witch_Hut_Door.fbx")


# ==============================================================================
# 2. SUPERNATURAL WIND GUST VORTEX (Witch_Wind_Gust.fbx)
# ==============================================================================

def build_wind_gust():
    clear_scene()
    mats = [
        create_material(
            "Wind_SpectralGale_Mat",
            (0.42, 0.96, 0.78),
            roughness=0.18,
            emission_color=(0.32, 0.95, 0.72),
            emission_strength=3.6,
            alpha=0.55,
        ),
        create_material(
            "Wind_EmeraldStreak_Mat",
            (0.14, 1.00, 0.44),
            roughness=0.14,
            emission_color=(0.18, 1.00, 0.48),
            emission_strength=5.8,
            alpha=0.78,
        ),
        create_material(
            "Wind_HexWisp_Mat",
            (0.62, 0.28, 1.00),
            roughness=0.20,
            emission_color=(0.66, 0.30, 1.00),
            emission_strength=4.4,
            alpha=0.72,
        ),
    ]

    arm_data = bpy.data.armatures.new("Witch_Wind_Gust_Armature_Data")
    arm_obj = bpy.data.objects.new("Witch_Wind_Gust_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def mb(name, h, t, parent=None):
        b = eb.new(name)
        b.head = Vector(h)
        b.tail = Vector(t)
        if parent:
            b.parent = parent
        return b

    # Gust shoots along -Y (+Z forward in Unity), centered at chest/doorway height Z = 1.25m
    b_root = mb("Wind_Root", (0, 0, 0), (0, -0.4, 0))
    mb("Funnel_Core", (0, 0.2, 1.25), (0, -2.8, 1.25), b_root)
    mb("Helix_Outer_A", (0, 0.0, 1.25), (0, -3.2, 1.25), b_root)
    mb("Helix_Outer_B", (0, 0.0, 1.25), (0, -3.2, 1.25), b_root)
    mb("ShockRing_1", (0, -0.4, 1.25), (0, -0.9, 1.25), b_root)
    mb("ShockRing_2", (0, -1.2, 1.25), (0, -1.7, 1.25), b_root)
    mb("GaleBlades", (0, -0.8, 1.25), (0, -1.6, 1.25), b_root)

    bpy.ops.object.mode_set(mode="OBJECT")

    wind = SkinnedBuilder("Witch_Wind_Vortex", mats)

    # 1) Twisting Triple Helical Gale Streams along Funnel_Core (-Y axis) — ultra-smooth 36-step curves!
    for strand in range(3):
        base_ang = strand * (math.tau / 3.0)
        pts = []
        rads = []
        steps = 36
        for i in range(steps):
            u = i / (steps - 1)
            y = 0.35 - u * 3.8
            radius = 0.28 + u * 1.18
            ang = base_ang + u * math.tau * 1.85
            pts.append((math.cos(ang) * radius, y, 1.25 + math.sin(ang) * radius * 0.85))
            w = math.sin(u * math.pi)
            rads.append((0.115 * w + 0.014, 0.026 * w + 0.006))
        wind.add_swept_ribbon(pts, rads, 0, "Funnel_Core", segs=10)

    # 2) Outer Counter-Spiraling Emerald & Hex-Violet Wind Ribbons (36-step smooth curves!)
    for bone_n, dir_sign, mat_i in (("Helix_Outer_A", 1.0, 1), ("Helix_Outer_B", -1.0, 2)):
        for arm_i in range(2):
            a0 = arm_i * math.pi
            pts = []
            rads = []
            steps = 34
            for i in range(steps):
                u = i / (steps - 1)
                y = 0.1 - u * 4.2
                rad = 0.45 + u * 1.48
                ang = a0 + dir_sign * u * math.tau * 1.45
                pts.append((math.cos(ang) * rad, y, 1.25 + math.sin(ang) * rad * 0.82))
                w = math.sin(u * math.pi)
                rads.append((0.135 * w + 0.012, 0.024 * w + 0.006))
            wind.add_swept_ribbon(pts, rads, mat_i, bone_n, segs=10)

    # 3) Expanding Aerodynamic Shockwave Rings (smooth 36-segment circles!)
    for r_bone, base_y, rad, mat_i in (("ShockRing_1", -0.5, 0.92, 1), ("ShockRing_2", -1.35, 1.28, 0)):
        ring_pts = []
        ring_rads = []
        for s in range(37):
            ang = (s / 36.0) * math.tau
            ring_pts.append((math.cos(ang) * rad, base_y + math.sin(ang * 2) * 0.10, 1.25 + math.sin(ang) * rad * 0.84))
            ring_rads.append((0.068, 0.022))
        wind.add_swept_ribbon(ring_pts, ring_rads, mat_i, r_bone, segs=10)

    # 4) Razor Crescent Gale Blades sweeping forward!
    for b_i in range(4):
        base_a = b_i * (math.tau / 4.0) + 0.4
        c_pts = []
        c_rads = []
        for k in range(19):
            u = k / 18.0
            ang = base_a + (u - 0.5) * 1.45
            rad = 1.05 + math.sin(u * math.pi) * 0.35
            y = -0.85 - math.sin(u * math.pi) * 0.65
            c_pts.append((math.cos(ang) * rad, y, 1.25 + math.sin(u * math.pi) * 0.12 + math.sin(ang) * rad * 0.85))
            w = math.sin(u * math.pi)
            c_rads.append((0.16 * w + 0.012, 0.020 * w + 0.005))
        wind.add_swept_ribbon(c_pts, c_rads, 1 if b_i % 2 == 0 else 0, "GaleBlades", segs=10)

    wind.finalize(arm_obj)

    # Baked NLA Animation: Wind_Blast_Surge (0..40) — readable corkscrew burst surging 7.2m forward!
    arm_obj.animation_data_create()
    act_surge = bpy.data.actions.new("Wind_Blast_Surge")
    arm_obj.animation_data.action = act_surge
    surge_keys = [
        (0,   0.0,   0,    (0.24, 0.24, 0.24),  0.0,  0.0, (0.30, 0.30, 0.30)),
        (8,  -1.1,  180,   (1.05, 1.00, 1.05), -0.8, -1.2, (1.00, 1.00, 1.00)),
        (20, -3.4,  480,   (1.28, 1.28, 1.22), -2.7, -3.6, (1.32, 1.32, 1.26)),
        (32, -5.8,  760,   (1.48, 1.36, 1.44), -5.0, -6.0, (1.55, 1.55, 1.46)),
        (40, -7.4,  940,   (0.04, 0.04, 0.04), -6.4, -7.5, (0.04, 0.04, 0.04)),
    ]
    for f, fy, ry, fscl, r1y, r2y, rscl in surge_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Funnel_Core", (0, fy, 0))
        set_rot(arm_obj, "Funnel_Core", (0, ry, 0))
        set_scl(arm_obj, "Funnel_Core", fscl)

        set_loc(arm_obj, "Helix_Outer_A", (0, fy * 1.05, 0))
        set_rot(arm_obj, "Helix_Outer_A", (0, ry * 1.15, 0))
        set_scl(arm_obj, "Helix_Outer_A", fscl)

        set_loc(arm_obj, "Helix_Outer_B", (0, fy * 0.95, 0))
        set_rot(arm_obj, "Helix_Outer_B", (0, -ry * 0.95, 0))
        set_scl(arm_obj, "Helix_Outer_B", fscl)

        set_loc(arm_obj, "ShockRing_1", (0, r1y, 0))
        set_scl(arm_obj, "ShockRing_1", rscl)
        set_loc(arm_obj, "ShockRing_2", (0, r2y, 0))
        set_scl(arm_obj, "ShockRing_2", rscl)

        set_loc(arm_obj, "GaleBlades", (0, fy * 1.12, 0))
        set_rot(arm_obj, "GaleBlades", (0, ry * 1.3, 0))
        set_scl(arm_obj, "GaleBlades", rscl)
        key_all(arm_obj, f)

    bake_actions_to_nla(arm_obj, [act_surge])
    bpy.ops.wm.save_as_mainfile(filepath=WIND_BLEND_OUT)
    export_fbx(arm_obj, "Witch_Wind_Gust.fbx")


# ==============================================================================
# 3. MYSTERIOUS WITCH APPARITION SMOKE (Witch_Mysterious_Smoke.fbx)
# ==============================================================================

def build_mysterious_smoke():
    clear_scene()
    # Sleek translucent layered mist & swirling occult ribbons (NO clunky opaque sphere boulders!)
    mats = [
        create_material(
            "Smoke_AbyssalCloud_Mat",
            (0.035, 0.030, 0.055),
            roughness=0.88,
            emission_color=(0.04, 0.03, 0.08),
            emission_strength=0.4,
            alpha=0.52,
        ),
        create_material(
            "Smoke_CovenPlumMist_Mat",
            (0.160, 0.048, 0.220),
            roughness=0.72,
            emission_color=(0.24, 0.06, 0.36),
            emission_strength=1.1,
            alpha=0.46,
        ),
        create_material(
            "Smoke_EmeraldOccult_Mat",
            (0.14, 0.98, 0.42),
            roughness=0.20,
            emission_color=(0.16, 1.00, 0.46),
            emission_strength=4.6,
            alpha=0.78,
        ),
        create_material(
            "Smoke_VioletWisp_Mat",
            (0.56, 0.20, 0.98),
            roughness=0.22,
            emission_color=(0.64, 0.24, 1.00),
            emission_strength=3.8,
            alpha=0.72,
        ),
    ]

    arm_data = bpy.data.armatures.new("Witch_Mysterious_Smoke_Armature_Data")
    arm_obj = bpy.data.objects.new("Witch_Mysterious_Smoke_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def mb(name, h, t, parent=None):
        b = eb.new(name)
        b.head = Vector(h)
        b.tail = Vector(t)
        if parent:
            b.parent = parent
        return b

    b_root = mb("Smoke_Root", (0, 0, 0), (0, -0.3, 0))
    mb("Smoke_GroundVortex", (0, 0, 0.04), (0, 0, 0.35), b_root)
    mb("Smoke_Swirl_Low",    (0, 0, 0.20), (0, 0, 0.95), b_root)
    mb("Smoke_Swirl_Mid",    (0, 0, 0.95), (0, 0, 1.75), b_root)
    mb("Smoke_Swirl_High",   (0, 0, 1.75), (0, 0, 2.55), b_root)
    mb("Smoke_OccultSigil",  (0, 0, 0.06), (0, 0, 0.55), b_root)
    mb("Smoke_Veil_L",       (0.18, -0.22, 0.85), (0.85, -0.32, 1.75), b_root)
    mb("Smoke_Veil_R",       (-0.18, -0.22, 0.85), (-0.85, -0.32, 1.75), b_root)

    bpy.ops.object.mode_set(mode="OBJECT")

    smoke = SkinnedBuilder("Witch_Mysterious_Smoke_Mesh", mats)

    # 1) Ground-hugging swirling mist rings & creeping fog tendrils (flat aerodynamic ribbons, not boulders!)
    for layer_i, (r_base, z_base, mat_i) in enumerate(((0.85, 0.08, 0), (1.18, 0.14, 1), (0.62, 0.20, 2))):
        ring_pts = []
        ring_rads = []
        steps = 36
        for i in range(steps + 1):
            u = i / steps
            ang = u * math.tau
            rad = r_base + math.sin(ang * 3.0 + layer_i) * 0.14
            ring_pts.append((math.cos(ang) * rad, math.sin(ang) * rad, z_base + math.sin(ang * 4.0) * 0.03))
            w = 0.065 if layer_i < 2 else 0.025
            ring_rads.append((w * 2.2, w * 0.45))
        smoke.add_swept_ribbon(ring_pts, ring_rads, mat_i, "Smoke_GroundVortex", segs=8)

    # 2) Rising Triple-Helix Swirling Smoke Plumes (Low -> Mid -> High)
    def add_smoke_helix(bone_name, z0, z1, r0, r1, turns, mat_a, mat_b, ribbon_w):
        for arm_i in range(3):
            a0 = arm_i * (math.tau / 3.0)
            pts = []
            rads = []
            steps = 28
            for i in range(steps):
                u = i / (steps - 1)
                ang = a0 + u * math.tau * turns
                rad = r0 + (r1 - r0) * u + math.sin(u * math.pi * 2.0) * 0.10
                z = z0 + (z1 - z0) * u
                pts.append((math.cos(ang) * rad, math.sin(ang) * rad, z))
                taper = math.sin(u * math.pi)
                rads.append((ribbon_w * (0.35 + 0.95 * taper), ribbon_w * (0.12 + 0.24 * taper)))
            smoke.add_swept_ribbon(pts, rads, mat_a if arm_i % 2 == 0 else mat_b, bone_name, segs=10)

            # Fine glowing occult wisp running right alongside the smoke plume
            w_pts = []
            w_rads = []
            for i in range(24):
                u = i / 23.0
                ang = a0 + 0.35 + u * math.tau * turns
                rad = (r0 + (r1 - r0) * u) * 0.92
                z = z0 + (z1 - z0) * u + 0.05
                w_pts.append((math.cos(ang) * rad, math.sin(ang) * rad, z))
                taper = math.sin(u * math.pi)
                w_rads.append((0.028 * taper + 0.004, 0.012 * taper + 0.003))
            smoke.add_swept_ribbon(w_pts, w_rads, 2 if arm_i == 0 else 3, bone_name, segs=6)

    add_smoke_helix("Smoke_Swirl_Low",  0.12, 1.05, 1.12, 0.88, 0.85, 0, 1, 0.17)
    add_smoke_helix("Smoke_Swirl_Mid",  0.85, 1.85, 0.92, 0.72, 0.95, 1, 0, 0.15)
    add_smoke_helix("Smoke_Swirl_High", 1.65, 2.75, 0.74, 0.42, 1.05, 0, 1, 0.12)

    # 3) Graceful Parting Front Mist Veils (swept S-curve curtains that draw apart to reveal the Witch!)
    for bone_n, sx in (("Smoke_Veil_L", 1.0), ("Smoke_Veil_R", -1.0)):
        for layer_k, (mat_i, w_mul, y_off) in enumerate(((0, 1.0, -0.26), (1, 0.82, -0.36))):
            pts = []
            rads = []
            for i in range(22):
                u = i / 21.0
                x = sx * (0.08 + math.sin(u * math.pi * 0.85) * 0.48 + u * 0.22)
                y = y_off - math.sin(u * math.pi) * 0.20
                z = 0.10 + u * 2.25
                pts.append((x, y, z))
                taper = math.sin(u * math.pi)
                rads.append((0.20 * w_mul * (0.25 + 0.85 * taper), 0.045 * w_mul))
            smoke.add_swept_ribbon(pts, rads, mat_i, bone_n, segs=10)

        # Glowing emerald/violet edge ribbon on the parting smoke veil
        g_pts = []
        g_rads = []
        for i in range(20):
            u = i / 19.0
            x = sx * (0.05 + math.sin(u * math.pi * 0.85) * 0.44 + u * 0.20)
            y = -0.44 - math.sin(u * math.pi) * 0.18
            z = 0.15 + u * 2.15
            g_pts.append((x, y, z))
            taper = math.sin(u * math.pi)
            g_rads.append((0.024 * taper + 0.004, 0.014 * taper + 0.003))
        smoke.add_swept_ribbon(g_pts, g_rads, 2 if sx > 0 else 3, bone_n, segs=6)

    # 4) Ground Occult Summoning Sigil Ring + Floating Mystic Sparks
    sigil_pts = []
    sigil_rads = []
    for i in range(37):
        ang = (i / 36.0) * math.tau
        sigil_pts.append((math.cos(ang) * 0.88, math.sin(ang) * 0.88, 0.05))
        sigil_rads.append((0.032, 0.012))
    smoke.add_swept_ribbon(sigil_pts, sigil_rads, 2, "Smoke_OccultSigil", segs=6)

    for e_i in range(10):
        ang = (e_i / 10.0) * math.tau
        rad = 0.68 + (e_i % 2) * 0.18
        smoke.add_ellipsoid(
            (math.cos(ang) * rad, math.sin(ang) * rad, 0.35 + (e_i % 4) * 0.42),
            (0.024, 0.024, 0.055),
            2 if e_i % 2 == 0 else 3,
            "Smoke_OccultSigil",
            segs=8, rings=6
        )

    smoke.finalize(arm_obj)

    # Baked NLA Animation: Smoke_Apparition_Burst (0..86 frames = ~3.6 seconds of smooth swirling reveal!)
    #  0..24: Ground vortex & sigil flare open, smoke spirals rise rapidly into a tall swirling column
    # 24..50: Vortex spins steadily while Witch materializes inside
    # 50..86: Front mist veils gracefully sweep outward left & right and spiral plumes dissipate upward
    arm_obj.animation_data_create()
    act_smoke = bpy.data.actions.new("Smoke_Apparition_Burst")
    arm_obj.animation_data.action = act_smoke
    smoke_keys = [
        (0,  (0.12, 0.12, 0.12), (0.10, 0.10, 0.05),   0,   0.00,  0,  (0.10, 0.10, 0.10)),
        (18, (1.12, 1.12, 1.00), (1.02, 1.02, 0.98), 140,   0.00,  0,  (1.05, 1.05, 1.00)),
        (36, (1.24, 1.24, 1.08), (1.12, 1.12, 1.06), 310,   0.28, 16,  (1.12, 1.12, 1.10)),
        (54, (1.36, 1.36, 0.85), (1.18, 1.18, 0.95), 490,   0.85, 42,  (0.95, 0.95, 0.95)),
        (72, (1.58, 1.58, 0.35), (1.25, 1.25, 0.45), 670,   1.42, 68,  (0.45, 0.45, 0.45)),
        (86, (1.75, 1.75, 0.02), (0.04, 0.04, 0.02), 820,   1.75, 82,  (0.02, 0.02, 0.02)),
    ]
    for f, bscl, pscl, rz, part_x, part_rz, cscl in smoke_keys:
        reset_pose(arm_obj)
        set_scl(arm_obj, "Smoke_GroundVortex", bscl)
        set_rot(arm_obj, "Smoke_GroundVortex", (0, 0, rz * 0.75))

        set_scl(arm_obj, "Smoke_Swirl_Low", pscl)
        set_rot(arm_obj, "Smoke_Swirl_Low", (0, 0, -rz * 0.95))

        set_scl(arm_obj, "Smoke_Swirl_Mid", pscl)
        set_rot(arm_obj, "Smoke_Swirl_Mid", (0, 0, rz * 1.10))

        set_scl(arm_obj, "Smoke_Swirl_High", pscl)
        set_rot(arm_obj, "Smoke_Swirl_High", (0, 0, -rz * 1.25))

        set_scl(arm_obj, "Smoke_OccultSigil", cscl)
        set_rot(arm_obj, "Smoke_OccultSigil", (0, 0, rz * 0.6))

        set_loc(arm_obj, "Smoke_Veil_L", (part_x, 0.12 * part_x, 0))
        set_rot(arm_obj, "Smoke_Veil_L", (0, 0, -part_rz))
        set_scl(arm_obj, "Smoke_Veil_L", pscl)

        set_loc(arm_obj, "Smoke_Veil_R", (-part_x, 0.12 * part_x, 0))
        set_rot(arm_obj, "Smoke_Veil_R", (0, 0, part_rz))
        set_scl(arm_obj, "Smoke_Veil_R", pscl)
        key_all(arm_obj, f)

    bake_actions_to_nla(arm_obj, [act_smoke])
    bpy.ops.wm.save_as_mainfile(filepath=SMOKE_BLEND_OUT)
    export_fbx(arm_obj, "Witch_Mysterious_Smoke.fbx")


# ==============================================================================
# 4. VISUAL VERIFICATION RENDER (Witch_Ambush_VFX_Showcase.png)
# ==============================================================================

def render_ambush_showcase():
    clear_scene()
    scene = bpy.context.scene

    def load_armature_scene(blend_path, action_name):
        with bpy.data.libraries.load(blend_path, link=False) as (d_from, d_to):
            d_to.objects = list(d_from.objects)
            d_to.actions = list(d_from.actions)
        arm = None
        for o in d_to.objects:
            if o is not None:
                scene.collection.objects.link(o)
                if o.type == "ARMATURE":
                    arm = o
        if arm and arm.animation_data:
            for tr in arm.animation_data.nla_tracks:
                tr.mute = True
            act = bpy.data.actions.get(action_name)
            if act:
                arm.animation_data.action = act
        return arm

    # 1) Left: Animated Spiked Cabin Door sealed with glowing Emerald/Violet Arcane Lock!
    door_arm = load_armature_scene(DOOR_BLEND_OUT, "Door_Locked_Idle")
    if door_arm:
        door_arm.location = (-0.65, 0.55, 0.0)

    # 2) Center: Witch materializing out of Mysterious Swirling Mist Ribbons in front of the closed door!
    smoke_arm = load_armature_scene(SMOKE_BLEND_OUT, "Smoke_Apparition_Burst")
    if smoke_arm:
        smoke_arm.location = (-1.65, -0.45, 0.0)
        act_s = smoke_arm.animation_data.action
        if act_s:
            smoke_arm.animation_data.action = None
            tr = smoke_arm.animation_data.nla_tracks.new()
            tr.strips.new("SmokeShowcase", -20, act_s) # evaluates frame 44 of Smoke_Apparition_Burst!
            tr.mute = False

    if os.path.exists(WITCH_BLEND_PATH):
        witch_arm = load_armature_scene(WITCH_BLEND_PATH, "Witch_Appear_FromSmoke")
        if witch_arm:
            witch_arm.location = (-1.65, -0.45, 0.0)
            for ch in witch_arm.children:
                vis = ch.name in ("Witch_Body", "Witch_Eyes_Intact", "Witch_Mantle_Intact", "Witch_Hat_Worn")
                ch.hide_render = not vis
                ch.hide_viewport = not vis

    # 3) Right: Supernatural Emerald Wind Vortex surging forward!
    wind_arm = load_armature_scene(WIND_BLEND_OUT, "Wind_Blast_Surge")
    if wind_arm:
        wind_arm.location = (1.55, 1.85, 0.0)
        wind_arm.rotation_euler = (0, 0, math.radians(-14))
        act_w = wind_arm.animation_data.action
        if act_w:
            wind_arm.animation_data.action = None
            tr = wind_arm.animation_data.nla_tracks.new()
            st = tr.strips.new("SurgeShowcase", 6, act_w)
            tr.mute = False

    scene.frame_set(24)

    # Studio floor
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=5.0, radius2=5.0, depth=0.08)
    m = bpy.data.meshes.new("Floor_M")
    bm.to_mesh(m)
    bm.free()
    fl = bpy.data.objects.new("Floor", m)
    fl.location = (0, 0, -0.04)
    fl.data.materials.append(create_material("FloorMat", (0.11, 0.11, 0.14), metallic=0.12, roughness=0.52))
    scene.collection.objects.link(fl)

    def add_light(name, ltype, loc, energy, color):
        ld = bpy.data.lights.new(name, type=ltype)
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        scene.collection.objects.link(lo)

    add_light("Key", "POINT", (-1.5, -4.5, 3.8), 520.0, (1.0, 0.95, 0.88))
    add_light("Fill", "POINT", (2.8, -3.6, 2.8), 320.0, (0.72, 0.85, 1.0))
    add_light("EmeraldBack", "POINT", (-1.5, 2.2, 2.8), 360.0, (0.18, 1.0, 0.48))

    world = bpy.data.worlds.new("AmbushWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.08, 0.08, 0.11, 1.0)
    scene.world = world

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 40.0
    cam = bpy.data.objects.new("Cam", cam_d)
    cam.location = (-0.15, -5.85, 1.85)
    cam.rotation_euler = (Vector((-0.15, 0.0, 1.22)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam)
    scene.camera = cam

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 28
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.filepath = os.path.join(RENDER_DIR, "Witch_Ambush_VFX_Showcase.png")
    bpy.ops.render.render(write_still=True)
    print(f"Rendered ambush showcase -> {scene.render.filepath}")


def main():
    build_cabin_door()
    build_wind_gust()
    build_mysterious_smoke()
    render_ambush_showcase()


if __name__ == "__main__":
    main()
