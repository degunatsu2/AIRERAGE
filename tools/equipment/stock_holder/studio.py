"""撮影の照明とカメラ（docs/25）。照明は面の光だけで組む（HDRI のファイルを .blend に入れない）。"""
import math

import bpy
from mathutils import Vector

VIEWS = {"front": ((0, -1, 0), (1, 0, -1), 100), "back": ((0, 1, 0), (1, 0, -1), 100), "side": ((1, 0, 0), (1, -1.5, -1), 100), "side_left": ((-1, 0, 0), (1, -1.5, -1), 100),
         "quarter": ((-0.62, -1, 0.34), (1, 0, -1), 102), "quarter_right": ((0.8, -1, 0.26), (1, 0, -1), 102), "back_quarter": ((0.7, 1, 0.35), (1, 0, -1), 102),
         "parts": ((-1.25, -0.8, 0.36), (0, -10, 0), 158), "gate_open": ((0, -1, 0), (4, 0, -1), 100), "adapter": ((0.95, 1, 0.45), (-2, 22, -8), 132), "adapter_side": ((1, -0.35, 0.18), (-2, 26, -8), 132),
         "core": ((-0.28, -1, 0.22), (-2.2, 0, -9.8), 40), "gate": ((0.55, -1, 0.12), (26, 0, 5), 50), "mount": ((-0.45, 1, 0.3), (-2.2, 0, -9.8), 42)}


WEAR = (("wear", (260, -2050, 420), (45, 0, 205), 62), ("wear_chest", (330, -560, 420), (88, -120, 285), 90), ("wear_waist", (-250, -640, 40), (-80, -100, -36), 90), ("wear_wrist", (560, -640, 90), (385, 0, -20), 90))


def area(name, loc, size, power, target, color=(1, 1, 1), size_y=None, round_shape=False):
    light = bpy.data.lights.new(name, 'AREA')
    light.shape = 'ELLIPSE' if round_shape else 'RECTANGLE'
    light.size, light.size_y = size, size_y or size
    light.energy = power
    light.color = color
    o = bpy.data.objects.new(name, light)
    o.location = loc
    o.rotation_euler = (-Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    target.objects.link(o)
    return o


def build(background=(0.30, 0.315, 0.34), strength=0.55):
    s = bpy.context.scene
    c = bpy.data.collections.new("Studio")
    s.collection.children.link(c)
    s.render.engine = 'CYCLES'
    s.cycles.samples = 160
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 10
    s.cycles.transmission_bounces = 10
    # 色を変えずに見せる（商品の撮影向けの変換）。
    s.view_settings.view_transform = 'Khronos PBR Neutral'
    w = bpy.data.worlds.new("Studio")
    s.world = w
    w.use_nodes = True
    nt = w.node_tree
    # 映り込みは上が明るく下が暗いなだらかな空、背景は無地。
    coord = nt.nodes.new("ShaderNodeTexCoord")
    split = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.18, (0.05, 0.055, 0.065, 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.95, (0.85, 0.9, 1.0, 1)
    middle = ramp.color_ramp.elements.new(0.52)
    middle.color = (0.24, 0.26, 0.29, 1)
    scale = nt.nodes.new("ShaderNodeMapRange")
    scale.inputs["From Min"].default_value = -1
    nt.links.new(coord.outputs["Generated"], split.inputs[0])
    nt.links.new(split.outputs[2], scale.inputs["Value"])
    nt.links.new(scale.outputs[0], ramp.inputs[0])
    bg = nt.nodes["Background"]
    nt.links.new(ramp.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = strength
    flat = nt.nodes.new("ShaderNodeBackground")
    flat.name = "Backdrop"
    flat.inputs[0].default_value = (*background, 1)
    mix = nt.nodes.new("ShaderNodeMixShader")
    path = nt.nodes.new("ShaderNodeLightPath")
    nt.links.new(path.outputs["Is Camera Ray"], mix.inputs[0])
    nt.links.new(bg.outputs[0], mix.inputs[1])
    nt.links.new(flat.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["World Output"].inputs[0])
    small = bpy.data.collections.new("Lights_Product")
    c.children.link(small)
    # 主の光（左上の手前）・縁の光（右の奥と左の奥）・正面の広い弱い光・下からの弱い光。
    area("Key", (-210, -170, 230), 150, 1.1e6, small, (1.0, 0.97, 0.93), round_shape=True)
    front = area("Front", (40, -330, 60), 300, 0.34e6, small, round_shape=True)
    # 窓には正面の光を写さない（中の結晶がかすまないように。撮影の偏光フィルターの代わり）。
    glass = bpy.data.objects.get("SH_Core_Glass")
    if glass:
        skip = bpy.data.collections.new("Front_Light_Skips")
        skip.objects.link(glass)
        skip.collection_objects[0].light_linking.link_state = 'EXCLUDE'
        front.light_linking.receiver_collection = skip
    area("Rim_Right", (230, 110, 90), 60, 0.95e6, small, (0.86, 0.93, 1.0), 200)
    area("Rim_Left", (-220, 150, 40), 50, 0.6e6, small, (0.9, 0.95, 1.0), 180)
    area("Back", (-90, 300, 170), 220, 1.3e6, small)
    area("Back_Front", (60, 330, 20), 260, 0.4e6, small)
    area("Low", (20, -120, -230), 120, 0.16e6, small, (0.85, 0.92, 1.0))
    for name, (d, at, size) in VIEWS.items():
        cam = bpy.data.cameras.new("Cam_" + name)
        cam.type = 'ORTHO'
        cam.ortho_scale = size
        cam.clip_end = 3000
        o = bpy.data.objects.new("Cam_" + name, cam)
        d = Vector(d).normalized()
        o.location = Vector(at) + d * 420
        o.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        c.objects.link(o)
    # 人台を撮るカメラ（遠近あり）と、大きな照明。
    big = bpy.data.collections.new("Lights_Wear")
    c.children.link(big)
    area("Wear_Key", (-1500, -1700, 1900), 1300, 6.5e7, big, (1.0, 0.97, 0.93), round_shape=True)
    area("Wear_Fill", (1500, -2000, 500), 1600, 2.2e7, big, (0.92, 0.96, 1.0))
    area("Wear_Rim", (1500, 1500, 1300), 900, 7e7, big, (0.88, 0.94, 1.0))
    area("Wear_Rim_Left", (-1700, 1300, 600), 900, 3.5e7, big, (0.88, 0.94, 1.0))
    big.hide_render = big.hide_viewport = True
    for name, loc, at, lens in WEAR:
        cam = bpy.data.cameras.new("Cam_" + name)
        cam.lens, cam.clip_end = lens, 9000
        o = bpy.data.objects.new("Cam_" + name, cam)
        o.location = loc
        o.rotation_euler = (Vector(at) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        c.objects.link(o)
    s.camera = bpy.data.objects["Cam_quarter"]
    s.render.resolution_x = s.render.resolution_y = 1600
