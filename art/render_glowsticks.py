import bpy
import math
import os
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "art", "renders")
ICONS = os.path.join(ROOT, "art", "icons")
MODEL = os.path.join(ROOT, "art", "model")
for d in (OUT, ICONS, MODEL):
    os.makedirs(d, exist_ok=True)

# ---------------------------------------------------------------- scene setup
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE_NEXT'
scene.render.film_transparent = False
scene.render.image_settings.file_format = 'PNG'
scene.render.resolution_percentage = 100
scene.eevee.taa_render_samples = 64
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0.0

world = bpy.data.worlds.new("RaveWorld")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.003, 0.004, 0.007, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.0
scene.world = world

# Compositor bloom
scene.use_nodes = True
tree = scene.node_tree
for n in list(tree.nodes):
    tree.nodes.remove(n)
rl = tree.nodes.new("CompositorNodeRLayers")
glare = tree.nodes.new("CompositorNodeGlare")
glare.glare_type = 'FOG_GLOW'
glare.quality = 'HIGH'
glare.threshold = 0.9
glare.size = 7
comp = tree.nodes.new("CompositorNodeComposite")
tree.links.new(rl.outputs["Image"], glare.inputs["Image"])
tree.links.new(glare.outputs["Image"], comp.inputs["Image"])

COLORS = {
    "cyan": (0.0, 0.85, 1.0),
    "magenta": (1.0, 0.05, 0.75),
    "lime": (0.25, 1.0, 0.05),
    "orange": (1.0, 0.25, 0.02),
    "yellow": (1.0, 0.85, 0.02),
    "red": (1.0, 0.02, 0.03),
    "blue": (0.05, 0.25, 1.0),
    "violet": (0.55, 0.05, 1.0),
}

cap_mat = None

def material(name, color, emission=0.0, alpha=1.0, metallic=0.0, roughness=0.35, transmission=0.0, coat=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1.0)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = roughness
    b.inputs["Emission Color"].default_value = (*color, 1.0)
    b.inputs["Emission Strength"].default_value = emission
    try:
        b.inputs["Transmission Weight"].default_value = transmission
    except Exception:
        pass
    try:
        b.inputs["Coat Weight"].default_value = coat
        b.inputs["Coat Roughness"].default_value = 0.04
    except Exception:
        pass
    if alpha < 1.0:
        b.inputs["Alpha"].default_value = alpha
        try:
            m.surface_render_method = 'DITHERED'
        except Exception:
            pass
    return m

def add_cylinder(name, radius, depth, z, mat, vertices=32):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=(0, 0, z))
    ob = bpy.context.object
    ob.name = name
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    bpy.ops.object.shade_smooth()
    return ob

def add_torus(name, major, minor, z, mat, rot_x=0.0):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                     major_segments=32, minor_segments=10,
                                     location=(0, 0, z), rotation=(rot_x, 0, 0))
    ob = bpy.context.object
    ob.name = name
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    bpy.ops.object.shade_smooth()
    return ob

def build_stick(color, label):
    global cap_mat
    if cap_mat is None:
        cap_mat = material("GlowstickCap", (0.035, 0.038, 0.045), metallic=0.45, roughness=0.30)

    root = bpy.data.objects.new("Glowstick_" + label, None)
    bpy.context.collection.objects.link(root)

    core = material("Core_" + label, color, emission=2.6, roughness=0.18, coat=1.0)

    tube_len = 0.56
    core_ob = add_cylinder("Core", 0.033, tube_len, 0.0, core)
    cap_lo = add_cylinder("Cap_Low", 0.037, 0.052, -0.306, cap_mat)
    cap_hi = add_cylinder("Cap_High", 0.037, 0.052, 0.306, cap_mat)
    ring_lo = add_torus("Ring_Low", 0.034, 0.0022, -0.276, cap_mat)
    ring_hi = add_torus("Ring_High", 0.034, 0.0022, 0.276, cap_mat)
    loop = add_torus("Loop", 0.026, 0.0045, 0.365, cap_mat, rot_x=math.radians(90))

    for ob in (core_ob, cap_lo, cap_hi, ring_lo, ring_hi, loop):
        ob.parent = root

    light_data = bpy.data.lights.new("Glow_" + label, 'POINT')
    light_data.energy = 5.5
    light_data.color = color
    light_data.shadow_soft_size = 0.12
    light = bpy.data.objects.new("GlowLight_" + label, light_data)
    bpy.context.collection.objects.link(light)
    light.location = (0, 0, 0.10)
    light_data.use_shadow = False
    light.parent = root
    return root

# ---------------------------------------------------------------- floor
floor_mat = material("Floor", (0.018, 0.020, 0.026), metallic=0.15, roughness=0.40)
bpy.ops.mesh.primitive_plane_add(size=14, location=(0, 0, 0))
floor = bpy.context.object
floor.name = "Floor"
floor.data.materials.append(floor_mat)

# ---------------------------------------------------------------- camera
cam_data = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
scene.camera = cam

def aim(loc, target, lens=58.0):
    cam_data.lens = lens
    cam.location = loc
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()

# ---------------------------------------------------------------- key lights
area_lights = []

def area(name, loc, energy, color, size):
    data = bpy.data.lights.new(name, 'AREA')
    data.energy = energy
    data.color = color
    data.size = size
    ob = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (Vector((0, 0, 0.3)) - ob.location).to_track_quat('-Z', 'Y').to_euler()
    area_lights.append(ob)
    return ob

area("Key", (1.5, -2.5, 2.4), 45, (1.0, 0.9, 0.82), 2.5)
area("Fill", (-2.5, -1.5, 1.0), 25, (0.65, 0.75, 1.0), 2.5)
area("Rim", (0.0, 2.0, 2.0), 50, (0.8, 0.85, 1.0), 2.0)
icon_key = area("IconKey", (0.6, -1.6, 1.0), 30, (1.0, 1.0, 1.0), 1.2)
icon_key.hide_render = True

# ---------------------------------------------------------------- lineup
names = list(COLORS)
roots = []
for i, name in enumerate(names):
    root = build_stick(COLORS[name], name)
    x = (i - (len(names) - 1) / 2.0) * 0.225
    root.location = (x, 0.0, 0.0)
    root.rotation_euler = (0, 0, math.radians((i - 3.5) * 3.0))
    roots.append(root)

scene.render.resolution_x = 1920
scene.render.resolution_y = 1080
aim((0.0, -3.25, 0.95), (0.0, 0.0, 0.33), 55.0)
scene.render.filepath = os.path.join(OUT, "glowsticks-lineup-1920.png")
bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- visibility helper
def set_visible(root, visible):
    for child in root.children_recursive:
        child.hide_render = not visible

def isolate(root, location=(0, 0, 0)):
    for r in roots:
        set_visible(r, False)
    root.location = location
    set_visible(root, True)

# ---------------------------------------------------------------- hero
magenta = roots[names.index("magenta")]
isolate(magenta)
scene.render.resolution_x = 1024
scene.render.resolution_y = 1024
aim((0.30, -1.35, 0.56), (0.0, 0.0, 0.33), 74.0)
scene.render.film_transparent = False
scene.render.filepath = os.path.join(OUT, "glowstick-hero-1024.png")
bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- icons
scene.render.resolution_x = 512
scene.render.resolution_y = 512
scene.render.film_transparent = True
scene.render.image_settings.color_mode = 'RGBA'
cam_data.type = 'ORTHO'
cam_data.ortho_scale = 0.86
floor.hide_render = True
for a in area_lights:
    a.hide_render = True
icon_key.hide_render = False
for name in names:
    root = roots[names.index(name)]
    isolate(root)
    root.rotation_euler = (0, math.radians(35), 0)
    root.location = (0, 0, 0.03)
    cam.location = (0.0, -2.0, 0.03)
    cam.rotation_euler = (Vector((0, 0, 0.03)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(ICONS, "glowstick-" + name + ".png")
    bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- save model
for root in roots:
    root.hide_render = False

# Export one clean stick for later in-game use.
isolate(magenta)
magenta.rotation_euler = (0, 0, 0)
bpy.ops.object.select_all(action='DESELECT')
for child in magenta.children_recursive:
    if child.type == 'MESH':
        child.select_set(True)
bpy.ops.wm.obj_export(filepath=os.path.join(MODEL, "glowstick.obj"), export_selected_objects=True)
bpy.ops.export_scene.gltf(filepath=os.path.join(MODEL, "glowstick.glb"), export_format='GLB', use_selection=True)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(MODEL, "glowsticks.blend"))
print("done")
