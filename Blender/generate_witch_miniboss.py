#!/usr/bin/env python3
"""
generate_witch_miniboss.py
==========================
Generates the Cabin Witch Mini-Boss ("Morwenna, Coven Witch") AND her autonomous
Sentient Flying Witch Hat ("Cursed Coven Hat") in Blender, matching the dark-fantasy
stylized PBR aesthetic of Wizard_NPC (magician.blend), Player_Knight, Boar_Boss, and Witch_Hut.

1) Witch_MiniBoss.blend -> Witch_MiniBoss.fbx:
   - Faces -Y in Blender (+Z forward in Unity FBX export with axis_forward='-Z', axis_up='Y').
   - Gnarled charred-oak Wand in Hand_R with blazing Emerald Brew crystal tip (Power 1: Green Magic).
   - 4 Progressive Injury / Phase Stages (separate skinned child meshes on Witch_MiniBoss_Armature):
       * Witch_Body                          (core robed witch, corset, boots, face, side hair, wand)
       * Witch_Eyes_Intact                   (hidden <= 25% HP)
       * Witch_Mantle_Intact                 (ornate shoulder mantle & potion vials, hidden <= 75% HP)
       * Witch_Hat_Worn                      (iconic crooked witch hat on head, DETACHED/hidden <= 50% HP!)
       * Witch_Stage1_TornRobes              (shown <= 75% HP: torn mantle, shattered vials, bleeding slashes)
       * Witch_Stage2_UnboundHairAndCracks   (shown <= 50% HP: wild unbound hair crown, hex rune fissures)
       * Witch_Stage3_HexBurnedFrenzy        (shown <= 25% HP: hollow weeping hex sockets, face/chest scars, back thorns)
   - 8 Baked NLA Animations:
       * Witch_Idle (loop)
       * Witch_Walk (loop)
       * Witch_Cast_GreenMagic
       * Witch_Throw_Hat
       * Witch_Command_Hat
       * Witch_Melee_Slash
       * Witch_TakeHit
       * Witch_Death

2) Witch_FlyingHat.blend -> Witch_FlyingHat.fbx:
   - Dedicated rigged & animated Sentient Flying Witch Hat unlocked at <= 50% HP (Power 2, shared HP pool!).
   - Razor-bronze runed brim, awakened emerald spectral eyes & stitched fanged maw, curling tail-tip, trailing ribbons.
   - Progressive damage mesh: FlyingHat_Stage3_Torn (shown when shared HP <= 25%).
   - 5 Baked NLA Animations:
       * Hat_Fly_Idle (loop)
       * Hat_Spin_Attack (loop)
       * Hat_Swoop_Bite
       * Hat_TakeHit
       * Hat_Death
"""

import math
import os
import shutil
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)

WITCH_BLEND_OUT = os.path.join(SCRIPT_DIR, "Witch_MiniBoss.blend")
HAT_BLEND_OUT = os.path.join(SCRIPT_DIR, "Witch_FlyingHat.blend")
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


def create_material(name, base_color, metallic=0.0, roughness=0.78, emission_color=None, emission_strength=0.0):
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


def create_witch_palette():
    """
    Shared 12-material dark-fantasy palette matching Witch_Hut & Wizard_NPC:
      0: Witch_ObsidianRobe_Mat
      1: Witch_CovenPlum_Mat
      2: Witch_SlateLeather_Mat
      3: Witch_AgedBronze_Mat
      4: Witch_PaleSkin_Mat
      5: Witch_SilverHair_Mat
      6: Witch_CharredWand_Mat
      7: Witch_SkullBone_Mat
      8: Witch_EmeraldMagic_Mat  (emissive green wand & brew magic!)
      9: Witch_HexViolet_Mat     (emissive coven hex runes)
     10: Witch_BloodWound_Mat    (glossy crimson battle wounds)
     11: Witch_RawScar_Mat       (dark torn flesh / scorched hex tissue)
    """
    return [
        create_material("Witch_ObsidianRobe_Mat", (0.032, 0.030, 0.048), metallic=0.08, roughness=0.74),
        create_material("Witch_CovenPlum_Mat",    (0.145, 0.024, 0.068), metallic=0.08, roughness=0.68),
        create_material("Witch_SlateLeather_Mat", (0.058, 0.055, 0.085), metallic=0.18, roughness=0.52),
        create_material("Witch_AgedBronze_Mat",   (0.680, 0.470, 0.175), metallic=0.90, roughness=0.28),
        create_material("Witch_PaleSkin_Mat",     (0.580, 0.615, 0.560), metallic=0.00, roughness=0.48),
        create_material("Witch_SilverHair_Mat",   (0.220, 0.232, 0.295), metallic=0.04, roughness=0.52),
        create_material("Witch_CharredWand_Mat",  (0.075, 0.048, 0.036), metallic=0.05, roughness=0.74),
        create_material("Witch_SkullBone_Mat",    (0.760, 0.710, 0.580), metallic=0.04, roughness=0.42),
        create_material(
            "Witch_EmeraldMagic_Mat",
            (0.100, 0.980, 0.340),
            metallic=0.00,
            roughness=0.16,
            emission_color=(0.120, 1.000, 0.360),
            emission_strength=7.5,
        ),
        create_material(
            "Witch_HexViolet_Mat",
            (0.560, 0.180, 0.980),
            metallic=0.00,
            roughness=0.18,
            emission_color=(0.640, 0.220, 1.000),
            emission_strength=5.5,
        ),
        create_material("Witch_BloodWound_Mat",   (0.480, 0.015, 0.022), metallic=0.08, roughness=0.14),
        create_material("Witch_RawScar_Mat",      (0.160, 0.024, 0.035), metallic=0.00, roughness=0.48),
    ]


class SkinnedMeshBuilder:
    """
    Accumulates bmesh primitives directly in -Y forward character space:
      -Y = Front, +Y = Back, -X = Character Right, +X = Character Left, +Z = Up.
    """

    def __init__(self, name, materials):
        self.name = name
        self.materials = materials
        self.bm = bmesh.new()
        self.vg_verts = {}

    def _record(self, verts, mat_index, vg_name, smooth=True):
        vert_set = set(verts)
        for f in self.bm.faces:
            if all(v in vert_set for v in f.verts):
                f.material_index = mat_index
                f.smooth = smooth
        if vg_name:
            if isinstance(vg_name, dict):
                for bname, w in vg_name.items():
                    self.vg_verts.setdefault(bname, []).extend((v, w) for v in verts)
            else:
                self.vg_verts.setdefault(vg_name, []).extend((v, 1.0) for v in verts)

    def add_ellipsoid(self, center, radii, mat_index, vg_name, segments=14, rings=10, rot_deg=(0.0, 0.0, 0.0), noise_amp=0.0):
        ret = bmesh.ops.create_uvsphere(self.bm, u_segments=segments, v_segments=rings, radius=1.0)
        verts = ret["verts"]
        rot = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        scl = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
        trn = Matrix.Translation(Vector(center))
        xf = trn @ rot @ scl
        c_vec = Vector(center)
        for v in verts:
            p = xf @ v.co
            if noise_amp > 0.0:
                n = math.sin(p.x * 11.3 + p.y * 8.7) * math.cos(p.z * 9.4)
                d = p - c_vec
                if d.length > 1e-4:
                    p += d.normalized() * (n * noise_amp)
            v.co = p
        self._record(verts, mat_index, vg_name)
        return verts

    def add_tapered(self, p0, p1, r0, r1, mat_index, vg_name, segments=12, cap_ends=True):
        v0, v1 = Vector(p0), Vector(p1)
        d = v1 - v0
        length = d.length
        if length < 1e-4:
            return []
        ret = bmesh.ops.create_cone(
            self.bm, cap_ends=cap_ends, cap_tris=False, segments=segments, radius1=r0, radius2=r1, depth=length
        )
        verts = ret["verts"]
        mid = (v0 + v1) * 0.5
        quat = Vector((0.0, 0.0, 1.0)).rotation_difference(d.normalized())
        xf = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
        for v in verts:
            v.co = xf @ v.co
        self._record(verts, mat_index, vg_name)
        return verts

    def add_box(self, center, size_xyz, rot_deg, mat_index, vg_name, top_taper=1.0, smooth=False):
        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = ret["verts"]
        rot = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        scl = Matrix.Diagonal((size_xyz[0], size_xyz[1], size_xyz[2], 1.0))
        trn = Matrix.Translation(Vector(center))
        xf = trn @ rot @ scl
        for v in verts:
            if v.co.z > 0 and top_taper != 1.0:
                v.co.x *= top_taper
                v.co.y *= top_taper
            v.co = xf @ v.co
        self._record(verts, mat_index, vg_name, smooth=smooth)
        return verts

    def add_swept_tube(self, pts, radii, mat_index, vg_per_ring, segments=12, cap_start=True, cap_end=True, wave_amp=0.0, wave_freq=5):
        """
        Sweeps a smooth organic tube/cone/hat/wand/robe along 3D points with per-ring bone weights!
        vg_per_ring can be a single bone name string OR a list of bone names / weight dicts matching len(pts).
        """
        rings = []
        for idx, (pt, rad) in enumerate(zip(pts, radii)):
            p = Vector(pt)
            if idx < len(pts) - 1:
                tangent = (Vector(pts[idx + 1]) - p).normalized()
            else:
                tangent = (p - Vector(pts[idx - 1])).normalized()
            if tangent.length < 1e-4:
                tangent = Vector((0.0, 0.0, 1.0))
            up_ref = Vector((1.0, 0.0, 0.0)) if abs(tangent.x) < 0.82 else Vector((0.0, 1.0, 0.0))
            side = tangent.cross(up_ref).normalized()
            binorm = tangent.cross(side).normalized()

            vg_spec = vg_per_ring[idx] if isinstance(vg_per_ring, (list, tuple)) else vg_per_ring
            ring = []
            for s in range(segments):
                ang = (s / segments) * math.tau
                r_mod = rad * (1.0 + wave_amp * math.sin(ang * wave_freq))
                offset = (side * math.cos(ang) + binorm * math.sin(ang)) * r_mod
                v = self.bm.verts.new(p + offset)
                ring.append(v)
                if vg_spec:
                    if isinstance(vg_spec, dict):
                        for bname, w in vg_spec.items():
                            self.vg_verts.setdefault(bname, []).extend([(v, w)])
                    else:
                        self.vg_verts.setdefault(vg_spec, []).append((v, 1.0))
            rings.append(ring)

        for r_i in range(len(rings) - 1):
            rA, rB = rings[r_i], rings[r_i + 1]
            for s in range(segments):
                s2 = (s + 1) % segments
                f = self.bm.faces.new((rA[s], rA[s2], rB[s2], rB[s]))
                f.material_index = mat_index
                f.smooth = True

        if cap_start and len(rings[0]) >= 3:
            fs = self.bm.faces.new(list(reversed(rings[0])))
            fs.material_index = mat_index
            fs.smooth = True
        if cap_end and len(rings[-1]) >= 3:
            fe = self.bm.faces.new(rings[-1])
            fe.material_index = mat_index
            fe.smooth = True
        return rings

    def add_sculpted_witch_head(self, mat_skin, mat_lips, segments=24):
        """
        Builds a continuous sculpted dark-fantasy head from tapered chin up to crown,
        eliminating disjoint cheek spheres or bulbous jaw blobs, with recessed eye sockets & clean cheekbones.
        """
        # (z, center_y, rx, ry_front, ry_back, jaw_weight)
        head_profile = [
            (1.544, -0.088, 0.020, 0.026, 0.032, 0.90),  # pointed chin
            (1.568, -0.068, 0.044, 0.046, 0.056, 0.72),  # lower jaw / chin transition
            (1.596, -0.046, 0.068, 0.066, 0.078, 0.42),  # mouth / jawline
            (1.630, -0.024, 0.086, 0.086, 0.094, 0.12),  # cheekbone plane
            (1.668, -0.012, 0.096, 0.098, 0.096, 0.00),  # eye / brow bridge
            (1.712, -0.008, 0.096, 0.102, 0.096, 0.00),  # forehead
            (1.752, -0.004, 0.074, 0.084, 0.072, 0.00),  # upper crown
            (1.778, -0.002, 0.038, 0.044, 0.038, 0.00),  # dome taper
        ]

        chin_cap = self.bm.verts.new(Vector((0.0, -0.092, 1.540)))
        self.vg_verts.setdefault("Jaw", []).append((chin_cap, 1.0))

        rings = []
        for idx, (hz, hcy, rx, ry_f, ry_b, w_jaw) in enumerate(head_profile):
            ring = []
            for s in range(segments):
                ang = (s / segments) * math.tau
                ca = math.cos(ang)
                sa = math.sin(ang)
                ry = ry_f if sa < 0 else ry_b

                px = ca * rx
                py = hcy + sa * ry
                pz = hz

                # Subtle sculpted eye socket hollow & cheekbone definition on front (-Y)
                if idx == 4 and sa < -0.55:
                    # Eye sockets around |ca| ~ 0.36
                    eye_mask = math.exp(-(((abs(ca) - 0.36) / 0.18) ** 2))
                    py += 0.010 * eye_mask
                elif idx == 3 and sa < -0.35:
                    # Sleek high cheekbones
                    cheek_mask = math.exp(-(((abs(ca) - 0.52) / 0.24) ** 2))
                    py -= 0.006 * cheek_mask

                v = self.bm.verts.new(Vector((px, py, pz)))
                ring.append(v)
                if w_jaw > 0.01:
                    self.vg_verts.setdefault("Head", []).append((v, 1.0 - w_jaw))
                    self.vg_verts.setdefault("Jaw", []).append((v, w_jaw))
                else:
                    self.vg_verts.setdefault("Head", []).append((v, 1.0))
            rings.append(ring)

        crown_cap = self.bm.verts.new(Vector((0.0, -0.002, 1.786)))
        self.vg_verts.setdefault("Head", []).append((crown_cap, 1.0))

        # Chin fan
        r0 = rings[0]
        for s in range(segments):
            s2 = (s + 1) % segments
            f = self.bm.faces.new((chin_cap, r0[s2], r0[s]))
            f.material_index = mat_skin
            f.smooth = True

        # Head rings
        for r_i in range(len(rings) - 1):
            rA, rB = rings[r_i], rings[r_i + 1]
            for s in range(segments):
                s2 = (s + 1) % segments
                f = self.bm.faces.new((rA[s], rA[s2], rB[s2], rB[s]))
                f.material_index = mat_skin
                f.smooth = True

        # Crown fan
        r_last = rings[-1]
        for s in range(segments):
            s2 = (s + 1) % segments
            f = self.bm.faces.new((r_last[s], r_last[s2], crown_cap))
            f.material_index = mat_skin
            f.smooth = True

        # Sculpted upper & lower plum lips on the front mouth contour
        self.add_ellipsoid((0.0, -0.106, 1.592), (0.022, 0.010, 0.0055), mat_lips, {"Head": 0.55, "Jaw": 0.45}, 10, 6)
        self.add_ellipsoid((0.0, -0.104, 1.584), (0.018, 0.009, 0.0050), mat_lips, {"Head": 0.35, "Jaw": 0.65}, 10, 6)

    def add_hair_ribbon(self, pts, widths, thicknesses, mat_index, vg_per_ring, segments=10, ridge_amp=0.18, head_center=(0.0, -0.008, 1.66)):
        """Sweeps a flat, contoured stylized hair ribbon laying smoothly against the head & silhouette."""
        hc = Vector(head_center)
        rings = []
        for idx, (pt, w, th) in enumerate(zip(pts, widths, thicknesses)):
            p = Vector(pt)
            if idx < len(pts) - 1:
                tangent = (Vector(pts[idx + 1]) - p).normalized()
            else:
                tangent = (p - Vector(pts[idx - 1])).normalized()
            if tangent.length < 1e-4:
                tangent = Vector((0.0, 0.0, -1.0))

            radial = Vector((p.x - hc.x, p.y - hc.y, (p.z - hc.z) * 0.35))
            if radial.length < 1e-3:
                radial = Vector((0.0, -1.0, 0.0))
            radial.normalize()

            side = tangent.cross(radial)
            if side.length < 1e-4:
                side = tangent.cross(Vector((0.0, -1.0, 0.0)))
            side.normalize()
            outward = side.cross(tangent).normalized()

            vg_spec = vg_per_ring[idx] if isinstance(vg_per_ring, (list, tuple)) else vg_per_ring
            ring = []
            for s in range(segments):
                ang = (s / segments) * math.tau
                ca = math.cos(ang)
                sa = math.sin(ang)
                # Slightly arched crescent cross-section: crisp central spine on the outside, cupped inside
                arch = (1.0 - ca * ca) * (w * 0.14) + max(0.0, sa) * th * ridge_amp * (1.0 - 0.5 * abs(ca))
                offset = side * (ca * w) + outward * (sa * th + arch)
                v = self.bm.verts.new(p + offset)
                ring.append(v)
                if vg_spec:
                    if isinstance(vg_spec, dict):
                        for bname, bw in vg_spec.items():
                            self.vg_verts.setdefault(bname, []).append((v, bw))
                    else:
                        self.vg_verts.setdefault(vg_spec, []).append((v, 1.0))
            rings.append(ring)

        for r_i in range(len(rings) - 1):
            rA, rB = rings[r_i], rings[r_i + 1]
            for s in range(segments):
                s2 = (s + 1) % segments
                f = self.bm.faces.new((rA[s], rA[s2], rB[s2], rB[s]))
                f.material_index = mat_index
                f.smooth = True

        if len(rings[0]) >= 3:
            fs = self.bm.faces.new(list(reversed(rings[0])))
            fs.material_index = mat_index
            fs.smooth = True
        if len(rings[-1]) >= 3:
            fe = self.bm.faces.new(rings[-1])
            fe.material_index = mat_index
            fe.smooth = True
        return rings

    def add_sculpted_witch_head(self, mat_skin, mat_lips, segments=24):
        """
        Builds a continuous sculpted dark-fantasy head from tapered chin up to crown,
        eliminating disjoint cheek spheres or bulbous jaw blobs, with recessed eye sockets & clean cheekbones.
        """
        # (z, center_y, rx, ry_front, ry_back, jaw_weight)
        head_profile = [
            (1.544, -0.088, 0.020, 0.026, 0.032, 0.90),  # pointed chin
            (1.568, -0.068, 0.044, 0.046, 0.056, 0.72),  # lower jaw / chin transition
            (1.596, -0.046, 0.068, 0.066, 0.078, 0.42),  # mouth / jawline
            (1.630, -0.024, 0.086, 0.086, 0.094, 0.12),  # cheekbone plane
            (1.668, -0.012, 0.096, 0.098, 0.096, 0.00),  # eye / brow bridge
            (1.712, -0.008, 0.096, 0.102, 0.096, 0.00),  # forehead
            (1.752, -0.004, 0.074, 0.084, 0.072, 0.00),  # upper crown
            (1.778, -0.002, 0.038, 0.044, 0.038, 0.00),  # dome taper
        ]

        chin_cap = self.bm.verts.new(Vector((0.0, -0.092, 1.540)))
        self.vg_verts.setdefault("Jaw", []).append((chin_cap, 1.0))

        rings = []
        for idx, (hz, hcy, rx, ry_f, ry_b, w_jaw) in enumerate(head_profile):
            ring = []
            for s in range(segments):
                ang = (s / segments) * math.tau
                ca = math.cos(ang)
                sa = math.sin(ang)
                ry = ry_f if sa < 0 else ry_b

                px = ca * rx
                py = hcy + sa * ry
                pz = hz

                # Subtle sculpted eye socket hollow & cheekbone definition on front (-Y)
                if idx == 4 and sa < -0.55:
                    # Eye sockets around |ca| ~ 0.36
                    eye_mask = math.exp(-(((abs(ca) - 0.36) / 0.18) ** 2))
                    py += 0.010 * eye_mask
                elif idx == 3 and sa < -0.35:
                    # Sleek high cheekbones
                    cheek_mask = math.exp(-(((abs(ca) - 0.52) / 0.24) ** 2))
                    py -= 0.006 * cheek_mask

                v = self.bm.verts.new(Vector((px, py, pz)))
                ring.append(v)
                if w_jaw > 0.01:
                    self.vg_verts.setdefault("Head", []).append((v, 1.0 - w_jaw))
                    self.vg_verts.setdefault("Jaw", []).append((v, w_jaw))
                else:
                    self.vg_verts.setdefault("Head", []).append((v, 1.0))
            rings.append(ring)

        crown_cap = self.bm.verts.new(Vector((0.0, -0.002, 1.786)))
        self.vg_verts.setdefault("Head", []).append((crown_cap, 1.0))

        # Chin fan
        r0 = rings[0]
        for s in range(segments):
            s2 = (s + 1) % segments
            f = self.bm.faces.new((chin_cap, r0[s2], r0[s]))
            f.material_index = mat_skin
            f.smooth = True

        # Head rings
        for r_i in range(len(rings) - 1):
            rA, rB = rings[r_i], rings[r_i + 1]
            for s in range(segments):
                s2 = (s + 1) % segments
                f = self.bm.faces.new((rA[s], rA[s2], rB[s2], rB[s]))
                f.material_index = mat_skin
                f.smooth = True

        # Crown fan
        r_last = rings[-1]
        for s in range(segments):
            s2 = (s + 1) % segments
            f = self.bm.faces.new((r_last[s], r_last[s2], crown_cap))
            f.material_index = mat_skin
            f.smooth = True

        # Sculpted upper & lower plum lips on the front mouth contour
        self.add_ellipsoid((0.0, -0.106, 1.592), (0.022, 0.010, 0.0055), mat_lips, {"Head": 0.55, "Jaw": 0.45}, 10, 6)
        self.add_ellipsoid((0.0, -0.104, 1.584), (0.018, 0.009, 0.0050), mat_lips, {"Head": 0.35, "Jaw": 0.65}, 10, 6)

    def add_sculpted_hair_hood(self, center, rx, ry, z_apex, mat_index, segments=32, rings_count=10):
        """
        Builds a continuous sculpted hair cap with center-parting wave, widow's peak forehead hairline,
        temple sideburns coverage, and flowing nape contour — zero intersecting ellipsoid lumps or bald gaps.
        """
        cx, cy, _ = center
        top_v = self.bm.verts.new(Vector((cx, cy - 0.004, z_apex - 0.004)))
        self.vg_verts.setdefault("Head", []).append((top_v, 1.0))

        rings = []
        for r_i in range(1, rings_count + 1):
            t = r_i / float(rings_count)
            lat_rad = math.sin(t * math.pi * 0.54)
            # Slight inward tuck near bottom edge so hairline hugs the temples/nape cleanly
            edge_tuck = 1.0 - 0.04 * max(0.0, (t - 0.78) / 0.22)
            ring = []

            for s in range(segments):
                ang = (s / segments) * math.tau
                cos_a = math.cos(ang)
                sin_a = math.sin(ang)

                # df = 0 at front (-Y), +/-pi/2 at temples, +/-pi at back (+Y)
                df = math.atan2(cos_a, -sin_a)
                frontness = max(0.0, -sin_a)
                backness = max(0.0, sin_a)

                # Contoured hairline Z: arched forehead with subtle widow's peak, dipping over temples & nape
                widows_peak = 0.015 * math.exp(-((df / 0.22) ** 2))
                z_rim = 1.724 - 0.068 * (math.sin(df) ** 2) - 0.165 * (backness ** 1.35) - widows_peak

                # Sleek center-part furrow along forehead/brow fading smoothly at crown apex (no top notch!)
                crown_fade = math.sin(min(1.0, t / 0.32) * math.pi * 0.5)
                part_furrow = -0.009 * math.exp(-((df / 0.16) ** 2)) * crown_fade * (1.0 - t * 0.60)
                wave_lift = 0.007 * math.exp(-(((abs(df) - 0.45) / 0.26) ** 2)) * crown_fade * (1.0 - 0.35 * t)
                strand_flute = 0.0036 * math.cos(ang * 14.0) * math.sin(t * math.pi) * (1.0 - 0.45 * frontness)

                z_pos = z_apex - (z_apex - z_rim) * ((1.0 - math.cos(t * math.pi * 0.5)) ** (1.0 + 0.18 * backness)) + part_furrow + wave_lift
                r_mult = lat_rad * edge_tuck + strand_flute / max(rx, 0.05)

                px = cx + cos_a * rx * r_mult
                py = cy + sin_a * ry * r_mult
                v = self.bm.verts.new(Vector((px, py, z_pos)))
                ring.append(v)

                if t > 0.68 and backness > 0.35:
                    w_back = 0.32 * ((t - 0.68) / 0.32) * backness
                    self.vg_verts.setdefault("Head", []).append((v, 1.0 - w_back))
                    self.vg_verts.setdefault("Hair_Back_1", []).append((v, w_back))
                elif t > 0.72 and abs(cos_a) > 0.55:
                    w_side = 0.25 * ((t - 0.72) / 0.28) * abs(cos_a)
                    side_b = "Hair_L" if cos_a > 0 else "Hair_R"
                    self.vg_verts.setdefault("Head", []).append((v, 1.0 - w_side))
                    self.vg_verts.setdefault(side_b, []).append((v, w_side))
                else:
                    self.vg_verts.setdefault("Head", []).append((v, 1.0))

            rings.append(ring)

        # Triangle fan at apex
        first_ring = rings[0]
        for s in range(segments):
            s2 = (s + 1) % segments
            f = self.bm.faces.new((top_v, first_ring[s], first_ring[s2]))
            f.material_index = mat_index
            f.smooth = True

        # Quad strips down to hairline
        for r_i in range(len(rings) - 1):
            rA, rB = rings[r_i], rings[r_i + 1]
            for s in range(segments):
                s2 = (s + 1) % segments
                f = self.bm.faces.new((rA[s], rA[s2], rB[s2], rB[s]))
                f.material_index = mat_index
                f.smooth = True
        return rings

    def add_sculpted_witch_head(self, mat_skin, mat_lips, segments=24):
        """
        Builds a continuous sculpted dark-fantasy head from tapered chin up to crown,
        eliminating disjoint cheek spheres or bulbous jaw blobs, with recessed eye sockets & clean cheekbones.
        """
        # (z, center_y, rx, ry_front, ry_back, jaw_weight)
        head_profile = [
            (1.544, -0.088, 0.020, 0.026, 0.032, 0.90),  # pointed chin
            (1.568, -0.068, 0.044, 0.046, 0.056, 0.72),  # lower jaw / chin transition
            (1.596, -0.046, 0.068, 0.066, 0.078, 0.42),  # mouth / jawline
            (1.630, -0.024, 0.086, 0.086, 0.094, 0.12),  # cheekbone plane
            (1.668, -0.012, 0.096, 0.098, 0.096, 0.00),  # eye / brow bridge
            (1.712, -0.008, 0.096, 0.102, 0.096, 0.00),  # forehead
            (1.752, -0.004, 0.074, 0.084, 0.072, 0.00),  # upper crown
            (1.778, -0.002, 0.038, 0.044, 0.038, 0.00),  # dome taper
        ]

        chin_cap = self.bm.verts.new(Vector((0.0, -0.092, 1.540)))
        self.vg_verts.setdefault("Jaw", []).append((chin_cap, 1.0))

        rings = []
        for idx, (hz, hcy, rx, ry_f, ry_b, w_jaw) in enumerate(head_profile):
            ring = []
            for s in range(segments):
                ang = (s / segments) * math.tau
                ca = math.cos(ang)
                sa = math.sin(ang)
                ry = ry_f if sa < 0 else ry_b

                px = ca * rx
                py = hcy + sa * ry
                pz = hz

                # Subtle sculpted eye socket hollow & cheekbone definition on front (-Y)
                if idx == 4 and sa < -0.55:
                    # Eye sockets around |ca| ~ 0.36
                    eye_mask = math.exp(-(((abs(ca) - 0.36) / 0.18) ** 2))
                    py += 0.010 * eye_mask
                elif idx == 3 and sa < -0.35:
                    # Sleek high cheekbones
                    cheek_mask = math.exp(-(((abs(ca) - 0.52) / 0.24) ** 2))
                    py -= 0.006 * cheek_mask

                v = self.bm.verts.new(Vector((px, py, pz)))
                ring.append(v)
                if w_jaw > 0.01:
                    self.vg_verts.setdefault("Head", []).append((v, 1.0 - w_jaw))
                    self.vg_verts.setdefault("Jaw", []).append((v, w_jaw))
                else:
                    self.vg_verts.setdefault("Head", []).append((v, 1.0))
            rings.append(ring)

        crown_cap = self.bm.verts.new(Vector((0.0, -0.002, 1.786)))
        self.vg_verts.setdefault("Head", []).append((crown_cap, 1.0))

        # Chin fan
        r0 = rings[0]
        for s in range(segments):
            s2 = (s + 1) % segments
            f = self.bm.faces.new((chin_cap, r0[s2], r0[s]))
            f.material_index = mat_skin
            f.smooth = True

        # Head rings
        for r_i in range(len(rings) - 1):
            rA, rB = rings[r_i], rings[r_i + 1]
            for s in range(segments):
                s2 = (s + 1) % segments
                f = self.bm.faces.new((rA[s], rA[s2], rB[s2], rB[s]))
                f.material_index = mat_skin
                f.smooth = True

        # Crown fan
        r_last = rings[-1]
        for s in range(segments):
            s2 = (s + 1) % segments
            f = self.bm.faces.new((r_last[s], r_last[s2], crown_cap))
            f.material_index = mat_skin
            f.smooth = True

        # Sculpted upper & lower plum lips on the front mouth contour
        self.add_ellipsoid((0.0, -0.106, 1.592), (0.022, 0.010, 0.0055), mat_lips, {"Head": 0.55, "Jaw": 0.45}, 10, 6)
        self.add_ellipsoid((0.0, -0.104, 1.584), (0.018, 0.009, 0.0050), mat_lips, {"Head": 0.35, "Jaw": 0.65}, 10, 6)

    def add_hat_brim(self, center_z, inner_r, outer_r, thickness, mat_index, vg_center, vg_quadrants=None, segs=24, wave_z=0.028):
        """Builds a thick sculpted wavy witch-hat brim with optional directional brim bone weights."""
        c = Vector((0.0, 0.0, center_z))
        rings_top = []
        rings_bot = []
        radial_steps = [
            (inner_r, thickness * 0.65, 0.0),
            ((inner_r + outer_r) * 0.52, thickness * 0.45, 0.45),
            (outer_r, thickness * 0.22, 1.0),
        ]

        def assign_vert_weight(v, ang, outer_blend):
            if not vg_quadrants or outer_blend <= 0.05:
                self.vg_verts.setdefault(vg_center, []).append((v, 1.0))
                return
            cx = math.cos(ang)
            sy = math.sin(ang)
            # -Y is front, +Y is back, -X is right, +X is left
            w_center = 1.0 - 0.85 * outer_blend
            self.vg_verts.setdefault(vg_center, []).append((v, w_center))
            rem = 0.85 * outer_blend
            if abs(cx) >= abs(sy):
                qbone = vg_quadrants["L"] if cx > 0 else vg_quadrants["R"]
            else:
                qbone = vg_quadrants["Back"] if sy > 0 else vg_quadrants["Front"]
            self.vg_verts.setdefault(qbone, []).append((v, rem))

        for rad, half_h, blend in radial_steps:
            rt = []
            rb = []
            for s in range(segs):
                ang = (s / segs) * math.tau
                x = math.cos(ang) * rad
                y = math.sin(ang) * rad * 1.06
                droop = -0.025 * (blend ** 1.6) + math.sin(ang * 3.0 + 0.6) * wave_z * blend
                # Slight dramatic front curl up so her glowing eyes peek menacingly underneath!
                if y < 0:
                    droop += 0.032 * (-y / max(0.01, outer_r)) * blend
                vt = self.bm.verts.new(c + Vector((x, y, droop + half_h)))
                vb = self.bm.verts.new(c + Vector((x, y, droop - half_h)))
                assign_vert_weight(vt, ang, blend)
                assign_vert_weight(vb, ang, blend)
                rt.append(vt)
                rb.append(vb)
            rings_top.append(rt)
            rings_bot.append(rb)

        for ri in range(len(radial_steps) - 1):
            for s in range(segs):
                s2 = (s + 1) % segs
                ft = self.bm.faces.new((rings_top[ri][s], rings_top[ri][s2], rings_top[ri + 1][s2], rings_top[ri + 1][s]))
                fb = self.bm.faces.new((rings_bot[ri][s2], rings_bot[ri][s], rings_bot[ri + 1][s], rings_bot[ri + 1][s2]))
                ft.material_index = mat_index
                fb.material_index = mat_index
                ft.smooth = True
                fb.smooth = True

        # Outer rim Stitch
        outer_i = len(radial_steps) - 1
        for s in range(segs):
            s2 = (s + 1) % segs
            fo = self.bm.faces.new((rings_top[outer_i][s], rings_bot[outer_i][s], rings_bot[outer_i][s2], rings_top[outer_i][s2]))
            fi = self.bm.faces.new((rings_bot[0][s], rings_top[0][s], rings_top[0][s2], rings_bot[0][s2]))
            fo.material_index = mat_index
            fi.material_index = mat_index
            fo.smooth = True
            fi.smooth = True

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

        for vg_name, vw_list in self.vg_verts.items():
            vg = obj.vertex_groups.new(name=vg_name)
            acc = {}
            for v, w in vw_list:
                idx = vmap.get(v)
                if idx is not None:
                    acc[idx] = acc.get(idx, 0.0) + w
            for idx, w in acc.items():
                vg.add([idx], min(1.0, max(0.01, w)), "REPLACE")

        self.bm.free()

        obj.parent = arm_obj
        mod = obj.modifiers.new(name="Armature", type="ARMATURE")
        mod.object = arm_obj
        mod.use_vertex_groups = True
        return obj


# ==============================================================================
# PART 1: WITCH MINI-BOSS ("Morwenna, Coven Witch")
# ==============================================================================

def build_witch_armature():
    arm_data = bpy.data.armatures.new("Witch_MiniBoss_Armature_Data")
    arm_obj = bpy.data.objects.new("Witch_MiniBoss_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def make_bone(name, head, tail, parent=None, connected=False):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        if parent is not None:
            b.parent = parent
            b.use_connect = connected
        return b

    b_root = make_bone("Root", (0.0, 0.0, 0.0), (0.0, -0.25, 0.0))
    b_hips = make_bone("Hips", (0.0, 0.0, 0.92), (0.0, 0.0, 1.08), b_root)
    b_spine = make_bone("Spine", (0.0, 0.0, 1.08), (0.0, 0.01, 1.26), b_hips, True)
    b_chest = make_bone("Chest", (0.0, 0.01, 1.26), (0.0, 0.01, 1.47), b_spine, True)
    b_neck = make_bone("Neck", (0.0, 0.01, 1.47), (0.0, 0.0, 1.56), b_chest, True)
    b_head = make_bone("Head", (0.0, 0.0, 1.56), (0.0, 0.0, 1.76), b_neck, True)
    make_bone("Jaw", (0.0, -0.05, 1.58), (0.0, -0.14, 1.54), b_head)

    # Crooked Hat chain on Head
    b_hat1 = make_bone("Hat_Base", (0.0, 0.0, 1.72), (0.0, 0.02, 1.92), b_head)
    b_hat2 = make_bone("Hat_Mid", (0.0, 0.02, 1.92), (0.04, 0.10, 2.16), b_hat1, True)
    make_bone("Hat_Tip", (0.04, 0.10, 2.16), (0.12, 0.24, 2.34), b_hat2, True)

    # Hair bones
    b_hb1 = make_bone("Hair_Back_1", (0.0, 0.09, 1.66), (0.0, 0.16, 1.38), b_head)
    make_bone("Hair_Back_2", (0.0, 0.16, 1.38), (0.0, 0.20, 1.10), b_hb1, True)
    make_bone("Hair_L", (0.10, -0.03, 1.64), (0.14, -0.08, 1.34), b_head)
    make_bone("Hair_R", (-0.10, -0.03, 1.64), (-0.14, -0.08, 1.34), b_head)

    # Flowing Back Cloak
    b_clk1 = make_bone("Cloak_1", (0.0, 0.13, 1.44), (0.0, 0.24, 1.02), b_chest)
    make_bone("Cloak_2", (0.0, 0.24, 1.02), (0.0, 0.34, 0.42), b_clk1, True)

    # Tattered Skirt Control Bones
    make_bone("Skirt_Front", (0.0, -0.14, 0.92), (0.0, -0.22, 0.26), b_hips)
    make_bone("Skirt_Back", (0.0, 0.14, 0.92), (0.0, 0.26, 0.22), b_hips)
    make_bone("Skirt_L", (0.16, 0.0, 0.92), (0.28, 0.0, 0.24), b_hips)
    make_bone("Skirt_R", (-0.16, 0.0, 0.92), (-0.28, 0.0, 0.24), b_hips)

    # Arms (-X = Right arm holding Wand, +X = Left spell/claw hand)
    for side, sx in (("R", -1.0), ("L", 1.0)):
        b_sh = make_bone(f"Shoulder_{side}", (sx * 0.06, 0.01, 1.44), (sx * 0.18, 0.01, 1.44), b_chest)
        b_ua = make_bone(f"UpperArm_{side}", (sx * 0.18, 0.01, 1.44), (sx * 0.28, 0.02, 1.18), b_sh, True)
        b_la = make_bone(f"LowerArm_{side}", (sx * 0.28, 0.02, 1.18), (sx * 0.32, -0.10, 0.94), b_ua, True)
        b_hd = make_bone(f"Hand_{side}", (sx * 0.32, -0.10, 0.94), (sx * 0.34, -0.18, 0.84), b_la, True)

        if side == "R":
            # Gnarled Eldritch Wand extending forward (-Y) from Right Hand!
            b_wand = make_bone("Wand", (-0.33, -0.15, 0.88), (-0.35, -0.58, 1.10), b_hd)
            make_bone("Wand_Tip", (-0.35, -0.58, 1.10), (-0.36, -0.74, 1.18), b_wand, True)

        # Legs & Pointed Witch Boots
        b_ul = make_bone(f"UpperLeg_{side}", (sx * 0.10, 0.0, 0.90), (sx * 0.11, -0.01, 0.50), b_hips)
        b_ll = make_bone(f"LowerLeg_{side}", (sx * 0.11, -0.01, 0.50), (sx * 0.11, 0.01, 0.12), b_ul, True)
        make_bone(f"Foot_{side}", (sx * 0.11, 0.01, 0.12), (sx * 0.11, -0.18, 0.03), b_ll, True)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def add_witch_hat_geometry(builder, base_z, vg_base, vg_mid, vg_tip, vg_quadrants=None, include_monster_face=False, vg_jaw=None):
    """Sculpts the signature crooked dark-fantasy Coven Witch Hat (shared between worn hat & flying hat!)."""
    # Wide wavy dark-slate leather brim
    builder.add_hat_brim(base_z, 0.13, 0.44, 0.032, 2, vg_base, vg_quadrants=vg_quadrants, segs=28, wave_z=0.026)

    # Razor bronze rune tabs gripping the outer brim edge (makes spinning hat attacks look lethal!)
    for i in range(8):
        ang = (i / 8.0) * math.tau + math.pi / 8.0
        bx = math.cos(ang) * 0.425
        by = math.sin(ang) * 0.45
        q_vg = vg_base
        if vg_quadrants:
            if abs(math.cos(ang)) >= abs(math.sin(ang)):
                q_vg = vg_quadrants["L"] if math.cos(ang) > 0 else vg_quadrants["R"]
            else:
                q_vg = vg_quadrants["Back"] if math.sin(ang) > 0 else vg_quadrants["Front"]
        builder.add_tapered(
            (bx * 0.88, by * 0.88, base_z - 0.006),
            (bx * 1.12, by * 1.12, base_z - 0.016),
            0.028, 0.005, 3, q_vg, segments=6
        )

    # Crooked twisting witch cone spire
    cone_pts = [
        (0.00, 0.00, base_z + 0.00),
        (0.00, 0.01, base_z + 0.11),
        (0.01, 0.03, base_z + 0.24),
        (0.035, 0.08, base_z + 0.39),
        (0.075, 0.16, base_z + 0.52),
        (0.130, 0.26, base_z + 0.60),
        (0.175, 0.34, base_z + 0.55),
    ]
    cone_rads = [0.168, 0.145, 0.112, 0.078, 0.048, 0.024, 0.006]
    cone_vgs = [
        vg_base,
        vg_base,
        {vg_base: 0.45, vg_mid: 0.55},
        vg_mid,
        {vg_mid: 0.40, vg_tip: 0.60},
        vg_tip,
        vg_tip,
    ]
    builder.add_swept_tube(cone_pts, cone_rads, 2, cone_vgs, segments=18, cap_start=False, cap_end=True, wave_amp=0.03, wave_freq=4)

    # Coven Plum Velvet Hatband + Ornate Aged-Bronze Buckle + Mini Skull & Emerald Gem on front (-Y)
    band_pts = [(0.0, 0.0, base_z + 0.01), (0.0, 0.005, base_z + 0.085)]
    builder.add_swept_tube(band_pts, [0.173, 0.156], 1, vg_base, segments=20, cap_start=False, cap_end=False)

    # Front bronze buckle frame
    builder.add_box((0.0, -0.168, base_z + 0.052), (0.095, 0.024, 0.082), (-10, 0, 0), 3, vg_base, top_taper=0.92)
    # Glowing emerald jewel inside buckle
    builder.add_ellipsoid((0.0, -0.178, base_z + 0.052), (0.026, 0.016, 0.032), 8, vg_base, 10, 8)
    # Dangling glowing emerald charm at curled hat tip!
    builder.add_tapered((0.175, 0.34, base_z + 0.55), (0.185, 0.35, base_z + 0.48), 0.008, 0.008, 3, vg_tip, 6)
    builder.add_ellipsoid((0.188, 0.352, base_z + 0.455), (0.024, 0.024, 0.034), 8, vg_tip, 10, 8)

    if include_monster_face:
        jaw_vg = vg_jaw if vg_jaw else vg_base
        # Awakened Cursed Hat Face: fierce slanted glowing green spectral eyes above band!
        for sx in (-1.0, 1.0):
            builder.add_ellipsoid(
                (sx * 0.068, -0.138, base_z + 0.165),
                (0.036, 0.020, 0.022),
                8, vg_base, 10, 8, (12, sx * 22, sx * -16)
            )
            # Angry stitched leather brow fold
            builder.add_box(
                (sx * 0.068, -0.144, base_z + 0.188),
                (0.082, 0.025, 0.016),
                (10, sx * 24, sx * -14),
                0, vg_base
            )

        # Wicked jagged fanged maw opening under front brim/crown fold
        builder.add_ellipsoid((0.0, -0.148, base_z + 0.098), (0.095, 0.035, 0.032), 11, jaw_vg, 12, 8)
        for tx in (-0.066, -0.033, 0.0, 0.033, 0.066):
            # Upper fangs
            builder.add_tapered((tx, -0.165, base_z + 0.118), (tx * 0.92, -0.172, base_z + 0.085), 0.011, 0.002, 7, vg_base, 6)
            # Lower fangs on jaw bone
            if abs(tx) > 0.01:
                builder.add_tapered((tx * 0.85, -0.162, base_z + 0.072), (tx * 0.82, -0.170, base_z + 0.102), 0.009, 0.002, 7, jaw_vg, 6)


def build_witch_meshes(arm_obj, mats):
    # =========================================================================
    # 1. CORE BODY + ROBES + BOOTS + FACE + SIDE HAIR + GNARLED GREEN WAND
    # =========================================================================
    body = SkinnedMeshBuilder("Witch_Body", mats)

    # Slender hourglass Dark-Fantasy Corset & Ribcage
    body.add_swept_tube(
        [(0.0, 0.0, 0.90), (0.0, 0.0, 1.06), (0.0, -0.005, 1.24), (0.0, 0.005, 1.44)],
        [0.155, 0.118, 0.138, 0.152],
        1,  # Coven Plum corset bodice
        ["Hips", "Spine", "Chest", "Chest"],
        segments=18, cap_start=True, cap_end=True
    )
    # Dark obsidian outer corset side panels & bronze ritual lacing bars across front (-Y)
    body.add_ellipsoid((0.0, -0.03, 1.33), (0.142, 0.118, 0.105), 0, "Chest", 16, 10, (-8, 0, 0))
    for i, kz in enumerate((1.08, 1.16, 1.24, 1.32)):
        vg_k = "Spine" if i < 2 else "Chest"
        body.add_box((0.0, -0.128, kz), (0.11 - i * 0.006, 0.022, 0.016), (0, 0, 0), 3, vg_k)

    # Ritual Belt + Skull Clasp at Waist
    body.add_swept_tube([(0.0, 0.0, 0.93), (0.0, 0.0, 0.99)], [0.162, 0.148], 2, "Hips", segments=18, cap_start=False, cap_end=False)
    body.add_ellipsoid((0.0, -0.162, 0.96), (0.036, 0.028, 0.040), 7, "Hips", 10, 8)
    body.add_box((0.0, -0.158, 0.925), (0.038, 0.024, 0.026), (0, 0, 0), 7, "Hips")
    for sx in (-1.0, 1.0):
        body.add_ellipsoid((sx * 0.014, -0.184, 0.965), (0.008, 0.006, 0.008), 8, "Hips", 6, 5)

    # Multi-layered Tattered Gothic Witch Skirt (weighted across Hips + Skirt_Front/Back/L/R!)
    skirt_levels = [
        (0.93, 0.158, 0.0),
        (0.76, 0.215, 0.35),
        (0.56, 0.285, 0.70),
        (0.34, 0.365, 0.92),
        (0.18, 0.425, 1.00),
    ]
    segs = 24
    skirt_rings = []
    for lz, lrad, sblend in skirt_levels:
        ring = []
        for s in range(segs):
            ang = (s / segs) * math.tau
            jag = math.sin(ang * 7.0) * 0.028 * sblend + math.cos(ang * 5.0) * 0.018 * sblend
            rx = math.cos(ang) * (lrad + jag)
            ry = math.sin(ang) * (lrad * 1.08 + jag)
            zz = lz + (math.sin(ang * 9.0) * 0.038 if sblend > 0.9 else 0.0)
            v = body.bm.verts.new(Vector((rx, ry, zz)))
            ring.append(v)

            w_hips = 1.0 - 0.85 * sblend
            body.vg_verts.setdefault("Hips", []).append((v, w_hips))
            if sblend > 0.02:
                rem = 0.85 * sblend
                cx, sy = math.cos(ang), math.sin(ang)
                if abs(cx) >= abs(sy):
                    sb = "Skirt_L" if cx > 0 else "Skirt_R"
                else:
                    sb = "Skirt_Back" if sy > 0 else "Skirt_Front"
                body.vg_verts.setdefault(sb, []).append((v, rem))
        skirt_rings.append(ring)

    for ri in range(len(skirt_rings) - 1):
        for s in range(segs):
            s2 = (s + 1) % segs
            f = body.bm.faces.new((skirt_rings[ri][s], skirt_rings[ri][s2], skirt_rings[ri + 1][s2], skirt_rings[ri + 1][s]))
            f.material_index = 0 if ri < 3 else 1  # Obsidian robe grading into dark Coven Plum hem!
            f.smooth = True

    # Flowing Back Witch Cape / Cloak
    cloak_widths = [0.20, 0.27, 0.34, 0.42]
    cloak_ys = [0.13, 0.20, 0.28, 0.36]
    cloak_zs = [1.44, 1.14, 0.76, 0.32]
    cloak_vgs = ["Chest", "Cloak_1", {"Cloak_1": 0.4, "Cloak_2": 0.6}, "Cloak_2"]
    c_cols = 9
    c_grid = []
    for r_i, (cw, cy, cz, cvg) in enumerate(zip(cloak_widths, cloak_ys, cloak_zs, cloak_vgs)):
        row = []
        for c_i in range(c_cols):
            u = (c_i / (c_cols - 1)) * 2.0 - 1.0
            px = u * cw
            py = cy - (1.0 - u * u) * 0.045
            pz = cz + (math.sin(c_i * 2.4) * 0.035 if r_i == 3 else 0.0)
            v = body.bm.verts.new(Vector((px, py, pz)))
            row.append(v)
            if isinstance(cvg, dict):
                for bn, bw in cvg.items():
                    body.vg_verts.setdefault(bn, []).append((v, bw))
            else:
                body.vg_verts.setdefault(cvg, []).append((v, 1.0))
        c_grid.append(row)
    for r_i in range(len(c_grid) - 1):
        for c_i in range(c_cols - 1):
            f = body.bm.faces.new((c_grid[r_i][c_i], c_grid[r_i][c_i + 1], c_grid[r_i + 1][c_i + 1], c_grid[r_i + 1][c_i]))
            f.material_index = 0
            f.smooth = True

    # High Collar behind Neck
    for c_ang_deg in range(-145, -34, 22):
        a1 = math.radians(c_ang_deg + 180)
        cx = math.cos(a1) * 0.145
        cy = math.sin(a1) * 0.135
        body.add_box((cx, cy, 1.51), (0.065, 0.022, 0.13), (18, 0, c_ang_deg + 90), 1, "Chest", top_taper=1.25)

    # Neck & Sculpted Eerie Pale Witch Head
    body.add_tapered((0.0, 0.006, 1.45), (0.0, -0.002, 1.58), 0.052, 0.044, 4, "Neck", 12)
    body.add_sculpted_witch_head(mat_skin=4, mat_lips=1, segments=24)
    # Sleek hooked witch nose (-Y front!) sitting cleanly on bridge
    body.add_swept_tube(
        [(0.0, -0.104, 1.662), (0.0, -0.136, 1.638), (0.0, -0.142, 1.620)],
        [0.013, 0.010, 0.0045],
        4, "Head", segments=8
    )

    # Subtle pointed witch ears beneath side hair
    for sx in (-1.0, 1.0):
        body.add_tapered(
            (sx * 0.092, -0.004, 1.652),
            (sx * 0.118, 0.014, 1.676),
            0.014, 0.003, 4, "Head", segments=7
        )

    # Nape & under-hat temple hair base (fits cleanly below the hat brim at z=1.735 while filling cheek/neck shadow!)
    body.add_ellipsoid((0.0, 0.030, 1.628), (0.104, 0.096, 0.082), 5, "Head", 16, 10)
    for sx in (-1.0, 1.0):
        body.add_ellipsoid((sx * 0.084, -0.014, 1.656), (0.030, 0.046, 0.056), 5, "Head", 10, 8)

    # Flowing Silver-Ash Side & Back Hair Ribbons (flat stylized sheets, visible both under hat AND without hat!)
    for side, sx in (("R", -1.0), ("L", 1.0)):
        # Primary face-framing ribbon curving softly behind cheekbones
        body.add_hair_ribbon(
            [
                (sx * 0.096, -0.034, 1.695),
                (sx * 0.114, -0.052, 1.602),
                (sx * 0.118, -0.058, 1.488),
                (sx * 0.106, -0.048, 1.368),
                (sx * 0.090, -0.032, 1.258),
            ],
            [0.030, 0.032, 0.026, 0.018, 0.006],
            [0.012, 0.013, 0.011, 0.008, 0.003],
            5, ["Head", f"Hair_{side}", f"Hair_{side}", f"Hair_{side}", f"Hair_{side}"], segments=10
        )
        # Secondary layered ribbon framing the ear/collarbone
        body.add_hair_ribbon(
            [
                (sx * 0.092, 0.016, 1.678),
                (sx * 0.120, 0.022, 1.562),
                (sx * 0.124, 0.034, 1.425),
                (sx * 0.108, 0.046, 1.285),
            ],
            [0.036, 0.038, 0.028, 0.008],
            [0.013, 0.014, 0.010, 0.003],
            5, ["Head", f"Hair_{side}", f"Hair_{side}", f"Hair_{side}"], segments=10
        )
    # Rich layered back hair cascade (5 overlapping wide tapered hair ribbons)
    for hx, z_end, y_push in (
        (-0.084, 1.18, 0.185),
        (-0.042, 1.10, 0.210),
        (0.000,  1.06, 0.220),
        (0.042,  1.10, 0.210),
        (0.084,  1.18, 0.185),
    ):
        body.add_hair_ribbon(
            [
                (hx, 0.072, 1.672),
                (hx * 1.18, 0.126, 1.520),
                (hx * 1.32, 0.168, 1.320),
                (hx * 1.36, y_push, z_end),
            ],
            [0.046, 0.052, 0.040, 0.010],
            [0.015, 0.016, 0.012, 0.004],
            5, ["Head", "Hair_Back_1", "Hair_Back_1", "Hair_Back_2"], segments=10
        )

    # Arms, Flared Tattered Witch Sleeves & Bony Clawed Hands
    for side, sx in (("R", -1.0), ("L", 1.0)):
        # Upper sleeve
        body.add_tapered((sx * 0.17, 0.01, 1.44), (sx * 0.28, 0.02, 1.18), 0.058, 0.050, 0, f"UpperArm_{side}", 12)
        # Dramatic flared bell-sleeve cuff on LowerArm
        body.add_tapered((sx * 0.28, 0.02, 1.18), (sx * 0.32, -0.10, 0.95), 0.050, 0.086, 0, f"LowerArm_{side}", 12)
        body.add_tapered((sx * 0.31, -0.07, 1.00), (sx * 0.33, -0.11, 0.92), 0.088, 0.098, 1, f"LowerArm_{side}", 12)
        # Pale bony witch hand + long dark-clawed fingers
        body.add_ellipsoid((sx * 0.33, -0.13, 0.90), (0.034, 0.044, 0.028), 4, f"Hand_{side}", 10, 8)
        for fi, foff in enumerate((-0.018, 0.0, 0.018)):
            body.add_tapered(
                (sx * (0.33 + foff * 0.5), -0.16, 0.89),
                (sx * (0.34 + foff), -0.21, 0.84 - abs(foff) * 0.3),
                0.010, 0.003, 4, f"Hand_{side}", 6
            )

        # Legs & Buckled Pointed Witch Boots
        body.add_tapered((sx * 0.10, 0.0, 0.90), (sx * 0.11, -0.01, 0.50), 0.072, 0.054, 2, f"UpperLeg_{side}", 10)
        body.add_tapered((sx * 0.11, -0.01, 0.50), (sx * 0.11, 0.01, 0.12), 0.056, 0.044, 2, f"LowerLeg_{side}", 10)
        # Curled pointed witch boot + bronze ankle buckle
        body.add_swept_tube(
            [
                (sx * 0.11, 0.02, 0.11),
                (sx * 0.11, -0.08, 0.055),
                (sx * 0.11, -0.18, 0.035),
                (sx * 0.11, -0.23, 0.068),
            ],
            [0.050, 0.044, 0.026, 0.007],
            2, f"Foot_{side}", segments=10
        )
        body.add_box((sx * 0.11, -0.055, 0.13), (0.095, 0.085, 0.028), (-12, 0, 0), 3, f"LowerLeg_{side}")

    # GNARLED TWISTED ELDRITCH WAND IN RIGHT HAND (-X) -> POWER 1: GREEN MAGIC!
    wand_pts = [
        (-0.325, -0.08, 0.84),
        (-0.332, -0.18, 0.90),
        (-0.348, -0.32, 0.97),
        (-0.336, -0.46, 1.04),
        (-0.352, -0.60, 1.11),
    ]
    wand_rads = [0.026, 0.022, 0.018, 0.015, 0.022]
    body.add_swept_tube(wand_pts, wand_rads, 6, "Wand", segments=10)
    # Bronze rune rings & mini skull pommel on wand
    body.add_ellipsoid((-0.324, -0.065, 0.832), (0.028, 0.028, 0.028), 7, "Wand", 8, 6)
    body.add_ellipsoid((-0.335, -0.21, 0.915), (0.025, 0.025, 0.018), 3, "Wand", 10, 6, (28, 0, 0))
    body.add_ellipsoid((-0.350, -0.58, 1.10), (0.028, 0.028, 0.022), 3, "Wand", 10, 6, (28, 0, 0))

    # Clawed wooden prongs cradling the Blazing Emerald Magic Crystal at Wand_Tip!
    for c_i in range(3):
        ang = (c_i / 3.0) * math.tau
        ox = math.cos(ang) * 0.036
        oz = math.sin(ang) * 0.036
        body.add_swept_tube(
            [(-0.352, -0.59, 1.105), (-0.356 + ox, -0.67, 1.145 + oz), (-0.358 + ox * 0.45, -0.74, 1.182 + oz * 0.45)],
            [0.011, 0.008, 0.003],
            6, "Wand_Tip", segments=6
        )
    # Blazing Emerald Brew-Crystal Core + Orbiting Green Magic Halo at Wand_Tip!
    body.add_ellipsoid((-0.356, -0.685, 1.155), (0.034, 0.056, 0.034), 8, "Wand_Tip", 12, 10, (26, 0, 0))
    for r_i in range(8):
        ang = (r_i / 8.0) * math.tau
        body.add_ellipsoid(
            (-0.356 + math.cos(ang) * 0.055, -0.685, 1.155 + math.sin(ang) * 0.055),
            (0.009, 0.012, 0.009),
            8, "Wand_Tip", 6, 5
        )

    body.finalize(arm_obj)

    # =========================================================================
    # 2. INTACT GLOWING EMERALD WITCH EYES (Hidden <= 25% HP)
    # =========================================================================
    eyes = SkinnedMeshBuilder("Witch_Eyes_Intact", mats)
    for sx in (-1.0, 1.0):
        eyes.add_ellipsoid((sx * 0.036, -0.096, 1.666), (0.016, 0.010, 0.011), 8, "Head", 10, 8, (0, sx * -10, sx * -8))
        eyes.add_box((sx * 0.038, -0.102, 1.682), (0.038, 0.012, 0.0065), (0, sx * -14, sx * -8), 0, "Head")
    eyes.finalize(arm_obj)

    # =========================================================================
    # 3. INTACT COVEN MANTLE & POTION VIALS (Hidden <= 75% HP -> Stage 1)
    # =========================================================================
    mantle = SkinnedMeshBuilder("Witch_Mantle_Intact", mats)
    for side, sx in (("R", -1.0), ("L", 1.0)):
        # Layered dark-plum & bronze coven shoulder pauldron
        mantle.add_box((sx * 0.19, 0.01, 1.46), (0.14, 0.17, 0.065), (0, sx * -22, 0), 1, f"Shoulder_{side}", top_taper=0.78)
        mantle.add_box((sx * 0.21, 0.01, 1.49), (0.11, 0.14, 0.035), (0, sx * -24, 0), 3, f"Shoulder_{side}", top_taper=0.72)
        # Crow-bone / bronze shoulder spikes
        mantle.add_tapered((sx * 0.22, 0.0, 1.50), (sx * 0.30, 0.02, 1.60), 0.018, 0.003, 7, f"Shoulder_{side}", 6)
    # Glowing Emerald & Hex-Violet Potion Flasks hanging on her hip belt!
    mantle.add_ellipsoid((-0.165, -0.06, 0.90), (0.034, 0.034, 0.044), 8, "Hips", 10, 8)
    mantle.add_tapered((-0.165, -0.06, 0.94), (-0.165, -0.06, 0.97), 0.014, 0.018, 3, "Hips", 8)
    mantle.add_ellipsoid((0.165, -0.05, 0.90), (0.030, 0.030, 0.042), 9, "Hips", 10, 8)
    mantle.add_tapered((0.165, -0.05, 0.94), (0.165, -0.05, 0.97), 0.013, 0.017, 3, "Hips", 8)
    mantle.finalize(arm_obj)

    # =========================================================================
    # 4. WORN CROOKED WITCH HAT ON HEAD (Hidden/Detached <= 50% HP when thrown!)
    # =========================================================================
    hat_worn = SkinnedMeshBuilder("Witch_Hat_Worn", mats)
    add_witch_hat_geometry(
        hat_worn,
        base_z=1.735,
        vg_base="Hat_Base",
        vg_mid="Hat_Mid",
        vg_tip="Hat_Tip",
        vg_quadrants=None,
        include_monster_face=False,
    )
    hat_worn.finalize(arm_obj)

    # =========================================================================
    # 5. STAGE 1 (<= 75% HP): TORN MANTLE, SHATTERED VIALS & BLEEDING GASHES
    # =========================================================================
    st1 = SkinnedMeshBuilder("Witch_Stage1_TornRobes", mats)
    # Left shoulder cracked remnant only (Right shoulder pauldron ripped clean off!)
    st1.add_box((0.18, 0.01, 1.45), (0.09, 0.12, 0.045), (12, -28, -10), 1, "Shoulder_L", top_taper=0.75)
    # Bleeding slash wound across exposed right shoulder & upper chest
    st1.add_ellipsoid((-0.15, -0.05, 1.42), (0.055, 0.045, 0.065), 11, "Chest", 10, 8, (18, 22, 0))
    st1.add_box((-0.13, -0.08, 1.40), (0.14, 0.022, 0.026), (12, 28, -24), 10, "Chest")
    st1.add_tapered((-0.15, -0.09, 1.38), (-0.16, -0.11, 1.24), 0.016, 0.006, 10, "Chest", 6)
    # Shattered hip potion neck + glowing emerald potion spill down right hip!
    st1.add_tapered((-0.165, -0.06, 0.93), (-0.165, -0.06, 0.97), 0.018, 0.018, 3, "Hips", 8)
    st1.add_tapered((-0.175, -0.07, 0.91), (-0.215, -0.10, 0.68), 0.026, 0.008, 8, "Hips", 8)
    # Ribcage diagonal slash
    st1.add_box((0.08, -0.122, 1.18), (0.15, 0.022, 0.024), (0, -22, 18), 10, "Spine")
    st1.finalize(arm_obj)

    # =========================================================================
    # 6. STAGE 2 (<= 50% HP — HAT THROWN!): UNBOUND FLOWING WITCH HAIR & HEX FISSURES
    # =========================================================================
    st2 = SkinnedMeshBuilder("Witch_Stage2_UnboundHairAndCracks", mats)

    # Seamless sculpted hair hood covering crown, center-part, widow's peak hairline, temples & nape
    st2.add_sculpted_hair_hood((0.0, -0.008, 1.660), rx=0.122, ry=0.136, z_apex=1.808, mat_index=5, segments=32, rings_count=10)

    # Sculpted parted curtain bangs & temple sweeps framing cheekbones cleanly (no sausage tubes!)
    for side, sx in (("R", -1.0), ("L", 1.0)):
        st2.add_hair_ribbon(
            [
                (sx * 0.014, -0.124, 1.734),
                (sx * 0.068, -0.116, 1.716),
                (sx * 0.106, -0.084, 1.672),
                (sx * 0.119, -0.054, 1.598),
                (sx * 0.114, -0.040, 1.500),
            ],
            [0.024, 0.032, 0.034, 0.026, 0.007],
            [0.010, 0.013, 0.013, 0.010, 0.003],
            5, ["Head", "Head", "Head", f"Hair_{side}", f"Hair_{side}"], segments=10
        )
        # Wind-swept outer temple crest sweeping cleanly back behind ears into the mane
        st2.add_hair_ribbon(
            [
                (sx * 0.062, -0.078, 1.736),
                (sx * 0.116, -0.026, 1.698),
                (sx * 0.138, 0.046, 1.620),
                (sx * 0.138, 0.122, 1.490),
            ],
            [0.028, 0.038, 0.034, 0.009],
            [0.012, 0.014, 0.012, 0.004],
            5, ["Head", "Head", f"Hair_{side}", f"Hair_{side}"], segments=10
        )

    # Overlapping wide layered back mane ribbons flowing smoothly from lower crown down shoulders
    back_crown_ribbons = [
        (0.000,  0.075, 1.730,  0.000, 0.155, 1.670,  0.000, 0.228, 1.530,  0.000, 0.258, 1.350, 0.058),
        (-0.046, 0.066, 1.724, -0.078, 0.142, 1.662, -0.104, 0.214, 1.520, -0.118, 0.242, 1.345, 0.052),
        (0.046,  0.066, 1.724,  0.078, 0.142, 1.662,  0.104, 0.214, 1.520,  0.118, 0.242, 1.345, 0.052),
        (-0.088, 0.036, 1.708, -0.126, 0.108, 1.644, -0.152, 0.175, 1.505, -0.160, 0.205, 1.340, 0.044),
        (0.088,  0.036, 1.708,  0.126, 0.108, 1.644,  0.152, 0.175, 1.505,  0.160, 0.205, 1.340, 0.044),
        (-0.026, 0.088, 1.688, -0.056, 0.172, 1.595, -0.078, 0.238, 1.430, -0.088, 0.268, 1.245, 0.048),
        (0.026,  0.088, 1.688,  0.056, 0.172, 1.595,  0.078, 0.238, 1.430,  0.088, 0.268, 1.245, 0.048),
    ]
    for x0, y0, z0, x1, y1, z1, x2, y2, z2, x3, y3, z3, w_mid in back_crown_ribbons:
        st2.add_hair_ribbon(
            [(x0, y0, z0), (x1, y1, z1), (x2, y2, z2), (x3, y3, z3)],
            [w_mid * 0.65, w_mid, w_mid * 0.78, 0.008],
            [0.013, 0.016, 0.012, 0.004],
            5, ["Head", "Head", "Hair_Back_1", "Hair_Back_2"], segments=10
        )

    # Fitted Dark-Fantasy Witch Hair Circlet hugging the hood contour cleanly (zero floating gap!)
    circlet_pts = []
    circlet_t = 0.72
    circlet_lat = math.sin(circlet_t * math.pi * 0.54)
    for c_i in range(19):
        ang = math.radians(-108 + (c_i / 18.0) * 216.0) - math.pi * 0.5
        ca = math.cos(ang)
        sa = math.sin(ang)
        df = math.atan2(ca, -sa)
        frontness = max(0.0, -sa)
        backness = max(0.0, sa)
        widows_peak = 0.015 * math.exp(-((df / 0.22) ** 2))
        z_rim = 1.724 - 0.068 * (math.sin(df) ** 2) - 0.165 * (backness ** 1.35) - widows_peak
        cz = 1.808 - (1.808 - z_rim) * ((1.0 - math.cos(circlet_t * math.pi * 0.5)) ** (1.0 + 0.18 * backness)) + 0.004
        cx = ca * (0.122 * circlet_lat + 0.0045)
        cy = -0.008 + sa * (0.136 * circlet_lat + 0.0045)
        circlet_pts.append((cx, cy, cz))
    st2.add_swept_tube(circlet_pts, [0.0048] * len(circlet_pts), 3, "Head", segments=6, cap_start=True, cap_end=True)
    # Sharp bronze crest + small glowing emerald soul-link stone cleanly seated at center part
    st2.add_box((0.0, -0.131, 1.748), (0.024, 0.009, 0.028), (-16, 0, 0), 3, "Head", top_taper=0.32)
    st2.add_ellipsoid((0.0, -0.135, 1.746), (0.008, 0.0055, 0.011), 8, "Head", 8, 6)

    # Glowing green & violet hex-fissures cracking open across her chest & casting arms!
    fissures = [
        ((0.0, -0.132, 1.33), (0.024, 0.024, 0.18), (0, 18, 0), 8, "Chest"),
        ((-0.06, -0.126, 1.29), (0.12, 0.022, 0.020), (0, -28, 12), 8, "Chest"),
        ((0.06, -0.126, 1.27), (0.12, 0.022, 0.020), (0, 26, -12), 9, "Chest"),
        ((-0.30, -0.04, 1.06), (0.022, 0.022, 0.16), (24, 0, 10), 8, "LowerArm_R"),
        ((0.30, -0.04, 1.06), (0.022, 0.022, 0.16), (24, 0, -10), 9, "LowerArm_L"),
    ]
    for pos, sz, rot, m_idx, vg in fissures:
        st2.add_box(pos, sz, rot, m_idx, vg)
    st2.finalize(arm_obj)

    # =========================================================================
    # 7. STAGE 3 (<= 25% HP): HEX-BURNED FRENZY — WEEPING SOCKETS, SCARS & THORNS
    # =========================================================================
    st3 = SkinnedMeshBuilder("Witch_Stage3_HexBurnedFrenzy", mats)
    for sx in (-1.0, 1.0):
        # Contoured hollow scorched sockets + slim glowing hex tears hugging the eye sockets cleanly
        st3.add_ellipsoid((sx * 0.036, -0.095, 1.666), (0.016, 0.009, 0.011), 11, "Head", 10, 8, (0, sx * 12, sx * -10))
        st3.add_tapered((sx * 0.036, -0.100, 1.656), (sx * 0.042, -0.103, 1.602), 0.005, 0.0018, 8 if sx < 0 else 10, "Head", 6)
    # Sleek thin battle scar across cheek/bridge hugging the sculpted face contour
    st3.add_box((0.022, -0.102, 1.640), (0.070, 0.008, 0.006), (0, 26, -12), 10, "Head")
    # Erupting Cursed Emerald Crystal Thorns from her upper back!
    thorn_specs = [
        ((-0.09, 0.11, 1.40), (-0.24, 0.28, 1.66)),
        ((0.09, 0.11, 1.40), (0.24, 0.28, 1.66)),
        ((0.0, 0.12, 1.32), (0.0, 0.32, 1.56)),
    ]
    for p0, p1 in thorn_specs:
        st3.add_tapered(p0, p1, 0.028, 0.004, 8, "Chest", 6)
    st3.finalize(arm_obj)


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


def create_witch_animations(arm_obj):
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    actions = []

    # 1. Witch_Idle (0..48 loop): eerie poised witch sway, wand poised forward, cloak & hat tip breathing
    act_idle = bpy.data.actions.new("Witch_Idle")
    arm_obj.animation_data.action = act_idle
    for f, hz, ch_rx, hd_rz, arm_r, arm_l, clk_rx, hat_rz in (
        (0,  0.00,  2, -3, (-18, 0, 14), (-14, 0, -14),  6, -5),
        (24, 0.04, -3,  4, (-28, 0, 20), (-22, 0, -20), 14,  6),
        (48, 0.00,  2, -3, (-18, 0, 14), (-14, 0, -14),  6, -5),
    ):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Hips", (0, 0, hz))
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (-ch_rx, 0, hd_rz))
        set_rot(arm_obj, "UpperArm_R", arm_r)
        set_rot(arm_obj, "LowerArm_R", (-24, 0, 8))
        set_rot(arm_obj, "UpperArm_L", arm_l)
        set_rot(arm_obj, "LowerArm_L", (-20, 0, -8))
        set_rot(arm_obj, "Cloak_1", (clk_rx, 0, 0))
        set_rot(arm_obj, "Cloak_2", (clk_rx * 1.2, 0, 0))
        set_rot(arm_obj, "Hat_Mid", (0, 0, hat_rz))
        set_rot(arm_obj, "Hat_Tip", (0, 0, hat_rz * 1.4))
        key_all(arm_obj, f)
    actions.append(act_idle)

    # 2. Witch_Walk (0..28 loop): sinister gliding stalk forward, skirt & cloak billowing
    act_walk = bpy.data.actions.new("Witch_Walk")
    arm_obj.animation_data.action = act_walk
    walk_keys = [
        (0,  0.01,  22, -22, -16,  16,  6),
        (7,  0.05,   0,   0,   0,   0,  0),
        (14, 0.01, -22,  22,  16, -16, -6),
        (21, 0.05,   0,   0,   0,   0,  0),
        (28, 0.01,  22, -22, -16,  16,  6),
    ]
    for f, hz, ll, lr, al, ar, srz in walk_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Hips", (0, 0, hz))
        set_rot(arm_obj, "Spine", (-6, 0, srz))
        set_rot(arm_obj, "Head", (5, 0, -srz))
        set_rot(arm_obj, "UpperLeg_L", (ll, 0, 0))
        set_rot(arm_obj, "UpperLeg_R", (lr, 0, 0))
        set_rot(arm_obj, "Skirt_Front", (min(0, -abs(ll) * 0.45) - 6, 0, 0))
        set_rot(arm_obj, "Skirt_Back", (14 + abs(ll) * 0.35, 0, 0))
        set_rot(arm_obj, "Cloak_1", (20, 0, -srz))
        set_rot(arm_obj, "Cloak_2", (26, 0, -srz * 1.3))
        set_rot(arm_obj, "UpperArm_R", (-24 + ar * 0.35, 0, 16))
        set_rot(arm_obj, "LowerArm_R", (-20, 0, 6))
        set_rot(arm_obj, "UpperArm_L", (-16 + al, 0, -16))
        set_rot(arm_obj, "LowerArm_L", (-18, 0, -8))
        key_all(arm_obj, f)
    actions.append(act_walk)

    # 3. Witch_Cast_GreenMagic (0..26): Power 1 — raises wand high -> thrusts wand directly forward (-Y)!
    act_green = bpy.data.actions.new("Witch_Cast_GreenMagic")
    arm_obj.animation_data.action = act_green
    green_keys = [
        (0,   0,  0,   (-18, 0, 14),   (-24, 0, 8),   (-14, 0, -14),  0),
        (8,   8,  16,  (-78, 18, 36),  (-36, 0, 16),  (-44, 0, -28), 14),
        (13, -10, -18, (-58, -8, 12),  (18, 0, -6),   (-32, 0, -38), 20),
        (19, -6,  -12, (-52, -6, 14),  (12, 0, -4),   (-24, 0, -30), 10),
        (26,  0,  0,   (-18, 0, 14),   (-24, 0, 8),   (-14, 0, -14),  0),
    ]
    for f, ch_rx, ch_rz, ua_r, la_r, ua_l, jw in green_keys:
        reset_pose(arm_obj)
        set_rot(arm_obj, "Chest", (ch_rx, 0, ch_rz))
        set_rot(arm_obj, "Head", (-ch_rx * 0.5, 0, -ch_rz * 0.7))
        set_rot(arm_obj, "Jaw", (jw, 0, 0))
        set_rot(arm_obj, "UpperArm_R", ua_r)
        set_rot(arm_obj, "LowerArm_R", la_r)
        set_rot(arm_obj, "UpperArm_L", ua_l)
        set_rot(arm_obj, "Cloak_1", (18 + abs(ch_rx), 0, -ch_rz * 0.5))
        key_all(arm_obj, f)
    actions.append(act_green)

    # 4. Witch_Throw_Hat (0..32): Power 2 Unlock at <= 50% HP — reaches up to hat brim & hurls it forward/skyward!
    act_throw = bpy.data.actions.new("Witch_Throw_Hat")
    arm_obj.animation_data.action = act_throw
    throw_keys = [
        (0,  0.00,  0,   0,   (-14, 0, -14),  (-20, 0, -8),  (-18, 0, 14), 0),
        (9,  -0.04, 8,  -16,  (-115, 0, 18),  (-48, 0, 22),  (-36, 0, 26), 16),
        (16, 0.07, -12,  24,  (-68, 0, -36),  (12, 0, -8),   (-72, 0, 30), 26),
        (23, 0.03, -6,   14,  (-48, 0, -28),  (-8, 0, -8),   (-52, 0, 22), 16),
        (32, 0.00,  0,   0,   (-14, 0, -14),  (-20, 0, -8),  (-18, 0, 14), 0),
    ]
    for f, hz, ch_rx, ch_rz, ua_l, la_l, ua_r, jw in throw_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Hips", (0, 0, hz))
        set_rot(arm_obj, "Chest", (ch_rx, 0, ch_rz))
        set_rot(arm_obj, "Head", (6 if f in (9, 16) else 0, 0, -ch_rz * 0.5))
        set_rot(arm_obj, "Jaw", (jw, 0, 0))
        set_rot(arm_obj, "UpperArm_L", ua_l)
        set_rot(arm_obj, "LowerArm_L", la_l)
        set_rot(arm_obj, "UpperArm_R", ua_r)
        set_rot(arm_obj, "Cloak_1", (24, 0, -ch_rz * 0.6))
        key_all(arm_obj, f)
    actions.append(act_throw)

    # 5. Witch_Command_Hat (0..28): sweeps both wand & claw forward/overhead to command Flying Hat dive!
    act_cmd = bpy.data.actions.new("Witch_Command_Hat")
    arm_obj.animation_data.action = act_cmd
    cmd_keys = [
        (0,   0,   (-18, 0, 14),   (-14, 0, -14),  0),
        (10,  10,  (-92, 0, 34),   (-88, 0, -34),  22),
        (18, -10,  (-56, -12, 10), (-52, 12, -10), 16),
        (28,  0,   (-18, 0, 14),   (-14, 0, -14),  0),
    ]
    for f, ch_rx, ua_r, ua_l, jw in cmd_keys:
        reset_pose(arm_obj)
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (-ch_rx * 0.6, 0, 0))
        set_rot(arm_obj, "Jaw", (jw, 0, 0))
        set_rot(arm_obj, "UpperArm_R", ua_r)
        set_rot(arm_obj, "LowerArm_R", (-14, 0, 6))
        set_rot(arm_obj, "UpperArm_L", ua_l)
        set_rot(arm_obj, "LowerArm_L", (-14, 0, -6))
        set_rot(arm_obj, "Cloak_1", (22, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_cmd)

    # 6. Witch_Melee_Slash (0..22): close-range wand hex-whip slash across front (-Y)
    act_melee = bpy.data.actions.new("Witch_Melee_Slash")
    arm_obj.animation_data.action = act_melee
    for f, ch_rz, ua_r, la_r in (
        (0,   0,   (-18, 0, 14),   (-24, 0, 8)),
        (7,   24,  (-64, 18, 48),  (-28, 0, 16)),
        (13, -28,  (-52, -24, -26),(12, 0, -8)),
        (22,  0,   (-18, 0, 14),   (-24, 0, 8)),
    ):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Chest", (-8 if f == 13 else 0, 0, ch_rz))
        set_rot(arm_obj, "Head", (0, 0, -ch_rz * 0.6))
        set_rot(arm_obj, "UpperArm_R", ua_r)
        set_rot(arm_obj, "LowerArm_R", la_r)
        key_all(arm_obj, f)
    actions.append(act_melee)

    # 7. Witch_TakeHit (0..14)
    act_hit = bpy.data.actions.new("Witch_TakeHit")
    arm_obj.animation_data.action = act_hit
    for f, ch_rx, hd_rz in ((0, 0, 0), (4, 14, 16), (14, 0, 0)):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (ch_rx * 0.8, 0, hd_rz))
        set_rot(arm_obj, "UpperArm_R", (-24, 0, 26))
        set_rot(arm_obj, "UpperArm_L", (-24, 0, -26))
        key_all(arm_obj, f)
    actions.append(act_hit)

    # 8. Witch_Death (0..42): grounded dramatic knees-buckle & backward collapse onto the floor
    # Note: Hips bone points straight up (+Z world), so bone-local Y is vertical (+Z world) and bone-local Z is forward (-Y world).
    # Negative X rotation pitches the torso backward onto her back instead of falling face-down in mid-air!
    act_death = bpy.data.actions.new("Witch_Death")
    arm_obj.animation_data.action = act_death
    death_keys = [
        # (frame, hips_loc_xyz, hips_rot_xyz, spine_rx, head_rx, legL_rx, kneeL_rx, legR_rx, kneeR_rx, uaR, laR, uaL, laL, clk1_rx, clk2_rx, skb_rx)
        (0,  (0.00,  0.00,  0.00), (  0,  0,   0),   0,   0,   0,   0,   0,   0, (-18, 0,  14), (-24, 0,  8), (-14, 0, -14), (-20, 0, -8),   6,   8,  0),
        (10, (0.00, -0.22, -0.08), (-16,  4, -10), -14,  18,  34, -62,  22, -48, (-42, 0, -24), (-16, 0,  6), (-44, 0, -44), (-16, 0, -6),  14,  16,  0),
        (22, (0.02, -0.52, -0.22), (-52,  6, -10), -10,  22,  52, -78,  38, -64, (-18, 0, -42), (-10, 0,  4), (-28, 0, -62), (-10, 0, -8),   6,   8, -8),
        (34, (0.03, -0.67, -0.32), (-82,  4,  -8),   4,  14,  18, -22,  14, -18, (  6, 0, -54), (  0, 0,  0), (-16, 0, -68), ( -6, 0, -8), -14, -12, -16),
        (42, (0.03, -0.68, -0.34), (-86,  4,  -8),   6,  10,   8,  -8,   6,  -8, (  8, 0, -55), (  0, 0,  0), (-14, 0, -70), ( -6, 0, -8), -18, -14, -18),
    ]
    for f, h_loc, h_rot, sp_rx, hd_rx, ul_l, ll_l, ul_r, ll_r, ua_r, la_r, ua_l, la_l, c1, c2, skb in death_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Hips", h_loc)
        set_rot(arm_obj, "Hips", h_rot)
        set_rot(arm_obj, "Spine", (sp_rx, 0, 0))
        set_rot(arm_obj, "Head", (hd_rx, 0, 8))
        set_rot(arm_obj, "Jaw", (22, 0, 0))
        set_rot(arm_obj, "UpperLeg_L", (ul_l, 0, 6))
        set_rot(arm_obj, "LowerLeg_L", (ll_l, 0, 0))
        set_rot(arm_obj, "UpperLeg_R", (ul_r, 0, -8))
        set_rot(arm_obj, "LowerLeg_R", (ll_r, 0, 0))
        set_rot(arm_obj, "UpperArm_R", ua_r)
        set_rot(arm_obj, "LowerArm_R", la_r)
        if f >= 34:
            set_rot(arm_obj, "Wand", (0, 0, 72))
        elif f == 22:
            set_rot(arm_obj, "Wand", (0, 0, 32))
        set_rot(arm_obj, "UpperArm_L", ua_l)
        set_rot(arm_obj, "LowerArm_L", la_l)
        set_rot(arm_obj, "Cloak_1", (c1, 0, 0))
        set_rot(arm_obj, "Cloak_2", (c2, 0, 0))
        set_rot(arm_obj, "Skirt_Back", (skb, 0, 0))
        set_rot(arm_obj, "Skirt_L", (0, 0, -skb * 0.8))
        key_all(arm_obj, f)
    actions.append(act_death)

    # 9. Witch_Appear_FromSmoke (0..56): slow, ominous materialization out of swirling mist -> sweeps cloak & aims wand!
    act_appear = bpy.data.actions.new("Witch_Appear_FromSmoke")
    arm_obj.animation_data.action = act_appear
    appear_keys = [
        (0,  -0.52,  20,  18, (-36, 0, -24), (-34, 0, 24),   0, 22),
        (18,  0.08,   4,  12, (-68, 0, -20), (-64, 0, 20),   8, 30),
        (32,  0.06, -10,  -6, (-86, 0,  48), (-80, 0, -48), 24, 38),
        (45,  0.00,  -5, -12, (-62, -8, 16), (-28, 0, -34), 18, 20),
        (56,  0.00,   2,  -3, (-18, 0,  14), (-14, 0, -14),  0,  8),
    ]
    for f, hz, ch_rx, hd_rx, ua_r, ua_l, jw, clk in appear_keys:
        reset_pose(arm_obj)
        set_loc(arm_obj, "Hips", (0, 0, hz))
        set_rot(arm_obj, "Chest", (ch_rx, 0, 0))
        set_rot(arm_obj, "Head", (hd_rx, 0, 0))
        set_rot(arm_obj, "Jaw", (jw, 0, 0))
        set_rot(arm_obj, "UpperArm_R", ua_r)
        set_rot(arm_obj, "LowerArm_R", (-16, 0, 8))
        set_rot(arm_obj, "UpperArm_L", ua_l)
        set_rot(arm_obj, "LowerArm_L", (-16, 0, -8))
        set_rot(arm_obj, "Cloak_1", (clk, 0, 0))
        set_rot(arm_obj, "Cloak_2", (clk * 1.25, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_appear)

    bake_actions_to_nla(arm_obj, actions)


# ==============================================================================
# PART 2: SENTIENT FLYING WITCH HAT ("Cursed Coven Hat" — Power 2, Shared HP!)
# ==============================================================================

def build_flying_hat_armature():
    arm_data = bpy.data.armatures.new("Witch_FlyingHat_Armature_Data")
    arm_obj = bpy.data.objects.new("Witch_FlyingHat_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def make_bone(name, head, tail, parent=None, connected=False):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        if parent is not None:
            b.parent = parent
            b.use_connect = connected
        return b

    b_root = make_bone("Hat_Root", (0.0, 0.0, 0.0), (0.0, -0.25, 0.0))
    b_body = make_bone("Hat_Body", (0.0, 0.0, 0.05), (0.0, 0.0, 0.25), b_root)
    b_mid = make_bone("Hat_Mid", (0.0, 0.0, 0.25), (0.04, 0.08, 0.48), b_body, True)
    make_bone("Hat_Tip", (0.04, 0.08, 0.48), (0.14, 0.28, 0.64), b_mid, True)

    make_bone("Jaw_Fold", (0.0, -0.10, 0.14), (0.0, -0.22, 0.10), b_body)

    # Wing-like Brim Quadrant Bones so the hat flaps & flexes alive in flight!
    make_bone("Brim_L", (0.14, 0.0, 0.06), (0.46, 0.0, 0.04), b_body)
    make_bone("Brim_R", (-0.14, 0.0, 0.06), (-0.46, 0.0, 0.04), b_body)
    make_bone("Brim_Front", (0.0, -0.14, 0.06), (0.0, -0.46, 0.08), b_body)
    make_bone("Brim_Back", (0.0, 0.14, 0.06), (0.0, 0.46, 0.04), b_body)

    # Trailing magical coven ribbons streaming underneath
    make_bone("Ribbon_L", (0.11, 0.12, 0.05), (0.18, 0.36, -0.32), b_body)
    make_bone("Ribbon_R", (-0.11, 0.12, 0.05), (-0.18, 0.36, -0.32), b_body)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def build_flying_hat_meshes(arm_obj, mats):
    hat = SkinnedMeshBuilder("FlyingHat_Main", mats)
    quads = {"L": "Brim_L", "R": "Brim_R", "Front": "Brim_Front", "Back": "Brim_Back"}
    add_witch_hat_geometry(
        hat,
        base_z=0.06,
        vg_base="Hat_Body",
        vg_mid="Hat_Mid",
        vg_tip="Hat_Tip",
        vg_quadrants=quads,
        include_monster_face=True,
        vg_jaw="Jaw_Fold",
    )

    # Scale slightly bigger (1.32x visual presence in-world handled by bone proportions / ribbons)
    # Streaming Emerald-Edged Coven Ribbons beneath the flying hat!
    for side, sx in (("L", 1.0), ("R", -1.0)):
        hat.add_swept_tube(
            [
                (sx * 0.10, 0.11, 0.05),
                (sx * 0.14, 0.20, -0.09),
                (sx * 0.17, 0.30, -0.23),
                (sx * 0.20, 0.38, -0.35),
            ],
            [0.028, 0.024, 0.016, 0.004],
            1, f"Ribbon_{side}", segments=6
        )
        # Glowing emerald energy core glowing underneath the hat cavity!
        hat.add_ellipsoid((0.0, 0.0, 0.035), (0.13, 0.13, 0.035), 8, "Hat_Body", 12, 8)

    hat.finalize(arm_obj)

    # Progressive Battle Damage Mesh on the Flying Hat (shown when shared HP <= 25%!)
    torn = SkinnedMeshBuilder("FlyingHat_Stage3_Torn", mats)
    torn.add_box((-0.24, -0.14, 0.065), (0.18, 0.028, 0.026), (0, 0, 32), 8, "Brim_R")
    torn.add_box((0.22, -0.12, 0.065), (0.16, 0.026, 0.026), (0, 0, -28), 10, "Brim_L")
    torn.add_tapered((0.02, 0.05, 0.28), (-0.12, 0.14, 0.44), 0.024, 0.004, 8, "Hat_Mid", 6)
    torn.add_tapered((0.03, 0.06, 0.34), (0.16, 0.16, 0.48), 0.022, 0.004, 9, "Hat_Mid", 6)
    torn.finalize(arm_obj)


def create_flying_hat_animations(arm_obj):
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    actions = []

    # 1. Hat_Fly_Idle (0..32 loop): predatory wing-brim hover, curling scorpion-tip sway, jaw chomp
    act_idle = bpy.data.actions.new("Hat_Fly_Idle")
    arm_obj.animation_data.action = act_idle
    for f, bz, br_ud, tip_rz, jw_rx, rib_rx in (
        (0,  0.00,  16, -18,  4,  10),
        (16, 0.08, -18,  18, 18, -12),
        (32, 0.00,  16, -18,  4,  10),
    ):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Hat_Body", (0, 0, bz))
        set_rot(arm_obj, "Brim_L", (0, br_ud, 0))
        set_rot(arm_obj, "Brim_R", (0, -br_ud, 0))
        set_rot(arm_obj, "Hat_Mid", (0, 0, tip_rz * 0.5))
        set_rot(arm_obj, "Hat_Tip", (0, 0, tip_rz))
        set_rot(arm_obj, "Jaw_Fold", (jw_rx, 0, 0))
        set_rot(arm_obj, "Ribbon_L", (rib_rx, 0, 8))
        set_rot(arm_obj, "Ribbon_R", (-rib_rx, 0, -8))
        key_all(arm_obj, f)
    actions.append(act_idle)

    # 2. Hat_Spin_Attack (0..16 loop): high-speed razor-brim buzzsaw spin tilted forward!
    act_spin = bpy.data.actions.new("Hat_Spin_Attack")
    arm_obj.animation_data.action = act_spin
    for f, rz in ((0, 0), (4, 90), (8, 180), (12, 270), (16, 360)):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Hat_Body", (18, 0, rz))
        set_rot(arm_obj, "Brim_L", (0, -6, 0))
        set_rot(arm_obj, "Brim_R", (0, 6, 0))
        set_rot(arm_obj, "Jaw_Fold", (22, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_spin)

    # 3. Hat_Swoop_Bite (0..22): rears back opening fanged maw -> violent forward bite snap!
    act_bite = bpy.data.actions.new("Hat_Swoop_Bite")
    arm_obj.animation_data.action = act_bite
    for f, by, rx, jw, br in (
        (0,   0.00,   0,   4,   0),
        (7,   0.14, -28,  34,  24),
        (13, -0.20,  26,  -4, -22),
        (22,  0.00,   0,   4,   0),
    ):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Hat_Body", (0, by, 0))
        set_rot(arm_obj, "Hat_Body", (rx, 0, 0))
        set_rot(arm_obj, "Jaw_Fold", (jw, 0, 0))
        set_rot(arm_obj, "Brim_L", (0, br, 0))
        set_rot(arm_obj, "Brim_R", (0, -br, 0))
        key_all(arm_obj, f)
    actions.append(act_bite)

    # 4. Hat_TakeHit (0..12)
    act_hit = bpy.data.actions.new("Hat_TakeHit")
    arm_obj.animation_data.action = act_hit
    for f, rx, ry in ((0, 0, 0), (4, -24, 22), (12, 0, 0)):
        reset_pose(arm_obj)
        set_rot(arm_obj, "Hat_Body", (rx, ry, 0))
        key_all(arm_obj, f)
    actions.append(act_hit)

    # 5. Hat_Death (0..30): wobbles & collapses flat to ground
    act_death = bpy.data.actions.new("Hat_Death")
    arm_obj.animation_data.action = act_death
    for f, bz, rx, rz in (
        (0,   0.00,  0,   0),
        (10, -0.18, 28,  95),
        (20, -0.38, 14, 190),
        (30, -0.45,  6, 235),
    ):
        reset_pose(arm_obj)
        set_loc(arm_obj, "Hat_Body", (0, 0, bz))
        set_rot(arm_obj, "Hat_Body", (rx, 0, rz))
        set_rot(arm_obj, "Hat_Mid", (32, 0, 0))
        key_all(arm_obj, f)
    actions.append(act_death)

    bake_actions_to_nla(arm_obj, actions)


def bake_actions_to_nla(arm_obj, actions):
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


def export_armature_fbx(arm_obj, fbx_filename):
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    for child in arm_obj.children:
        if child.type == "MESH":
            child.hide_viewport = False
            child.hide_render = False
            child.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    fbx_blend = os.path.join(BLEND_EXPORT_DIR, fbx_filename)
    fbx_unity = os.path.join(UNITY_EXPORT_DIR, fbx_filename)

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
    print(f"SUCCESS: Exported {fbx_filename} ->\n  1) {fbx_blend}\n  2) {fbx_unity}")


def render_showcase():
    """
    Renders a crisp 3-character showcase sheet in Blender/Renders/Witch_MiniBoss_Showcase.png:
      - Left:   Stage 0 Intact Witch casting Green Wand Magic (Power 1)
      - Center: Sentient Flying Monster Hat (Power 2, shared HP) upright & swooping!
      - Right:  Stage 2/3 Wounded Unbound Witch (hat thrown, wild silver hair crown, soul circlet, hex cracks & thorns!)
    """
    clear_scene()
    scene = bpy.context.scene

    def mute_all_nla(arm):
        if arm and arm.animation_data:
            for tr in arm.animation_data.nla_tracks:
                tr.mute = True

    with bpy.data.libraries.load(WITCH_BLEND_OUT, link=False) as (data_from, data_to):
        data_to.objects = list(data_from.objects)
        data_to.actions = list(data_from.actions)

    witch_arm_1 = None
    for o in data_to.objects:
        if o is not None:
            scene.collection.objects.link(o)
            if o.type == "ARMATURE":
                witch_arm_1 = o

    # Duplicate BEFORE hiding any child meshes so witch_arm_2 receives all Stage 1..3 damage meshes!
    bpy.ops.object.select_all(action="DESELECT")
    witch_arm_1.select_set(True)
    for ch in witch_arm_1.children:
        ch.hide_viewport = False
        ch.select_set(True)
    bpy.context.view_layer.objects.active = witch_arm_1
    bpy.ops.object.duplicate()
    witch_arm_2 = bpy.context.view_layer.objects.active

    # Left Witch: Stage 0 Intact aiming Green Magic Wand forward!
    witch_arm_1.location = (-1.32, 0.0, 0.0)
    witch_arm_1.rotation_euler = (0, 0, math.radians(14))
    mute_all_nla(witch_arm_1)
    act_cast = bpy.data.actions.get("Witch_Cast_GreenMagic")
    if act_cast:
        witch_arm_1.animation_data.action = act_cast
    for ch in witch_arm_1.children:
        vis = ch.name in ("Witch_Body", "Witch_Eyes_Intact", "Witch_Mantle_Intact", "Witch_Hat_Worn")
        ch.hide_render = not vis
        ch.hide_viewport = not vis

    # Right Witch: Stage 3 Wounded & Hat-Unbound (hat thrown, wild silver hair crown, floating soul-link circlet, torn bleeding robes, back crystal thorns!)
    witch_arm_2.location = (1.32, 0.0, 0.0)
    witch_arm_2.rotation_euler = (0, 0, math.radians(-14))
    mute_all_nla(witch_arm_2)
    act_cmd = bpy.data.actions.get("Witch_Command_Hat")
    if act_cmd:
        witch_arm_2.animation_data.action = act_cmd
    for ch in witch_arm_2.children:
        base_n = ch.name.split(".")[0]
        vis = base_n in (
            "Witch_Body",
            "Witch_Stage1_TornRobes",
            "Witch_Stage2_UnboundHairAndCracks",
            "Witch_Stage3_HexBurnedFrenzy",
        )
        ch.hide_render = not vis
        ch.hide_viewport = not vis

    # Center: Upright Sentient Flying Monster Hat hovering menacingly!
    with bpy.data.libraries.load(HAT_BLEND_OUT, link=False) as (h_from, h_to):
        h_to.objects = list(h_from.objects)
        h_to.actions = list(h_from.actions)
    hat_arm = None
    for o in h_to.objects:
        if o is not None:
            scene.collection.objects.link(o)
            if o.type == "ARMATURE":
                hat_arm = o
    if hat_arm:
        hat_arm.location = (0.0, -0.55, 1.18)
        hat_arm.scale = (1.32, 1.32, 1.32)
        hat_arm.rotation_euler = (math.radians(8), math.radians(-6), math.radians(-10))
        mute_all_nla(hat_arm)
        act_hat = bpy.data.actions.get("Hat_Fly_Idle")
        if act_hat:
            hat_arm.animation_data.action = act_hat
        for ch in hat_arm.children:
            if "Stage3" in ch.name:
                ch.hide_render = True
                ch.hide_viewport = True

    scene.frame_set(13)

    # Studio Pedestal Floor (matching Showcase_Front3Q.png!)
    bm_fl = bmesh.new()
    bmesh.ops.create_cone(bm_fl, cap_ends=True, segments=48, radius1=3.8, radius2=3.8, depth=0.08)
    m_fl = bpy.data.meshes.new("Pedestal_Mesh")
    bm_fl.to_mesh(m_fl)
    bm_fl.free()
    fl_obj = bpy.data.objects.new("Pedestal", m_fl)
    fl_obj.location = (0.0, 0.0, -0.04)
    fl_obj.data.materials.append(create_material("PedestalMat", (0.14, 0.14, 0.17), metallic=0.15, roughness=0.48))
    scene.collection.objects.link(fl_obj)

    # Lighting (Key + Emerald Rim + Hex Violet Fill)
    def add_light(name, ltype, loc, rot_deg, energy, color):
        ldata = bpy.data.lights.new(name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        lobj = bpy.data.objects.new(name, ldata)
        lobj.location = loc
        lobj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        scene.collection.objects.link(lobj)

    add_light("KeyLight", "AREA", (-2.6, -3.8, 3.6), (56, 0, -28), 320.0, (1.0, 0.96, 0.90))
    add_light("FillLight", "AREA", (2.8, -3.2, 2.4), (62, 0, 36), 165.0, (0.78, 0.72, 1.0))
    add_light("EmeraldRim", "POINT", (-0.3, 2.4, 2.6), (0, 0, 0), 260.0, (0.20, 1.0, 0.45))

    # World backdrop
    world = bpy.data.worlds.new("ShowcaseWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.11, 0.10, 0.14, 1.0)
        bg.inputs[1].default_value = 1.0
    scene.world = world

    # Camera framing from -Y looking towards +Y
    cam_data = bpy.data.cameras.new("ShowcaseCam")
    cam_data.lens = 46.0
    cam_obj = bpy.data.objects.new("ShowcaseCam", cam_data)
    cam_obj.location = (-0.08, -4.65, 1.52)
    direction = Vector((-0.05, 0.0, 1.15)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 32
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 768
    scene.render.filepath = os.path.join(RENDER_DIR, "Witch_MiniBoss_Showcase.png")
    bpy.ops.render.render(write_still=True)
    print(f"Rendered showcase -> {scene.render.filepath}")


def main():
    # 1. Build & Export Witch Mini-Boss
    clear_scene()
    mats_witch = create_witch_palette()
    witch_arm = build_witch_armature()
    build_witch_meshes(witch_arm, mats_witch)
    create_witch_animations(witch_arm)
    bpy.ops.wm.save_as_mainfile(filepath=WITCH_BLEND_OUT)
    print(f"Saved {WITCH_BLEND_OUT}")
    export_armature_fbx(witch_arm, "Witch_MiniBoss.fbx")

    # 2. Build & Export Sentient Flying Witch Hat
    clear_scene()
    mats_hat = create_witch_palette()
    hat_arm = build_flying_hat_armature()
    build_flying_hat_meshes(hat_arm, mats_hat)
    create_flying_hat_animations(hat_arm)
    bpy.ops.wm.save_as_mainfile(filepath=HAT_BLEND_OUT)
    print(f"Saved {HAT_BLEND_OUT}")
    export_armature_fbx(hat_arm, "Witch_FlyingHat.fbx")

    # 3. Render Visual Showcase
    render_showcase()


if __name__ == "__main__":
    main()
