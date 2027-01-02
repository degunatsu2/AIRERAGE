#!/usr/bin/env python3
"""ステージの当たり・ギミック・導線・コインを 1 枚の絵にする（tools/coins。Pillow だけを使う）。

使い方: python3 -I draw.py <ステージの JSON> <出力の PNG> [導線の結果 .plan.json]
"""
import json
import sys

from PIL import Image, ImageDraw, ImageFont

SCALE = 16
KINDS = ["JumpPad", "Updraft", "Ring", "Lane", "Launcher", "Bumper", "Gust", "Ice", "LowGrav", "Warp", "Hazard", "Blizzard", "Water",
         "Grab", "Coil", "Ladder"]


def main():
    stage = json.load(open(sys.argv[1], encoding="utf-8"))
    plan = json.load(open(sys.argv[3], encoding="utf-8")) if len(sys.argv) > 3 else None
    b = stage["Bounds"]
    boxes = stage["Boxes"]
    pts = [(c["Position"]["X"], c["Position"]["Y"]) for c in stage["Coins"]] + [(k["Position"]["X"], k["Position"]["Y"]) for k in stage["Banks"]]
    if plan:
        for line in plan["lines"]:
            pts += [(x, y) for x, y in line["path"]] + [(c[0], c[1]) for c in line["coins"]]
    bmin, bmax = {"X": b["MinX"], "Y": b["MinY"]}, {"X": b["MaxX"], "Y": b["MaxY"]}
    lo_x = max(bmin["X"], min(p[0] for p in pts) - 6)
    hi_x = min(bmax["X"], max(p[0] for p in pts) + 6)
    lo_y = max(bmin["Y"], min(p[1] for p in pts) - 6)
    hi_y = min(bmax["Y"], max(p[1] for p in pts) + 5)
    w, h = int((hi_x - lo_x) * SCALE), int((hi_y - lo_y) * SCALE)
    image = Image.new("RGB", (w, h), (24, 28, 38))
    draw = ImageDraw.Draw(image, "RGBA")
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except OSError:
        font = ImageFont.load_default()

    def at(x, y):
        return ((x - lo_x) * SCALE, (hi_y - y) * SCALE)

    for x in range(int(lo_x) // 5 * 5, int(hi_x) + 5, 5):
        draw.line([at(x, lo_y), at(x, hi_y)], fill=(255, 255, 255, 44 if x % 10 == 0 else 20))
        draw.text((at(x, 0)[0] + 2, h - 14), str(x), font=font, fill=(200, 200, 200))
    for y in range(int(lo_y) // 5 * 5, int(hi_y) + 5, 5):
        draw.line([at(lo_x, y), at(hi_x, y)], fill=(255, 255, 255, 44 if y % 10 == 0 else 20))
        draw.text((2, at(0, y)[1]), str(y), font=font, fill=(200, 200, 200))

    def rect(x0, y0, x1, y1, **kw):
        a, c = at(x0, y1), at(x1, y0)
        draw.rectangle([a, c], **kw)

    for z in stage["Zones"]:
        g = lambda n: z.get(n, z.get(f"<{n}>k__BackingField"))
        kind = g("Kind")
        c = {"X": (g("MinX") + g("MaxX")) / 2, "Y": (g("MinY") + g("MaxY")) / 2}
        half = {"X": (g("MaxX") - g("MinX")) / 2, "Y": (g("MaxY") - g("MinY")) / 2}
        color = [(90, 230, 110), (120, 200, 255), (255, 200, 60), (200, 120, 255), (255, 140, 60), (255, 90, 160), (160, 230, 255), (255, 60, 60)][kind % 8]
        rect(c["X"] - half["X"], c["Y"] - half["Y"], c["X"] + half["X"], c["Y"] + half["Y"], fill=color + (36,), outline=color + (150,))
        d = g("Direction")
        draw.line([at(c["X"], c["Y"]), at(c["X"] + d["X"] * 2, c["Y"] + d["Y"] * 2)], fill=color + (255,), width=3)
        name = KINDS[kind]
        draw.text(at(c["X"] - half["X"], c["Y"] + half["Y"]), f"{name} {g('Power'):g}", font=font, fill=color + (255,))
    for box in boxes:
        rect(box["Min"]["X"], box["Min"]["Y"], box["Max"]["X"], box["Max"]["Y"], fill=(96, 102, 118),
             outline=(255, 150, 50) if box["Attachable"] else (130, 215, 255))
    for p in stage["Platforms"]:
        g = lambda n: p.get(n, p.get(f"<{n}>k__BackingField"))
        o, s = g("Origin"), g("HalfSize")
        rect(o["X"] - s["X"], o["Y"] - s["Y"], o["X"] + s["X"], o["Y"] + s["Y"], outline=(80, 255, 255), fill=(80, 255, 255, 60))
        keys = [(o["X"] + k["Offset"]["X"], o["Y"] + k["Offset"]["Y"]) for k in g("_keys")]
        if len(keys) > 1:
            draw.line([at(x, y) for x, y in keys], fill=(80, 255, 255, 160))
    for a in stage["Anchors"]:
        x, y = at(a["X"], a["Y"])
        draw.polygon([(x, y - 8), (x + 8, y), (x, y + 8), (x - 8, y)], fill=(255, 240, 80))
        draw.text((x + 9, y - 6), f"{a['X']:g},{a['Y']:g}", font=font, fill=(255, 240, 80))
    for k in stage["Banks"]:
        x, y = at(k["Position"]["X"], k["Position"]["Y"])
        r = 1.7 * SCALE
        draw.ellipse([x - r, y - r, x + r, y + r], outline=(90, 255, 160), width=2)
        draw.text((x - 12, y - 6), "BANK", font=font, fill=(90, 255, 160))
    for s in stage["Spawns"]:
        x, y = at(s["x"], s["y"])
        draw.polygon([(x, y - 7), (x + 6, y + 6), (x - 6, y + 6)], outline=(255, 255, 255))
    rect(bmin["X"], bmin["Y"], bmax["X"], bmax["Y"], outline=(255, 60, 60))

    def coin(x, y, v, faded=False):
        x, y = at(x, y)
        alpha = 110 if faded else 255
        if v == 1:
            draw.ellipse([x - 4, y - 4, x + 4, y + 4], fill=(255, 205, 60, alpha))
        elif v == 3:
            draw.polygon([(x, y - 9), (x + 8, y + 6), (x - 8, y + 6)], fill=(255, 170, 0, alpha))
        elif v == 20:
            draw.ellipse([x - 9, y - 9, x + 9, y + 9], fill=(255, 40, 40, alpha), outline=(255, 220, 220, alpha))
        else:
            draw.line([(x - 9, y - 9), (x + 9, y + 9)], fill=(255, 120, 255, alpha), width=3)
            draw.line([(x - 9, y + 9), (x + 9, y - 9)], fill=(255, 120, 255, alpha), width=3)

    for c in stage["Coins"]:
        if plan is None or c["Kind"] != 0:
            coin(c["Position"]["X"], c["Position"]["Y"], c["Value"])
    if plan:
        palette = [(255, 120, 120), (120, 255, 160), (120, 170, 255), (255, 220, 120), (230, 130, 255), (120, 255, 255), (255, 170, 90)]
        for i, line in enumerate(plan["lines"]):
            color = palette[(i // 2) % len(palette)]
            if len(line["path"]) > 1:
                draw.line([at(x, y) for x, y in line["path"]], fill=color + (190,), width=2)
            if line["path"] and not line["name"].endswith("（反対側）"):
                x, y = at(*line["path"][0])
                draw.text((x + 4, y + 4), str(i // 2 + 1), font=font, fill=(255, 255, 255))
        for line in plan["lines"]:
            for x, y, v in line["coins"]:
                coin(x, y, v)
    image.save(sys.argv[2])


if __name__ == "__main__":
    main()
