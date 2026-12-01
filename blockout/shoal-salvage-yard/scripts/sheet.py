from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1] / "renders"
PIECES = [
    ("scrap-ship", "Stripped warship"), ("breaker-rig", "Shipbreaking rig"),
    ("cutting-cradle", "Hull-mounted cutter"), ("mess-hab", "Crew mess"), ("grow-dome", "Grow dome"),
    ("plate-sled", "Plate sled"), ("tow-winch", "Tow winch"),
    ("stores-raft", "Stores raft"), ("claim-beacon", "Claim beacon"),
]


def font(size):
    for path in ("C:/Windows/Fonts/bahnschrift.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(path, size)
        except OSError:
            continue
    return ImageFont.load_default(size)


def main():
    cell_w, cell_h = 420, 354
    sheet = Image.new("RGB", (cell_w * 3 + 48, cell_h * 3 + 113), "#101222")
    draw = ImageDraw.Draw(sheet)
    draw.text((24, 14), "Shoal salvage yard", fill="#eee4ce", font=font(39))
    draw.text((27, 65), "Individual models enlarged to show detail", fill="#aeb0b8", font=font(19))
    for index, (tag, label) in enumerate(PIECES):
        x = 24 + index % 3 * cell_w
        y = 102 + index // 3 * cell_h
        photo = Image.open(ROOT / (tag + ".png")).convert("RGB")
        photo.thumbnail((cell_w - 12, cell_h - 50), Image.Resampling.LANCZOS)
        sheet.paste(photo, (x + (cell_w - photo.width)//2, y))
        draw.line((x + 10, y + 304, x + cell_w-10, y + 304), fill="#383b46")
        draw.text((x + 13, y + 312), label, font=font(24), fill="#eee4ce")
    sheet.save(ROOT / "salvage-kit.png")


if __name__ == "__main__":
    main()
