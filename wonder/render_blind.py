"""Render each generated track as one unlabeled 200x200 PNG."""
import json
from PIL import Image, ImageDraw

d = json.load(open("wonder/blind_tracks.json", encoding="utf-8"))
for p in d["panels"]:
    xs, ys = [], []
    for x, y, *_ in p["hero"] + [q for s in p["ships"] for q in s]:
        xs.append(x); ys.append(y)
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    span = max(max(xs) - min(xs), max(ys) - min(ys), 20) * 1.08
    img = Image.new("RGB", (200, 200), (11, 14, 20)); dr = ImageDraw.Draw(img)
    def X(x): return 100 + (x - cx) / span * 190
    def Y(y): return 100 - (y - cy) / span * 190
    for r in p["rocks"]:
        rr = r["r"] / span * 190
        if -20 < X(r["x"]) < 220 and -20 < Y(r["y"]) < 220:
            dr.ellipse([X(r["x"]) - rr, Y(r["y"]) - rr, X(r["x"]) + rr, Y(r["y"]) + rr], fill=(42, 49, 64))
    for s in p["ships"]:
        pts = [(X(x), Y(y)) for x, y, *_ in s]
        if len(pts) > 1: dr.line(pts, fill=(255, 180, 84), width=1)
        if pts:
            x, y = pts[-1]; dr.ellipse([x - 2, y - 2, x + 2, y + 2], fill=(255, 180, 84))
    pts = [(X(x), Y(y)) for x, y, *_ in p["hero"]]
    if len(pts) > 1: dr.line(pts, fill=(127, 212, 255), width=2)
    if pts:
        x, y = pts[-1]; dr.ellipse([x - 2, y - 2, x + 2, y + 2], fill=(127, 212, 255))
    img.save(f"wonder/blind/{p['n']}.png")
print("rendered")
