"""Render each pre-notice track as one unlabeled 200x200 PNG, plus a contact sheet in file order."""
import json
from PIL import Image, ImageDraw

d = json.load(open("wonder/blind3_tracks.json", encoding="utf-8"))
sheet = Image.new("RGB", (800, 800), (11, 14, 20))
for idx, p in enumerate(d["panels"]):
    pts_all = [q for s in p["ships"] for q in s] + [q for s in p.get("extras", []) for q in s]
    xs = [q[0] for q in pts_all]
    ys = [q[1] for q in pts_all]
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    span = max(max(xs) - min(xs), max(ys) - min(ys), 20) * 1.08
    img = Image.new("RGB", (200, 200), (11, 14, 20))
    dr = ImageDraw.Draw(img)

    def X(x):
        return 100 + (x - cx) / span * 190

    def Y(y):
        return 100 - (y - cy) / span * 190

    for r in p["rocks"]:
        rr = r["r"] / span * 190
        if -20 < X(r["x"]) < 220 and -20 < Y(r["y"]) < 220:
            dr.ellipse([X(r["x"]) - rr, Y(r["y"]) - rr, X(r["x"]) + rr, Y(r["y"]) + rr], fill=(42, 49, 64))
    for s in p.get("extras", []):
        pts = [(X(x), Y(y)) for x, y, *_ in s]
        if len(pts) > 1:
            dr.line(pts, fill=(140, 160, 180), width=1)
        if pts:
            x, y = pts[-1]
            dr.ellipse([x - 2, y - 2, x + 2, y + 2], outline=(140, 160, 180))
    for s in p["ships"]:
        pts = [(X(x), Y(y)) for x, y, *_ in s]
        if len(pts) > 1:
            dr.line(pts, fill=(255, 180, 84), width=1)
        if pts:
            x, y = pts[-1]
            dr.ellipse([x - 2, y - 2, x + 2, y + 2], fill=(255, 180, 84))
    img.save(f"wonder/blind3/{p['n']}.png")
    sheet.paste(img, ((idx % 4) * 200, (idx // 4) * 200))
sheet.save("wonder/blind3_sheet.png")
print("rendered")
