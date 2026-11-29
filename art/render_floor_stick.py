#!/usr/bin/env python3
"""Render one green glowstick lying on the floor, for the release art.

The camera looks down at ~20 degrees so the tube is properly foreshortened and
shows its round cross-section, instead of pasting the 45-degree store icon flat.
Renders RGBA with a transparent film so it can be composited onto the base shot.

Usage: blender -b -P art/render_floor_stick.py
"""

import math
import os

import bpy
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "art", "renders")
GREEN = (0.25, 1.0, 0.05)

os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE_NEXT'
scene.render.film_transparent = True
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.resolution_x = 1024
scene.render.resolution_y = 1024
scene.render.resolution_percentage = 100
scene.eevee.taa_render_samples = 64
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'

world = bpy.data.worlds.new("W")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0, 0, 0, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.0
scene.world = world


def material(name, color, emission=0.0, metallic=0.0, roughness=0.35):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1.0)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = roughness
    b.inputs["Emission Color"].default_value = (*color, 1.0)
    b.inputs["Emission Strength"].default_value = emission
    try:
        b.inputs["Coat Weight"].default_value = 1.0
        b.inputs["Coat Roughness"].default_value = 0.03
    except Exception:
        pass
    return m


def cylinder(name, radius, depth, z, mat, vertices=48):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth,
                                        location=(0, 0, z))
    ob = bpy.context.object
    ob.name = name
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    bpy.ops.object.shade_smooth()
    return ob


def torus(name, major, minor, z, mat, rot_x=0.0):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                     major_segments=40, minor_segments=12,
                                     location=(0, 0, z), rotation=(rot_x, 0, 0))
    ob = bpy.context.object
    ob.name = name
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    bpy.ops.object.shade_smooth()
    return ob


cap_mat = material("Cap", (0.035, 0.038, 0.045), metallic=0.45, roughness=0.30)
core = material("Core", GREEN, emission=2.2, roughness=0.18)

root = bpy.data.objects.new("Stick", None)
bpy.context.collection.objects.link(root)
parts = [
    cylinder("Core", 0.033, 0.56, 0.0, core),
    cylinder("CapLow", 0.037, 0.052, -0.306, cap_mat),
    cylinder("CapHigh", 0.037, 0.052, 0.306, cap_mat),
    torus("RingLow", 0.034, 0.0022, -0.276, cap_mat),
    torus("RingHigh", 0.034, 0.0022, 0.276, cap_mat),
    torus("Loop", 0.026, 0.0045, 0.365, cap_mat, rot_x=math.radians(90)),
]
for ob in parts:
    ob.parent = root

# Lay it along X and set it on the floor.
root.rotation_euler = (0, math.radians(90), math.radians(0))
root.location = (0, 0, 0.039)

cam_data = bpy.data.cameras.new("Cam")
cam_data.lens = 85.0
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
scene.camera = cam
cam.location = Vector((0.0, -2.65, 0.95))
cam.rotation_euler = (Vector((0, 0, 0.03)) - cam.location).to_track_quat('-Z', 'Y').to_euler()


def area(name, loc, energy, color, size):
    data = bpy.data.lights.new(name, 'AREA')
    data.energy = energy
    data.color = color
    data.size = size
    ob = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (Vector((0, 0, 0.05)) - ob.location).to_track_quat('-Z', 'Y').to_euler()
    return ob


area("Key", (0.9, -1.6, 1.6), 55, (1.0, 0.96, 0.9), 2.0)
area("Fill", (-1.6, -1.0, 0.9), 25, (0.7, 0.85, 1.0), 2.0)
area("Rim", (0.2, 1.6, 1.4), 45, (0.8, 1.0, 0.85), 1.6)

scene.render.filepath = os.path.join(OUT, "glowstick-green-floor.png")
bpy.ops.render.render(write_still=True)
print("wrote", scene.render.filepath)
