from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

directory = Path(__file__).resolve().parents[1] / "renders"
panels = (("previous-tower.png", "Previous   /   Catwalks"),
          ("bridge-wing.png", "Revised   /   Enclosed wing and broken ribs"))
width, height = 896, 810
canvas = Image.new("RGB", (2 * width + 2, height + 68), "#101222")
draw = ImageDraw.Draw(canvas)
for face in ("C:/Windows/Fonts/bahnschrift.ttf", "DejaVuSans.ttf"):
    try:
        face = ImageFont.truetype(face, 29)
        break
    except OSError:
        face = ImageFont.load_default(size=29)
for index, (file, title) in enumerate(panels):
    x = index * (width + 2)
    canvas.paste(Image.open(directory / file).convert("RGB"), (x, 68))
    draw.text((x + 25, 20), title, font=face, fill="#e9e0cc")
draw.line((width, 14, width, height + 52), fill="#3a3c4d")
canvas.save(directory / "tower-comparison.png")
