"""Game crop beside a tuner preview cell. usage: sidebyside.py frame.png x0 y0 x1 y1 preview.png px0 py0 px1 py1 title out.png"""
import sys
from PIL import Image, ImageDraw, ImageFont

f, x0, y0, x1, y1, pv, px0, py0, px1, py1, title, out = sys.argv[1:13]
H = 480
game = Image.open(f).convert("RGB").crop(tuple(map(int, (x0, y0, x1, y1))))
tun = Image.open(pv).convert("RGB").crop(tuple(map(int, (px0, py0, px1, py1))))
game = game.resize((int(game.width * H / game.height), H), Image.LANCZOS)
tun = tun.resize((int(tun.width * H / tun.height), H), Image.LANCZOS)
try:
    font = ImageFont.truetype("arial.ttf", 24)
except OSError:
    font = ImageFont.load_default()
top = 70
c = Image.new("RGB", (game.width + tun.width + 20, H + top), (8, 8, 14))
c.paste(game, (0, top)); c.paste(tun, (game.width + 20, top))
d = ImageDraw.Draw(c)
d.text((10, 6), title, fill=(230, 230, 230), font=font)
d.text((10, 38), "game (baked jet)", fill=(200, 200, 120), font=font)
d.text((game.width + 30, 38), "tuner preview", fill=(200, 200, 120), font=font)
c.save(out)
