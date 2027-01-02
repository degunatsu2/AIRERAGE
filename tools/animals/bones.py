"""骨の一覧（彫る道具を読み込まずに使える形。Blender の中には scikit-image がないため、動物のファイルから BONES・SIDED・STRAND だけを読む）。"""
import ast
import os


def _values(name):
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), name + ".py")
    with open(path, encoding="utf-8") as f:
        tree = ast.parse(f.read())
    found = {}
    import numpy as np
    for node in tree.body:
        if isinstance(node, ast.Assign) and isinstance(node.targets[0], ast.Name) and node.targets[0].id in ("SHOULDER", "ELBOW", "WRIST", "KNUCKLE", "FINGER", "BONES", "SIDED", "STRAND"):
            found[node.targets[0].id] = eval(compile(ast.Expression(node.value), path, "eval"), {"np": np, "tuple": tuple, **found})
    return found


def load(name):
    """名前 → (親, 関節, 先) と、左 → 右の名前。"""
    d = _values(name)
    bones, mirror = {}, {}
    for side, y in ((".L", 1), (".R", -1)):
        for bone, (parent, head, tail) in d["BONES"].items():
            sided = bone in d["SIDED"]
            if not sided and y < 0:
                continue
            full = bone + side if sided else bone
            up = parent + side if parent in d["SIDED"] else parent
            bones[full] = (up, (head[0], head[1] * y, head[2]), (tail[0], tail[1] * y, tail[2]))
            if sided and y > 0:
                mirror[full], mirror[bone + ".R"] = bone + ".R", full
    return bones, mirror


def strand(name):
    """毛 1 本の間隔（m）。"""
    return _values(name).get("STRAND", 0.003)
