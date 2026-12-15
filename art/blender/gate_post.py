"""Bake a beacon or roadblock. Blender 5 arguments: -- OUTPUT_DIR [--barricade]"""
import bpy
from pathlib import Path
from math import radians
from mathutils import Vector
import sys

out = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 10
scene.cycles.use_denoising = True
scene.render.threads_mode = "FIXED"
scene.render.threads = 3
scene.render.resolution_x = 192
scene.render.resolution_y = 768
scene.render.resolution_percentage = 100
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.world = bpy.data.worlds.new("Road ambience")
scene.world.color = (0.15, 0.2, 0.32)

def finish(name, color, metal=0.65, rough=0.35, glow=0):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1)
    m.use_nodes = True
    tree = m.node_tree
    bs = tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value = (*color, 1)
    bs.inputs["Metallic"].default_value = metal
    bs.inputs["Roughness"].default_value = rough
    if glow:
        bs.inputs["Emission Color"].default_value = (*color, 1)
        bs.inputs["Emission Strength"].default_value = glow
    else:
        noise = tree.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 42
        bump = tree.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.24
        bump.inputs["Distance"].default_value = 0.022
        tree.links.new(noise.outputs["Fac"], bump.inputs["Height"])
        tree.links.new(bump.outputs["Normal"], bs.inputs["Normal"])
    return m

iron = finish("Forged iron", (0.058, 0.068, 0.085))
edge = finish("Brushed steel", (0.37, 0.39, 0.44), 0.82)
yellow = finish("Amber enamel", (0.98, 0.31, 0.012), 0.34)
black = finish("Recess", (0.008, 0.014, 0.023), 0.2)
light = finish("Signal glass", (0.015, 0.62, 1), 0.12, 0.22, 4)
white = finish("Arc core", (0.55, 0.92, 1), 0, 0.3, 7)

def block(name, pos, size, mat, radius=0.04, roll=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler.y = radians(roll)
    obj.data.materials.append(mat)
    bevel = obj.modifiers.new("Machined edges", "BEVEL")
    bevel.width = radius
    bevel.segments = 3
    obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    return obj

def gate_post():
    block("Anchor", (0, 0, 0.16), (0.99, 0.95, 0.32), iron, 0.075)
    block("Kickplate", (0, 0, 0.35), (0.9, 0.8, 0.16), edge)
    block("Backbone", (0, 0, 2.24), (0.70, 0.59, 3.85), iron, 0.09)
    block("Light well", (0, -0.315, 2.20), (0.49, 0.11, 2.24), black)
    for x in (-0.32, 0.32):
        block("Guard rib", (x, -0.28, 2.2), (0.09, 0.19, 2.55), edge, 0.022)
    block("Signal", (0, -0.385, 2.2), (0.285, 0.085, 1.94), light)
    block("Core", (0, -0.436, 2.2), (0.098, 0.024, 1.81), white, 0.012)
    for height in (0.76, 3.65):
        block("Impact collar", (0, 0, height), (0.85, 0.8, 0.68), iron, 0.06)
        block("Warning band", (0, -0.403, height), (0.78, 0.038, 0.44), yellow, 0.014)
        for offset in (-0.205, 0.205):
            block("Stripe", (offset, -0.43, height), (0.165, 0.029, 0.51), black, 0.005, 29)
        for side in (-1, 1):
            block("Lip", (0, 0, height + side * 0.304), (0.89, 0.83, 0.08), edge, 0.016)
    block("Crown", (0, 0, 4.09), (0.77, 0.71, 0.22), iron)
    block("Top marker", (0, 0, 4.208), (0.52, 0.25, 0.045), light, 0.016)
    for x in (-0.28, 0.28):
        for z in (0.17, 4.08):
            bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.055, depth=0.05,
                rotation=(radians(90), 0, 0), location=(x, -0.485 if z < 1 else -0.36, z))
            bpy.context.object.data.materials.append(edge)

def barricade():
    red = finish("Warning lens", (1, 0.015, 0.003), 0.12, 0.18, 4.5)
    amber = finish("Reflective paint", (1, 0.49, 0.006), 0.16, 0.47, 0.32)
    for x in (-1.83, 1.83):
        block("Foot", (x, 0, 0.11), (0.62, 1.18, 0.22), iron, 0.075)
        block("Toe", (x, -0.46, 0.17), (0.51, 0.18, 0.13), yellow)
        block("Leg", (x, 0, 0.81), (0.32, 0.42, 1.38), edge)
        block("Lamp socket", (x, 0, 1.50), (0.56, 0.51, 0.20), iron)
        block("Lamp", (x, 0, 1.72), (0.40, 0.39, 0.33), red, 0.10)
        block("Hotspot", (x, -0.19, 1.74), (0.22, 0.04, 0.12), white)
    block("Impact beam", (0, 0, 0.95), (5.1, 0.46, 1.04), iron, 0.085)
    block("Face", (0, -0.25, 0.95), (4.96, 0.08, 0.81), black)
    for i in range(-4, 5):
        block("Stripe", (i * 0.51, -0.30, 0.95), (0.29, 0.04, 0.82), amber, 0.012, 30)
    for z in (0.49, 1.41):
        block("Trim", (0, -0.29, z), (5.04, 0.11, 0.12), edge)
    for x in (-2.46, 2.46):
        block("Guard", (x, -0.19, 0.95), (0.18, 0.36, 1.03), iron)
        block("Reflector", (x, -0.38, 0.95), (0.11, 0.05, 0.64), red)

is_barrier = "--barricade" in sys.argv
if is_barrier:
    scene.render.resolution_x, scene.render.resolution_y = 512, 224
    barricade()
else:
    gate_post()

def aim(obj):
    obj.rotation_euler = (Vector((0, 0, 0.93 if is_barrier else 2.08)) - obj.location).to_track_quat("-Z", "Y").to_euler()

for pos, color, energy in [((-3, -4, 6), (0.63, 0.83, 1), 470),
                            ((3, 1, 5), (1, 0.50, 0.14), 660),
                            ((2, -4, 2), (1, 0.80, 0.63), 210)]:
    bpy.ops.object.light_add(type="AREA", location=pos)
    lamp = bpy.context.object
    lamp.data.energy, lamp.data.color, lamp.data.size = energy, color, 3.0
    aim(lamp)

bpy.ops.object.camera_add(location=(0, -10, 6.2))
scene.camera = bpy.context.object
scene.camera.data.type = "ORTHO"
scene.camera.data.ortho_scale = 5.32 if is_barrier else 4.42
name = "barricade" if is_barrier else "gate_post"
aim(scene.camera)
scene.render.filepath = str(out / f"{name}.png")
bpy.ops.wm.save_as_mainfile(filepath=str(out / f"{name}.blend"))
bpy.ops.render.render(write_still=True)
