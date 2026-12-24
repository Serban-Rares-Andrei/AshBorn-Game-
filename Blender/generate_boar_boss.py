#!/usr/bin/env python3
"""
generate_boar_boss.py
=====================
Generates a colossal, visually distinct Abyssal Stormtusk Monarch Boar Boss in Blender:
  - Faces -Y in Blender (matching Boar.blend -> +Z forward in Unity FBX export).
  - Completely distinct silhouette from small Dreadfang Boars:
      * ~2.9m tall hulking shoulder hump & armored bison-like torso
      * Segmented obsidian/basalt dorsal carapace & jagged spine crest
      * Temple war-horns, bronze nose-ring + hanging steel chains
      * Quadruple asymmetric battle tusks + embedded broken hunter greatswords
  - Progressive 4-Stage Battle Damage (separate skinned child meshes on same rig):
      * Boar_Boss_Body
      * Boar_Boss_Eyes_Intact               (hidden at <= 25% HP -> BLINDED!)
      * Boar_Boss_Tusk_Right_Intact         (hidden at <= 45% HP -> SNAPPED TUSK!)
      * Boar_Boss_ShoulderPlate_L_Intact    (hidden at <= 75% HP -> SHATTERED ARMOR!)
      * Boar_Boss_Stage1_ArmorBroken        (shown <= 75% HP)
      * Boar_Boss_Stage2_SkullAndTuskBroken (shown <= 45% HP)
      * Boar_Boss_Stage3_BlindedNoEyes      (shown <= 25% HP: hollow gouged sockets, scars, blood streams!)
  - Saves Blender/Boar_Boss.blend and exports Boar_Boss.fbx to Blender/Exports/ & Assets/SoloLeveling/Models/Exports/.
"""

import math
import os
import shutil
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
BLEND_OUT = os.path.join(SCRIPT_DIR, "Boar_Boss.blend")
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


def create_material(name, base_color, metallic=0.0, roughness=0.82, emission_color=None, emission_strength=0.0):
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


class MeshPartBuilder:
    """Helper to accumulate bmesh geometry per skinned mesh object with exact bone vertex groups."""

    def __init__(self, name, materials):
        self.name = name
        self.materials = materials
        self.bm = bmesh.new()
        self.vg_verts = {}

    def _record(self, verts, mat_index, vg_name):
        vert_set = set(verts)
        for f in self.bm.faces:
            if all(v in vert_set for v in f.verts):
                f.material_index = mat_index
                f.smooth = True
        if vg_name:
            self.vg_verts.setdefault(vg_name, []).extend(verts)

    def add_ellipsoid(self, center, radii, mat_index, vg_name, segments=14, rings=10, rot_deg=(0.0, 0.0, 0.0), noise_amp=0.0):
        ret = bmesh.ops.create_uvsphere(self.bm, u_segments=segments, v_segments=rings, radius=1.0)
        verts = ret["verts"]
        rot = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        scl = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
        trn = Matrix.Translation(Vector(center))
        xf = trn @ rot @ scl
        for v in verts:
            p = xf @ v.co
            if noise_amp > 0.0:
                n = math.sin(p.x * 7.3 + p.y * 5.1) * math.cos(p.z * 6.7)
                p += (p - Vector(center)).normalized() * (n * noise_amp)
            v.co = p
        self._record(verts, mat_index, vg_name)
        return verts

    def add_tapered(self, p0, p1, r0, r1, mat_index, vg_name, segments=10):
        v0, v1 = Vector(p0), Vector(p1)
        d = v1 - v0
        length = d.length
        if length < 1e-4:
            return []
        ret = bmesh.ops.create_cone(
            self.bm, cap_ends=True, cap_tris=False, segments=segments, radius1=r0, radius2=r1, depth=length
        )
        verts = ret["verts"]
        mid = (v0 + v1) * 0.5
        quat = Vector((0.0, 0.0, 1.0)).rotation_difference(d.normalized())
        xf = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
        for v in verts:
            v.co = xf @ v.co
        self._record(verts, mat_index, vg_name)
        return verts

    def add_curved_horn(self, pts, radii, mat_index, vg_name, segments=10):
        """Sweeps a multi-segment curved tusk/horn along 3D points."""
        all_verts = []
        rings = []
        for idx, (pt, rad) in enumerate(zip(pts, radii)):
            p = Vector(pt)
            if idx < len(pts) - 1:
                tangent = (Vector(pts[idx + 1]) - p).normalized()
            else:
                tangent = (p - Vector(pts[idx - 1])).normalized()
            up_ref = Vector((1.0, 0.0, 0.0)) if abs(tangent.x) < 0.85 else Vector((0.0, 0.0, 1.0))
            side = tangent.cross(up_ref).normalized()
            binorm = tangent.cross(side).normalized()

            ring = []
            for s in range(segments):
                ang = (s / segments) * math.pi * 2.0
                offset = (side * math.cos(ang) + binorm * math.sin(ang)) * rad
                v = self.bm.verts.new(p + offset)
                ring.append(v)
                all_verts.append(v)
            rings.append(ring)

        for r_i in range(len(rings) - 1):
            rA, rB = rings[r_i], rings[r_i + 1]
            for s in range(segments):
                s2 = (s + 1) % segments
                f = self.bm.faces.new((rA[s], rA[s2], rB[s2], rB[s]))
                f.material_index = mat_index
                f.smooth = True

        # Cap start & tip
        f_start = self.bm.faces.new(list(reversed(rings[0])))
        f_start.material_index = mat_index
        f_tip = self.bm.faces.new(rings[-1])
        f_tip.material_index = mat_index

        if vg_name:
            self.vg_verts.setdefault(vg_name, []).extend(all_verts)
        return all_verts

    def add_box_plate(self, center, size_xyz, rot_deg, mat_index, vg_name, bevel_scale=0.82):
        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = ret["verts"]
        rot = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        scl = Matrix.Diagonal((size_xyz[0], size_xyz[1], size_xyz[2], 1.0))
        trn = Matrix.Translation(Vector(center))
        xf = trn @ rot @ scl
        for v in verts:
            # Slight armor taper on top face
            if v.co.z > 0:
                v.co.x *= bevel_scale
                v.co.y *= bevel_scale
            v.co = xf @ v.co
        self._record(verts, mat_index, vg_name)
        return verts

    def finalize(self, arm_obj):
        # Rotate 180 deg around Z so -Y is forward (matching Boar.blend -> +Z in Unity)
        bmesh.ops.transform(self.bm, matrix=Matrix.Rotation(math.pi, 4, "Z"), verts=self.bm.verts)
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
            vg.add([vmap[v] for v in vlist], 1.0, "REPLACE")

        self.bm.free()

        obj.parent = arm_obj
        mod = obj.modifiers.new(name="Armature", type="ARMATURE")
        mod.object = arm_obj
        mod.use_vertex_groups = True
        return obj


def build_armature():
    arm_data = bpy.data.armatures.new("Boar_Boss_Armature_Data")
    arm_obj = bpy.data.objects.new("Boar_Boss_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def make_bone(name, head, tail, parent=None, connected=False):
        b = eb.new(name)
        # Negate X & Y (= 180 deg Z rotation) so -Y is forward matching Boar.blend
        b.head = Vector((-head[0], -head[1], head[2]))
        b.tail = Vector((-tail[0], -tail[1], tail[2]))
        if parent is not None:
            b.parent = parent
            b.use_connect = connected
        return b

    b_root = make_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.35, 0.0))
    b_pelvis = make_bone("Pelvis", (0.0, -0.95, 1.32), (0.0, -0.30, 1.48), b_root)

    b_t1 = make_bone("Tail_1", (0.0, -1.65, 1.35), (0.0, -2.05, 1.18), b_pelvis)
    b_t2 = make_bone("Tail_2", (0.0, -2.05, 1.18), (0.0, -2.35, 0.96), b_t1, True)
    make_bone("Tail_3", (0.0, -2.35, 0.96), (0.0, -2.55, 0.80), b_t2, True)

    b_spine = make_bone("Spine", (0.0, -0.30, 1.48), (0.0, 0.42, 1.82), b_pelvis, True)
    b_chest = make_bone("Chest", (0.0, 0.42, 1.82), (0.0, 1.10, 1.92), b_spine, True)
    b_neck = make_bone("Neck", (0.0, 1.10, 1.92), (0.0, 1.55, 1.72), b_chest, True)
    b_head = make_bone("Head", (0.0, 1.55, 1.72), (0.0, 2.38, 1.35), b_neck, True)
    make_bone("Jaw", (0.0, 1.72, 1.34), (0.0, 2.28, 1.16), b_head)

    for side, sx in (("L", -1.0), ("R", 1.0)):
        make_bone(f"Ear_{side}", (sx * 0.42, 1.55, 1.95), (sx * 0.72, 1.40, 2.22), b_head)

        # Heavy Front Pillar Legs
        b_fl1 = make_bone(f"UpperLeg_F{side}", (sx * 0.68, 0.86, 1.42), (sx * 0.70, 0.84, 0.74), b_chest)
        b_fl2 = make_bone(f"LowerLeg_F{side}", (sx * 0.70, 0.84, 0.74), (sx * 0.70, 0.92, 0.16), b_fl1, True)
        make_bone(f"Hoof_F{side}", (sx * 0.70, 0.92, 0.16), (sx * 0.70, 1.14, 0.02), b_fl2, True)

        # Muscular Hind Legs
        b_bl1 = make_bone(f"UpperLeg_B{side}", (sx * 0.54, -1.05, 1.32), (sx * 0.56, -1.25, 0.68), b_pelvis)
        b_bl2 = make_bone(f"LowerLeg_B{side}", (sx * 0.56, -1.25, 0.68), (sx * 0.56, -1.08, 0.16), b_bl1, True)
        make_bone(f"Hoof_B{side}", (sx * 0.56, -1.08, 0.16), (sx * 0.56, -0.88, 0.02), b_bl2, True)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def build_all_boss_meshes(arm_obj):
    # Materials 0..9
    m_hide = create_material("Boss_AbyssalHide_Mat", (0.06, 0.06, 0.08), roughness=0.86)
    m_plate = create_material("Boss_ObsidianCarapace_Mat", (0.12, 0.13, 0.18), metallic=0.45, roughness=0.40)
    m_ivory = create_material("Boss_AncientIvory_Mat", (0.72, 0.64, 0.48), roughness=0.38)
    m_bronze = create_material("Boss_TuskBandBronze_Mat", (0.68, 0.46, 0.16), metallic=0.88, roughness=0.32)
    m_steel = create_material("Boss_ChainIron_Mat", (0.36, 0.39, 0.46), metallic=0.92, roughness=0.28)
    m_eye = create_material("Boss_EyeMolten_Mat", (1.0, 0.18, 0.04), roughness=0.18, emission_color=(1.0, 0.16, 0.03), emission_strength=6.5)
    m_crack = create_material("Boss_StormCrackGlow_Mat", (0.95, 0.18, 0.58), roughness=0.20, emission_color=(0.95, 0.16, 0.55), emission_strength=7.5)
    m_blood = create_material("Boss_BloodFresh_Mat", (0.42, 0.018, 0.02), metallic=0.04, roughness=0.15)
    m_flesh = create_material("Boss_RawFlesh_Mat", (0.14, 0.018, 0.022), roughness=0.52)
    m_scar = create_material("Boss_ScarTissue_Mat", (0.34, 0.16, 0.18), roughness=0.62)

    mats = [m_hide, m_plate, m_ivory, m_bronze, m_steel, m_eye, m_crack, m_blood, m_flesh, m_scar]

    # =====================================================================
    # 1. MAIN BODY (Boar_Boss_Body)
    # =====================================================================
    body = MeshPartBuilder("Boar_Boss_Body", mats)

    # Hulking Pelvis & Muscular Hindquarters
    body.add_ellipsoid((0.0, -0.95, 1.38), (0.68, 0.85, 0.66), 0, "Pelvis", 18, 12, (-12, 0, 0), noise_amp=0.03)
    # Mid Spine
    body.add_ellipsoid((0.0, -0.10, 1.62), (0.78, 0.82, 0.78), 0, "Spine", 18, 12, (12, 0, 0), noise_amp=0.03)
    # Towering Bison-Hump Chest & Shoulders
    body.add_ellipsoid((0.0, 0.76, 1.88), (0.92, 0.88, 0.96), 0, "Chest", 20, 14, (16, 0, 0), noise_amp=0.035)
    body.add_ellipsoid((0.0, 0.78, 2.52), (0.62, 0.72, 0.56), 0, "Chest", 16, 12, (-18, 0, 0), noise_amp=0.03)
    # Thick armored neck
    body.add_ellipsoid((0.0, 1.36, 1.76), (0.62, 0.56, 0.64), 0, "Neck", 16, 12, (-16, 0, 0))

    # Segmented Obsidian Dorsal Carapace & Massive Jagged Spine Crest
    dorsal_specs = [
        ((0.0, 1.05, 2.74), (0.92, 0.62, 0.24), (-18, 0, 0), "Chest"),
        ((0.0, 0.55, 2.86), (0.98, 0.66, 0.26), (-8, 0, 0),  "Chest"),
        ((0.0, -0.02, 2.48), (0.86, 0.62, 0.22), (14, 0, 0), "Spine"),
        ((0.0, -0.58, 2.12), (0.74, 0.58, 0.20), (16, 0, 0), "Spine"),
        ((0.0, -1.12, 1.84), (0.60, 0.54, 0.18), (18, 0, 0), "Pelvis"),
    ]
    for pos, sz, rot, vg in dorsal_specs:
        body.add_box_plate(pos, sz, rot, 1, vg, bevel_scale=0.76)

    # Twin rows of menacing obsidian/ivory dorsal spikes along the back
    spike_specs = [
        (0.0, 1.05, 2.82, 3.42, -0.18, "Chest", 0.11),
        (0.0, 0.62, 2.92, 3.68, -0.26, "Chest", 0.13),
        (0.0, 0.16, 2.72, 3.46, -0.32, "Spine", 0.12),
        (0.0, -0.32, 2.38, 3.04, -0.35, "Spine", 0.10),
        (0.0, -0.82, 2.08, 2.66, -0.36, "Pelvis", 0.09),
    ]
    for sx_off in (-0.22, 0.22):
        for _, y, z0, z1, dy, vg, r0 in spike_specs:
            body.add_tapered((sx_off, y, z0), (sx_off * 1.35, y + dy, z1), r0, 0.015, 2, vg, segments=8)

    # Right Shoulder Pauldron (Left Shoulder Pauldron is separate for Stage 1 shattering!)
    body.add_box_plate((0.88, 0.82, 1.98), (0.48, 0.86, 0.72), (10, -24, 12), 1, "Chest", bevel_scale=0.74)
    body.add_tapered((0.98, 0.92, 2.24), (1.36, 0.72, 2.62), 0.10, 0.015, 2, "Chest", 8)
    body.add_tapered((0.98, 0.68, 2.18), (1.32, 0.42, 2.48), 0.08, 0.012, 2, "Chest", 8)

    # Embedded Broken Hunter Greatswords stuck in the Monarch's back!
    # Sword 1 (tilted in right upper flank)
    body.add_tapered((0.46, 0.32, 2.32), (0.76, 0.12, 3.22), 0.055, 0.050, 4, "Spine", 6)
    body.add_box_plate((0.72, 0.15, 3.08), (0.34, 0.07, 0.07), (18, -16, 25), 3, "Spine", 0.95)
    body.add_tapered((0.76, 0.12, 3.12), (0.85, 0.06, 3.38), 0.028, 0.032, 3, "Spine", 8)
    # Sword 2 (slanted in left mid-back)
    body.add_tapered((-0.38, -0.35, 2.08), (-0.62, -0.58, 2.86), 0.050, 0.045, 4, "Spine", 6)
    body.add_box_plate((-0.58, -0.54, 2.74), (0.30, 0.06, 0.06), (-14, 18, -20), 3, "Spine", 0.95)

    # Hanging Iron Collar Chains around Neck
    for c_i in range(6):
        ang = math.radians(-70 + c_i * 28)
        cx = math.sin(ang) * 0.64
        cy = 1.42 + math.cos(ang) * 0.18
        cz = 1.38 + (1.0 - abs(ang)) * 0.18
        body.add_ellipsoid((cx, cy, cz), (0.08, 0.08, 0.11), 4, "Neck", 8, 6, (25, 0, c_i * 25))
    # Dangling broken chain ends on chest
    for sx in (-0.36, 0.36):
        for k in range(3):
            body.add_ellipsoid((sx, 1.56 + k * 0.04, 1.24 - k * 0.16), (0.055, 0.075, 0.095), 4, "Chest", 8, 6, (0, 20 * k, 35 * k))

    # Massive Armored Skull, Broad Snout & Jaw
    body.add_ellipsoid((0.0, 1.88, 1.62), (0.50, 0.56, 0.46), 0, "Head", 16, 12, (-18, 0, 0))
    # Obsidian Skull Crown-Helmet Plate
    body.add_box_plate((0.0, 1.88, 1.98), (0.86, 0.88, 0.28), (-22, 0, 0), 1, "Head", bevel_scale=0.72)
    # Swept-back War Horns growing from temples!
    for sx in (-1.0, 1.0):
        body.add_curved_horn(
            [(sx * 0.42, 1.76, 1.96), (sx * 0.68, 1.58, 2.22), (sx * 0.84, 1.26, 2.48), (sx * 0.78, 0.92, 2.72)],
            [0.14, 0.11, 0.075, 0.02],
            2, "Head", 10
        )

    # Broad Armored Snout & Nose Ring
    body.add_ellipsoid((0.0, 2.38, 1.38), (0.34, 0.40, 0.28), 0, "Head", 14, 10, (-14, 0, 0))
    body.add_ellipsoid((0.0, 2.72, 1.34), (0.24, 0.14, 0.20), 8, "Head", 12, 8, (12, 0, 0))
    # Heavy Bronze Nose Ring
    for r_i in range(10):
        a = (r_i / 10.0) * math.pi * 2.0
        body.add_ellipsoid((math.sin(a) * 0.16, 2.78, 1.18 - math.cos(a) * 0.14), (0.036, 0.036, 0.048), 3, "Head", 6, 6)

    # Lower Jaw & Teeth
    body.add_ellipsoid((0.0, 2.12, 1.16), (0.30, 0.44, 0.18), 0, "Jaw", 12, 8, (8, 0, 0))
    for tx in (-0.16, -0.06, 0.06, 0.16):
        body.add_tapered((tx, 2.44, 1.22), (tx, 2.46, 1.34), 0.032, 0.008, 2, "Jaw", 6)

    # LEFT Siege Tusk (always intact; Right Siege Tusk is a separate mesh so Stage 2 can snap it!)
    body.add_curved_horn(
        [(-0.34, 2.28, 1.24), (-0.56, 2.66, 1.36), (-0.64, 2.98, 1.72), (-0.52, 2.94, 2.16), (-0.36, 2.76, 2.44)],
        [0.14, 0.125, 0.095, 0.055, 0.015],
        2, "Head", 12
    )
    # Bronze War-Band around Left Tusk
    body.add_ellipsoid((-0.57, 2.74, 1.46), (0.135, 0.135, 0.08), 3, "Head", 10, 8, (-45, 0, 15))

    # Upper Jagged Cheek Tusks (both sides)
    for sx in (-1.0, 1.0):
        body.add_curved_horn(
            [(sx * 0.34, 2.14, 1.46), (sx * 0.62, 2.26, 1.62), (sx * 0.80, 2.20, 1.88)],
            [0.085, 0.058, 0.014],
            2, "Head", 8
        )

    # Battle-Scarred Ears
    for side, sx in (("L", -1.0), ("R", 1.0)):
        body.add_ellipsoid((sx * 0.56, 1.50, 2.06), (0.16, 0.08, 0.24), 0, f"Ear_{side}", 10, 8, (-35, sx * 25, sx * 20))

    # Heavy Armored Pillar Legs & Cloven Bone-Spurred Hooves
    for side, sx in (("L", -1.0), ("R", 1.0)):
        # Front
        body.add_ellipsoid((sx * 0.68, 0.85, 1.14), (0.32, 0.36, 0.44), 0, f"UpperLeg_F{side}", 12, 10)
        body.add_box_plate((sx * 0.74, 0.96, 1.06), (0.28, 0.34, 0.48), (8, sx * 10, 0), 1, f"UpperLeg_F{side}", 0.8)
        body.add_tapered((sx * 0.70, 0.86, 0.76), (sx * 0.70, 0.92, 0.16), 0.22, 0.16, 0, f"LowerLeg_F{side}", 10)
        body.add_tapered((sx * 0.76, 0.78, 0.46), (sx * 0.92, 0.56, 0.54), 0.055, 0.012, 2, f"LowerLeg_F{side}", 6)
        body.add_ellipsoid((sx * 0.70, 1.02, 0.11), (0.20, 0.24, 0.12), 1, f"Hoof_F{side}", 10, 8)
        # Back
        body.add_ellipsoid((sx * 0.55, -1.10, 1.04), (0.28, 0.34, 0.42), 0, f"UpperLeg_B{side}", 12, 10, (18, 0, 0))
        body.add_tapered((sx * 0.56, -1.24, 0.70), (sx * 0.56, -1.08, 0.16), 0.18, 0.13, 0, f"LowerLeg_B{side}", 10)
        body.add_ellipsoid((sx * 0.56, -0.98, 0.10), (0.17, 0.21, 0.11), 1, f"Hoof_B{side}", 10, 8)

    # Thick Spiked Tail
    body.add_tapered((0.0, -1.64, 1.35), (0.0, -2.05, 1.18), 0.12, 0.08, 0, "Tail_1", 8)
    body.add_tapered((0.0, -2.05, 1.18), (0.0, -2.35, 0.96), 0.08, 0.055, 0, "Tail_2", 8)
    body.add_ellipsoid((0.0, -2.48, 0.84), (0.13, 0.18, 0.13), 1, "Tail_3", 10, 8)
    body.add_tapered((0.0, -2.52, 0.84), (0.0, -2.74, 0.72), 0.045, 0.01, 2, "Tail_3", 6)

    obj_body = body.finalize(arm_obj)

    # =====================================================================
    # 2. INTACT EYES (Boar_Boss_Eyes_Intact) -> Hidden when HP <= 25% (BLINDED!)
    # =====================================================================
    eyes = MeshPartBuilder("Boar_Boss_Eyes_Intact", mats)
    for sx in (-1.0, 1.0):
        # Fierce glowing molten eyes + heavy brow ridge
        eyes.add_ellipsoid((sx * 0.38, 2.02, 1.72), (0.075, 0.095, 0.072), 5, "Head", 12, 8, (0, 0, sx * -15))
        eyes.add_box_plate((sx * 0.38, 2.00, 1.82), (0.18, 0.22, 0.07), (-16, sx * -20, sx * 12), 1, "Head", 0.85)
    eyes.finalize(arm_obj)

    # =====================================================================
    # 3. RIGHT SIEGE TUSK INTACT (Boar_Boss_Tusk_Right_Intact) -> Hidden <= 45% HP
    # =====================================================================
    tusk_r = MeshPartBuilder("Boar_Boss_Tusk_Right_Intact", mats)
    tusk_r.add_curved_horn(
        [(0.34, 2.28, 1.24), (0.56, 2.66, 1.36), (0.64, 2.98, 1.72), (0.52, 2.94, 2.16), (0.36, 2.76, 2.44)],
        [0.14, 0.125, 0.095, 0.055, 0.015],
        2, "Head", 12
    )
    tusk_r.add_ellipsoid((0.57, 2.74, 1.46), (0.135, 0.135, 0.08), 3, "Head", 10, 8, (-45, 0, -15))
    tusk_r.finalize(arm_obj)

    # =====================================================================
    # 4. LEFT SHOULDER ARMOR INTACT (Boar_Boss_ShoulderPlate_L_Intact) -> Hidden <= 75% HP
    # =====================================================================
    sh_l = MeshPartBuilder("Boar_Boss_ShoulderPlate_L_Intact", mats)
    sh_l.add_box_plate((-0.88, 0.82, 1.98), (0.48, 0.86, 0.72), (10, 24, -12), 1, "Chest", bevel_scale=0.74)
    sh_l.add_tapered((-0.98, 0.92, 2.24), (-1.36, 0.72, 2.62), 0.10, 0.015, 2, "Chest", 8)
    sh_l.add_tapered((-0.98, 0.68, 2.18), (-1.32, 0.42, 2.48), 0.08, 0.012, 2, "Chest", 8)
    sh_l.finalize(arm_obj)

    # =====================================================================
    # 5. STAGE 1 (<= 75% HP): Shattered Left Shoulder, Bleeding Gashes, Fresh Spear
    # =====================================================================
    st1 = MeshPartBuilder("Boar_Boss_Stage1_ArmorBroken", mats)
    # Jagged shattered plate remnants
    st1.add_box_plate((-0.86, 1.02, 2.08), (0.28, 0.34, 0.32), (24, 30, -18), 1, "Chest", 0.75)
    # Deep bleeding shoulder & flank gashes
    st1.add_ellipsoid((-0.86, 0.70, 1.82), (0.14, 0.42, 0.24), 8, "Chest", 10, 8, (15, 18, 0))
    st1.add_ellipsoid((-0.90, 0.70, 1.80), (0.11, 0.34, 0.16), 7, "Chest", 10, 8, (15, 18, 0))
    st1.add_ellipsoid((-0.78, -0.05, 1.56), (0.10, 0.38, 0.14), 7, "Spine", 10, 8, (-12, 0, 10))
    # Fresh hunter spear lodged in exposed left shoulder
    st1.add_tapered((-0.82, 0.68, 1.84), (-1.58, 0.26, 2.38), 0.032, 0.028, 3, "Chest", 8)
    st1.add_tapered((-0.78, 0.70, 1.81), (-0.86, 0.66, 1.86), 0.06, 0.01, 4, "Chest", 6)
    # Bloodied left tusk tip
    st1.add_ellipsoid((-0.44, 2.86, 2.28), (0.048, 0.052, 0.16), 7, "Head", 8, 6, (-35, 0, 15))
    st1.finalize(arm_obj)

    # =====================================================================
    # 6. STAGE 2 (<= 45% HP): Snapped Right Tusk Stump + Glowing Abyssal Fissures
    # =====================================================================
    st2 = MeshPartBuilder("Boar_Boss_Stage2_SkullAndTuskBroken", mats)
    # Jagged snapped right tusk stump + blood spurt on break
    st2.add_curved_horn(
        [(0.34, 2.28, 1.24), (0.56, 2.66, 1.36), (0.61, 2.82, 1.52)],
        [0.14, 0.125, 0.092],
        2, "Head", 12
    )
    st2.add_ellipsoid((0.61, 2.82, 1.52), (0.09, 0.09, 0.04), 7, "Head", 8, 6, (-45, 0, -15))
    st2.add_ellipsoid((0.57, 2.74, 1.46), (0.135, 0.135, 0.08), 3, "Head", 10, 8, (-45, 0, -15))

    # Glowing magma/storm-violet fissures cracking open across hump, chest & skull crown
    fissure_specs = [
        ((0.0, 0.85, 2.72), (0.12, 0.56, 0.14), (10, 0, 18), "Chest"),
        ((0.36, 0.62, 2.64), (0.10, 0.48, 0.12), (-15, 20, -14), "Chest"),
        ((-0.42, 0.45, 2.48), (0.10, 0.45, 0.12), (12, -22, 18), "Chest"),
        ((0.0, 1.48, 1.52), (0.36, 0.10, 0.24), (14, 0, 0), "Chest"),
        ((0.18, 1.88, 2.02), (0.08, 0.42, 0.10), (-22, 8, -16), "Head"),
        ((0.0, -0.15, 2.38), (0.12, 0.52, 0.12), (15, 0, -12), "Spine"),
    ]
    for pos, sz, rot, vg in fissure_specs:
        st2.add_box_plate(pos, sz, rot, 6, vg, 0.90)

    # Extra deep chest wound
    st2.add_ellipsoid((0.44, 0.92, 1.62), (0.12, 0.36, 0.18), 7, "Chest", 10, 8, (-18, -15, 0))
    st2.finalize(arm_obj)

    # =====================================================================
    # 7. STAGE 3 (<= 25% HP): BLINDED — NO EYES! Gouged Hollow Sockets, Slash Scars & Blood!
    # =====================================================================
    st3 = MeshPartBuilder("Boar_Boss_Stage3_BlindedNoEyes", mats)
    for sx in (-1.0, 1.0):
        # Deep hollow dark-red/black gouged eye socket (replaces Boar_Boss_Eyes_Intact!)
        st3.add_ellipsoid((sx * 0.39, 2.02, 1.72), (0.095, 0.115, 0.088), 8, "Head", 12, 8, (0, 0, sx * -15))
        st3.add_ellipsoid((sx * 0.41, 2.04, 1.70), (0.065, 0.075, 0.055), 7, "Head", 10, 6)

        # Jagged triple diagonal blade-slash scars across the empty eye socket & snout
        for k in (-1, 0, 1):
            st3.add_box_plate(
                (sx * 0.40, 2.06 + k * 0.06, 1.72 + k * 0.05),
                (0.05, 0.34, 0.032),
                (-28, sx * 12, sx * 24),
                9, "Head", 0.90
            )

        # Heavy dripping blood streams pouring down both cheeks from the blind sockets
        st3.add_tapered((sx * 0.41, 2.06, 1.66), (sx * 0.44, 2.12, 1.24), 0.045, 0.022, 7, "Head", 8)
        st3.add_tapered((sx * 0.38, 2.14, 1.62), (sx * 0.40, 2.20, 1.30), 0.032, 0.015, 7, "Head", 6)

    # Massive crossing forehead slash scar & bleeding severed right ear stump
    st3.add_box_plate((0.0, 2.04, 1.94), (0.58, 0.06, 0.05), (-18, 0, 22), 7, "Head", 0.90)
    st3.add_ellipsoid((0.52, 1.54, 2.00), (0.11, 0.09, 0.09), 7, "Ear_R", 8, 6)

    # Berserk pulsing core veins erupting from spine & hump
    for sx in (-0.52, 0.52):
        st3.add_box_plate((sx, 0.72, 2.42), (0.14, 0.58, 0.14), (10, sx * 24, 0), 6, "Chest", 0.92)
    st3.add_ellipsoid((0.0, 0.78, 2.84), (0.28, 0.44, 0.16), 6, "Chest", 10, 8)
    st3.finalize(arm_obj)

    return obj_body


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


def create_animations(arm_obj):
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    actions = []

    # 1. Boss_Idle (0..48 loop): heavy menacing breath, tusk flex, tail sway
    act_idle = bpy.data.actions.new("Boss_Idle")
    arm_obj.animation_data.action = act_idle
    for f, ch_rx, hd_rx, jw_rx, tl_rz in (
        (0,  0,  0,  2, -10),
        (24, 4, -5, 10,  10),
        (48, 0,  0,  2, -10),
    ):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (hd_rx, 0, 0))
        set_rot(arm_obj, "Jaw", (jw_rx, 0, 0))
        set_rot(arm_obj, "Tail_1", (0, 0, tl_rz))
        key_all(arm_obj, f)
    actions.append(act_idle)

    # 2. Boss_Walk (0..28 loop): heavy stomping gait
    act_walk = bpy.data.actions.new("Boss_Walk")
    arm_obj.animation_data.action = act_walk
    walk_keys = [
        (0,  0.00,  25, -25, -22,  22,  3),
        (7,  0.05,   0,   0,   0,   0, -3),
        (14, 0.00, -25,  25,  22, -22,  3),
        (21, 0.05,   0,   0,   0,   0, -3),
        (28, 0.00,  25, -25, -22,  22,  3),
    ]
    for f, pz, fl, fr, bl, br, srz in walk_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0, 0, pz))
        set_rot(arm_obj, "Spine", (0, 0, srz))
        set_rot(arm_obj, "Head", (-4, 0, -srz))
        set_rot(arm_obj, "UpperLeg_FL", (fl, 0, 0))
        set_rot(arm_obj, "UpperLeg_FR", (fr, 0, 0))
        set_rot(arm_obj, "UpperLeg_BL", (bl, 0, 0))
        set_rot(arm_obj, "UpperLeg_BR", (br, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_walk)

    # 3. Boss_Charge_Loop (0..16 loop): battering-ram furious gallop
    act_chg = bpy.data.actions.new("Boss_Charge_Loop")
    arm_obj.animation_data.action = act_chg
    chg_keys = [
        (0,  0.00, -8, -16,  38,  34, -36, -32),
        (4,  0.14,  6, -12, -32, -28,  36,  32),
        (8,  0.02,  8, -16, -38, -34,  30,  28),
        (12, 0.12, -4, -18,  28,  26, -30, -26),
        (16, 0.00, -8, -16,  38,  34, -36, -32),
    ]
    for f, pz, prx, hrx, fl, fr, bl, br in chg_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0, 0, pz))
        set_rot(arm_obj, "Pelvis", (prx, 0, 0))
        set_rot(arm_obj, "Head", (hrx, 0, 0))
        set_rot(arm_obj, "Jaw", (12, 0, 0))
        set_rot(arm_obj, "UpperLeg_FL", (fl, 0, 0))
        set_rot(arm_obj, "UpperLeg_FR", (fr, 0, 0))
        set_rot(arm_obj, "UpperLeg_BL", (bl, 0, 0))
        set_rot(arm_obj, "UpperLeg_BR", (br, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_chg)

    # 4. Boss_Gore_Attack (0..26): violent tusk sweep & uppercut
    act_gore = bpy.data.actions.new("Boss_Gore_Attack")
    arm_obj.animation_data.action = act_gore
    gore_keys = [
        (0,  0,   0,  0,   0,  0),
        (7,  14,  20, -22, 18, 12),
        (14, -18, -28, 28, 34, -14),
        (20, -10, -12, 14, 16, -6),
        (26, 0,   0,  0,   0,  0),
    ]
    for f, ch_rx, hd_rx, hd_rz, jw_rx, pv_rx in gore_keys:
        reset_pose(arm_obj)
        set_rot(arm_obj, "Pelvis", (pv_rx, 0, 0))
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (hd_rx, 0, hd_rz))
        set_rot(arm_obj, "Jaw", (jw_rx, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_gore)

    # 5. Boss_Seismic_Slam (0..36): rears up high -> slams front hooves & skull into ground!
    act_slam = bpy.data.actions.new("Boss_Seismic_Slam")
    arm_obj.animation_data.action = act_slam
    slam_keys = [
        (0,  0.00,   0,   0,   0,   0,   0),
        (12, 0.35, -36, -18, -25, -45,  24),
        (16, 0.40, -40, -20, -28, -50,  28),
        (22, -0.14, 24,  18,  26,  35,  14),
        (28, -0.10, 18,  12,  18,  24,   6),
        (36, 0.00,   0,   0,   0,   0,   0),
    ]
    for f, pz, pv_rx, ch_rx, hd_rx, fl_rx, jw_rx in slam_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0, 0, pz))
        set_rot(arm_obj, "Pelvis", (pv_rx, 0, 0))
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (hd_rx, 0, 0))
        set_rot(arm_obj, "Jaw", (jw_rx, 0, 0))
        set_rot(arm_obj, "UpperLeg_FL", (fl_rx, 0, -10))
        set_rot(arm_obj, "UpperLeg_FR", (fl_rx, 0, 10))
        key_all(arm_obj, f)
    actions.append(act_slam)

    # 6. Boss_Roar_Enrage (0..34): throws head back & roars furiously
    act_roar = bpy.data.actions.new("Boss_Roar_Enrage")
    arm_obj.animation_data.action = act_roar
    roar_keys = [
        (0,   0,   0,  0,  0),
        (8,  -16, -34, 42, 0),
        (18, -18, -38, 46, 12),
        (26, -12, -28, 36, -10),
        (34,  0,   0,  0,  0),
    ]
    for f, ch_rx, hd_rx, jw_rx, hd_rz in roar_keys:
        reset_pose(arm_obj)
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (hd_rx, 0, hd_rz))
        set_rot(arm_obj, "Jaw", (jw_rx, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_roar)

    # 7. Boss_TakeHit (0..14)
    act_hit = bpy.data.actions.new("Boss_TakeHit")
    arm_obj.animation_data.action = act_hit
    for f, ch_rx, hd_rz in ((0, 0, 0), (5, -10, 14), (14, 0, 0)):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (ch_rx, 0, hd_rz))
        key_all(arm_obj, f)
    actions.append(act_hit)

    # 8. Boss_Death (0..44): heavy collapse onto side
    act_death = bpy.data.actions.new("Boss_Death")
    arm_obj.animation_data.action = act_death
    for f, pz, pv_rx, pv_ry, hd_rx, jw_rx in (
        (0,  0.00,  0,  0,  0,  0),
        (14, -0.32, 16, 18, 18, 22),
        (28, -0.82, 10, 74, 24, 28),
        (44, -0.94,  8, 88, 28, 16),
    ):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Pelvis", (0, 0, pz))
        set_rot(arm_obj, "Pelvis", (pv_rx, pv_ry, 0))
        set_rot(arm_obj, "Head", (hd_rx, 0, 15))
        set_rot(arm_obj, "Jaw", (jw_rx, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_death)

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


def export_fbx(arm_obj):
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    for child in arm_obj.children:
        if child.type == "MESH":
            child.hide_viewport = False
            child.hide_render = False
            child.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    fbx_blend = os.path.join(BLEND_EXPORT_DIR, "Boar_Boss.fbx")
    fbx_unity = os.path.join(UNITY_EXPORT_DIR, "Boar_Boss.fbx")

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
    print(f"SUCCESS: Exported Boar_Boss.fbx to:\n  1) {fbx_blend}\n  2) {fbx_unity}")


def main():
    clear_scene()
    arm_obj = build_armature()
    build_all_boss_meshes(arm_obj)
    create_animations(arm_obj)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved {BLEND_OUT}")
    export_fbx(arm_obj)


if __name__ == "__main__":
    main()
