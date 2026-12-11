"""Bake the scattergun's Scrap Flak Shrapnel atlases from the painted source strips.

usage: python art/vfx/scattergun/bake.py [output-directory]     (default: art/vfx/scattergun/out)

Needs Pillow and numpy. Reads source/*.jpg, settings.json and tuner.template.html beside this file, and
source/flak_chunk_{a,b,c}.png when they exist (chunk renders for the tuner; without them it draws stand-in shards).
Writes ScatterMuzzle.png, ScatterStreak.png, ScatterImpact.png, values.json and tuner.html.
stdout is one JSON line: {"outDir", "values", "textures": [...], "tuner"}, all absolute paths. Everything else goes to stderr.
Exit 0 on success. Exit 1 if a source or setting is missing or invalid, paint crosses out of its sprite's column,
or a baked frame touches the edge of its cell.
"""
import base64, io, json, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

HERE = Path(__file__).resolve().parent
CELL, SUPERSAMPLE, MARGIN = 256, 2, 4
# Where each strip's sprites sit, as fractions of the sheet width.
COLUMNS = {'muzzle': [0, .25, .5, .75, 1], 'streak': [0, 1 / 3, 2 / 3, 1], 'impact': [0, .25, .5, .75, 1]}
# A painted key on the flipbook's 0..1 timeline: fade-in starts, fully in, fade-out starts, gone, scale at first sight, scale at last.
# Sampled at eight frames, each key holds for two or three frames while it grows and the next key cuts in crisply, with
# no ghost of the last one left behind: flash, peak, peak, peak, breakup, breakup, remnant, remnant fading.
MUZZLE_KEYS = [(0, 0, .06, .14, .84, 1.00), (.08, .14, .44, .56, .80, 1.06), (.44, .54, .74, .84, .92, 1.08), (.72, .82, .92, 1.12, .96, 1.10)]
IMPACT_KEYS = [(0, 0, .05, .14, .88, 1.00), (.06, .12, .46, .56, .80, 1.06), (.46, .56, .74, .84, .92, 1.08), (.74, .84, .94, 1.14, .96, 1.10)]
STRETCH = 0.04  # extra growth of the muzzle along the shot axis as a key ages; the impact is radial and gets none
BODY_LIFT = 50  # smoke and steel at least this many levels above the backdrop are opaque paint
BROAD = 2  # px: smoke and steel count as a body only where they are more than twice this wide
SEAM = 2  # px: dark seams up to twice this wide between smoke or steel faces are closed
SETTINGS = {  # key: (lowest allowed, highest allowed)
    'muzzleSize': (.2, 20), 'muzzleSeconds': (.02, 2), 'muzzleAlpha': (.01, 1),
    'streakLength': (.1, 10), 'streakFps': (1, 60), 'streakAlpha': (.01, 1), 'streakOverlap': (-1, 1),
    'impactSize': (.2, 20), 'impactSeconds': (.02, 2), 'impactAlpha': (.01, 1), 'chunkSize': (.05, 5),
}
CHUNKS = ('flak_chunk_a.png', 'flak_chunk_b.png', 'flak_chunk_c.png')


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def spread(field, px, widen=True):
    """Grow (or shrink) the bright areas of a 0..1 field by px pixels."""
    kind = ImageFilter.MaxFilter if widen else ImageFilter.MinFilter
    return np.asarray(Image.fromarray((field * 255).astype(np.uint8)).filter(kind(2 * px + 1))) / 255


def recover(path):
    """Alpha recovery for light and solid paint over a flat dark backdrop. Returns premultiplied float RGBA and the
    mask of the hot fire.

    Fire and glow are read as art/vfx/cannon/bake.py reads them: the brightest colour that could have produced the
    pixel, at the lowest alpha, so halos stay soft and carry no navy. That reading turns slate smoke and steel into
    a pale haze, and their dark seams into holes, so cool paint is read as an opaque body in its own colour instead."""
    px = np.asarray(Image.open(path).convert('RGB'), np.float64)
    border = np.concatenate([px[:6].reshape(-1, 3), px[-6:].reshape(-1, 3), px[:, :6].reshape(-1, 3), px[:, -6:].reshape(-1, 3)])
    backdrop = np.median(border, axis=0)
    lift = px - backdrop
    peak = lift.max(axis=2)
    paint = np.clip((peak - 4) / 7, 0, 1)  # JPEG noise sits under 4 levels
    glow = np.clip((lift / (255 - backdrop)).max(axis=2), 0, 1)
    warmth = (lift[..., 0] - lift[..., 2]) / np.maximum(peak, 1)  # 0 for grey, 1 for pure orange light
    hot = (glow > .8) & (warmth > .15)
    body = np.clip(peak / BODY_LIFT, 0, 1) * (1 - smooth((warmth - .35) / .25)) * paint * ~hot
    # a body has to be broad: the thin blended rim where fire meets the backdrop is fire, not a dark hairline around it
    broad = spread(spread(body, BROAD, widen=False), BROAD)
    body = body * (spread(broad, BROAD) > .3)
    seamless = spread(spread(body, SEAM), SEAM, widen=False)
    alpha = np.maximum(np.maximum(glow * paint, body), seamless)
    # compression specks far from any real paint are dropped; glow next to paint is kept whole
    near = np.asarray(Image.fromarray(((alpha > .3) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(10))) > 1
    alpha = alpha * near
    colour = np.clip(px - backdrop * (1 - alpha[..., None]), 0, 255 * alpha[..., None])
    return np.dstack([colour, alpha * 255]) / 255, hot & near


def sprites(name):
    """Cut one strip into its sprites. Each carries its premultiplied pixels, its paint box and its solid box, in sheet px,
    the middle of its column, and where its hot fire sits."""
    sheet, hot = recover(HERE / 'source' / f'{name}.jpg')
    alpha, width = sheet[..., 3], sheet.shape[1]
    cuts = [round(f * width) for f in COLUMNS[name]]
    for cut in cuts[1:-1]:
        if alpha[:, max(0, cut - 1):cut + 1].max() > .02:
            raise ValueError(f'{name}.jpg: paint crosses the column boundary at x={cut}; the sprites must stay in their columns')
    out = []
    for x0, x1 in zip(cuts, cuts[1:]):
        column = alpha[:, x0:x1]
        ys, xs = np.nonzero(column > .012)
        hy, hx = np.nonzero(column > .5)
        if not len(hy):
            raise ValueError(f'{name}.jpg: no paint found between x={x0} and x={x1}')
        box = (x0 + xs.min() - 2, ys.min() - 2, x0 + xs.max() + 3, ys.max() + 3)
        fire = np.nonzero(hot[:, x0:x1].sum(axis=1) >= 8)[0]  # rows a stray ember cannot claim
        out.append({'pixels': sheet[box[1]:box[3], box[0]:box[2]], 'box': box, 'middle': (x0 + x1) / 2,
                    'solid': (x0 + hx.min(), hy.min(), x0 + hx.max() + 1, hy.max() + 1), 'fire': fire,
                    'fireY': np.nonzero(hot[:, x0:x1])[0].mean() if len(fire) else None})
    return out


def anchored(sprite, x, y):
    """Extents of a sprite's paint around an attach point: left, right, up, down, in sheet px."""
    x0, y0, x1, y1 = sprite['box']
    sprite['anchor'] = (x - x0, y - y0)
    return x - x0, x1 - x, y - y0, y1 - y


def stamp(canvas, sprite, pivot, scale_x, scale_y, opacity):
    """Composite a premultiplied sprite over a premultiplied canvas, scaled about its attach point."""
    h, w = sprite['pixels'].shape[:2]
    size = (max(1, round(w * scale_x)), max(1, round(h * scale_y)))
    planes = [np.asarray(Image.fromarray(np.ascontiguousarray(sprite['pixels'][..., c], np.float32), 'F').resize(size, Image.LANCZOS)) for c in range(4)]
    layer = np.clip(np.dstack(planes), 0, 1) * opacity
    layer[..., :3] = np.minimum(layer[..., :3], layer[..., 3:])  # resampling must not leave colour brighter than its coverage
    left, top = round(pivot[0] - sprite['anchor'][0] * scale_x), round(pivot[1] - sprite['anchor'][1] * scale_y)
    if left < 0 or top < 0 or left + size[0] > canvas.shape[1] or top + size[1] > canvas.shape[0]:
        raise ValueError('a frame reaches outside its cell')
    region = canvas[top:top + size[1], left:left + size[0]]
    region[:] = layer + region * (1 - layer[..., 3:])


def finish(cell, name, index):
    """Premultiplied box downsample to the final cell, with the edge check."""
    s = SUPERSAMPLE
    cell = cell.reshape(CELL, s, CELL, s, 4).mean(axis=(1, 3))
    edge = max(cell[0, :, 3].max(), cell[-1, :, 3].max(), cell[:, 0, 3].max(), cell[:, -1, 3].max())
    if edge > 6 / 255:
        raise ValueError(f'{name} frame {index} touches the edge of its cell')
    return cell


def flipbook(name, keys, timeline, frames, pivot, fit, stretch):
    """Synthesise the frames of a one-shot flipbook from its painted keys."""
    cells = []
    for i in range(frames):
        u, cell = i / (frames - 1), np.zeros((CELL * SUPERSAMPLE, CELL * SUPERSAMPLE, 4))
        for sprite, (start, full, fade, gone, s0, s1) in zip(keys, timeline):
            if u < start or u >= gone:
                continue
            opacity = (smooth((u - start) / (full - start)) if full > start else 1) * (1 - smooth((u - fade) / (gone - fade)))
            age = (u - start) / (gone - start)
            grow = s0 + (s1 - s0) * (1 - (1 - age) ** 2)
            if opacity > .01:
                stamp(cell, sprite, (pivot[0] * SUPERSAMPLE, pivot[1] * SUPERSAMPLE), fit * grow * SUPERSAMPLE, fit * grow * (1 + stretch * age) * SUPERSAMPLE, opacity)
        cells.append(finish(cell, name, i))
    return cells


def still(name, index, sprite, pivot, fit):
    cell = np.zeros((CELL * SUPERSAMPLE, CELL * SUPERSAMPLE, 4))
    stamp(cell, sprite, (pivot[0] * SUPERSAMPLE, pivot[1] * SUPERSAMPLE), fit * SUPERSAMPLE, fit * SUPERSAMPLE, 1)
    return finish(cell, name, index)


def atlas(cells, columns):
    """Lay the cells out and convert to straight alpha. Colour is bled into the clear pixels around the paint, so
    bilinear sampling never pulls in black at an edge."""
    rows = -(-len(cells) // columns)
    sheet = np.zeros((rows * CELL, columns * CELL, 4))
    for i, cell in enumerate(cells):
        sheet[(i // columns) * CELL:(i // columns + 1) * CELL, (i % columns) * CELL:(i % columns + 1) * CELL] = cell
    alpha = sheet[..., 3]
    known = alpha > 1 / 510
    colour = np.where(known[..., None], sheet[..., :3] / np.where(known, alpha, 1)[..., None], 0)
    for _ in range(8):
        total, count = np.zeros_like(colour), np.zeros(known.shape)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            total += np.roll(colour * known[..., None], (dy, dx), axis=(0, 1))
            count += np.roll(known, (dy, dx), axis=(0, 1))
        grow = ~known & (count > 0)
        colour[grow] = total[grow] / count[grow][:, None]
        known = known | grow
    rgba = np.dstack([np.clip(colour, 0, 1), np.where(alpha > 1 / 510, alpha, 0)])
    return Image.fromarray((rgba * 255).round().astype(np.uint8), 'RGBA')


def bake(settings):
    muzzle, streak, impact = sprites('muzzle'), sprites('streak'), sprites('impact')
    room = CELL - 2 * MARGIN
    for name, keys in (('muzzle', muzzle), ('impact', impact)):
        if not all(len(k['fire']) for k in keys[:2]):
            raise ValueError(f'{name}.jpg: the first two keys need a bright flash to place the effect by')

    # Muzzle: the keys sit in the middle of their columns and share the nose, the bottom of the flash. The blast rises along +Y.
    nose_y = max(k['fire'].max() + 1 for k in muzzle[:2])
    reach = [anchored(k, k['middle'], nose_y) for k in muzzle]
    grown = [t[5] for t in MUZZLE_KEYS]
    side = max(max(l, r) * g for (l, r, _, _), g in zip(reach, grown))
    up = max(u * g * (1 + STRETCH) for (_, _, u, _), g in zip(reach, grown))
    below = max(d * g * (1 + STRETCH) for (_, _, _, d), g in zip(reach, grown))
    m_fit = min(room / (2 * side), room / (up + below))
    m_pivot = (CELL / 2, CELL - MARGIN - below * m_fit)
    m_cells = flipbook('ScatterMuzzle.png', muzzle, MUZZLE_KEYS, 8, m_pivot, m_fit, STRETCH)

    # Streak: every frame hangs from the top of its collar, which tucks in behind the chunk. The wake trails along -Y.
    reach = [anchored(k, (k['solid'][0] + k['solid'][2]) / 2, k['solid'][1]) for k in streak]
    s_side, s_up, s_down = max(max(l, r) for l, r, _, _ in reach), max(u for _, _, u, _ in reach), max(d for _, _, _, d in reach)
    s_fit = min(room / (2 * s_side), room / (s_up + s_down))
    s_pivot = (CELL / 2, MARGIN + s_up * s_fit)
    s_cells = [still('ScatterStreak.png', i, k, s_pivot, s_fit) for i, k in enumerate(streak)]

    # Impact: the keys sit in the middle of their columns and share the hit point, the heart of the flash. It is radial,
    # so it reads the same whichever way the quad is turned.
    hit_y = sum(k['fireY'] for k in impact[:2]) / 2
    reach = [anchored(k, k['middle'], hit_y) for k in impact]
    far = max(max(extents) * t[5] for extents, t in zip(reach, IMPACT_KEYS))
    i_fit = (CELL / 2 - MARGIN) / far
    i_cells = flipbook('ScatterImpact.png', impact, IMPACT_KEYS, 8, (CELL / 2, CELL / 2), i_fit, 0)

    images = {name: atlas(cells, columns) for name, cells, columns in
              (('ScatterMuzzle.png', m_cells, 4), ('ScatterStreak.png', s_cells, 3), ('ScatterImpact.png', i_cells, 4))}

    # World sizes. Each setting is the size of the painted art; the quad is larger by the share of the cell the art fills.
    s, r4 = settings, lambda v: round(float(v), 4)
    m_tall = (up + below) * m_fit / CELL
    s_long = s_down * s_fit / CELL
    i_wide = 2 * far * i_fit / CELL
    layout = lambda texture, columns, rows, frames: {'texture': texture, 'columns': columns, 'rows': rows, 'frames': frames, 'cellWidth': CELL, 'cellHeight': CELL}
    values = {
        'shotAxis': '+Y', 'chunkSizeWorld': s['chunkSize'], 'streakOverlapWorld': s['streakOverlap'],
        'muzzle': {**layout('ScatterMuzzle.png', 4, 2, 8), 'durationSeconds': s['muzzleSeconds'], 'fps': r4(8 / s['muzzleSeconds']), 'alpha': s['muzzleAlpha'],
                   'worldSize': r4(s['muzzleSize'] / m_tall), 'pivotX': .5, 'pivotY': r4(1 - m_pivot[1] / CELL),
                   'visibleWorldHeight': s['muzzleSize'], 'visibleWorldWidth': r4(s['muzzleSize'] * 2 * side / (up + below)), 'artFraction': r4(m_tall)},
        'streak': {**layout('ScatterStreak.png', 3, 1, 3), 'fps': s['streakFps'], 'alpha': s['streakAlpha'],
                   'worldSize': r4(s['streakLength'] / s_long), 'pivotX': .5, 'pivotY': r4(1 - s_pivot[1] / CELL),
                   'visibleWorldLength': s['streakLength'], 'visibleWorldWidth': r4(s['streakLength'] * 2 * s_side / s_down), 'artFraction': r4(s_long)},
        'impact': {**layout('ScatterImpact.png', 4, 2, 8), 'durationSeconds': s['impactSeconds'], 'fps': r4(8 / s['impactSeconds']), 'alpha': s['impactAlpha'],
                   'worldSize': r4(s['impactSize'] / i_wide), 'pivotX': .5, 'pivotY': .5,
                   'visibleWorldWidth': s['impactSize'], 'artFraction': r4(i_wide)},
    }
    return images, values


def load_settings():
    settings = json.loads((HERE / 'settings.json').read_text(encoding='utf-8'))
    for key, (low, high) in SETTINGS.items():
        value = settings.get(key)
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not low <= value <= high:
            raise ValueError(f'settings.json: {key} must be a number from {low} to {high}, got {value!r}')
    unknown = sorted(set(settings) - set(SETTINGS))
    if unknown:
        raise ValueError(f'settings.json: unknown keys {unknown}')
    return settings


def png_uri(image):
    buffer = io.BytesIO()
    image.save(buffer, 'PNG', optimize=True)
    return buffer.getvalue(), 'data:image/png;base64,' + base64.b64encode(buffer.getvalue()).decode('ascii')


def chunk_renders():
    """The tuner's chunk pictures, when all three renders sit beside the sources."""
    paths = [HERE / 'source' / name for name in CHUNKS]
    if not all(path.exists() for path in paths):
        return []
    renders = []
    for path in paths:
        render = Image.open(path).convert('RGBA')
        render.thumbnail((128, 128), Image.LANCZOS)
        renders.append(png_uri(render)[1])
    return renders


def inline(html, marker, payload):
    start = html.index(f'/*{marker}*/')
    end = html.index('/*END*/', start)
    return html[:start] + payload + html[end + len('/*END*/'):]


def main():
    out = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / 'out').resolve()
    settings = load_settings()
    images, values = bake(settings)
    out.mkdir(parents=True, exist_ok=True)
    textures, uris = [], {}
    for name, image in images.items():
        data, uris[name] = png_uri(image)
        (out / name).write_bytes(data)
        textures.append(str(out / name))
    (out / 'values.json').write_text(json.dumps(values, indent=1) + '\n', encoding='utf-8')
    html = (HERE / 'tuner.template.html').read_text(encoding='utf-8')
    for marker, payload in (('ATLASES', json.dumps(uris)), ('VALUES', json.dumps(values)), ('SETTINGS', json.dumps(settings)), ('CHUNKS', json.dumps(chunk_renders()))):
        html = inline(html, marker, payload)
    (out / 'tuner.html').write_text(html, encoding='utf-8', newline='\n')
    print(json.dumps({'outDir': str(out), 'values': str(out / 'values.json'), 'textures': textures, 'tuner': str(out / 'tuner.html')}))


if __name__ == '__main__':
    try:
        main()
    except (OSError, ValueError, KeyError) as error:
        print(f'bake failed: {error}', file=sys.stderr)
        sys.exit(1)
