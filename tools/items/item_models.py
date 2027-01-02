"""アイテムの 3D モデル（40 個）を Blender で作り、FBX に書き出す（docs/20 10 章）。

使い方（リポジトリの直下で）:
  blender -b -noaudio --python-exit-code 1 -P tools/items/item_models.py -- [--only 名前,名前] [--preview フォルダ] [--no-export]
書き出し先は Assets/_Project/Resources/ItemModels/<ItemId の名前>.fbx。Unity のアイコンの絵は ItemIconBaker が FBX から撮る。
正面は -Y（Blender の正面の視点から見える向き）、上は +Z。形の作り方の調べものは docs/20 10 章。
アイテムごとの形は models_*.py（ここは 1〜6・9・24・27・36 と、全体をまとめる表）。
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import itemlib  # noqa: E402
import models_active  # noqa: E402
import models_passive  # noqa: E402
from itemlib import Builder, Mat  # noqa: E402
from palette import (BLACK, GOLD, GOLD_DARK, IRON, ORBITRON, ROOT, SILVER)  # noqa: E402

OUT = os.path.join(ROOT, "Assets", "_Project", "Resources", "ItemModels")


# ---------------------------------------------------------------------------------------------------------------------------------
# ブースター（1〜6）: ゲームの札と同じ「ダッシュの線の付いた文字」を、斜めの板（ゲームの斜めの札と同じ 18°）に載せた紋章にする。
# 極は金色の文字と、金の縁の板と、上の小さな宝石。
# ---------------------------------------------------------------------------------------------------------------------------------

def booster(b, letter, color, dash, ex=False):
    slant = math.tan(math.radians(18))
    w, h = 1.25, 1.0
    plate = [(-w / 2 - h / 2 * slant, -h / 2), (w / 2 - h / 2 * slant, -h / 2), (w / 2 + h / 2 * slant, h / 2), (-w / 2 + h / 2 * slant, h / 2)]
    # 板: 通常は暗い紺、極はその色の深い色（金の文字が沈まないように）。
    plate_color = tuple(c * 0.28 for c in color) if ex else (0.07, 0.08, 0.12)
    b.prism(plate, 0.16, Mat(plate_color, metal=0.5, smooth=0.75), loc=(0, 0.06, 0), bevel=0.035)
    rim_mat = GOLD if ex else Mat(tuple(min(1, c * 0.55 + 0.1) for c in color), metal=0.8, smooth=0.75)
    outer = [(x * 1.08, z * 1.1) for (x, z) in plate]
    inner = [(x * 0.97, z * 0.95) for (x, z) in plate]
    # 縁（外の輪郭から内の輪郭を抜いた枠）を 4 本の棒で。
    for i in range(4):
        p0, p1 = outer[i], outer[(i + 1) % 4]
        q0, q1 = inner[i], inner[(i + 1) % 4]
        b.prism([p0, p1, q1, q0], 0.2, rim_mat, loc=(0, 0.05, 0), bevel=0.012)
    letter_mat = GOLD if ex else Mat(color, metal=0.15, smooth=0.85, glow=0.28)
    b.text(letter, ORBITRON, 0.95, 0.22, letter_mat, loc=(0.12, -0.1, 0.0), bevel=0.018)
    # ダッシュの線（左へ流れる 3 本。角の丸い棒）。
    dash_mat = Mat(dash, smooth=0.8, glow=0.75) if not ex else Mat((1.0, 0.86, 0.4), metal=0.6, smooth=0.85, glow=0.45)
    for (z, x0, x1) in ((0.24, -0.62, -0.22), (0.0, -0.78, -0.3), (-0.24, -0.58, -0.24)):
        x0s, x1s = x0 + z * slant, x1 + z * slant
        b.tube([(x0s, -0.1, z), (x1s, -0.1, z)], 0.045, dash_mat, sides=12)
        b.sphere(0.045, dash_mat, loc=(x0s, -0.1, z), seg=12, rings=8)
        b.sphere(0.045, dash_mat, loc=(x1s, -0.1, z), seg=12, rings=8)
    if ex:
        gem = Mat((1.0, 0.25, 0.3) if letter == "R" else (0.3, 0.95, 0.5) if letter == "E" else (0.35, 0.8, 1.0), smooth=0.95, glow=0.35)
        b.lathe([(0, -0.08), (0.11, 0.0), (0.08, 0.05), (0, 0.06)], gem, loc=(h / 2 * slant, -0.02, 0.6), rot=(90, 0, 0), seg=8, smooth=False)
        for s in (-1, 1):
            b.prism([(0, 0), (0.18, 0.04), (0.06, 0.12)], 0.06, GOLD, loc=(h / 2 * slant + s * 0.12, 0.0, 0.55), scale=(s, 1, 1), bevel=0.01)


def quick_booster(b):
    booster(b, "Q", (0.45, 0.85, 1.0), (0.25, 0.55, 1.0))


def energy_booster(b):
    booster(b, "E", (0.4, 0.95, 0.45), (1.0, 0.9, 0.3))


def ultimate_booster(b):
    booster(b, "R", (1.0, 0.33, 0.33), (1.0, 0.55, 0.75))


def quick_booster_ex(b):
    booster(b, "Q", (0.45, 0.85, 1.0), (0.25, 0.55, 1.0), ex=True)


def energy_booster_ex(b):
    booster(b, "E", (0.4, 0.95, 0.45), (1.0, 0.9, 0.3), ex=True)


def ultimate_booster_ex(b):
    booster(b, "R", (1.0, 0.33, 0.33), (1.0, 0.55, 0.75), ex=True)


# ---------------------------------------------------------------------------------------------------------------------------------
# 9 グリーンバナナ: 実の断面は角の丸い五角形（稜が 5 本）。付け根の軸（果柄）と、先の黒い花の跡。全体が弧を描いて反る。
# ---------------------------------------------------------------------------------------------------------------------------------

def green_banana(b):
    n = 28
    pts, radii = [], []
    for i in range(n + 1):
        t = i / n
        a = math.radians(200 + 140 * t)
        pts.append((1.0 * math.cos(a), 0.0, 0.55 + 1.0 * math.sin(a)))
        radii.append(0.05 + 0.2 * math.sin(math.pi * min(1.0, t * 1.12)) ** 0.8 if t < 0.95 else 0.06)
    prof = []
    for i in range(5):
        for j in range(4):
            a = 2 * math.pi * (i + j / 4) / 5
            r = 0.92 + 0.08 * math.cos(2 * math.pi * j / 4)
            prof.append((r * math.cos(a), r * math.sin(a)))
    peel = Mat((0.42, 0.74, 0.16), smooth=0.55, grad=('x', (0.72, 0.86, 0.22), -0.4, 0.9))
    b.tube(pts, 0.2, peel, radii=radii, profile=prof)
    end = pts[-1]
    b.cyl(0.055, 0.12, Mat((0.12, 0.09, 0.05), smooth=0.3), loc=(end[0] + 0.04, 0, end[2] + 0.04), rot=(0, -40, 0), verts=10)
    start = pts[0]
    stem = [(start[0] - 0.02 * i, 0.0, start[2] + 0.07 * i) for i in range(5)]
    b.tube(stem, 0.05, Mat((0.3, 0.5, 0.12), smooth=0.4), sides=6)


# ---------------------------------------------------------------------------------------------------------------------------------
# 27 砂岩ボール: 切頂二十面体（サッカーボールの 12 の五角形と 20 の六角形）を球に寄せ、継ぎ目を彫った砂岩。五角形は焦げ茶の砂岩。
# ---------------------------------------------------------------------------------------------------------------------------------

def sandstone_ball(b):
    import bmesh
    import bpy
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
    bm.edges.ensure_lookup_table()
    edge = (bm.edges[0].verts[0].co - bm.edges[0].verts[1].co).length
    bmesh.ops.bevel(bm, geom=list(bm.verts), offset=edge / 3, offset_type='OFFSET', affect='VERTICES', segments=1)
    light = Mat((0.86, 0.72, 0.5), smooth=0.25)
    dark = Mat((0.5, 0.33, 0.2), smooth=0.25)
    groove = Mat((0.34, 0.24, 0.15), smooth=0.15)
    li, di, gi = b.mat(light), b.mat(dark), b.mat(groove)
    faces = list(bm.faces)
    res = bmesh.ops.inset_individual(bm, faces=faces, thickness=0.035, depth=0.0)
    inner = set(faces)
    for f in bm.faces:
        f.material_index = gi
    for f in inner:
        f.material_index = di if len(f.verts) == 5 else li
    # 球に寄せる（継ぎ目は少し内側に）。
    bmesh.ops.subdivide_edges(bm, edges=list(bm.edges), cuts=2, use_grid_fill=True)
    for v in bm.verts:
        v.co = v.co.normalized()
    groove_verts = set()
    for f in bm.faces:
        if f.material_index == gi:
            groove_verts.update(f.verts)
    for v in groove_verts:
        v.co *= 0.965
    mesh = bpy.data.meshes.new("Ball")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Ball", mesh)
    bpy.context.scene.collection.objects.link(obj)
    b._register(obj, light)
    attr = mesh.attributes["mi"]
    for i, poly in enumerate(mesh.polygons):
        attr.data[i].value = poly.material_index
        poly.material_index = 0


# ---------------------------------------------------------------------------------------------------------------------------------
# 24 名刀『櫓落とし』: 反りのある刀身（切先・鎬・刃文）、はばき、鍔（透かしの丸鍔）、柄（鮫皮に菱の柄巻）、縁と頭。刀身は臙脂色。
# ---------------------------------------------------------------------------------------------------------------------------------

def yaguraotoshi(b):
    # 小さなアイコンでも刀に見えるように、本物よりも刀身を短く太くし、斜め上に向ける。
    sori = 0.16
    length = 2.2

    def spine(t):
        x = -1.2 + length * t
        z = sori * math.sin(math.pi * t * 0.9) * t
        return x, z

    # 刀身（棟と刃の輪郭）。
    top, bottom = [], []
    n = 24
    for i in range(n + 1):
        t = i / n
        x, z = spine(t)
        width = 0.21 - 0.05 * t
        if t > 0.86:
            k = (t - 0.86) / 0.14
            top.append((x, z + width * 0.5 * (1 - k * 0.2)))
            bottom.append((x, z - width * 0.5 * (1 - k) ** 0.6))
        else:
            top.append((x, z + width * 0.5))
            bottom.append((x, z - width * 0.5))
    tip_x, tip_z = spine(1.0)
    outline = top + [(tip_x + 0.1, tip_z + 0.07)] + list(reversed(bottom))
    blade = Mat((0.5, 0.06, 0.11), metal=0.85, smooth=0.88)
    b.prism(outline, 0.05, blade, bevel=0.016, segments=2)
    # 刃文（刃の側の明るい波の帯。少し光る）。
    hamon = []
    for i in range(n - 2):
        t = i / n
        x, z = spine(t)
        width = 0.21 - 0.05 * t
        wave = 0.016 * math.sin(t * 34)
        hamon.append((x, z - width * 0.5 + 0.05 + wave))
    hamon_low = [(x, z - 0.04) for (x, z) in hamon]
    b.prism(hamon_low + list(reversed(hamon)), 0.056, Mat((0.98, 0.6, 0.66), metal=0.6, smooth=0.9, glow=0.4))
    # 鎬の線（刀身の真ん中の細い稜）。
    ridge = [(spine(i / n)[0], -0.028, spine(i / n)[1] + 0.02) for i in range(int(n * 0.88))]
    b.tube(ridge, 0.008, Mat((0.75, 0.2, 0.26), metal=0.9, smooth=0.9), sides=6)
    # はばき（金）・鍔（黒い鉄の丸鍔に金の縁、透かしの穴）・柄（白い鮫皮に黒紫の菱の柄巻）・縁と頭。
    b.box((0.14, 0.08, 0.24), GOLD, loc=(-1.25, 0, 0.0), bevel=0.016)
    b.cyl(0.32, 0.05, Mat((0.16, 0.14, 0.13), metal=0.8, smooth=0.45), loc=(-1.34, 0, 0.0), rot=(0, 90, 0), verts=48, bevel=0.014,
          scale=(1, 0.8, 1))
    for s in (-1, 1):
        b.cyl(0.075, 0.056, BLACK, loc=(-1.34, 0, s * 0.19), rot=(0, 90, 0), verts=16)
    b.torus(0.3, 0.02, GOLD_DARK, loc=(-1.34, 0, 0), rot=(0, 90, 0), major=48, minor=8, scale=(1, 0.8, 1))
    grip_len = 0.72
    b.cyl(0.095, grip_len, Mat((0.92, 0.9, 0.84), smooth=0.3), loc=(-1.37 - grip_len / 2, 0, -0.01), rot=(0, 90, 0), verts=24,
          scale=(1, 0.8, 1))
    wrap = Mat((0.16, 0.07, 0.14), smooth=0.35)
    for i in range(6):
        x = -1.45 - i * 0.11
        b.box((0.075, 0.17, 0.2), wrap, loc=(x, 0, -0.01), rot=(45, 0, 0), bevel=0.016, segments=2)
    b.cyl(0.105, 0.06, GOLD_DARK, loc=(-1.38, 0, -0.01), rot=(0, 90, 0), verts=24, scale=(1, 0.8, 1), bevel=0.012)
    b.cyl(0.1, 0.09, Mat((0.18, 0.16, 0.15), metal=0.85, smooth=0.5), loc=(-1.38 - grip_len - 0.02, 0, -0.01), rot=(0, 90, 0),
          verts=24, scale=(1, 0.8, 1), bevel=0.025)
    b.rotate_all = (0, -38, 0)


# ---------------------------------------------------------------------------------------------------------------------------------
# 36 ポケットロケット: 胴（白と赤の帯）、先のノーズコーン、4 枚の後退翼、丸窓（枠とガラス）、ノズル。全体を斜め上に向ける。
# ---------------------------------------------------------------------------------------------------------------------------------

def pocket_rocket(b):
    red = Mat((0.92, 0.16, 0.14), smooth=0.7)
    white = Mat((0.95, 0.95, 0.93), smooth=0.6)
    b.lathe([(0.0, -0.95), (0.22, -0.9), (0.3, -0.7), (0.33, -0.2), (0.32, 0.2), (0.28, 0.45)], white)
    b.lathe([(0.28, 0.45), (0.22, 0.65), (0.12, 0.82), (0.0, 0.9)], red)
    b.lathe([(0.335, -0.32), (0.345, -0.2), (0.335, -0.08)], red)
    b.lathe([(0.0, -0.92), (0.18, -0.92), (0.2, -0.98), (0.25, -1.13), (0.19, -1.1), (0.0, -1.06)], IRON)
    for k in range(4):
        fin = b.prism([(0.0, -0.95), (0.42, -1.07), (0.44, -0.9), (0.0, -0.42)], 0.05, red, bevel=0.015)
        fin.location = (0.27 * math.cos(math.radians(90 * k + 45)), 0.27 * math.sin(math.radians(90 * k + 45)), 0)
        fin.rotation_euler = (0, 0, math.radians(90 * k + 45))
    b.torus(0.12, 0.025, SILVER, loc=(0, -0.31, 0.15), rot=(90, 0, 0), major=32, minor=10)
    b.sphere(0.105, Mat((0.4, 0.75, 1.0), smooth=0.95, glow=0.25), loc=(0, -0.29, 0.15), scale=(1, 0.45, 1))
    b.rotate_all = (0, 40, 0)


ITEMS_BASE = {
    "QuickBooster": quick_booster,
    "EnergyBooster": energy_booster,
    "UltimateBooster": ultimate_booster,
    "QuickBoosterEx": quick_booster_ex,
    "EnergyBoosterEx": energy_booster_ex,
    "UltimateBoosterEx": ultimate_booster_ex,
    "GreenBanana": green_banana,
    "Yaguraotoshi": yaguraotoshi,
    "SandstoneBall": sandstone_ball,
    "PocketRocket": pocket_rocket,
}

# ItemId の順（1〜40）。
ORDER = [
    "QuickBooster", "EnergyBooster", "UltimateBooster", "QuickBoosterEx", "EnergyBoosterEx", "UltimateBoosterEx", "PhotonShield",
    "MagazineMagazine", "GreenBanana", "DiamondDumbbell", "SkyBoots", "GoldMagnet", "VaultKey", "IronBoots", "SteelWire", "LongHook",
    "SpareBattery", "GoldBell", "PhoenixFeather", "AdversityCharm", "SpikeSoles", "FeatherHat", "EnergyShot", "Yaguraotoshi", "EarBone",
    "IcarusWing", "SandstoneBall", "GrappleBomb", "Reflector", "FoldingPlatform", "BigMagnet", "ReturnRemote", "Hourglass", "ChainHook",
    "BubbleBarrier", "PocketRocket", "PocketTrampoline", "DecoyDoll", "BottledThunder", "BankSeal",
]
_ALL = dict(ITEMS_BASE)
_ALL.update(models_passive.ITEMS)
_ALL.update(models_active.ITEMS)
ITEMS = {name: _ALL[name] for name in ORDER if name in _ALL}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = None
    preview = None
    export = True
    i = 0
    while i < len(argv):
        if argv[i] == "--only":
            only = set(argv[i + 1].split(","))
            i += 2
        elif argv[i] == "--preview":
            preview = argv[i + 1]
            i += 2
        elif argv[i] == "--no-export":
            export = False
            i += 1
        else:
            raise SystemExit(f"知らない引数: {argv[i]}")
    os.makedirs(OUT, exist_ok=True)
    for name, build in ITEMS.items():
        if only and name not in only:
            continue
        itemlib.clear_scene()
        b = Builder(name)
        build(b)
        obj = b.finish()
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        print(f"ITEM {name}: {len(obj.data.vertices)} 頂点, 約 {tris} 三角形")
        if export:
            itemlib.export_fbx(obj, os.path.join(OUT, name + ".fbx"))
        if preview:
            os.makedirs(preview, exist_ok=True)
            itemlib.render_preview(obj, os.path.join(preview, name + ".png"))


if __name__ == "__main__":
    main()
