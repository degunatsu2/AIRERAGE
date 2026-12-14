"""アイテムの 3D モデルを Blender で組み立てる部品（docs/20 10 章）。

形は Blender の網（bmesh・基本形・文字）を組み合わせ、面取り（Bevel）と細分化で整える。色は頂点の色、金属と滑らかさは UV に入れる
（Unity の自前のシェーダー Airerage/ItemLit が読む）。絵（テクスチャ）は使わない。
- 頂点の色 RGB: 色（sRGB）。A: 発光の強さ（0〜1）。
- UV0: (金属, 滑らかさ)。
- 材質の枠 0: 不透明（Airerage/ItemLit）、1: ガラス（Airerage/ItemGlass。頂点の色の A は不透明度）。
1 つのアイテムは 1 つの網にまとめ、いちばん長い辺を 1 にそろえ、真ん中を原点にする。
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector, Euler


class Mat:
    """材質。color は sRGB（0〜1）。grad は (軸 'x'|'y'|'z', 色の端, 始まり, 終わり) で、色からその色へ座標でなだらかに変える。"""

    def __init__(self, color, metal=0.0, smooth=0.5, glow=0.0, glass=False, alpha=1.0, grad=None, glow_grad=None):
        self.color = color
        self.metal = metal
        self.smooth = smooth
        self.glow = glow
        self.glass = glass
        self.alpha = alpha
        self.grad = grad
        self.glow_grad = glow_grad


class Builder:
    """1 つのアイテムの部品を集める。部品は bpy のオブジェクトで、面ごとに材質の番号（面の属性 "mi"）を持つ。"""

    def __init__(self, name):
        self.name = name
        self.mats = []
        self.parts = []
        # 最後に全体を回す角度（度。XYZ）。
        self.rotate_all = None

    # ---- 材質 ----

    def mat(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    # ---- 部品の登録 ----

    def _register(self, obj, m, bevel=0.0, segments=3, smooth=True, subsurf=0, angle=35.0):
        mi = self.mat(m)
        mesh = obj.data
        attr = mesh.attributes.get("mi") or mesh.attributes.new("mi", 'INT', 'FACE')
        for i in range(len(mesh.polygons)):
            attr.data[i].value = mi
        for poly in mesh.polygons:
            poly.use_smooth = smooth
        mesh.use_auto_smooth = True
        mesh.auto_smooth_angle = math.radians(angle)
        if bevel > 0:
            mod = obj.modifiers.new("Bevel", 'BEVEL')
            mod.width = bevel
            mod.segments = segments
            mod.limit_method = 'ANGLE'
            mod.angle_limit = math.radians(30)
            mod.harden_normals = smooth
            mod.miter_outer = 'MITER_ARC'
        if subsurf > 0:
            mod = obj.modifiers.new("Subsurf", 'SUBSURF')
            mod.levels = subsurf
            mod.render_levels = subsurf
        self.parts.append(obj)
        return obj

    def _from_bm(self, bm, name="Part"):
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj

    @staticmethod
    def _place(obj, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
        obj.location = loc
        obj.rotation_euler = Euler([math.radians(a) for a in rot], 'XYZ')
        obj.scale = scale

    # ---- 基本形 ----

    def box(self, size, m, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.0, segments=3, smooth=True, subsurf=0):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
        obj = self._from_bm(bm, "Box")
        self._place(obj, loc, rot)
        return self._register(obj, m, bevel, segments, smooth, subsurf)

    def cyl(self, r, h, m, loc=(0, 0, 0), rot=(0, 0, 0), verts=32, r2=None, bevel=0.0, segments=3, smooth=True, scale=(1, 1, 1),
            cap=True):
        """円柱（r2 があれば円すい台）。軸は Z、真ん中が原点。"""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=verts, radius1=r, radius2=r if r2 is None else r2, depth=h)
        obj = self._from_bm(bm, "Cyl")
        self._place(obj, loc, rot, scale)
        return self._register(obj, m, bevel, segments, smooth)

    def sphere(self, r, m, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), seg=32, rings=16, smooth=True):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=r)
        obj = self._from_bm(bm, "Sphere")
        self._place(obj, loc, rot, scale)
        return self._register(obj, m, smooth=smooth)

    def torus(self, R, r, m, loc=(0, 0, 0), rot=(0, 0, 0), major=48, minor=16, scale=(1, 1, 1), arc=360.0, smooth=True):
        """輪（Z が軸）。arc が 360 より小さければ、その角度だけの弧（両端はふさがない）。"""
        bm = bmesh.new()
        full = arc >= 359.9
        rings = []
        count = major if full else major + 1
        for i in range(count):
            a = math.radians(arc) * i / major
            ring = []
            for j in range(minor):
                b = 2 * math.pi * j / minor
                x = (R + r * math.cos(b)) * math.cos(a)
                y = (R + r * math.cos(b)) * math.sin(a)
                z = r * math.sin(b)
                ring.append(bm.verts.new((x, y, z)))
            rings.append(ring)
        for i in range(major if full else major):
            a = rings[i]
            b = rings[(i + 1) % count]
            for j in range(minor):
                bm.faces.new((a[j], b[j], b[(j + 1) % minor], a[(j + 1) % minor]))
        if not full:
            bm.faces.new(list(reversed(rings[0])))
            bm.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        obj = self._from_bm(bm, "Torus")
        self._place(obj, loc, rot, scale)
        return self._register(obj, m, smooth=smooth)

    def lathe(self, profile, m, loc=(0, 0, 0), rot=(0, 0, 0), seg=48, smooth=True, scale=(1, 1, 1), bevel=0.0, angle=35.0):
        """回転体。profile は下から上への (半径, 高さ)。半径 0 の点は軸の上の 1 点にまとめる。"""
        bm = bmesh.new()
        rings = []
        for (r, z) in profile:
            if r <= 1e-6:
                rings.append([bm.verts.new((0, 0, z))])
            else:
                rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), z)) for i in range(seg)])
        for a, b in zip(rings, rings[1:]):
            if len(a) == 1 and len(b) == 1:
                continue
            for i in range(seg):
                if len(a) == 1:
                    bm.faces.new((a[0], b[i], b[(i + 1) % seg]))
                elif len(b) == 1:
                    bm.faces.new((a[i], a[(i + 1) % seg], b[0]))
                else:
                    bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
        if len(rings[0]) > 1:
            bm.faces.new(list(reversed(rings[0])))
        if len(rings[-1]) > 1:
            bm.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        obj = self._from_bm(bm, "Lathe")
        self._place(obj, loc, rot, scale)
        return self._register(obj, m, bevel=bevel, smooth=smooth, angle=angle)

    def tube(self, points, radius, m, sides=12, radii=None, profile=None, caps=True, smooth=True, twist=0.0, closed=False):
        """折れ線に沿った管。radii があれば点ごとの半径。profile は断面の 2D の点（半径 1 の目安）。"""
        pts = [Vector(p) for p in points]
        n = len(pts)
        if profile is None:
            profile = [(math.cos(2 * math.pi * i / sides), math.sin(2 * math.pi * i / sides)) for i in range(sides)]
        k = len(profile)
        tangents = []
        for i in range(n):
            if closed:
                t = pts[(i + 1) % n] - pts[(i - 1) % n]
            elif i == 0:
                t = pts[1] - pts[0]
            elif i == n - 1:
                t = pts[-1] - pts[-2]
            else:
                t = pts[i + 1] - pts[i - 1]
            tangents.append(t.normalized())
        # 平行移動の枠（ねじれない）。
        up = Vector((0, 0, 1)) if abs(tangents[0].z) < 0.9 else Vector((1, 0, 0))
        normal = tangents[0].cross(up).normalized()
        frames = []
        for i in range(n):
            if i > 0:
                axis = tangents[i - 1].cross(tangents[i])
                if axis.length > 1e-6:
                    ang = tangents[i - 1].angle(tangents[i])
                    normal = (Matrix.Rotation(ang, 3, axis.normalized()) @ normal).normalized()
            binormal = tangents[i].cross(normal).normalized()
            frames.append((normal.copy(), binormal))
        bm = bmesh.new()
        rings = []
        for i in range(n):
            r = radii[i] if radii else radius
            nrm, bnm = frames[i]
            tw = math.radians(twist) * i / max(1, n - 1)
            ring = []
            for (px, py) in profile:
                cx = px * math.cos(tw) - py * math.sin(tw)
                cy = px * math.sin(tw) + py * math.cos(tw)
                ring.append(bm.verts.new(pts[i] + (nrm * cx + bnm * cy) * r))
            rings.append(ring)
        count = n if closed else n - 1
        for i in range(count):
            a = rings[i]
            b = rings[(i + 1) % n]
            for j in range(k):
                bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
        if caps and not closed:
            bm.faces.new(list(reversed(rings[0])))
            bm.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        obj = self._from_bm(bm, "Tube")
        return self._register(obj, m, smooth=smooth)

    def prism(self, poly, depth, m, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.0, segments=3, smooth=True, scale=(1, 1, 1)):
        """平らな形（XZ の面の 2D の点。凹んでいてよい）を Y の向きに厚み depth で押し出す。真ん中が y = 0。"""
        bm = bmesh.new()
        verts = [bm.verts.new((x, -depth * 0.5, z)) for (x, z) in poly]
        face = bm.faces.new(verts)
        if face.normal.y > 0:
            face.normal_flip()
        res = bmesh.ops.extrude_face_region(bm, geom=[face])
        moved = [e for e in res["geom"] if isinstance(e, bmesh.types.BMVert)]
        bmesh.ops.translate(bm, vec=(0, depth, 0), verts=moved)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method='BEAUTY', ngon_method='EAR_CLIP')
        obj = self._from_bm(bm, "Prism")
        self._place(obj, loc, rot, scale)
        return self._register(obj, m, bevel, segments, smooth, angle=30.0)

    def loft(self, outlines, m, smooth=True, cap_bottom=True, cap_top=True, subsurf=0):
        """同じ点の数の輪郭（3D の点の列）を下から順につないだ形。"""
        bm = bmesh.new()
        rings = [[bm.verts.new(p) for p in outline] for outline in outlines]
        k = len(outlines[0])
        for a, b in zip(rings, rings[1:]):
            for j in range(k):
                bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
        if cap_bottom:
            bm.faces.new(list(reversed(rings[0])))
        if cap_top:
            bm.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        obj = self._from_bm(bm, "Loft")
        return self._register(obj, m, smooth=smooth, subsurf=subsurf)

    def text(self, body, font_path, size, depth, m, loc=(0, 0, 0), rot=(90, 0, 0), bevel=0.0, smooth=False):
        """文字を立体に（真ん中ぞろえ）。既定の向きは XZ の面（正面は -Y）。"""
        curve = bpy.data.curves.new("Text", 'FONT')
        curve.body = body
        curve.font = bpy.data.fonts.load(font_path, check_existing=True)
        curve.size = size
        curve.extrude = depth * 0.5
        curve.bevel_depth = bevel
        curve.bevel_resolution = 2
        curve.align_x = 'CENTER'
        curve.align_y = 'CENTER'
        obj = bpy.data.objects.new("Text", curve)
        bpy.context.scene.collection.objects.link(obj)
        bpy.context.view_layer.objects.active = obj
        for o in bpy.context.selected_objects:
            o.select_set(False)
        obj.select_set(True)
        bpy.ops.object.convert(target='MESH')
        obj = bpy.context.view_layer.objects.active
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method='BEAUTY', ngon_method='EAR_CLIP')
        bm.to_mesh(obj.data)
        bm.free()
        self._place(obj, loc, rot)
        return self._register(obj, m, smooth=smooth, angle=30.0)

    def ico(self, r, m, loc=(0, 0, 0), subdiv=1, smooth=False):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=r)
        obj = self._from_bm(bm, "Ico")
        self._place(obj, loc)
        return self._register(obj, m, smooth=smooth)

    # ---- 仕上げ ----

    def finish(self):
        """部品の変形と面取りを網に焼き、頂点の色と UV を書き、1 つの網にまとめ、大きさを 1 にそろえる。"""
        depsgraph = bpy.context.evaluated_depsgraph_get()
        baked = []
        for obj in self.parts:
            eval_obj = obj.evaluated_get(depsgraph)
            mesh = bpy.data.meshes.new_from_object(eval_obj, preserve_all_data_layers=True, depsgraph=depsgraph)
            mesh.transform(obj.matrix_world)
            if self.rotate_all:
                mesh.transform(Euler([math.radians(a) for a in self.rotate_all], 'XYZ').to_matrix().to_4x4())
            if obj.matrix_world.determinant() < 0:
                mesh.flip_normals()
            new = bpy.data.objects.new(obj.name + "Baked", mesh)
            bpy.context.scene.collection.objects.link(new)
            baked.append(new)
        for obj in self.parts:
            bpy.data.objects.remove(obj, do_unlink=True)
        self.parts = []
        for obj in baked:
            self._paint(obj.data)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in baked:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = baked[0]
        if len(baked) > 1:
            bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        obj.name = self.name
        obj.data.name = self.name
        # 材質の枠（0: 不透明、1: ガラス）。
        opaque = bpy.data.materials.get("ItemOpaque") or _preview_material("ItemOpaque", False)
        glass = bpy.data.materials.get("ItemGlass") or _preview_material("ItemGlass", True)
        obj.data.materials.clear()
        obj.data.materials.append(opaque)
        obj.data.materials.append(glass)
        attr = obj.data.attributes["mi"]
        for i, poly in enumerate(obj.data.polygons):
            poly.material_index = 1 if self.mats[attr.data[i].value].glass else 0
        # Unity は網の部分（サブメッシュ）を面に最初に出てきた材質の順に並べ、使っていない枠は捨てる。不透明が 0 番、ガラスが 1 番になるように
        # 面を材質の順に並べ替え、どのモデルにも不透明の部分を持たせる（ガラスだけだと 0 番がガラスになり材質を取り違える）。
        if not any(p.material_index == 0 for p in obj.data.polygons):
            raise RuntimeError(f"{self.name}: 不透明の部分がない（ガラスだけのモデルは Unity で材質の順がずれる）")
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.sort_elements(type='MATERIAL', elements={'FACE'})
        bpy.ops.object.mode_set(mode='OBJECT')
        # 大きさ（いちばん長い辺を 1）と原点（箱の真ん中）。
        xs = [v.co for v in obj.data.vertices]
        lo = Vector((min(v.x for v in xs), min(v.y for v in xs), min(v.z for v in xs)))
        hi = Vector((max(v.x for v in xs), max(v.y for v in xs), max(v.z for v in xs)))
        size = max(hi - lo)
        center = (lo + hi) * 0.5
        obj.data.transform(Matrix.Scale(1.0 / size, 4) @ Matrix.Translation(-center))
        obj.data.update()
        obj.data.attributes.remove(obj.data.attributes["mi"])
        return obj

    def _paint(self, mesh):
        mi = mesh.attributes["mi"]
        col = mesh.color_attributes.get("Col") or mesh.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
        while len(mesh.uv_layers) > 0:
            mesh.uv_layers.remove(mesh.uv_layers[0])
        uv = mesh.uv_layers.new(name="UVMat")
        for poly in mesh.polygons:
            m = self.mats[mi.data[poly.index].value]
            for li in poly.loop_indices:
                p = mesh.vertices[mesh.loops[li].vertex_index].co
                rgb = m.color
                glow = m.glow
                if m.grad:
                    axis, end, a, b = m.grad
                    t = _smooth(a, b, getattr(p, axis))
                    rgb = tuple(c0 + (c1 - c0) * t for c0, c1 in zip(m.color, end))
                if m.glow_grad:
                    axis, end, a, b = m.glow_grad
                    glow = m.glow + (end - m.glow) * _smooth(a, b, getattr(p, axis))
                col.data[li].color_srgb = (rgb[0], rgb[1], rgb[2], m.alpha if m.glass else max(0.0, min(1.0, glow)))
                uv.data[li].uv = (m.metal, m.smooth)


def _smooth(a, b, x):
    if b == a:
        return 1.0 if x >= a else 0.0
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def _preview_material(name, glass):
    """Blender の下見の絵のための材質（Unity では使わない。頂点の色と UV から同じ見た目に近づける）。"""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    color = nodes.new("ShaderNodeVertexColor")
    color.layer_name = "Col"
    uv = nodes.new("ShaderNodeUVMap")
    uv.uv_map = "UVMat"
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(uv.outputs["UV"], sep.inputs["Vector"])
    links.new(color.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(sep.outputs["X"], bsdf.inputs["Metallic"])
    inv = nodes.new("ShaderNodeMath")
    inv.operation = 'SUBTRACT'
    inv.inputs[0].default_value = 1.0
    links.new(sep.outputs["Y"], inv.inputs[1])
    links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    if glass:
        bsdf.inputs["Transmission Weight"].default_value = 1.0
        bsdf.inputs["IOR"].default_value = 1.2
    else:
        mul = nodes.new("ShaderNodeMath")
        mul.operation = 'MULTIPLY'
        mul.inputs[1].default_value = 6.0
        links.new(color.outputs["Alpha"], mul.inputs[0])
        links.new(color.outputs["Color"], bsdf.inputs["Emission Color"])
        links.new(mul.outputs[0], bsdf.inputs["Emission Strength"])
    return mat


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_fbx(obj, path):
    """FBX に書き出す。Unity は FBX の軸の設定を読んで Blender の −Y を Unity の前（+Z）にするので、網を Z のまわりに 180° 回して
    書き出し（Blender の正面 −Y が Unity の −Z＝ステージのカメラの方を向き、左右も Blender の正面の視点と同じになる。Unity で確かめた）、
    書き出したら元に戻す（下見の絵はそのままの向き）。"""
    turn = Matrix.Rotation(math.pi, 4, 'Z')
    obj.data.transform(turn)
    try:
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, colors_type='SRGB', mesh_smooth_type='OFF',
                                 use_mesh_modifiers=False, add_leaf_bones=False, bake_space_transform=True, axis_forward='-Z',
                                 axis_up='Y', apply_scale_options='FBX_SCALE_UNITS', use_custom_props=False, path_mode='STRIP')
    finally:
        obj.data.transform(turn.inverted())


def render_preview(obj, path, size=320, samples=48):
    """下見の絵（Cycles。斜め上の手前から）。"""
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.render.resolution_x = size
    scene.render.resolution_y = size
    scene.render.film_transparent = True
    scene.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.34, 0.4, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    scene.world = world
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = 1.55
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (1.6, -3.2, 1.5)
    direction = Vector((0, 0, 0)) - cam.location
    cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
    for name, loc, energy, sz in (("Key", (-2.5, -3, 4), 700, 3), ("Fill", (3.5, -2, 1), 250, 4), ("Rim", (0, 4, 3), 500, 2)):
        light_data = bpy.data.lights.new(name, 'AREA')
        light_data.energy = energy
        light_data.size = sz
        light = bpy.data.objects.new(name, light_data)
        scene.collection.objects.link(light)
        light.location = loc
        light.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
