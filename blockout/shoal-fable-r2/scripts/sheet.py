from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

folder = Path(__file__).resolve().parents[1]
renders = folder / "renders"
concept = Image.open(folder.parents[1] / "concepts/r1/p2-shoal-wreck-kit-1.png").convert("RGB")
specs = [
    ("Snapped bridge tower", "snapped-bridge", (1070, 0, 1536, 495)),
    ("Tangled girders", "girder-cluster", (0, 528, 500, 955)),
    ("Gutted fighter", "gutted-fighter", (556, 518, 1040, 938)),
]
navy = (17, 19, 38)
canvas = Image.new("RGB", (1500, 970), navy)
draw = ImageDraw.Draw(canvas)


def font(size):
    for face in ("C:/Windows/Fonts/bahnschrift.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(face, size)
        except OSError:
            continue
    return ImageFont.load_default(size)


def cell(image, x, y, width, height):
    image.thumbnail((width, height), Image.Resampling.LANCZOS)
    canvas.paste(image, (x + (width - image.width)//2, y + (height - image.height)//2))


draw.text((32, 17), "Shoal wreck field", font=font(44), fill=(241, 231, 209))
draw.text((34, 84), "CONCEPT", font=font(19), fill=(211, 161, 119))
for i, (title, tag, crop) in enumerate(specs):
    x = 22 + i * 490
    cell(concept.crop(crop), x, 115, 474, 325)
    cell(Image.open(renders / f"{tag}.png").convert("RGB"), x, 485, 474, 402)
    draw.text((x + 15, 902), title, font=font(28), fill=(238, 230, 218))
draw.line((33, 454, 1467, 454), fill=(61, 62, 77), width=1)
draw.text((34, 465), "BLENDER", font=font(19), fill=(211, 161, 119))
canvas.save(renders / "shoal-parts.png", optimize=True)
