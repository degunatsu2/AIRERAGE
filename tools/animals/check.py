"""彫った形の下見: blender -b -P check.py -- 形.npz 絵の先頭 [向き[@x:y:z:幅],…]（Cycles。絵の先頭の後ろに色の絵も渡すと、それを貼る）
blender -b -P check.py -- mesh.npz 絵の先頭 向き,… T_Deer_Base.png [羽.npz 羽の絵]"""
import sys

import bpy
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
data = np.load(args[0], allow_pickle=True)
views = args[2].split(",") if len(args) > 2 else ["side", "front34", "front", "top"]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
v, t = data["v"], data["t"]
mesh = bpy.data.meshes.new("body")
mesh.from_pydata(v.tolist(), [], t.tolist())
mesh.polygons.foreach_set("use_smooth", np.ones(len(t), bool))
obj = bpy.data.objects.new("body", mesh)
scene.collection.objects.link(obj)
mat = bpy.data.materials.new("clay")
mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]
bsdf.inputs["Base Color"].default_value = (0.42, 0.36, 0.3, 1)
bsdf.inputs["Roughness"].default_value = 0.6


def textured(mesh, uv, path, name):
    """色の絵を貼った材質を付ける。"""
    mesh.uv_layers.new(name="UV").data.foreach_set("uv", np.asarray(uv, np.float32).ravel())
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    tree = m.node_tree
    shader = tree.nodes["Principled BSDF"]
    shader.inputs["Roughness"].default_value = 0.6
    image = tree.nodes.new("ShaderNodeTexImage")
    image.image = bpy.data.images.load(path)
    image.image.alpha_mode = 'CHANNEL_PACKED'
    tree.links.new(image.outputs["Color"], shader.inputs["Base Color"])
    if name == "feather":
        cut = tree.nodes.new("ShaderNodeMath")
        cut.operation = 'GREATER_THAN'
        cut.inputs[1].default_value = 0.5
        tree.links.new(image.outputs["Alpha"], cut.inputs[0])
        tree.links.new(cut.outputs[0], shader.inputs["Alpha"])
    return m


if len(args) > 3:
    mat = textured(mesh, data["uv"], args[3], "skin")
mesh.materials.append(mat)
if len(args) > 5:
    wing = np.load(args[4])
    me = bpy.data.meshes.new("feathers")
    me.from_pydata(wing["v"].tolist(), [], wing["t"].tolist())
    me.polygons.foreach_set("use_smooth", np.ones(len(wing["t"]), bool))
    me.materials.append(textured(me, wing["uv"][wing["t"]], args[5], "feather"))
    scene.collection.objects.link(bpy.data.objects.new("feathers", me))
world = bpy.data.worlds.new("w")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.6, 0.68, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
scene.world = world
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 3
sun.rotation_euler = (0.7, -0.35, 0.3)
scene.collection.objects.link(sun)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
cam.data.type = "ORTHO"
scene.collection.objects.link(cam)
scene.camera = cam
scene.render.engine = "CYCLES"
scene.cycles.samples = 12
scene.cycles.use_denoising = False
scene.render.resolution_x, scene.render.resolution_y = 900, 760
scene.view_settings.view_transform = "Standard"
lo, hi = v.min(0), v.max(0)
DIRS = {"side": (0, -1, 0.05), "front34": (1, -1, 0.35), "front": (1, 0, 0.05), "back34": (-1, -1, 0.4), "top": (0.001, -0.02, 1),
        "head": (0.6, -1, 0.15), "headside": (0, -1, 0), "headfront": (1, -0.15, 0.1), "foot": (0.6, -1, 0.3), "under": (0.3, -0.6, -1)}
for name in views:
    name, _, focus = name.partition("@")
    d = Vector(DIRS[name]).normalized()
    c, size = Vector((lo + hi) / 2), max(hi[2] - lo[2], (hi - lo).max() * 760 / 900) * 900 / 760 * 1.05
    if focus:
        x, y, z, size = (float(a) for a in focus.split(":"))
        c = Vector((x, y, z))
    cam.location = c + d * 4
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    cam.data.ortho_scale = size
    scene.render.filepath = f"{args[1]}_{name}.png"
    bpy.ops.render.render(write_still=True)
