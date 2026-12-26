"""絵の下ごしらえ（docs/13 3.37）: 部品の絵の置き場所（UV）を決め、塗るための情報を網から焼き込む。

焼くもの（どれも size × size の配列。上の行が絵の下）:
- pos: 点の位置（m）。塗りの模様は、この位置から作るので、部品の継ぎ目でも切れない。
- nor: 面の向き。ao: 遠くまで見た影、cav: すぐそばのくぼみ、edge: 出っ張った角。mi: 材質の番号、pid: 部品の番号。
- tan: 接空間の法線（角を丸めた面の向き）。
"""
import math
import time

import bpy
import numpy as np


def unwrap(kit, margin=0.0016, angle=62.0):
    """絵を持つ部品（写しでない部品）をまとめて切り開き、部品ごとの細かさ（density）を掛けて詰める。

    部品が flat（頂点ごとの、まっすぐ伸ばした座標。m）を持つなら、切り開かずにその形で置く（輪の帯。turn は 1 周の長さ）。
    """
    owners = [p for p in kit.parts if p.share is None]
    obj = kit.to_object(owners, "Unwrap", uv=False)
    view = bpy.context.view_layer
    for o in bpy.context.selected_objects:
        o.select_set(False)
    obj.select_set(True)
    view.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=0.0, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode='OBJECT')
    layer = obj.data.uv_layers.active
    uv = np.empty(len(obj.data.loops) * 2, np.float32)
    layer.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    at = 0
    world = tex = 0.0
    for p in owners:
        n = len(p.loop_vert)
        p.uv = uv[at:at + n]
        if getattr(p, "flat", None) is None:
            a, b = _areas(p)
            world, tex = world + a, tex + b
        at += n
    at = 0
    for p in owners:
        n = len(p.loop_vert)
        if getattr(p, "flat", None) is not None:
            uv[at:at + n] = _strip(p) * math.sqrt(tex / world)
        uv[at:at + n] *= p.density
        at += n
    layer.data.foreach_set("uv", uv.ravel())
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM', rotate=True, rotate_method='AXIS_ALIGNED', scale=True, margin_method='FRACTION', margin=margin, shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')
    layer = obj.data.uv_layers.active
    layer.data.foreach_get("uv", uv.ravel())
    out = np.empty(len(obj.data.loops) * 2, np.float32)
    layer.data.foreach_get("uv", out)
    out = out.reshape(-1, 2)
    at = 0
    used = 0.0
    for p in owners:
        n = len(p.loop_vert)
        p.uv = out[at:at + n].copy()
        at += n
        used += _area(p)
    bpy.data.objects.remove(obj, do_unlink=True)
    # 絵の細かさ（density 1 の部品で、1m が絵の幅の何倍か）。
    ratios = []
    for p in owners:
        world, tex = _areas(p)
        if world > 1e-6 and tex > 0:
            ratios.append((math.sqrt(tex / world) / p.density, world))
    ratios.sort()
    scale = ratios[len(ratios) // 2][0]
    print(f"UV: 部品 {len(owners)}、絵の使用率 {used:.2f}、1m = 絵の幅の {scale:.3f}", flush=True)
    return scale


def _strip(p):
    """輪の帯をまっすぐ伸ばした座標（面の角ごと）。輪をまたぐ面は、始まりの側の角を 1 周ぶん先へ送る。"""
    q = p.flat[p.loop_vert].copy()
    if getattr(p, "turn", None):
        face = np.repeat(np.arange(len(p.poly_total)), p.poly_total)
        top = np.full(len(p.poly_total), -np.inf, np.float32)
        np.maximum.at(top, face, q[:, 0])
        q[:, 0] += np.where(top[face] - q[:, 0] > p.turn / 2, p.turn, 0)
    return q


def _areas(p):
    world = tex = 0.0
    for start, total in zip(p.poly_start, p.poly_total):
        idx = np.arange(start, start + total)
        v = p.co[p.loop_vert[idx]]
        t = p.uv[idx]
        a = v[1:-1] - v[0]
        b = v[2:] - v[0]
        world += float(np.linalg.norm(np.cross(a, b), axis=1).sum()) / 2
        ta, tb = t[1:-1] - t[0], t[2:] - t[0]
        tex += float(np.abs(ta[:, 0] * tb[:, 1] - ta[:, 1] * tb[:, 0]).sum()) / 2
    return world, tex


def _area(p):
    return _areas(p)[1]


def bake(kit, size, samples, place=None, far=(0, -8, 0), lo=(-1.0, -0.8, -0.1), span=2.7, reach=(0.45, 0.030, 0.014), corner=0.0035, apart=0.0):
    """塗るための情報を焼く。place(part) は、焼くときだけ動かす行列（4×4 の numpy。なければ None）。

    lo・span は位置を絵に入れる範囲、reach は影（遠く・すぐそば・角）を見る距離、corner は角を丸めて見せる半径（どれも網の単位。
    初めの値は戦車のメートル）。apart > 0 なら、角を焼くときだけ部品どうしをこの距離ずつ離す（埋まった部品の面を角と数えない）。
    """
    import copy
    owners, others = [], []
    for i, p in enumerate(kit.parts):
        q = copy.copy(p)
        m = place(p) if place else None
        if getattr(p, "hidden", False):
            m = np.eye(4, dtype=np.float32)
            m[:3, 3] = far
        if m is not None:
            q.co = p.co @ m[:3, :3].T + m[:3, 3]
            q.normal = p.normal @ m[:3, :3].T
        if p.share is None:
            q.uv = p.uv
            owners.append((i, q))
        else:
            others.append(q)
    target = kit.to_object([q for _, q in owners], "Target")
    pid = np.concatenate([np.full(len(q.poly_start), k, np.int32) for k, (_, q) in enumerate(owners)])
    attr = target.data.attributes.new("pid", 'INT', 'FACE')
    attr.data.foreach_set("value", pid)
    if others:
        kit.to_object(others, "Occluder")
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.use_denoising = False
    s.cycles.use_adaptive_sampling = False
    s.render.bake.margin = max(4, size // 256)
    s.render.bake.margin_type = 'EXTEND'
    s.render.bake.use_clear = True
    mat = bpy.data.materials.new("Bake")
    mat.use_nodes = True
    target.data.materials.append(mat)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    target.select_set(True)
    bpy.context.view_layer.objects.active = target
    lo = np.array(lo, np.float32)

    def run(kind, samples, make):
        nt = mat.node_tree
        nt.nodes.clear()
        image = bpy.data.images.new("B", size, size, alpha=False, float_buffer=True, is_data=True)
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = image
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        make(nt, out)
        nt.nodes.active = tex
        s.cycles.samples = samples
        t = time.time()
        bpy.ops.object.bake(type=kind, margin=s.render.bake.margin, use_clear=True)
        px = np.empty(size * size * 4, np.float32)
        image.pixels.foreach_get(px)
        bpy.data.images.remove(image)
        print(f"BAKE {kind} {samples} {time.time() - t:.1f}s", flush=True)
        return px.reshape(size, size, 4)[..., :3]

    def emit(nt, out, socket):
        e = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(socket, e.inputs["Color"])
        nt.links.new(e.outputs[0], out.inputs["Surface"])

    def ao(nt, distance, inside, samples):
        n = nt.nodes.new("ShaderNodeAmbientOcclusion")
        n.inputs["Distance"].default_value = distance
        n.inside = inside
        n.samples = samples
        return n.outputs["AO"]

    def make_ao(nt, out):
        c = nt.nodes.new("ShaderNodeCombineColor")
        nt.links.new(ao(nt, reach[0], False, 2), c.inputs[0])
        nt.links.new(ao(nt, reach[1], False, 1), c.inputs[1])
        nt.links.new(ao(nt, reach[2], True, 1), c.inputs[2])
        emit(nt, out, c.outputs[0])

    def make_pos(nt, out):
        g = nt.nodes.new("ShaderNodeNewGeometry")
        a = nt.nodes.new("ShaderNodeVectorMath")
        a.operation = 'SUBTRACT'
        a.inputs[1].default_value = tuple(lo)
        nt.links.new(g.outputs["Position"], a.inputs[0])
        b = nt.nodes.new("ShaderNodeVectorMath")
        b.operation = 'SCALE'
        b.inputs["Scale"].default_value = 1 / span
        nt.links.new(a.outputs[0], b.inputs[0])
        emit(nt, out, b.outputs[0])

    def make_nor(nt, out):
        g = nt.nodes.new("ShaderNodeNewGeometry")
        a = nt.nodes.new("ShaderNodeVectorMath")
        a.operation = 'MULTIPLY_ADD'
        a.inputs[1].default_value = (0.5, 0.5, 0.5)
        a.inputs[2].default_value = (0.5, 0.5, 0.5)
        nt.links.new(g.outputs["Normal"], a.inputs[0])
        emit(nt, out, a.outputs[0])

    def make_id(nt, out):
        c = nt.nodes.new("ShaderNodeCombineColor")
        for k, name in enumerate(("mi", "pid")):
            a = nt.nodes.new("ShaderNodeAttribute")
            a.attribute_name = name
            d = nt.nodes.new("ShaderNodeMath")
            d.operation = 'MULTIPLY_ADD'
            d.inputs[1].default_value = 1 / 2048
            d.inputs[2].default_value = 0.25 / 2048
            nt.links.new(a.outputs["Fac"], d.inputs[0])
            nt.links.new(d.outputs[0], c.inputs[k])
        c.inputs[2].default_value = 1.0
        emit(nt, out, c.outputs[0])

    def make_tan(nt, out):
        d = nt.nodes.new("ShaderNodeBsdfDiffuse")
        b = nt.nodes.new("ShaderNodeBevel")
        b.samples = 4
        b.inputs["Radius"].default_value = corner
        nt.links.new(b.outputs[0], d.inputs["Normal"])
        nt.links.new(d.outputs[0], out.inputs["Surface"])

    r = {}
    ids = run('EMIT', 1, make_id)
    r["mi"] = np.floor(ids[..., 0] * 2048).astype(np.int16)
    r["pid"] = np.floor(ids[..., 1] * 2048).astype(np.int16)
    r["cover"] = ids[..., 2] > 0.5
    pos = run('EMIT', 4, make_pos)
    r["pos"] = pos * span + lo
    # 遠くへ置いて焼いた部品は、元の位置に戻す。
    hidden = [k for k, (_, q) in enumerate(owners) if getattr(q, "hidden", False)]
    if hidden:
        r["pos"][np.isin(r["pid"], hidden)] = 0.0
    r["nor"] = run('EMIT', 4, make_nor) * 2 - 1
    a = run('EMIT', samples, make_ao)
    r["ao"], r["cav"], r["edge"] = a[..., 0].copy(), a[..., 1].copy(), 1 - a[..., 2]
    if apart > 0:
        co = np.empty(len(target.data.vertices) * 3, np.float32)
        target.data.vertices.foreach_get("co", co)
        side = int(math.ceil(len(owners) ** (1 / 3)))
        offset = np.concatenate([np.tile(np.array([k % side, k // side % side, k // side // side], np.float32) * apart, (len(q.co), 1)) for k, (_, q) in enumerate(owners)])
        target.data.vertices.foreach_set("co", (co.reshape(-1, 3) + offset).ravel())
        target.data.update()

        def make_edge(nt, out):
            emit(nt, out, ao(nt, reach[2], True, 2))
        r["edge"] = 1 - run('EMIT', samples, make_edge)[..., 0].copy()
        target.data.vertices.foreach_set("co", co)
        target.data.update()
    r["tan"] = run('NORMAL', max(8, samples // 4), make_tan) * 2 - 1
    r["names"] = [kit.parts[i].name for i, _ in owners]
    r["mats"] = list(kit.mats)
    return r
