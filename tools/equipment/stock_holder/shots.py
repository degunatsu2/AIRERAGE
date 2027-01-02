"""組み立てた .blend を撮る。
blender -b 入力.blend -P shots.py -- 出力の頭 標本数 大きさ カメラ… [color=r,g,b] [gate=0〜1] [show=名前,…]"""
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
head, samples, size = argv[0], int(argv[1]), int(argv[2])
s = bpy.context.scene
s.cycles.samples = samples
s.render.resolution_x = s.render.resolution_y = size
tag = ""
for a in argv[3:]:
    if a.startswith("color="):
        c = [float(v) for v in a[6:].split(",")]
        bpy.data.node_groups["SH_ResonanceColor"].nodes["Resonance"].outputs[0].default_value = (*c, 1)
    elif a.startswith("gate="):
        bpy.data.objects["StockHolder"]["gate_open"] = float(a[5:])
        bpy.data.objects["StockHolder"].update_tag()
    elif a.startswith("show="):
        # 出す集まり（body・receiver・wrist・waist・chest・wear）。
        names = {"body": "StockHolder_Body", "wear": "Wear_Test"}
        want = {names.get(n, "Adapter_" + n.capitalize()) for n in a[5:].split(",")}
        for c in bpy.data.collections:
            if c.name.startswith(("Adapter_", "Wear_Test", "StockHolder_Body")):
                c.hide_render = c.name not in want
        wear = "Wear_Test" in want
        bpy.data.collections["Lights_Product"].hide_render = wear
        bpy.data.collections["Lights_Wear"].hide_render = not wear
        if wear:
            # 写しの元は隠すと写しも消えるので、元を場面から外す（写しは残る）。
            for c in ("StockHolder_Body", "Adapter_Receiver", "Adapter_Wrist", "Adapter_Waist", "Adapter_Chest"):
                col = bpy.data.collections[c]
                col.hide_render = False
                for holder in [s.collection, *bpy.data.collections]:
                    if c in holder.children:
                        holder.children.unlink(col)
    elif a == "parts=1":
        # 部品を前後に離して見せる。
        far = {"SH_Core_Glass": -84, "SH_Accent_Ring": -70, "SH_Core_Inner": -50, "SH_Accent_Line": -26, "SH_Hinge": -30, "SH_Body_Frame": -14, "SH_Lock_Gate": -14,
               "SH_Core_Housing": 32, "SH_Details": 46, "SH_Back_Mount": 64}
        bpy.data.objects["SH_Engraving"].hide_render = True
        for name, y in far.items():
            if name in bpy.data.objects:
                bpy.data.objects[name].location.y += y
    elif a.startswith("tag="):
        tag = "_" + a[4:]
for a in argv[3:]:
    if "=" in a:
        continue
    s.camera = bpy.data.objects["Cam_" + a]
    s.render.filepath = f"{head}_{a}{tag}.png"
    bpy.ops.render.render(write_still=True)
