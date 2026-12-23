#!/usr/bin/env python3
"""
render_portraits.py
===================
Renders crisp 512x512 transparent-background 3D face/bust portraits for:
  1. Vanguard Knight (from Knights_Showcase.blend) -> knight_portrait.png
  2. Forest Archer   (from Arcas.blend)            -> archer_portrait.png
  3. Shadow Ninja    (from Ninja.blend)            -> ninja_portrait.png
into Assets/SoloLeveling/Resources/Portraits/.
"""

import os
import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "SoloLeveling", "Resources", "Portraits")
os.makedirs(OUT_DIR, exist_ok=True)


def render_portrait(target_loc, look_at, out_name):
    scene = bpy.context.scene

    # Add dedicated studio key + rim light for crisp portrait readability
    def add_area(name, loc, target, energy, color, size=2.2):
        ldata = bpy.data.lights.new(name=name, type="AREA")
        ldata.energy = energy
        ldata.color = color
        ldata.size = size
        lobj = bpy.data.objects.new(name, ldata)
        scene.collection.objects.link(lobj)
        lobj.location = Vector(loc)
        lobj.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        return lobj

    la = Vector(look_at)
    add_area("Portrait_Key", (la.x - 1.4, la.y - 2.0, la.z + 0.9), la, 180.0, (1.0, 0.95, 0.88))
    add_area("Portrait_Fill", (la.x + 1.6, la.y - 1.8, la.z + 0.3), la, 95.0, (0.72, 0.86, 1.0))
    add_area("Portrait_Rim", (la.x, la.y + 1.8, la.z + 1.2), la, 220.0, (0.85, 0.92, 1.0))

    cdata = bpy.data.cameras.new("PortraitCam")
    cdata.lens = 58.0
    cobj = bpy.data.objects.new("PortraitCam", cdata)
    scene.collection.objects.link(cobj)
    cobj.location = Vector(target_loc)
    cobj.rotation_euler = (la - Vector(target_loc)).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cobj

    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.filepath = os.path.join(OUT_DIR, out_name)

    try:
        bpy.ops.render.render(write_still=True)
    except Exception:
        import addon_utils
        addon_utils.enable("cycles")
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 16
        bpy.ops.render.render(write_still=True)

    print(f"SUCCESS: Rendered {scene.render.filepath}")


def main():
    blend_name = os.path.basename(bpy.data.filepath)
    if blend_name == "Knights_Showcase.blend":
        # Player_Knight is at (-1.24, 0, 0) facing -Y, helmet/bust around z=1.42
        render_portrait((-0.92, -1.38, 1.50), (-1.24, 0.0, 1.38), "knight_portrait.png")
    elif blend_name == "Arcas.blend":
        # Archer is at (0, 0, 0) facing -Y, head/hood around z=1.46
        render_portrait((0.32, -1.30, 1.50), (0.0, 0.0, 1.38), "archer_portrait.png")
    elif blend_name == "Ninja.blend":
        # Ninja is at (0, 0, 0) facing -Y, head/scarf around z=1.44
        render_portrait((0.32, -1.28, 1.48), (0.0, 0.0, 1.36), "ninja_portrait.png")


if __name__ == "__main__":
    main()
